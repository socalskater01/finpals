using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// The MIDNIGHT RAY (2026-12-14): Olive's rare stingray, one of her FRIENDS. A deep-plum ray with
// magenta spots and a glowing teal rim that glides long, smooth laps through the whole (two-screen)
// tank. Its wings ripple in a wave from nose to tail (16 frames, faster when it speeds up), it banks
// round with a real turn (yaw through head-on) instead of a flip, and it leaves glowing trails:
//   - teal light streaming off both wing tips, magenta sparks off the tail tip
//   - a faint teal aura round it (brighter with the tank light off) and twinkles over its back
//   - now and then it swoops low over the sand, then climbs again
//   - tap it: a ring of light, a shower of sparkles and a happy dash
// Art: stingray_art.py (Resources/Critters/stingray_*). Prefab: FINPALS > Build Stingray.
[RequireComponent(typeof(SpriteRenderer))]
public class Stingray : MonoBehaviour, ICritter
{
    public static readonly List<Stingray> Active = new List<Stingray>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    public SpriteRenderer glow;                  // the additive teal glow layer (matching frames)
    public float speed = 0.8f;                   // cruising speed, units / second

    const int SWIM = 16, TURN = 9;
    const float TURN_TIME = 0.75f;
    static Sprite[] swim, turn, swimGlow, turnGlow;
    static Vector2[,] tips;                      // per swim frame: near wing tip, far wing tip, tail tip (units, facing right)

    SpriteRenderer sr;
    Vector2 pos, vel, target;
    float phase, turnT = -1f, retargetT, dashT, bobT, trailAcc, tailAcc;
    bool facingRight = true, turnToRight, dropping;
    ParticleSystem aura, wingTrail, tailTrail, twinkle, burstRing, burstStars, burstDots;

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 4;          // among the fish, like the turtle
        if (glow != null) { glow.sortingLayerName = "Default"; glow.sortingOrder = 3; }
        if (swim == null)
        {
            swim = Load("stingray_swim_", SWIM); turn = Load("stingray_turn_", TURN);
            swimGlow = Load("stingray_glow_swim_", SWIM); turnGlow = Load("stingray_glow_turn_", TURN);
            LoadTips();
        }
        phase = Random.value;
    }

    static Sprite[] Load(string prefix, int n)
    {
        var s = new Sprite[n];
        for (int i = 0; i < n; i++) s[i] = Resources.Load<Sprite>("Critters/" + prefix + i);
        return s;
    }

    static void LoadTips()
    {
        tips = new Vector2[SWIM, 3];
        var ta = Resources.Load<TextAsset>("Critters/stingray_tips");
        if (ta == null) return;
        var nums = Regex.Matches(ta.text, @"-?\d+(\.\d+)?");
        for (int f = 0; f < SWIM; f++)
            for (int k = 0; k < 3; k++)
            {
                int i = (f * 3 + k) * 2;
                if (i + 1 < nums.Count) tips[f, k] = new Vector2(float.Parse(nums[i].Value, System.Globalization.CultureInfo.InvariantCulture),
                                                                 float.Parse(nums[i + 1].Value, System.Globalization.CultureInfo.InvariantCulture));
            }
    }

    public void Place(bool dropIn, int index)
    {
        var lo = TankSpace.Lo; var hi = TankSpace.Hi;
        pos = new Vector2(Random.Range(lo.x + 2f, hi.x - 2f), dropIn ? hi.y + 1.2f : Random.Range(lo.y + 1.5f, hi.y - 1.5f));
        dropping = dropIn;
        target = dropIn ? new Vector2(pos.x + (Random.value < .5f ? -2f : 2f), Mathf.Lerp(lo.y, hi.y, 0.5f)) : Wander();
        facingRight = target.x > pos.x;
        BuildFX();
        Draw();
    }

    // ---- particles -------------------------------------------------------------------------------
    static readonly Color TEAL = new Color(0.35f, 1f, 0.82f), TEAL_SOFT = new Color(0.55f, 1f, 0.95f), MAGENTA = new Color(1f, 0.35f, 0.85f), PINK = new Color(1f, 0.7f, 0.95f);

    void BuildFX()
    {
        if (aura != null) return;
        Vector2 at = transform.position;
        aura = GlowFX.Make("RayAura", transform, at, GlowFX.DOT, "Default", 2, 1.2f, 1.7f, 2.6f, 3.4f,
            new Color(TEAL.r, TEAL.g, TEAL.b, 0.08f), new Color(MAGENTA.r, MAGENTA.g, MAGENTA.b, 0.05f), 4f, 0f, Vector2.zero, 0f, 0f, GlowFX.Swell);
        wingTrail = GlowFX.Make("RayWingTrail", transform, at, GlowFX.DOT, "Default", 5, 0.7f, 1.3f, 0.06f, 0.14f, TEAL, TEAL_SOFT, 0f, 0f, Vector2.zero, 1.2f, 0f, null);
        tailTrail = GlowFX.Make("RayTailTrail", transform, at, GlowFX.DOT, "Default", 5, 0.5f, 1f, 0.05f, 0.12f, MAGENTA, PINK, 0f, 0f, Vector2.zero, 1.2f, 0f, null);
        twinkle = GlowFX.Make("RayTwinkle", transform, at, GlowFX.SPARKLE, "Default", 6, 0.5f, 0.9f, 0.2f, 0.42f, TEAL_SOFT, Color.white, 1.6f, 0.45f, Vector2.zero, 0f, 0f, GlowFX.Twinkle);
        burstRing = GlowFX.Make("RayRing", transform, at, GlowFX.RING, "Default", 6, 0.55f, 0.55f, 3.6f, 3.6f, new Color(TEAL.r, TEAL.g, TEAL.b, 0.85f), new Color(MAGENTA.r, MAGENTA.g, MAGENTA.b, 0.7f), 0f, 0f, Vector2.zero, 0f, 0f, GlowFX.Grow);
        burstStars = GlowFX.Make("RayStars", transform, at, GlowFX.SPARKLE, "Default", 6, 0.7f, 1.2f, 0.25f, 0.55f, TEAL_SOFT, PINK, 0f, 0f, Vector2.zero, 2.2f, 0f, GlowFX.Twinkle);
        burstDots = GlowFX.Make("RayDots", transform, at, GlowFX.DOT, "Default", 6, 0.6f, 1.1f, 0.07f, 0.17f, TEAL, MAGENTA, 0f, 0f, Vector2.zero, 2f, 0f, null);
        if (GameSettings.CalmTank) { var e = twinkle.emission; e.rateOverTime = 0.6f; }
    }

    static void EmitAt(ParticleSystem ps, Vector2 p, Vector2 v)
    {
        if (ps == null) return;
        var ep = new ParticleSystem.EmitParams { position = new Vector3(p.x, p.y, -0.1f), velocity = v, applyShapeToPosition = false };
        ps.Emit(ep, 1);
    }

    // ---- movement --------------------------------------------------------------------------------
    Vector2 Wander()
    {
        var lo = TankSpace.Lo; var hi = TankSpace.Hi;
        bool far = Random.value < 0.7f;          // long laps: usually head for the other end
        float x = far ? (pos.x < (lo.x + hi.x) / 2 ? Random.Range(hi.x - 3.5f, hi.x - 1.6f) : Random.Range(lo.x + 1.6f, lo.x + 3.5f))
                      : Random.Range(lo.x + 1.6f, hi.x - 1.6f);
        float y = Random.value < 0.25f ? lo.y + 1.0f                                    // a swoop low over the sand
                                       : Random.Range(lo.y + 1.6f, hi.y - 1.3f);
        return new Vector2(x, y);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var r in Active)
        {
            if (r == null || r.dropping) continue;
            if (Mathf.Abs(world.x - r.pos.x) < 0.8f && Mathf.Abs(world.y - r.pos.y) < 0.55f) { r.Tapped(); return true; }
        }
        return false;
    }

    void Tapped()
    {
        dashT = 1.1f;
        var dir = new Vector2(facingRight ? 1f : -1f, 0.35f).normalized;
        vel += dir * speed * 1.4f;
        GlowFX.Emit(burstRing, 1, pos, 0f, 0f, 0f);
        GlowFX.Emit(burstStars, 22, pos, 0.4f, 1.2f, 3.2f);
        GlowFX.Emit(burstDots, 26, pos, 0.5f, 0.6f, 2.4f);
        AudioManager.Instance?.PlaySparkle();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (aura == null) BuildFX();
        bobT += dt;
        var lo = TankSpace.Lo; var hi = TankSpace.Hi;

        if (dropping)
        {
            pos = Vector2.MoveTowards(pos, target, 1.3f * dt);
            vel = (target - pos).normalized * 0.6f;
            if ((pos - target).sqrMagnitude < 0.01f) { dropping = false; target = Wander(); }
        }
        else
        {
            retargetT -= dt;
            if (retargetT <= 0f || Vector2.Distance(pos, target) < 0.5f) { retargetT = Random.Range(9f, 16f); target = Wander(); }
            // smooth steering: ease towards a desired velocity, slow down near the target
            var to = target - pos;
            float want = speed * Mathf.Clamp01(to.magnitude / 1.5f + 0.35f) * (turnT >= 0f ? 0.45f : 1f) * (dashT > 0f ? 1.9f : 1f);
            var desired = to.normalized * want;
            desired.y *= 0.6f;                                                   // rays mostly glide level
            vel = Vector2.Lerp(vel, desired, 1f - Mathf.Exp(-0.9f * dt));
            dashT -= dt;
        }
        pos += vel * dt;
        pos.x = Mathf.Clamp(pos.x, lo.x + 0.9f, hi.x - 0.9f);
        pos.y = Mathf.Clamp(pos.y, lo.y + 0.75f, hi.y - 0.6f);

        // turning: a real yaw through head-on
        if (turnT < 0f && !dropping && Mathf.Abs(vel.x) > 0.12f && (vel.x > 0f) != facingRight) { turnT = 0f; turnToRight = vel.x > 0f; }
        float speedFrac = Mathf.Clamp01(vel.magnitude / speed);
        phase = (phase + dt * (0.45f + 0.75f * speedFrac + (dashT > 0f ? 0.6f : 0f))) % 1f;   // the wing wave quickens with speed
        int f = (int)(phase * SWIM) % SWIM;

        if (turnT >= 0f)
        {
            turnT += dt;
            int k = Mathf.Min(TURN - 1, (int)(turnT / TURN_TIME * TURN));
            sr.sprite = turn[k]; if (glow != null) glow.sprite = turnGlow[k];
            sr.flipX = turnToRight;                                             // turn_0 faces right; mirrored when turning to the right
            if (turnT >= TURN_TIME) { turnT = -1f; facingRight = turnToRight; }
        }
        else
        {
            sr.sprite = swim[f]; if (glow != null) glow.sprite = swimGlow[f];
            sr.flipX = !facingRight;
        }
        if (glow != null)
        {
            glow.flipX = sr.flipX;
            var env = TankEnvironment.Instance;
            float night = env != null && !env.LightOn ? 1f : 0.65f;
            glow.color = new Color(1f, 1f, 1f, night * (0.7f + 0.3f * Mathf.Sin(bobT * 2.1f)));
        }
        Trails(dt, f, speedFrac);
        Draw();
    }

    void Trails(float dt, int f, float speedFrac)
    {
        if (tips == null) return;
        float calm = GameSettings.CalmTank ? 0.5f : 1f;
        float sx = facingRight ? 1f : -1f;
        Vector2 at = transform.position;
        Vector2 back = -vel * 0.15f;
        if (turnT < 0f)
        {
            trailAcc += dt * (8f + 22f * speedFrac) * calm;
            while (trailAcc >= 1f)
            {
                trailAcc -= 1f;
                for (int k = 0; k < 2; k++)
                {
                    var tp = tips[f, k]; tp.x *= sx;
                    EmitAt(wingTrail, at + tp, back + Random.insideUnitCircle * 0.05f);
                }
            }
            tailAcc += dt * (5f + 9f * speedFrac) * calm;
            while (tailAcc >= 1f)
            {
                tailAcc -= 1f;
                var tp = tips[f, 2]; tp.x *= sx;
                EmitAt(tailTrail, at + tp, back + Random.insideUnitCircle * 0.08f);
            }
        }
        else
        {
            trailAcc += dt * 14f * calm;
            while (trailAcc >= 1f) { trailAcc -= 1f; EmitAt(wingTrail, at + Random.insideUnitCircle * new Vector2(0.4f, 0.5f), Random.insideUnitCircle * 0.1f); }
        }
    }

    void Draw()
    {
        float bob = Mathf.Sin(bobT * 1.1f) * 0.05f;                           // a slow rise and fall as it glides
        transform.position = new Vector3(Mathf.Round(pos.x * 64f) / 64f, Mathf.Round((pos.y + bob) * 64f) / 64f, 0f);
    }

}
