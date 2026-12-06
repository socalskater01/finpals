using UnityEngine;
using System.Collections.Generic;

// A piece of fish food. Picks a random look (pellet or flake), makes a little "plop" where it
// was dropped, then sinks — pellets straight down, flakes fluttering side to side and
// tumbling (flat <-> edge-on) — settles on the sand and fades out at the end of its life.
// Eat() leaves a few crumbs and a bubble. Art lives in Resources/Food (32 PPU pixel art).
[RequireComponent(typeof(SpriteRenderer))]
public class FoodPellet : MonoBehaviour
{
    public static readonly List<FoodPellet> All = new List<FoodPellet>();

    public float sinkSpeed = 0.6f;         // pellets
    public float flakeSinkSpeed = 0.4f;    // flakes drift down slower
    public float flutter = 0.35f;          // flake side-to-side sway
    public float tumbleFps = 3.5f;
    public float floorY = -3.9f;           // settles at the bottom of the tank (lands on a reef if there is one)
    public float restTime = 8f;            // how long it lies there after landing before fading
    public float lifeTime = 30f;           // hard cap on total life
    public float fadeTime = 1.5f;

    // Which food this is (set right after it's spawned, before Start). Flakes = the everyday look.
    [System.NonSerialized] public FishFood.Kind kind = FishFood.Kind.Flakes;
    [System.NonSerialized] public bool quiet;      // one of a brine shrimp cloud: no plop of its own

    // What the most recent piece eaten was (FishController eats, then the fish's FishFed event
    // fires the same frame - FishCare reads this to know WHAT was eaten).
    public static FishFood.Kind LastEatenKind { get; private set; }
    public static int LastEatenFrame { get; private set; } = -1;

    static Sprite[][] looks;               // [kind][frames]
    static Sprite[] crumbs, plop;
    static Sprite bubble;
    static Sprite[][] special;             // [FishFood.Kind] frames for the special foods

    SpriteRenderer sr;
    Sprite[] frames;
    bool isFlake, eaten, landed;
    float age, phase, landedAge;
    static SpriteRenderer reefSr;

    // Is there solid reef (current animation frame) at this world point?
    static bool OnReef(Vector2 world)
    {
        var env = TankEnvironment.Instance;
        if (env == null || env.reef == null) return false;
        if (reefSr == null) reefSr = env.reef.GetComponent<SpriteRenderer>();
        var s = reefSr != null ? reefSr.sprite : null;
        if (s == null || !s.texture.isReadable) return false;
        Vector3 local = reefSr.transform.InverseTransformPoint(world);
        float px = local.x * s.pixelsPerUnit + s.pivot.x, py = local.y * s.pixelsPerUnit + s.pivot.y;
        if (reefSr.flipX) px = s.rect.width - px;
        if (px < 0f || py < 0f || px >= s.rect.width || py >= s.rect.height) return false;
        return s.texture.GetPixel((int)(s.rect.x + px), (int)(s.rect.y + py)).a > 0.5f;
    }

    void OnEnable()  { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    static void LoadArt()
    {
        // (re)load if missing or if a previous Play session's sprites were unloaded — domain
        // reload is off, so these statics survive between sessions
        if (looks != null && looks[0][0] != null && crumbs[0] != null && plop[0] != null && special != null && special[1][0] != null) return;
        looks = new[]
        {
            new[] { R("pellet_0") },
            new[] { R("pellet_1") },
            Tumble("flake_red"),
            Tumble("flake_yellow"),
            Tumble("flake_green"),
        };
        crumbs = new[] { R("crumb_0"), R("crumb_1"), R("crumb_2") };
        plop = new[] { R("plop_0"), R("plop_1"), R("plop_2"), R("plop_3") };
        bubble = Resources.Load<Sprite>("bubble");
        special = new[]
        {
            null,
            new[] { R("worm_0"), R("worm_1") },
            new[] { R("brine_0"), R("brine_1") },
            new[] { R("wafer_0") },
            Tumble("gold"),
        };
    }
    static Sprite R(string n) => Resources.Load<Sprite>("Food/" + n);

    // a flake's 3D tumble: <name>_0 (lit face, also the resting look), _1 tilted, _2 edge-on, _3 turned over
    static Sprite[] Tumble(string n)
    {
        var list = new System.Collections.Generic.List<Sprite>();
        for (int i = 0; i < 8; i++) { var s = R(n + "_" + i); if (s == null) break; list.Add(s); }
        return list.ToArray();
    }

    void Start()
    {
        LoadArt();
        sr = GetComponent<SpriteRenderer>();
        frames = looks[Random.Range(0, looks.Length)];
        if (kind != FishFood.Kind.Flakes && special[(int)kind] != null && special[(int)kind][0] != null)
        {
            frames = special[(int)kind];
            switch (kind)
            {
                case FishFood.Kind.Bloodworm: sinkSpeed = 0.5f; break;                         // wriggles straight down
                case FishFood.Kind.Brine:     flakeSinkSpeed = 0.22f; flutter = 0.6f; tumbleFps = 6f; break;   // a drifting cloud
                case FishFood.Kind.Wafer:     sinkSpeed = 1.1f; restTime = 30f; lifeTime = 60f; break;          // drops fast, lasts
            }
        }
        isFlake = frames.Length > 1 && kind != FishFood.Kind.Bloodworm;
        sr.sprite = frames[0];
        sr.flipX = Random.value < 0.5f;
        phase = Random.Range(0f, 6.28f);
        if (quiet) return;
        WaterLens.Ripple(transform.position, WaterLens.Small);   // a small ring where it lands

        if (plop[0] != null)                                    // little splash where it lands
        {
            var go = new GameObject("Plop");
            go.transform.position = transform.position;
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = sr.sortingOrder + 1;
            var s = go.AddComponent<Sparkle>();                 // generic play-once frame player
            s.frames = plop; s.fps = 12f;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        Vector3 p = transform.position;
        // the reef sways (it's animated): if the coral it rested on moved away, keep sinking
        if (landed && p.y > floorY + 0.001f && !OnReef(new Vector2(p.x, p.y - 0.06f))) landed = false;
        if (!landed)
        {
            float ny = p.y - (isFlake ? flakeSinkSpeed : sinkSpeed) * dt;
            // lands on the reef (rocks / caught on coral) instead of sinking behind it, where a
            // fish eating it would be hidden; otherwise settles on the sand
            if (OnReef(new Vector2(p.x, ny - 0.03f)) || ny <= floorY) { landed = true; ny = Mathf.Max(ny, floorY); }
            p.y = ny;
            if (isFlake && !landed)
            {
                p.x += Mathf.Sin(age * 2.2f + phase) * flutter * dt;
                sr.sprite = frames[(int)(age * tumbleFps + phase) % frames.Length];
            }
            transform.position = p;
        }
        if (landed && isFlake) sr.sprite = frames[0];           // lies flat where it landed
        if (kind == FishFood.Kind.Bloodworm) sr.sprite = frames[(int)(age * (landed ? 2f : 5f) + phase) % frames.Length];   // wriggles
        if (landed) landedAge += dt;

        float left = Mathf.Min(lifeTime - age, landed ? restTime - landedAge : float.MaxValue);
        if (left <= 0f) { Destroy(gameObject); return; }
        if (left < fadeTime) { var c = sr.color; c.a = left / fadeTime; sr.color = c; }
    }

    public bool Landed => landed;

    // Tidied away by the cleaner shrimp (no crumbs, no reward): it just fades.
    public void Tidy()
    {
        if (eaten) return;
        eaten = true;
        All.Remove(this);
        Destroy(gameObject, 0.05f);
    }

    // A fish ate this piece: a few crumbs sink away and a bubble rises. Returns false if
    // another fish already got it this frame.
    public bool Eat()
    {
        if (eaten) return false;
        eaten = true;
        All.Remove(this);                                        // nobody else chases it now
        LoadArt();
        Vector2 pos = transform.position;
        LastEatenKind = kind; LastEatenFrame = Time.frameCount;
        if (kind == FishFood.Kind.Golden) { Rewards.Shells(2, pos + Vector2.up * 0.3f); AudioManager.Instance?.PlayCoins(); }
        int order = sr != null ? sr.sortingOrder : 5;
        int n = Random.Range(2, 4);
        for (int i = 0; i < n; i++)
        {
            var bit = FallingBit.Spawn(crumbs[Random.Range(0, crumbs.Length)], pos + Random.insideUnitCircle * 0.08f, order);
            if (bit != null) { bit.life = 0.9f; bit.popMin = new Vector2(-0.35f, 0.05f); bit.popMax = new Vector2(0.35f, 0.35f); }
        }
        if (bubble != null)
        {
            var go = new GameObject("Bubble");
            go.transform.position = pos + new Vector2(0f, 0.1f);
            go.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = bubble; r.sortingOrder = order + 1;
            go.AddComponent<Bubble>();
        }
        Destroy(gameObject);
        return true;
    }
}
