using System.Collections.Generic;
using UnityEngine;

// Makes the tank read as a deep glass box. One place to tune it all (the "Depth" object):
//   1. fish depth & water haze — fish drift between the front and back glass; further back =
//      smaller (pre-drawn frames), hazier, slower, behind the seagrass (see FishDepth)
//   2. tank box — back glass, side-glass corner lines, sand floor in perspective, and hazy far
//      scenery on the back glass (FishTank/TankBox shader on one screen quad)
//   3. specks at depth — tiny dim ones far back, soft out-of-focus ones drifting in FRONT
//   4. tilt to look around — tilting the phone shifts the back of the tank against the front
//      (in the editor, the mouse does it)
//   5. floor shadows — every fish casts a soft shadow on the sand, smaller & fainter the
//      higher it swims, landing further back on the floor the further back it swims
//   6. sunlight on fish — caustic light rippling over the fish, brighter/warmer near the
//      surface and dimmer/bluer near the floor, a rim of light along their backs
//      (globals read by FishWaterLight.hlsl in every fish shader)
//   7. fish volume — fish read as rounded bodies (lit back, shaded belly, a small highlight),
//      a water-coloured bounce light on their lower / back edges, and a little extra colour
//      (FishVolume in FishWaterLight.hlsl)
// Everything updates live in Play mode; the box also previews in the editor.
[ExecuteAlways]
public class DepthFX : MonoBehaviour
{
    public static DepthFX Instance { get; private set; }

    [Header("Parts (already set up)")]
    public SpriteRenderer box;                  // the TankBox quad
    public Texture2D farScenery;                // drawn on the back glass by the box shader
    public ParticleSystem farSpecks;
    public ParticleSystem nearSpecks;
    public Sprite[] shadowSprites;              // widest first

    [Header("1. Fish depth & water haze")]
    public bool fishDepth = true;
    [Range(0f, 1f)] public float maxHaze = 0.68f;             // how hazy a fish at the back glass is
    [Range(0.3f, 1f)] public float farSpeed = 0.7f;           // swim speed at the back (x front speed)
    [Range(0.01f, 0.3f)] public float depthDriftSpeed = 0.06f; // how fast fish drift front <-> back
    public float wanderSecondsMin = 12f, wanderSecondsMax = 28f;
    [Range(0f, 1f)] public float sizeStep1 = 0.3f;            // depth where fish switch to the 85% frames
    [Range(0f, 1f)] public float sizeStep2 = 0.62f;           // ...and to the 70% frames
    public Color hazeTop = new Color32(40, 94, 88, 255);      // water colour at the top (matches the lagoon)
    public Color hazeBottom = new Color32(9, 33, 37, 255);    // ...and at the bottom

    [Header("2. Tank box (back glass, side glass, floor)")]
    public bool showBox = true;
    [Range(0f, 120f)] public float sideInset = 40f;           // game pixels from the screen edge to the back glass
    [Range(0f, 60f)] public float topInset = 16f;
    [Range(4f, 60f)] public float floorDepth = 22f;           // how far the floor reaches back (pixels up the screen)
    public Color glassEdgeColor = new Color(0.55f, 0.85f, 0.82f);
    [Range(0f, 1f)] public float glassEdges = 0.2f;
    [Range(0f, 1f)] public float sideGlassLight = 0.06f;
    [Range(0f, 1f)] public float backGlassDarken = 0.12f;
    public Color sandFront = new Color32(62, 62, 50, 255);
    public Color sandBack = new Color32(18, 44, 45, 255);
    [Range(0f, 1f)] public float sandGrain = 0.5f;
    [Range(0f, 1f)] public float surfaceShimmer = 0.12f;
    [Range(0f, 1f)] public float farSceneryOpacity = 1f;      // hazy rocks & plants on the back glass (0 = water only)

    [Header("3. Specks at depth")]
    [Range(0f, 60f)] public float farSpecksPerSecond = 10f;
    [Range(0f, 1f)] public float farSpeckOpacity = 0.3f;
    [Range(0f, 5f)] public float nearSpecksPerSecond = 0.5f;
    [Range(0f, 1f)] public float nearSpeckOpacity = 0.4f;
    [Range(0f, 1f)] public float nearSpeckDrift = 0.35f;      // near specks drift faster: they're closer

    [Header("4. Tilt to look around")]
    public bool tiltParallax = true;
    [Range(0f, 16f)] public float tiltPixels = 6f;            // how far the back of the tank can shift
    [Range(0.5f, 12f)] public float tiltSmoothing = 4f;
    [Range(0.5f, 6f)] public float tiltSensitivity = 3f;      // phone: how much tilt reaches the full shift
    public bool invertTilt = false;
    public bool mouseInEditor = true;                         // in the editor, the mouse stands in for tilting

    [Header("5. Floor shadows")]
    public bool shadows = true;
    [Range(0f, 1f)] public float shadowOpacity = 0.6f;

    [Header("6. Sunlight on fish")]
    public bool sunlight = true;
    public Color sunColor = new Color32(255, 240, 200, 255);
    [Range(0f, 0.6f)] public float causticStrength = 0.35f;
    [Range(8f, 60f)] public float causticSize = 22f;            // pixels between light lines
    [Range(0f, 2f)] public float causticSpeed = 0.6f;
    [Range(0f, 1f)] public float causticFloorFade = 0.75f;      // how much weaker the light net is at the floor
    [Range(0f, 0.5f)] public float surfaceBrighten = 0.12f;
    [Range(0f, 0.5f)] public float floorDim = 0.15f;
    public Color deepColor = new Color32(70, 120, 170, 255);
    [Range(0f, 1f)] public float deepTint = 0.4f;
    [Range(0f, 1f)] public float rimLight = 0.45f;

    [Header("7. Fish volume")]
    public bool fishVolume = true;
    [Range(0f, 1f)] public float rounding = 0.7f;
    [Range(0f, 1f)] public float highlight = 0.6f;
    [Range(0f, 1f)] public float edgeLight = 0.45f;
    public Color edgeLightColor = new Color32(120, 200, 225, 255);
    [Range(1f, 1.5f)] public float fishSaturation = 1.05f;
    [Range(1f, 1.5f)] public float fishContrast = 1.04f;

    public float FloorBandWorld => floorDepth / PPU;

    // World Y of the sand under a fish at this depth (0 front .. 1 back) — the same line its
    // shadow lands on.
    public float FloorYAt(float depth)
    {
        var cam = Camera.main;
        if (cam == null) return 0f;
        float bottom = cam.transform.position.y - cam.orthographicSize;
        float backLine = floorDepth + TiltOffsetPixels.y;
        return bottom + (2f + depth * Mathf.Max(0f, backLine - 4f)) / PPU;
    }
    public Vector2 TiltOffsetPixels { get; private set; }    // current shift of the back of the tank

    const float PPU = 32f;
    static readonly int PIXELS = Shader.PropertyToID("_Pixels"), INSET = Shader.PropertyToID("_Inset"), OFFSET = Shader.PropertyToID("_Offset"),
        LINEC = Shader.PropertyToID("_LineColor"), LINEA = Shader.PropertyToID("_LineAlpha"), SIDEA = Shader.PropertyToID("_SideAlpha"),
        BACKD = Shader.PropertyToID("_BackDarken"), SANDF = Shader.PropertyToID("_SandFront"), SANDB = Shader.PropertyToID("_SandBack"),
        GRAIN = Shader.PropertyToID("_SandGrain"), SURF = Shader.PropertyToID("_SurfaceAlpha"), SCEN = Shader.PropertyToID("_SceneryTex"),
        SCENA = Shader.PropertyToID("_SceneryAlpha"),
        FOGTOP = Shader.PropertyToID("_FogTop"), FOGBOT = Shader.PropertyToID("_FogBottom"), FOGRANGE = Shader.PropertyToID("_FogRange"),
        SUNC = Shader.PropertyToID("_SunCaustics"), SUNH = Shader.PropertyToID("_SunHeight"),
        SUNCOL = Shader.PropertyToID("_SunColor"), SUNDEEP = Shader.PropertyToID("_SunDeepColor"),
        FVOL = Shader.PropertyToID("_FishVolume"), FPOP = Shader.PropertyToID("_FishPop"), FEDGE = Shader.PropertyToID("_FishEdgeColor");

    MaterialPropertyBlock mpb;
    Vector2 tilt, baseline;
    bool baselineSet;
    Vector3 farBase, nearBase;
    readonly List<SpriteRenderer> shadowPool = new List<SpriteRenderer>();
    Transform shadowRoot;

    void OnEnable()
    {
        Instance = this;
        if (farSpecks != null) farBase = farSpecks.transform.localPosition;
        if (nearSpecks != null) nearBase = nearSpecks.transform.localPosition;
        if (Application.isPlaying) GameSettings.EnsureLoaded();
        GameSettings.OnChanged -= ApplySpecks; GameSettings.OnChanged += ApplySpecks;   // CALM TANK
        ApplySpecks();
    }

    void OnDisable() { if (Instance == this) Instance = null; GameSettings.OnChanged -= ApplySpecks; }
    void OnValidate() { ApplySpecks(); }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        float viewH = cam.orthographicSize * 2f, viewW = viewH * cam.aspect;
        Vector2 px = new Vector2(Mathf.Round(viewW * PPU), Mathf.Round(viewH * PPU));
        Vector3 c = cam.transform.position;
        float bottom = c.y - viewH * 0.5f;

        // 1. haze colours for far fish (turn blue under Reef Glow, like the water does)
        Color top = hazeTop, bot = hazeBottom;
        var look = WaterLook.Active;                              // any aura that recolours the water
        if (look != null) { top = look.WaterAt(1f, top); bot = look.WaterAt(0f, bot); }
        Shader.SetGlobalColor(FOGTOP, top);
        Shader.SetGlobalColor(FOGBOT, bot);
        Shader.SetGlobalVector(FOGRANGE, new Vector4(bottom, bottom + viewH, 0f, 0f));

        // 6. sunlight on fish
        float on = sunlight ? 1f : 0f;
        Shader.SetGlobalVector(SUNC, new Vector4(causticStrength * on, causticSize, causticSpeed, causticFloorFade));
        Shader.SetGlobalVector(SUNH, new Vector4(surfaceBrighten * on, floorDim * on, deepTint * on, rimLight * on));
        Shader.SetGlobalColor(SUNCOL, sunColor);
        Shader.SetGlobalColor(SUNDEEP, deepColor);

        // 7. fish volume
        Shader.SetGlobalVector(FVOL, fishVolume ? new Vector4(rounding, highlight, edgeLight, 0f) : Vector4.zero);
        Shader.SetGlobalVector(FPOP, fishVolume ? new Vector4(fishSaturation, fishContrast, 0f, 0f) : Vector4.zero);
        Shader.SetGlobalColor(FEDGE, edgeLightColor);

        // 4. tilt
        Vector2 off = Application.isPlaying ? Tilt() : Vector2.zero;
        TiltOffsetPixels = off;

        // 2. the box
        if (box != null)
        {
            box.enabled = showBox;
            // the box is the WHOLE tank (two screens wide in the tank scene): side glass only at its
            // two far ends, one back glass running right across, the far scenery once per half
            int halves = TankSpace.Halves;
            Vector2 boxPx = new Vector2(px.x * halves, px.y);
            float boxX = halves > 1 ? TankSpace.CenterX : c.x;
            box.transform.position = new Vector3(boxX, c.y, 0f);
            var size = box.sprite != null ? (Vector2)box.sprite.bounds.size : Vector2.one;
            box.transform.localScale = new Vector3(boxPx.x / PPU / size.x, boxPx.y / PPU / size.y, 1f);
            if (mpb == null) mpb = new MaterialPropertyBlock();
            box.GetPropertyBlock(mpb);
            mpb.SetVector(PIXELS, new Vector4(boxPx.x, boxPx.y, halves, 0f));
            mpb.SetVector(INSET, new Vector4(sideInset, topInset, floorDepth, 0f));
            mpb.SetVector(OFFSET, new Vector4(off.x, off.y, 0f, 0f));
            mpb.SetColor(LINEC, glassEdgeColor); mpb.SetFloat(LINEA, glassEdges);
            mpb.SetFloat(SIDEA, sideGlassLight); mpb.SetFloat(BACKD, backGlassDarken);
            mpb.SetColor(SANDF, sandFront); mpb.SetColor(SANDB, sandBack); mpb.SetFloat(GRAIN, sandGrain);
            mpb.SetFloat(SURF, surfaceShimmer);
            if (farScenery != null) mpb.SetTexture(SCEN, farScenery);
            mpb.SetFloat(SCENA, farScenery != null ? farSceneryOpacity : 0f);
            box.SetPropertyBlock(mpb);
        }

        // 3. specks move with their depth when you tilt
        if (Application.isPlaying)
        {
            if (farSpecks != null) farSpecks.transform.localPosition = farBase + (Vector3)(Snap(off * 0.8f) / PPU);
            if (nearSpecks != null) nearSpecks.transform.localPosition = nearBase - (Vector3)(Snap(off * 0.5f) / PPU);
        }

        // 5. shadows
        UpdateShadows(bottom, viewH, off);
    }

    static Vector2 Snap(Vector2 v) => new Vector2(Mathf.Round(v.x), Mathf.Round(v.y));

    Vector2 Tilt()
    {
        Vector2 raw = Vector2.zero;
        float dt = Time.unscaledDeltaTime;
        if (tiltParallax)
        {
            if (Application.isEditor)
            {
                if (mouseInEditor)
                {
                    Vector2 m = Input.mousePosition;
                    if (m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height)
                        raw = new Vector2(m.x / Screen.width - 0.5f, m.y / Screen.height - 0.5f) * 2f;
                }
            }
            else if (SystemInfo.supportsAccelerometer)
            {
                // gravity in screen terms for a landscape phone; the neutral pose slowly follows
                // however you're holding it, so only changes in tilt move the view
                Vector3 a = Input.acceleration;
                Vector2 g = Screen.orientation == ScreenOrientation.LandscapeRight ? new Vector2(a.y, -a.x) : new Vector2(-a.y, a.x);
                if (!baselineSet) { baseline = g; baselineSet = true; }
                baseline = Vector2.Lerp(baseline, g, 1f - Mathf.Exp(-dt * 0.4f));
                raw = (g - baseline) * tiltSensitivity;
            }
        }
        raw = Vector2.ClampMagnitude(raw, 1f);
        tilt = Vector2.Lerp(tilt, raw, 1f - Mathf.Exp(-dt * tiltSmoothing));
        float s = invertTilt ? 1f : -1f;                       // looking right shows more of the left glass
        return new Vector2(tilt.x * tiltPixels * s, tilt.y * tiltPixels * 0.5f * s);
    }

    void UpdateShadows(float bottom, float viewH, Vector2 off)
    {
        int n = 0;
        if (shadows && Application.isPlaying && shadowSprites != null && shadowSprites.Length > 0)
        {
            foreach (var f in FishController.All)
            {
                if (f == null) continue;
                var sr = Shadow(n++);
                var d = f.Depth;
                float depth = d != null ? d.depth : 0f;
                Vector2 p = f.transform.position;
                float fy = FloorYAt(depth);
                float h01 = Mathf.Clamp01((p.y - fy) / viewH);
                float sizeMul = (d == null || d.SizeLevel == 0 ? 1f : d.SizeLevel == 1 ? 0.85f : 0.7f)
                              * Mathf.Abs(f.transform.localScale.y) * Mathf.Lerp(1f, 0.55f, h01);
                sr.sprite = shadowSprites[ShadowIndex(22f * sizeMul)];
                sr.transform.position = new Vector3(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(fy * PPU) / PPU, 0f);
                sr.color = new Color(0f, 0f, 0f, shadowOpacity * Mathf.Lerp(1f, 0.3f, h01) * (1f - depth * 0.3f));
                sr.enabled = true;
            }
        }
        for (int i = n; i < shadowPool.Count; i++) if (shadowPool[i] != null) shadowPool[i].enabled = false;
    }

    int ShadowIndex(float widthPx)
    {
        int best = 0; float bestD = float.MaxValue;
        for (int i = 0; i < shadowSprites.Length; i++)
        {
            if (shadowSprites[i] == null) continue;
            float d = Mathf.Abs(Px.ArtW(shadowSprites[i]) - widthPx);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    SpriteRenderer Shadow(int i)
    {
        if (shadowRoot == null)
        {
            var go = new GameObject("Shadows");
            go.transform.SetParent(transform, false);
            go.hideFlags = HideFlags.DontSave;
            shadowRoot = go.transform;
        }
        while (shadowPool.Count <= i)
        {
            var go = new GameObject("Shadow");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(shadowRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Background"; sr.sortingOrder = 4;
            shadowPool.Add(sr);
        }
        return shadowPool[i];
    }

    void ApplySpecks()
    {
        if (farSpecks != null)
        {
            var em = farSpecks.emission; em.rateOverTime = farSpecksPerSecond * GameSettings.ExtrasScale;
            var m = farSpecks.main; m.startColor = new Color(1f, 1f, 1f, farSpeckOpacity);
        }
        if (nearSpecks != null)
        {
            var em = nearSpecks.emission; em.rateOverTime = nearSpecksPerSecond * GameSettings.ExtrasScale;
            var m = nearSpecks.main; m.startColor = new Color(1f, 1f, 1f, nearSpeckOpacity);
            var v = nearSpecks.velocityOverLifetime; v.enabled = true;
            v.x = new ParticleSystem.MinMaxCurve(nearSpeckDrift * 0.4f, nearSpeckDrift);
            v.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f);
            v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }
    }
}
