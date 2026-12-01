using System;
using System.Collections.Generic;
using UnityEngine;

public enum BrainScenarioKind { Regression, Experimental }
public enum BrainNeedCase { Ordinary, HungryFood, HungryNoFood, FoodNotHungry, LowEnergy, CompetingNeeds, Scatter, HighStress, Calm, Locked }
public enum BrainPersonalityCase { Balanced, BoldHigh, BoldLow, SocialHigh, SocialLow, CuriousHigh, CuriousLow }
public enum BrainRelationshipCase { None, HighAffinity, LowAffinity, Rivalry }
public enum BrainMemoryCase { None, RecentPositive, RecentNegative, OldImportant }
public enum BrainProbe { None, Capability, Courtship, Traversal, Feeding, ProtectedPath, External, Flee, Stale, Invalid }

// Editor-only specifications. Expectations are explicit data, never a second brain.
public sealed class FishBrainScenario
{
    public string Name;
    public BrainScenarioKind Kind;
    public BrainNeedCase Need;
    public BrainPersonalityCase Personality;
    public BrainRelationshipCase Relationship;
    public BrainMemoryCase Memory;
    public FishObservationData State;
    public FishCapability Capabilities = FishCapability.Standard;
    public FishActionRestrictions Restrictions;
    public FishActionType[] ExpectedAllowed = Array.Empty<FishActionType>();
    public FishProposalRejection ExpectedRejection;
    public float MinimumUrgency;
    public BrainProbe Probe;

    public FishObservation BuildObservation() => FishObservation.FromData(State);
    public FishBrainContext BuildContext(FishObservation observation)
    {
        FishRelationship relationship = null;
        if (Relationship != BrainRelationshipCase.None)
            relationship = new FishRelationship { otherFishId = "neighbor", familiarity = 5,
                affinity = Relationship == BrainRelationshipCase.HighAffinity ? 10 : 0,
                rivalry = Relationship == BrainRelationshipCase.Rivalry ? 10 : 0 };
        var memories = new List<FishMemory>();
        if (Memory != BrainMemoryCase.None)
            memories.Add(new FishMemory { memoryId = "fixture-memory", eventId = "fixture-event", subjectFishId = State.fishId,
                type = Memory == BrainMemoryCase.RecentNegative ? FishMemoryType.StartledByPlayer : Memory == BrainMemoryCase.OldImportant ? FishMemoryType.Born : FishMemoryType.FedByPlayer,
                valence = Memory == BrainMemoryCase.RecentNegative ? FishMemoryValence.Negative : FishMemoryValence.Positive,
                importance = Memory == BrainMemoryCase.OldImportant ? 10 : 4,
                timestampUnixMs = Memory == BrainMemoryCase.OldImportant ? 1000 : State.timestampUnixMs - 1000 });
        return new FishBrainContext(observation, Capabilities, 1, FishMemoryContext.FromData(memories, relationship), restrictions: Restrictions);
    }
}

public static class FishBrainScenarios
{
    public static List<FishBrainScenario> Create()
    {
        var list = new List<FishBrainScenario>();
        Add(list, "ordinary exploration", BrainNeedCase.Ordinary, FishActionType.Explore);
        Add(list, "no urgent needs", BrainNeedCase.Ordinary, FishActionType.Explore);
        var s = Add(list, "starving with food", BrainNeedCase.HungryFood, FishActionType.SeekFood);
        s.State.hunger = 10; s.State.foodPosition = Vector2.one; s.MinimumUrgency = 0.9f;
        s = Add(list, "hungry without food", BrainNeedCase.HungryNoFood, FishActionType.Explore); s.State.hunger = 10;
        s = Add(list, "low hunger nearby food", BrainNeedCase.FoodNotHungry, FishActionType.Explore); s.State.foodPosition = Vector2.one;
        s = Add(list, "low energy", BrainNeedCase.LowEnergy, FishActionType.Rest); s.State.energy = 1;
        s = Add(list, "low energy urgent food", BrainNeedCase.CompetingNeeds, FishActionType.SeekFood);
        s.State.energy = 1; s.State.hunger = 10; s.State.foodPosition = Vector2.one; s.MinimumUrgency = 0.9f;
        s = Add(list, "active scatter", BrainNeedCase.Scatter, FishActionType.Flee); s.State.scattering = true; s.State.lastAction = FishObservedAction.Flee; s.MinimumUrgency = 0.9f;
        s = Add(list, "high stress without flee", BrainNeedCase.HighStress); s.State.stress = 10;
        Add(list, "calm fish", BrainNeedCase.Calm, FishActionType.Explore);
        s = Add(list, "protected courtship", BrainNeedCase.Locked, FishActionType.None); s.State.courting = true; s.State.lastAction = FishObservedAction.Court;
        s = Add(list, "castle scripted traversal", BrainNeedCase.Locked, FishActionType.None); s.State.onPath = true;
        s = Add(list, "protected path", BrainNeedCase.Locked, FishActionType.None);
        s.Restrictions = new FishActionRestrictions(FishActionLock.ProtectedPath, FishActionOwner.ScriptedRoute, false);
        s = Add(list, "non-interruptible external action", BrainNeedCase.Locked, FishActionType.None);
        s.Restrictions = new FishActionRestrictions(FishActionLock.External, FishActionOwner.External, false);
        Add(list, "interruptible ordinary action", BrainNeedCase.Ordinary, FishActionType.Explore);
        s = Add(list, "protected feeding sequence", BrainNeedCase.Locked, FishActionType.None);
        s.Restrictions = new FishActionRestrictions(FishActionLock.ProtectedFeeding, FishActionOwner.Feeding, false, FishActionType.SeekFood);
        foreach (BrainPersonalityCase extreme in Enum.GetValues(typeof(BrainPersonalityCase)))
        {
            if (extreme == BrainPersonalityCase.Balanced) continue;
            s = Add(list, "personality " + extreme, BrainNeedCase.Ordinary); s.Personality = extreme;
            if (extreme == BrainPersonalityCase.BoldHigh || extreme == BrainPersonalityCase.BoldLow) s.State.bold = extreme == BrainPersonalityCase.BoldHigh ? 10 : 0;
            if (extreme == BrainPersonalityCase.SocialHigh || extreme == BrainPersonalityCase.SocialLow) s.State.social = extreme == BrainPersonalityCase.SocialHigh ? 10 : 0;
            if (extreme == BrainPersonalityCase.CuriousHigh || extreme == BrainPersonalityCase.CuriousLow) s.State.curiosity = extreme == BrainPersonalityCase.CuriousHigh ? 10 : 0;
        }
        foreach (BrainRelationshipCase relationship in Enum.GetValues(typeof(BrainRelationshipCase)))
        {
            s = Add(list, "relationship " + relationship, BrainNeedCase.Ordinary); s.Relationship = relationship;
            s.State.nearestFishId = "neighbor"; s.State.fishDistance = 1;
        }
        foreach (BrainMemoryCase memory in Enum.GetValues(typeof(BrainMemoryCase)))
        { s = Add(list, "memory " + memory, BrainNeedCase.Ordinary); s.Memory = memory; }
        Add(list, "standard capabilities", BrainNeedCase.Ordinary, FishActionType.Explore);
        s = Add(list, "missing requested capability", BrainNeedCase.HungryFood, FishActionType.None);
        s.State.hunger = 10; s.State.foodPosition = Vector2.one; s.Capabilities &= ~FishCapability.SeekFood;
        s = Add(list, "future inflate represented only", BrainNeedCase.Ordinary, FishActionType.Explore); s.Capabilities |= FishCapability.Inflate;
        // Deliberate preference difference: report it without declaring a regression.
        s = Add(list, "experimental rest preference", BrainNeedCase.LowEnergy); s.State.energy = 2;
        foreach (BrainProbe probe in Enum.GetValues(typeof(BrainProbe)))
        {
            if (probe == BrainProbe.None) continue;
            s = Add(list, "validator probe " + probe, BrainNeedCase.Locked); s.Kind = BrainScenarioKind.Regression; s.Probe = probe;
            s.ExpectedRejection = probe == BrainProbe.Capability ? FishProposalRejection.Capability :
                probe == BrainProbe.Stale ? FishProposalRejection.Stale : probe == BrainProbe.Invalid ? FishProposalRejection.Invalid : FishProposalRejection.ActionLock;
            if (probe == BrainProbe.Capability) s.Capabilities = FishCapability.Rest;
            if (probe == BrainProbe.Courtship) s.State.courting = true;
            if (probe == BrainProbe.Traversal) s.State.onPath = true;
            if (probe == BrainProbe.Flee) s.State.scattering = true;
            if (probe == BrainProbe.Feeding) s.Restrictions = new FishActionRestrictions(FishActionLock.ProtectedFeeding, FishActionOwner.Feeding, false, FishActionType.SeekFood);
            if (probe == BrainProbe.ProtectedPath) s.Restrictions = new FishActionRestrictions(FishActionLock.ProtectedPath, FishActionOwner.ScriptedRoute, false);
            if (probe == BrainProbe.External) s.Restrictions = new FishActionRestrictions(FishActionLock.External, FishActionOwner.External, false);
        }
        return list;
    }

    static FishBrainScenario Add(List<FishBrainScenario> list, string name, BrainNeedCase need, params FishActionType[] expected)
    {
        var s = new FishBrainScenario { Name = name, Need = need, ExpectedAllowed = expected,
            Kind = expected.Length == 0 ? BrainScenarioKind.Experimental : BrainScenarioKind.Regression,
            State = new FishObservationData { fishId = "scenario-fish", displayName = "Scenario", species = "goldfish", timestampUnixMs = 1700000000000,
                hunger = 2, energy = 8, bold = 5, social = 5, curiosity = 5, trust = 2, dayPhase = FishDayPhase.Day,
                lifeStage = FishLifeStage.Adult, lastAction = FishObservedAction.Explore, reefDistance = 2, wallDistance = 4 } };
        list.Add(s); return s;
    }
}
