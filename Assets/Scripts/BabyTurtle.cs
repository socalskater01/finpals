using System.Collections.Generic;
using UnityEngine;

// The BABY SEA TURTLE (a pet you buy, one per tank). It paddles slow, easy laps around the tank,
// gliding between strokes, and it GROWS UP: after `growDays` days it's a bigger young turtle.
// Tap it and it does a happy hop + BARREL ROLL (you see its scuted top shell, then its belly plates)
// and blows bubbles (and tells you how old it is). Now and then it rolls on its own while gliding.
// Changing direction plays a real turn (head-on in the middle) instead of a flip, and it trails a
// BUBBLE WAKE: a puff off the flippers on every stroke, a fine trickle behind it while it moves and
// a spiral while it rolls.
// Saved: pf_turtle_born (UTC seconds of the day you got it). Art: turtle3d_art.py (turtle_*, wake_bubble_*).
[RequireComponent(typeof(SpriteRenderer))]
public class BabyTurtle : MonoBehaviour, ICritter
{
    public static readonly List<BabyTurtle> Active = new List<BabyTurtle>();

    public float speed = 0.5f;                     // world units / second while paddling
    public float growDays = 5f;
    public float strokeEvery = 1.6f;               // seconds between strokes (it glides in between)

    const string K_BORN = "pf_turtle_born";
    const int SWIM = 6, ROLL = 16, TURN = 7;
    const float ROLL_FRAME = 0.06f, TURN_FRAME = 0.07f;

    class Set { public Sprite[] swim, roll, turn; }
    SpriteRenderer sr;
    Set baby, young;
    Vector2 pos, target, vel;
    float strokeT, strokeAnim = -1f, hopT = -1f, bobT, retargetT, bubbleT;
    float rollT = -1f, nextRollT, turnT = -1f, trickleT;
    bool facingRight = true, dropping, turnToRight;

    // ---- bubble wake (a small pool of world-space sprites)
    struct Bub { public Transform t; public SpriteRenderer r; public Vector2 p, v; public float age, life, wob, sz; }
    static Sprite[] wakeSprites;
    readonly List<Bub> bubs = new List<Bub>();
    Transform wakeRoot;
    static bool toldAgeThisSession;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); toldAgeThisSession = false; }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 4;   // among the fish, behind the nearest ones
        baby = LoadSet("turtle_baby_"); young = LoadSet("turtle_young_");
        if (wakeSprites == null)
        {
            wakeSprites = new Sprite[3];
            for (int i = 0; i < 3; i++) wakeSprites[i] = Resources.Load<Sprite>("Critters/wake_bubble_" + i);
        }
        nextRollT = Random.Range(14f, 26f);
    }

    static Set LoadSet(string prefix) => new Set { swim = Load(prefix + "f", SWIM), roll = Load(prefix + "roll", ROLL), turn = Load(prefix + "turn", TURN) };

    static Sprite[] Load(string prefix, int n)
    {
        var s = new Sprite[n];
        for (int i = 0; i < n; i++) s[i] = Resources.Load<Sprite>("Critters/" + prefix + i);
        return s;
    }

    void OnDestroy() { if (wakeRoot != null) Destroy(wakeRoot.gameObject); }

    public void Place(bool dropIn, int index)
    {
        if (!PlayerPrefs.HasKey(K_BORN)) { EconomyHub.SetLong(K_BORN, EconomyHub.NowUtc); PlayerPrefs.Save(); }
        Bounds(out var lo, out var hi);
        pos = new Vector2(Random.Range(lo.x + 2f, hi.x - 2f), dropIn ? hi.y + 0.8f : Random.Range(lo.y + 2f, hi.y - 1.5f));
        dropping = dropIn;
        target = dropIn ? new Vector2(pos.x, Mathf.Lerp(lo.y, hi.y, 0.55f)) : Wander();
        facingRight = Random.value < 0.5f;
        Draw(-1);
    }

    public static float AgeDays => Mathf.Max(0f, (EconomyHub.NowUtc - EconomyHub.GetLong(K_BORN, EconomyHub.NowUtc)) / 86400f);
    public bool Grown => AgeDays >= growDays;

    static void Bounds(out Vector2 lo, out Vector2 hi)
    {
        var cam = Camera.main;
        lo = cam.ViewportToWorldPoint(Vector3.zero); hi = cam.ViewportToWorldPoint(Vector3.one);
    }

    Vector2 Wander()
    {
        Bounds(out var lo, out var hi);
        // long, mostly level laps: pick the far side more often than not
        float x = Random.value < 0.7f ? (pos.x < (lo.x + hi.x) / 2 ? Random.Range(hi.x - 3.5f, hi.x - 1.4f) : Random.Range(lo.x + 1.4f, lo.x + 3.5f))
                                      : Random.Range(lo.x + 1.4f, hi.x - 1.4f);
        float y = Mathf.Clamp(pos.y + Random.Range(-1.4f, 1.4f), lo.y + 1.6f, hi.y - 1.4f);
        return new Vector2(x, y);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bobT += dt;
        if (dropping)
        {
            pos = Vector2.MoveTowards(pos, target, 1.4f * dt);
            if ((pos - target).sqrMagnitude < 0.0004f) { dropping = false; AudioManager.Instance?.PlayBubble(); target = Wander(); }
            Draw(-1);
            UpdateWake(dt);
            return;
        }

        retargetT -= dt;
        if (retargetT <= 0f || Vector2.Distance(pos, target) < 0.3f) { retargetT = Random.Range(10f, 18f); target = Wander(); }

        // a stroke gives it a push; between strokes it glides and slows down
        strokeT -= dt;
        var to = target - pos;
        if (strokeT <= 0f && to.magnitude > 0.3f)
        {
            strokeT = strokeEvery * Random.Range(0.85f, 1.2f);
            strokeAnim = 0f;
            vel += to.normalized * speed * 0.9f;
            if (rollT < 0f && turnT < 0f) StrokePuff();
        }
        vel = Vector2.ClampMagnitude(vel, speed * 1.2f);
        vel *= Mathf.Exp(-0.9f * dt);
        pos += vel * dt;
        // changing direction: a real turn (yaw through head-on), not a mirror flip
        if (turnT < 0f && rollT < 0f && Mathf.Abs(vel.x) > 0.08f && (vel.x > 0f) != facingRight)
        { turnT = 0f; turnToRight = vel.x > 0f; }

        // now and then a barrel roll while it glides along
        nextRollT -= dt;
        if (nextRollT <= 0f && rollT < 0f && turnT < 0f && strokeAnim < 0f && vel.magnitude > speed * 0.3f)
        { rollT = 0f; nextRollT = Random.Range(18f, 40f); }

        var set = Grown ? young : baby;
        Sprite spr = null;
        if (turnT >= 0f)
        {
            turnT += dt;
            int k = (int)(turnT / TURN_FRAME);
            if (k >= TURN) { turnT = -1f; facingRight = turnToRight; }
            else { spr = set.turn[k]; sr.flipX = turnToRight; }       // turn_0 faces right: mirrored when turning to the right
        }
        else if (rollT >= 0f)
        {
            rollT += dt;
            int k = (int)(rollT / ROLL_FRAME);
            if (k >= ROLL) rollT = -1f;
            else
            {
                spr = set.roll[k]; sr.flipX = !facingRight;
                trickleT -= dt;
                if (trickleT <= 0f) { trickleT = 0.05f; RollBubble(k); }
            }
        }
        int frame = -1;                                              // the glide pose (flippers swept back)
        if (strokeAnim >= 0f)
        {
            strokeAnim += dt;
            int k = (int)(strokeAnim / 0.11f);
            if (k >= SWIM) strokeAnim = -1f; else frame = k;          // up, down and back: one full stroke
        }
        if (hopT >= 0f)
        {
            hopT += dt;
            bubbleT -= dt;
            if (bubbleT <= 0f && hopT < 0.8f) { bubbleT = 0.18f; Bubble(); }
            if (hopT > 0.9f) hopT = -1f;
        }
        // a fine trickle of bubbles behind it while it's moving
        if (rollT < 0f)
        {
            trickleT -= dt * Mathf.Clamp01(vel.magnitude / speed);
            if (trickleT <= 0f) { trickleT = Random.Range(0.08f, 0.16f); Trickle(); }
        }
        Draw(frame, spr);
        UpdateWake(dt);
    }

    void Draw(int frame, Sprite over = null)
    {
        var set = Grown ? young : baby;
        if (over != null) sr.sprite = over;
        else
        {
            var s = frame < 0 ? set.roll[0] : set.swim[frame];      // roll_0 = level, flippers tucked back
            if (s != null) sr.sprite = s;
            sr.flipX = !facingRight;
        }
        float bob = Mathf.Sin(bobT * 1.3f) * 0.05f + (hopT >= 0f ? Mathf.Sin(Mathf.Clamp01(hopT / 0.6f) * Mathf.PI) * 0.3f : 0f);
        transform.position = new Vector3(Px.Snap(pos.x), Px.Snap(pos.y + bob), 0f);
    }

    void Bubble()
    {
        Vector2 at = (Vector2)transform.position + new Vector2(facingRight ? 0.45f : -0.45f, 0.1f);
        // reuse a decoration's bubble puff when one is handy; otherwise just the sound
        foreach (var deco in Decoration.All) { if (deco != null) { deco.SpawnBubble(at, 0.5f, 0.9f); return; } }
    }

    // ------------------------------------------------------------------ bubble wake
    float Dir => facingRight ? 1f : -1f;
    float HalfLen => sr.sprite != null ? sr.sprite.bounds.extents.x * 0.62f : 0.6f;

    void StrokePuff()
    {
        // flippers push water back: a little burst from each flipper tip, thrown backward
        Vector2 c = transform.position;
        int n = Random.Range(4, 7);
        for (int i = 0; i < n; i++)
        {
            var at = c + new Vector2(Dir * HalfLen * Random.Range(0.1f, 0.45f), Random.Range(-0.3f, 0.12f));
            var v = new Vector2(-Dir * Random.Range(0.35f, 0.8f), Random.Range(-0.05f, 0.25f));
            Spawn(at, v, Random.Range(0, 3), Random.Range(1.1f, 1.9f));
        }
    }

    void Trickle()
    {
        Vector2 c = transform.position;
        var at = c + new Vector2(-Dir * HalfLen * Random.Range(0.85f, 1.05f), Random.Range(-0.08f, 0.08f));
        Spawn(at, new Vector2(-vel.x * 0.25f, Random.Range(0f, 0.1f)), Random.value < 0.7f ? 0 : 1, Random.Range(1.2f, 2.2f));
    }

    void RollBubble(int k)
    {
        // a spiral: bubbles shed round the shell as it turns over
        Vector2 c = transform.position;
        float a = k / (float)ROLL * Mathf.PI * 2f;
        var at = c + new Vector2(Random.Range(-HalfLen, HalfLen) * 0.6f, Mathf.Cos(a) * 0.35f);
        Spawn(at, new Vector2(-Dir * 0.3f + Random.Range(-0.1f, 0.1f), Mathf.Sin(a) * 0.3f + 0.15f), Random.Range(0, 3), Random.Range(1.2f, 2f));
    }

    void Spawn(Vector2 at, Vector2 v, int size, float life)
    {
        if (wakeSprites == null || wakeSprites[0] == null) return;
        if (wakeRoot == null)
        {
            wakeRoot = new GameObject("TurtleWake").transform;
            wakeRoot.SetParent(transform.parent, false);
        }
        Bub b;
        int free = -1;
        for (int i = 0; i < bubs.Count; i++) if (!bubs[i].r.enabled) { free = i; break; }
        if (free < 0)
        {
            if (bubs.Count >= 48) return;
            var go = new GameObject("bub");
            go.transform.SetParent(wakeRoot, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingLayerName = sr.sortingLayerName; r.sortingOrder = sr.sortingOrder - 1;
            b = new Bub { t = go.transform, r = r };
            bubs.Add(b); free = bubs.Count - 1;
        }
        b = bubs[free];
        b.p = at; b.v = v; b.age = 0f; b.life = life; b.wob = Random.Range(0f, 6.28f); b.sz = size;
        b.r.sprite = wakeSprites[size]; b.r.enabled = true; b.r.color = Color.white;
        bubs[free] = b;
    }

    void UpdateWake(float dt)
    {
        float drag = Mathf.Exp(-2.2f * dt);
        for (int i = 0; i < bubs.Count; i++)
        {
            var b = bubs[i];
            if (!b.r.enabled) continue;
            b.age += dt;
            if (b.age >= b.life) { b.r.enabled = false; bubs[i] = b; continue; }
            b.v.x *= drag;
            b.v.y = Mathf.Lerp(b.v.y, 0.55f + 0.2f * b.sz, 1f - Mathf.Exp(-1.6f * dt));   // buoyancy
            b.p += b.v * dt;
            float t = b.age / b.life;
            // the biggest ones break up into smaller as they rise
            int s = Mathf.Clamp((int)b.sz - (t > 0.6f ? 1 : 0), 0, 2);
            if (b.r.sprite != wakeSprites[s]) b.r.sprite = wakeSprites[s];
            float wob = Mathf.Sin(b.age * 7f + b.wob) * 0.04f * (1f + b.sz);
            b.t.position = new Vector3(Px.Snap(b.p.x + wob), Px.Snap(b.p.y), 0f);
            b.r.color = new Color(1f, 1f, 1f, t > 0.7f ? 1f - (t - 0.7f) / 0.3f : 1f);
            bubs[i] = b;
        }
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var t in Active)
        {
            if (t == null || t.dropping || t.hopT >= 0f) continue;
            var b = t.sr.bounds;
            b.Expand(0.25f);
            if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) continue;
            t.hopT = 0f; t.bubbleT = 0f;
            if (t.turnT < 0f && t.rollT < 0f) t.rollT = 0f;          // a happy barrel roll
            AudioManager.Instance?.PlayBubble();
            if (!toldAgeThisSession)
            {
                toldAgeThisSession = true;
                int days = Mathf.FloorToInt(AgeDays);
                string msg = t.Grown ? "YOUR TURTLE IS ALL GROWN UP!" :
                    days < 1 ? "YOUR BABY TURTLE IS SETTLING IN" : "YOUR BABY TURTLE IS " + days + (days == 1 ? " DAY OLD" : " DAYS OLD");
                TaskToast.Show(msg);
            }
            return true;
        }
        return false;
    }
}
