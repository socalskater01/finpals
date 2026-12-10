using UnityEngine;

// OLIVE the shopkeeper (an octopus) in the tank: she SWIMS in from a random edge of the screen
// (left, right or above) like a real octopus - the arm crown opens slowly, then snaps shut in a
// quick power stroke that pushes her along - leaving faint puffs of ink behind each stroke, settles
// on the sand and opens shop with a bubble bobbing over her hat. At rest her arms ripple and curl.
// Tap her for her shop (OliveShopUI). After a few minutes she waves goodbye and swims off the same
// way - never while you're browsing. CALM TANK: no ink.
// Art: Resources/Olive/swim_0..7, idle_0..7, wave_0..1 (olive_hd_art.py; facing right, pivot at the feet).
public class OliveMerchant : MonoBehaviour
{
    public static OliveMerchant Active { get; private set; }
    public const string NAME = "OLIVE";

    public float speed = 1.1f;            // average swim speed (world units / s)
    public float floorY = -4.1f;
    const float SWIM_CYCLE = 0.95f;       // one open-and-snap stroke
    const float INK_ALPHA = 1f;           // full strength: the puff art itself is soft, see-through ink

    enum S { Arriving, Open, Leaving }
    S s;
    Sprite[] swim, idle, wave, inkFrames;
    Sprite bubbleSprite;
    SpriteRenderer sr, bubble;
    Vector2 pos, target, exit, from;
    float swimT, idleT, waveT, nextWave, stayLeft, swayPhase;
    int lastSwimFrame = -1;
    bool facingRight;
    string layer; int order;
    readonly System.Collections.Generic.List<(SpriteRenderer r, float t, Vector2 drift)> puffs =
        new System.Collections.Generic.List<(SpriteRenderer, float, Vector2)>();

    public OliveStock Stock { get; private set; }
    public float StayLeft => stayLeft;
    public bool IsReady => s == S.Open;
    public bool IsLeaving => s == S.Leaving;
    public Vector2 HeadPosition => new Vector2(pos.x, pos.y + 1.3f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    public static OliveMerchant Arrive(float staySeconds, OliveStock stock, Material material, string layer, int order)
    {
        var cam = Camera.main;
        if (cam == null || Active != null) return null;
        var go = new GameObject("Olive (shopkeeper)");
        var m = go.AddComponent<OliveMerchant>();
        m.sr = go.AddComponent<SpriteRenderer>();
        if (material != null) m.sr.sharedMaterial = material;
        m.sr.sortingLayerName = layer; m.sr.sortingOrder = order;
        var b = new GameObject("Open bubble");
        b.transform.SetParent(go.transform, false);
        m.bubble = b.AddComponent<SpriteRenderer>();
        m.bubble.sortingLayerName = layer; m.bubble.sortingOrder = order + 1;
        m.bubble.enabled = false;

        m.layer = layer; m.order = order;
        // land on a clear patch of sand anywhere in the tank (either half of the wide tank), and come
        // in from the edges of THAT half of the tank
        m.target = new Vector2(PickLanding(m.floorY), m.floorY);
        var half = TankSpace.HalfRect(TankSpace.HalfAt(m.target.x));
        m.pos = m.from = EdgePoint(half.min, half.max);
        m.exit = EdgePoint(half.min, half.max);
        m.facingRight = m.target.x > m.pos.x;
        m.swayPhase = Random.value * 6.28f;
        m.stayLeft = staySeconds;
        m.Stock = stock;
        m.nextWave = Random.Range(3f, 6f);
        TaskToast.Show(NAME + " THE SHOPKEEPER IS VISITING!");
        return m;
    }

    void Awake()
    {
        swim = Load("swim", 8); idle = Load("idle", 8); wave = Load("wave", 2);
        inkFrames = new Sprite[4];
        for (int i = 0; i < 4; i++) inkFrames[i] = Resources.Load<Sprite>("Critters/ink_" + i);
        bubbleSprite = Resources.Load<Sprite>("Care/olive_bubble");
        Active = this;
    }
    void OnDestroy()
    {
        if (Active == this) Active = null;
        foreach (var p in puffs) if (p.r != null) Destroy(p.r.gameObject);
    }

    // A spot on the sand with nothing on it or in front of it, so she's in plain view (ClearSand):
    // anywhere in the tank, 60% of the time in the half you're looking at if it has room.
    static float PickLanding(float floorY) => ClearSand.Pick(floorY, 1.0f, 2.0f, 0.6f);

    // a point just outside the view: off the left or right side (any height above the sand) or
    // off the top - octopuses don't come up out of the sand
    static Vector2 EdgePoint(Vector2 lo, Vector2 hi)
    {
        float r = Random.value;
        float midY = Random.Range(Mathf.Lerp(lo.y, hi.y, 0.35f), hi.y - 0.5f);
        if (r < 0.36f) return new Vector2(lo.x - 1.6f, midY);
        if (r < 0.72f) return new Vector2(hi.x + 1.6f, midY);
        return new Vector2(Random.Range(lo.x + 2f, hi.x - 2f), hi.y + 1.2f);
    }

    static Sprite[] Load(string n, int count)
    {
        var a = new Sprite[count];
        for (int i = 0; i < count; i++) a[i] = Resources.Load<Sprite>("Olive/" + n + "_" + i);
        return a;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool browsing = OliveShopUI.IsOpenNow;
        Sprite frame;
        if (s == S.Open)
        {
            if (!browsing) stayLeft -= dt;
            if (stayLeft <= 0f && !browsing) Leave();
        }
        if (s == S.Arriving || s == S.Leaving)
        {
            Vector2 goal = s == S.Arriving ? target : exit;
            // the stroke: open slowly (frames 0-4, drifting), snap shut (5-7, the push)
            swimT += dt;
            int f = (int)(swimT / SWIM_CYCLE * 8f) % 8;
            float push = f >= 5 ? 2.3f : 0.55f;
            Vector2 to = goal - pos;
            float dist = to.magnitude;
            float step = Mathf.Min(speed * push * dt, dist);
            if (dist > 0.0001f)
            {
                Vector2 dir = to / dist;
                pos += dir * step;
                if (Mathf.Abs(dir.x) > 0.15f) facingRight = dir.x > 0f;
                if ((f == 5 && lastSwimFrame != 5) || (f == 7 && lastSwimFrame != 7))   // two puffs a stroke: a trail
                    Ink(pos - dir * 0.35f + Vector2.up * 0.55f, -dir);
            }
            lastSwimFrame = f;
            frame = swim[f];
            if (s == S.Arriving && dist < 0.001f) { s = S.Open; Wave(); AudioManager.Instance?.PlayBubble(); }
            if (s == S.Leaving && dist < 0.001f) { Destroy(gameObject); return; }
        }
        else if (waveT > 0f) { waveT -= dt; frame = wave[(int)(waveT * 5f) % 2]; }
        else
        {
            idleT += dt;
            frame = idle[(int)(idleT * 6f) % 8];                    // arms ripple base-to-tip, tips curl
            nextWave -= dt;
            if (nextWave <= 0f) { Wave(); nextWave = Random.Range(6f, 10f); }
        }
        sr.sprite = frame;
        sr.flipX = !facingRight;
        // a gentle sway while swimming so the path isn't ruler-straight
        float sway = (s == S.Open) ? 0f : Mathf.Sin(Time.time * 1.7f + swayPhase) * 0.12f;
        transform.position = new Vector3(EconomyHub.Snap(pos.x), EconomyHub.Snap(pos.y + sway), 0f);
        UpdateInk(dt);

        bubble.enabled = s == S.Open && !browsing && bubbleSprite != null;
        if (bubble.enabled)
        {
            bubble.sprite = bubbleSprite;
            float bob = Mathf.Round(Mathf.Sin(Time.time * 2.6f) * 1.5f) / 32f;
            bubble.transform.localPosition = new Vector3((facingRight ? -14f : 14f) / 32f, 50f / 32f + bob, 0f);
        }
    }

    // a light puff of ink left behind on each power stroke; it swells, drifts back and fades
    void Ink(Vector2 at, Vector2 back)
    {
        if (GameSettings.CalmTank || inkFrames[0] == null) return;
        var go = new GameObject("Olive ink");
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerName = layer; r.sortingOrder = order - 1;
        r.sprite = inkFrames[0];
        r.color = new Color(0.04f, 0.03f, 0.07f, INK_ALPHA);              // near-black octopus ink
        go.transform.position = new Vector3(EconomyHub.Snap(at.x), EconomyHub.Snap(at.y), 0f);
        puffs.Add((r, 0f, back * 0.25f + Random.insideUnitCircle * 0.05f));
    }

    void UpdateInk(float dt)
    {
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            if (p.r == null) { puffs.RemoveAt(i); continue; }
            p.t += dt;
            const float LIFE = 3.0f;
            if (p.t >= LIFE) { Destroy(p.r.gameObject); puffs.RemoveAt(i); continue; }
            float u = p.t / LIFE;
            p.r.sprite = inkFrames[Mathf.Min(3, (int)(u * 4f))];
            var c = p.r.color; c.a = INK_ALPHA * (1f - u * u); p.r.color = c;          // stays dark, then fades
            var at = (Vector2)p.r.transform.position + p.drift * dt;
            p.r.transform.position = new Vector3(at.x, at.y + 0.05f * dt, 0f);
            puffs[i] = p;
        }
    }

    public void Wave() { waveT = 1.2f; }
    public void Leave() { if (s == S.Leaving) return; s = S.Leaving; Wave(); }

    public static bool TryTap(Vector2 world)
    {
        var m = Active;
        if (m == null || m.s != S.Open || m.sr.sprite == null) return false;
        var b = m.sr.bounds;
        b.Expand(0.25f);
        if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) return false;
        m.Wave();
        AudioManager.Instance?.PlayButton();
        OliveShopUI.Show(m);
        return true;
    }
}
