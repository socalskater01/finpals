using System.Collections.Generic;
using UnityEngine;

// A rare shimmering golden fish (a Gildfin) that VISITS: it swims in from one side, darts about
// trailing sparkles, then swims off the other side. Tap it before it leaves and it gives you a
// pearl, then zips away in a burst of sparkles. It isn't one of your fish (not saved, no card) —
// to OWN a Gildfin you have to find one in a gift chest.
// It's meant to be a challenge: it hovers only briefly (the moments you can catch it), then
// darts off in a sudden burst, sometimes zig-zagging twice; a tap that misses but lands close
// makes it bolt away from your finger and stay jumpy (shorter hovers) for a few seconds.
// Sent by GoldenVisitorSpawner (tank: every few minutes; title screen: more often).
public class GoldenVisitor : MonoBehaviour
{
    public static readonly List<GoldenVisitor> Active = new List<GoldenVisitor>();

    public float speed = 1.7f;                              // gliding / leaving speed
    public float stayMin = 9f, stayMax = 14f;
    public int pearls = 1;
    public ParticleSystem sparkles;            // trail + burst

    [Header("Erratic darting")]
    public float dashSpeed = 7f;
    public Vector2 dashTime = new Vector2(0.22f, 0.45f);
    public Vector2 dashDistance = new Vector2(2f, 4.5f);
    public Vector2 hoverTime = new Vector2(0.4f, 1.0f);    // the catchable moments
    [Range(0f, 1f)] public float zigZagChance = 0.4f;       // chain a second dash at a sharp angle
    [Range(0f, 1f)] public float glideChance = 0.1f;        // sometimes cruise instead of darting
    public float startleRadius = 2.6f;                      // a missed tap this close makes it bolt
    public float waryTime = 4f;                             // ...and hover only half as long after

    SwimAnimation anim;
    SpriteRenderer sr;
    Vector2 target, vel, lastDir;
    float stay, sparkleT, phaseT, wary;
    bool leaving, claimed;
    int exitSide;
    Vector2 lo, hi;
    enum Phase { Hover, Dash, Glide }
    Phase phase = Phase.Glide;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    public static GoldenVisitor Send(GoldenVisitor prefab)
    {
        var cam = Camera.main;
        if (prefab == null || cam == null) return null;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        bool fromLeft = Random.value < 0.5f;
        var v = Instantiate(prefab, new Vector2(fromLeft ? lo.x - 1.2f : hi.x + 1.2f, Random.Range(lo.y + 2f, hi.y - 1.5f)), Quaternion.identity);
        v.exitSide = fromLeft ? 1 : -1;
        return v;
    }

    void Start()
    {
        anim = GetComponent<SwimAnimation>();
        sr = GetComponent<SpriteRenderer>();
        var cam = Camera.main;
        lo = cam.ViewportToWorldPoint(Vector3.zero); hi = cam.ViewportToWorldPoint(Vector3.one);
        stay = Random.Range(stayMin, stayMax);
        if (anim != null) anim.turnFrameTime = 0.03f;      // it whips round, it doesn't amble
        // swim in a short way, then start darting
        Vector2 p0 = transform.position;
        target = new Vector2(p0.x + exitSide * Random.Range(2.5f, 3.5f), Mathf.Clamp(p0.y, lo.y + 1.8f, hi.y - 1.4f));
        phase = Phase.Glide; phaseT = 1.6f;
    }

    void Pick() => target = new Vector2(Random.Range(lo.x + 1.5f, hi.x - 1.5f), Random.Range(lo.y + 1.8f, hi.y - 1.4f));

    // A dash: a sudden burst a few units off in a new direction (sharply off the last one when
    // zig-zagging, straight away from `away` when startled), bounced back inside the tank.
    void Dash(bool zig, Vector2? away = null)
    {
        Vector2 p = transform.position;
        Vector2 dir;
        if (away.HasValue && (p - away.Value).sqrMagnitude > 0.001f) dir = (p - away.Value).normalized;
        else if (zig && lastDir != Vector2.zero)
            dir = Quaternion.Euler(0f, 0f, (Random.value < 0.5f ? 1f : -1f) * Random.Range(100f, 150f)) * lastDir;
        else dir = Random.insideUnitCircle.normalized;
        dir.y *= 0.6f;                                           // fish dart more sideways than up / down
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        float dist = Random.Range(dashDistance.x, dashDistance.y);
        float minX = lo.x + 1.2f, maxX = hi.x - 1.2f, minY = lo.y + 1.6f, maxY = hi.y - 1.2f;
        Vector2 t = p + dir * dist;
        if (t.x < minX || t.x > maxX) dir.x = -dir.x;            // bounce off the walls instead of pressing into them
        if (t.y < minY || t.y > maxY) dir.y = -dir.y;
        t = p + dir * dist;
        target = new Vector2(Mathf.Clamp(t.x, minX, maxX), Mathf.Clamp(t.y, minY, maxY));
        lastDir = dir;
        phase = Phase.Dash;
        phaseT = Random.Range(dashTime.x, dashTime.y);
        if (sparkles != null) sparkles.Emit(3);
        WaterLens.Ripple(p, 0.3f);
    }

    void Hover()
    {
        phase = Phase.Hover;
        phaseT = Random.Range(hoverTime.x, hoverTime.y) * (wary > 0f ? 0.5f : 1f);
        target = (Vector2)transform.position + Random.insideUnitCircle * 0.25f;   // a little drift, nearly still
    }

    // A tap that missed, close by: bolt away from it.
    void Startle(Vector2 from)
    {
        if (leaving) return;
        wary = waryTime;
        Dash(false, from);
        phaseT *= 1.3f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        stay -= dt;
        wary -= dt;
        if (!leaving && stay <= 0f) Leave();
        Vector2 p = transform.position;

        // what next?
        if (!leaving)
        {
            phaseT -= dt;
            bool arrived = Vector2.Distance(p, target) < 0.15f;
            if (phase == Phase.Dash && (phaseT <= 0f || arrived))
            {
                if (Random.value < zigZagChance) Dash(true); else Hover();
            }
            else if (phase == Phase.Hover && phaseT <= 0f)
            {
                if (Random.value < glideChance) { Pick(); phase = Phase.Glide; phaseT = 3f; }
                else Dash(false);
            }
            else if (phase == Phase.Glide && (arrived || phaseT <= 0f)) Hover();
        }

        // move: snappy bursts that ease off, a slow drift while hovering
        float sp = leaving ? (claimed ? speed * 3f : speed * 2.2f)
                 : phase == Phase.Dash ? dashSpeed : phase == Phase.Glide ? speed : 0.35f;
        float accel = phase == Phase.Dash && !leaving ? 14f : 5f;
        Vector2 to = target - p;
        Vector2 want = to.magnitude > 0.01f ? to.normalized * Mathf.Min(sp, to.magnitude * 6f) : Vector2.zero;
        vel = Vector2.Lerp(vel, want, 1f - Mathf.Exp(-accel * dt));
        if (anim != null && Mathf.Abs(to.x) > 0.05f) anim.FaceToward(to.x);
        p += vel * dt;
        p.y += Mathf.Sin(Time.time * 2.2f) * 0.15f * dt;                // a lazy golden bob
        transform.position = p;
        if (leaving && (p.x < lo.x - 1.5f || p.x > hi.x + 1.5f)) Destroy(gameObject);

        sparkleT -= dt;
        if (sparkleT <= 0f && sparkles != null) { sparkleT = Random.Range(0.12f, 0.3f); sparkles.Emit(1); }
    }

    void Leave()
    {
        leaving = true;
        phase = Phase.Glide;
        target = new Vector2(exitSide > 0 ? hi.x + 2f : lo.x - 2f, transform.position.y + Random.Range(-0.5f, 0.8f));
    }

    // Tapped? Gives its pearl (once) and zips away. A near miss startles it instead (the tap
    // still counts as a normal tap for everything else).
    // startle: a near miss makes it bolt (off for the finger-down check, so only a real tap can startle it)
    public static bool TryTap(Vector2 world) => TryTap(world, true);
    public static bool TryTap(Vector2 world, bool startle)
    {
        const float GRACE = 0.25f;                                  // a little forgiving: it's small and fast
        foreach (var v in Active)
        {
            if (v == null || v.claimed) continue;
            var b = v.sr != null ? v.sr.bounds : new Bounds(v.transform.position, Vector3.one);
            if (Mathf.Abs(world.x - b.center.x) <= b.extents.x + GRACE && Mathf.Abs(world.y - b.center.y) <= b.extents.y + GRACE)
            {
                v.claimed = true;
                Rewards.Pearls(v.pearls, (Vector2)v.transform.position + Vector2.up * 0.4f);
                DailyTasks.Report("golden");
                AudioManager.Instance?.PlaySparkle();
                if (v.sparkles != null) v.sparkles.Emit(14);
                // zip off whichever way it's nearer
                v.exitSide = world.x < 0f ? -1 : 1;
                v.Leave();
                return true;
            }
            if (startle && Vector2.Distance(world, b.center) < v.startleRadius) v.Startle(world);
        }
        return false;
    }
}
