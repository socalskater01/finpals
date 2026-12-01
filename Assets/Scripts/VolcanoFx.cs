using UnityEngine;

// Mini Volcano: lava flows down the cracks (FishTank/LavaFlow on the lava layer), embers drift
// up from the crater under an orange glow, the odd bubble rises — and every so often it
// ERUPTS: the lava flares, the glow flashes and a fountain of embers and bubbles bursts out.
public class VolcanoFx : MonoBehaviour
{
    public SpriteRenderer lava;                // lava layer (LavaFlow material)
    public SpriteRenderer glow;                // additive orange glow
    public ParticleSystem embers;              // at the crater
    public Transform crater;

    [Header("Idle")]
    [Range(0f, 1f)] public float glowMin = 0.35f;
    [Range(0f, 1f)] public float glowMax = 0.6f;
    public float bubbleEveryMin = 1.2f, bubbleEveryMax = 2.8f;

    [Header("Eruption")]
    public float eruptEveryMin = 12f, eruptEveryMax = 22f;
    public int eruptEmbers = 26;
    public int eruptBubbles = 6;
    public float coolDown = 2.2f;              // seconds for the flare to die down

    static readonly int HEAT = Shader.PropertyToID("_Heat");
    Decoration deco;
    MaterialPropertyBlock mpb;
    float heat, eruptT, bubbleT, seed;

    void Awake()
    {
        deco = GetComponent<Decoration>();
        eruptT = Random.Range(5f, eruptEveryMax);
        seed = Random.Range(0f, 10f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector2 c = crater != null ? (Vector2)crater.position : (Vector2)transform.position;
        eruptT -= dt;
        if (eruptT <= 0f)
        {
            eruptT = Random.Range(eruptEveryMin, eruptEveryMax);
            heat = 1f;
            if (embers != null)
            {
                var ep = new ParticleSystem.EmitParams();
                for (int i = 0; i < eruptEmbers; i++)
                {
                    ep.velocity = new Vector3(Random.Range(-0.9f, 0.9f), Random.Range(1.6f, 3.2f), 0f);
                    ep.startLifetime = Random.Range(0.9f, 1.8f);
                    embers.Emit(ep, 1);
                }
            }
            for (int i = 0; i < eruptBubbles; i++)
                deco.SpawnBubble(c + new Vector2(Random.Range(-0.2f, 0.2f), i * 0.08f), Random.Range(0.7f, 1.2f), Random.Range(1.2f, 1.8f));
        }
        heat = Mathf.MoveTowards(heat, 0f, dt / coolDown);

        bubbleT -= dt;
        if (bubbleT <= 0f) { bubbleT = Random.Range(bubbleEveryMin, bubbleEveryMax); deco.SpawnBubble(c, Random.Range(0.4f, 0.7f), 0.8f); }

        float flicker = 0.5f + 0.5f * Mathf.Sin((Time.time + seed) * 2.3f) * Mathf.Sin((Time.time + seed) * 3.7f);
        if (glow != null) { var col = glow.color; col.a = Mathf.Clamp01(Mathf.Lerp(glowMin, glowMax, flicker) + heat * 0.5f); glow.color = col; }
        if (lava != null)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            lava.GetPropertyBlock(mpb);
            mpb.SetFloat(HEAT, heat);
            lava.SetPropertyBlock(mpb);
        }
    }
}
