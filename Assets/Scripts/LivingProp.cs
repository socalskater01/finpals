using System.Collections.Generic;
using UnityEngine;

// Brings one of OLIVE's garden / TIDAL pieces to life: plays its frames, pulses its additive glow,
// and lets off bubbles and sparkles. Styles:
//   Loop / PingPong : just the frames (coral puffs, anemone sways, kelp glints, the moonflower opens...)
//   Clam            : the STORM PEARL CLAM - shut for a while, creaks open, lightning crackles round the
//                     storm pearl (glow flashes, a burst of sparks), then it shuts again. Tap it to open it.
//   Mermaid         : MARINA - her 8-frame loop, and she waves (the last two frames) at fish that come
//                     close, and every so often anyway.
//   Whirlpool       : the arms turn, sparkles are drawn in round the eye and bubbles spiral up the spout.
// Built by FINPALS > Build Olive Items (OliveItemsBuilder); art from olive_items_art.py.
public class LivingProp : MonoBehaviour
{
    public enum Style { Loop, PingPong, Clam, Mermaid, Whirlpool }

    public Style style = Style.Loop;
    public SpriteRenderer body;
    public Sprite[] frames;
    public float fps = 4f;

    [Header("Glow (additive)")]
    public SpriteRenderer glow;
    public float glowMin = 0.45f, glowMax = 0.9f, glowSpeed = 1.4f;

    [Header("Bubbles")]
    [Tooltip("Seconds between bubbles (0 = none).")] public float bubbleEvery;
    public Vector2 bubbleFrom;                     // local, at full size
    public float bubbleSpread = 0.2f;

    [Header("Sparkles (additive)")]
    [Tooltip("Seconds between sparkles (0 = none).")] public float sparkEvery;
    public Sprite[] sparks;
    public Color sparkColor = Color.white;
    public Rect sparkArea = new Rect(-0.3f, 0f, 0.6f, 0.6f);   // local, at full size
    public float sparkRise = 0.25f, sparkLife = 1.2f;

    public static readonly List<LivingProp> All = new List<LivingProp>();

    Decoration deco;
    float t, seqT, nextSeq, glowT;
    int seq;                                        // clam: 0 shut, 1 opening, 2 crackling, 3 closing
    float sparkT, bubbleT, fishCheck, waveT;
    readonly List<Spark> live = new List<Spark>();
    static Material addMat;

    class Spark { public Transform tr; public SpriteRenderer sr; public Vector2 p, v; public float age, life, a; public bool orbit; public float ang, rad; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Awake()
    {
        deco = GetComponent<Decoration>();
        t = Random.Range(0f, 3f);
        nextSeq = Random.Range(3f, 7f);
        if (addMat == null && glow != null) addMat = glow.sharedMaterial;
    }

    float Scale => deco != null ? deco.RowScale : 1f;
    int Order => (deco != null ? deco.SortBase : 20) + 8;
    bool Busy => deco != null && (deco.Carried || deco.Sinking);

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt; glowT += dt;
        float glowBoost = 0f;
        if (body != null && frames != null && frames.Length > 0)
        {
            switch (style)
            {
                case Style.Clam: glowBoost = Clam(dt); break;
                case Style.Mermaid: Mermaid(dt); break;
                default:
                    int n = frames.Length;
                    int k = (int)(t * fps);
                    if (style == Style.PingPong && n > 1) { int m = (n - 1) * 2; k %= m; if (k >= n) k = m - k; }
                    body.sprite = frames[k % n];
                    break;
            }
        }

        if (glow != null)
        {
            float g = Mathf.Lerp(glowMin, glowMax, 0.5f + 0.5f * Mathf.Sin(glowT * glowSpeed));
            if (style == Style.Clam) g = seq == 0 ? glowMin * 0.3f : Mathf.Max(g, glowBoost);
            var c = glow.color; c.a = Mathf.Clamp01(g); glow.color = c;
        }

        if (!Busy && !GameSettings.CalmTank)
        {
            if (bubbleEvery > 0f && (bubbleT -= dt) <= 0f)
            {
                bubbleT = bubbleEvery * Random.Range(0.6f, 1.4f);
                Vector2 at = transform.TransformPoint(bubbleFrom * Scale) + new Vector3(Random.Range(-bubbleSpread, bubbleSpread), 0f, 0f);
                if (deco != null) deco.SpawnBubble(at, Random.Range(0.5f, 0.9f) * Scale);
            }
            if (sparkEvery > 0f && sparks != null && sparks.Length > 0 && (sparkT -= dt) <= 0f && (style != Style.Clam || seq == 2))
            {
                sparkT = sparkEvery * Random.Range(0.6f, 1.4f);
                Spawn(style == Style.Whirlpool);
            }
        }
        UpdateSparks(dt);
    }

    // ---------------- the storm pearl clam
    float Clam(float dt)
    {
        seqT += dt;
        switch (seq)
        {
            case 0:
                body.sprite = frames[0];
                if ((nextSeq -= dt) <= 0f) Open();
                return 0f;
            case 1:
                int f = 1 + (int)(seqT * 8f);
                if (f >= 4) { seq = 2; seqT = 0f; f = 4; Burst(10); AudioManager.Instance?.PlaySparkle(); }
                body.sprite = frames[Mathf.Min(f, frames.Length - 1)];
                return 0.6f;
            case 2:
                // crackle: a different bolt every few hundredths of a second, the glow flashing with it
                int bolt = 4 + ((int)(seqT * 14f) * 7 % 3);
                bool flash = ((int)(seqT * 14f) % 5) == 0;
                body.sprite = frames[Mathf.Min(bolt, frames.Length - 1)];
                if (seqT > 3.2f) { seq = 3; seqT = 0f; }
                return flash ? 1f : 0.75f;
            default:
                int c = 3 - (int)(seqT * 7f);
                if (c <= 0) { seq = 0; seqT = 0f; nextSeq = Random.Range(8f, 14f); c = 0; }
                body.sprite = frames[Mathf.Clamp(c, 0, frames.Length - 1)];
                return 0.5f;
        }
    }

    void Open() { if (seq == 0) { seq = 1; seqT = 0f; AudioManager.Instance?.PlayBubble(); } }

    // ---------------- the mermaid
    void Mermaid(float dt)
    {
        fishCheck -= dt;
        if (waveT <= 0f && fishCheck <= 0f)
        {
            fishCheck = 0.5f;
            Vector2 me = transform.position;
            foreach (var f in FishController.All)
                if (f != null && ((Vector2)f.transform.position - me).sqrMagnitude < 1.4f) { waveT = 1.6f; nextSeq = Random.Range(9f, 15f); break; }
        }
        if ((nextSeq -= dt) <= 0f && waveT <= 0f) { waveT = 1.6f; nextSeq = Random.Range(9f, 15f); }
        if (waveT > 0f && frames.Length >= 10)
        {
            waveT -= dt;
            body.sprite = frames[8 + (int)(waveT * 5f) % 2];
            return;
        }
        body.sprite = frames[(int)(t * fps) % Mathf.Min(8, frames.Length)];
    }

    // ---------------- sparkles
    void Burst(int n) { for (int i = 0; i < n; i++) Spawn(false, true); }

    void Spawn(bool orbit, bool burst = false)
    {
        var go = new GameObject("Sparkle");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sparks[Random.Range(0, sparks.Length)];
        if (addMat != null) sr.sharedMaterial = addMat;
        sr.sortingLayerName = "Plants"; sr.sortingOrder = Order;
        sr.color = sparkColor;
        float s = Scale;
        var sp = new Spark { tr = go.transform, sr = sr, life = sparkLife * Random.Range(0.7f, 1.3f), a = sparkColor.a, orbit = orbit };
        var a = sparkArea;
        if (orbit)
        {
            sp.ang = Random.Range(0f, Mathf.PI * 2f); sp.rad = a.width * 0.5f;
        }
        else if (burst)
        {
            sp.p = transform.TransformPoint(a.center * s);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            sp.v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.7f + 0.3f) * Random.Range(0.6f, 1.4f) * s;
            sp.life = Random.Range(0.4f, 0.7f);
        }
        else
        {
            sp.p = transform.TransformPoint(new Vector2(Random.Range(a.xMin, a.xMax), Random.Range(a.yMin, a.yMax)) * s);
            sp.v = new Vector2(Random.Range(-0.05f, 0.05f), sparkRise) * s;
        }
        go.transform.localScale = Vector3.one * s;
        live.Add(sp);
        Place(sp);
    }

    void UpdateSparks(float dt)
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var sp = live[i];
            sp.age += dt;
            if (sp.tr == null || sp.age >= sp.life) { if (sp.tr != null) Destroy(sp.tr.gameObject); live.RemoveAt(i); continue; }
            if (sp.orbit)
            {
                // drawn in round the whirlpool's eye, climbing the spout as it goes
                float u = sp.age / sp.life;
                sp.ang += dt * (2.5f + u * 6f);
                float r = sp.rad * (1f - u * 0.85f);
                var c = sparkArea.center;
                sp.p = transform.TransformPoint(new Vector2(c.x + Mathf.Cos(sp.ang) * r, c.y + Mathf.Sin(sp.ang) * r * 0.28f + u * sparkRise * 4f) * Scale);
            }
            else
            {
                sp.p += sp.v * dt;
                sp.v *= 1f - dt * 1.5f;
            }
            float k = sp.age / sp.life;
            float tw = (int)(sp.age * 10f) % 3 == 0 ? 0.55f : 1f;                    // a pixel twinkle
            var col = sparkColor; col.a = sp.a * (1f - k * k) * tw; sp.sr.color = col;
            Place(sp);
        }
    }

    // on the art grid (32 per unit): the sparkles are odd-sized (3 / 5 px) with a centre pivot, so they
    // sit on pixel centres - then no little cross ever gets half its pixels cut off
    static void Place(Spark sp)
    {
        const float G = Px.ArtPPU;
        sp.tr.position = new Vector3((Mathf.Floor(sp.p.x * G) + 0.5f) / G, (Mathf.Floor(sp.p.y * G) + 0.5f) / G, 0f);
    }

    void OnDestroy() { foreach (var sp in live) if (sp.tr != null) Destroy(sp.tr.gameObject); live.Clear(); }

    // tap the storm pearl clam to make it open (other pieces: a tap moves them, as usual)
    public static bool TryTap(Vector2 world)
    {
        var dm = DecorationManager.Instance;
        if (dm != null && (dm.Placing || dm.Carrying)) return false;
        foreach (var lp in All)
            if (lp != null && lp.style == Style.Clam && lp.deco != null && !lp.Busy && lp.deco.Contains(world))
            {
                if (lp.seq == 0) lp.Open(); else if (lp.seq == 2) lp.Burst(6);
                return true;
            }
        return false;
    }
}
