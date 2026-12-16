using System.Collections.Generic;
using UnityEngine;

// Algae on the tank glass. Spores land in random places, thicken into blotches and creep
// outward irregularly, and keep coming back — so the glass keeps needing a clean. Swiping
// clears only where the finger passes (soft brush: thick patches may need a second pass,
// and any residue left behind regrows).
//
// Drawn as ONE screen-sized pixel-art texture in front of the fish: the maths runs in art pixels
// (32 per unit), the texture has K x K texels per art pixel (HD: 64 PPU - finer specks and smoother
// blotch edges; 128 would be 2M texels re-shaded every growth tick, too heavy for phones). Density lives on a coarser grid (2x2 px cells), sampled bilinearly + per-pixel
// noise so blotch edges come out organic and speckled. Coverage (0..1, the mean density) is
// what TankUpkeep feeds into fish stress and the breeding check.
public class AlgaeLayer : MonoBehaviour
{
    [Header("Growth")]
    public float tickInterval = 0.4f;
    public float thickenRate = 0.12f;                   // how fast a patch gets denser
    public float spreadRate = 1.1f;                     // how readily a dense edge creeps outward
    public float spreadFrom = 0.25f;                    // neighbour density needed to creep
    public Vector2 sporeEvery = new Vector2(7f, 13f);    // seconds between new random patches
    public float firstSporeDelay = 4f;

    [Header("Wiping")]
    public float brushRadius = 0.45f;   // world units
    public float wipeStrength = 0.35f;  // density removed at the brush centre per stamp

    [Header("FX (spawn rates tied to how much algae is actually removed)")]
    public float fleckEvery = 90f;      // density cleared per falling fleck (~15-20/s of heavy scrubbing)
    public float sparkleEvery = 400f;   // density cleared per glint (~4/s of heavy scrubbing)
    public int maxFlecksPerFrame = 2;

    public float Coverage { get; private set; }

    const float PPU = 32f;      // art pixels per unit
    const int CELL = 2;         // density cell size (art pixels)
    const int K = 2;            // texels per art pixel

    // olive greens — opaque enough to read as algae over the blue water, not teal
    static readonly Color32 CLEAR = new Color32(0, 0, 0, 0);
    // calm pass: softer, more see-through than before (was 120/165/150/178/200/215)
    static readonly Color32 SPECK = new Color32(156, 194, 84, 88);
    static readonly Color32 RIM   = new Color32(170, 204, 92, 122);
    static readonly Color32 LIGHT = new Color32(138, 176, 66, 108);
    static readonly Color32 MID   = new Color32(112, 150, 50, 130);
    static readonly Color32 DENSE = new Color32(88, 126, 40, 148);
    static readonly Color32 DARK  = new Color32(64, 100, 32, 162);

    int pw, ph, cw, ch;
    float[] d, tmp;
    float[] cellBias;              // low-frequency "how easily algae creeps here" -> lobed, irregular blotches
    float[] cellMax;               // how thick algae can get here -> mottled interiors
    float[] noise;                 // per-pixel static noise (edge speckle)
    float[] noiseBlob, clump;      // smooth per-pixel noise: light/dark mottling and darker growth clumps
    Color32[] px;
    Texture2D tex;
    Vector2 origin;                // world position of the texture's bottom-left
    float tickT, sporeT, sparkleAcc, fleckAcc;
    bool dirtyAll, dirtyRect;
    int rx0, ry0, rx1, ry1;        // dirty pixel rect (inclusive)
    bool glassWasDirty;
    Sprite[] fleckSprites, sparkleFrames;

    void Start()
    {
        Vector2 bl = TankSpace.Lo, tr = TankSpace.Hi;              // the glass of the whole tank
        origin = new Vector2(Mathf.Floor(bl.x * PPU) / PPU, Mathf.Floor(bl.y * PPU) / PPU);   // on the pixel grid
        pw = Mathf.CeilToInt((tr.x - origin.x) * PPU / CELL) * CELL;
        ph = Mathf.CeilToInt((tr.y - origin.y) * PPU / CELL) * CELL;
        cw = pw / CELL; ch = ph / CELL;

        d = new float[cw * ch]; tmp = new float[cw * ch];
        var creep = SmoothNoise(cw, ch, 7f);
        var thick = SmoothNoise(cw, ch, 5f);
        cellBias = new float[cw * ch]; cellMax = new float[cw * ch];
        for (int i = 0; i < cellBias.Length; i++)
        {
            float edge = EdgeFactor(i % cw, i / cw);
            cellBias[i] = (0.06f + 0.94f * Mathf.Pow(creep[i], 1.6f) * Random.Range(0.6f, 1f)) * Mathf.Lerp(0.35f, 1f, edge);
            cellMax[i] = (0.5f + 0.4f * thick[i]) * Mathf.Lerp(0.75f, 1f, edge);
        }
        int tw = pw * K, th = ph * K;
        noise = new float[tw * th];
        for (int i = 0; i < noise.Length; i++) noise[i] = Random.value;
        noiseBlob = SmoothNoise(tw, th, 7f * K);
        clump = SmoothNoise(tw, th, 5f * K);

        px = new Color32[tw * th];
        tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px); tex.Apply(false);
        var sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tw, th), Vector2.zero, PPU * K, 0, SpriteMeshType.FullRect);
        sr.sortingOrder = 50;                                   // on the glass, in front of the fish
        transform.position = new Vector3(origin.x, origin.y, 0f);

        fleckSprites = LoadSeq("AlgaeFX/fleck_", 4);
        sparkleFrames = LoadSeq("AlgaeFX/sparkle_", 6);
        sporeT = firstSporeDelay;
    }

    // value noise: random lattice every `scale` samples, smoothly interpolated (0..1)
    static float[] SmoothNoise(int w, int h, float scale)
    {
        int gw = Mathf.CeilToInt(w / scale) + 2, gh = Mathf.CeilToInt(h / scale) + 2;
        var g = new float[gw * gh];
        for (int i = 0; i < g.Length; i++) g[i] = Random.value;
        var o = new float[w * h];
        for (int y = 0; y < h; y++)
        {
            float fy = y / scale; int iy = (int)fy; float ty = fy - iy; ty = ty * ty * (3f - 2f * ty);
            for (int x = 0; x < w; x++)
            {
                float fx = x / scale; int ix = (int)fx; float tx = fx - ix; tx = tx * tx * (3f - 2f * tx);
                float a = g[iy * gw + ix], b = g[iy * gw + ix + 1], c = g[(iy + 1) * gw + ix], e = g[(iy + 1) * gw + ix + 1];
                o[y * w + x] = Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, e, tx), ty);
            }
        }
        return o;
    }

    static Sprite[] LoadSeq(string prefix, int n)
    {
        var s = new Sprite[n];
        for (int i = 0; i < n; i++) s[i] = Resources.Load<Sprite>(prefix + i);
        return s;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        sporeT -= dt;
        if (sporeT <= 0f) { Spore(); sporeT = Random.Range(sporeEvery.x, sporeEvery.y); }
        tickT += dt;
        if (tickT >= tickInterval) { Grow(tickT); tickT = 0f; }
    }

    void LateUpdate()
    {
        if (dirtyAll) Render(0, 0, pw - 1, ph - 1);
        else if (dirtyRect) Render(Mathf.Max(0, rx0), Mathf.Max(0, ry0), Mathf.Min(pw - 1, rx1), Mathf.Min(ph - 1, ry1));
        if (dirtyAll || dirtyRect) { tex.SetPixels32(px); tex.Apply(false); }
        dirtyAll = dirtyRect = false;

        // reward: the whole glass wiped clean
        if (Coverage >= 0.04f) glassWasDirty = true;
        else if (glassWasDirty && Coverage < 0.004f)
        {
            glassWasDirty = false;
            for (int i = 0; i < 5; i++)
                SpawnSparkle(origin + new Vector2(Random.Range(0.1f, 0.9f) * pw, Random.Range(0.15f, 0.9f) * ph) / PPU);
        }
    }

    // ---- growth ------------------------------------------------------------------------

    void Grow(float dt)
    {
        System.Array.Copy(d, tmp, d.Length);
        float sum = 0f;
        for (int y = 0; y < ch; y++)
        {
            int row = y * cw;
            for (int x = 0; x < cw; x++)
            {
                int i = row + x;
                float v = tmp[i];
                if (v > 0f)
                {
                    v = Mathf.Min(cellMax[i], v + thickenRate * dt * (0.3f + v) * (1f - v));   // thicken up to this spot's max
                }
                else
                {
                    float n = 0f;                                                      // creep in from a dense neighbour
                    if (x > 0) n = Mathf.Max(n, tmp[i - 1]);
                    if (x < cw - 1) n = Mathf.Max(n, tmp[i + 1]);
                    if (y > 0) n = Mathf.Max(n, tmp[i - cw]);
                    if (y < ch - 1) n = Mathf.Max(n, tmp[i + cw]);
                    if (n > spreadFrom && Random.value < spreadRate * dt * n * cellBias[i]) v = 0.12f;
                }
                d[i] = v; sum += v;
            }
        }
        Coverage = sum / d.Length;
        dirtyAll = true;
    }

    void Spore()
    {
        int cx = Random.Range(2, cw - 2), cy = Random.Range(2, ch - 2);
        for (int tries = 0; tries < 6 && Random.value > EdgeFactor(cx, cy); tries++)   // edges of the glass first
        { cx = Random.Range(2, cw - 2); cy = Random.Range(2, ch - 2); }
        int r = Random.Range(1, 3);
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dy * dy > r * r + Random.Range(0, 2)) continue;
                int x = cx + dx, y = cy + dy;
                if (x < 0 || y < 0 || x >= cw || y >= ch) continue;
                int i = y * cw + x;
                d[i] = Mathf.Max(d[i], Random.Range(0.1f, 0.25f));
            }
        dirtyAll = true;
    }

    // 1 near the sides / top / bottom of the glass, falling to 0 across the middle of the view.
    float EdgeFactor(int x, int y)
    {
        float ex = Mathf.Min(x, cw - 1 - x) / (cw * 0.22f), ey = Mathf.Min(y, ch - 1 - y) / (ch * 0.2f);
        return 1f - Mathf.Clamp01(Mathf.Min(ex, ey));
    }

    // Fast-forward growth (testing / previews).
    public void Simulate(float seconds)
    {
        float t = 0f, nextSpore = 0f;
        while (t < seconds)
        {
            if (t >= nextSpore) { Spore(); nextSpore = t + Random.Range(sporeEvery.x, sporeEvery.y); }
            Grow(tickInterval);
            t += tickInterval;
        }
    }

    // ---- wiping ------------------------------------------------------------------------

    // Wipe along the finger's path this frame. Returns how much algae was removed.
    public float Wipe(Vector2 from, Vector2 to)
    {
        float len = (to - from).magnitude;
        if (len < 0.001f) return 0f;                         // finger resting: no scrubbing
        int steps = Mathf.Max(1, Mathf.CeilToInt(len / (brushRadius * 0.5f)));
        float removed = 0f;
        for (int k = 1; k <= steps; k++) removed += Stamp(Vector2.Lerp(from, to, (float)k / steps), brushRadius, wipeStrength);
        if (removed <= 0f) return 0f;

        Coverage = Mathf.Max(0f, Coverage - removed / d.Length);

        // flecks of algae fall off the glass where it was scrubbed
        fleckAcc += removed;
        for (int i = 0; i < maxFlecksPerFrame && fleckAcc >= fleckEvery; i++)
        {
            fleckAcc -= fleckEvery;
            SpawnFleck(Vector2.Lerp(from, to, Random.value) + Random.insideUnitCircle * brushRadius * 0.8f);
        }
        fleckAcc = Mathf.Min(fleckAcc, fleckEvery);          // don't bank a backlog

        // a glint on freshly cleaned glass
        sparkleAcc += removed;
        if (sparkleAcc >= sparkleEvery) { sparkleAcc = 0f; SpawnSparkle(to + Random.insideUnitCircle * brushRadius * 0.5f); }
        return removed;
    }

    // ---- helpers for algae-eating critters (the snail) ----

    // Eat a little algae here (a small, gentle brush). Returns how much was removed.
    public float Nibble(Vector2 world, float radius, float strength)
    {
        if (d == null) return 0f;
        float removed = Stamp(world, radius, strength);
        if (removed > 0f) Coverage = Mathf.Max(0f, Coverage - removed / d.Length);
        return removed;
    }

    // The best algae to head for from `from`: thick patches win, nearer ones a little more.
    public bool FindAlgae(Vector2 from, out Vector2 target) => FindAlgae(from, out target, null);

    // ...skipping patches near `taken` points (where other snails are headed), so snails split up
    public bool FindAlgae(Vector2 from, out Vector2 target, List<Vector2> taken)
    {
        target = from;
        if (d == null) return false;
        float best = 0.15f; bool found = false;
        for (int y = 0; y < ch; y += 2)
            for (int x = 0; x < cw; x += 2)
            {
                float v = d[y * cw + x];
                if (v < 0.15f) continue;
                var w = origin + new Vector2((x + 0.5f) * CELL / PPU, (y + 0.5f) * CELL / PPU);
                float score = v - Vector2.Distance(w, from) * 0.06f;
                if (taken != null) foreach (var t in taken) if ((w - t).sqrMagnitude < 2.25f) score -= 0.6f;   // within 1.5 units
                if (score > best) { best = score; target = w; found = true; }
            }
        return found;
    }

    float Stamp(Vector2 world, float brushRadius, float wipeStrength)
    {
        float cx = (world.x - origin.x) * PPU / CELL, cy = (world.y - origin.y) * PPU / CELL;
        float rc = brushRadius * PPU / CELL;
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rc)), x1 = Mathf.Min(cw - 1, Mathf.CeilToInt(cx + rc));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - rc)), y1 = Mathf.Min(ch - 1, Mathf.CeilToInt(cy + rc));
        if (x0 > x1 || y0 > y1) return 0f;
        float removed = 0f;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int i = y * cw + x;
                float old = d[i];
                if (old <= 0f) continue;
                float fx = (x + 0.5f - cx) / rc, fy = (y + 0.5f - cy) / rc;
                float q = fx * fx + fy * fy;
                if (q >= 1f) continue;
                float nv = old - wipeStrength * (1f - q);    // soft brush: strongest in the middle
                if (nv < 0.06f) nv = 0f;                     // don't leave invisible residue to regrow
                d[i] = nv; removed += old - nv;
            }
        // pixels influenced by these cells (bilinear sampling reaches one cell further)
        MarkDirty((x0 - 1) * CELL, (y0 - 1) * CELL, (x1 + 2) * CELL, (y1 + 2) * CELL);
        return removed;
    }

    void MarkDirty(int x0, int y0, int x1, int y1)
    {
        if (!dirtyRect) { rx0 = x0; ry0 = y0; rx1 = x1; ry1 = y1; dirtyRect = true; return; }
        rx0 = Mathf.Min(rx0, x0); ry0 = Mathf.Min(ry0, y0); rx1 = Mathf.Max(rx1, x1); ry1 = Mathf.Max(ry1, y1);
    }

    // ---- rendering ---------------------------------------------------------------------

    // x0..y1: art-pixel rect (inclusive); shaded at K x K texels per art pixel
    void Render(int x0, int y0, int x1, int y1)
    {
        int tw = pw * K, span = CELL * K;
        for (int y = y0 * K; y <= y1 * K + K - 1; y++)
        {
            float fy = (y + 0.5f) / span - 0.5f;
            int iy = Mathf.FloorToInt(fy); float ty = fy - iy;
            int ya = Mathf.Clamp(iy, 0, ch - 1) * cw, yb = Mathf.Clamp(iy + 1, 0, ch - 1) * cw;
            for (int x = x0 * K; x <= x1 * K + K - 1; x++)
            {
                float fx = (x + 0.5f) / span - 0.5f;
                int ix = Mathf.FloorToInt(fx); float tx = fx - ix;
                int xa = Mathf.Clamp(ix, 0, cw - 1), xb = Mathf.Clamp(ix + 1, 0, cw - 1);
                float a = d[ya + xa], b = d[ya + xb], c = d[yb + xa], e = d[yb + xb];
                int pi = y * tw + x;
                if (a <= 0f && b <= 0f && c <= 0f && e <= 0f) { px[pi] = CLEAR; continue; }
                float v = Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, e, tx), ty);
                px[pi] = Shade(v + (noise[pi] - 0.5f) * 0.16f + (noiseBlob[pi] - 0.5f) * 0.3f, noise[pi], clump[pi]);
            }
        }
    }

    // pixel-art banding: speckled fringe -> bright rim -> light film -> mid -> dense,
    // with a few darker clumps of thick growth (smooth noise, so they're blobs, not salt)
    static Color32 Shade(float e, float n, float k)
    {
        if (e < 0.16f) return CLEAR;
        if (e < 0.26f) return n > 0.6f ? SPECK : CLEAR;
        if (e < 0.31f) return RIM;
        if (e < 0.46f) return LIGHT;
        if (e < 0.66f) return MID;
        return k > 0.7f ? DARK : DENSE;
    }

    // ---- effects -----------------------------------------------------------------------

    void SpawnFleck(Vector2 pos)
    {
        if (fleckSprites == null || fleckSprites[0] == null) return;
        FallingBit.Spawn(fleckSprites[Random.Range(0, fleckSprites.Length)], pos, 51);
    }

    void SpawnSparkle(Vector2 pos)
    {
        if (sparkleFrames == null || sparkleFrames[0] == null) return;
        var go = new GameObject("Sparkle");
        go.transform.position = pos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingOrder = 52;
        go.AddComponent<Sparkle>().frames = sparkleFrames;
    }
}
