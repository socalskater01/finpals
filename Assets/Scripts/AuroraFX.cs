using UnityEngine;

// The look of the AURORA aura: the northern lights seen from under the water — rippling
// curtains of green and violet light hanging from near the surface over dusky teal water
// (FishTank/Aurora on a screen quad). Settings update live.
[ExecuteAlways]
public class AuroraFX : MonoBehaviour, IWaterLook
{
    public SpriteRenderer water;

    public Color deepColor = new Color(0.02f, 0.05f, 0.10f);
    public Color surfaceColor = new Color(0.03f, 0.12f, 0.16f);
    [Range(0f, 1f)] public float waterTint = 0.5f;
    public Color edgeColor = new Color(0.3f, 1f, 0.6f);
    public Color tailColor = new Color(0.62f, 0.32f, 1f);
    [Range(0f, 2f)] public float brightness = 0.7f;
    [Range(0f, 3f)] public float waveSpeed = 1f;

    static readonly int PIXELS = Shader.PropertyToID("_Pixels"), BLEND = Shader.PropertyToID("_Blend"), DEEP = Shader.PropertyToID("_Deep"),
        TOP = Shader.PropertyToID("_Top"), TINT = Shader.PropertyToID("_Tint"), EDGE = Shader.PropertyToID("_Edge"),
        FALL = Shader.PropertyToID("_Fall"), GLOW = Shader.PropertyToID("_Glow"), SPEED = Shader.PropertyToID("_Speed");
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
        mpb.SetColor(EDGE, edgeColor); mpb.SetColor(FALL, tailColor); mpb.SetFloat(GLOW, brightness); mpb.SetFloat(SPEED, waveSpeed);
        water.SetPropertyBlock(mpb);
    }
}
