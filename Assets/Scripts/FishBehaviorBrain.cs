using System;
using System.Collections.Generic;
using UnityEngine;

public enum FishBrainMode { Disabled, Shadow, Live }
public enum FishActionType
{
    None, Explore, Rest, SeekFood, Flee, ApproachPlayer, Socialize, InspectLocation, InspectObject,
    Hide, Play, FollowFish, AvoidFish, UseSpeciesAbility, Speak
}
public enum FishTargetType { None, Food, Fish, Player, Location, Object }
public enum FishReasonCode { Ordinary, HungryWithFood, LowEnergy, RestCycle, Scattering, ActionLocked, CapabilityUnavailable, UtilityWinner, NoEligibleUtility }
public enum FishActionLock { None, Flee, Courtship, Traversal, ProtectedFeeding, ProtectedPath, External, Ambiguous }
public enum FishComparison { Unknown, Match, Different }

// Only detached typed values cross this boundary. No scene objects or inference dependencies.
public interface IBehaviorBrain
{
    FishActionProposal Evaluate(FishObservation observation, FishBrainContext context);
}

public sealed class FishActionProposal
{
    public FishActionType Action { get; }
    public float Urgency { get; }
    public float Confidence { get; }
    public string TargetFishId { get; }
    public FishObjectObservation TargetObject { get; }
    public FishTargetType TargetType { get; }
    public Vector2? TargetPosition { get; }
    public FishReasonCode Reason { get; }
    public long CreatedTimestampUnixMs { get; }
    public long Sequence { get; }
    public Guid RequestId { get; }
    public string SubjectFishId { get; }

    public FishActionProposal(FishBrainContext request, FishActionType action, float urgency, float confidence,
        FishReasonCode reason, FishTargetType targetType = FishTargetType.None, Vector2? targetPosition = null, string targetFishId = null,
        long? createdTimestampUnixMs = null, FishObjectObservation targetObject = null)
    {
        SubjectFishId = request.FishId; Sequence = request.Sequence; RequestId = request.RequestId;
        CreatedTimestampUnixMs = createdTimestampUnixMs ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Action = action; Urgency = urgency; Confidence = confidence; Reason = reason;
        TargetType = targetType; TargetPosition = targetPosition; TargetFishId = targetFishId;
        TargetObject = targetObject;
    }
}

public sealed class FishBrainContext
{
    public FishObservation Observation { get; }
    public string FishId { get; }
    public Guid RequestId { get; }
    public long Sequence { get; }
    public FishCapability Capabilities { get; }
    public FishActionRestrictions Restrictions { get; }
    public FishActionLock ActionLock => Restrictions.Lock;
    public bool IsActionLocked => !Restrictions.Interruptible;
    public bool IsInterruptible => Restrictions.Interruptible;
    public float HungerToEat { get; }
    public float EnergyToRest { get; }
    public float EnergyToWake { get; }
    public IReadOnlyList<FishMemory> ImportantMemories { get; }
    public FishRelationship NearbyRelationship { get; }

    public FishBrainContext(FishObservation observation, FishCapability capabilities, long sequence,
        FishMemoryContext memory = null, float hungerToEat = 6, float energyToRest = 3, float energyToWake = 7,
        FishActionRestrictions restrictions = null)
    {
        Observation = observation;
        FishId = observation.FishId; RequestId = Guid.NewGuid(); Sequence = sequence; Capabilities = capabilities;
        Restrictions = restrictions ?? FishActionRestrictions.FromObservation(observation);
        HungerToEat = hungerToEat; EnergyToRest = energyToRest; EnergyToWake = energyToWake;
        var copies = new List<FishMemory>();
        if (memory != null && memory.ImportantMemories != null)
            foreach (var item in memory.ImportantMemories) { if (copies.Count == 3) break; copies.Add(item.Copy()); }
        ImportantMemories = copies.AsReadOnly(); NearbyRelationship = memory?.NearestFishRelationship?.Copy();
    }

    public static FishActionLock LockOf(FishObservation observation) => FishActionRestrictions.FromObservation(observation).Lock;
}

// Deliberately simple proposals. Memories/relationships are contextual only.
public sealed class RuleBehaviorBrain : IBehaviorBrain
{
    public FishActionProposal Evaluate(FishObservation o, FishBrainContext c)
    {
        FishActionType action; FishReasonCode reason; float urgency;
        FishTargetType target = FishTargetType.None; Vector2? position = null;
        if (o.IsScattering) { action = FishActionType.Flee; reason = FishReasonCode.Scattering; urgency = 1; }
        else if (c.IsActionLocked) { action = FishActionType.None; reason = FishReasonCode.ActionLocked; urgency = 0; }
        else if (o.HasNearestFood && o.Hunger >= c.HungerToEat)
        { action = FishActionType.SeekFood; reason = FishReasonCode.HungryWithFood; urgency = Mathf.Clamp01(o.Hunger / 10); target = FishTargetType.Food; position = o.NearestFoodPosition; }
        else if (o.Energy <= c.EnergyToRest || (o.IsSleepy && o.Energy < c.EnergyToWake))
        { action = FishActionType.Rest; reason = o.IsSleepy ? FishReasonCode.RestCycle : FishReasonCode.LowEnergy; urgency = Mathf.Clamp01(1 - o.Energy / 10); }
        else { action = FishActionType.Explore; reason = FishReasonCode.Ordinary; urgency = 0.25f; }
        if (!FishCapabilities.Supports(c.Capabilities, action))
            return new FishActionProposal(c, FishActionType.None, 0, 1, FishReasonCode.CapabilityUnavailable);
        return new FishActionProposal(c, action, urgency, 1, reason, target, position);
    }
}

public static class FishBehaviorComparison
{
    public static ExistingFishAction Classify(FishObservation o)
    {
        if (o == null) return ExistingFishAction.Unknown;
        int exclusive = (o.IsScattering ? 1 : 0) + (o.IsCourting ? 1 : 0) + (o.IsOnPath ? 1 : 0);
        if (exclusive > 1 || (exclusive > 0 && (o.IsFeeding || o.IsResting))) return ExistingFishAction.Unknown;
        if (o.IsCourting) return o.LastAction == FishObservedAction.Court ? ExistingFishAction.Courtship : ExistingFishAction.Unknown;
        if (o.IsOnPath) return o.LastAction == FishObservedAction.Explore ? ExistingFishAction.ScriptedTraversal : ExistingFishAction.Unknown;
        if (o.IsScattering) return o.LastAction == FishObservedAction.Flee ? ExistingFishAction.Flee : ExistingFishAction.Unknown;
        if (o.LastAction == FishObservedAction.SeekFood && o.IsFeeding && !o.IsResting) return ExistingFishAction.SeekFood;
        if (o.LastAction == FishObservedAction.Rest && o.IsSleepy && !o.IsFeeding) return ExistingFishAction.Rest;
        if (o.LastAction == FishObservedAction.Explore && !o.IsFeeding && !o.IsSleepy && !o.IsResting) return ExistingFishAction.Explore;
        return ExistingFishAction.Unknown;
    }

    // Require corroborating evidence. Path/court have no matching proposal action in Phase 3.
    // Feeding/rest flags can survive early-return branches; conflicting evidence is unknown.
    public static FishObservedAction ExistingAction(FishObservation o)
    {
        switch (Classify(o))
        {
            case ExistingFishAction.Explore: return FishObservedAction.Explore;
            case ExistingFishAction.Rest: return FishObservedAction.Rest;
            case ExistingFishAction.SeekFood: return FishObservedAction.SeekFood;
            case ExistingFishAction.Flee: return FishObservedAction.Flee;
            default: return FishObservedAction.Unknown; // no comparable proposal action for court/path
        }
    }

    public static FishComparison Compare(FishObservation o, FishActionProposal p)
    {
        var actual = ExistingAction(o);
        if (actual == FishObservedAction.Unknown) return FishComparison.Unknown;
        bool match = (actual == FishObservedAction.Explore && p.Action == FishActionType.Explore) ||
            (actual == FishObservedAction.Rest && p.Action == FishActionType.Rest) ||
            (actual == FishObservedAction.SeekFood && p.Action == FishActionType.SeekFood) ||
            (actual == FishObservedAction.Flee && p.Action == FishActionType.Flee);
        return match ? FishComparison.Match : FishComparison.Different;
    }
}
