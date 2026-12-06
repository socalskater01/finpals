using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Fish that trust you come up to the front glass to say hi:
//  - shortly after the tank opens,
//  - when you come back to the app after being away a while,
//  - and now and then when you've left the tank alone.
// Trusting fish (trust >= fullTrust) swim right up and hover; warming-up fish
// (>= someTrust) come part of the way and leave sooner; shy fish stay where they are.
// Hungry, sleepy, courting, scattering and route-following fish are left alone, and any
// touch on the screen ends the greeting so it never fights your own call/hold.
//
// Sits OUTSIDE the frozen FINPALS-Brain-1.0 files: it only calls FishController.ApproachPoint,
// the same public entry point the hold-to-call gesture uses. Installs itself in the Tank scene.
public class FishGreeting : MonoBehaviour
{
    [Header("When")]
    public float firstDelay = 2.5f;          // after the tank opens
    public float awayToGreet = 60f;          // seconds away from the app before a welcome-back greeting
    public Vector2 idleGreetEvery = new Vector2(150f, 300f);  // untouched tank -> a random visit in this range

    [Header("Who")]
    public float fullTrust = 5f;             // swims right up to the glass
    public float someTrust = 3.5f;           // comes part of the way
    public int maxFish = 4;                  // calm pass: a few at the glass, not the whole school

    [Header("How")]
    public Vector2 hoverTime = new Vector2(3.5f, 6f);
    public float refreshEvery = 0.9f;        // re-aim so they hover with a little drift instead of leaving
    public float glassHeight = 0.45f;        // 0 = bottom of the swim area, 1 = top

    public static FishGreeting Instance { get; private set; }
    public static event System.Action<FishController> Arrived;   // a fish has reached the glass (mood bubbles listen)
    public bool Active => greeters.Count > 0;

    class Greeter { public FishController fish; public Vector2 spot; public float until, refresh; public bool said; }
    readonly List<Greeter> greeters = new List<Greeter>();
    float nextIdle, lastTouch, pausedAt = -1f, pendingAt = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; Arrived = null; SceneManager.sceneLoaded -= OnSceneLoaded; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; TryInstall(SceneManager.GetActiveScene()); }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => TryInstall(s);

    static void TryInstall(Scene s)
    {
        if (s.name != "Tank" || Instance != null) return;
        var go = new GameObject("FishGreeting");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<FishGreeting>();
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        lastTouch = Time.unscaledTime;
        pendingAt = Time.unscaledTime + firstDelay;
        ScheduleIdle();
    }

    void ScheduleIdle() => nextIdle = Time.unscaledTime + Random.Range(idleGreetEvery.x, idleGreetEvery.y);

    void OnApplicationPause(bool paused)
    {
        if (paused) { pausedAt = Time.realtimeSinceStartup; Stop(); return; }
        if (pausedAt >= 0f && Time.realtimeSinceStartup - pausedAt >= awayToGreet) pendingAt = Time.unscaledTime + 1.2f;
        pausedAt = -1f;
    }

    void Update()
    {
        float now = Time.unscaledTime;
        if (Touching()) { lastTouch = now; if (Active) Stop(); ScheduleIdle(); return; }

        if (pendingAt >= 0f && now >= pendingAt) { pendingAt = -1f; Greet(); }
        else if (!Active && !OrcaVisitor.Passing && now >= nextIdle && now - lastTouch >= idleGreetEvery.x * 0.5f) { Greet(); ScheduleIdle(); }

        for (int i = greeters.Count - 1; i >= 0; i--)
        {
            var g = greeters[i];
            if (g.fish == null || now >= g.until || !Free(g.fish)) { greeters.RemoveAt(i); continue; }
            g.refresh -= Time.unscaledDeltaTime;
            if (g.refresh <= 0f) { g.refresh = refreshEvery; g.fish.ApproachPoint(g.spot); }
            if (!g.said && ((Vector2)g.fish.transform.position - g.spot).sqrMagnitude < 0.6f * 0.6f) { g.said = true; Arrived?.Invoke(g.fish); }
        }
    }

    static bool Touching()
    {
        if (PhotoMode.IsActive) return false;      // photo mode: taps are on its buttons, let them keep posing
        if (Input.touchCount > 0) return true;
        return Input.GetMouseButton(0);
    }

    // Is this fish free to come and say hi? (Not busy with something more important.)
    bool Free(FishController f) =>
        f != null && f.isActiveAndEnabled && f.State != null &&
        !f.IsFeeding && !f.IsSleepy && !f.IsCourting && !f.IsScattering && !f.OnPath &&
        f.State.hunger < f.hungerToEat;

    public void Greet()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Stop();
        var cands = new List<FishController>();
        foreach (var f in FishController.All) if (Free(f) && f.State.trust >= someTrust) cands.Add(f);
        if (cands.Count == 0) return;
        cands.Sort((a, b) => b.State.trust.CompareTo(a.State.trust));     // most trusting first
        if (cands.Count > maxFish) cands.RemoveRange(maxFish, cands.Count - maxFish);

        Vector2 lo = cam.ViewportToWorldPoint(new Vector3(0.18f, 0f, 0f)), hi = cam.ViewportToWorldPoint(new Vector3(0.82f, 1f, 0f));
        float y0 = cands[0].BottomY;
        float top = cam.ViewportToWorldPoint(new Vector3(0f, 0.8f, 0f)).y;
        float glassY = Mathf.Lerp(y0, top, glassHeight);
        float now = Time.unscaledTime;
        for (int i = 0; i < cands.Count; i++)
        {
            var f = cands[i];
            // spread them along the glass, a little staggered in height
            float t = cands.Count == 1 ? 0.5f : (i + 0.5f) / cands.Count;
            var spot = new Vector2(Mathf.Lerp(lo.x, hi.x, t), glassY + ((i % 2 == 0) ? 0.25f : -0.2f));
            bool full = f.State.trust >= fullTrust;
            if (!full) spot = Vector2.Lerp((Vector2)f.transform.position, spot, 0.55f);   // shy-ish: only partway
            float hover = Random.Range(hoverTime.x, hoverTime.y) * (full ? 1f : 0.5f);
            greeters.Add(new Greeter { fish = f, spot = spot, until = now + hover + 1.5f + i * 0.25f, refresh = i * 0.25f });
        }
    }

    public void Stop() => greeters.Clear();   // fish just carry on: their next arrival picks a new wander target
}
