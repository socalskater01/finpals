using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Screen post-processing for an aura (the ULTRA-RARE ones): its own glow, colour grading,
// split toning, colour fringing and vignette, layered over the tank's normal TankPostFX and
// faded in and out with the aura (Volume weight = the aura's blend). Menus are overlay canvases,
// so they stay crisp. Put it on the aura prefab root next to WaterEffect. Settings update live.
public class AuraPost : MonoBehaviour
{
    [Header("Glow (bloom)")]
    public bool bloomOn = true;
    [Range(0f, 1.5f)] public float bloomThreshold = 0.7f;
    [Range(0f, 5f)] public float bloomIntensity = 1.4f;
    [Range(0f, 1f)] public float bloomScatter = 0.65f;
    public Color bloomTint = Color.white;
    [Range(0f, 1f)] public float bloomPulse = 0.15f;      // slow swell of the glow
    [Min(0.5f)] public float pulseSeconds = 6f;

    [Header("Colour")]
    public bool colorOn = true;
    [Range(-2f, 2f)] public float exposure = 0f;
    [Range(-100f, 100f)] public float contrast = 10f;
    [Range(-100f, 100f)] public float saturation = 10f;
    public Color colorFilter = Color.white;
    [Range(0f, 180f)] public float hueSwing = 0f;          // hue drifts back and forth by this many degrees
    [Min(1f)] public float hueSeconds = 20f;

    [Header("White balance")]
    public bool whiteBalanceOn = false;
    [Range(-100f, 100f)] public float temperature = 0f;
    [Range(-100f, 100f)] public float tint = 0f;

    [Header("Split toning")]
    public bool splitOn = false;
    public Color shadows = new Color(0.5f, 0.5f, 0.5f);
    public Color highlights = new Color(0.5f, 0.5f, 0.5f);
    [Range(-100f, 100f)] public float balance = 0f;

    [Header("Colour fringing (chromatic aberration)")]
    [Range(0f, 1f)] public float fringe = 0f;

    [Header("Vignette")]
    public bool vignetteOn = true;
    public Color vignetteColor = Color.black;
    [Range(0f, 1f)] public float vignetteIntensity = 0.35f;
    [Range(0.01f, 1f)] public float vignetteSmooth = 0.5f;

    Volume volume;
    VolumeProfile profile;
    Bloom bloom; ColorAdjustments color; WhiteBalance wb; SplitToning split; ChromaticAberration ca; Vignette vig;
    WaterEffect effect;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = name + " post (runtime)";
        bloom = profile.Add<Bloom>(true); color = profile.Add<ColorAdjustments>(true); wb = profile.Add<WhiteBalance>(true);
        split = profile.Add<SplitToning>(true); ca = profile.Add<ChromaticAberration>(true); vig = profile.Add<Vignette>(true);
        bloom.highQualityFiltering.Override(false);
        bloom.downscale.Override(BloomDownscaleMode.Half);
        bloom.maxIterations.Override(5);
        vig.rounded.Override(false);
        var go = new GameObject("AuraPostVolume");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 20f;                    // over TankPostFX (10)
        volume.sharedProfile = profile;
        volume.weight = 0f;
        var cam = Camera.main;                    // post-processing must be on (TankPostFX also does this)
        var data = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
        if (data != null) data.renderPostProcessing = true;
    }

    void OnDisable()
    {
        if (volume != null) Destroy(volume.gameObject);
        if (profile != null) Destroy(profile);
        volume = null; profile = null;
    }

    void LateUpdate()
    {
        if (volume == null) return;
        if (effect == null) effect = GetComponent<WaterEffect>();
        volume.weight = effect != null ? effect.blend : 1f;
        float t = Time.time;
        float pulse = 1f + Mathf.Sin(t * Mathf.PI * 2f / pulseSeconds) * bloomPulse;

        bloom.active = bloomOn;
        bloom.threshold.Override(bloomThreshold); bloom.intensity.Override(bloomIntensity * pulse);
        bloom.scatter.Override(bloomScatter); bloom.tint.Override(bloomTint);

        color.active = colorOn;
        color.postExposure.Override(exposure); color.contrast.Override(contrast); color.saturation.Override(saturation);
        color.colorFilter.Override(colorFilter);
        color.hueShift.Override(hueSwing > 0f ? Mathf.Sin(t * Mathf.PI * 2f / hueSeconds) * hueSwing : 0f);

        wb.active = whiteBalanceOn;
        wb.temperature.Override(temperature); wb.tint.Override(tint);

        split.active = splitOn;
        split.shadows.Override(shadows); split.highlights.Override(highlights); split.balance.Override(balance);

        ca.active = fringe > 0f;
        ca.intensity.Override(fringe);

        vig.active = vignetteOn;
        vig.color.Override(vignetteColor); vig.intensity.Override(vignetteIntensity); vig.smoothness.Override(vignetteSmooth);
    }
}
