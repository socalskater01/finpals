using UnityEngine;

// HOLD A FINGER ON THE TANK: one fish (the nearest one that isn't busy) comes over and follows your
// finger around. Move your finger onto a toy from OLIVE and the fish plays with it - swims through the
// hoop, bops the ball, slides down the wave slide... (FishTricks.Lead). When the trick is done it goes
// back to following your finger; let go and it carries on with its day.
// Steering only (FishController.ApproachPoint, the same call the old hold-to-call used), so the frozen
// fish brain is untouched. Sleepy fish follow too, slower (SleepySteer, below). Driven by TankManager's hold gesture.
public static class FingerFollow
{
    const float REFRESH = 0.22f;        // how often the fish re-aims at the finger
    const float TOY_PAUSE = 1.2f;       // after a trick, a breather before the same toy can start again

    static FishController fish;
    static float refresh, pause;
    static FishToy lastToy;

    public static FishController Fish => fish;
    public static bool Active => fish != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { fish = null; lastToy = null; refresh = pause = 0f; }

    static bool Ok(FishController f) =>
        f != null && f.isActiveAndEnabled && f.State != null &&
        !f.IsFeeding && !f.IsCourting && !f.IsScattering && !f.OnPath;

    // the finger just started holding: pick the nearest free fish (an awake one if any is close; a sleepy
    // one follows too, just slower - SleepySteer)
    public static void Begin(Vector2 finger)
    {
        fish = Pick(finger);
        refresh = 0f; pause = 0f; lastToy = null;
        Tick(finger, 0f);
    }

    static FishController Pick(Vector2 finger)
    {
        FishController best = null; float bestD = float.MaxValue;
        foreach (var f in FishController.All)
        {
            if (!Ok(f)) continue;
            float d = ((Vector2)f.transform.position - finger).sqrMagnitude;
            if (f.IsSleepy) d = d * 2f + 4f;                        // a nearby awake fish is keener
            if (d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    public static void Tick(Vector2 finger, float dt)
    {
        if (fish == null && (fish = Pick(finger)) == null) return;   // (someone may wake up mid-hold)
        var tricks = FishTricks.Instance;
        if (tricks != null && tricks.Leading(fish)) { refresh = 0f; pause = TOY_PAUSE; return; }   // busy with a toy
        if (!Ok(fish)) { var next = Pick(finger); if (next == null) return; fish = next; refresh = 0f; }

        if (pause > 0f) pause -= dt;
        // the finger is on (or right by) a toy: go play with it
        var toy = ToyAt(finger);
        if (toy != null && tricks != null && (toy != lastToy || pause <= 0f) && tricks.Lead(fish, toy))
        {
            lastToy = toy;
            return;
        }

        refresh -= dt;
        if (refresh > 0f) return;
        refresh = REFRESH;
        fish.ApproachPoint(finger);
        if (fish.IsSleepy) SleepySteer.Set(fish, finger);           // drowsy: drifts after it, slower
    }

    public static void End() { fish = null; lastToy = null; }

    static FishToy ToyAt(Vector2 finger)
    {
        var dm = DecorationManager.Instance;
        var under = dm != null ? dm.PlacedAt(finger) : null;
        var toy = under != null ? under.GetComponent<FishToy>() : null;
        if (toy != null && toy.Ready) return toy;
        FishToy best = null; float bestD = float.MaxValue;
        foreach (var t in FishToy.All)
        {
            if (t == null || !t.Ready) continue;
            float r = 0.8f * Mathf.Max(0.5f, t.Deco.RowScale);
            float d = (t.Aim - finger).sqrMagnitude;
            if (d < r * r && d < bestD) { bestD = d; best = t; }
        }
        return best;
    }
}

// SLEEPY FOLLOWERS. A sleepy fish's own (frozen) controller pulls it back toward the reef every frame
// and ignores ApproachPoint, so for a sleepy fish you're leading we take over its position for that
// frame instead: undo the reef pull and drift it toward the goal at a drowsy pace. Runs after every
// Update (so after FishController moved it) but before SwimAnimation's LateUpdate (which faces and
// flexes the fish from how it moved). A goal lapses if nobody refreshes it, and the fish is its own
// sleepy self again.
[DefaultExecutionOrder(-100)]
public class SleepySteer : MonoBehaviour
{
    public const float SPEED = 0.7f;          // awake fish swim ~1.6
    const float LAPSE = 0.5f;

    class Goal { public Vector2 point, last; public float until; }
    static readonly System.Collections.Generic.Dictionary<FishController, Goal> goals =
        new System.Collections.Generic.Dictionary<FishController, Goal>();
    static SleepySteer runner;
    static readonly System.Collections.Generic.List<FishController> drop = new System.Collections.Generic.List<FishController>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { goals.Clear(); runner = null; }

    // steer a sleepy fish toward `point` (call again within half a second to keep it going)
    public static void Set(FishController f, Vector2 point)
    {
        if (f == null) return;
        if (runner == null) { var go = new GameObject("SleepySteer"); runner = go.AddComponent<SleepySteer>(); }
        if (!goals.TryGetValue(f, out var g)) { g = new Goal { last = f.transform.position }; goals[f] = g; }
        g.point = point; g.until = Time.time + LAPSE;
    }

    void LateUpdate()
    {
        drop.Clear();
        foreach (var kv in goals)
        {
            var f = kv.Key; var g = kv.Value;
            if (f == null || !f.isActiveAndEnabled || !f.IsSleepy || f.IsScattering || Time.time > g.until) { drop.Add(f); continue; }
            Vector2 goal = Clamp(g.point);
            float mul = f.Depth != null ? f.Depth.SpeedFactor : 1f;
            Vector2 p = Vector2.MoveTowards(g.last, goal, SPEED * mul * Time.deltaTime);   // from where WE left it
            f.transform.position = new Vector3(p.x, p.y, f.transform.position.z);
            g.last = p;
            var anim = f.GetComponent<SwimAnimation>();
            if (anim != null && Mathf.Abs(goal.x - p.x) > 0.05f) anim.FaceToward(goal.x - p.x);
            if (f.Depth != null) f.Depth.ComeForward(1f);
        }
        foreach (var f in drop) goals.Remove(f);
    }

    static Vector2 Clamp(Vector2 p)
    {
        var v = TankSpace.View;
        return new Vector2(Mathf.Clamp(p.x, TankSpace.Left + 0.6f, TankSpace.Right - 0.6f), Mathf.Clamp(p.y, v.yMin + 0.7f, v.yMax - 0.6f));
    }
}
