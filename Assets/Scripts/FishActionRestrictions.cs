using System;
using System.Linq;

public enum FishActionOwner { Controller, Flee, Courtship, ScriptedRoute, Feeding, External, Unclear }
public enum ExistingFishAction { Unknown, Explore, Rest, SeekFood, Flee, Courtship, ScriptedTraversal }
public enum FishProposalRejection { None, Capability, ActionLock, Stale, Invalid }

public sealed class FishActionRestrictions
{
    public FishActionLock Lock { get; }
    public FishActionOwner Owner { get; }
    public bool Interruptible { get; }
    public FishActionType ContinuingAction { get; }
    public FishActionRestrictions(FishActionLock actionLock, FishActionOwner owner, bool interruptible, FishActionType continuingAction = FishActionType.None)
    { Lock = actionLock; Owner = owner; Interruptible = interruptible; ContinuingAction = continuingAction; }

    public bool Allows(FishActionType action) => action == FishActionType.None || Interruptible ||
        (ContinuingAction != FishActionType.None && action == ContinuingAction);

    public static FishActionRestrictions FromObservation(FishObservation o)
    {
        int exclusive = (o.IsScattering ? 1 : 0) + (o.IsCourting ? 1 : 0) + (o.IsOnPath ? 1 : 0);
        if (exclusive > 1) return new FishActionRestrictions(FishActionLock.Ambiguous, FishActionOwner.Unclear, false);
        if (o.IsScattering) return new FishActionRestrictions(FishActionLock.Flee, FishActionOwner.Flee, false, FishActionType.Flee);
        if (o.IsCourting) return new FishActionRestrictions(FishActionLock.Courtship, FishActionOwner.Courtship, false);
        if (o.IsOnPath) return new FishActionRestrictions(FishActionLock.Traversal, FishActionOwner.ScriptedRoute, false);
        // Existing feeding is interruptible. ProtectedFeeding is representable for scenarios /
        // future explicit owners, but is NEVER inferred from chasing/lastAction.
        return new FishActionRestrictions(FishActionLock.None, o.IsFeeding ? FishActionOwner.Feeding : FishActionOwner.Controller, true);
    }
}

// Shared by live shadow acceptance and offline scenarios. Passing is permission to
// RETAIN a proposal only; this validator does not execute anything.
public static class FishProposalValidator
{
    public static FishProposalRejection Validate(FishActionProposal p, FishBrainContext request,
        bool stateCurrent = true, double ageSeconds = 0, double maxAgeSeconds = 4)
    {
        if (p == null || !Enum.IsDefined(typeof(FishActionType), p.Action) ||
            !Finite01(p.Urgency) || !Finite01(p.Confidence) ||
            !Enum.IsDefined(typeof(FishTargetType), p.TargetType) || !Enum.IsDefined(typeof(FishReasonCode), p.Reason) ||
            (p.TargetPosition.HasValue && (!Finite(p.TargetPosition.Value.x) || !Finite(p.TargetPosition.Value.y))) ||
            (p.TargetType == FishTargetType.Fish && !FishMemoryRules.HasId(p.TargetFishId))) return FishProposalRejection.Invalid;
        if (request == null || !stateCurrent || p.RequestId != request.RequestId || p.Sequence != request.Sequence ||
            p.SubjectFishId != request.FishId || double.IsNaN(ageSeconds) || ageSeconds < 0 || ageSeconds > maxAgeSeconds)
            return FishProposalRejection.Stale;
        if (!FishCapabilities.Supports(request.Capabilities, p.Action)) return FishProposalRejection.Capability;
        if (!request.Restrictions.Allows(p.Action)) return FishProposalRejection.ActionLock;
        // Runtime snapshots always include the authoritative player provider. Keep the
        // earlier detached fixture contract, but never accept invented runtime targets.
        var o = request.Observation;
        if (o.Player != null)
        {
            if (p.Action == FishActionType.Socialize && (p.TargetType != FishTargetType.Fish ||
                !o.NearbyFish.Any(x => x.Available && x.FishId == p.TargetFishId && x.FishId != o.FishId))) return FishProposalRejection.Invalid;
            if (p.Action == FishActionType.ApproachPlayer && (p.TargetType != FishTargetType.Player ||
                !o.Player.Approachable || p.TargetPosition != o.Player.Position)) return FishProposalRejection.Invalid;
            if (p.Action == FishActionType.InspectObject || p.Action == FishActionType.InspectLocation)
            {
                var t = p.TargetObject;
                bool location = p.Action == FishActionType.InspectLocation;
                if (t == null || !t.IsValid || !t.Interactable || p.TargetPosition != t.Position ||
                    p.TargetType != (location ? FishTargetType.Location : FishTargetType.Object) ||
                    (location ? t.Category != FishObjectCategory.Reef : t.Category == FishObjectCategory.Reef || t.Category == FishObjectCategory.Food || t.Category == FishObjectCategory.Wall) ||
                    !o.Objects.Any(x => x.RuntimeId == t.RuntimeId && x.Category == t.Category && x.Position == t.Position && x.Interactable))
                    return FishProposalRejection.Invalid;
            }
        }
        return FishProposalRejection.None;
    }
    static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
    static bool Finite01(float x) => Finite(x) && x >= 0 && x <= 1;
}
