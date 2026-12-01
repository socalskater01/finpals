using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Reuses the established disposable-fish/save-safe controller harness unchanged.
[InitializeOnLoad]
public static class FishDialoguePlayVerification
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static bool running, captured, returned, extended;
    static FishDialogueDirector director;
    static int checks, peak, errors, bubbleChecks;
    static long spoken;
    static string failure, save, pacingReport;
    static double next, started, playDuration;
    static long allocationSamples;
    static int evaluations;
    static readonly HashSet<string> lines = new HashSet<string>();
    static FishDialoguePlayVerification() { EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State; }
    public static string Status => running ? "Dialogue smoke running: checks=" + checks + "; lines=" + lines.Count : "Dialogue smoke complete: checks=" + checks + "; failure=" + failure;
    [MenuItem("Tools/Tiny Tides/Run Dialogue Play Smoke")]
    public static void Menu() { Begin(120); }
    public static void Begin(int seconds = 120)
    {
        UtilityTeacherFreeze.Verify();
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run after compilation in Edit mode.");
        checks = peak = errors = bubbleChecks = evaluations = 0; spoken = allocationSamples = 0; failure = null; pacingReport = ""; lines.Clear(); running = true; captured = false;
        save = PlayerPrefs.GetString("pf_tank_v1", "");
        extended = seconds >= 600; returned = false;
        playDuration = 0;
        UtilityShadowVerification.Begin(seconds);
        UtilityShadowVerification.DialogueQuietIntervals = extended;
    }
    static void State(PlayModeStateChange state)
    {
        if (!running) return;
        if (state == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += Setup;
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            playDuration = EditorApplication.timeSinceStartup - started;
            if (director != null) { spoken = director.SpokenCount; pacingReport = director.Telemetry.Report(); }
        }
        // Tick finalizes after the utility harness restores the scene. Scene restoration
        // can discard delayCall callbacks, so do not depend on delayCall for the report.
    }
    static void Setup()
    {
        if (!running || !EditorApplication.isPlaying) return;
        director = new GameObject("Dialogue smoke observer").AddComponent<FishDialogueDirector>();
        director.AllowBackgroundVerification = true;
        if (extended)
        {
            int index = 0;
            foreach (var f in FishController.All)
            {
                // Six explicit fixture tones, applied only to disposable test fish.
                int tone = index++ % 6;
                f.State.bold = tone == 1 ? 9 : tone == 2 ? 1 : 5;
                f.State.social = tone == 3 ? 9 : tone == 4 ? 1 : 5;
                f.State.curiosity = tone == 5 ? 9 : 5;
            }
        }
        started = EditorApplication.timeSinceStartup;
        Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
        EditorApplication.update -= Tick; EditorApplication.update += Tick; next = 0;
    }
    static void Log(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); checks++; }
    static void Tick()
    {
        if (running && !EditorApplication.isPlayingOrWillChangePlaymode && !UtilityShadowVerification.Status.StartsWith("Running:", StringComparison.Ordinal))
        { Finish(); return; }
        if (!running || director == null || !EditorApplication.isPlaying || EditorApplication.isPaused || EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + .5;
        try
        {
            if (extended && !returned && EditorApplication.timeSinceStartup - started >= 300)
            {
                // Exercise the real focus-return handler without taking desktop input.
                typeof(FishDialogueDirector).GetMethod("OnApplicationFocus", Private).Invoke(director, new object[] { false });
                typeof(FishDialogueDirector).GetField("unfocusedAt", Private).SetValue(director, Time.realtimeSinceStartupAsDouble - 61);
                typeof(FishDialogueDirector).GetMethod("OnApplicationFocus", Private).Invoke(director, new object[] { true });
                Check((int)typeof(FishDialogueDirector).GetField("greetings", Private).GetValue(director) == 1, "return grants at most one greeting");
                returned = true;
            }
            var fish = FishController.All.Where(x => x != null).ToArray();
            string before = string.Join("|", fish.Select(x => JsonUtility.ToJson(TankSave.Capture(x))));
            var random = UnityEngine.Random.state; var positions = fish.Select(x => x.transform.position).ToArray();
            bool due = Time.realtimeSinceStartupAsDouble >= (double)typeof(FishDialogueDirector).GetField("nextPoll", Private).GetValue(director);
            var allocationRecorder = due ? Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC.Alloc", 20000,
                Unity.Profiling.ProfilerRecorderOptions.StartImmediately | Unity.Profiling.ProfilerRecorderOptions.CollectOnlyOnCurrentThread) : default(Unity.Profiling.ProfilerRecorder);
            typeof(FishDialogueDirector).GetMethod("Update", Private).Invoke(director, null);
            if (due) { allocationRecorder.Stop(); allocationSamples += allocationRecorder.Count; allocationRecorder.Dispose(); evaluations++; }
            Check(before == string.Join("|", fish.Select(x => JsonUtility.ToJson(TankSave.Capture(x)))) &&
                positions.SequenceEqual(fish.Select(x => x.transform.position)) && random.Equals(UnityEngine.Random.state), "dialogue presentation mutated gameplay/memory/RNG");
            Check(PlayerPrefs.GetString("pf_tank_v1", "") == save, "save changed");
            peak = Math.Max(peak, director.ActiveBubbleCount);
            Check(director.ActiveBubbleCount <= director.Settings.maximumBubbles, "simultaneous bubble limit");
            var bus = (Delegate)typeof(FishGameplayEvents).GetField("Occurred", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Check(bus.GetInvocationList().Count(x => x.Method.DeclaringType == typeof(FishDialogueDirector)) == 1, "one dialogue subscription");
            foreach (var bubble in director.GetComponentsInChildren<FishSpeechBubble>())
            {
                if (bubble.Expired) continue;
                var r = bubble.ScreenRect; var safe = Screen.safeArea;
                Check(r.xMin >= safe.xMin && r.yMin >= safe.yMin && r.xMax <= safe.xMax && r.yMax <= safe.yMax, "bubble safe screen bounds");
                bubble.Label.ForceMeshUpdate();
                Check(!bubble.Label.isTextOverflowing && bubble.Label.fontSize >= 32 && bubble.Label.transform.localScale == Vector3.one, "readable SDF sizing and no clipping");
                Check(bubble.GetComponentsInChildren<UnityEngine.UI.Graphic>().All(x => !x.raycastTarget), "speech cannot intercept input");
                var tail = bubble.GetComponentInChildren<FishSpeechTail>();
                Check(tail != null && tail.GetComponent<CanvasRenderer>() != null, "pointer has a renderer");
                lines.Add(bubble.Label.text);
                if (!captured && bubble.GetComponent<CanvasGroup>().alpha > .98f)
                { captured = true; ScreenCapture.CaptureScreenshot("Captures/phase7-dialogue-smoke.png"); }
                bubbleChecks++;
            }
        }
        catch (Exception e) { failure = e.ToString(); EditorApplication.isPlaying = false; }
    }
    static void Finish()
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= Log;
        try
        {
            Check(spoken > 0 && lines.Count > 1 && bubbleChecks > 0, "multiple real dialogue opportunities displayed");
            Check(PlayerPrefs.GetString("pf_tank_v1", "") == save && errors == 0, "save preserved; no runtime errors");
            Check(!extended || returned, "extended return exercised");
            UtilityTeacherFreeze.Verify();
        }
        catch (Exception e) { failure = failure == null ? e.ToString() : failure + "\n" + e.Message; }
        System.IO.File.WriteAllText("Captures/phase7-dialogue-play-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt",
            (failure == null ? "PASS" : "FAIL: " + failure) + ": " + checks + " dialogue Play checks; spoken=" + spoken + "; peak bubbles=" + peak +
            "; inspected bubble frames=" + bubbleChecks + "; errors=" + errors + "\nPlay duration=" + playDuration.ToString("F1") +
            "s; sampled full evaluations=" + evaluations + "; sampled GC.Alloc blocks/evaluation=" + (evaluations > 0 ? allocationSamples / evaluations : 0) +
            " (Editor, includes reflection and bounded observation capture; not per-frame)\n" + pacingReport + string.Join("\n", lines) + "\nTeacher unchanged.\n" + UtilityShadowVerification.Status);
        running = false;
    }
}
