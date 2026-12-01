using UnityEngine;

// Sunken Castle: the flag waves, windows flicker warm, the gate lanterns glow teal, the odd
// bubble rises from the turret — and every so often a nearby fish swims right THROUGH the gate.
//
// How the swim-through works: the castle is drawn in two layers, BACK (inside of the archway)
// and FRONT (every wall pixel). The invited fish swims a set route: line up beside the castle,
// through the gate, out the other side. While it's between the two entry points it's drawn
// BETWEEN those layers (behind the towers, visible in the archway). The switch happens only
// while the fish is fully clear of the walls, so it never pops.
//
// Layers (Decoration.rotatable): 0 = front (3 flag frames per angle), 1 = back, 2 = lights.
public class CastleFx : MonoBehaviour
{
    public SpriteRenderer lights;              // windows + lanterns
    public SpriteRenderer glow;                // warm additive glow
    public Transform gate, enterLeft, enterRight, turret;

    [Header("Swim-through")]
    public bool swimThrough = true;
    public float inviteEveryMin = 7f, inviteEveryMax = 15f;
    public float inviteRadius = 5f;            // fish this close (world units) may be invited
    [Range(0.3f, 1.5f)] public float swimSpeed = 0.75f;   // x the fish's normal speed

    [Header("Life")]
    public float flagFps = 5f;
    public float bubbleEveryMin = 3f, bubbleEveryMax = 7f;
    [Range(0f, 1f)] public float glowMin = 0.45f, glowMax = 0.8f;

    Decoration deco;
    FishController guest;
    float inviteT, flagT, bubbleT, flickT, seed;
    int flagFrame;

    void Awake()
    {
        deco = GetComponent<Decoration>();
        inviteT = Random.Range(3f, inviteEveryMax);
        bubbleT = Random.Range(1f, bubbleEveryMax);
        seed = Random.Range(0f, 10f);
    }

    void OnDisable() { EndGuest(true); }

    void Update()
    {
        float dt = Time.deltaTime;

        // flag
        flagT += dt;
        if (flagT >= 1f / Mathf.Max(0.1f, flagFps)) { flagT = 0f; flagFrame = (flagFrame + 1) % 3; deco.SetLayerFrame(0, flagFrame); }

        // warm windows flicker, the glow breathes
        flickT -= dt;
        if (lights != null && flickT <= 0f) { flickT = Random.Range(0.08f, 0.2f); var c = lights.color; c.a = Random.Range(0.75f, 1f); lights.color = c; }
        if (glow != null)
        {
            var c = glow.color; c.a = Mathf.Lerp(glowMin, glowMax, 0.5f + 0.5f * Mathf.Sin((Time.time + seed) * 0.8f)); glow.color = c;
        }

        // a bubble from the turret now and then
        bubbleT -= dt;
        if (bubbleT <= 0f && turret != null) { bubbleT = Random.Range(bubbleEveryMin, bubbleEveryMax); deco.SpawnBubble(turret.position, Random.Range(0.5f, 0.8f), 0.8f); }

        // swim-through
        if (guest != null) UpdateGuest();
        else if (swimThrough && !deco.Carried && !deco.Sinking)
        {
            inviteT -= dt;
            if (inviteT <= 0f) { inviteT = Random.Range(inviteEveryMin, inviteEveryMax); Invite(); }
        }
    }

    void Invite()
    {
        if (gate == null || enterLeft == null || enterRight == null) return;
        FishController best = null; float bestD = inviteRadius;
        foreach (var f in FishController.All)
        {
            if (f == null || f.IsCourting || f.IsFeeding || f.IsSleepy || f.OnPath || f.IsScattering) continue;
            if (f.Depth != null && Mathf.Abs(f.Depth.depth - deco.RowDepth) > 0.55f) continue;   // too far from the castle's row
            float d = Vector2.Distance(f.transform.position, gate.position);
            if (d < bestD) { bestD = d; best = f; }
        }
        if (best == null) return;

        // go in on the side the fish is already on (if that side is inside the tank)
        Vector2 l = enterLeft.position, r = enterRight.position;
        bool fromLeft = best.transform.position.x < gate.position.x;
        if (fromLeft && !InTank(l)) fromLeft = false;
        else if (!fromLeft && !InTank(r)) fromLeft = true;
        Vector2 a = fromLeft ? l : r, b = fromLeft ? r : l;
        if (!InTank(a)) return;
        Vector2 axis = (b - a).normalized;
        var route = new[] { a - axis * 0.5f, a, (Vector2)gate.position, b, b + axis * 0.7f };
        guest = best;
        guest.SwimPath(route, swimSpeed, f => { if (f == guest) EndGuest(false); });
        if (guest.Depth != null) guest.Depth.HoldDepth(deco.RowDepth);   // same size as the castle's row
    }

    void UpdateGuest()
    {
        if (guest == null || !guest.OnPath || deco.Carried || deco.Sinking) { EndGuest(true); return; }
        // inside = between the two entry points along the gate's axis (follows the castle's rotation)
        Vector2 l = enterLeft.position, r = enterRight.position, p = guest.transform.position;
        float len = Vector2.Distance(l, r);
        float s = Vector2.Dot(p - l, (r - l) / Mathf.Max(len, 0.001f));
        bool inside = s > 0.02f && s < len - 0.02f;
        var depth = guest.Depth;
        if (depth == null) return;
        if (inside) depth.SetSortOverride("Plants", deco.SortBase + 1);   // between the back and front layers
        else if (depth.HasSortOverride) depth.ClearSortOverride();
    }

    void EndGuest(bool cancel)
    {
        if (guest != null)
        {
            if (cancel && guest.OnPath) guest.CancelPath();
            if (guest.Depth != null) { guest.Depth.ClearSortOverride(); guest.Depth.ReleaseDepth(); }
        }
        guest = null;
    }

    static bool InTank(Vector2 p)
    {
        var cam = Camera.main;
        if (cam == null) return true;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        return p.x > lo.x + 0.7f && p.x < hi.x - 0.7f;
    }
}
