using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// TROPIC SUN (EFFECTS shop, TYPE: LIGHTING): the tank's bright "PS2" daylight: turquoise water deepening to cobalt, a white-hot surface with
// the sun glowing through it, stronger sun shafts, pale sunlit sand with a pixel caustic net, fish
// lit sunnier, plus a soft glow + light vignette. Fades in and out with its effect (WaterEffect.blend,
// one lighting at a time), goes dark with the tank light, and mostly steps aside under an aura that
// recolours the water. Nothing is written into DepthFX / LightShafts fields: it re-sets their shader globals
// right after they do (late execution order), and the water / tank-box shaders read _Sunny.
// Put it on the effect prefab root next to WaterEffect (kind = Lighting).
[DefaultExecutionOrder(200)]
[RequireComponent(typeof(WaterEffect))]
public class SunnyLook : MonoBehaviour
{
    [Range(0f, 1f)] public float strength = 1f;
    [Header("Fish / far haze")]
    public Color hazeTop = new Color32(36, 150, 205, 255);
    public Color hazeBottom = new Color32(12, 72, 156, 255);
    public Color sunColor = new Color32(255, 250, 226, 255);
    public Color deepColor = new Color32(40, 120, 210, 255);
    [Range(0f, 0.6f)] public float causticStrength = 0.5f;
    [Range(0f, 0.5f)] public float surfaceBrighten = 0.3f;
    [Range(0f, 0.5f)] public float floorDim = 0.04f;
    [Header("Shafts")]
    [Range(1f, 3f)] public float shaftBoost = 1.5f;
    public Color shaftColor = new Color32(220, 255, 250, 255);
    [Header("Water")]
    [Range(0f, 1f)] public float sunX = 0.66f;                  // where the sun glows through the surface (0..1 across a screen)
    [Header("Glow")]
    [Range(0f, 2f)] public float bloom = 0.6f;
    [Range(0.5f, 1.5f)] public float bloomThreshold = 1.0f;
    [Range(0f, 0.5f)] public float vignette = 0.18f;
    [Range(-50f, 50f)] public float saturation = 8f;

    public float Amount { get; private set; }

    static readonly int SUNNY = Shader.PropertyToID("_Sunny"),
        FOGTOP = Shader.PropertyToID("_FogTop"), FOGBOT = Shader.PropertyToID("_FogBottom"),
        SUNC = Shader.PropertyToID("_SunCaustics"), SUNH = Shader.PropertyToID("_SunHeight"),
        SUNCOL = Shader.PropertyToID("_SunColor"), SUNDEEP = Shader.PropertyToID("_SunDeepColor"),
        S1 = Shader.PropertyToID("_Shafts"), SCOL = Shader.PropertyToID("_ShaftColor");

    WaterEffect effect;
    Volume volume; VolumeProfile profile; Bloom bl; Vignette vig; ColorAdjustments ca;

    void OnEnable()
    {
        Amount = Application.isPlaying ? 0f : Target();
        if (!Application.isPlaying) return;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Sunny post (runtime)";
        bl = profile.Add<Bloom>(true); vig = profile.Add<Vignette>(true); ca = profile.Add<ColorAdjustments>(true);
        bl.highQualityFiltering.Override(false); bl.downscale.Override(BloomDownscaleMode.Half); bl.maxIterations.Override(5);
        vig.rounded.Override(false);
        var go = new GameObject("SunnyPostVolume") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true; volume.priority = 15f;             // over TankPostFX (10), under auras (20)
        volume.sharedProfile = profile; volume.weight = 0f;
        var cam = Camera.main;
        var data = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
        if (data != null) data.renderPostProcessing = true;
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(SUNNY, Vector4.zero);
        if (volume != null) Destroy(volume.gameObject);
        if (profile != null) Destroy(profile);
        volume = null; profile = null;
    }

    float Target()
    {
        var env = TankEnvironment.Instance;
        float t = strength * (env != null && !env.LightOn ? 0f : 1f);
        if (effect == null) effect = GetComponent<WaterEffect>();
        t *= effect != null ? effect.blend : 1f;
        if (WaterLook.Active != null) t *= 0.25f;                   // auras that recolour the water keep their look
        return t;
    }

    void LateUpdate()
    {
        Amount = Application.isPlaying ? Mathf.MoveTowards(Amount, Target(), Time.deltaTime * 0.5f) : Target();
        float a = Amount;
        Shader.SetGlobalVector(SUNNY, new Vector4(a, sunX, 0f, 0f));
        if (volume != null)
        {
            volume.weight = a;
            bl.threshold.Override(bloomThreshold); bl.intensity.Override(bloom); bl.scatter.Override(0.7f);
            bl.tint.Override(new Color(0.85f, 1f, 1f));
            vig.intensity.Override(vignette); vig.smoothness.Override(0.6f); vig.color.Override(new Color(0.02f, 0.1f, 0.25f));
            ca.saturation.Override(saturation); ca.postExposure.Override(0.05f);
        }
        if (a <= 0.001f) return;

        // lean the values DepthFX / LightShafts just set toward the sunny ones
        Shader.SetGlobalColor(FOGTOP, Color.Lerp(Shader.GetGlobalColor(FOGTOP), hazeTop, a));
        Shader.SetGlobalColor(FOGBOT, Color.Lerp(Shader.GetGlobalColor(FOGBOT), hazeBottom, a));
        Shader.SetGlobalColor(SUNCOL, Color.Lerp(Shader.GetGlobalColor(SUNCOL), sunColor, a));
        Shader.SetGlobalColor(SUNDEEP, Color.Lerp(Shader.GetGlobalColor(SUNDEEP), deepColor, a));
        var sc = Shader.GetGlobalVector(SUNC);
        if (sc.x > 0f) { sc.x = Mathf.Lerp(sc.x, causticStrength, a); Shader.SetGlobalVector(SUNC, sc); }
        var sh = Shader.GetGlobalVector(SUNH);
        if (sh.x > 0f || sh.y > 0f) { sh.x = Mathf.Lerp(sh.x, surfaceBrighten, a); sh.y = Mathf.Lerp(sh.y, floorDim, a); Shader.SetGlobalVector(SUNH, sh); }
        var s1 = Shader.GetGlobalVector(S1);
        s1.x *= Mathf.Lerp(1f, shaftBoost, a); Shader.SetGlobalVector(S1, s1);
        Shader.SetGlobalColor(SCOL, Color.Lerp(Shader.GetGlobalColor(SCOL), shaftColor, a));
    }
}
