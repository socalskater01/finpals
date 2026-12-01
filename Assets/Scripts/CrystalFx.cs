using UnityEngine;

// Crystal Cluster: a slow breathing glow, light sweeping across the facets (the crystals are
// drawn with FishTank/CrystalShimmer), and little twinkles popping at the crystal tips.
public class CrystalFx : MonoBehaviour
{
    public SpriteRenderer crystals;            // the shimmer layer
    public SpriteRenderer glow;                // additive violet glow
    public ParticleSystem twinkles;
    public Transform[] tips;                   // where twinkles appear

    [Range(0f, 1f)] public float glowMin = 0.3f;
    [Range(0f, 1f)] public float glowMax = 0.75f;
    public float breatheSpeed = 0.9f;
    public float twinkleEveryMin = 0.5f, twinkleEveryMax = 1.6f;

    static readonly int PULSE = Shader.PropertyToID("_Pulse");
    MaterialPropertyBlock mpb;
    float twinkleT, seed;

    void Awake() { seed = Random.Range(0f, 10f); }

    void Update()
    {
        float p = 0.5f + 0.5f * Mathf.Sin((Time.time + seed) * breatheSpeed);
        if (glow != null) { var c = glow.color; c.a = Mathf.Lerp(glowMin, glowMax, p); glow.color = c; }
        if (crystals != null)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            crystals.GetPropertyBlock(mpb);
            mpb.SetFloat(PULSE, p);
            crystals.SetPropertyBlock(mpb);
        }
        twinkleT -= Time.deltaTime;
        if (twinkleT <= 0f && twinkles != null && tips != null && tips.Length > 0)
        {
            twinkleT = Random.Range(twinkleEveryMin, twinkleEveryMax);
            var tip = tips[Random.Range(0, tips.Length)];
            if (tip != null)
            {
                var ep = new ParticleSystem.EmitParams { position = tip.position, applyShapeToPosition = false };
                twinkles.Emit(ep, 1);
            }
        }
    }
}
