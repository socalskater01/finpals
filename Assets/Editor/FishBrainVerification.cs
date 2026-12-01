using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Uses temporary instances of exactly the registered species. Never edits prefabs,
// PlayerPrefs, or scene assets; all registries and event listeners are restored.
public static class FishBrainVerification
{
    const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
    [MenuItem("Tools/Tiny Tides/Verify Fish Brain Setup")]
    public static void VerifySetup() { Debug.Log(Run(true)); }
    [MenuItem("Tools/Tiny Tides/Verify Fish Brain")]
    public static void VerifyBrain() { Debug.Log(Run()); }

    public static string Run(bool setupOnly = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in Edit mode after compilation.");
        var original = SceneManager.GetActiveScene(); bool dirty = original.isDirty;
        string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var random = UnityEngine.Random.state;
        var all = FishController.All.ToArray(); var food = FoodPellet.All.ToArray();
        var bus = typeof(FishGameplayEvents).GetField("Occurred", Static); var listeners = bus.GetValue(null);
        var owners = (Dictionary<string, FishIdentity>)typeof(FishIdentity).GetField("owners", Static).GetValue(null);
        var previousOwners = new Dictionary<string, FishIdentity>(owners);
        var sessionField = typeof(FishBrainAgent).GetField("session", Static); var oldSession = sessionField.GetValue(null);
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        int passed = 0; var speciesIds = new List<string>();
        Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception("Brain verification: " + name); passed++; };
        try
        {
            FishController.All.Clear(); FoodPellet.All.Clear(); owners.Clear(); bus.SetValue(null, null);
            var registry = SpeciesRegistry.Get(); check(registry != null, "registry available");
            foreach (var prefab in registry.common.Concat(registry.rare))
            {
                check(prefab != null && !string.IsNullOrWhiteSpace(prefab.id), "registered prefab has species ID");
                check(!speciesIds.Contains(prefab.id), "unique registered species ID"); speciesIds.Add(prefab.id);
                check(prefab.GetComponent<FishController>() != null && prefab.GetComponent<FishState>() != null, prefab.id + " base fish contract");
                var fish = Prepare(Object.Instantiate(prefab.gameObject).GetComponent<FishController>());
                FishIdentity.GetOrAdd(fish).InitializeNew(FishCreationSource.DebugOther);
                var agent = fish.GetComponent<FishBrainAgent>();
                check(agent != null && agent.Identity != null && agent.State != null && agent.Memory != null && agent.Relationships != null, prefab.id + " initialized complete foundation");
                check((agent.Capabilities & FishCapability.Standard) == FishCapability.Standard, prefab.id + " standard capabilities");
                check(agent.EvaluateNow() && agent.LastObservation.FishId == agent.Identity.Id && agent.LastObservation.Species == prefab.id && agent.LatestProposal != null, prefab.id + " observation and proposal");
                Remove(fish);
            }
            if (!setupOnly) VerifyBehavior(check);
        }
        finally
        {
            SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(temp, true);
            FishController.All.Clear(); FishController.All.AddRange(all); FoodPellet.All.Clear(); FoodPellet.All.AddRange(food);
            bus.SetValue(null, listeners); owners.Clear(); foreach (var pair in previousOwners) owners.Add(pair.Key, pair.Value);
            sessionField.SetValue(null, oldSession); UnityEngine.Random.state = random;
        }
        check(PlayerPrefs.GetString("pf_tank_v1", "") == save && original.isDirty == dirty, "save and original scene untouched");
        return "PASS: " + passed + " brain checks; " + speciesIds.Count + " registered prefabs: " + string.Join(", ", speciesIds) + ". No player save writes or prefab edits.";
    }

    static void VerifyBehavior(Action<bool, string> check)
    {
        var fish = Spawn(); var a = fish.GetComponent<FishBrainAgent>();
        check(a.Mode == FishBrainMode.Shadow && a.DecisionInterval == 2, "default shadow and two seconds");
        var random = UnityEngine.Random.state;
        var saved = JsonUtility.ToJson(TankSave.Capture(fish)); var position = fish.transform.position; var rotation = fish.transform.rotation;
        check(a.EvaluateNow() && a.LatestProposal.Action == FishActionType.Explore, "ordinary explore");
        check(JsonUtility.ToJson(TankSave.Capture(fish)) == saved && fish.transform.position == position && fish.transform.rotation == rotation, "proposal has zero gameplay/save effect");
        check(UnityEngine.Random.state.Equals(random), "brain does not consume gameplay random state");
        check(a.LastContext.ImportantMemories.Count == 0 && a.LastContext.NearbyRelationship == null, "empty optional context safe");
        var pellet = new GameObject("Test food").AddComponent<FoodPellet>(); FoodPellet.All.Add(pellet);
        fish.State.hunger = 8; fish.State.energy = 1;
        check(a.EvaluateNow() && a.LatestProposal.Action == FishActionType.SeekFood && a.LatestProposal.TargetType == FishTargetType.Food, "hungry food takes precedence over low energy");
        FoodPellet.All.Remove(pellet); Object.DestroyImmediate(pellet.gameObject);
        check(a.EvaluateNow() && a.LatestProposal.Action == FishActionType.Rest, "low energy rest");
        Set(fish, "scatterTimer", 1f); fish.State.lastAction = "flee";
        check(a.EvaluateNow() && a.LatestProposal.Action == FishActionType.Flee, "observable flee");
        Set(fish, "scatterTimer", 0f); fish.State.lastAction = "explore"; fish.State.hunger = 0; fish.State.energy = 8;
        var caps = fish.gameObject.AddComponent<FishCapabilities>(); caps.available = FishCapability.Rest;
        check(a.EvaluateNow() && a.LatestProposal.Action == FishActionType.None && a.LatestProposal.Reason == FishReasonCode.CapabilityUnavailable, "rule refuses unavailable capability");
        a.SetBrain(new FixedBrain(FishActionType.Explore));
        check(!a.EvaluateNow() && a.LatestProposal == null, "agent rejects unavailable custom brain proposal");
        caps.available = FishCapability.Standard; a.SetBrain(null);
        check(a.EvaluateNow(), "replaceable implementation");
        a.Mode = FishBrainMode.Disabled; long before = a.TotalProposals;
        check(!a.EvaluateNow() && a.TotalProposals == before, "disabled cannot evaluate");
        a.Mode = FishBrainMode.Live; saved = JsonUtility.ToJson(TankSave.Capture(fish)); position = fish.transform.position;
        check(a.EvaluateNow() && a.EffectiveMode == FishBrainMode.Shadow && JsonUtility.ToJson(TankSave.Capture(fish)) == saved && fish.transform.position == position, "live is observation only");
        a.Mode = FishBrainMode.Shadow;
        FishObservation o; FishBrainContext c;
        a.TryBeginDecision(out o, out c); var old = new RuleBehaviorBrain().Evaluate(o, c);
        a.TryBeginDecision(out o, out c);
        check(!a.TryAcceptProposal(old), "superseded request rejected");
        var current = new RuleBehaviorBrain().Evaluate(o, c);
        check(a.TryAcceptProposal(current) && !a.TryAcceptProposal(current), "current result accepted only once");
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c); fish.State.energy = 1;
        check(!a.TryAcceptProposal(old), "changed needs invalidate future result"); fish.State.energy = 8;
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c); Set(fish, "courting", true);
        check(!a.TryAcceptProposal(old), "new action lock invalidates future result");
        check(a.EvaluateNow() && a.LatestProposal.Action == FishActionType.None && a.LastComparison == FishComparison.Unknown, "courtship locked and comparison unknown");
        Set(fish, "courting", false); Set(fish, "path", new[] { Vector2.zero });
        check(a.EvaluateNow() && a.LastContext.ActionLock == FishActionLock.Traversal && a.LastComparison == FishComparison.Unknown, "traversal not mislabeled explore");
        Set(fish, "path", null);
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c);
        Set(a, "requestStartedAt", Time.realtimeSinceStartupAsDouble - 10);
        check(!a.TryAcceptProposal(old), "expired result rejected");
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c); a.Mode = FishBrainMode.Disabled; a.Mode = FishBrainMode.Shadow;
        check(!a.TryAcceptProposal(old), "mode transition invalidates pending result");
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c); caps.available = FishCapability.None;
        check(!a.TryAcceptProposal(old), "changed capabilities invalidate result"); caps.available = FishCapability.Standard;
        a.TryBeginDecision(out o, out c);
        check(!a.TryAcceptProposal(new FishActionProposal(c, FishActionType.Explore, float.NaN, 1, FishReasonCode.Ordinary)), "invalid numeric proposal rejected");
        a.SetBrain(new ThrowingBrain()); check(!a.EvaluateNow() && a.LastError != null, "backend failure contained"); a.SetBrain(null);
        Set(fish, "resting", true); fish.State.lastAction = "explore";
        check(FishBehaviorComparison.ExistingAction(FishObservation.Capture(fish)) == FishObservedAction.Unknown, "conflicting evidence unknown"); Set(fish, "resting", false);
        a.EvaluateNow(); check(a.LastComparison == FishComparison.Match, "ordinary comparable match");
        fish.State.energy = 1; a.EvaluateNow(); check(a.LastComparison == FishComparison.Different, "different proposal counted without forcing controller state"); fish.State.energy = 8;
        check(a.TotalProposals == a.ComparableProposals + a.UnknownComparisons && a.ComparableProposals == a.MatchingProposals + a.DifferentProposals, "comparison counts consistent");
        for (int i = 0; i < 8; i++) FishGameplayEvents.Publish(new FishGameplayEvent(FishGameplayEventType.FishFed, a.Identity.Id));
        a.EvaluateNow(); check(a.LastContext.ImportantMemories.Count == 3 && a.Memory.Memories.Count == 8, "context bounded without truncating store");
        check(a.Memory.Memories.GetRecentMemories(8).All(m => m.recallCount == 0), "observation does not recall memories");
        var clone = Prepare(Object.Instantiate(fish.gameObject).GetComponent<FishController>());
        FishIdentity.GetOrAdd(clone).InitializeNew(FishCreationSource.Newborn, a.Identity.Id);
        var child = clone.GetComponent<FishBrainAgent>();
        check(child != a && child.TotalProposals == 0 && child.LatestProposal == null && child.LastContext == null && child.Identity.Id != a.Identity.Id, "newborn independent agent state");
        check(child.EvaluateNow() && child.TotalProposals == 1, "newborn can observe");
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c);
        check(!child.TryAcceptProposal(old), "another fish result rejected");
        Remove(clone);
        var record = JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(TankSave.Capture(fish))); string id = a.Identity.Id;
        Remove(fish); fish = Prepare(TankSave.Spawn(record)); a = fish.GetComponent<FishBrainAgent>();
        check(a.Identity.Id == id && a.Memory.Memories.Count == 8 && a.TotalProposals == 0 && a.EvaluateNow(), "save restores identity/history with fresh ephemeral brain");
        var preview = Prepare(TankSave.Spawn(record, preview: true)); var previewAgent = preview.GetComponent<FishBrainAgent>();
        check(previewAgent != null && !previewAgent.EvaluateNow() && previewAgent.TotalProposals == 0 && TankSave.Capture(preview) == null, "preview inert and not saved"); Remove(preview);
        a.TryBeginDecision(out o, out c); old = new RuleBehaviorBrain().Evaluate(o, c);
        for (int i = 0; i < 3; i++)
        {
            typeof(FishBrainAgent).GetMethod("ResetSession", Static).Invoke(null, null);
            check(!a.TryAcceptProposal(old) && a.TotalProposals == 0 && a.EvaluateNow() && a.TotalProposals == 1, "domain reload disabled session reset " + i);
        }
        double tick = Time.unscaledTimeAsDouble + 10;
        typeof(FishBrainAgent).GetMethod("Tick", Instance).Invoke(a, new object[] { tick }); before = a.TotalProposals;
        for (int i = 0; i < 100; i++) typeof(FishBrainAgent).GetMethod("Tick", Instance).Invoke(a, new object[] { tick + 0.1 });
        check(a.TotalProposals == before, "no frame-by-frame evaluation");
        typeof(FishBrainAgent).GetMethod("Tick", Instance).Invoke(a, new object[] { tick + 2.1 });
        check(a.TotalProposals == before + 1, "evaluation resumes on interval");
        a.DecisionInterval = 0; check(a.DecisionInterval == 1, "interval bounded"); a.DecisionInterval = 2;
        Object.DestroyImmediate(fish.GetComponent<FishMemoryComponent>());
        check(a.EvaluateNow() && a.LastContext.ImportantMemories.Count == 0 && a.Relationships == null, "missing optional memory safe");
        var bare = new GameObject("Incomplete fish").AddComponent<FishBrainAgent>();
        check(!bare.EvaluateNow(), "incomplete fish fails safely without creating identity");
        a.Mode = FishBrainMode.Disabled; a.DecisionInterval = 3;
        FishIdentity.GetOrAdd(fish).InitializeNew(FishCreationSource.DebugOther);
        check(a.Mode == FishBrainMode.Disabled && a.DecisionInterval == 3 && a.TotalProposals == 0 && !a.EvaluateNow(), "initialization preserves authored configuration and resets runtime state");
        Set(a, "decisionInterval", float.NaN);
        check(a.DecisionInterval == 2, "invalid serialized interval falls back safely");
        Remove(fish);
    }

    sealed class FixedBrain : IBehaviorBrain
    {
        readonly FishActionType action;
        public FixedBrain(FishActionType action) { this.action = action; }
        public FishActionProposal Evaluate(FishObservation o, FishBrainContext c) => new FishActionProposal(c, action, 0.5f, 1, FishReasonCode.Ordinary);
    }
    sealed class ThrowingBrain : IBehaviorBrain
    {
        public FishActionProposal Evaluate(FishObservation o, FishBrainContext c) { throw new InvalidOperationException("Test backend failure"); }
    }
    static FishController Spawn() => Prepare(TankSave.Spawn(new FishSave { species = "goldfish", name = "brain-test", scale = 1, hunger = 0, energy = 8 }));
    static FishController Prepare(FishController fish)
    {
        if (fish == null) throw new Exception("Spawn failed");
        if (fish.State == null) typeof(FishController).GetMethod("Awake", Instance).Invoke(fish, null);
        if (!FishController.All.Contains(fish)) FishController.All.Add(fish);
        return fish;
    }
    static void Remove(FishController fish) { FishController.All.Remove(fish); Object.DestroyImmediate(fish.gameObject); }
    static void Set(object target, string name, object value) { target.GetType().GetField(name, Instance).SetValue(target, value); }
}
