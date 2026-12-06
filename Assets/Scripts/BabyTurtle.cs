using System.Collections.Generic;
using UnityEngine;

// The BABY SEA TURTLE (a pet you buy, one per tank). It paddles slow, easy laps around the tank,
// gliding between strokes, and it GROWS UP: after `growDays` days it's a bigger young turtle.
// Tap it and it does a happy little hop and blows a few bubbles (and tells you how old it is).
// Saved: pf_turtle_born (UTC seconds of the day you got it). Art: critter_art.py (turtle_*).
[RequireComponent(typeof(SpriteRenderer))]
public class BabyTurtle : MonoBehaviour, ICritter
{
    public static readonly List<BabyTurtle> Active = new List<BabyTurtle>();

    public float speed = 0.5f;                     // world units / second while paddling
    public float growDays = 5f;
    public float strokeEvery = 1.6f;               // seconds between strokes (it glides in between)

    const string K_BORN = "pf_turtle_born";
    SpriteRenderer sr;
    Sprite[] baby, young;
    Vector2 pos, target, vel;
    float strokeT, strokeAnim = -1f, hopT = -1f, bobT, retargetT, bubbleT;
    bool facingRight = true, dropping;
    static bool toldAgeThisSession;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); toldAgeThisSession = false; }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 4;   // among the fish, behind the nearest ones
        baby = Load("turtle_baby_f"); young = Load("turtle_young_f");
    }

    static Sprite[] Load(string prefix)
    {
        var s = new Sprite[4];
        for (int i = 0; i < 4; i++) s[i] = Resources.Load<Sprite>("Critters/" + prefix + i);
        return s;
    }

    public void Place(bool dropIn, int index)
    {
        if (!PlayerPrefs.HasKey(K_BORN)) { EconomyHub.SetLong(K_BORN, EconomyHub.NowUtc); PlayerPrefs.Save(); }
        Bounds(out var lo, out var hi);
        pos = new Vector2(Random.Range(lo.x + 2f, hi.x - 2f), dropIn ? hi.y + 0.8f : Random.Range(lo.y + 2f, hi.y - 1.5f));
        dropping = dropIn;
        target = dropIn ? new Vector2(pos.x, Mathf.Lerp(lo.y, hi.y, 0.55f)) : Wander();
        facingRight = Random.value < 0.5f;
        Draw(0);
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
            Draw(1);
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
        }
        vel = Vector2.ClampMagnitude(vel, speed * 1.2f);
        vel *= Mathf.Exp(-0.9f * dt);
        pos += vel * dt;
        if (Mathf.Abs(vel.x) > 0.06f) facingRight = vel.x > 0f;

        int frame = 1;                                               // the glide pose
        if (strokeAnim >= 0f)
        {
            strokeAnim += dt;
            int k = (int)(strokeAnim / 0.14f);
            if (k >= 4) strokeAnim = -1f; else frame = (k + 2) % 4;  // a full sweep of the flippers
        }
        if (hopT >= 0f)
        {
            hopT += dt;
            bubbleT -= dt;
            if (bubbleT <= 0f && hopT < 0.8f) { bubbleT = 0.18f; Bubble(); }
            if (hopT > 0.9f) hopT = -1f;
        }
        Draw(frame);
    }

    void Draw(int frame)
    {
        var set = Grown ? young : baby;
        if (set[frame] != null) sr.sprite = set[frame];
        sr.flipX = !facingRight;
        float bob = Mathf.Sin(bobT * 1.3f) * 0.05f + (hopT >= 0f ? Mathf.Sin(Mathf.Clamp01(hopT / 0.6f) * Mathf.PI) * 0.3f : 0f);
        transform.position = new Vector3(Mathf.Round(pos.x * 32f) / 32f, Mathf.Round((pos.y + bob) * 32f) / 32f, 0f);
    }

    void Bubble()
    {
        Vector2 at = (Vector2)transform.position + new Vector2(facingRight ? 0.45f : -0.45f, 0.1f);
        // reuse a decoration's bubble puff when one is handy; otherwise just the sound
        foreach (var deco in Decoration.All) { if (deco != null) { deco.SpawnBubble(at, 0.5f, 0.9f); return; } }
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
