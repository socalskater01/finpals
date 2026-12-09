using UnityEngine;

// The look of the REEF GLOW aura: the tank lit like a reef aquarium under actinic blue light.
// Lives on the aura prefab's root with WaterEffect. Two child quads are stretched over the
// camera view every frame and drawn with FishTank/ReefGlow:
//   Water — behind the plants & fish (blue grade, light rays, shimmer, glowing sand)
//   Glass — in front of everything (neon glass edges, rippling surface line)
// Every setting below updates live in Play mode (and in the editor when the prefab is dropped
// into the scene to test).
[ExecuteAlways]
public class ReefGlowFX : MonoBehaviour, IWaterLook
{
    public SpriteRenderer water;
    public SpriteRenderer glass;

    [Header("Water")]
    public Color deepColor = new Color(0.03f, 0.09f, 0.40f);
    public Color surfaceColor = new Color(0.10f, 0.36f, 0.90f);
    [Range(0f, 1f)] public float waterTint = 0.55f;
    public Color rayColor = new Color(0.40f, 0.60f, 1.0f);
    [Range(0f, 1f)] public float rays = 0.22f;
    [Range(0f, 3f)] public float raySpeed = 1f;
    [Range(0f, 1f)] public float shimmer = 0.35f;
    public Color sandGlowColor = new Color(0.55f, 0.78f, 1.0f);
    [Range(0f, 1f)] public float sandGlow = 0.45f;
    [Range(1f, 80f)] public float sandGlowHeight = 26f;       // game pixels

    [Header("Glass")]
    public Color glassGlowColor = new Color(0.22f, 0.62f, 1.0f);
    [Range(0f, 3f)] public float glassGlow = 1f;
    [Range(1f, 60f)] public float glassGlowWidth = 16f;       // game pixels
    public Color surfaceLineColor = new Color(0.72f, 0.92f, 1.0f);
    [Range(0f, 40f)] public float surfaceLineDepth = 7f;      // game pixels below the top
    [Range(0f, 3f)] public float pulseSpeed = 0.8f;

    const float PPU = 32f;
    static readonly int PART = Shader.PropertyToID("_Part"), PIXELS = Shader.PropertyToID("_Pixels"), BLEND = Shader.PropertyToID("_Blend"),
        DEEP = Shader.PropertyToID("_DeepColor"), TOP = Shader.PropertyToID("_TopColor"), TINT = Shader.PropertyToID("_Tint"),
        RAYC = Shader.PropertyToID("_RayColor"), RAYS = Shader.PropertyToID("_Rays"), RAYSPD = Shader.PropertyToID("_RaySpeed"),
        SHIM = Shader.PropertyToID("_Shimmer"), SANDC = Shader.PropertyToID("_SandColor"), SAND = Shader.PropertyToID("_Sand"),
        SANDH = Shader.PropertyToID("_SandHeight"), EDGEC = Shader.PropertyToID("_EdgeColor"), EDGE = Shader.PropertyToID("_Edge"),
        EDGEW = Shader.PropertyToID("_EdgeWidth"), SURFC = Shader.PropertyToID("_SurfaceColor"), SURFD = Shader.PropertyToID("_SurfaceDepth"),
        PULSE = Shader.PropertyToID("_Pulse");

    MaterialPropertyBlock mpb;
    WaterEffect effect;

    // The Reef Glow currently showing (if any), so the depth haze on far fish turns blue too.
    public static ReefGlowFX Active { get; private set; }
    public float Blend => effect != null ? effect.blend : 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    void OnEnable() { Active = this; WaterLook.Active = this; }
    void OnDisable() { if (Active == this) Active = null; if (WaterLook.Active == (IWaterLook)this) WaterLook.Active = null; }

    // the water colour this aura gives at a height (0 bottom .. 1 top), blended over `under`
    public Color WaterAt(float h01, Color under)
    {
        var tint = Color.Lerp(deepColor, surfaceColor, h01 * h01);
        return Color.Lerp(under, tint, waterTint * Blend);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (effect == null) effect = GetComponent<WaterEffect>();
        float blend = Blend;

        // cover exactly what the camera sees, on whole game pixels
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        Vector2 px = new Vector2(Mathf.Round(w * PPU), Mathf.Round(h * PPU));
        var c = cam.transform.position;
        transform.position = new Vector3(c.x, c.y, 0f);
        CameraFollowers.Add(transform);
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        Apply(water, 0f, px, blend);
        Apply(glass, 1f, px, blend);
    }

    void Apply(SpriteRenderer r, float part, Vector2 px, float blend)
    {
        if (r == null) return;
        r.transform.localPosition = Vector3.zero;
        var size = r.sprite != null ? (Vector2)r.sprite.bounds.size : Vector2.one;
        r.transform.localScale = new Vector3(px.x / PPU / size.x, px.y / PPU / size.y, 1f);
        r.enabled = blend > 0.001f;

        r.GetPropertyBlock(mpb);
        mpb.SetFloat(PART, part);
        mpb.SetVector(PIXELS, new Vector4(px.x, px.y, 0f, 0f));
        mpb.SetFloat(BLEND, blend);
        mpb.SetColor(DEEP, deepColor); mpb.SetColor(TOP, surfaceColor); mpb.SetFloat(TINT, waterTint);
        mpb.SetColor(RAYC, rayColor); mpb.SetFloat(RAYS, rays); mpb.SetFloat(RAYSPD, raySpeed);
        mpb.SetFloat(SHIM, shimmer);
        mpb.SetColor(SANDC, sandGlowColor); mpb.SetFloat(SAND, sandGlow); mpb.SetFloat(SANDH, sandGlowHeight);
        mpb.SetColor(EDGEC, glassGlowColor); mpb.SetFloat(EDGE, glassGlow); mpb.SetFloat(EDGEW, glassGlowWidth);
        mpb.SetColor(SURFC, surfaceLineColor); mpb.SetFloat(SURFD, surfaceLineDepth); mpb.SetFloat(PULSE, pulseSpeed);
        r.SetPropertyBlock(mpb);
    }
}
