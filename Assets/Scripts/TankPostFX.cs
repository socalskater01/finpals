using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Screen post-processing for the tank (the menus are overlay canvases, so they stay crisp):
//   bloom    — only the brightest pixels glow (goldfish shine + glints, glowing decor, light
//              shafts, aura lights). It runs on the low-res pixel-perfect image, so the glow
//              itself is chunky like the art. Stronger at night, when glowing things stand out.
//   vignette — a soft deep-blue darkening at the corners, like looking into a lit glass box
//   colour   — a touch more contrast and saturation in the day; slightly cooler water at night
//   breathing— everything swells and eases very slowly (the water feels alive, never pulses)
// Day <-> night eases over a couple of seconds like LightShafts. Installs itself in the Tank scene.
public class TankPostFX : MonoBehaviour
{
    public static TankPostFX Instance { get; private set; }

    [Header("Bloom")]
    public float bloomThreshold = 0.72f;     // only the bright pixels glow
    public float bloomDay = 1.0f, bloomNight = 1.6f;
    public float bloomScatter = 0.6f;
    public Color bloomTint = new Color(1f, 0.93f, 0.80f);

    [Header("Vignette")]
    public Color vignetteColor = new Color(0.02f, 0.07f, 0.16f);
    public float vignetteDay = 0.30f, vignetteNight = 0.26f;   // the game already dims the tank at night
    public float vignetteSmooth = 0.55f;

    [Header("Colour")]
    public float contrastDay = 10f, contrastNight = 6f;
    public float saturationDay = 14f, saturationNight = 0f;
    public float exposureNight = 0f;
    public Color filterNight = new Color(0.93f, 0.97f, 1f);

    [Header("Breathing")]
    public float breathSeconds = 9f;         // one slow swell
    public float breathAmount = 0.12f;       // +/- fraction of bloom & vignette

    Volume volume;
    VolumeProfile profile;
    Bloom bloom; Vignette vignette; ColorAdjustments color;
    float night;                              // 0 day .. 1 night (eased)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; SceneManager.sceneLoaded -= OnSceneLoaded; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; TryInstall(SceneManager.GetActiveScene()); }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => TryInstall(s);

    static void TryInstall(Scene s)
    {
        if (s.name != "Tank" || Instance != null) return;
        var go = new GameObject("TankPostFX");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<TankPostFX>();
    }

    void Awake()
    {
        Instance = this;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "TankPostFX (runtime)";
        bloom = profile.Add<Bloom>(true);
        vignette = profile.Add<Vignette>(true);
        color = profile.Add<ColorAdjustments>(true);
        bloom.highQualityFiltering.Override(false);
        bloom.downscale.Override(BloomDownscaleMode.Half);
        bloom.maxIterations.Override(4);
        vignette.rounded.Override(false);

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;

        var env = TankEnvironment.Instance;
        night = env != null && !env.LightOn ? 1f : 0f;
        Apply();
    }

    void OnEnable() { SetCameraPost(true); }
    void OnDisable() { SetCameraPost(false); }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (profile != null) Destroy(profile);
    }

    static void SetCameraPost(bool on)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null) data.renderPostProcessing = on;
    }

    void Update()
    {
        var env = TankEnvironment.Instance;
        float want = env != null && !env.LightOn ? 1f : 0f;
        night = Mathf.MoveTowards(night, want, Time.deltaTime * 0.5f);
        Apply();
    }

    void Apply()
    {
        float breath = 1f + Mathf.Sin(Time.time * (Mathf.PI * 2f / Mathf.Max(1f, breathSeconds))) * breathAmount;
        bool aura = WaterLook.Active != null;   // an aura already recolours the water: don't fight it

        bloom.threshold.Override(bloomThreshold);
        bloom.intensity.Override(Mathf.Lerp(bloomDay, bloomNight, night) * breath);
        bloom.scatter.Override(bloomScatter);
        bloom.tint.Override(bloomTint);

        vignette.color.Override(vignetteColor);
        vignette.intensity.Override(Mathf.Lerp(vignetteDay, vignetteNight, night) * (2f - breath));
        vignette.smoothness.Override(vignetteSmooth);

        color.contrast.Override(Mathf.Lerp(contrastDay, contrastNight, night));
        color.saturation.Override(aura ? 0f : Mathf.Lerp(saturationDay, saturationNight, night));
        color.postExposure.Override(Mathf.Lerp(0f, exposureNight, night));
        color.colorFilter.Override(aura ? Color.white : Color.Lerp(Color.white, filterNight, night));
    }
}
