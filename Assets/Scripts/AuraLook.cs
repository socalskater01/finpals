using UnityEngine;

// The water look shared by the ULTRA-RARE auras (Abyss Lantern, Prism Tide, Sunken Sunset,
// Starfall). Each one is its own shader on a screen quad in the Background layer (behind the
// fish); this script fits the quad to the camera, fades it with the aura, and passes the colours.
// It also tells the depth haze the new water colour (IWaterLook), so far-back fish fade into it.
// The screen post-processing for each aura is AuraPost, on the same prefab. Settings update live.
[ExecuteAlways]
public class AuraLook : MonoBehaviour, IWaterLook
{
    public SpriteRenderer water;

    [Header("Water")]
    public Color deepColor = new Color(0.02f, 0.04f, 0.10f);
    public Color surfaceColor = new Color(0.04f, 0.12f, 0.20f);
    [Range(0f, 1f)] public float waterTint = 0.6f;     // how much the water colour covers the tank

    [Header("Light (what each colour does depends on the aura's shader)")]
    public Color colorA = Color.white;
    public Color colorB = Color.white;
    public Color colorC = Color.white;
    [Range(0f, 2f)] public float amount = 1f;
    [Range(0f, 3f)] public float speed = 1f;
    [Range(0f, 0.2f)] public float density = 0.02f;

    static readonly int PIXELS = Shader.PropertyToID("_Pixels"), BLEND = Shader.PropertyToID("_Blend"),
        DEEP = Shader.PropertyToID("_Deep"), TOP = Shader.PropertyToID("_Top"), TINT = Shader.PropertyToID("_Tint"),
        CA = Shader.PropertyToID("_ColA"), CB = Shader.PropertyToID("_ColB"), CC = Shader.PropertyToID("_ColC"),
        AMOUNT = Shader.PropertyToID("_Amount"), SPEED = Shader.PropertyToID("_Speed"), DENS = Shader.PropertyToID("_Density");
    MaterialPropertyBlock mpb;
    WaterEffect effect;

    public float Blend => effect != null ? effect.blend : 1f;

    void OnEnable() { WaterLook.Active = this; }
    void OnDisable() { if (WaterLook.Active == (IWaterLook)this) WaterLook.Active = null; }

    public Color WaterAt(float h01, Color under) => Color.Lerp(under, Color.Lerp(deepColor, surfaceColor, h01), waterTint * Blend);

    void LateUpdate()
    {
        if (effect == null) effect = GetComponent<WaterEffect>();
        float blend = Blend;
        var px = WaterLook.FitToCamera(transform, water);
        if (water == null) return;
        water.enabled = blend > 0.001f;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        water.GetPropertyBlock(mpb);
        mpb.SetVector(PIXELS, new Vector4(px.x, px.y, 0f, 0f)); mpb.SetFloat(BLEND, blend);
        mpb.SetColor(DEEP, deepColor); mpb.SetColor(TOP, surfaceColor); mpb.SetFloat(TINT, waterTint);
        mpb.SetColor(CA, colorA); mpb.SetColor(CB, colorB); mpb.SetColor(CC, colorC);
        mpb.SetFloat(AMOUNT, amount); mpb.SetFloat(SPEED, speed); mpb.SetFloat(DENS, density);
        water.SetPropertyBlock(mpb);
    }
}
