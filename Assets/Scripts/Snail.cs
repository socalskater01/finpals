using System.Collections.Generic;
using UnityEngine;

// The algae-eating SNAIL. It lives on the front glass (drawn in front of everything, on top of
// the algae) and crawls slowly anywhere on it — up, down, sideways — heading for the thickest
// algae it can find and eating a clean path through it, leaving a faint glistening slime trail.
// With no algae about it just wanders. Tap it and it pulls into its shell for a moment.
// Art: 8 headings x 4 crawl frames (+ a "hidden in shell" frame per heading) from snail_art.py.
public class Snail : MonoBehaviour, ICritter
{
    public static readonly List<Snail> Active = new List<Snail>();

    public Sprite[] crawl;                     // 8 headings x 4 frames (heading-major)
    public Sprite[] hide;                      // 8 headings
    public Sprite slime;

    [Header("Crawling")]
    public float speed = 0.4f;                 // world units / second — snail pace (was 0.22)
    public float turnSpeed = 110f;              // degrees / second
    [Header("Personal space")]
    public float minGap = 0.68f;               // shell-to-shell: two snails' centres never get closer than this
    public float avoidRange = 1.3f;            // start steering around another snail inside this distance
    [Header("Eating algae")]
    public float eatRadius = 0.36f;
    public float eatStrength = 0.35f;          // per bite (a bite every 0.1 s)

    SpriteRenderer sr;
    AlgaeLayer algae;
    float heading, travelled, biteT, retargetT, hideT, slimeT, dropY;
    Vector2 pos, target;
    static readonly List<Vector2> taken = new List<Vector2>();   // where the other snails are headed
    bool dropping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    public void Place(bool dropIn, int index) => Place(dropIn);

    // dropIn: it slides down the glass from the top (just bought); otherwise it's already there
    public void Place(bool dropIn)
    {
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        // pick a spot (and landing height) clear of the other snails
        for (int tries = 0; tries < 24; tries++)
        {
            pos = new Vector2(Random.Range(lo.x + 1f, hi.x - 1f), dropIn ? hi.y + 0.6f : Random.Range(lo.y + 1f, hi.y - 1f));
            dropY = Random.Range(lo.y + 2f, hi.y - 2f);
            if (Clear(new Vector2(pos.x, dropIn ? dropY : pos.y), minGap * 1.6f)) break;
        }
        dropping = dropIn;
        heading = dropIn ? 270f : Random.Range(0f, 360f);
        target = pos;
        Draw();
    }

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        float dt = Time.deltaTime;
        if (algae == null) algae = FindAnyObjectByType<AlgaeLayer>();
        if (dropping)
        {
            pos.y = Mathf.MoveTowards(pos.y, dropY, 2.2f * dt);          // slides down onto the glass
            if (pos.y <= dropY) { dropping = false; pos = Separate(pos); AudioManager.Instance?.PlayBubble(); }
            Draw(0);
            return;
        }
        if (hideT > 0f) { hideT -= dt; Draw(-1); return; }                 // hiding in its shell

        // where to go: the best algae, or somewhere to wander
        retargetT -= dt;
        if (retargetT <= 0f || Vector2.Distance(pos, target) < 0.15f)
        {
            retargetT = Random.Range(1.5f, 3f);
            taken.Clear();
            foreach (var o in Active) if (o != this && o != null) taken.Add(o.target);
            if (algae == null || !algae.FindAlgae(pos, out target, taken)) target = Wander();
        }
        // turn toward it (slowly), steering around any snail in the way, then creep forward
        Vector2 toTarget = target - pos, away = Vector2.zero;
        foreach (var o in Active)
        {
            if (o == this || o == null || o.dropping) continue;
            Vector2 d = pos - o.pos; float dist = d.magnitude;
            if (dist < 0.001f || dist > avoidRange) continue;
            float ahead = Vector2.Dot(-d / dist, toTarget.normalized);        // is it on our way?
            away += d / dist * (1f - dist / avoidRange) * (ahead > 0f ? 1.6f + ahead : 0.6f);
            if (dist < minGap * 1.25f && ahead > 0.4f) retargetT -= dt * 4f;   // boxed in: find another way soon
        }
        Vector2 dir = toTarget.normalized + away * 1.8f;
        float want = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        heading = Mathf.MoveTowardsAngle(heading, want, turnSpeed * dt);
        float turnSlow = Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(heading, want)) / 120f);
        var fwd = new Vector2(Mathf.Cos(heading * Mathf.Deg2Rad), Mathf.Sin(heading * Mathf.Deg2Rad));
        float step = speed * (0.35f + 0.65f * turnSlow) * dt;
        pos = Separate(Clamp(pos + fwd * step));
        travelled += step;

        // eat as it goes
        biteT -= dt;
        if (biteT <= 0f && algae != null) { biteT = 0.1f; algae.Nibble(pos + fwd * 0.18f, eatRadius, eatStrength); }
        // a slime trail
        slimeT += step;
        if (slimeT > 0.1f && slime != null) { slimeT = 0f; Slime.Drop(slime, pos - fwd * 0.25f); }
        Draw((int)(travelled / 0.05f) % 4);
    }

    // hard rule: never overlap another snail - slide back out to minGap if we got too close
    Vector2 Separate(Vector2 p)
    {
        foreach (var o in Active)
        {
            if (o == this || o == null || o.dropping) continue;
            Vector2 d = p - o.pos; float dist = d.magnitude;
            if (dist >= minGap) continue;
            Vector2 n = dist > 0.001f ? d / dist : new Vector2(Mathf.Cos(heading * Mathf.Deg2Rad + 1.57f), Mathf.Sin(heading * Mathf.Deg2Rad + 1.57f));
            p = Clamp(o.pos + n * minGap);
        }
        return p;
    }

    bool Clear(Vector2 p, float gap)
    {
        foreach (var o in Active)
            if (o != this && o != null && Vector2.Distance(p, o.dropping ? new Vector2(o.pos.x, o.dropY) : o.pos) < gap) return false;
        return true;
    }

    Vector2 Wander()
    {
        Vector2 lo = TankSpace.Lo, hi = TankSpace.Hi;           // the whole glass, both halves
        Vector2 t = pos;
        for (int tries = 0; tries < 12; tries++)
        {
            t = new Vector2(Random.Range(lo.x + 0.8f, hi.x - 0.8f), Random.Range(lo.y + 0.8f, hi.y - 0.8f));
            if (Clear(t, minGap * 2f)) break;
        }
        return t;
    }

    static Vector2 Clamp(Vector2 p)
    {
        Vector2 lo = TankSpace.Lo, hi = TankSpace.Hi;
        return new Vector2(Mathf.Clamp(p.x, lo.x + 0.4f, hi.x - 0.4f), Mathf.Clamp(p.y, lo.y + 0.4f, hi.y - 0.4f));
    }

    void Draw(int frame = 0)
    {
        int dir = Mathf.RoundToInt(Mathf.Repeat(heading, 360f) / 45f) % 8;
        if (frame < 0) { if (hide != null && hide.Length == 8) sr.sprite = hide[dir]; }
        else if (crawl != null && crawl.Length == 32) sr.sprite = crawl[dir * 4 + frame];
        transform.position = new Vector3(Px.Snap(pos.x), Px.Snap(pos.y), 0f);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var s in Active)
        {
            if (s == null || s.hideT > 0f) continue;
            if (Vector2.Distance(world, s.pos) < 0.45f)
            {
                s.hideT = 2.2f;                                     // pulls into its shell
                AudioManager.Instance?.PlayBubble();
                return true;
            }
        }
        return false;
    }

    // a glistening dot of slime that fades away
    class Slime : MonoBehaviour
    {
        float age; SpriteRenderer r;
        public static void Drop(Sprite s, Vector2 at)
        {
            var go = new GameObject("Slime");
            go.transform.position = new Vector3(Px.Snap(at.x), Px.Snap(at.y), 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingLayerName = "Default"; sr.sortingOrder = 54;
            go.AddComponent<Slime>().r = sr;
        }
        void Update()
        {
            age += Time.deltaTime;
            var c = r.color; c.a = Mathf.Clamp01(1f - age / 6f); r.color = c;
            if (age > 6f) Destroy(gameObject);
        }
    }
}
