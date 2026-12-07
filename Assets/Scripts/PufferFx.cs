using UnityEngine;

// Pufferfish: puffs up into a spiky ball when it's stressed — at random moments, for a random
// short while (5-30 s by default) — and when it's startled. Inflating steps through the pre-drawn
// half-puffed frames (with a burst of bubbles), it bobs along slowly while puffed, then steps
// back down to its relaxed shape. Swaps SwimAnimation's frame sets; every set is pre-drawn.
[RequireComponent(typeof(SwimAnimation))]
public class PufferFx : MonoBehaviour
{
    [Header("Frames (relaxed / half / puffed)")]
    public Sprite[] normalSwim;
    public Sprite[] normalUpSmall, normalUpBig, normalDownSmall, normalDownBig;
    public Sprite[] normalFar85, normalFar70;
    public Sprite[] halfSwim, halfFar85, halfFar70;
    public Sprite[] puffedSwim, puffedFar85, puffedFar70;

    [Header("When it puffs up")]
    [Range(0f, 10f)] public float stressToPuff = 4f;     // stressed at least this much (0..10)...
    public float checkEvery = 2f;                         // ...it may puff: checked this often
    [Range(0f, 1f)] public float chance = 0.35f;          // chance per check
    public float puffMinSeconds = 5f, puffMaxSeconds = 30f;
    public bool puffWhenStartled = true;

    [Header("Motion")]
    [Range(0.2f, 1f)] public float puffedSpeed = 0.5f;   // x its normal speed while it's a ball
    public float inflateStep = 0.12f;                     // seconds per stage, quick puff...
    public float deflateStep = 0.4f;                      // ...slow deflate
    public int puffBubbles = 6;

    public bool Puffed => level == 2;
    public int Level => level;

    SwimAnimation anim;
    FishController fc;
    SwimAnimation.FrameSet[] normalDepth, halfDepth, puffedDepth;
    int level;
    float puffT, checkT, stepT, baseSpeed;
    static Sprite bubble;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { bubble = null; }

    void Awake()
    {
        anim = GetComponent<SwimAnimation>();
        fc = GetComponent<FishController>();
        // HD art has no pre-drawn far sizes (SwimAnimation scales at runtime): empty sets keep it that way
        normalDepth = Has(normalFar85) ? new[] { Set(normalFar85, true), Set(normalFar70, false) } : new SwimAnimation.FrameSet[0];
        halfDepth = Has(halfFar85) ? new[] { new SwimAnimation.FrameSet { swim = halfFar85 }, new SwimAnimation.FrameSet { swim = halfFar70 } } : new SwimAnimation.FrameSet[0];
        puffedDepth = Has(puffedFar85) ? new[] { new SwimAnimation.FrameSet { swim = puffedFar85 }, new SwimAnimation.FrameSet { swim = puffedFar70 } } : new SwimAnimation.FrameSet[0];
        baseSpeed = fc != null ? fc.speed : 1f;
        checkT = Random.Range(0f, checkEvery);
        Apply(0);                                   // a fry cloned mid-puff starts relaxed
    }

    static bool Has(Sprite[] s) => s != null && s.Length > 0 && s[0] != null;

    // the relaxed far-back sets keep their tilted frames (they live on SwimAnimation's own depthSizes)
    SwimAnimation.FrameSet Set(Sprite[] swim, bool first)
    {
        var src = anim.depthSizes != null && anim.depthSizes.Length > (first ? 0 : 1) ? anim.depthSizes[first ? 0 : 1] : null;
        if (src != null && src.swim == swim) return src;
        return new SwimAnimation.FrameSet { swim = swim };
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (fc != null)
        {
            if (puffWhenStartled && fc.IsScattering && puffT <= 0f) puffT = Random.Range(puffMinSeconds, puffMaxSeconds);
            checkT -= dt;
            if (checkT <= 0f)
            {
                checkT = checkEvery;
                if (puffT <= 0f && fc.State != null && fc.State.stress >= stressToPuff && Random.value < chance)
                    puffT = Random.Range(puffMinSeconds, puffMaxSeconds);
            }
        }
        if (puffT > 0f) puffT -= dt;

        int target = puffT > 0f ? 2 : 0;
        if (level != target)
        {
            stepT -= dt;
            if (stepT <= 0f)
            {
                int next = level + (target > level ? 1 : -1);
                if (next == 1 && level == 0) Bubbles();
                Apply(next);
                stepT = target > level ? inflateStep : deflateStep;
            }
        }
        else stepT = 0f;
    }

    void Apply(int lv)
    {
        level = lv;
        if (lv == 0)
        {
            if (normalSwim != null && normalSwim.Length > 0) anim.swimFrames = normalSwim;
            anim.tiltUpSmall = normalUpSmall; anim.tiltUpBig = normalUpBig;
            anim.tiltDownSmall = normalDownSmall; anim.tiltDownBig = normalDownBig;
            anim.depthSizes = normalDepth; anim.noTilt = false;
        }
        else
        {
            anim.swimFrames = lv == 1 ? halfSwim : puffedSwim;
            anim.tiltUpSmall = anim.tiltUpBig = anim.tiltDownSmall = anim.tiltDownBig = null;   // round: no tilting
            anim.depthSizes = lv == 1 ? halfDepth : puffedDepth; anim.noTilt = true;
        }
        if (fc != null) fc.speed = baseSpeed * (lv == 2 ? puffedSpeed : lv == 1 ? Mathf.Lerp(1f, puffedSpeed, 0.5f) : 1f);
    }

    void Bubbles()
    {
        if (bubble == null) bubble = Resources.Load<Sprite>("bubble");
        if (bubble == null) return;
        var sr = GetComponent<SpriteRenderer>();
        for (int i = 0; i < puffBubbles; i++)
        {
            var go = new GameObject("Bubble");
            go.transform.position = transform.position + (Vector3)(Random.insideUnitCircle * 0.5f);
            float k = Random.Range(0.5f, 0.9f); go.transform.localScale = new Vector3(k, k, 1f);
            var b = go.AddComponent<SpriteRenderer>(); b.sprite = bubble;
            if (sr != null) { b.sortingLayerName = sr.sortingLayerName; b.sortingOrder = sr.sortingOrder + 3; }
            go.AddComponent<Bubble>();
        }
    }
}
