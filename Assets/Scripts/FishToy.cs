using System.Collections.Generic;
using UnityEngine;

// A toy from OLIVE. It's a decoration like any other - place it, hold it to move it, and (toys float)
// leave it anywhere in the water - and fish that trust you play with it now and then (FishTricks).
// The fish only steer (same swimming as always); the TOY does the animating:
//   HOOP / MOONSTONE HOOP  swim through the ring (the moonstone one leaves a trail of stars)
//   BALL / COMET BALL      bop it so it pops up (the comet streaks up with a glowing tail)
//   BUBBLE RING BLOWER     the conch puffs a bubble ring; the fish swims through it as it rises
//   WAVE SLIDE             in at the top, whoosh out of the bottom
//   PINWHEEL SHELL         nudge it and it spins, flinging sparkles
//   CLAM DRUMS             each fish taps a clam: it opens and plays a note (several fish = a tune)
//   DISCO PEARL            bop it and flecks of light sweep across the tank
//   CORAL RACETRACK        two fish race through both arches; the winner gets a crown
//   TIDE HARP              glide across the strings and they chime; 3 fish together = a chord
//   PEARL GEYSER           nudge the vent: a column of bubbles, and once a day a pearl
// Points (`points`) are local to the toy and scale with its row, like `aim`.
[RequireComponent(typeof(Decoration))]
public class FishToy : MonoBehaviour
{
    public enum Kind { Hoop, Ball, Rings, Slide, Pinwheel, Drums, Disco, Race, MoonHoop, Comet, Harp, Geyser }
    public static readonly List<FishToy> All = new List<FishToy>();

    public Kind kind = Kind.Hoop;
    public SpriteRenderer body;
    [Tooltip("Where the fish aims (the middle of the ring / the ball), local to the decoration.")]
    public Vector2 aim = new Vector2(0f, 0.55f);
    [Tooltip("Extra spots the trick uses (slide in/out, the arches, the clams, the strings), local.")]
    public Vector2[] points;
    [Tooltip("Animation frames for the body (idle, active...).")]
    public Sprite[] frames;
    [Tooltip("Parts that animate on their own (the clams). partFrames: closed/open pairs, 2 per part.")]
    public SpriteRenderer[] parts;
    public Sprite[] partFrames;

    [Header("Play")]
    public int shells = 3, xp = 2;
    [Tooltip("How many fish can play with it at once (drums, race, harp).")]
    [Min(1)] public int players = 1;

    Decoration deco;
    Vector3 bodyBase;
    float bopT = -1f, bopHeight = 0.7f, animT = -1f, frameT;
    float[] partT;
    int spin;
    readonly List<float> harpCrossings = new List<float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); fx.Clear(); }

    void Awake()
    {
        deco = GetComponent<Decoration>();
        if (body != null) bodyBase = body.transform.localPosition;
        partT = new float[parts != null ? parts.Length : 0];
        for (int i = 0; i < partT.Length; i++) partT[i] = -1f;
    }
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public Decoration Deco => deco;
    public string Name => deco != null ? deco.displayName.ToUpperInvariant() : "A TOY";

    // Is it standing in the tank (bought, placed, not being carried)?
    public bool Ready
    {
        get
        {
            var dm = DecorationManager.Instance;
            if (dm == null || deco == null || deco.Carried || deco.Sinking || dm.Placing) return false;
            var item = dm.catalog.Find(c => c != null && c.id == deco.id);
            return item != null && dm.Owned(item) && dm.Placed(item);
        }
    }

    public Vector2 Aim => (Vector2)transform.position + aim * deco.RowScale;
    public Vector2 Point(int i) => points != null && i >= 0 && i < points.Length ? (Vector2)transform.position + points[i] * deco.RowScale : Aim;
    public int PointCount => points != null ? points.Length : 0;
    public float Depth => deco != null ? deco.RowDepth : 0f;
    int Order => deco != null ? deco.SortBase + 8 : 30;

    // ------------------------------------------------------------------ toy reactions

    // the ball pops up and drops back with a bounce, turning a quarter each hop (the comet flies higher)
    public void Bop()
    {
        bopT = 0f; spin = (spin + 1) % 4;
        bopHeight = kind == Kind.Comet ? 1.6f : 0.7f;
        AudioManager.Instance?.PlayBubble();
        if (kind == Kind.Comet) AudioManager.Instance?.PlayWhoosh();
    }

    // the conch puffs a bubble ring that rises; the fish swims through it
    public Transform Puff()
    {
        Animate(0.5f);
        AudioManager.Instance?.PlayBubble();
        var s = Fx("fx_ring");
        if (s == null) return null;
        var go = new GameObject("Bubble ring");
        go.transform.position = Aim;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = s; r.sortingLayerName = "Plants"; r.sortingOrder = Order + 2;
        go.AddComponent<ToyDrift>().Set(new Vector2(0.08f, 0.32f), 5.5f, 0.8f);
        return go.transform;
    }

    // pinwheel: spin for a couple of seconds, flinging sparkles
    public void Spin()
    {
        Animate(2.2f);
        AudioManager.Instance?.PlaySparkle();
        CareFX.Bits(Aim, 10, new[] { new Color(1f, 0.5f, 0.6f), new Color(1f, 0.85f, 0.4f), new Color(0.5f, 0.8f, 1f), new Color(0.6f, 0.95f, 0.6f) }, "Plants", Order + 2, 0.8f);
    }

    // clam drums: clam i opens and plays its note
    public void Hit(int i)
    {
        if (parts == null || i < 0 || i >= parts.Length) return;
        partT[i] = 0.45f;
        SetPart(i, true);
        AudioManager.Instance?.PlayNote(new[] { 0, 4, 7, 12 }[i % 4]);
        CareFX.Pop(Fx("fx_note"), (Vector2)parts[i].transform.position + new Vector2(0f, 0.45f), "Plants", Order + 3, 1.1f);
    }

    // disco pearl: flecks of light sweep across the tank for a few seconds
    public void Disco()
    {
        Animate(4f);
        AudioManager.Instance?.PlaySparkle();
        var s = Fx("fx_fleck");
        if (s == null) return;
        var cam = Camera.main;
        Color[] cols = { new Color(1f, 0.6f, 0.9f, 0.85f), new Color(0.6f, 0.9f, 1f, 0.85f), new Color(1f, 0.95f, 0.6f, 0.85f), Color.white };
        for (int i = 0; i < 18; i++)
        {
            var go = new GameObject("Light fleck");
            go.transform.position = Aim;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s; r.color = cols[i % cols.Length]; r.sortingLayerName = EconomyHub.Layer; r.sortingOrder = 58;
            float ang = i / 18f * Mathf.PI * 2f;
            float speed = Random.Range(1.4f, 2.6f);
            go.AddComponent<ToyDrift>().Set(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.6f) * speed, 3.6f, 1f, true);
        }
    }

    // tide harp: string i chimes. Returns true when this crossing makes a 3-fish chord.
    public void Chime(int i) { AudioManager.Instance?.PlayNote(new[] { 0, 3, 7, 10, 12 }[Mathf.Clamp(i, 0, 4)] + 5); Animate(0.6f); }
    public bool HarpCrossed()
    {
        float now = Time.time;
        harpCrossings.Add(now);
        harpCrossings.RemoveAll(t => now - t > 8f);
        if (harpCrossings.Count < 3) return false;
        harpCrossings.Clear();
        var a = AudioManager.Instance;
        a?.PlayNote(5); a?.PlayNote(9); a?.PlayNote(12); a?.PlayNote(17);
        return true;
    }

    // pearl geyser: a column of bubbles for a few seconds; once a day a pearl pops out too
    public void Erupt()
    {
        Animate(2.6f);
        geyserT = 2.4f;
        AudioManager.Instance?.PlayBubble();
    }
    float geyserT, geyserBubble;

    // ------------------------------------------------------------------ effects that follow a fish

    // moonstone hoop / comet: little stars trail behind `who` for a moment
    public static void StarTrail(Transform who, float seconds, int order)
    {
        if (who == null) return;
        var t = who.gameObject.AddComponent<ToyStarTrail>();
        t.life = seconds; t.order = order;
    }

    // ------------------------------------------------------------------ animation

    void Animate(float seconds) { animT = Mathf.Max(animT, seconds); }

    void SetPart(int i, bool open)
    {
        if (partFrames == null || partFrames.Length < (i + 1) * 2) return;
        parts[i].sprite = partFrames[i * 2 + (open ? 1 : 0)];
    }

    void Update()
    {
        float dt = Time.deltaTime;
        // body frames: alternate while animating (idle frame 0 otherwise; mythic toys shimmer slowly)
        if (body != null && frames != null && frames.Length > 1)
        {
            bool shimmer = deco != null && deco.mythic;
            if (animT > 0f || shimmer)
            {
                frameT += dt * (animT > 0f ? (kind == Kind.Pinwheel ? 14f : 6f) : 1.2f);
                body.sprite = frames[(int)frameT % frames.Length];
            }
            else if (body.sprite != frames[0]) body.sprite = frames[0];
        }
        if (animT > 0f) animT -= dt;
        for (int i = 0; i < partT.Length; i++)
            if (partT[i] >= 0f) { partT[i] -= dt; if (partT[i] < 0f) SetPart(i, false); }

        if (geyserT > 0f)
        {
            geyserT -= dt; geyserBubble -= dt;
            if (geyserBubble <= 0f && deco != null)
            {
                geyserBubble = 0.06f;
                deco.SpawnBubble(Aim + new Vector2(Random.Range(-0.12f, 0.12f), 0.05f), Random.Range(0.6f, 1.2f), Random.Range(1.6f, 2.6f));
            }
        }

        if (body == null || bopT < 0f) return;
        bopT += dt;
        float t = bopT, len = kind == Kind.Comet ? 1.3f : 1f, up = 0.7f * len;
        float h = t < up ? Mathf.Sin(t / up * Mathf.PI) * bopHeight : t < len ? Mathf.Sin((t - up) / (len - up) * Mathf.PI) * 0.15f : 0f;
        if (t >= len) bopT = -1f;
        body.transform.localPosition = bodyBase + new Vector3(0f, Mathf.Round(h * 32f) / 32f, 0f);
        if (kind == Kind.Comet && t < up)
        {
            frameT += dt;
            if (frameT > 0.05f) { frameT = 0f; CareFX.Pop(Fx("fx_star_" + Random.Range(0, 2)), (Vector2)body.transform.position + new Vector2(Random.Range(-0.1f, 0.1f), 0.1f), "Plants", Order + 1, 0.6f); }
        }
        else body.transform.localRotation = Quaternion.Euler(0f, 0f, -90f * (spin + (t < 0.7f ? Mathf.Floor(t / 0.35f) : 2)));
    }

    static readonly Dictionary<string, Sprite> fx = new Dictionary<string, Sprite>();
    public static Sprite Fx(string name)
    {
        if (!fx.TryGetValue(name, out var s) || s == null) { s = Resources.Load<Sprite>("Care/" + name); fx[name] = s; }
        return s;
    }
}

// A little sprite that drifts, fades and disappears (bubble rings, light flecks).
public class ToyDrift : MonoBehaviour
{
    Vector2 vel; float life, age, wobble; bool slow; SpriteRenderer sr; Vector2 pos;
    public void Set(Vector2 velocity, float lifetime, float wobbleAmount, bool slowDown = false)
    { vel = velocity; life = lifetime; wobble = wobbleAmount; slow = slowDown; }
    void Start() { sr = GetComponent<SpriteRenderer>(); pos = transform.position; }
    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (slow) vel *= Mathf.Pow(0.55f, dt);
        pos += vel * dt;
        float x = pos.x + Mathf.Sin(age * 2.2f) * 0.05f * wobble;
        transform.position = new Vector3(EconomyHub.Snap(x), EconomyHub.Snap(pos.y), 0f);
        float left = life - age;
        if (left <= 0f) { Destroy(gameObject); return; }
        if (sr != null && left < 0.8f) { var c = sr.color; c.a = Mathf.Min(c.a, left / 0.8f); sr.color = c; }
    }
}

// Stars that fall off a fish for a moment (moonstone hoop).
public class ToyStarTrail : MonoBehaviour
{
    public float life = 1.5f; public int order = 40;
    float t;
    void Update()
    {
        life -= Time.deltaTime; t -= Time.deltaTime;
        if (life <= 0f) { Destroy(this); return; }
        if (t > 0f) return;
        t = 0.07f;
        CareFX.Pop(FishToy.Fx("fx_star_" + Random.Range(0, 2)), (Vector2)transform.position + Random.insideUnitCircle * 0.15f, "Plants", order, 0.8f);
    }
}
