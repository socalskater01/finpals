using System.Collections.Generic;
using UnityEngine;

// The look of the GLOWTIDE aura: night-blue water full of twinkling bioluminescent plankton
// (FishTank/Glowtide on a screen quad) — and every fish leaves a glowing trail of sparks
// behind its tail as it swims, brighter the faster it goes. Settings update live.
[ExecuteAlways]
public class GlowtideFX : MonoBehaviour, IWaterLook
{
    public SpriteRenderer water;
    public ParticleSystem trails;

    [Header("Water")]
    public Color deepColor = new Color(0.01f, 0.03f, 0.10f);
    public Color surfaceColor = new Color(0.02f, 0.10f, 0.20f);
    [Range(0f, 1f)] public float darkness = 0.66f;
    public Color glowColor = new Color(0.35f, 1f, 0.85f);
    [Range(0f, 1f)] public float plankton = 0.8f;
    [Range(0f, 0.05f)] public float planktonDensity = 0.006f;
    [Range(0f, 1f)] public float swirls = 0.35f;          // thin threads of glowing current

    [Header("Fish trails")]
    [Range(0f, 40f)] public float sparksPerUnit = 22f;       // sparks per world unit a fish swims
    public Color trailColor = new Color(0.4f, 1f, 0.9f);
    public Color trailColorB = new Color(0.45f, 0.7f, 1f);

    static readonly int PIXELS = Shader.PropertyToID("_Pixels"), BLEND = Shader.PropertyToID("_Blend"), DEEP = Shader.PropertyToID("_Deep"),
        TOP = Shader.PropertyToID("_Top"), TINT = Shader.PropertyToID("_Tint"), GLOW = Shader.PropertyToID("_Glow"),
        PLANK = Shader.PropertyToID("_Plankton"), DENS = Shader.PropertyToID("_Density"), SWIRL = Shader.PropertyToID("_Swirl");
    MaterialPropertyBlock mpb;
    WaterEffect effect;
    readonly Dictionary<FishController, (Vector2 last, float carry)> seen = new Dictionary<FishController, (Vector2, float)>();

    public float Blend => effect != null ? effect.blend : 1f;

    void OnEnable() { WaterLook.Active = this; }
    void OnDisable() { if (WaterLook.Active == (IWaterLook)this) WaterLook.Active = null; }

    public Color WaterAt(float h01, Color under) => Color.Lerp(under, Color.Lerp(deepColor, surfaceColor, h01), darkness * Blend);

    void LateUpdate()
    {
        if (effect == null) effect = GetComponent<WaterEffect>();
        float blend = Blend;
        var px = WaterLook.FitToCamera(transform, water);
        if (water != null)
        {
            water.enabled = blend > 0.001f;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            water.GetPropertyBlock(mpb);
            mpb.SetVector(PIXELS, new Vector4(px.x, px.y, 0f, 0f)); mpb.SetFloat(BLEND, blend);
            mpb.SetColor(DEEP, deepColor); mpb.SetColor(TOP, surfaceColor); mpb.SetFloat(TINT, darkness);
            mpb.SetColor(GLOW, glowColor); mpb.SetFloat(PLANK, plankton); mpb.SetFloat(DENS, planktonDensity); mpb.SetFloat(SWIRL, swirls);
            water.SetPropertyBlock(mpb);
        }
        if (Application.isPlaying) Trails(blend);
    }

    void Trails(float blend)
    {
        if (trails == null || blend <= 0.01f) return;
        var ep = new ParticleSystem.EmitParams();
        foreach (var f in FishController.All)
        {
            if (f == null) continue;
            Vector2 p = f.transform.position;
            if (!seen.TryGetValue(f, out var s)) { seen[f] = (p, 0f); continue; }
            float dist = Vector2.Distance(p, s.last);
            float n = s.carry + dist * sparksPerUnit;
            int emit = Mathf.Min((int)n, 12);
            if (emit > 0)
            {
                var sr = f.GetComponent<SpriteRenderer>();
                float face = sr != null && sr.flipX ? -1f : 1f;
                float half = sr != null ? sr.bounds.extents.x * 0.8f : 0.4f;
                for (int i = 0; i < emit; i++)
                {
                    float k = (i + 1f) / emit;
                    ep.position = Vector2.Lerp(s.last, p, k) + new Vector2(-face * half, Random.Range(-0.08f, 0.08f));
                    ep.velocity = new Vector3(-face * Random.Range(0.05f, 0.25f), Random.Range(-0.05f, 0.12f), 0f);
                    var c = Color.Lerp(trailColor, trailColorB, Random.value);
                    ep.startColor = new Color(c.r, c.g, c.b, blend);
                    ep.startLifetime = Random.Range(1.2f, 2.2f);
                    ep.startSize = Random.Range(2f, 3.5f) / 32f;
                    trails.Emit(ep, 1);
                }
            }
            seen[f] = (p, n - emit);
        }
    }
}
