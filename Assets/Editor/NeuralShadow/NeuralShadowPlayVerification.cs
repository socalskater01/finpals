using System;
using Finpals.NeuralShadow;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicitly invoked Editor harness. Unsaved empty scene, real registered fish prefabs,
// real controller Updates, no TankSaver/currency/UI. Never installs a brain executor.
[InitializeOnLoad]
public static class NeuralShadowPlayVerification
{
    static readonly string[] StringKeys = { "pf_tasks_day", "pf_tasks_ids", "pf_streak_last", "pf_tasks_bonus", "pf_tasks_fish0", "pf_tasks_fish1", "pf_tasks_fish2" };
    static readonly string[] IntKeys = { "pf_tasks_version", "pf_streak", "pf_shells", "pf_pearls", "pf_tasks_p0", "pf_tasks_p1", "pf_tasks_p2", "pf_tasks_target0", "pf_tasks_target1", "pf_tasks_target2" };
    const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    static UnityEngine.Random.State originalRandom;
    static bool injectFailure, injected;
    static SceneSetup[] originalScenes;
    static readonly List<FishController> fish = new List<FishController>();
    static readonly Dictionary<string, string> strings = new Dictionary<string, string>();
    static readonly Dictionary<string, int> ints = new Dictionary<string, int>();
    static readonly HashSet<string> absent = new HashSet<string>();
    static readonly long[] actions = new long[9], qualities = new long[3];
    static readonly HashSet<string> observed = new HashSet<string>();
    static TankEnvironment environment;
    static TankManager manager;
    static double started, nextSample, duration;
    static int phase, checks, errors, fed, startled, soothed, repeats;
    static bool running, background;
    static string originalSave, failure, output, telemetry;
    public static string Status => running ? "Running: " + Math.Max(0, EditorApplication.timeSinceStartup - started).ToString("F1") + "s; checks=" + checks : output ?? "Idle";
    // Optional Phase 7 fixture schedule only; default teacher verification is unchanged.
    public static bool DialogueQuietIntervals { get; set; }

    static NeuralShadowPlayVerification()
    {
        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
        AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
        AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
    }

    [MenuItem("Tools/Tiny Tides/Run Neural Shadow Play Verification")]
    public static void Menu() { Begin(90); }
    public static void Begin(double seconds = 90, bool failureTest = false)
    {
        if (running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in idle Edit mode after compilation.");
        originalRandom = UnityEngine.Random.state; injectFailure=failureTest; injected=false;
        originalScenes = EditorSceneManager.GetSceneManagerSetup();
        if (originalScenes.Any(s => string.IsNullOrEmpty(s.path)) || Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount)
            .Any(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)) throw new InvalidOperationException("Save open scenes before running the isolated harness.");
        originalSave = PlayerPrefs.GetString("pf_tank_v1", "");
        background = Application.runInBackground; Application.runInBackground = true;
        strings.Clear(); ints.Clear(); absent.Clear();
        foreach (string key in StringKeys) { if (!PlayerPrefs.HasKey(key)) absent.Add(key); strings[key] = PlayerPrefs.GetString(key, ""); }
        foreach (string key in IntKeys) { if (!PlayerPrefs.HasKey(key)) absent.Add(key); ints[key] = PlayerPrefs.GetInt(key, 0); }
        Array.Clear(actions, 0, actions.Length); Array.Clear(qualities, 0, qualities.Length); observed.Clear(); fish.Clear();
        checks = errors = fed = startled = soothed = 0; phase = -1; failure = null; output = null; telemetry = null;
        DialogueQuietIntervals = false;
        duration = Math.Max(30, Math.Min(600, seconds)); running = true; started = EditorApplication.timeSinceStartup;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        if (!running) return;
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            telemetry = BrainShadowReport.LiveStatistics();
            var records=FishNeuralShadow.Snapshot();
            System.IO.File.WriteAllText("TrainingRuns/Phase10D/play-"+(injectFailure?"failure":"normal")+"-telemetry.json",JsonConvert.SerializeObject(new { fishCount=fish.Count, duration, telemetry=FishNeuralShadow.Telemetry,records },Formatting.Indented));
            if(FishNeuralShadow.Telemetry.succeeded==0 || FishNeuralShadow.Telemetry.failures!=(injectFailure?1:0))failure="Unexpected inference success/failure counts";
            if(injectFailure && FishNeuralShadow.Telemetry.skipped==0)failure="No fail-safe skips observed";
            if (fish.Any(f => f != null && f.GetComponent<FishBrainAgent>().Telemetry.Rejected != 0)) failure = "Scheduled agent rejected a proposal.";
        }
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            try { Setup(); }
            catch (Exception e) { Fail(e); }
        }
        if (state == PlayModeStateChange.EnteredEditMode) Finish();
    }
    static void Setup()
    {
        new GameObject("Verification light").AddComponent<Light>().type=LightType.Directional;
        var camera = new GameObject("Shadow verification camera").AddComponent<Camera>();
        camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 5; camera.transform.position = new Vector3(0, 0, -10);
        environment = new GameObject("Shadow verification environment").AddComponent<TankEnvironment>();
        environment.reef = new GameObject("Observed reef").transform; environment.reef.position = new Vector3(-4, -3, 0);
        environment.bubbles = new GameObject("Observed bubbles").transform; environment.bubbles.position = new Vector3(4, -3, 0);
        new GameObject("Observed generic decoration").AddComponent<Decoration>();
        manager = new GameObject("Read-only player provider").AddComponent<TankManager>();
        manager.logStateSentences = false; manager.enabled = false; // Never consume user gestures during the disposable run.
        foreach (var spec in SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare))
        {
            int i = fish.Count;
            var f = TankSave.Spawn(new FishSave { species = spec.id, name = "Shadow " + spec.id, scale = 1,
                x = (i % 5 - 2) * 2, y = i / 5 - 1, energy = 10, stage = 2, trust = 8, bold = i % 2 == 0 ? 2 : 9, social = 9, curiosity = 9 });
            var capability = f.GetComponent<FishCapabilities>() ?? f.gameObject.AddComponent<FishCapabilities>();
            capability.available = UtilityTeacherReport.All;
            var agent = f.GetComponent<FishBrainAgent>(); agent.Implementation = FishBrainImplementation.Utility;
            agent.Mode = FishBrainMode.Shadow; agent.DecisionInterval = 1;
            fish.Add(f);
        }
        // Explicit test relationships, never inferred from distance.
        for (int i = 0; i < fish.Count; i++)
        {
            var memory = fish[i].GetComponent<FishMemoryComponent>();
            memory.Relationships.Restore(new FishRelationship { otherFishId = fish[(i + 1) % fish.Count].GetComponent<FishIdentity>().Id, affinity = 8, familiarity = 8 });
        }
        FishMemoryRecorder.EnsureSubscribed(); // Normally lazy until the first confirmed event.
        FishGameplayEvents.Occurred -= OnEvent; FishGameplayEvents.Occurred += OnEvent;
        Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        started = EditorApplication.timeSinceStartup; nextSample = started + 1;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
    }
    static void OnEvent(FishGameplayEvent e)
    {
        if (e.Type == FishGameplayEventType.FishFed) fed++;
        if (e.Type == FishGameplayEventType.FishStartled) startled++;
        if (e.Type == FishGameplayEventType.FishSoothed) soothed++;
    }
    static void OnLog(string condition, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; }
    static void Tick()
    {
        if (!running || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
        double now = EditorApplication.timeSinceStartup;
        if (now < nextSample) return; nextSample = now + 1;
        try
        {
            if(injectFailure && !injected && now-started>20){FishNeuralShadow.FailNextInferenceForVerification();injected=true;}
            int nextPhase = (int)((now - started) / 10);
            if (phase != nextPhase) { phase = nextPhase; ChangePhase(DialogueQuietIntervals &&
                ((phase >= 18 && phase < 30) || (phase >= 42 && phase < 54)) ? 0 : phase % 8); }
            foreach (var f in fish)
            {
                var a = f.GetComponent<FishBrainAgent>();
                string before = JsonUtility.ToJson(TankSave.Capture(f)); var pos = f.transform.position;
                var random = UnityEngine.Random.state;
                Check(a.EvaluateNow(), "shadow evaluation accepted for " + f.name);
                var driver=Object.FindFirstObjectByType<NeuralShadowDriver>();
                Check(driver!=null && Object.FindObjectsByType<NeuralShadowDriver>(FindObjectsSortMode.None).Length==1,"one session driver");
                var accepted=a.LatestProposal;driver.Poll();long neuralCount=FishNeuralShadow.Telemetry.succeeded;driver.Poll();
                Check(object.ReferenceEquals(accepted,a.LatestProposal)&&neuralCount==FishNeuralShadow.Telemetry.succeeded,"neural observer cannot replace proposal; duplicate polls ignored");
                Check(before == JsonUtility.ToJson(TankSave.Capture(f)) && pos == f.transform.position && UnityEngine.Random.state.Equals(random), "evaluation leaves state/memory/position/RNG unchanged");
                Check(a.EffectiveMode == FishBrainMode.Shadow && a.LastError == null, "no executor or brain error");
                var o = a.LastObservation;
                if (a.LatestProposal.Action == FishActionType.InspectObject || a.LatestProposal.Action == FishActionType.InspectLocation)
                    Check(a.LatestProposal.TargetObject != null && a.LatestProposal.TargetObject.IsValid &&
                        o.Objects.Any(x => x.RuntimeId == a.LatestProposal.TargetObject.RuntimeId && x.Position == a.LatestProposal.TargetPosition), "observed typed inspection target");
                var bus = typeof(FishGameplayEvents).GetField("Occurred", PrivateStatic).GetValue(null) as Delegate;
                Check(bus != null && bus.GetInvocationList().Count(x => x.Method.DeclaringType == typeof(FishMemoryRecorder)) == 1 &&
                    bus.GetInvocationList().Count(x => x.Method.DeclaringType == typeof(NeuralShadowPlayVerification)) == 1, "single recorder and harness subscription");
                Check(o.NearbyFish.Count <= 3 && o.Objects.Count <= 12 && o.Objects.All(x => x.IsValid), "bounded valid runtime providers");
                Check(o.NearbyFish.All(x => x.FishId != o.FishId) && o.NearbyFish.Select(x => x.FishId).Distinct().Count() == o.NearbyFish.Count, "unique neighboring identities");
                Check(o.Conditions.Population == fish.Count && !o.Conditions.AlgaeCoverage.HasValue, "truthful population and unknown upkeep");
                Check(!o.Player.PositionValid && !manager.ObservePlayer(f.transform.position).PositionValid, "inactive input never fabricates position");
                Check(PlayerPrefs.GetString("pf_tank_v1", "") == originalSave, "saved tank untouched");
                actions[(int)a.LatestProposal.Action]++; qualities[(int)a.UtilityDebug.Quality]++;
                observed.Add(o.DayPhase.ToString()); observed.Add(FishBehaviorComparison.Classify(o).ToString());
            }
            if (now - started >= duration) EditorApplication.isPlaying = false;
        }
        catch (Exception e) { Fail(e); }
    }
    static void ChangePhase(int stage)
    {
        foreach (var f in fish) { f.ExitCourtship(); f.CancelPath(); }
        environment.SetLight(stage != 3);
        if (stage == 0 || stage == 7)
            foreach (var f in fish) { f.State.hunger = 0; f.State.energy = 10; f.State.stress = 0; }
        if (stage == 1)
            foreach (var f in fish)
            {
                f.State.hunger = 10; f.State.energy = 8;
                var pellet = new GameObject("Disposable food").AddComponent<FoodPellet>();
                float side = f.GetComponent<SpriteRenderer>().flipX ? -1 : 1;
                pellet.transform.position = f.transform.position + Vector3.right * side * f.mouthOffset;
            }
        if (stage == 2) foreach (var f in fish) f.Scatter((Vector2)f.transform.position + Vector2.left);
        if (stage == 3) foreach (var f in fish) { f.State.hunger = 0; f.State.energy = 0; }
        if (stage == 4)
            foreach (var f in fish)
            {
                f.State.CalmTouch(1); f.ApproachPoint(Vector2.zero);
                FishGameplayEvents.Emit(FishGameplayEventType.FishSoothed, f);
            }
        if (stage == 5) foreach (var f in fish) f.EnterCourtship();
        if (stage == 6) foreach (var f in fish) f.SwimPath(new[] { new Vector2(-5, 3), new Vector2(5, 3) }, 0.6f, null);
    }
    static void Fail(Exception e) { failure = e.ToString(); EditorApplication.isPlaying = false; }
    static void BeforeReload() { if (running) { failure = "Interrupted by assembly reload; rerun required."; EditorApplication.isPlaying = false; } }
    static void Finish()
    {
        EditorApplication.update -= Tick; FishGameplayEvents.Occurred -= OnEvent; Application.logMessageReceived -= OnLog;
        try
        {
            // A failed coverage assertion must never skip preference/scene restoration.
            try
            {
                Check(PlayerPrefs.GetString("pf_tank_v1", "") == originalSave, "saved tank preserved on exit");
                Check(fed > 0 && startled > 0, "actual feeding and scatter exercised");
                if (duration >= 80) Check(soothed > 0 && new[] { "Day", "Night", "Rest", "Courtship", "ScriptedTraversal" }.All(observed.Contains), "extended controller coverage");
                if (duration >= 80) Check(actions[(int)FishActionType.InspectLocation] > 0 && actions[(int)FishActionType.InspectObject] > 0, "both targeted inspections observed during actual-controller run");
            }
            catch (Exception e) { failure = failure == null ? e.ToString() : failure + "\nExit coverage: " + e.Message; }
            foreach (var p in strings) { if (absent.Contains(p.Key)) PlayerPrefs.DeleteKey(p.Key); else PlayerPrefs.SetString(p.Key, p.Value); }
            foreach (var p in ints) { if (absent.Contains(p.Key)) PlayerPrefs.DeleteKey(p.Key); else PlayerPrefs.SetInt(p.Key, p.Value); }
            PlayerPrefs.Save();
            typeof(DailyTasks).GetField("current", PrivateStatic).SetValue(null, null);
            typeof(DailyTasks).GetField("loadedDay", PrivateStatic).SetValue(null, null);
            Application.runInBackground = background; UnityEngine.Random.state=originalRandom;
            EditorSceneManager.RestoreSceneManagerSetup(originalScenes);
            var b = new StringBuilder();
            b.AppendLine("NEURAL SHADOW VERIFICATION — isolated actual-controller Play run " + (++repeats));
            b.AppendLine("Duration requested=" + duration + " seconds; species=" + fish.Count + "; checks=" + checks + "; runtime errors=" + errors);
            b.AppendLine("All capabilities enabled only on disposable instances. Scheduled 1s agents plus 1s explicit probes; distribution below counts probes only.");
            b.AppendLine((soothed > 0 ? "Player calm action endpoints exercised. " : "Short run did not reach the calm-action phase. ") +
                "Hardware touch is NOT simulated. Provider gesture filtering covered by deterministic suite.");
            b.AppendLine("Confirmed gameplay events: fed=" + fed + "; startled=" + startled + "; soothed=" + soothed);
            b.AppendLine("Observed actual controller states/day phases: " + string.Join(", ", observed.OrderBy(x => x)));
            for (int i = 0; i < actions.Length; i++) b.AppendLine(((FishActionType)i) + "=" + actions[i]);
            for (int i = 0; i < qualities.Length; i++) b.AppendLine(((UtilityTeacherQuality)i) + "=" + qualities[i]);
            b.AppendLine(failure == null && errors == 0 ? "PASS. Saved tank unchanged; task/wallet preferences restored; original scene restored." : "FAIL: " + failure);
            b.AppendLine(telemetry);
            output = b.ToString();
            System.IO.Directory.CreateDirectory("TrainingRuns/Phase10D");
            System.IO.File.WriteAllText("TrainingRuns/Phase10D/play-"+(injectFailure?"failure":"normal")+".txt", output);
        }
        finally { running = false; DialogueQuietIntervals = false; fish.Clear(); }
    }
}
