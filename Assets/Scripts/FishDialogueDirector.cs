using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Scene-scoped observer/presenter. No calls into gameplay setters, task/currency APIs,
// memory writers, RNG, saves, or behavior execution.
public sealed class FishDialogueDirector : MonoBehaviour
{
    [SerializeField] FishDialogueSettings settings = new FishDialogueSettings();
    sealed class Entry
    {
        public FishController Fish;
        public FishDialoguePacing Pacing;
        public FishGameplayEvent? Event;
        public FishDialogueContext Context;
        public FishDialogueIntent Intent;
    }
    readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(32);
    readonly List<FishSpeechBubble> bubbles = new List<FishSpeechBubble>(2);
    RectTransform canvas;
    FishDialogueIntentResolver resolver;
    FishDialogueTankPacing tankPacing;
    readonly FishDialogueTelemetry telemetry = new FishDialogueTelemetry();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public FishDialogueTelemetry Telemetry => telemetry;
#endif
    readonly IFishDialogueGenerator generator = new TemplateDialogueGenerator();
    double nextPoll, greetUntil, unfocusedAt;
    int greetings;
    string greetingFish;
    public int ActiveBubbleCount => bubbles.Count(x => x != null && !x.Expired);
    public long SpokenCount { get; private set; }
    public FishDialogueSettings Settings => settings.Copy();
#if UNITY_EDITOR
    // Isolated Editor smoke tests can render while Codex has desktop focus.
    public bool AllowBackgroundVerification { get; set; }
#endif
    bool PlayerPresent
    {
        get
        {
#if UNITY_EDITOR
            if (AllowBackgroundVerification) return true;
#endif
            return Application.isFocused;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { SceneManager.sceneLoaded -= SceneLoaded; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= SceneLoaded; SceneManager.sceneLoaded += SceneLoaded;
        SceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }
    static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Tank") return;
        if (UnityEngine.Object.FindObjectsByType<FishDialogueDirector>(FindObjectsSortMode.None).Any(x => x.gameObject.scene == scene)) return;
        var go = new GameObject("Local Fish Dialogue"); SceneManager.MoveGameObjectToScene(go, scene); go.AddComponent<FishDialogueDirector>();
    }
    void OnEnable()
    {
        resolver = new FishDialogueIntentResolver(settings);
        tankPacing = new FishDialogueTankPacing(settings);
        FishGameplayEvents.Occurred -= Observe; FishGameplayEvents.Occurred += Observe;
        nextPoll = Time.realtimeSinceStartupAsDouble + .5;
        greetings = 1; greetingFish = null; greetUntil = Time.realtimeSinceStartupAsDouble + settings.greetingWindow;
        var go = new GameObject("Fish Speech Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false); canvas = (RectTransform)go.transform;
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 35;
        var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1;
    }
    void OnDisable()
    {
        FishGameplayEvents.Occurred -= Observe;
        ClearBubbles(); entries.Clear(); SpokenCount = 0;
        if (canvas != null) Destroy(canvas.gameObject);
    }
    void OnApplicationFocus(bool focus)
    {
        if (!focus) { unfocusedAt = Time.realtimeSinceStartupAsDouble; ClearBubbles(); return; }
        if (Time.realtimeSinceStartupAsDouble - unfocusedAt < settings.returnAbsence) return;
        greetings = 1; greetingFish = null; greetUntil = Time.realtimeSinceStartupAsDouble + settings.greetingWindow;
    }
    void Observe(FishGameplayEvent experience)
    {
        if (!FishMemoryRules.HasId(experience.SubjectFishId) || !entries.TryGetValue(experience.SubjectFishId, out var e)) return;
        e.Event = experience;
        // Don't leave "I'm hungry" visible after a meal, or gratitude after a startle.
        if (experience.Type == FishGameplayEventType.FishFed || experience.Type == FishGameplayEventType.FishStartled || experience.Type == FishGameplayEventType.FishSoothed)
        {
            foreach (var bubble in bubbles.Where(x => x != null && x.FishId == experience.SubjectFishId).ToArray())
            { Destroy(bubble.gameObject); bubbles.Remove(bubble); }
        }
    }
    public static bool MenusBlockSpeech => (FishCardController.Instance != null && FishCardController.Instance.MenuOpen) ||
        (DecorationManager.Instance != null && DecorationManager.Instance.Placing);
    void ClearBubbles() { foreach (var b in bubbles) if (b != null) Destroy(b.gameObject); bubbles.Clear(); }
    void Update()
    {
        if (MenusBlockSpeech || !PlayerPresent || GameSettings.CalmTank) { ClearBubbles(); return; }   // Calm tank: no speech
        double now = Time.realtimeSinceStartupAsDouble;
        if (now < nextPoll) return; nextPoll = now + Mathf.Max(1, settings.evaluationInterval);
        Evaluate(now);
    }
    // Keep LINQ closures out of the every-frame early-return path.
    void Evaluate(double now)
    {
        bubbles.RemoveAll(x => x == null || x.Expired);
        var live = FishController.All.Where(x => x != null && x.isActiveAndEnabled && x.gameObject.scene == gameObject.scene && x.GetComponent<FishIdentity>()?.IsPersistent == true)
            .OrderBy(x => x.GetComponent<FishIdentity>().Id, StringComparer.Ordinal).Take(64).ToArray();
        var ids = new HashSet<string>(live.Select(x => x.GetComponent<FishIdentity>().Id));
        foreach (string id in entries.Keys.Where(x => !ids.Contains(x)).ToArray()) entries.Remove(id);
        foreach (var fish in live)
        {
            string id = fish.GetComponent<FishIdentity>().Id;
            if (!entries.ContainsKey(id)) entries.Add(id, new Entry { Fish = fish, Pacing = new FishDialoguePacing(id, now, settings) });
        }
        foreach (var e in entries.Values) e.Context = FishDialogueContext.Capture(e.Fish, e.Event, false, now > greetUntil);
        if (greetingFish == null && greetings > 0 && now <= greetUntil)
        {
            Entry best = null;
            foreach (var e in entries.Values)
            {
                var greeting = new FishDialogueIntent(e.Context, e.Context.Observation.Trust >= 6 ? FishDialogueIntentType.HappyToSeePlayer : FishDialogueIntentType.Greeting, FishDialogueReason.PlayerReturn, 60);
                if (e.Pacing.CanSpeak(greeting, now) && FishDialogueGreeting.Prefer(e.Context.Observation, best?.Context.Observation)) best = e;
            }
            greetingFish = best?.Context.Observation.FishId;
        }
        var ready = new List<Entry>();
        foreach (var e in entries.Values)
        {
            if (greetings > 0 && now <= greetUntil && e.Context.Observation.FishId == greetingFish)
                e.Context = new FishDialogueContext(e.Context.Observation, e.Context.NowUnixMs, e.Context.Memories, e.Event, true, false);
            e.Intent = resolver.Resolve(e.Context);
            if (e.Intent.Type == FishDialogueIntentType.None) continue;
            telemetry.Opportunity();
            var reason = e.Pacing.Suppression(e.Intent, now);
            if (reason == FishDialogueSuppression.None && (ActiveBubbleCount >= Mathf.Clamp(settings.maximumBubbles, 1, 2) ||
                bubbles.Any(b => b != null && !b.Expired && b.FishId == e.Context.Observation.FishId))) reason = FishDialogueSuppression.BubbleLimit;
            if (reason == FishDialogueSuppression.None && !tankPacing.CanSpeak(e.Intent, now)) reason = FishDialogueSuppression.GlobalSpacing;
            if (reason == FishDialogueSuppression.None) ready.Add(e); else telemetry.Suppress(reason);
        }
        var chosen = ready.OrderByDescending(x => x.Intent.Priority).ThenBy(x => x.Pacing.Sequence).ThenBy(x => x.Context.Observation.FishId, StringComparer.Ordinal).FirstOrDefault();
        if (chosen == null || Camera.main == null) return;
        for (int i = 1; i < ready.Count; i++) telemetry.Suppress(FishDialogueSuppression.LowerPriority);
        var line = generator.Generate(chosen.Context, chosen.Intent, chosen.Pacing.Sequence, chosen.Pacing.RecentTemplates, tankPacing.LastLine);
        if (line == null) { telemetry.Suppress(FishDialogueSuppression.Repetition); return; }
        var bubble = FishSpeechBubble.Create(canvas, chosen.Fish, line, settings);
        // Generator filters both local and tank-adjacent repeats before presentation.
        telemetry.Show(chosen.Intent, line, chosen.Pacing, now);
        if (!chosen.Pacing.Commit(chosen.Intent, line, now)) { Destroy(bubble.gameObject); return; }
        bubbles.Add(bubble); SpokenCount++; tankPacing.Commit(now, chosen.Intent, line);
        if (chosen.Intent.Reason == FishDialogueReason.PlayerReturn) greetings = 0;
    }
    // Read-only inspector boundary. No player-facing chat log or saved history.
    public string DebugFor(string fishId)
    {
        if (!entries.TryGetValue(fishId ?? "", out var e)) return "No persistent dialogue context.";
        var i = e.Pacing.LastIntent;
        return "Normal cooldown: " + e.Pacing.Remaining(Time.realtimeSinceStartupAsDouble).ToString("F1") + "s\nRepeat-intent wait: " +
            e.Pacing.IntentRemaining(e.Intent, Time.realtimeSinceStartupAsDouble).ToString("F1") + "s\nLast intent: " + i?.Type +
            "\nTemplate: " + e.Pacing.LastTemplateId + "\nReason: " + i?.Reason + "\nMemory: " + i?.MemoryId + "\nRelationship: " + i?.RelatedFishId +
            "\nObject: " + i?.Object?.Category + " / " + i?.Object?.RuntimeId + "\nPending: " + e.Intent?.Type;
    }
}

