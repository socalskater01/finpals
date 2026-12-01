using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class BrainScenarioVerification
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    [MenuItem("Tools/Tiny Tides/Verify Brain Scenarios")]
    public static void RunFromMenu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run verification in Edit mode after compilation. Shadow Report itself also works in Play mode.");
        int checks = 0;
        Action<bool, string> check = (ok, description) => { if (!ok) throw new Exception("Scenario verification: " + description); checks++; };
        var random = UnityEngine.Random.state; var save = PlayerPrefs.GetString("pf_tank_v1", "");
        var report = BrainShadowReport.Run(); var text = report.Format();
        check(text == BrainShadowReport.Run().Format(), "deterministic full outcomes");
        var culture = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR"); check(text == BrainShadowReport.Run().Format(), "culture independent report"); }
        finally { CultureInfo.CurrentCulture = culture; }
        check(UnityEngine.Random.state.Equals(random), "scenarios do not consume gameplay randomness");
        check(report.Results.Count == 43 && report.Valid == 34 && report.Rejected == 9, "scenario inventory and totals");
        check(report.Mismatches == 0 && report.Matches == 27 && report.Unscored == 16, "regression vs experimental expectations");
        check(report.Rejections(FishProposalRejection.Capability) == 1 && report.Rejections(FishProposalRejection.ActionLock) == 6 &&
            report.Rejections(FishProposalRejection.Stale) == 1 && report.Rejections(FishProposalRejection.Invalid) == 1, "rejection breakdown");
        foreach (var result in report.Results)
        {
            check(result.ExpectedMatch != false, result.Scenario.Name + " explicit expectation");
            if (result.Scenario.Probe == BrainProbe.None)
                check(result.Rejection == FishProposalRejection.None, result.Scenario.Name + " valid brain output");
        }
        var food = report.Results.Single(r => r.Scenario.Name == "starving with food");
        check(food.Proposal.Action == FishActionType.SeekFood && food.Proposal.Urgency >= 0.9f, "critical food urgency");
        var flee = report.Results.Single(r => r.Scenario.Name == "active scatter");
        check(flee.Proposal.Action == FishActionType.Flee && flee.ExistingAction == ExistingFishAction.Flee, "critical flee");
        check(report.Results.Single(r => r.Scenario.Name == "protected courtship").ExistingAction == ExistingFishAction.Courtship, "courtship classifier");
        check(report.Results.Single(r => r.Scenario.Name == "castle scripted traversal").ExistingAction == ExistingFishAction.ScriptedTraversal, "traversal classifier");
        check(report.Results.Single(r => r.Scenario.Name == "experimental rest preference").Comparison == FishComparison.Different &&
            report.Results.Single(r => r.Scenario.Name == "experimental rest preference").ExpectedMatch == null, "experimental difference is not regression");
        foreach (var label in new[] { "Action:", "Need:", "Personality:", "Relationship:", "Memory:", "Capabilities:" }) check(text.Contains(label), label + " grouped");
        check(BrainShadowReport.Run(new AlwaysExplore()).Mismatches > 0, "runner can compare a different brain and detect failures");
        var scenario = FishBrainScenarios.Create()[0];
        var observation = scenario.BuildObservation(); var context = scenario.BuildContext(observation);
        var proposal = new RuleBehaviorBrain().Evaluate(observation, context);
        check(FishProposalValidator.Validate(proposal, context, ageSeconds: 10, maxAgeSeconds: 2) == FishProposalRejection.Stale, "expired request");
        check(FishProposalValidator.Validate(proposal, context, stateCurrent: false) == FishProposalRejection.Stale, "changed observation");
        BrainTrainingSample sample;
        check(BrainTrainingSample.TryCreate(observation, context, proposal, out sample) && sample.AcceptedProposal == proposal, "optional typed training boundary");
        check(!BrainTrainingSample.TryCreate(observation, context, null, out sample), "invalid sample refused");
        scenario.State.persistent = false;
        check(!BrainTrainingSample.TryCreate(scenario.BuildObservation(), context, proposal, out sample), "preview sample refused");
        scenario.State.persistent = true; scenario.State.courting = true; scenario.State.onPath = true;
        check(FishBehaviorComparison.Classify(scenario.BuildObservation()) == ExistingFishAction.Unknown, "conflicting owners unknown");
        scenario.State.onPath = false; scenario.State.feeding = true;
        check(FishBehaviorComparison.Classify(scenario.BuildObservation()) == ExistingFishAction.Unknown, "stale feeding during court unknown");
        scenario.State.courting = false; scenario.State.lastAction = FishObservedAction.SeekFood;
        check(FishBehaviorComparison.Classify(scenario.BuildObservation()) == ExistingFishAction.SeekFood && FishActionRestrictions.FromObservation(scenario.BuildObservation()).Interruptible, "ordinary feeding is not invented protection");
        scenario.State.resting = true;
        check(FishBehaviorComparison.Classify(scenario.BuildObservation()) == ExistingFishAction.Unknown, "feeding/resting conflict unknown");
        scenario.State.feeding = false; scenario.State.sleepy = true; scenario.State.lastAction = FishObservedAction.Rest;
        check(FishBehaviorComparison.Classify(scenario.BuildObservation()) == ExistingFishAction.Rest, "rest corroboration");
        var protectedFeeding = new FishActionRestrictions(FishActionLock.ProtectedFeeding, FishActionOwner.Feeding, false, FishActionType.SeekFood);
        check(protectedFeeding.Allows(FishActionType.None) && protectedFeeding.Allows(FishActionType.SeekFood) && !protectedFeeding.Allows(FishActionType.Explore), "protected action can continue or abstain");
        VerifyAgents(check);
        check(PlayerPrefs.GetString("pf_tank_v1", "") == save && UnityEngine.Random.state.Equals(random), "verification leaves save and randomness unchanged");
        return "PASS: " + checks + " scenario/telemetry checks; 43 scenarios; 27 expected matches, 0 mismatches, 16 experimental unscored. No gameplay/save changes.";
    }

    static void VerifyAgents(Action<bool, string> check)
    {
        var original = SceneManager.GetActiveScene(); bool dirty = original.isDirty;
        var random = UnityEngine.Random.state; var all = FishController.All.ToArray(); var pellets = FoodPellet.All.ToArray();
        var bus = typeof(FishGameplayEvents).GetField("Occurred", Static); var listeners = bus.GetValue(null);
        var owners = (Dictionary<string, FishIdentity>)typeof(FishIdentity).GetField("owners", Static).GetValue(null);
        var previousOwners = new Dictionary<string, FishIdentity>(owners);
        var session = typeof(FishBrainAgent).GetField("session", Static); var oldSession = session.GetValue(null);
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); SceneManager.SetActiveScene(temp);
        try
        {
            FishController.All.Clear(); FoodPellet.All.Clear(); owners.Clear(); bus.SetValue(null, null);
            var fish = Prepare(TankSave.Spawn(new FishSave { species = "goldfish", name = "telemetry", scale = 1, energy = 8 }));
            var agent = fish.GetComponent<FishBrainAgent>(); var stateBefore = JsonUtility.ToJson(TankSave.Capture(fish));
            var position = fish.transform.position;
            agent.EvaluateNow();
            check(agent.Telemetry.Evaluations == 1 && agent.Telemetry.Accepted == 1 && agent.Telemetry.Count(FishActionType.Explore) == 1, "live agent telemetry records evaluation and action");
            check(agent.Telemetry.Matches == 1 && agent.Telemetry.Comparable == 1, "live agent comparable counters");
            check(stateBefore == JsonUtility.ToJson(TankSave.Capture(fish)) && position == fish.transform.position, "telemetry has no save/gameplay effect");
            typeof(FishController).GetField("courting", Instance).SetValue(fish, true); agent.SetBrain(new AlwaysExplore());
            check(!agent.EvaluateNow() && agent.LastRejection == FishProposalRejection.ActionLock && agent.Telemetry.Count(FishProposalRejection.ActionLock) == 1, "agent uses shared lock rejection");
            typeof(FishController).GetField("courting", Instance).SetValue(fish, false);
            var capabilities = fish.gameObject.AddComponent<FishCapabilities>(); capabilities.available = FishCapability.Rest;
            check(!agent.EvaluateNow() && agent.LastRejection == FishProposalRejection.Capability, "agent rejection taxonomy capability");
            capabilities.available = FishCapability.Standard; agent.SetBrain(null);
            FishObservation o; FishBrainContext c; agent.TryBeginDecision(out o, out c); var old = new RuleBehaviorBrain().Evaluate(o, c);
            agent.TryBeginDecision(out o, out c);
            check(!agent.TryAcceptProposal(old) && agent.LastRejection == FishProposalRejection.Stale, "agent rejection taxonomy stale");
            check(!agent.TryAcceptProposal(new FishActionProposal(c, FishActionType.Explore, float.NaN, 1, FishReasonCode.Ordinary)) && agent.LastRejection == FishProposalRejection.Invalid, "agent rejection taxonomy invalid");
            check(agent.Telemetry.Rejected == 4 && agent.Telemetry.Count(FishActionType.Explore) == 5, "submitted action histogram includes rejected proposals");
            agent.Mode = FishBrainMode.Disabled; long evaluations = agent.Telemetry.Evaluations; agent.EvaluateNow();
            check(agent.Telemetry.Evaluations == evaluations, "disabled does not count an evaluation"); agent.Mode = FishBrainMode.Shadow;
            var clone = Prepare(Object.Instantiate(fish.gameObject).GetComponent<FishController>());
            FishIdentity.GetOrAdd(clone).InitializeNew(FishCreationSource.Newborn, agent.Identity.Id);
            var child = clone.GetComponent<FishBrainAgent>();
            check(child.Telemetry != agent.Telemetry && child.Telemetry.Evaluations == 0 && child.Telemetry.Rejected == 0, "newborn independent telemetry");
            child.EvaluateNow(); check(agent.Telemetry.Evaluations == evaluations && child.Telemetry.Evaluations == 1, "child cannot change parent counters");
            FishIdentity.GetOrAdd(clone).InitializePreview(); child.EvaluateNow();
            check(child.Telemetry.Evaluations == 0 && child.Telemetry.Accepted == 0 && TankSave.Capture(clone) == null, "preview inert");
            typeof(FishBrainAgent).GetMethod("ResetSession", Static).Invoke(null, null);
            agent.EvaluateNow();
            check(agent.Telemetry.Evaluations == 1 && agent.Telemetry.Accepted == 1 && agent.Telemetry.Rejected == 0 && agent.Telemetry.Count(FishActionType.Explore) == 1, "session reset clears all telemetry");
            check(BrainShadowReport.LiveStatistics().Contains("TOTAL evaluations 1; accepted 1; rejected 0"), "live aggregate excludes previews");
        }
        finally
        {
            SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(temp, true);
            FishController.All.Clear(); FishController.All.AddRange(all); FoodPellet.All.Clear(); FoodPellet.All.AddRange(pellets);
            bus.SetValue(null, listeners); owners.Clear(); foreach (var pair in previousOwners) owners.Add(pair.Key, pair.Value);
            session.SetValue(null, oldSession); UnityEngine.Random.state = random;
        }
        check(original.isDirty == dirty, "original scene remains unchanged");
    }
    sealed class AlwaysExplore : IBehaviorBrain
    {
        public FishActionProposal Evaluate(FishObservation o, FishBrainContext c) => new FishActionProposal(c, FishActionType.Explore, 0.5f, 1, FishReasonCode.Ordinary);
    }
    static FishController Prepare(FishController fish)
    {
        if (fish.State == null) typeof(FishController).GetMethod("Awake", Instance).Invoke(fish, null);
        if (!FishController.All.Contains(fish)) FishController.All.Add(fish);
        return fish;
    }
}
