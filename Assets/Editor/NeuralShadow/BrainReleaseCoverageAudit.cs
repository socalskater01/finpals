using System;
using System.IO;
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
// real controller Updates, no TankSaver/currency/UI. Exercises only the five default guarded actions.
[InitializeOnLoad]
public static class BrainReleaseCoverageAudit
{
    static readonly string[] StringKeys = { "pf_tasks_day", "pf_tasks_ids", "pf_streak_last", "pf_tasks_bonus", "pf_tasks_fish0", "pf_tasks_fish1", "pf_tasks_fish2" };
    static readonly string[] IntKeys = { "pf_tasks_version", "pf_streak", "pf_shells", "pf_pearls", "pf_tasks_p0", "pf_tasks_p1", "pf_tasks_p2", "pf_tasks_target0", "pf_tasks_target1", "pf_tasks_target2" };
    const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    static UnityEngine.Random.State originalRandom;
    static bool injectFailure, injected, expanded, socialFocus;
    static string runName;
    static StreamWriter cases,allCases;
    public static string OutputRoot { get; private set; }="TrainingRuns/Phase11M/live";
    static long allCaptured;
    static StreamWriter pilotEvents; static bool safetyDone,restKillChecked;
    static readonly Dictionary<string,long> lastSequences=new Dictionary<string,long>();
    static NeuralInferenceSession auditSession, baselineSession; static readonly float[] baselineScores=new float[36];
    static readonly NeuralFeatureEncoder auditEncoder=new NeuralFeatureEncoder();
    static readonly UtilityBehaviorBrain auditTeacher=new UtilityBehaviorBrain();
    static readonly float[] auditFeatures=new float[398], auditLogits=new float[36];
    static long captured;
    static UtilityTeacherQuality lastQuality;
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
    static int phase, checks, errors, fed, startled, soothed, repeats, feedingSupplementPhase=-1;
    static bool running, background;
    static string originalSave, failure, output, telemetry;
    public static string Status => running ? "Running: " + Math.Max(0, EditorApplication.timeSinceStartup - started).ToString("F1") + "s; checks=" + checks : output ?? "Idle";
    // Optional Phase 7 fixture schedule only; default teacher verification is unchanged.
    public static bool DialogueQuietIntervals { get; set; }

    static BrainReleaseCoverageAudit()
    {
        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
        AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
        AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
    }

    [MenuItem("Tools/Tiny Tides/Run Guarded Neural BrainRelease Audit")]
    public static void Menu() { Begin(1200,true,false); }
    public static void Begin(double seconds = 360, bool expandedCapabilities = false, bool focusSocial = false, string runFolder = "live")
    {
        if (running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Run in idle Edit mode after compilation.");
        if(runFolder!="live" && !runFolder.StartsWith("preflight",StringComparison.Ordinal))throw new ArgumentException("Unknown run folder");
        OutputRoot="TrainingRuns/Phase11M/"+runFolder;
        originalRandom = UnityEngine.Random.state; injectFailure=false; injected=false; expanded=expandedCapabilities;socialFocus=focusSocial; runName="release";captured=allCaptured=0;lastSequences.Clear();
        if(File.Exists(OutputRoot+"/"+runName+"-cases.jsonl"))throw new InvalidOperationException("Run already captured; choose a new audit output directory before rerunning.");
        System.IO.Directory.CreateDirectory(OutputRoot);
        safetyDone=restKillChecked=false; FinpalsBrainReleaseLock.Verify(false);UtilityTeacherFreeze.Verify();BrainReleaseAdmissionVerification.Run();BrainReleaseGateVerification.Run();
        originalScenes = EditorSceneManager.GetSceneManagerSetup();
        if (originalScenes.Any(s => string.IsNullOrEmpty(s.path)) || Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount)
            .Any(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)) throw new InvalidOperationException("Save open scenes before running the isolated harness.");
        originalSave = PlayerPrefs.GetString("pf_tank_v1", "");
        background = Application.runInBackground; Application.runInBackground = true;
        strings.Clear(); ints.Clear(); absent.Clear();
        foreach (string key in StringKeys) { if (!PlayerPrefs.HasKey(key)) absent.Add(key); strings[key] = PlayerPrefs.GetString(key, ""); }
        foreach (string key in IntKeys) { if (!PlayerPrefs.HasKey(key)) absent.Add(key); ints[key] = PlayerPrefs.GetInt(key, 0); }
        Array.Clear(actions, 0, actions.Length); Array.Clear(qualities, 0, qualities.Length); observed.Clear(); fish.Clear();
        checks = errors = fed = startled = soothed = 0; phase = -1; feedingSupplementPhase=-1; failure = null; output = null; telemetry = null;
        DialogueQuietIntervals = false;
        duration = Math.Max(30, Math.Min(1800, seconds)); running = true; started = EditorApplication.timeSinceStartup;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static void OnPlayState(PlayModeStateChange state)
    {
        if (!running) return;
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            NeuralLivePilot.Enabled=false;CapturePilot();BrainReleaseDiagnostics.Close();
            pilotEvents?.Dispose();pilotEvents=null;
            System.IO.File.WriteAllText(OutputRoot+"/pilot-telemetry.json",JsonConvert.SerializeObject(NeuralLivePilot.Telemetry,Formatting.Indented));
            CaptureAll();
            if(allCaptured!=FishNeuralShadow.Telemetry.succeeded)failure="Missing scheduled neural records";
            allCases?.Flush();allCases?.Dispose();allCases=null;
            telemetry = BrainShadowReport.LiveStatistics();
            cases?.Flush();cases?.Dispose();cases=null;auditSession?.Dispose();auditSession=null;baselineSession?.Dispose();baselineSession=null;
            var records=FishNeuralShadow.Snapshot();
            System.IO.File.WriteAllText(OutputRoot+"/play-"+runName+"-telemetry.json",JsonConvert.SerializeObject(new { fishCount=fish.Count, duration, captured, allCaptured, expanded, telemetry=FishNeuralShadow.Telemetry,records },Formatting.Indented));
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
        Check(NeuralLivePilot.Enabled&&NeuralLivePilot.ExplorePilotEnabled&&!NeuralLivePilot.InspectObjectPilotEnabled&&NeuralLivePilot.SeekFoodPilotEnabled&&!NeuralLivePilot.ApproachPlayerPilotEnabled&&!NeuralLivePilot.SocializePilotEnabled,"runtime starts five promoted actions with both candidates disabled");
        File.WriteAllText(OutputRoot+"/promotion-startup.json",JsonConvert.SerializeObject(new {promotedDefault=NeuralLivePilot.Enabled,explore=NeuralLivePilot.ExplorePilotEnabled,inspectObject=NeuralLivePilot.InspectObjectPilotEnabled,seekFood=NeuralLivePilot.SeekFoodPilotEnabled,approachPlayer=NeuralLivePilot.ApproachPlayerPilotEnabled,socialize=NeuralLivePilot.SocializePilotEnabled}));
        NeuralLivePilot.ResetSession(); // Isolate setup and controlled tests.
        pilotEvents=new StreamWriter(OutputRoot+"/pilot-events.jsonl",false);
        cases=new StreamWriter(OutputRoot+"/"+runName+"-cases.jsonl",false);
        allCases=new StreamWriter(OutputRoot+"/all-records.jsonl",false);
        auditSession=new NeuralInferenceSession();baselineSession=new NeuralInferenceSession();
        new GameObject("Verification light").AddComponent<Light>().type=LightType.Directional;
        var camera = new GameObject("Shadow verification camera").AddComponent<Camera>();
        camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 5; camera.transform.position = new Vector3(0, 0, -10);
        environment = new GameObject("Shadow verification environment").AddComponent<TankEnvironment>();
        environment.reef = new GameObject("Observed reef").transform; environment.reef.position = new Vector3(-4, -3, 0);
        environment.bubbles = new GameObject("Observed bubbles").transform; environment.bubbles.position = new Vector3(4, -3, 0);
        new GameObject("Observed generic decoration").AddComponent<Decoration>();
        manager = new GameObject("Read-only player provider").AddComponent<TankManager>();
        manager.logStateSentences = false; manager.enabled = true; manager.foodPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food.prefab"); BrainReleaseCoverage.Setup(manager);BrainReleaseFoodCoverage.Setup();BrainReleaseInteractionCoverage.Setup();
        foreach (var spec in SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare))
        {
            int i = fish.Count;
            var f = TankSave.Spawn(new FishSave { species = spec.id, name = "Shadow " + spec.id, scale = 1,
                x = (i % 5 - 2) * 2, y = i / 5 - 1, energy = 10, stage = 2, trust = 1+(i*2)%10, bold = 1+(i*7)%10, social = 1+(i*5)%10, curiosity = 1+(i*3)%10 });
            bool unprofiled=f.GetComponent<FishCapabilities>()==null;NeuralLivePilot.EnsurePromotedCapabilities(f);
            if(unprofiled)Check((FishCapabilities.Query(f)&FishCapability.InspectLocation)!=0,"unprofiled persistent fish receives promoted InspectLocation capability");
            var capability = f.GetComponent<FishCapabilities>() ?? f.gameObject.AddComponent<FishCapabilities>();
            if(socialFocus){f.State.social=10;f.State.curiosity=0;f.State.bold=0;f.State.stress=0;}
            capability.available = FishCapability.Standard|FishCapability.InspectLocation;
            var agent = f.GetComponent<FishBrainAgent>(); // Retain the prefab brain implementation.
            // Retain the prefab observer mode and cadence.
            fish.Add(f);
        }
        // Explicit test relationships, never inferred from distance.
        for (int i = 0; i < fish.Count; i++)
        {
            var memory = fish[i].GetComponent<FishMemoryComponent>();
            memory.Relationships.Restore(new FishRelationship { otherFishId = fish[(i + 1) % fish.Count].GetComponent<FishIdentity>().Id, affinity = i%3==0?8:2, familiarity = 8, rivalry=i%3==1?8:0 });
        }
        BrainReleaseMemoryScenarios.Initialize(fish);BrainReleaseInteractionCoverage.Initialize(fish);BrainReleasePersistence.Verify(fish);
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
    static void RunControlled()
    {
        var profiles=fish.Select(f=>f.GetComponent<FishCapabilities>()).ToArray();
        var saved=profiles.Select(p=>p.available).ToArray();
        try
        {
            foreach(var profile in profiles)profile.available=UtilityTeacherReport.All;
            BrainReleaseSafetyVerification.Run(fish[0]);BrainReleaseFoodSafetyVerification.Run(fish[0]);BrainReleaseTargetSafetyVerification.Run(fish[0]);BrainReleaseCompletionVerification.Run(fish[0]);BrainReleaseMemoryVerification.Run(fish[0]);BrainReleasePartnerVerification.Run(fish);
        }
        finally { for(int i=0;i<profiles.Length;i++)profiles[i].available=saved[i]; }
    }
    static void Tick()
    {
        if (!running || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
        double now = EditorApplication.timeSinceStartup;
        if (now < nextSample) return; nextSample = now + 1;
        try
        {
            if(!safetyDone) { RunControlled();safetyDone=true;NeuralLivePilot.ResetSession();FishNeuralShadow.ResetSession();started=now=EditorApplication.timeSinceStartup;nextSample=now+1;BrainReleaseDiagnostics.Start();BrainReleaseFoodCoverage.StartClock();NeuralLivePilot.SocializePilotEnabled=false;NeuralLivePilot.SeekFoodPilotEnabled=true;NeuralLivePilot.ExplorePilotEnabled=true;NeuralLivePilot.InspectObjectPilotEnabled=false;NeuralLivePilot.Enabled=true;BrainReleaseInteractionCoverage.StartClock(); }
            if(injectFailure && !injected && now-started>20){FishNeuralShadow.FailNextInferenceForVerification();injected=true;}
            NeuralLivePilot.Enabled=(now-started)%240<10 || (now-started)%240>=12;
            BrainReleaseCoverage.AdvancePlacement(now-started);
            if(!restKillChecked && now-started>=891.6 && fish.Count(f=>NeuralLivePilot.ActiveAction(f)==2)>=3)
            {
                var beforeActions=fish.Select(f=>NeuralLivePilot.ActiveAction(f)).ToArray();
                NeuralLivePilot.Enabled=false;int activeAfterKill=NeuralLivePilot.ActiveCount;
                Check(activeAfterKill==0,"kill switch immediately releases active Rest leases");
                File.WriteAllText(OutputRoot+"/kill-switch-check.json",JsonConvert.SerializeObject(new {elapsed=now-started,beforeActions,activeAfterKill}));
                restKillChecked=true;NeuralLivePilot.Enabled=true;
            }
            // A real-time healthy opening gives the user time for actual mouse holds.
            // Subsequent priority phases still run at normal time for the full soak.
            int nextPhase = (int)((now-started)/30);
            if (phase != nextPhase) { phase = nextPhase; ChangePhase(DialogueQuietIntervals &&
                ((phase >= 18 && phase < 30) || (phase >= 42 && phase < 54)) ? 0 : phase%8); }
            // A real, distant pellet gives the controller time to initiate a food
            // continuation after the scheduled near-mouth feeding has finished.
            if(phase%8==1 && (now-started)%30>=15 && feedingSupplementPhase!=phase)
            {
                feedingSupplementPhase=phase;var subject=fish[0];subject.State.hunger=10;subject.State.energy=8;
                var pellet=new GameObject("Phase11M distant coverage food").AddComponent<FoodPellet>();
                pellet.transform.position=new Vector3(subject.transform.position.x<0?5:-5,0,0);
                File.AppendAllText(OutputRoot+"/feeding-supplement.jsonl",JsonConvert.SerializeObject(new{phase,elapsed=now-started,fishId=subject.GetComponent<FishIdentity>().Id,foodPosition=new[]{pellet.transform.position.x,pellet.transform.position.y,pellet.transform.position.z}})+"\n");
            }
            foreach (var f in fish)
            {
                if(!f.isActiveAndEnabled)continue;
                var a = f.GetComponent<FishBrainAgent>();
                BrainReleaseInteractionCoverage.BeforeProbe(f,phase); string before = JsonUtility.ToJson(TankSave.Capture(f)); var pos = f.transform.position;
                var random = UnityEngine.Random.state;
                Check(a.EvaluateNow(), "shadow evaluation accepted for " + f.name);
                var driver=Object.FindFirstObjectByType<NeuralShadowDriver>();
                Check(driver!=null && Object.FindObjectsByType<NeuralShadowDriver>(FindObjectsSortMode.None).Length==1,"one session driver");
                var accepted=a.LatestProposal;driver.Poll();long neuralCount=FishNeuralShadow.Telemetry.succeeded;driver.Poll();
                Check(object.ReferenceEquals(accepted,a.LatestProposal)&&neuralCount==FishNeuralShadow.Telemetry.succeeded,"neural observer cannot replace proposal; duplicate polls ignored");
                Check(before == JsonUtility.ToJson(TankSave.Capture(f)) && pos == f.transform.position && UnityEngine.Random.state.Equals(random), "evaluation leaves state/memory/position/RNG unchanged");
                CaptureCase(a);
                Check(before == JsonUtility.ToJson(TankSave.Capture(f)) && UnityEngine.Random.state.Equals(random),"capture leaves state/memory/RNG unchanged");
                Check(a.EffectiveMode == FishBrainMode.Shadow && a.LastError == null, "teacher observer and no brain error");
                var o = a.LastObservation;
                if (a.LatestProposal.Action == FishActionType.InspectObject || a.LatestProposal.Action == FishActionType.InspectLocation)
                    Check(a.LatestProposal.TargetObject != null && a.LatestProposal.TargetObject.IsValid &&
                        o.Objects.Any(x => x.RuntimeId == a.LatestProposal.TargetObject.RuntimeId && x.Position == a.LatestProposal.TargetPosition), "observed typed inspection target");
                var bus = typeof(FishGameplayEvents).GetField("Occurred", PrivateStatic).GetValue(null) as Delegate;
                Check(bus != null && bus.GetInvocationList().Count(x => x.Method.DeclaringType == typeof(FishMemoryRecorder)) == 1 &&
                    bus.GetInvocationList().Count(x => x.Method.DeclaringType == typeof(BrainReleaseCoverageAudit)) == 1, "single recorder and harness subscription");
                Check(o.NearbyFish.Count <= 3 && o.Objects.Count <= 12 && o.Objects.All(x => x.IsValid), "bounded valid runtime providers");
                Check(o.NearbyFish.All(x => x.FishId != o.FishId) && o.NearbyFish.Select(x => x.FishId).Distinct().Count() == o.NearbyFish.Count, "unique neighboring identities");
                Check(o.Conditions.Population == FishController.All.Count && !o.Conditions.AlgaeCoverage.HasValue, "truthful population and unknown upkeep");
                Check(!o.Player.PositionValid || o.Player.Interacting, "player position requires interaction"); BrainReleaseCoverage.CheckMemory(f);
                Check(PlayerPrefs.GetString("pf_tank_v1", "") == originalSave, "saved tank untouched");
                actions[(int)a.LatestProposal.Action]++; qualities[(int)lastQuality]++;
                observed.Add(o.DayPhase.ToString()); observed.Add(FishBehaviorComparison.Classify(o).ToString());
            }
            Check(!NeuralLivePilot.SocializePilotEnabled && !NeuralLivePilot.ApproachPlayerPilotEnabled && !NeuralLivePilot.InspectObjectPilotEnabled && NeuralConfidenceGate.MinimumActionProbability==0.99,"frozen default gates and opt-in configuration");
            CaptureAll();CapturePilot();BrainReleaseDiagnostics.Check();
            Check(NeuralLivePilot.Telemetry.invalidActions==0 && NeuralLivePilot.Telemetry.priorityViolations==0,"no invalid live actions or priority violations");
            if (now - started >= duration) { Check(duration<240||(NeuralLivePilot.Telemetry.byAction[4]>0&&new[]{1,2,3,7}.All(x=>NeuralLivePilot.Telemetry.byAction[x]>0)),"all five default guarded actions executed");Check(NeuralLivePilot.Telemetry.byAction[5]==0&&NeuralLivePilot.Telemetry.byAction[6]==0&&NeuralLivePilot.Telemetry.byAction[8]==0,"all opt-in actions remained disabled");Check(NeuralLivePilot.Telemetry.stuckTimeouts==0 && NeuralLivePilot.Telemetry.droppedLogs==0,"no stuck leases or dropped logs");EditorApplication.isPlaying = false; }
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
                f.State.energy=10;f.State.hunger=0;f.State.stress=0;
                f.State.CalmTouch(1);
                FishGameplayEvents.Emit(FishGameplayEventType.FishSoothed, f);
            }
        if (stage == 5) foreach (var f in fish) f.EnterCourtship();
        if (stage == 6) foreach (var f in fish) f.SwimPath(new[] { new Vector2(-5, 3), new Vector2(5, 3) }, 0.6f, null);
    }

    static int Slot(FishObservation o,FishActionProposal p)
    {
        if(p.TargetType==FishTargetType.Food||p.TargetType==FishTargetType.Player)return 0;
        if(p.TargetType==FishTargetType.Fish)return o.NearbyFish.ToList().FindIndex(x=>x.FishId==p.TargetFishId);
        if(p.TargetObject!=null)return o.Objects.ToList().FindIndex(x=>x.RuntimeId==p.TargetObject.RuntimeId);
        return -1;
    }
    static void CaptureCase(FishBrainAgent agent)
    {
        var o=agent.LastObservation;var c=agent.LastContext;
        var live=FishNeuralShadow.Snapshot().LastOrDefault(x=>x.fishId==o.FishId&&x.sequence==c.Sequence);
        Check(live!=null,"accepted request captured by production shadow path");
        auditEncoder.Encode(o,c,auditFeatures);auditSession.Infer(auditFeatures,auditLogits);
        var baseline=auditSession.Resolver.Decode(auditFeatures,auditLogits);
        baselineSession.Infer(auditFeatures,baselineScores);var promoted=SocializeTieResolver.Resolve(o,baselineSession.Resolver.Decode(auditFeatures,baselineScores),baselineScores);var promotedValid=NeuralActionValidityGate.Apply(o,c,auditFeatures,promoted,out _);var promotedConfident=NeuralConfidenceGate.Apply(promotedValid,baselineScores,out _,out _,out _);
        bool promotedSocialSafe=promotedConfident.action==6 && SocialPartnerGate.Failure(agent.GetComponent<FishController>(),o,o.NearbyFish[promotedConfident.target].FishId,out _,out _)==null && SocialAdmissionGate.Failure(o,o.NearbyFish[promotedConfident.target].FishId)==null;
        var raw=SocializeTieResolver.Resolve(o,baseline,auditLogits);
        var valid=NeuralActionValidityGate.Apply(o,c,auditFeatures,raw,out var gateReason);
        var confident=NeuralConfidenceGate.Apply(valid,auditLogits,out var confidenceReason,out double probability,out double probabilityMargin);
        var d=NeuralLiveEligibility.Apply(confident,out var eligibilityReason); bool candidateSocialSafe=d.action==6 && SocialPartnerGate.Failure(agent.GetComponent<FishController>(),o,o.NearbyFish[d.target].FishId,out _,out _)==null && SocialAdmissionGate.Failure(o,o.NearbyFish[d.target].FishId)==null;
        Check(d.action!=6||NeuralLivePilot.SocializePilotEnabled,"Socialize only opt-in");
        Check(confident.action==live.confidenceAction && confident.target==live.confidenceTarget && eligibilityReason==live.eligibilityReason,"eligibility replay matches");
        Check(confident.action==6 || (d.action==confident.action && d.target==confident.target),"other actions unchanged by eligibility");
        Check(valid.action==live.validityAction && valid.target==live.validityTarget && confidenceReason==live.confidenceReason && Math.Abs(probability-live.actionProbability)<1e-12,"confidence gate replay matches");
        Check(d.social==valid.social && d.location==valid.location && d.obj==valid.obj,"confidence gate preserves heads");
        Check(confidenceReason!=NeuralConfidenceReason.None || (confident.action==valid.action && confident.target==valid.target),"high-confidence predictions unchanged");
        Check(NeuralActionValidityGate.Validate(o,c,auditFeatures,d)==NeuralGateReason.None,"valid accepted neural pair");
        Check(raw.action==live.rawNeuralAction && raw.target==live.rawNeuralTarget && gateReason==live.gateReason,"raw prediction and gate telemetry match");
        Check(d.action!=6||SocializeTieResolver.Eligible(o,d.target),"valid final Socialize target");
        Check(d.location==baseline.location&&d.obj==baseline.obj,"other heads unchanged");
        Check(d.action==live.neuralAction&&d.target==live.neuralTarget,"audit replay matches production inference");
        var teacher=auditTeacher.Evaluate(o,c);var evaluation=auditTeacher.LastEvaluation;lastQuality=evaluation.Quality;
        Check((int)teacher.Action==live.teacherAction,"teacher action replay matches");
        int teacherSlot=Slot(o,teacher),action=(int)teacher.Action;
        int head=action==6?d.social:action==7?d.location:action==8?d.obj:action==3||action==5?(CanonicalTargetResolver.Eligible(auditFeatures,action,0)?0:-1):-1;
        var selected=evaluation.Candidates.FirstOrDefault(x=>(int)x.Action==d.action);
        var bytes=new byte[398*4];Buffer.BlockCopy(auditFeatures,0,bytes,0,bytes.Length);
        var row=new {
            run=runName,phase=phase%8,elapsed=EditorApplication.timeSinceStartup-started,fishId=o.FishId,species=o.Species,sequence=c.Sequence,timestampUnixMs=o.TimestampUnixMs,
            coverage=BrainReleaseCoverage.Measure(o,c,d,auditFeatures,phase), player=BrainReleaseCoverage.PlayerData(o.Player),record=live,promoted,promotedConfident,promotedSocialSafe,candidateSocialSafe,baseline=baseline,rawNeural=raw,validityNeural=valid,confidenceNeural=confident,eligibilityReason=eligibilityReason.ToString(),confidenceReason=confidenceReason.ToString(),probability,probabilityMargin,gateReason=gateReason.ToString(),neural=d,teacherAction=action,teacherTargetSlot=teacherSlot,conditionalTargetSlot=head,
            quality=evaluation.Quality.ToString(),margin=evaluation.Margin,winnerUtility=evaluation.WinningUtility,runnerUpUtility=evaluation.RunnerUpUtility,
            neuralTeacherUtility=selected?.Score??0,neuralTeacherExclusion=selected?.Exclusion.ToString()??"Abstain",eligible=evaluation.EligibleActionCount,
            candidates=evaluation.Candidates.Select(x=>new { action=(int)x.Action,eligible=x.Eligible,score=x.Score,exclusion=x.Exclusion.ToString() }).ToArray(),
            stats=new[]{o.Hunger,o.Energy,o.Stress,o.Curiosity,o.Bold,o.Social,o.Trust},day=o.DayPhase.ToString(),stage=o.LifeStage.ToString(),zone=o.Zone.ToString(),
            flags=new[]{o.IsScattering,o.IsCourting,o.IsOnPath,o.IsSleepy,o.IsResting,o.IsFeeding},actionLock=c.ActionLock.ToString(),capabilities=(int)c.Capabilities,
            nearestRelationship=c.NearbyRelationship,
            nearby=o.NearbyFish.Select(x=>new {id=x.FishId,distance=x.Distance,available=x.Available,relationship=x.Relationship}).ToArray(),
            objects=o.Objects.Select(x=>new {id=x.RuntimeId,category=x.Category.ToString(),distance=x.Distance,interactable=x.Interactable}).ToArray(),
            memories=c.ImportantMemories.Select(x=>new {id=x.memoryId,type=x.type.ToString(),valence=x.valence.ToString(),category=x.category.ToString(),importance=x.importance,ageMs=Math.Max(0,o.TimestampUnixMs-x.timestampUnixMs)}).ToArray(),
            memoryEffects=evaluation.MemoryEffects.Select(x=>new {relevance=x.Relevance.ToString(),age=x.AgeSeconds,influence=x.SignedInfluence}).ToArray(),
            features=Convert.ToBase64String(bytes),logits=(float[])auditLogits.Clone()
        };
        cases.WriteLine(JsonConvert.SerializeObject(row));captured++;
        if(captured%110==0)cases.Flush();
    }

    static void CapturePilot()
    {
        foreach(var e in NeuralLivePilot.DrainEvents())pilotEvents?.WriteLine(JsonConvert.SerializeObject(e));
        pilotEvents?.Flush();
    }
    static void CaptureAll()
    {
        if(allCases==null)return;
        foreach(var r in FishNeuralShadow.Snapshot())
        {
            if(lastSequences.TryGetValue(r.fishId,out long seq) && r.sequence<=seq)continue;
            if(seq!=0 && r.sequence!=seq+1)throw new Exception("Neural record sequence gap");
            lastSequences[r.fishId]=r.sequence;
            allCases.WriteLine(JsonConvert.SerializeObject(r));allCaptured++;
        }
        allCases.Flush();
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
                if(duration>=240)Check(fed > 0 && startled > 0, "actual feeding and scatter exercised");
                if (duration >= 240) Check(soothed > 0 && new[] { "Day", "Night", "Rest", "Courtship", "ScriptedTraversal" }.All(observed.Contains), "extended controller coverage");
                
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
            b.AppendLine("PHASE 11M LIVE DISAGREEMENT AUDIT â€” isolated actual-controller Play run " + (++repeats));
            b.AppendLine("Duration requested=" + duration + " seconds; species=" + fish.Count + "; checks=" + checks + "; runtime errors=" + errors);
            b.AppendLine("Capability profile: "+runName+". All test changes are on disposable instances. Default 2s agents plus 1s explicit audit probes; distribution below counts probes only.");
            b.AppendLine((soothed > 0 ? "Player calm action endpoints exercised. " : "Short run did not reach the calm-action phase. ") +
                "Actual Editor mouse coverage is recorded separately in input.jsonl; no hardware touch/device certification claimed.");
            b.AppendLine("Confirmed gameplay events: fed=" + fed + "; startled=" + startled + "; soothed=" + soothed);
            b.AppendLine("Observed actual controller states/day phases: " + string.Join(", ", observed.OrderBy(x => x)));
            for (int i = 0; i < actions.Length; i++) b.AppendLine(((FishActionType)i) + "=" + actions[i]);
            for (int i = 0; i < qualities.Length; i++) b.AppendLine(((UtilityTeacherQuality)i) + "=" + qualities[i]);
            b.AppendLine(failure == null && errors == 0 ? "PASS. Saved tank unchanged; task/wallet preferences restored; original scene restored." : "FAIL: " + failure);
            b.AppendLine(telemetry);
            output = b.ToString();
            System.IO.Directory.CreateDirectory(OutputRoot);
            System.IO.File.WriteAllText(OutputRoot+"/play-"+runName+".txt", output);
        }
        finally { NeuralLivePilot.Enabled=false;pilotEvents?.Dispose();pilotEvents=null; allCases?.Dispose();allCases=null;lastSequences.Clear();BrainReleaseCoverage.Close();BrainReleaseFoodCoverage.Close();BrainReleaseInteractionCoverage.Close();cases?.Dispose();cases=null;auditSession?.Dispose();auditSession=null;baselineSession?.Dispose();baselineSession=null;FishNeuralShadow.ResetSession();NeuralLivePilot.ResetSession();running = false; DialogueQuietIntervals = false; fish.Clear(); }
    }
}









