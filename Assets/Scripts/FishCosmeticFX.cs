using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Sprites;

// Shows the cosmetics one fish is wearing (added / updated by FishCosmetics):
//  - GLOW OUTLINE: a quad per visible fish layer, a few pixels bigger than its sprite, drawn
//    just behind the fish (FishTank/FishGlow lights the pixels around the silhouette).
//  - SHEEN: a quad per layer just in front of it (FishTank/FishSheen sweeps a band of light).
//  - TRAIL: particles left behind in the water (world space), or ghost copies of the fish, or a
//    constellation of stars joined by dotted lines.
//  - BUDDY: a little friend that follows the fish around.
//  - TOPPER: a crown / halo / star hovering above the fish.
//  - MOOD: a speech bubble that pops up when the fish is fed, petted or comes to say hi.
// The fish's body is never moved or rotated. Runs after ModularFishVisual (10000).
[DefaultExecutionOrder(10001)]
public class FishCosmeticFX : MonoBehaviour
{
    const float PX = 1f / 32f;
    FishCosmetic trail, glow, sheen, buddy, topper, mood;
    bool royal;
    SpriteRenderer source;
    ModularFishVisual modular;
    MaterialPropertyBlock mpb, srcMpb;
    static Material glowMat, sheenMat, particleMat;
    static readonly int MAIN = Shader.PropertyToID("_MainTex"), RECT = Shader.PropertyToID("_Rect"), TEXEL = Shader.PropertyToID("_Texel"),
        COL = Shader.PropertyToID("_Color"), COL2 = Shader.PropertyToID("_Color2"), WIDTH = Shader.PropertyToID("_Width"), FOG = Shader.PropertyToID("_Fog"),
        TWINKLE = Shader.PropertyToID("_Twinkle"), FLOW = Shader.PropertyToID("_Flow"), SEED = Shader.PropertyToID("_Seed"),
        PERIOD = Shader.PropertyToID("_Period"), RAINBOW = Shader.PropertyToID("_Rainbow"), STRENGTH = Shader.PropertyToID("_Strength");
    const int MARGIN = 3;                                   // px of room around each sprite for the glow

    class Quad { public GameObject go; public MeshRenderer mr; public Mesh mesh; public Sprite sprite; }
    readonly List<Quad> glowQuads = new List<Quad>(), sheenQuads = new List<Quad>();
    readonly List<SpriteRenderer> visible = new List<SpriteRenderer>();
    readonly List<ParticleSystem> systems = new List<ParticleSystem>();
    FishCosmetic builtTrail;
    bool builtRoyal;
    float seed;

    // the fish right now
    Transform parent; int baseOrder, layerId, outsideOrder, outsideLayer;
    float haze;
    Vector3 lastPos; Vector2 velocity; float facing = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { glowMat = null; sheenMat = null; particleMat = null; tops.Clear(); }

    void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        modular = GetComponent<ModularFishVisual>();
        mpb = new MaterialPropertyBlock(); srcMpb = new MaterialPropertyBlock();
        seed = Random.value * 10f;
        lastPos = transform.position;
        parent = transform;
    }

    public void Set(FishCosmetic[] byKind, bool fullRoyalSet)
    {
        glow = byKind[(int)FishCosmetic.Kind.Glow];
        sheen = byKind[(int)FishCosmetic.Kind.Sheen];
        mood = byKind[(int)FishCosmetic.Kind.Mood];
        royal = fullRoyalSet;
        var t = byKind[(int)FishCosmetic.Kind.Trail];
        if (t != trail || royal != builtRoyal) { trail = t; BuildTrail(); }
        var b = byKind[(int)FishCosmetic.Kind.Buddy];
        if (b != buddy) { buddy = b; BuildBuddy(); }
        var tp = byKind[(int)FishCosmetic.Kind.Topper];
        if (tp != topper) { topper = tp; BuildTopper(); }
    }

    void OnDestroy()
    {
        foreach (var q in glowQuads) Kill(q);
        foreach (var q in sheenQuads) Kill(q);
        foreach (var ps in systems) if (ps != null) Destroy(ps.gameObject);
        foreach (var g in ghosts) if (g.sr != null) Destroy(g.sr.gameObject);
        foreach (var s in stars) if (s.go != null) Destroy(s.go);
        if (buddyGo != null) Destroy(buddyGo);
        if (topperGo != null) Destroy(topperGo);
        if (bubbleGo != null) Destroy(bubbleGo);
    }

    static void Kill(Quad q) { if (q.go != null) Destroy(q.go); if (q.mesh != null) Destroy(q.mesh); }

    static Material ParticleMat
    {
        get { if (particleMat == null) particleMat = Resources.Load<Material>("Cosmetics/CosmeticParticle"); return particleMat; }
    }

    static Sprite Art(string prefix, string name) => Resources.Load<Sprite>("Cosmetics/" + prefix + name);

    static Vector3 Snap(Vector3 p) => new Vector3(Mathf.Round(p.x / PX) * PX, Mathf.Round(p.y / PX) * PX, p.z);

    // ---------------------------------------------------------------- the fish right now
    float Haze()
    {
        if (source == null) return 0f;
        source.GetPropertyBlock(srcMpb);
        return srcMpb.GetFloat(FOG);
    }

    bool Shown => visible.Count > 0;

    // The renderers that draw the fish right now, and where our extras should live.
    void Gather()
    {
        visible.Clear();
        layerId = source != null ? source.sortingLayerID : 0;
        if (modular != null && !modular.UsingOriginalFallback && modular.RendererCount == 7 && modular.Layer(0) != null
            && modular.Layer(0).gameObject.activeInHierarchy)
        {
            for (int i = 0; i < 7; i++) { var r = modular.Layer(i); if (r != null && r.enabled && r.sprite != null) visible.Add(r); }
            baseOrder = -2;                                  // inside the fish's own sorting group: behind its layers
            parent = modular.Layer(0).transform.parent;
            var g = modular.Group;
            outsideLayer = g != null ? g.sortingLayerID : layerId;
            outsideOrder = g != null ? g.sortingOrder - 1 : (source != null ? source.sortingOrder - 1 : 0);
            return;
        }
        if (source != null && source.enabled && source.sprite != null && !source.forceRenderingOff) visible.Add(source);
        baseOrder = source != null ? source.sortingOrder - 1 : 0;
        parent = transform;
        outsideLayer = layerId; outsideOrder = baseOrder - 1;
    }

    int FrontOrder(int add) => (parent == transform ? (source != null ? source.sortingOrder : 0) : 7) + add;

    void LateUpdate()
    {
        Gather();
        haze = Haze();
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 p = transform.position;
        Vector2 v = (p - lastPos) / dt;
        lastPos = p;
        velocity = Vector2.Lerp(velocity, v, Mathf.Clamp01(dt * 6f));
        if (velocity.x > 0.12f) facing = 1f; else if (velocity.x < -0.12f) facing = -1f;

        UpdateGlow();
        UpdateSheen();
        UpdateTrail();
        UpdateBuddy(dt);
        UpdateTopper(dt);
        UpdateBubble(dt);
    }

    // ---------------------------------------------------------------- quads (glow + sheen)
    Quad MakeQuad(Material m, string name)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        mf.sharedMesh = mesh;
        return new Quad { go = go, mr = mr, mesh = mesh };
    }

    // a quad covering the sprite's rect plus MARGIN pixels all round (around its pivot)
    static void Fit(Quad q)
    {
        var s = q.sprite;
        float ppu = s.pixelsPerUnit;
        Vector2 size = s.rect.size, pivot = s.pivot;
        Vector2 lo = (-pivot - Vector2.one * MARGIN) / ppu, hi = (size - pivot + Vector2.one * MARGIN) / ppu;
        var uv = DataUtility.GetOuterUV(s);
        float tx = 1f / s.texture.width, ty = 1f / s.texture.height;
        Vector2 u0 = new Vector2(uv.x - MARGIN * tx, uv.y - MARGIN * ty), u1 = new Vector2(uv.z + MARGIN * tx, uv.w + MARGIN * ty);
        q.mesh.Clear();
        q.mesh.vertices = new[] { new Vector3(lo.x, lo.y), new Vector3(hi.x, lo.y), new Vector3(lo.x, hi.y), new Vector3(hi.x, hi.y) };
        q.mesh.uv = new[] { u0, new Vector2(u1.x, u0.y), new Vector2(u0.x, u1.y), u1 };
        q.mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        q.mesh.RecalculateBounds();
    }

    // lay one quad over each visible layer; returns how many are live
    int Lay(List<Quad> quads, int need, Material m, string name, int order)
    {
        if (m == null) need = 0;
        while (quads.Count < need) quads.Add(MakeQuad(m, name));
        for (int i = 0; i < quads.Count; i++) quads[i].go.SetActive(i < need);
        for (int i = 0; i < need; i++)
        {
            var q = quads[i]; var r = visible[i];
            if (q.go.transform.parent != parent) q.go.transform.SetParent(parent, false);
            q.go.transform.localPosition = r.transform == transform ? Vector3.zero : r.transform.localPosition;
            q.go.transform.localRotation = Quaternion.identity;
            q.go.transform.localScale = new Vector3(r.flipX ? -1f : 1f, r.flipY ? -1f : 1f, 1f);
            q.go.layer = r.gameObject.layer;
            if (q.sprite != r.sprite) { q.sprite = r.sprite; Fit(q); }
            q.mr.sortingLayerID = layerId;
            q.mr.sortingOrder = order;
            var tex = r.sprite.texture;
            q.mr.GetPropertyBlock(mpb);
            mpb.SetTexture(MAIN, tex);
            mpb.SetVector(RECT, DataUtility.GetOuterUV(r.sprite));
            mpb.SetVector(TEXEL, new Vector4(1f / tex.width, 1f / tex.height, 0f, 0f));
            q.mr.SetPropertyBlock(mpb);
        }
        return need;
    }

    void Paint(List<Quad> quads, int n, System.Action<MaterialPropertyBlock> set)
    {
        for (int i = 0; i < n; i++)
        {
            var mr = quads[i].mr;
            mr.GetPropertyBlock(mpb); set(mpb); mr.SetPropertyBlock(mpb);
        }
    }

    float FishAlpha => (1f - haze * 0.75f) * (source != null ? source.color.a : 1f);

    // ---------------------------------------------------------------- glow outline
    void UpdateGlow()
    {
        if (glow != null && glowMat == null)
        {
            var sh = Resources.Load<Shader>("Cosmetics/FishGlow");
            if (sh != null) glowMat = new Material(sh) { name = "FishGlow (runtime)", hideFlags = HideFlags.HideAndDontSave };
        }
        int n = Lay(glowQuads, glow != null ? visible.Count : 0, glowMat, "CosmeticGlow", baseOrder);
        if (n == 0) return;

        float t = Time.time;
        float level;
        if (glow.flicker) level = 0.65f + 0.35f * Mathf.PerlinNoise(t * 3.1f, seed);
        else if (glow.heartbeat)                             // ba-dum ... ba-dum
        {
            float ph = Mathf.Repeat((t + seed) / glow.pulseSeconds, 1f);
            float beat = Mathf.Max(Mathf.Exp(-ph * ph * 160f), 0.7f * Mathf.Exp(-(ph - 0.24f) * (ph - 0.24f) * 160f));
            level = 1f - glow.pulse * (1f - beat);
        }
        else level = 1f - glow.pulse * (0.5f + 0.5f * Mathf.Sin((t + seed) * Mathf.PI * 2f / glow.pulseSeconds));
        float a = level * FishAlpha;
        Color c1 = glow.rainbow ? Color.HSVToRGB(Mathf.Repeat(t * 0.12f + seed, 1f), 0.45f, 1f) : glow.colorA;
        Color c2 = glow.rainbow ? Color.HSVToRGB(Mathf.Repeat(t * 0.12f + seed + 0.18f, 1f), 0.55f, 1f) : glow.colorB;
        if (glow.flicker) c1 = Color.Lerp(glow.colorB, glow.colorA, level);
        c1.a = a * glow.alphaA; c2.a = a * glow.alphaB;
        float twinkle = Mathf.Max(glow.twinkle, royal ? 0.08f : 0f);
        var g = glow; float s = seed;
        Paint(glowQuads, n, b =>
        {
            b.SetColor(COL, c1); b.SetColor(COL2, c2);
            b.SetFloat(WIDTH, g.width); b.SetFloat(TWINKLE, twinkle);
            b.SetFloat(FLOW, g.flow ? 1f : 0f); b.SetFloat(SEED, s);
        });
    }

    // ---------------------------------------------------------------- sheen
    void UpdateSheen()
    {
        if (sheen != null && sheenMat == null)
        {
            var sh = Resources.Load<Shader>("Cosmetics/FishSheen");
            if (sh != null) sheenMat = new Material(sh) { name = "FishSheen (runtime)", hideFlags = HideFlags.HideAndDontSave };
        }
        int n = Lay(sheenQuads, sheen != null ? visible.Count : 0, sheenMat, "CosmeticSheen", FrontOrder(10));
        if (n == 0) return;
        Color a = sheen.colorA, b2 = sheen.colorB;
        a.a = FishAlpha;
        var sh2 = sheen; float s = seed;
        Paint(sheenQuads, n, b =>
        {
            b.SetColor(COL, a); b.SetColor(COL2, b2);
            b.SetFloat(PERIOD, sh2.sheenSeconds); b.SetFloat(RAINBOW, sh2.rainbow ? 1f : 0f);
            b.SetFloat(SEED, s * 0.1f); b.SetFloat(STRENGTH, 0.8f);
        });
    }

    // ---------------------------------------------------------------- trails
    void BuildTrail()
    {
        foreach (var ps in systems) if (ps != null) Destroy(ps.gameObject);
        systems.Clear();
        builtTrail = trail; builtRoyal = royal;
        if (royal) systems.Add(MakeRoyalSparkle());
        if (trail == null) return;
        if (trail.particles != null && trail.particles.Length > 0 && !trail.ghost && !trail.constellation)
            systems.Add(MakeSystem(trail.particles, trail.perUnit, trail.idleRate, trail.lifetime, trail.rise, false, trail.randomFrame, trail.cycles, trail.blink));
        if (trail.streak)                                    // the comet's glowing tail
            systems.Add(MakeSystem(new[] { "dot" }, trail.perUnit * 7f, 0f, trail.lifetime * 0.7f, 0f, true, false, 1, false));
        if (trail.extra != null && trail.extra.Length > 0)    // sparkles / embers alongside
            systems.Add(MakeSystem(trail.extra, trail.extraPerUnit, trail.extraPerUnit * 0.2f, trail.extraLife, trail.extraRise, false, false, 1, false));
    }

    ParticleSystem MakeSystem(string[] art, float perUnit, float idle, float life, float rise, bool streak, bool randomFrame, int cycles, bool blink,
                              Transform host = null, FishCosmetic look = null)
    {
        look = look != null ? look : trail;
        var go = new GameObject(streak ? "CosmeticStreak" : "CosmeticTrail") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(host != null ? host : transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var sprites = new List<Sprite>();
        foreach (var n in art) { var s = Art("p_", n); if (s != null) sprites.Add(s); }
        float px = 7f;
        if (sprites.Count > 0) px = Mathf.Max(sprites[0].rect.width, sprites[0].rect.height);
        if (randomFrame) { px = 1f; foreach (var s in sprites) px = Mathf.Max(px, Mathf.Max(s.rect.width, s.rect.height)); }

        var main = ps.main;
        main.loop = true; main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = 0f;
        main.startSize = px / 32f;                           // one art pixel = one game pixel
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = streak ? 120 : 80;
        if (look.rainbow)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .55f, .55f), 0f), new GradientColorKey(new Color(1f, .9f, .5f), .2f),
                              new GradientColorKey(new Color(.55f, 1f, .6f), .4f), new GradientColorKey(new Color(.5f, .85f, 1f), .6f),
                              new GradientColorKey(new Color(.7f, .6f, 1f), .8f), new GradientColorKey(new Color(1f, .6f, .9f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }
        else main.startColor = new ParticleSystem.MinMaxGradient(look.colorA, look.colorB);

        var em = ps.emission;
        em.rateOverTime = idle; em.rateOverDistance = perUnit;
        var shape = ps.shape; shape.enabled = !streak;
        if (!streak) { shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.08f; }

        var vel = ps.velocityOverLifetime;
        vel.enabled = rise != 0f; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = 0f; vel.y = rise; vel.z = 0f;

        var col = ps.colorOverLifetime; col.enabled = true;
        var fade = new Gradient();
        if (streak)                                          // gold -> pink as it fades
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(look.colorB, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
        else if (blink)                                      // on, off, on, off... (fireflies, sparks)
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.1f, 0.2f), new GradientAlphaKey(1f, 0.4f),
                                 new GradientAlphaKey(0.1f, 0.6f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        else
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = fade;

        if (!streak)
        {
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.8f; noise.scrollSpeed = 0.3f;
        }

        var sheet = ps.textureSheetAnimation;
        if (sprites.Count > 0)
        {
            sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Sprites;
            foreach (var s in sprites) sheet.AddSprite(s);
            if (randomFrame)                                 // each particle keeps one picture
            {
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, sprites.Count - 0.001f);
            }
            else
            {
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
                sheet.cycleCount = Mathf.Max(1, cycles);
            }
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        if (ParticleMat != null) r.sharedMaterial = ParticleMat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.alignment = ParticleSystemRenderSpace.World;
        r.sortMode = ParticleSystemSortMode.None;
        ps.Play();
        return ps;
    }

    // ROYAL SET bonus: little gold glints sparkle around the fish
    ParticleSystem MakeRoyalSparkle()
    {
        var go = new GameObject("look") { hideFlags = HideFlags.HideAndDontSave };
        go.SetActive(false);
        var look = go.AddComponent<FishCosmetic>();
        look.colorA = new Color(1f, .93f, .6f); look.colorB = new Color(1f, .8f, .35f);
        var ps = MakeSystem(new[] { "spark_2", "spark_1", "spark_0" }, 0f, 2.2f, 0.7f, 0.05f, false, false, 1, false, null, look);
        Destroy(go);
        ps.gameObject.name = "RoyalSparkle";
        var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var shape = ps.shape; shape.radius = 0.45f; shape.radiusThickness = 0.3f;
        return ps;
    }

    void UpdateTrail()
    {
        if (builtTrail != trail || builtRoyal != royal) BuildTrail();
        bool show = Shown;
        foreach (var ps in systems)
        {
            if (ps == null) continue;
            if (ps.transform.parent != parent) ps.transform.SetParent(parent, false);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sortingLayerID = layerId;
            r.sortingOrder = ps.gameObject.name == "RoyalSparkle" ? FrontOrder(12) : baseOrder - 1;
            var em = ps.emission; em.enabled = show;
        }
        UpdateGhosts(show);
        UpdateStars(show);
    }

    // ---- GHOST WAKE: faded copies of the fish left behind as it swims
    class Ghost { public SpriteRenderer sr; public float age = 99f; public int layer; }
    readonly List<Ghost> ghosts = new List<Ghost>();
    Vector3 lastGhostAt; float ghostT;
    const float GHOST_LIFE = 0.5f;

    void UpdateGhosts(bool show)
    {
        bool on = trail != null && trail.ghost && show;
        float dt = Time.deltaTime;
        ghostT -= dt;
        if (on && ghostT <= 0f && (transform.position - lastGhostAt).sqrMagnitude > 0.1f * 0.1f)
        {
            ghostT = 0.09f; lastGhostAt = transform.position;
            for (int i = 0; i < visible.Count; i++)
            {
                var r = visible[i];
                Ghost g = null;
                foreach (var x in ghosts) if (x.age >= GHOST_LIFE) { g = x; break; }
                if (g == null)
                {
                    var go = new GameObject("GhostWake") { hideFlags = HideFlags.DontSave };
                    g = new Ghost { sr = go.AddComponent<SpriteRenderer>() };
                    if (ParticleMat != null) g.sr.sharedMaterial = ParticleMat;
                    ghosts.Add(g);
                }
                g.age = 0f; g.layer = i;
                g.sr.gameObject.SetActive(true);
                g.sr.sprite = r.sprite; g.sr.flipX = r.flipX; g.sr.flipY = r.flipY;
                g.sr.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                g.sr.transform.localScale = r.transform.lossyScale;
                g.sr.sortingLayerID = outsideLayer; g.sr.sortingOrder = outsideOrder - 1;
            }
        }
        foreach (var g in ghosts)
        {
            if (g.age >= GHOST_LIFE) { if (g.sr.gameObject.activeSelf) g.sr.gameObject.SetActive(false); continue; }
            g.age += dt;
            float k = Mathf.Clamp01(g.age / GHOST_LIFE);
            var c = Color.Lerp(trail != null ? trail.colorA : Color.white, trail != null ? trail.colorB : Color.white, k);
            c.a = 0.42f * (1f - k) * FishAlpha * (g.layer == 0 ? 1f : 0.85f);
            g.sr.color = c;
        }
    }

    // ---- CONSTELLATION: stars dropped behind, joined by dotted lines
    class Star { public GameObject go; public SpriteRenderer star; public List<SpriteRenderer> dots = new List<SpriteRenderer>(); public float age; }
    readonly List<Star> stars = new List<Star>();
    Vector3 lastStarAt; bool hasStar;
    const float STAR_LIFE = 2.4f, STAR_EVERY = 0.5f;

    void UpdateStars(bool show)
    {
        bool on = trail != null && trail.constellation && show;
        float dt = Time.deltaTime;
        if (on)
        {
            Vector3 here = transform.position;
            if (!hasStar) { lastStarAt = here; hasStar = true; }
            else if ((here - lastStarAt).sqrMagnitude > STAR_EVERY * STAR_EVERY)
            {
                DropStar(Snap(here + (Vector3)Random.insideUnitCircle * 0.12f));
                lastStarAt = here;
            }
        }
        else hasStar = false;
        for (int i = stars.Count - 1; i >= 0; i--)
        {
            var s = stars[i];
            s.age += dt;
            if (s.age >= STAR_LIFE) { Destroy(s.go); stars.RemoveAt(i); continue; }
            float k = s.age / STAR_LIFE;
            float a = (k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f) * FishAlpha;
            var c = trail != null ? trail.colorA : Color.white; c.a = a;
            // twinkle: the star swaps between its big and small sprite
            s.star.sprite = Art("p_", Mathf.Repeat(s.age * 3f + i * 0.37f, 1f) < 0.75f ? "spark_1" : "spark_0");
            s.star.color = c;
            s.star.sortingLayerID = outsideLayer; s.star.sortingOrder = outsideOrder - 1;
            var d = trail != null ? trail.colorB : Color.white; d.a = a * 0.7f;
            foreach (var dot in s.dots) { dot.color = d; dot.sortingLayerID = outsideLayer; dot.sortingOrder = outsideOrder - 1; }
        }
    }

    void DropStar(Vector3 at)
    {
        var s = new Star { go = new GameObject("ConstellationStar") { hideFlags = HideFlags.DontSave } };
        s.go.transform.position = at;
        s.star = NewSprite(s.go.transform, Art("p_", "spark_1"), Vector3.zero);
        var prev = stars.Count > 0 ? stars[stars.Count - 1] : null;
        if (prev != null && prev.age < STAR_LIFE * 0.6f)
        {
            Vector3 a = prev.go.transform.position, b = at;
            int steps = Mathf.RoundToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) / PX);
            for (int k = 3; k < steps - 2; k += 2)          // a dotted line, one game pixel per dot
                s.dots.Add(NewSprite(s.go.transform, Art("p_", "px"), Snap(Vector3.Lerp(a, b, k / (float)steps)) - at));
        }
        stars.Add(s);
    }

    SpriteRenderer NewSprite(Transform host, Sprite s, Vector3 local)
    {
        var go = new GameObject("px") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(host, false);
        go.transform.localPosition = local;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (ParticleMat != null) sr.sharedMaterial = ParticleMat;
        return sr;
    }

    // ---------------------------------------------------------------- buddy
    GameObject buddyGo; SpriteRenderer buddySr; Sprite[] buddyFrames; Vector3 buddyPos, buddyVel; float buddyT, buddyFace = 1f;
    ParticleSystem buddyDust;

    void BuildBuddy()
    {
        if (buddyGo != null) Destroy(buddyGo);
        buddyGo = null; buddyDust = null;
        if (buddy == null) return;
        buddyFrames = Frames(buddy);
        buddyGo = new GameObject("CosmeticBuddy") { hideFlags = HideFlags.DontSave };
        buddySr = buddyGo.AddComponent<SpriteRenderer>();
        if (ParticleMat != null) buddySr.sharedMaterial = ParticleMat;
        buddyPos = transform.position + new Vector3(-0.6f * facing, 0.25f, 0f);
        buddyGo.transform.position = Snap(buddyPos);
        if (buddy.extra != null && buddy.extra.Length > 0)
            buddyDust = MakeSystem(buddy.extra, buddy.extraPerUnit, buddy.extraPerUnit * 0.3f, buddy.extraLife, 0.05f, false, false, 1, false, buddyGo.transform, buddy);
    }

    static Sprite[] Frames(FishCosmetic c)
    {
        var list = new List<Sprite>();
        if (c.frames != null) foreach (var n in c.frames) { var s = Art("c_", n); if (s != null) list.Add(s); }
        return list.ToArray();
    }

    void UpdateBuddy(float dt)
    {
        if (buddyGo == null) return;
        bool show = Shown;
        if (buddyGo.activeSelf != show) buddyGo.SetActive(show);
        if (!show) return;
        buddyT += dt;
        // it keeps station a little behind and above the fish, lagging on turns
        Vector3 target = transform.position + new Vector3(-0.62f * facing, 0.28f + 0.06f * Mathf.Sin(buddyT * 2.1f + seed), 0f);
        buddyPos = Vector3.SmoothDamp(buddyPos, target, ref buddyVel, 0.45f, 6f, dt);
        if (buddyVel.x > 0.15f) buddyFace = 1f; else if (buddyVel.x < -0.15f) buddyFace = -1f;
        buddyGo.transform.position = Snap(buddyPos);
        if (buddyFrames.Length > 0) buddySr.sprite = buddyFrames[(int)(buddyT * buddy.fps) % buddyFrames.Length];
        buddySr.flipX = buddyFace < 0f;
        buddySr.sortingLayerID = outsideLayer; buddySr.sortingOrder = outsideOrder;
        var c = Color.white; c.a = FishAlpha; buddySr.color = c;
        if (buddyDust != null)
        {
            var r = buddyDust.GetComponent<ParticleSystemRenderer>();
            r.sortingLayerID = outsideLayer; r.sortingOrder = outsideOrder - 1;
        }
    }

    // ---------------------------------------------------------------- topper
    GameObject topperGo; SpriteRenderer topperSr, glintSr; Vector3 topperLocal; bool topperPlaced; float glintT = 1f, glintAge = 9f;
    static readonly Dictionary<Sprite, Vector3> tops = new Dictionary<Sprite, Vector3>();
    static readonly List<Vector2> shapePts = new List<Vector2>();

    void BuildTopper()
    {
        if (topperGo != null) Destroy(topperGo);
        topperGo = null; topperPlaced = false;
        if (topper == null) return;
        topperGo = new GameObject("CosmeticTopper") { hideFlags = HideFlags.DontSave };
        var f = Frames(topper);
        topperSr = topperGo.AddComponent<SpriteRenderer>();
        topperSr.sprite = f.Length > 0 ? f[0] : null;
        if (ParticleMat != null) topperSr.sharedMaterial = ParticleMat;
        glintSr = NewSprite(topperGo.transform, Art("p_", "spark_1"), Vector3.zero);
        glintSr.enabled = false;
    }

    // the top-centre of a sprite's opaque pixels, in sprite units (from its alpha outline)
    static Vector3 TopOf(Sprite s)
    {
        if (s == null) return Vector3.zero;
        if (tops.TryGetValue(s, out var v)) return v;
        float maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
        int n = s.GetPhysicsShapeCount();
        for (int i = 0; i < n; i++)
        {
            shapePts.Clear(); s.GetPhysicsShape(i, shapePts);
            foreach (var p in shapePts) { maxY = Mathf.Max(maxY, p.y); minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); }
        }
        if (maxY == float.MinValue) { var b = s.bounds; maxY = b.max.y - 2f / s.pixelsPerUnit; minX = b.min.x; maxX = b.max.x; }
        v = new Vector3((minX + maxX) * 0.5f, maxY, 0f);
        tops[s] = v;
        return v;
    }

    // above the fish's highest pixel, in the parent's space
    Vector3 HeadTop()
    {
        float y = float.MinValue, x = 0f; int n = 0;
        foreach (var r in visible)
        {
            var t = TopOf(r.sprite);
            if (r.flipX) t.x = -t.x;
            Vector3 local = parent.InverseTransformPoint(r.transform.TransformPoint(t));
            y = Mathf.Max(y, local.y); x += local.x; n++;
        }
        return n > 0 ? new Vector3(x / n + 0.06f * facing, y, 0f) : new Vector3(0f, 0.4f, 0f);
    }

    void UpdateTopper(float dt)
    {
        if (topperGo == null) return;
        bool show = Shown;
        if (topperGo.activeSelf != show) topperGo.SetActive(show);
        if (!show) return;
        if (topperGo.transform.parent != parent) { topperGo.transform.SetParent(parent, false); topperPlaced = false; }
        var head = HeadTop() + new Vector3(0f, (topperSr.sprite != null ? topperSr.sprite.rect.height * 0.5f : 3f) * PX + 1f * PX, 0f);
        // ease toward the head so swim frames (fins up / down) don't make it jitter
        topperLocal = topperPlaced ? Vector3.Lerp(topperLocal, head, Mathf.Clamp01(dt * 5f)) : head;
        topperPlaced = true;
        float bob = Mathf.Round(Mathf.Sin(Time.time * 2.4f + seed) * 1.2f) * PX;
        topperGo.transform.localPosition = topperLocal + new Vector3(0f, bob, 0f);
        topperGo.transform.position = Snap(topperGo.transform.position);
        topperSr.flipX = facing < 0f;
        topperSr.sortingLayerID = layerId; topperSr.sortingOrder = FrontOrder(20);
        var c = Color.white; c.a = FishAlpha; topperSr.color = c;

        // a glint flashes on it now and then (more often with the full royal set)
        bool glints = topper.glint || royal;
        glintSr.enabled = false;
        if (!glints) return;
        glintT -= dt;
        if (glintT <= 0f)
        {
            glintT = royal ? Random.Range(0.5f, 1.2f) : Random.Range(1.4f, 3f);
            glintAge = 0f;
            var sz = topperSr.sprite != null ? topperSr.sprite.rect.size : new Vector2(6, 6);
            glintSr.transform.localPosition = new Vector3(Mathf.Round(Random.Range(-sz.x, sz.x) * 0.45f) * PX, Mathf.Round(Random.Range(0f, sz.y) * 0.5f) * PX, 0f);
        }
        glintAge += dt;
        glintSr.enabled = glintAge < 0.36f;
        if (glintSr.enabled) glintSr.sprite = Art("p_", glintAge < 0.12f ? "spark_0" : glintAge < 0.24f ? "spark_2" : "spark_1");
        glintSr.color = c;
        glintSr.sortingLayerID = layerId; glintSr.sortingOrder = FrontOrder(21);
    }

    // ---------------------------------------------------------------- mood bubbles
    GameObject bubbleGo; SpriteRenderer bubbleSr; float bubbleAge = 99f, bubbleCool;
    const float BUBBLE_LIFE = 1.8f;

    public bool HasMood => mood != null;

    public void PopMood()
    {
        if (mood == null || bubbleCool > 0f || !Shown) return;
        var f = Frames(mood);
        if (f.Length == 0) return;
        if (bubbleGo == null)
        {
            bubbleGo = new GameObject("CosmeticMood") { hideFlags = HideFlags.DontSave };
            bubbleSr = bubbleGo.AddComponent<SpriteRenderer>();
            if (ParticleMat != null) bubbleSr.sharedMaterial = ParticleMat;
        }
        bubbleSr.sprite = f[Random.Range(0, f.Length)];
        bubbleAge = 0f; bubbleCool = 2.5f;
    }

    void UpdateBubble(float dt)
    {
        bubbleCool -= dt;
        if (bubbleGo == null) return;
        bubbleAge += dt;
        bool show = bubbleAge < BUBBLE_LIFE && Shown;
        if (bubbleGo.activeSelf != show) bubbleGo.SetActive(show);
        if (!show) return;
        if (bubbleGo.transform.parent != parent) bubbleGo.transform.SetParent(parent, false);
        // beside the topper (if any), just above the head; pops up a few pixels, then drifts up slowly
        float h = bubbleSr.sprite != null ? bubbleSr.sprite.rect.height : 9f;
        float rise = Mathf.Round(Mathf.Min(bubbleAge / 0.2f, 1f) * 2f + bubbleAge * 1.5f);
        bool topped = topperGo != null && topperGo.activeSelf;
        bubbleGo.transform.localPosition = HeadTop() + new Vector3((topped ? 0.34f : 0.2f) * facing, (h * 0.5f + 1f + rise) * PX, 0f);
        bubbleGo.transform.position = Snap(bubbleGo.transform.position);
        bubbleSr.sortingLayerID = layerId; bubbleSr.sortingOrder = FrontOrder(22);
        var c = Color.white;
        c.a = FishAlpha * (bubbleAge > BUBBLE_LIFE - 0.4f ? (BUBBLE_LIFE - bubbleAge) / 0.4f : 1f);
        bubbleSr.color = c;
    }
}
