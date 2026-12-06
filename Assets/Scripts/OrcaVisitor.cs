using System.Collections.Generic;
using UnityEngine;

// THE ORCA - the first TIDAL pet (Sheldon brings him only now and then). Once he's yours he swims
// past the tank every 3 minutes (while it's open), full of energy: he swoops down and back up in big
// waves, surging forward with each strong beat of his tail, tilting nose-down into the dives and
// nose-up out of them (pre-drawn tilt frames), trailing a wake of big glassy bubbles and blowing a
// tall column of them halfway across. Every fish spreads out - never piling up -
// and turns to watch him go by from its own spot on a loose grid over the open water, then carries
// on with its day.
// One per tank (Critter.maxCount 1). Art: orca_art.py (Resources/Tidal/orca_t{tilt}_f{frame}, obub_*).
public class OrcaVisitor : MonoBehaviour, ICritter
{
    [Header("Visits")]
    public float every = 180f;                   // seconds between passes (3 minutes)
    public float firstAfterBuy = 3f;             // you just got him: he shows off straight away
    public float firstAfterLoad = 30f;           // opening the tank: the first pass comes soon

    [Header("The swim")]
    public float speed = 2.4f;                   // world units / second (cruising)
    public float surge = 0.6f;                   // extra speed on each strong tail beat
    public float swoop = 1.15f;                  // how far he dives and rises
    public float waves = 1.25f;                  // swoops per crossing
    public float tailFrame = 0.18f;              // seconds per tail frame (quicker in a surge)

    public static OrcaVisitor Instance { get; private set; }
    public static bool Passing => Instance != null && Instance.passing;

    const int TILT_LEVELS = 5;                   // -2..2, 9 degrees a step
    const float TILT_STEP = 9f;
    SpriteRenderer sr;
    Sprite[,] frames;                            // [tilt, tail frame]
    Sprite[] bub, bubPop;
    float nextT, t, dir, frameT, watchT, startX, endX, yMid, phase, tiltShown, wakeT, beatPrev;
    int frame;
    bool passing, spouted;
    readonly Dictionary<FishController, Vector2> spots = new Dictionary<FishController, Vector2>();
    readonly Dictionary<FishController, SwimAnimation> anims = new Dictionary<FishController, SwimAnimation>();
    readonly List<FishController> order = new List<FishController>();
    readonly List<Vector2> slots = new List<Vector2>();
    readonly HashSet<int> taken = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake()
    {
        Instance = this;
        frames = new Sprite[TILT_LEVELS, 4];
        for (int a = 0; a < TILT_LEVELS; a++)
            for (int f = 0; f < 4; f++) frames[a, f] = Resources.Load<Sprite>("Tidal/orca_t" + a + "_f" + f);
        bub = new Sprite[4]; bubPop = new Sprite[4];
        for (int i = 0; i < 4; i++) { bub[i] = Resources.Load<Sprite>("Tidal/obub_" + i); bubPop[i] = Resources.Load<Sprite>("Tidal/obub_pop_" + i); }
        sr = gameObject.GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 1;   // behind the fish
        sr.enabled = false;
        nextT = firstAfterLoad;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public void Place(bool dropIn, int index) { nextT = dropIn ? firstAfterBuy : firstAfterLoad; }

    static bool FishBusy()
    {
        if (FishGreeting.Instance != null && FishGreeting.Instance.Active) return true;
        if (FishTricks.Instance != null && FishTricks.Instance.Busy) return true;
        return false;
    }

    static void View(out Vector2 lo, out Vector2 hi)
    {
        var cam = Camera.main;
        lo = cam.ViewportToWorldPoint(Vector3.zero); hi = cam.ViewportToWorldPoint(Vector3.one);
    }

    [ContextMenu("Test: swim past now")]
    public void SwimNow()
    {
        if (Camera.main == null || frames[2, 0] == null) return;
        View(out var lo, out var hi);
        dir = Random.value < 0.5f ? 1f : -1f;
        float half = frames[2, 0].bounds.extents.x + 0.4f;
        startX = dir > 0 ? lo.x - half : hi.x + half;
        endX = dir > 0 ? hi.x + half : lo.x - half;
        float top = hi.y - 2.0f - swoop, bottom = lo.y + 2.4f + swoop;       // the whole swoop stays in the water
        yMid = Random.Range(Mathf.Min(bottom, top), Mathf.Max(bottom, top));
        phase = Random.Range(0f, Mathf.PI * 2f);
        transform.position = new Vector3(startX, PathY(0f), 0f);
        sr.flipX = dir < 0;                      // the art faces right
        sr.enabled = true;
        passing = true; spouted = false; t = 0f; frameT = 0f; frame = 0; watchT = 0f; tiltShown = 0f; wakeT = 0f; beatPrev = 0f;
        spots.Clear(); anims.Clear(); order.Clear(); slots.Clear(); taken.Clear();
        TankEvents.Started();
    }

    float PathY(float p) => yMid + swoop * Mathf.Sin(p * waves * Mathf.PI * 2f + phase);

    void Update()
    {
        float dt = Time.deltaTime;
        if (!passing)
        {
            nextT -= dt;
            if (nextT > 0f) return;
            if (EconomyHub.TankBusy || SeaTurtleVisits.Busy || FishBusy()) { nextT = 4f; return; }   // let that finish first
            nextT = every;
            SwimNow();
            return;
        }
        if (Camera.main == null) { End(); return; }
        t += dt;

        // strong tail beats: a surge forward on each one (and a puff of bubbles)
        float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2.6f)), 2f);
        if (beat > 0.6f && beatPrev <= 0.6f) Burst();
        beatPrev = beat;
        frameT += dt * (1f + beat * 1.2f);
        if (frameT >= tailFrame) { frameT -= tailFrame; frame = (frame + 1) % 4; }

        float x = transform.position.x + dir * speed * (1f + surge * beat) * dt;
        float p = Mathf.InverseLerp(startX, endX, x);
        float y = PathY(p);
        // tilt with the swoop: nose down into a dive, nose up out of it
        float slope = (PathY(Mathf.Min(1f, p + 0.01f)) - y) / (Mathf.Abs(endX - startX) * 0.01f);
        float want = Mathf.Atan(slope) * Mathf.Rad2Deg;
        tiltShown = Mathf.Lerp(tiltShown, want, 1f - Mathf.Exp(-dt * 6f));
        int level = Mathf.Clamp(Mathf.RoundToInt(tiltShown / TILT_STEP), -2, 2);
        sr.sprite = frames[level + 2, frame] != null ? frames[level + 2, frame] : frames[2, frame];
        transform.position = new Vector3(x, Mathf.Round(y * 32f) / 32f, 0f);

        Vector2 lo, hi; View(out lo, out hi);
        // a wake of bubbles streaming off his tail
        wakeT -= dt;
        if (wakeT <= 0f) { wakeT = Random.Range(0.05f, 0.11f) / (1f + beat); Wake(level); }
        // halfway across: a tall column of big bubbles from his blowhole
        if (!spouted && Mathf.Abs(x - (lo.x + hi.x) * 0.5f) < 0.7f) { spouted = true; Spout(level); }

        // every fish stops, spread out, and watches him
        watchT -= dt;
        if (watchT <= 0f) { watchT = 0.6f; Watch(lo, hi); }
        foreach (var kv in anims)
            if (kv.Key != null && kv.Value != null && !kv.Key.IsFeeding && !kv.Key.IsScattering && !kv.Key.IsCourting)
                kv.Value.FaceToward(x - kv.Key.transform.position.x);

        if (dir > 0 ? x >= endX : x <= endX) End();
    }

    // ------------------------------------------------------------------ the fish
    void Watch(Vector2 lo, Vector2 hi)
    {
        if (slots.Count == 0)
        {
            // a loose, staggered grid of spots over the open water (6 x 3), each nudged a little so it looks natural
            float x0 = lo.x + 1.7f, x1 = hi.x - 1.7f, y0 = lo.y + 2.0f, y1 = hi.y - 1.8f;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 6; c++)
                {
                    float fx = (c + (r % 2 == 1 ? 0.5f : 0.15f)) / 6.15f, fy = r / 2f;
                    slots.Add(new Vector2(Mathf.Lerp(x0, x1, fx) + Random.Range(-0.3f, 0.3f), Mathf.Lerp(y0, y1, fy) + Random.Range(-0.2f, 0.2f)));
                }
        }
        // newcomers take the nearest free spot (closest pairs first, so nobody crosses the whole tank)
        var free = new List<FishController>();
        foreach (var f in FishController.All)
        {
            if (f == null || !f.isActiveAndEnabled || f.State == null || spots.ContainsKey(f)) continue;
            if (f.IsFeeding || f.IsSleepy || f.IsCourting || f.IsScattering || f.OnPath) continue;
            free.Add(f);
        }
        while (free.Count > 0)
        {
            float best = float.MaxValue; int bf = -1, bs = -1;
            for (int i = 0; i < free.Count; i++)
                for (int k = 0; k < slots.Count; k++)
                {
                    if (taken.Contains(k)) continue;
                    float d = ((Vector2)free[i].transform.position - slots[k]).sqrMagnitude;
                    if (d < best) { best = d; bf = i; bs = k; }
                }
            if (bf < 0) break;                                       // more fish than spots: the rest just watch from where they are
            var f = free[bf];
            spots[f] = slots[bs]; taken.Add(bs); anims[f] = f.GetComponent<SwimAnimation>(); order.Add(f);
            free.RemoveAt(bf);
        }
        foreach (var f in free) { if (!anims.ContainsKey(f)) { anims[f] = f.GetComponent<SwimAnimation>(); } }
        foreach (var f in order)
            if (f != null && !f.IsFeeding && !f.IsScattering && !f.IsCourting && !f.OnPath && !f.IsSleepy) f.ApproachPoint(spots[f]);
    }


    // ------------------------------------------------------------------ bubbles
    Vector2 Local(float bx, float by, int level)
    {
        // a spot on his body (art facing right, units) -> world, following his tilt and facing
        float a = level * TILT_STEP * Mathf.Deg2Rad;
        Vector2 r = new Vector2(bx * Mathf.Cos(a) - by * Mathf.Sin(a), bx * Mathf.Sin(a) + by * Mathf.Cos(a));
        r.x *= dir;
        return (Vector2)transform.position + r;
    }

    void Wake(int level)
    {
        int size = Random.value < 0.12f ? 2 : Random.value < 0.5f ? 1 : 0;
        var at = Local(-1.55f, Random.Range(-0.15f, 0.15f), level);
        OrcaBubble.Spawn(bub[size], bubPop[size], at, new Vector2(-dir * Random.Range(0.3f, 0.8f), Random.Range(0.1f, 0.5f)), Random.Range(1.0f, 1.8f), 2);
    }

    void Burst()
    {
        int level = Mathf.Clamp(Mathf.RoundToInt(tiltShown / TILT_STEP), -2, 2);
        int n = Random.Range(3, 6);
        for (int i = 0; i < n; i++)
        {
            var at = Local(Random.Range(-1.4f, -0.4f), Random.Range(-0.35f, 0.25f), level);
            int size = Random.Range(1, 4);
            OrcaBubble.Spawn(bub[size], bubPop[size], at, new Vector2(-dir * Random.Range(0.6f, 1.4f), Random.Range(0.3f, 0.9f)), Random.Range(1.2f, 2.2f), 2);
        }
    }

    void Spout(int level)
    {
        var at = Local(0.95f, 0.45f, level);                        // the blowhole, just behind the eye patch
        for (int i = 0; i < 14; i++)
        {
            int size = i < 5 ? 3 : Random.Range(1, 4);
            OrcaBubble.Spawn(bub[size], bubPop[size], at + new Vector2(Random.Range(-0.18f, 0.18f), Random.Range(0f, 0.3f)),
                new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(1.4f, 2.6f)), Random.Range(1.4f, 2.4f), 3);
        }
        AudioManager.Instance?.PlayBubble();
    }

    void End()
    {
        passing = false;
        sr.enabled = false;
        spots.Clear(); anims.Clear(); order.Clear(); slots.Clear(); taken.Clear();   // the fish just carry on: their next arrival picks a new spot
    }
}

// One of the orca's big glassy bubbles: launched with a push, slows in the water, floats up wobbling,
// then pops into a ring of droplets. Capped so a pass never floods the tank.
public class OrcaBubble : MonoBehaviour
{
    static int alive;
    const int MAX = 70;
    Vector2 vel; float life, t, seed, popT = -1f; Sprite pop; SpriteRenderer r;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { alive = 0; }

    public static void Spawn(Sprite sprite, Sprite popSprite, Vector2 at, Vector2 vel, float life, int order)
    {
        if (sprite == null || alive >= MAX) return;
        var go = new GameObject("OrcaBubble");
        go.transform.position = new Vector3(Mathf.Round(at.x * 32f) / 32f, Mathf.Round(at.y * 32f) / 32f, 0f);
        var b = go.AddComponent<OrcaBubble>();
        b.r = go.AddComponent<SpriteRenderer>();
        b.r.sprite = sprite; b.r.sortingLayerName = "Default"; b.r.sortingOrder = order;
        b.pop = popSprite; b.vel = vel; b.life = life; b.seed = Random.value * 10f;
        alive++;
    }

    void OnDestroy() { alive--; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (popT >= 0f)
        {
            popT += dt;
            var c = r.color; c.a = 1f - popT / 0.15f; r.color = c;
            if (popT >= 0.15f) Destroy(gameObject);
            return;
        }
        t += dt;
        if (t >= life) { if (pop != null) { r.sprite = pop; popT = 0f; } else Destroy(gameObject); return; }
        vel.x *= Mathf.Exp(-dt * 1.8f);                            // the water slows the push
        vel.y = Mathf.Lerp(vel.y, 0.9f, 1f - Mathf.Exp(-dt * 1.2f)); // ...and it settles into a steady rise
        var p = (Vector2)transform.position + vel * dt;
        p.x += Mathf.Sin((t + seed) * 4f) * 0.25f * dt;           // a little wobble
        transform.position = new Vector3(p.x, p.y, 0f);
    }
}
