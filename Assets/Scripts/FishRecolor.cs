using UnityEngine;

// Recolors a fish by hue/saturation/brightness shift on the HueShiftSprite material,
// per-renderer (so every fish can be a different color from the same art). Editable
// in the Inspector, or set in code (SetHue / SetFromColor) for hatchery/breeding.
[ExecuteAlways]
public class FishRecolor : MonoBehaviour
{
    [Range(0f, 1f)] public float hueShift = 0f;     // 0 = original orange
    [Range(0f, 3f)] public float saturation = 1f;
    [Range(0f, 3f)] public float brightness = 1f;

    const float BASE_HUE = 0.055f;                   // the source art's dominant hue (orange)
    static readonly int H = Shader.PropertyToID("_HueShift");
    static readonly int S = Shader.PropertyToID("_Saturation");
    static readonly int V = Shader.PropertyToID("_Brightness");

    SpriteRenderer[] rends;
    MaterialPropertyBlock mpb;

    void OnEnable() { Refresh(); Apply(); }
    void OnValidate() { Refresh(); Apply(); }

    void Refresh()
    {
        rends = GetComponentsInChildren<SpriteRenderer>(true);
        if (mpb == null) mpb = new MaterialPropertyBlock();
    }

    public void Apply()
    {
        if (rends == null || rends.Length == 0) Refresh();
        if (rends == null) return;
        foreach (var r in rends)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(H, hueShift);
            mpb.SetFloat(S, saturation);
            mpb.SetFloat(V, brightness);
            r.SetPropertyBlock(mpb);
        }
    }

    public void SetHue(float h) { hueShift = Mathf.Repeat(h, 1f); Apply(); }

    // Pick a target colour; derive the hue shift + saturation from it.
    public void SetFromColor(Color c)
    {
        Color.RGBToHSV(c, out float ch, out float cs, out float cv);
        hueShift = Mathf.Repeat(ch - BASE_HUE, 1f);
        saturation = Mathf.Clamp(cs / 0.85f, 0.4f, 1.6f);
        brightness = 1f;
        Apply();
    }
}
