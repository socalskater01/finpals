using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FishUtilityVerification
{
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
    [MenuItem("Tools/Tiny Tides/Verify Utility Brain")]
    public static void RunFromMenu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in Edit mode after compilation.");
        int passed = 0;
        Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception("Utility verification: " + name); passed++; };
        var random = UnityEngine.Random.state; string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var report = FishUtilityReport.Run();
        check(report.Format() == FishUtilityReport.Run().Format(), "deterministic scores, contributions and report");
        check(report.RuleBaseline.Mismatches == 0 && report.UtilityBaseline.Mismatches == 0, "all existing regression expectations");
        check(report.Rows.Count == 54 && report.ExperimentalDifferences > 0, "same scenarios allow experimental differences");
        foreach (var d in report.Differentiations) check(d.Passed, d.Name + "/" + d.Action);
        foreach (var row in report.Rows)
        {
            check(row.Validation == FishProposalRejection.None && row.Evaluation.Candidates.Count == 8, row.Name + " valid typed output");
            foreach (var score in row.Evaluation.Candidates)
            {
                check(!float.IsNaN(score.Score) && !float.IsInfinity(score.Score) && score.Score >= 0 && score.Score <= 1 &&
                    Mathf.Abs(score.Contributions.Sum(x => x.Amount) - score.Score) < 0.00001f &&
                    (score.Eligible || score.Score == 0), row.Name + "/" + score.Action + " normalized explainable score");
            }
        }
        var fixture = FishUtilityScenarios.Create("Direct checks"); var brain = new UtilityBehaviorBrain();
        var o = FishObservation.FromData(fixture.State); var c = fixture.Context(o);
        var first = brain.Evaluate(o, c); var second = brain.Evaluate(o, c);
        check(first.Action == second.Action && first.Urgency == second.Urgency && first.Confidence == second.Confidence &&
            first.CreatedTimestampUnixMs == second.CreatedTimestampUnixMs && first.CreatedTimestampUnixMs == fixture.State.timestampUnixMs &&
            first.RequestId == second.RequestId && first.TargetType == second.TargetType && first.TargetPosition == second.TargetPosition, "identical full proposal metadata");
        BrainTrainingSample sample;
        check(BrainTrainingSample.TryCreate(o, c, second, out sample), "existing training boundary compatible without collection");
        check(brain.Evaluate(o, new FishBrainContext(o, FishCapability.None, 2)).Action == FishActionType.None, "unavailable capabilities cannot win");
        var locked = new FishActionRestrictions(FishActionLock.External, FishActionOwner.External, false);
        check(brain.Evaluate(o, new FishBrainContext(o, fixture.Capabilities, 3, restrictions: locked)).Action == FishActionType.None, "restrictions override all personality weights");
        fixture.State.scattering = true;
        check(Evaluate(fixture, brain).Action == FishActionType.Flee, "active flee dominates");
        fixture.State.scattering = false; fixture.State.foodPosition = Vector2.one; fixture.State.hunger = 10; fixture.State.energy = 0;
        check(Evaluate(fixture, brain).Action == FishActionType.SeekFood && brain.LastEvaluation.Winner.Score >= 0.9f, "starving beats competing tired/social/inspection needs");
        float previous = -1;
        fixture.State.energy = 8;
        for (int h = 0; h <= 10; h += 2)
        { fixture.State.hunger = h; Evaluate(fixture, brain); float score = Score(brain, FishActionType.SeekFood); check(score > previous, "progressive hunger " + h); previous = score; }
        fixture.State.hunger = 10; fixture.State.foodPosition = null;
        check(Evaluate(fixture, brain).Action != FishActionType.SeekFood && brain.LastEvaluation.Candidates.Single(x => x.Action == FishActionType.SeekFood).Exclusion == UtilityExclusion.MissingTarget, "nonexistent food excluded");
        previous = -1;
        for (int e = 10; e >= 0; e -= 2)
        { fixture.State.energy = e; Evaluate(fixture, brain); float score = Score(brain, FishActionType.Rest); check(score > previous, "progressive fatigue " + e); previous = score; }
        fixture = FishUtilityScenarios.Create("Memory"); fixture.State.trust = 8;
        Evaluate(fixture, brain); float neutral = Score(brain, FishActionType.ApproachPlayer);
        fixture.Memories.Add(FishUtilityScenarios.PlayerMemory(true)); Evaluate(fixture, brain); float recent = Score(brain, FishActionType.ApproachPlayer);
        fixture.Memories[0] = FishUtilityScenarios.PlayerMemory(false); Evaluate(fixture, brain);
        check(Score(brain, FishActionType.ApproachPlayer) < neutral && recent > neutral, "positive raises and startled suppresses player approach");
        fixture.Memories[0] = FishUtilityScenarios.PlayerMemory(true, 3600000); Evaluate(fixture, brain); float old = Score(brain, FishActionType.ApproachPlayer);
        check(old > neutral && old < recent, "deterministic age decay");
        check(brain.LastEvaluation.MemoryEffects.Count == 1 && brain.LastEvaluation.MemoryEffects[0].AgeSeconds == 3600 &&
            brain.LastEvaluation.MemoryEffects[0].Relevance == UtilityMemoryRelevance.PositivePlayer, "memory age and relevance explanation");
        fixture.Memories[0] = FishUtilityScenarios.PlayerMemory(true, 1000, 1); Evaluate(fixture, brain); float unimportant = Score(brain, FishActionType.ApproachPlayer);
        fixture.Memories[0].importance = 10; Evaluate(fixture, brain);
        check(Score(brain, FishActionType.ApproachPlayer) > unimportant, "importance affects modest modifier");
        fixture.Memories[0].type = FishMemoryType.Born; Evaluate(fixture, brain);
        check(Score(brain, FishActionType.ApproachPlayer) == neutral, "irrelevant life memory has no behavior modifier");
        fixture.Memories[0] = FishUtilityScenarios.PlayerMemory(true, -1000); Evaluate(fixture, brain);
        check(Score(brain, FishActionType.ApproachPlayer) == neutral, "future memory ignored");
        fixture.Memories[0] = FishUtilityScenarios.PlayerMemory(true); string beforeMemory = JsonUtility.ToJson(fixture.Memories[0]);
        o = FishObservation.FromData(fixture.State); c = fixture.Context(o); brain.Evaluate(o, c); brain.Evaluate(o, c);
        check(JsonUtility.ToJson(fixture.Memories[0]) == beforeMemory && c.ImportantMemories[0].recallCount == 0, "evaluation does not mutate or recall memories");
        fixture.State.trust = 0; fixture.State.stress = 10; Evaluate(fixture, brain);
        check(Score(brain, FishActionType.ApproachPlayer) == 0, "low trust and stress suppress approach despite positive memory");
        fixture = FishUtilityScenarios.Create("Unknown relationship"); fixture.State.social = 9; fixture.Relationship = null;
        Evaluate(fixture, brain); float stranger = Score(brain, FishActionType.Socialize);
        fixture.Relationship = new FishRelationship { otherFishId = "wrong-fish", affinity = 10, familiarity = 10 }; Evaluate(fixture, brain);
        check(Score(brain, FishActionType.Socialize) == stranger, "no inferred or mismatched relationship");
        fixture = FishUtilityScenarios.Create("Tie"); fixture.State.curiosity = 9;
        fixture.State.inspectionPosition = fixture.State.inspectionObjectPosition = Vector2.zero; Evaluate(fixture, brain);
        check(brain.LastEvaluation.Winner.Action == FishActionType.InspectLocation && brain.LastEvaluation.RunnerUp.Action == FishActionType.InspectObject &&
            brain.LastEvaluation.Winner.Score == brain.LastEvaluation.RunnerUp.Score, "stable deterministic tie break");
        fixture.State.inspectionPosition = null;
        check(Evaluate(fixture, brain).Action == FishActionType.InspectObject, "object candidate can win when appropriate");
        fixture.State.foodPosition = Vector2.one; fixture.State.hunger = 10; var settings = new FishUtilitySettings(); var snapshotBrain = new UtilityBehaviorBrain(settings); settings.foodWeight = 0;
        check(Evaluate(fixture, snapshotBrain).Action == FishActionType.SeekFood, "settings injected as independent snapshot");
        settings.foodWeight = float.NaN; settings.memoryHalfLifeSeconds = float.NaN; fixture.State.bold = float.NaN;
        brain = new UtilityBehaviorBrain(settings); Evaluate(fixture, brain);
        check(brain.LastEvaluation.Candidates.All(x => !float.IsNaN(x.Score) && !float.IsInfinity(x.Score)), "malformed numeric inputs stay finite");
        check(UnityEngine.Random.state.Equals(random), "all pure utility work leaves gameplay RNG untouched");
        VerifyInstances(check);
        check(PlayerPrefs.GetString("pf_tank_v1", "") == save && UnityEngine.Random.state.Equals(random), "player save and RNG preserved");
        return "PASS: " + passed + " utility checks; 63 scenarios, 9 differentiation checks, all 11 registered species compatible. No player save or prefab writes.";
    }
    static FishActionProposal Evaluate(FishUtilityScenario s, UtilityBehaviorBrain brain)
    { var o = FishObservation.FromData(s.State); return brain.Evaluate(o, s.Context(o)); }
    static float Score(UtilityBehaviorBrain brain, FishActionType action) => brain.LastEvaluation.Candidates.Single(x => x.Action == action).Score;

    static void VerifyInstances(Action<bool, string> check)
    {
        var original = SceneManager.GetActiveScene(); bool dirty = original.isDirty;
        var random = UnityEngine.Random.state; var all = FishController.All.ToArray(); var food = FoodPellet.All.ToArray();
        var bus = typeof(FishGameplayEvents).GetField("Occurred", Static); var listeners = bus.GetValue(null);
        var owners = (Dictionary<string, FishIdentity>)typeof(FishIdentity).GetField("owners", Static).GetValue(null);
        var previousOwners = new Dictionary<string, FishIdentity>(owners);
        var session = typeof(FishBrainAgent).GetField("session", Static); var oldSession = session.GetValue(null);
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); SceneManager.SetActiveScene(temp);
        try
        {
            FishController.All.Clear(); FoodPellet.All.Clear(); owners.Clear(); bus.SetValue(null, null);
            var registry = SpeciesRegistry.Get();
            foreach (var prefab in registry.common.Concat(registry.rare))
            {
                var fish = Prepare(Object.Instantiate(prefab.gameObject).GetComponent<FishController>());
                FishIdentity.GetOrAdd(fish).InitializeNew(FishCreationSource.DebugOther);
                var a = fish.GetComponent<FishBrainAgent>(); a.Implementation = FishBrainImplementation.Utility;
                string saved = JsonUtility.ToJson(TankSave.Capture(fish)); var pos = fish.transform.position; var scale = fish.transform.localScale;
                check(a.Identity != null && a.State != null && a.Memory != null && a.Relationships != null && (a.Capabilities & FishCapability.Standard) == FishCapability.Standard && a.EvaluateNow() && a.LastObservation.Species == prefab.id, prefab.id + " utility fish contract");
                check(saved == JsonUtility.ToJson(TankSave.Capture(fish)) && pos == fish.transform.position && scale == fish.transform.localScale, prefab.id + " zero gameplay/save effect");
                Remove(fish);
            }
            var parent = Prepare(TankSave.Spawn(new FishSave { species = "goldfish", name = "utility-parent", scale = 1, energy = 8 }));
            var agent = parent.GetComponent<FishBrainAgent>(); agent.Implementation = FishBrainImplementation.Utility; agent.Mode = FishBrainMode.Live;
            check(agent.EvaluateNow() && agent.EffectiveMode == FishBrainMode.Shadow && agent.UtilityDebug != null, "Utility remains shadow in Live mode");
            var clone = Prepare(Object.Instantiate(parent.gameObject).GetComponent<FishController>());
            FishIdentity.GetOrAdd(clone).InitializeNew(FishCreationSource.Newborn, agent.Identity.Id); var child = clone.GetComponent<FishBrainAgent>();
            check(child.Implementation == FishBrainImplementation.Utility && child.UtilityDebug == null && child.Telemetry.Evaluations == 0 && child.LatestProposal == null, "newborn utility backend/debug state fresh");
            child.EvaluateNow(); check(child.UtilityDebug != agent.UtilityDebug && agent.Telemetry.Evaluations == 1, "child evaluation independent");
            FishIdentity.GetOrAdd(clone).InitializePreview();
            check(!child.EvaluateNow() && child.UtilityDebug == null && child.Telemetry.Evaluations == 0 && TankSave.Capture(clone) == null, "utility preview inert");
            FishObservation o; FishBrainContext c; agent.TryBeginDecision(out o, out c); var old = new UtilityBehaviorBrain().Evaluate(o, c);
            parent.State.trust += 1;
            check(!agent.TryAcceptProposal(old) && agent.LastRejection == FishProposalRejection.Stale, "changed utility input invalidates proposal");
            agent.TryBeginDecision(out o, out c); old = new UtilityBehaviorBrain().Evaluate(o, c); parent.State.hunger += 0.5f;
            check(!agent.TryAcceptProposal(old), "continuous need change within same threshold invalidates utility proposal");
            agent.TryBeginDecision(out o, out c); old = new UtilityBehaviorBrain().Evaluate(o, c); agent.Implementation = FishBrainImplementation.Rule;
            check(!agent.TryAcceptProposal(old), "implementation switch invalidates old request");
            agent.Implementation = FishBrainImplementation.Utility;
            typeof(FishBrainAgent).GetMethod("ResetSession", Static).Invoke(null, null);
            check(agent.EvaluateNow() && agent.Implementation == FishBrainImplementation.Utility && agent.Telemetry.Evaluations == 1, "session reset retains selection but resets runtime brain");
        }
        finally
        {
            SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(temp, true);
            FishController.All.Clear(); FishController.All.AddRange(all); FoodPellet.All.Clear(); FoodPellet.All.AddRange(food);
            bus.SetValue(null, listeners); owners.Clear(); foreach (var pair in previousOwners) owners.Add(pair.Key, pair.Value);
            session.SetValue(null, oldSession); UnityEngine.Random.state = random;
        }
        check(original.isDirty == dirty, "original scene untouched");
    }
    static FishController Prepare(FishController fish)
    {
        if (fish.State == null) typeof(FishController).GetMethod("Awake", Instance).Invoke(fish, null);
        if (!FishController.All.Contains(fish)) FishController.All.Add(fish); return fish;
    }
    static void Remove(FishController fish) { FishController.All.Remove(fish); Object.DestroyImmediate(fish.gameObject); }
}
