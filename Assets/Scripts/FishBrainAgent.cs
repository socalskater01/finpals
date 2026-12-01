using System;
using UnityEngine;

public enum FishBrainImplementation { Rule, Utility }

// Observer only. No executor exists in Phase 3, including when Live is selected.
[DisallowMultipleComponent]
public sealed class FishBrainAgent : MonoBehaviour
{
    [SerializeField] FishBrainMode mode = FishBrainMode.Shadow;
    [SerializeField, Range(1f, 4f)] float decisionInterval = 2f;
    [SerializeField] FishBrainImplementation implementation = FishBrainImplementation.Rule;
    [SerializeField] FishUtilitySettings utilitySettings = new FishUtilitySettings();
    [NonSerialized] IBehaviorBrain brain;
    [NonSerialized] FishIdentity identity;
    [NonSerialized] FishState state;
    [NonSerialized] FishController controller;
    [NonSerialized] FishMemoryComponent memory;
    [NonSerialized] FishObservation pendingObservation;
    [NonSerialized] FishBrainContext pendingContext;
    [NonSerialized] double requestStartedAt, nextDecisionAt;
    [NonSerialized] long sequence;
    [NonSerialized] int observedSession;
    static int session;

    public FishIdentity Identity => identity;
    public FishState State => state;
    public FishMemoryComponent Memory => memory;
    public FishRelationshipStore Relationships => memory != null ? memory.Relationships : null;
    public FishCapability Capabilities => FishCapabilities.Query(this);
    public string BrainName => brain?.GetType().Name ?? nameof(RuleBehaviorBrain);
    public FishBrainImplementation Implementation { get => implementation; set { if (implementation != value) { implementation = value; RefreshSelectedBrain(); } } }
    public UtilityEvaluation UtilityDebug => (brain as UtilityBehaviorBrain)?.LastEvaluation;
    IBehaviorBrain CreateSelectedBrain() => implementation == FishBrainImplementation.Utility ? (IBehaviorBrain)new UtilityBehaviorBrain(utilitySettings) : new RuleBehaviorBrain();
    public void RefreshSelectedBrain() { CheckSession(); brain = CreateSelectedBrain(); Invalidate(); LastError = null; }
    public FishBrainMode Mode { get => mode; set { if (mode != value) { mode = value; Invalidate(); } } }
    public float DecisionInterval { get => Finite(decisionInterval) ? Mathf.Clamp(decisionInterval, 1, 4) : 2; set { decisionInterval = Finite(value) ? Mathf.Clamp(value, 1, 4) : 2; } }
    public FishBrainMode EffectiveMode => mode == FishBrainMode.Disabled ? FishBrainMode.Disabled : FishBrainMode.Shadow;
    public FishObservation LastObservation { get; private set; }
    public FishBrainContext LastContext { get; private set; }
    public FishActionProposal LatestProposal { get; private set; }
    public FishComparison LastComparison { get; private set; }
    public long LastDecisionTimestampUnixMs { get; private set; }
    public long TotalProposals { get; private set; }
    public long ComparableProposals => MatchingProposals + DifferentProposals;
    public long MatchingProposals { get; private set; }
    public long DifferentProposals { get; private set; }
    public long UnknownComparisons { get; private set; }
    public long RejectedProposals { get; private set; }
    public string LastError { get; private set; }
    public FishBrainTelemetry Telemetry { get; private set; } = new FishBrainTelemetry();
    public FishProposalRejection LastRejection { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() { unchecked { session++; } }

    // Called by the established identity lifecycle, never by prefab asset mutation.
    public static FishBrainAgent Initialize(FishIdentity identity)
    {
        var agent = identity.GetComponent<FishBrainAgent>();
        if (agent == null) agent = identity.gameObject.AddComponent<FishBrainAgent>();
        // Preserve authored configuration; only runtime decisions/counters are reset.
        agent.ResetRuntime();
        return agent;
    }

    void OnEnable() { ResetRuntime(); }
    void OnDisable() { Invalidate(); }
    void LateUpdate() { Tick(Time.unscaledTimeAsDouble); }

    void Discover()
    {
        identity = GetComponent<FishIdentity>(); state = GetComponent<FishState>();
        controller = GetComponent<FishController>(); memory = GetComponent<FishMemoryComponent>();
    }

    void ResetRuntime()
    {
        Discover(); observedSession = session; brain = CreateSelectedBrain(); sequence = 0;
        Invalidate(); LastObservation = null; LastContext = null; LastComparison = FishComparison.Unknown;
        TotalProposals = MatchingProposals = DifferentProposals = UnknownComparisons = RejectedProposals = 0;
        LastDecisionTimestampUnixMs = 0; LastError = null;
        Telemetry = new FishBrainTelemetry(); LastRejection = FishProposalRejection.None;
        // Deterministic staggering, without consuming Unity's shared gameplay RNG.
        uint hash = 2166136261;
        if (identity != null && identity.Id != null) foreach (char c in identity.Id) hash = unchecked((hash ^ c) * 16777619);
        nextDecisionAt = Time.unscaledTimeAsDouble + DecisionInterval * (hash % 1000) / 1000.0;
    }

    void Invalidate() { pendingContext = null; pendingObservation = null; LatestProposal = null; }
    void CheckSession() { if (observedSession != session) ResetRuntime(); }
    bool Ready()
    {
        CheckSession(); Discover();
        return isActiveAndEnabled && mode != FishBrainMode.Disabled && identity != null && identity.IsPersistent && state != null && controller != null;
    }

    public void SetBrain(IBehaviorBrain implementation)
    {
        CheckSession(); brain = implementation ?? CreateSelectedBrain(); Invalidate(); LastError = null;
    }

    // At most one request can be current. A future asynchronous adapter can begin and
    // later TryAcceptProposal on Unity's main thread; no tasks/queues are started here.
    public bool TryBeginDecision(out FishObservation observation, out FishBrainContext context)
    {
        observation = null; context = null;
        if (!Ready()) { Invalidate(); return false; }
        observation = FishObservation.Capture(controller);
        var boundedMemory = FishMemoryContext.Capture(memory, observation.NearestFishId, 3);
        context = new FishBrainContext(observation, Capabilities, ++sequence, boundedMemory,
            controller.hungerToEat, controller.energyToRest, controller.energyToWake);
        pendingObservation = observation; pendingContext = context; requestStartedAt = Time.realtimeSinceStartupAsDouble;
        LastObservation = observation; LastContext = context;
        return true;
    }

    public bool EvaluateNow()
    {
        if (!TryBeginDecision(out var observation, out var context)) return false;
        Telemetry.Evaluated();
        try
        {
            if (brain == null) brain = CreateSelectedBrain();
            return TryAcceptProposal(brain.Evaluate(observation, context));
        }
        catch (Exception e)
        {
            Invalidate(); LastError = e.GetType().Name + ": " + FishMemoryRules.Small(e.Message);
            return Reject(null, FishProposalRejection.Invalid);
        }
    }

    internal void Tick(double now)
    {
        CheckSession();
        if (now < nextDecisionAt) return;
        nextDecisionAt = now + DecisionInterval;
        EvaluateNow();
    }

    public bool TryAcceptProposal(FishActionProposal proposal)
    {
        if (!Ready()) return Reject(proposal, FishProposalRejection.Stale);
        var rejection = FishProposalValidator.Validate(proposal, pendingContext,
            ageSeconds: Time.realtimeSinceStartupAsDouble - requestStartedAt, maxAgeSeconds: DecisionInterval);
        if (rejection != FishProposalRejection.None) return Reject(proposal, rejection);
        var current = FishObservation.Capture(controller);
        if (!StillValid(current)) { pendingContext = null; pendingObservation = null; return Reject(proposal, FishProposalRejection.Stale); }
        LatestProposal = proposal; LastError = null; LastDecisionTimestampUnixMs = proposal.CreatedTimestampUnixMs;
        LastComparison = FishBehaviorComparison.Compare(current, proposal); TotalProposals++;
        if (LastComparison == FishComparison.Unknown) UnknownComparisons++;
        else if (LastComparison == FishComparison.Match) MatchingProposals++;
        else DifferentProposals++;
        LastRejection = FishProposalRejection.None;
        Telemetry.Record(proposal, FishProposalRejection.None, LastComparison);
        pendingContext = null; pendingObservation = null;
        return true;
    }

    bool Reject(FishActionProposal proposal, FishProposalRejection reason)
    {
        RejectedProposals++; LastRejection = reason; Telemetry.Record(proposal, reason); return false;
    }

    bool StillValid(FishObservation now)
    {
        var old = pendingObservation; var context = pendingContext;
        return old != null && now.FishId == old.FishId && now.LifeStage == old.LifeStage && now.DayPhase == old.DayPhase &&
            Capabilities == context.Capabilities && controller.hungerToEat == context.HungerToEat &&
            controller.energyToRest == context.EnergyToRest && controller.energyToWake == context.EnergyToWake &&
            now.IsScattering == old.IsScattering && now.IsCourting == old.IsCourting && now.IsOnPath == old.IsOnPath &&
            now.IsSleepy == old.IsSleepy && now.IsResting == old.IsResting && now.IsFeeding == old.IsFeeding && now.LastAction == old.LastAction &&
            (now.Hunger >= context.HungerToEat) == (old.Hunger >= context.HungerToEat) &&
            (now.Energy <= context.EnergyToRest) == (old.Energy <= context.EnergyToRest) &&
            (now.Energy < context.EnergyToWake) == (old.Energy < context.EnergyToWake) &&
            now.HasNearestFood == old.HasNearestFood && now.NearestFishId == old.NearestFishId &&
            (!(brain is UtilityBehaviorBrain) || (Mathf.Abs(now.Hunger - old.Hunger) < 0.1f && Mathf.Abs(now.Energy - old.Energy) < 0.1f && Mathf.Abs(now.Stress - old.Stress) < 0.1f &&
                Mathf.Abs(now.Bold - old.Bold) < 0.1f && Mathf.Abs(now.Social - old.Social) < 0.1f && Mathf.Abs(now.Curiosity - old.Curiosity) < 0.1f &&
                Mathf.Abs(now.Trust - old.Trust) < 0.1f && SameWorld(now, old) && SamePosition(now.PlayerPosition, old.PlayerPosition) &&
                SamePosition(now.InspectionPosition, old.InspectionPosition) && SamePosition(now.InspectionObjectPosition, old.InspectionObjectPosition))) &&
            (!now.NearestFoodPosition.HasValue || (old.NearestFoodPosition.HasValue && Vector2.Distance(now.NearestFoodPosition.Value, old.NearestFoodPosition.Value) < 0.5f));
    }

    static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    static bool SameWorld(FishObservation a, FishObservation b)
    {
        if (a.NearbyFish.Count != b.NearbyFish.Count || a.Objects.Count != b.Objects.Count || a.Player?.Approachable != b.Player?.Approachable) return false;
        for (int i = 0; i < a.NearbyFish.Count; i++)
        {
            var x = a.NearbyFish[i]; var y = b.NearbyFish[i]; var r = x.Relationship; var s = y.Relationship;
            if (x.FishId != y.FishId || x.Available != y.Available || r?.affinity != s?.affinity || r?.rivalry != s?.rivalry || r?.familiarity != s?.familiarity) return false;
        }
        for (int i = 0; i < a.Objects.Count; i++)
        {
            var x = a.Objects[i]; var y = b.Objects[i];
            if (x.RuntimeId != y.RuntimeId || x.Category != y.Category || x.Interactable != y.Interactable || !SamePosition(x.Position, y.Position)) return false;
        }
        return true;
    }
    static bool SamePosition(Vector2? a, Vector2? b) => a.HasValue == b.HasValue && (!a.HasValue || Vector2.Distance(a.Value, b.Value) < 0.5f);
}
