using UnityEngine;

// How far back in the tank a fish is swimming: 0 = right against the front glass, 1 = by the
// back glass. Added to every fish automatically (FishController). The depth drifts slowly on
// its own; the fish comes forward to eat, to court, or when you call it over, and tucks back
// into the seagrass to rest. Depth drives:
//   size   : pre-drawn smaller frames further back (SwimAnimation.depthSizes — clean outlines)
//   haze   : fades toward the water colour (HueShiftSprite _Fog)
//   order  : nearer fish draw over further ones; far fish slip BEHIND the seagrass and props
//   speed  : further fish look slower (less screen distance for the same swim)
//   floor  : the tank floor rises toward the back, so far fish keep higher on screen
// Tuning lives on DepthFX (the Depth object in the scene).
[DisallowMultipleComponent]
public class FishDepth : MonoBehaviour
{
    [Range(0f, 1f)] public float depth = 0.3f;

    public int SizeLevel { get; private set; }
    public bool HasSortOverride => overrideLayer != null;

    // Draw this fish at a set layer/order (e.g. between a castle's back and front while it swims
    // through the gate). Cleared with ClearSortOverride.
    public void SetSortOverride(string layer, int order) { overrideLayer = layer; overrideOrder = order; appliedOrder = int.MinValue; }
    public void ClearSortOverride() { overrideLayer = null; appliedOrder = int.MinValue; appliedLayer = null; }
    string overrideLayer, appliedLayer;
    int overrideOrder;
    public bool BehindPlants { get; private set; }
    public float SpeedFactor => Mathf.Lerp(1f, Cfg != null ? Cfg.farSpeed : 0.7f, depth);
    public float FloorLift => depth * (Cfg != null ? Cfg.FloorBandWorld : 0.69f);

    float target, wanderT, comeForwardUntil;
    FishController fc;
    SwimAnimation anim;
    SpriteRenderer body;
    ParticleSystemRenderer ripples;
    BubbleEmitter bubbles;
    MaterialPropertyBlock mpb;
    float appliedFog = -1f;
    int appliedOrder = int.MinValue;
    static readonly int FOG = Shader.PropertyToID("_Fog");

    static DepthFX Cfg => DepthFX.Instance;

    void Awake()
    {
        fc = GetComponent<FishController>();
        anim = GetComponent<SwimAnimation>();
        body = GetComponent<SpriteRenderer>();
        ripples = GetComponentInChildren<ParticleSystemRenderer>(true);
        bubbles = GetComponent<BubbleEmitter>();
        target = depth;
        wanderT = Random.Range(3f, 10f);
    }

    void OnEnable() { appliedFog = -1f; appliedOrder = int.MinValue; }

    // Swim at this depth while following a route (e.g. through a castle in the back row).
    public void HoldDepth(float d) { heldDepth = Mathf.Clamp01(d); }
    public void ReleaseDepth() { heldDepth = -1f; }
    float heldDepth = -1f;

    // Called when you hold a finger in the tank to call the fish over.
    public void ComeForward(float seconds) { comeForwardUntil = Time.time + seconds; }

    void Update()
    {
        var c = Cfg;
        if (c != null && !c.fishDepth) { depth = 0f; Apply(); return; }
        float dt = Time.deltaTime;

        // what depth does the fish want right now?
        float want, speed = c != null ? c.depthDriftSpeed : 0.06f;
        if (fc != null && fc.OnPath && heldDepth >= 0f) { want = heldDepth; speed = 0.45f; }
        else if (fc != null && (fc.IsFeeding || fc.OnPath || Time.time < comeForwardUntil)) { want = 0.05f; speed = 0.45f; }
        else if (fc != null && fc.IsCourting) { want = 0.1f; speed = 0.3f; }
        else if (fc != null && fc.IsSleepy) { want = 0.8f; speed = 0.12f; }   // tucked into the grass
        else
        {
            wanderT -= dt;
            if (wanderT <= 0f)
            {
                float lo = c != null ? c.wanderSecondsMin : 12f, hi = c != null ? c.wanderSecondsMax : 28f;
                wanderT = Random.Range(lo, hi);
                float r = Random.value;
                target = r < 0.45f ? Random.Range(0f, 0.3f) : r < 0.75f ? Random.Range(0.3f, 0.65f) : Random.Range(0.65f, 1f);
            }
            want = target;
        }
        depth = Mathf.MoveTowards(depth, want, speed * dt);

        // keep above the floor, which rises toward the back (a set route knows where it's going)
        if (fc != null && !fc.OnPath)
        {
            float minY = fc.BottomY + FloorLift;
            var p = transform.position;
            if (p.y < minY) transform.position = new Vector3(p.x, Mathf.MoveTowards(p.y, minY, 0.6f * dt), p.z);
        }
        Apply();
    }

    void Apply()
    {
        var c = Cfg;
        // size: pick the pre-drawn frames (with a little hysteresis so it never flickers)
        float t1 = c != null ? c.sizeStep1 : 0.35f, t2 = c != null ? c.sizeStep2 : 0.7f;
        int lvl = SizeLevel;
        if (depth < t1 - 0.04f) lvl = 0;
        else if (depth > t1 + 0.04f && depth < t2 - 0.04f) lvl = 1;
        else if (depth > t2 + 0.04f) lvl = 2;
        SizeLevel = lvl;
        if (anim != null) anim.sizeLevel = lvl;

        // haze
        float fog = depth * (c != null ? c.maxHaze : 0.55f);
        if (body != null && Mathf.Abs(fog - appliedFog) > 0.004f)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            body.GetPropertyBlock(mpb);
            mpb.SetFloat(FOG, fog);
            body.SetPropertyBlock(mpb);
            appliedFog = fog;
        }

        // behind the plants when far back — but never switch while overlapping a bed or a prop,
        // so the fish never pops from in front of the grass to behind it
        bool want = BehindPlants ? depth > 0.5f : depth > 0.6f;
        if (want != BehindPlants && !Overlapping()) BehindPlants = want;
        int order = BehindPlants ? -40 + Mathf.RoundToInt((1f - depth) * 10f) : Mathf.RoundToInt((1f - depth) * 10f);
        string layer = BehindPlants ? "Plants" : "Default";
        if (overrideLayer != null) { layer = overrideLayer; order = overrideOrder; }
        if ((order != appliedOrder || layer != appliedLayer) && body != null)
        {
            appliedLayer = layer;
            body.sortingLayerName = layer; body.sortingOrder = order;
            if (ripples != null) { ripples.sortingLayerName = layer; ripples.sortingOrder = order - 1; }
            if (bubbles != null) { bubbles.sortingLayer = layer; bubbles.sortingOrder = order + 3; }
            appliedOrder = order;
        }
    }

    bool Overlapping()
    {
        Vector2 p = transform.position;
        float hw = body != null ? body.bounds.extents.x : 0.6f;
        var up = TankUpkeep.Instance;
        if (up != null)
            foreach (var bed in up.Beds)
                if (bed != null && Mathf.Abs(p.x - bed.Base.x) < bed.Width * 0.5f + hw && p.y < bed.Base.y + bed.WorldHeight + 0.3f)
                    return true;
        foreach (var d in Decoration.All)
            if (d != null && Mathf.Abs(p.x - d.transform.position.x) < d.halfWidth + hw && Mathf.Abs(p.y - d.transform.position.y) < d.halfHeight + 0.5f)
                return true;
        return false;
    }
}
