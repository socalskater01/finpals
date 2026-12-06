using System.Collections.Generic;
using UnityEngine;

// Small touches that make the fish feel like they're IN the water rather than drawn over it:
//   sand puffs   — a fish swimming low kicks up a few grains from the sand under it (the same
//                  floor line its shadow lands on, so far-back fish puff further back)
//   wake bubbles — a fish that scatters, darts off or turns sharply leaves a short trail of
//                  tiny bubbles from its tail (and a small WaterLens ripple when it scatters / darts)
// Everything is pooled pixel sprites snapped to the 32 PPU grid (1 art px = 1 game px), drawn
// in the fish's own sorting layer just behind it, so far fish's bits also hide behind the grass.
// Lives on the Depth object next to DepthFX.
public class FishWakeFX : MonoBehaviour
{
    [Header("Sand puffs")]
    public bool sandPuffs = true;
    public float puffHeight = 0.4f;                         // fish belly within this of the sand
    public float puffMinSpeed = 0.45f;
    public Vector2 puffEvery = new Vector2(0.2f, 0.5f);     // seconds between puffs while low and moving
    public Color[] sandColors =
    {
        new Color32(158, 146, 112, 255), new Color32(124, 114, 88, 255), new Color32(186, 174, 138, 255)
    };
    [Range(0f, 1f)] public float sandOpacity = 0.85f;

    [Header("Wake bubbles")]
    public bool wakeBubbles = true;
    public float dartAccel = 3f;                            // speed gained per second that counts as a dart
    public int scatterBubbles = 7, dartBubbles = 3, turnBubbles = 2;
    public Color bubbleColor = new Color(0.82f, 0.95f, 1f, 0.85f);
    public float tailBack = 0.5f;                           // tail distance behind the fish's centre

    [Header("Pool")]
    public int maxBits = 220;

    const float PPU = 32f;

    class Fish
    {
        public Vector2 last; public float speed, prevSpeed, puffT, dartCD, turnCD;
        public bool scattering, flip, init;
    }

    class Bit
    {
        public SpriteRenderer sr; public Vector2 pos, vel; public float age, life, gravity, drag, wobble, seed;
        public Color col; public bool live;
    }

    readonly Dictionary<FishController, Fish> fish = new Dictionary<FishController, Fish>();
    readonly List<Bit> bits = new List<Bit>();
    readonly List<FishController> gone = new List<FishController>();
    Sprite grain, bubbleSmall, bubbleRing;
    Transform root;

    void Awake()
    {
        grain = MakeSprite(1, new[] { "#" });
        bubbleSmall = MakeSprite(2, new[] { "##", "##" });
        bubbleRing = MakeSprite(3, new[] { ".#.", "#.#", ".#." });
    }

    static Sprite MakeSprite(int n, string[] rows)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                tex.SetPixel(x, n - 1 - y, rows[y][x] == '#' ? Color.white : Color.clear);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.zero, PPU);   // pivot at a pixel corner: snaps cleanly
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var depthFx = DepthFX.Instance;

        foreach (var fc in FishController.All)
        {
            if (fc == null) continue;
            if (!fish.TryGetValue(fc, out var f)) { f = new Fish(); fish[fc] = f; }
            var body = fc.GetComponent<SpriteRenderer>();
            Vector2 p = fc.transform.position;
            if (!f.init) { f.last = p; f.flip = body != null && body.flipX; f.init = true; continue; }

            f.prevSpeed = f.speed;
            f.speed = Mathf.Lerp(f.speed, (p - f.last).magnitude / dt, 0.2f);
            f.last = p;
            f.dartCD -= dt; f.turnCD -= dt;
            float depth = fc.Depth != null ? fc.Depth.depth : 0f;
            float facing = body != null && body.flipX ? -1f : 1f;
            float far = 1f - depth * 0.5f;                                   // far fish: fainter bits

            // sand puffs
            if (sandPuffs && depthFx != null && body != null && f.speed > puffMinSpeed)
            {
                float floorY = depthFx.FloorYAt(depth);
                if (body.bounds.min.y - floorY < puffHeight)
                {
                    f.puffT -= dt;
                    if (f.puffT <= 0f)
                    {
                        f.puffT = Random.Range(puffEvery.x, puffEvery.y) / GameSettings.ExtrasScale;   // calm pass: fewer puffs
                        float hw = body.bounds.extents.x;
                        int n = Random.Range(2, GameSettings.CalmTank ? 3 : 4);
                        for (int i = 0; i < n; i++)
                        {
                            var c = sandColors[Random.Range(0, sandColors.Length)];
                            c.a = sandOpacity * far;
                            Spawn(grain, new Vector2(p.x + Random.Range(-hw * 0.7f, hw * 0.3f) * facing, floorY + Random.Range(0f, 2f) / PPU),
                                  new Vector2(Random.Range(-0.35f, 0.35f) - facing * 0.25f, Random.Range(0.25f, 0.7f)),
                                  Random.Range(0.7f, 1.3f), -0.9f, 1.6f, 0f, c, body, -2);
                        }
                    }
                }
            }

            // wake bubbles
            if (wakeBubbles && body != null)
            {
                bool scat = fc.IsScattering;
                int burst = 0;
                if (scat && !f.scattering) burst = scatterBubbles;
                else if (f.dartCD <= 0f && f.speed > 1.2f && (f.speed - f.prevSpeed) / dt > dartAccel) { burst = dartBubbles; f.dartCD = 1.2f; }
                bool flip = body.flipX;
                if (flip != f.flip && f.turnCD <= 0f && f.speed > 0.4f) { burst = Mathf.Max(burst, turnBubbles); f.turnCD = 0.8f; }
                f.scattering = scat; f.flip = flip;
                if (burst > 0) burst = Mathf.Max(1, Mathf.RoundToInt(burst * GameSettings.ExtrasScale));   // calm pass: smaller trails
                if (burst > 0)
                {
                    float sx = Mathf.Abs(fc.transform.localScale.y);
                    Vector2 tail = p + new Vector2(-facing * tailBack * sx, 0f);
                    if (burst > turnBubbles) WaterLens.Ripple(tail, WaterLens.Small * far);
                    for (int i = 0; i < burst; i++)
                    {
                        var c = bubbleColor; c.a *= far;
                        Spawn(Random.value < 0.35f ? bubbleRing : bubbleSmall,
                              tail + new Vector2(Random.Range(-0.08f, 0.08f), Random.Range(-0.1f, 0.1f)),
                              new Vector2(-facing * Random.Range(0.2f, 0.7f), Random.Range(0.2f, 0.6f)),
                              Random.Range(0.8f, 1.5f), 0.7f, 2.2f, Random.Range(0.04f, 0.08f), c, body, -1);
                    }
                }
            }
        }

        // forget fish that are gone (sold, eaten by the save reload, scene change)
        gone.Clear();
        foreach (var kv in fish) if (kv.Key == null || !kv.Key.isActiveAndEnabled) gone.Add(kv.Key);
        foreach (var k in gone) fish.Remove(k);

        // move the bits
        foreach (var b in bits)
        {
            if (!b.live) continue;
            b.age += dt;
            if (b.age >= b.life) { b.live = false; b.sr.enabled = false; continue; }
            b.vel.y += b.gravity * dt;
            b.vel *= Mathf.Exp(-b.drag * dt);
            b.pos += b.vel * dt;
            float wob = b.wobble > 0f ? Mathf.Sin((b.age + b.seed) * 7f) * b.wobble : 0f;
            b.sr.transform.position = new Vector3(Mathf.Round((b.pos.x + wob) * PPU) / PPU, Mathf.Round(b.pos.y * PPU) / PPU, 0f);
            float u = b.age / b.life;
            var c = b.col; c.a *= 1f - Mathf.Clamp01((u - 0.5f) / 0.5f);
            b.sr.color = c;
        }
    }

    void Spawn(Sprite s, Vector2 pos, Vector2 vel, float life, float gravity, float drag, float wobble, Color col,
               SpriteRenderer under, int orderOffset)
    {
        Bit b = null;
        foreach (var x in bits) if (!x.live) { b = x; break; }
        if (b == null)
        {
            if (bits.Count >= maxBits) return;
            if (root == null)
            {
                var r = new GameObject("FishWakeFX bits") { hideFlags = HideFlags.DontSave };
                r.transform.SetParent(transform, false);
                root = r.transform;
            }
            var go = new GameObject("Bit") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(root, false);
            b = new Bit { sr = go.AddComponent<SpriteRenderer>() };
            bits.Add(b);
        }
        b.sr.sprite = s;
        b.sr.sortingLayerName = under.sortingLayerName;
        b.sr.sortingOrder = under.sortingOrder + orderOffset;
        b.pos = pos; b.vel = vel; b.life = life; b.gravity = gravity; b.drag = drag; b.wobble = wobble;
        b.seed = Random.value * 10f; b.col = col; b.age = 0f; b.live = true;
        b.sr.color = col; b.sr.enabled = true;
    }
}
