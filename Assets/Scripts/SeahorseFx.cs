using UnityEngine;

// Seahorses: they bob gently up and down as they swim upright (fins fluttering in the frames),
// and when one settles down to rest in the seagrass it wraps its tail round as if holding on
// (pre-drawn HOLD frames), letting go again when it swims off.
[RequireComponent(typeof(SwimAnimation))]
public class SeahorseFx : MonoBehaviour
{
    public Sprite[] holdSwim, holdFar85, holdFar70;   // tail wrapped tight
    public float bobPixels = 1.5f;
    public float bobSpeed = 1.6f;

    SwimAnimation anim;
    FishController fc;
    Sprite[] normalSwim;
    SwimAnimation.FrameSet[] normalDepth, holdDepth;
    bool holding;
    float lastBob, seed;

    void Awake()
    {
        anim = GetComponent<SwimAnimation>();
        fc = GetComponent<FishController>();
        normalSwim = anim.swimFrames;
        normalDepth = anim.depthSizes;
        holdDepth = holdFar85 != null && holdFar85.Length > 0 && holdFar85[0] != null
            ? new[] { new SwimAnimation.FrameSet { swim = holdFar85 }, new SwimAnimation.FrameSet { swim = holdFar70 } }
            : new SwimAnimation.FrameSet[0];                     // HD: runtime depth scaling
        seed = Random.Range(0f, 10f);
    }

    void Update()
    {
        // bob: nudge by the change in a gentle sine (the fish's own movement is left alone)
        float bob = Mathf.Sin((Time.time + seed) * bobSpeed) * bobPixels / 32f;
        transform.position += new Vector3(0f, bob - lastBob, 0f);
        lastBob = bob;

        bool want = fc != null && fc.IsResting;
        if (want == holding || holdSwim == null || holdSwim.Length == 0) return;
        holding = want;
        anim.swimFrames = holding ? holdSwim : normalSwim;
        anim.depthSizes = holding ? holdDepth : normalDepth;
    }
}
