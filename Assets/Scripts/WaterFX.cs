using UnityEngine;

// One place to tune how "alive" the water looks (all live in Play mode):
//   - the background water shader (drifting murk + caustic shimmer + speed)
//   - floating specks (a particle system: how many, how visible, how strong the current)
//   - the ripple wake every fish leaves as it swims (ripples per world unit travelled)
public class WaterFX : MonoBehaviour
{
    [Header("Moving water (background shader)")]
    public SpriteRenderer background;
    [Range(0f, 1f)] public float murk = 0.12f;
    [Range(0f, 1f)] public float caustics = 0.2f;
    [Range(0f, 3f)] public float waterSpeed = 1f;

    [Header("Floating specks")]
    public ParticleSystem specks;
    [Range(0f, 200f)] public float specksPerSecond = 14f;
    [Range(10, 1000)] public int maxSpecks = 160;
    [Range(0f, 1f)] public float speckOpacity = 0.45f;
    [Range(0f, 1f)] public float current = 0.12f;           // sideways drift + swirl

    [Header("Fish ripples")]
    [Range(0f, 10f)] public float ripplesPerUnit = 1.6f;   // rings emitted per world unit swum
    [Range(0f, 1f)] public float rippleOpacity = 0.4f;

    static readonly int MURK = Shader.PropertyToID("_Murk"), CAUSTICS = Shader.PropertyToID("_Caustics"), SPEED = Shader.PropertyToID("_Speed");
    MaterialPropertyBlock mpb;
    float appliedRipples = -1f, appliedRippleAlpha = -1f;
    int appliedFishCount = -1;

    void OnEnable() { GameSettings.EnsureLoaded(); GameSettings.OnChanged -= Reapply; GameSettings.OnChanged += Reapply; Apply(); }
    void OnDisable() { GameSettings.OnChanged -= Reapply; }
    void Reapply() { Apply(); appliedRipples = -1f; }
    void OnValidate() { Apply(); appliedRipples = -1f; }

    void Update()
    {
        // new fish (bred / spawned) pick up the current ripple settings
        if (appliedRipples != ripplesPerUnit || appliedRippleAlpha != rippleOpacity || appliedFishCount != FishController.All.Count)
            ApplyRipples();
    }

    void Apply()
    {
        if (background != null)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            background.GetPropertyBlock(mpb);
            mpb.SetFloat(MURK, murk); mpb.SetFloat(CAUSTICS, caustics); mpb.SetFloat(SPEED, waterSpeed);
            background.SetPropertyBlock(mpb);
        }
        if (specks != null)
        {
            var main = specks.main;
            float k = GameSettings.ExtrasScale;                              // calm pass / CALM TANK
            main.maxParticles = Mathf.Max(10, Mathf.RoundToInt(maxSpecks * k));
            main.startColor = new Color(1f, 1f, 1f, speckOpacity * Mathf.Lerp(0.7f, 1f, k));
            var em = specks.emission; em.rateOverTime = specksPerSecond * k;
            var vel = specks.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(current * 0.3f, current * 0.8f);
            var noise = specks.noise; noise.enabled = true; noise.strength = 0.05f + current * 0.4f;
        }
    }

    void ApplyRipples()
    {
        appliedRipples = ripplesPerUnit; appliedRippleAlpha = rippleOpacity; appliedFishCount = FishController.All.Count;
        foreach (var f in FishController.All)
        {
            var ps = f.GetComponentInChildren<ParticleSystem>();
            if (ps == null) continue;
            float k = GameSettings.ExtrasScale;
            var em = ps.emission; em.rateOverDistance = ripplesPerUnit * k;
            var main = ps.main; main.startColor = new Color(1f, 1f, 1f, rippleOpacity * Mathf.Lerp(0.6f, 1f, k));
        }
    }
}
