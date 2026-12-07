using System.Collections.Generic;
using UnityEngine;

// A seagrass bed drawn as pixel art at runtime: a clump of tall ribbon blades that TWIST as
// they rise (each narrows to a 1px edge and flips between its light and dark face, so it reads
// as a spiralling ribbon), sway, and always keep growing. A trim swipe that starts on the bed
// cuts exactly the blades the finger crosses, at the finger's height; the clippings drift
// down and CurrencyManager pays for real cuts. Blade maths runs in ART texels (32 per unit, the
// old game pixel); it's painted into a K x finer texture (128 PPU, HD) so the sway, the taper and
// the twist are smooth, with thin edge lines and a light midrib. Rooted at this transform's
// position (bottom-centre of the bed).
// Beds grow in the same three ROWS as the decor (SeagrassGarden sprouts new ones over time):
//   Front  : full size, on the front sand, in front of fish swimming further back
//   Middle : drawn 85% (natively, still crisp), on the middle sand, a little hazy
//   Back   : drawn 70%, on the back sand, hazier, behind everything but the back glass, and it
//            drifts with the phone tilt like the back row of decor
// A bed trimmed right down to stubs withers away (making room for new growth).
[RequireComponent(typeof(SpriteRenderer))]
public class Seagrass : MonoBehaviour
{
    const float PPU = 32f;      // art texels per world unit (all the blade maths)
    const int K = 4;            // HD: fine pixels per art texel (the texture is 128 PPU)
    public static readonly List<Seagrass> All = new List<Seagrass>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    [Header("Row")]
    public Decoration.Row row = Decoration.Row.Front;
    // sorting: front grass sits between the middle and front decor; middle grass in front of far
    // fish (Plants -40..-34); back grass behind them and the back-row decor (-60)
    static readonly int[] ROW_ORDER = { 0, -30, -65 };
    static readonly float[] ROW_SCALE = { 1f, 0.85f, 0.7f };
    static readonly float[] ROW_HAZE = { 0f, 0.2f, 0.42f };
    static readonly float[] ROW_TILT = { 0f, 0.4f, 0.8f };
    [Range(0f, 0.3f)] public float witherBelow = 0.07f;      // trimmed shorter than this -> withers away

    [Header("Shape")]
    public int blades = 9;
    public float bedWidth = 1.4f;               // world units
    public float maxWorldHeight = 5f;           // tallest a blade can grow
    [Range(0.1f, 1f)] public float startHeight = 0.7f;
    public int seed = 1;

    [Header("Growth / motion")]
    public float growthPerSec = 0.006f;         // world units / second (it always grows back)
    public float youngBoost = 4f;               // a newly sprouted bed shoots up this much faster...
    [HideInInspector] public bool sprout;       // ...until it's a third grown (trimmed beds regrow at the normal pace)
    public float swayPixels = 3f;               // how far the tips drift
    public float swaySpeed = 0.8f;
    public float redrawFps = 10f;

    [Header("Colours")]
    public Color lightFace = new Color32(142, 206, 104, 255);
    public Color midFace = new Color32(88, 166, 84, 255);
    public Color darkFace = new Color32(46, 112, 66, 255);
    public Color edgeLine = new Color32(30, 78, 54, 255);

    struct Blade { public float x, len, maxLen, grow, twistFreq, twistPhase, swayPhase, wiggle, waveFreq; public int width; public bool blunt; public float bluntAt; }

    Blade[] b;
    SpriteRenderer sr;
    float S = 1f, homeX, frontY, witherT = -1f;
    MaterialPropertyBlock mpb;
    static readonly int FOG = Shader.PropertyToID("_Fog");
    Texture2D tex;
    Color32[] px;
    int tw, th;
    float redrawT;
    static Sprite[] clips;

    // 0..1: how grown the bed is (TankUpkeep: overgrown -> stress; breeding: tall enough to nest)
    public float height { get; private set; }
    public float WorldHeight { get; private set; }          // tallest blade right now (world units)
    public Vector2 Base => transform.position;
    public float Width => bedWidth * S;
    public float HomeX => homeX;
    public bool Withering => witherT >= 0f;
    public float HeightFraction => height;

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        S = ROW_SCALE[(int)row];
        homeX = transform.position.x; frontY = transform.position.y;
        tw = Mathf.CeilToInt(bedWidth * S * PPU + swayPixels * S * 2 + 8);
        th = Mathf.CeilToInt(maxWorldHeight * S * PPU + 2);
        tex = new Texture2D(tw * K, th * K, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[tw * K * th * K];
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tw * K, th * K), new Vector2(0.5f, 0f), PPU * K, 0, SpriteMeshType.FullRect);

        var rng = new System.Random(seed);
        float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);
        b = new Blade[blades];
        float span = bedWidth * S * PPU;
        for (int i = 0; i < blades; i++)
        {
            float maxLen = maxWorldHeight * S * PPU * R(0.62f, 1f);
            b[i] = new Blade
            {
                x = tw * 0.5f - span * 0.5f + span * (blades == 1 ? 0.5f : (float)i / (blades - 1)) + R(-2f, 2f),
                maxLen = maxLen,
                len = maxLen * startHeight * R(0.7f, 1.1f),
                grow = R(0.7f, 1.3f),
                twistFreq = R(0.07f, 0.12f),
                twistPhase = R(0f, 6.28f),
                swayPhase = R(0f, 6.28f),
                wiggle = R(1.2f, 3f),
                waveFreq = R(0.03f, 0.055f),
                width = row == Decoration.Row.Back ? (rng.NextDouble() < 0.5 ? 3 : 2)
                      : row == Decoration.Row.Middle ? 3 : (rng.NextDouble() < 0.5 ? 4 : 3),
            };
        }
        if (clips == null || clips[0] == null)
            clips = new[] { Resources.Load<Sprite>("Grass/clip_0"), Resources.Load<Sprite>("Grass/clip_1"), Resources.Load<Sprite>("Grass/clip_2") };
        Measure();
        Draw();
    }

    void Start()
    {
        sr.sortingLayerName = "Plants";
        sr.sortingOrder = ROW_ORDER[(int)row] + (row == Decoration.Row.Front ? sr.sortingOrder : 0);
        if (!Application.isPlaying) return;
        var haze = Resources.Load<Material>("PropHaze");                  // water haze + sunlight, like the decor
        if (haze != null) sr.sharedMaterial = haze;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        sr.GetPropertyBlock(mpb); mpb.SetFloat(FOG, ROW_HAZE[(int)row]); sr.SetPropertyBlock(mpb);
    }

    // stand on our row's strip of sand; back rows drift with the phone tilt like the back glass
    void LateUpdate()
    {
        float y = frontY;
        if (row != Decoration.Row.Front)
        {
            var cam = Camera.main;
            float bottom = cam != null ? cam.transform.position.y - cam.orthographicSize : -4.22f;
            float band = DepthFX.Instance != null ? DepthFX.Instance.floorDepth : 22f;
            y = row == Decoration.Row.Middle ? bottom + (band * 0.5f + 1f) / PPU : bottom + (band - 3f) / PPU;
        }
        Vector2 off = Vector2.zero;
        var d = DepthFX.Instance;
        if (d != null && row != Decoration.Row.Front)
        {
            var t = d.TiltOffsetPixels * ROW_TILT[(int)row];
            off = new Vector2(Mathf.Round(t.x), Mathf.Round(t.y)) / PPU;
        }
        transform.position = new Vector3(Px.Snap(homeX) + off.x, Px.Snap(y) + off.y, 0f);
    }

    // Shrink away and disappear (trimmed to stubs).
    public void Wither() { if (witherT < 0f) witherT = 0f; }

    void Update()
    {
        if (witherT >= 0f)
        {
            witherT += Time.deltaTime;
            for (int i = 0; i < b.Length; i++) b[i].len = Mathf.Max(0f, b[i].len - 12f * Time.deltaTime);
            var c = sr.color; c.a = Mathf.Clamp01(1f - witherT / 2.5f); sr.color = c;
            Measure(); Draw();
            if (witherT >= 2.5f) Destroy(gameObject);
            return;
        }
        if (sprout && height >= 0.33f) sprout = false;
        float grow = growthPerSec * PPU * S * Time.deltaTime * (sprout ? youngBoost : 1f);
        for (int i = 0; i < b.Length; i++)
        {
            b[i].len = Mathf.Min(b[i].maxLen, b[i].len + grow * b[i].grow);
            if (b[i].blunt && b[i].len > b[i].bluntAt + 6f) b[i].blunt = false;   // regrown a fresh tip
        }
        Measure();
        redrawT += Time.deltaTime;
        if (redrawT >= 1f / Mathf.Max(1f, redrawFps)) { redrawT = 0f; Draw(); }
    }

    void Measure()
    {
        float sum = 0f, full = 0f, top = 0f;
        foreach (var bl in b) { sum += bl.len; full += bl.maxLen; top = Mathf.Max(top, bl.len); }
        height = full > 0f ? sum / full : 0f;                   // 1 = every blade fully grown
        WorldHeight = top / PPU;
    }

    // blade centre x (texels) at height y, including sway and a slight wave
    float BladeX(in Blade bl, float y, float t)
    {
        float u = y / Mathf.Max(1f, maxWorldHeight * S * PPU);
        float sway = Mathf.Sin(t * swaySpeed + bl.swayPhase + u * 1.5f) * swayPixels * S * Mathf.Pow(u, 1.4f);
        float wave = Mathf.Sin(y * bl.waveFreq + bl.twistPhase) * bl.wiggle;
        return bl.x + sway + wave;
    }

    void Draw()
    {
        var clear = new Color32(0, 0, 0, 0);
        for (int i = 0; i < px.Length; i++) px[i] = clear;
        float t = Time.time;
        Color32 L = lightFace, M = midFace, D = darkFace, E = edgeLine;
        Color32 V = Color32.Lerp(lightFace, Color.white, 0.22f);                   // midrib on the light face
        int W = tw * K, Hh = th * K;
        float edge = K * 0.5f;                                                     // edge lines: half an art texel

        for (int i = 0; i < b.Length; i++)
        {
            var bl = b[i];
            float lenF = bl.len * K;
            for (int yf = 0; yf < lenF && yf < Hh; yf++)
            {
                float y = (yf + 0.5f) / K;                                         // art texels
                float cx = BladeX(bl, y, t) * K;
                float tw01 = Mathf.Cos(y * bl.twistFreq + bl.twistPhase);           // twist: face turns as it rises
                float half = Mathf.Max(0.5f, bl.width * 0.5f * Mathf.Abs(tw01)) * K;
                if (!bl.blunt)
                {
                    float fromTip = (lenF - 1 - yf) / K;                            // taper smoothly to a point
                    if (fromTip < 3.5f) half = Mathf.Min(half, (0.25f + fromTip * 0.4f) * K);
                }
                else if (lenF - 1 - yf < K * 0.5f) half = Mathf.Min(half, half * 0.8f); // a cut end: squared off
                half = Mathf.Max(half, 1f);
                int x0 = Mathf.RoundToInt(cx - half), x1 = Mathf.RoundToInt(cx + half) - 1;
                if (x1 < x0) x1 = x0;
                bool front = tw01 > 0f;
                bool edgeOn = Mathf.Abs(tw01) < 0.22f;                              // seen edge-on at the twist
                float mid = (x0 + x1) * 0.5f;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= W) continue;
                    Color32 c;
                    if (edgeOn) c = E;
                    else if (front) c = x > x1 - edge && x1 - x0 >= 3 ? M : (Mathf.Abs(x - mid) < 0.75f && x1 - x0 >= 6 ? V : L);
                    else c = x < x0 + edge && x1 - x0 >= 3 ? E : D;
                    px[yf * W + x] = c;
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false);
    }

    // ---- interaction ---------------------------------------------------------------------

    // Is this world point over the bed (used to decide trim vs wipe when a swipe starts)?
    public bool ContainsColumn(Vector2 p)
    {
        if (Withering) return false;
        float halfW = bedWidth * S * 0.5f + 0.15f;
        Vector2 o = Base;
        return p.x >= o.x - halfW && p.x <= o.x + halfW && p.y >= o.y - 0.3f && p.y <= o.y + WorldHeight + 0.2f;
    }

    // Cut every blade the finger's path (from->to, world) crosses, at the finger's height.
    // Returns how much blade was cut, in world units.
    public float Cut(Vector2 from, Vector2 to)
    {
        Vector2 o = (Vector2)transform.position - new Vector2(tw * 0.5f / PPU, 0f);   // texture bottom-left in world
        Vector2 a = (from - o) * PPU, c = (to - o) * PPU;
        float t = Time.time, total = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            // where along the swipe is this blade? (use the blade's x around the finger height)
            float yMid = Mathf.Clamp((a.y + c.y) * 0.5f, 0f, b[i].len);
            float bx = BladeX(b[i], yMid, t);
            float xmin = Mathf.Min(a.x, c.x) - 1.5f, xmax = Mathf.Max(a.x, c.x) + 1.5f;
            if (bx < xmin || bx > xmax) continue;
            float u = Mathf.Approximately(c.x, a.x) ? 0.5f : Mathf.Clamp01((bx - a.x) / (c.x - a.x));
            float fy = Mathf.Lerp(a.y, c.y, u);                                      // finger height at the blade
            float newLen = Mathf.Max(3f, fy);
            if (newLen >= b[i].len - 1f) continue;                                    // passed above the tip

            float cut = b[i].len - newLen;
            b[i].len = newLen; b[i].blunt = true; b[i].bluntAt = newLen;
            total += cut / PPU;

            // clippings drift down from the cut
            int n = Mathf.Clamp(Mathf.RoundToInt(cut / 14f), 1, 3);
            Vector2 at = o + new Vector2(bx, newLen) / PPU;
            for (int k = 0; k < n; k++)
            {
                var clip = clips != null ? clips[Random.Range(0, clips.Length)] : null;
                var bit = FallingBit.Spawn(clip, at + new Vector2(Random.Range(-0.05f, 0.05f), Random.Range(0f, cut / PPU)), sr.sortingOrder + 1);
                if (bit != null)
                {
                    bit.GetComponent<SpriteRenderer>().sortingLayerID = sr.sortingLayerID;
                    bit.life = 1.8f; bit.popMin = new Vector2(-0.25f, 0f); bit.popMax = new Vector2(0.25f, 0.2f);
                }
            }
        }
        if (total > 0f) { Measure(); Draw(); }
        if (total > 0f && height < witherBelow) Wither();                          // trimmed to stubs: it withers away
        return total;
    }
}
