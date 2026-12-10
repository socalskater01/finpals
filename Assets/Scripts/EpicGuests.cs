using System.Collections.Generic;
using UnityEngine;

// The LEGENDARY wild guests (WildGuests.GUESTS, legendary = true). Each drives its GuestActor's
// movement and adds its own show on top, using GuestFX for particles, light rings and the tank-wide
// light wash. When one arrives the fish all crowd round to look, and hearts pop off them.
public abstract class EpicGuest : MonoBehaviour
{
    protected GuestActor a;
    protected float crowdFor, crowdT, cheerT;

    public virtual void Build(GuestActor actor) { a = actor; }
    public virtual void Entered() { crowdFor = 7f; heading = (a.target - a.pos).normalized; }       // head straight into view
    public virtual float HomeY() => Random.Range(-0.8f, 2.4f);
    public virtual float ExitMargin => 0.5f;
    public abstract void Tick(float dt);
    public virtual void Tap() { crowdFor = Mathf.Max(crowdFor, 4f); GuestFX.Cheer(4); }
    public virtual void Placed(bool flip) { }

    protected Vector2 Pos => a.pos;

    // every legendary: the fish crowd round for a while after it arrives, and keep cheering
    protected void Audience(float dt)
    {
        if (a.leaving) return;
        if (crowdFor > 0f)
        {
            crowdFor -= dt;
            crowdT -= dt;
            if (crowdT <= 0f) { crowdT = 0.9f; GuestFX.Crowd(a.pos, 2.4f); }
        }
        cheerT -= dt;
        if (cheerT <= 0f) { cheerT = Random.Range(1.2f, 2.4f); GuestFX.Cheer(1); }
    }

    protected SpriteRenderer Layer(string name, Sprite s, int order, bool additive)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerName = "Default"; r.sortingOrder = order; r.sprite = s;
        if (additive && GuestFX.Additive != null) r.sharedMaterial = GuestFX.Additive;
        return r;
    }

    // swim toward a.target with a limited turn rate (heading-based), picking new waypoints as it goes
    protected Vector2 heading = Vector2.right;
    protected void Steer(float dt, float speed, float turn, float wiggle, float wiggleFreq)
    {
        Vector2 to = a.target - a.pos;
        if (!a.leaving && to.magnitude < 0.9f) { a.target = Waypoint(); to = a.target - a.pos; }
        float want = Mathf.Atan2(to.y, to.x), have = Mathf.Atan2(heading.y, heading.x);
        float d = Mathf.DeltaAngle(have * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        have += Mathf.Clamp(d, -turn * dt, turn * dt);
        heading = new Vector2(Mathf.Cos(have), Mathf.Sin(have));
        var side = new Vector2(-heading.y, heading.x);
        a.pos += (heading * speed + side * Mathf.Sin(a.t * wiggleFreq) * wiggle) * dt;
        if (Mathf.Abs(heading.x) > 0.15f) a.dir = Mathf.Sign(heading.x);
    }

    // legendaries put on their show where you're looking: waypoints stay inside the view
    protected virtual Vector2 Waypoint()
    {
        var v = TankSpace.View;
        float lo = Mathf.Max(TankSpace.Left, v.xMin) + 1.8f, hi = Mathf.Min(TankSpace.Right, v.xMax) - 1.8f;
        float x = Mathf.Clamp(a.pos.x + Random.Range(3f, 7f) * (Random.value < 0.5f ? -1 : 1), lo, hi);
        if (Mathf.Abs(x - a.pos.x) < 2f) x = a.pos.x < (lo + hi) * 0.5f ? hi : lo;
        return new Vector2(x, HomeY());
    }
}

// ============================================================================ PRISM SERPENT
// A long sea dragon: a head with a rainbow mane and a ribbon of body segments that follow the exact path
// the head swam, each tinted a hue that slides along the body - a rainbow flowing down it. It leaves a
// trail of rainbow sparkles and washes the tank in slowly shifting colour. Tap: a PRISM BURST.
public class SerpentGuest : EpicGuest
{
    const int SEGS = 15;
    const float GAP = 0.27f;
    readonly List<Vector2> trail = new List<Vector2>();
    SpriteRenderer[] segs; SpriteRenderer tail;
    Sprite[] segArt, tailArt;
    float sparkT, burst = -1f, tailT;
    int tailFrame;

    public override float ExitMargin => SEGS * GAP + 1.2f;
    public override float HomeY() => Random.Range(-1.6f, 2.6f);

    public override void Build(GuestActor actor)
    {
        base.Build(actor);
        a.sr.sortingOrder = 8 + SEGS;
        segArt = new[] { GuestFX.S("serpent_seg_0"), GuestFX.S("serpent_seg_1") };
        tailArt = new Sprite[4];
        for (int i = 0; i < 4; i++) tailArt[i] = GuestFX.S("serpent_tail_" + i);
        segs = new SpriteRenderer[SEGS];
        for (int i = 0; i < SEGS; i++) segs[i] = Layer("Seg" + i, segArt[i % 2], 7 + SEGS - i, false);
        tail = Layer("Tail", tailArt[0], 6, false);
    }

    public override void Entered()
    {
        base.Entered();
        trail.Clear();
        for (int i = 0; i < 80; i++) trail.Add(a.pos - heading * (i * 0.1f));   // a straight body behind it to start
        GuestFX.Flash(new Color(1f, 0.7f, 1f, 0.15f));
    }

    public override void Tick(float dt)
    {
        a.t += dt;
        float sp = burst >= 0f ? 2.6f : a.leaving ? 2.2f : 1.5f;
        Steer(dt, sp, 1.5f, 0.9f, 3.2f);
        a.pos.y = Mathf.Clamp(a.pos.y, TankSpace.Bottom + 1.0f, TankSpace.Top - 0.7f);
        a.Animate(dt, a.guest.fps);
        if (trail.Count == 0 || (a.pos - trail[0]).sqrMagnitude > 0.003f) trail.Insert(0, a.pos);
        if (trail.Count > 400) trail.RemoveAt(trail.Count - 1);

        // rainbow sparkles shed along the body
        sparkT -= dt;
        if (sparkT <= 0f)
        {
            sparkT = 0.04f;
            int i = Random.Range(0, SEGS);
            var p = segs[i].transform.position;
            GuestFX.Spawn("fx_star", (Vector2)p + Random.insideUnitCircle * 0.2f, new Vector2(0, Random.Range(0.1f, 0.4f)), Random.Range(0.6f, 1.1f),
                Color.HSVToRGB(Mathf.Repeat(a.t * 0.25f + i * 0.06f, 1f), 0.5f, 1f), true, 0, 0, Random.Range(0.5f, 0.9f), 0.2f, 32);
        }
        if (burst >= 0f) { burst += dt; if (burst > 1.4f) burst = -1f; }

        // the whole tank shimmers through the rainbow while it's here
        if (!a.leaving) GuestFX.Hold(Color.HSVToRGB(Mathf.Repeat(a.t * 0.06f, 1f), 0.6f, 1f) * new Color(1, 1, 1, 0.07f));
        Audience(dt);
        tailT += dt * 6f; if (tailT >= 1f) { tailT -= 1f; tailFrame = (tailFrame + 1) % 4; }
    }

    public override void Placed(bool flip)
    {
        // lay the segments along the head's path, one every GAP of distance travelled
        int n = 0; float want = GAP, run = 0f;
        Vector2 prev = a.pos, ahead = a.pos;
        for (int i = 0; i < trail.Count && n <= SEGS; i++)
        {
            Vector2 cur = trail[i];
            float d = Vector2.Distance(prev, cur);
            while (d > 0f && run + d >= want && n <= SEGS)
            {
                Vector2 p = Vector2.Lerp(prev, cur, (want - run) / d);
                bool f = ahead.x < p.x - 0.01f;                     // the bit in front is to the left: face left
                PlaceSeg(n < SEGS ? segs[n] : tail, p, f, n);
                ahead = p; n++; want += GAP;
            }
            run += d; prev = cur;
        }
        tail.sprite = tailArt[tailFrame];
    }

    void PlaceSeg(SpriteRenderer r, Vector2 p, bool flip, int i)
    {
        r.transform.position = new Vector3(Px.Snap(p.x), Px.Snap(p.y), 0f);
        r.flipX = flip;
        var c = Color.HSVToRGB(Mathf.Repeat(a.t * 0.35f - i * 0.065f, 1f), burst >= 0f ? 0.25f : 0.55f, 1f);
        r.color = c;
    }

    public override void Tap()
    {
        base.Tap();
        burst = 0f;
        var at = a.pos;
        for (int k = 0; k < 4; k++)
            GuestFX.Ring(at, Color.HSVToRGB(k * 0.22f, 0.7f, 1f), 0.2f + k * 0.12f, 2.0f + k * 0.6f, 1.1f + k * 0.2f);
        GuestFX.Burst("fx_star", at, 36, 3.4f, 1.3f, i => Color.HSVToRGB(i / 36f, 0.55f, 1f));
        GuestFX.Flash(new Color(1f, 0.8f, 1f, 0.2f));
    }
}

// ============================================================================ STARWHALE
// A huge whale made of night sky drifting slowly through the back of the tank. Stars twinkle inside it
// (a constellation, too), stardust snows down off it and shooting stars streak across the tank. Every
// little while it SINGS: rings of light roll out of it and the tank glows blue. Tap: it sings at once,
// with a shower of stars.
public class StarwhaleGuest : EpicGuest
{
    SpriteRenderer stars, glow;
    Sprite[] starArt;
    float twinkleT, dustT, shootT = 2f, songT = 5f, songAnim = -1f;
    int songRings;

    public override float HomeY() => Random.Range(-0.2f, TankSpace.Top - 2.2f);
    public override float ExitMargin => 2.5f;

    public override void Build(GuestActor actor)
    {
        base.Build(actor);
        a.sr.sortingOrder = 1;                                  // far back: the fish swim in front of it
        a.sr.color = new Color(1f, 1f, 1f, 0.92f);
        starArt = new[] { GuestFX.S("starwhale_stars_0"), GuestFX.S("starwhale_stars_1") };
        stars = Layer("Stars", starArt[0], 2, true);
        glow = Layer("Glow", GuestFX.S("starwhale_glow"), 0, true);
    }

    public override void Entered() { base.Entered(); GuestFX.Flash(new Color(0.5f, 0.6f, 1f, 0.16f)); }

    public override void Tick(float dt)
    {
        a.t += dt;
        Steer(dt, a.leaving ? 1.0f : 0.5f, 0.35f, 0.12f, 0.6f);
        a.pos.y = Mathf.Clamp(a.pos.y, TankSpace.Bottom + 2.2f, TankSpace.Top - 1.6f);
        a.Animate(dt, a.guest.fps);

        // twinkle
        twinkleT += dt;
        stars.sprite = starArt[((int)(twinkleT / 0.7f)) % 2];
        stars.color = new Color(1, 1, 1, 0.75f + Mathf.Sin(a.t * 3f) * 0.25f);
        glow.color = new Color(1, 1, 1, 0.55f + Mathf.Sin(a.t * 0.9f) * 0.15f + (songAnim >= 0f ? 0.3f : 0f));

        // stardust snowing off it
        dustT -= dt;
        if (dustT <= 0f)
        {
            dustT = 0.07f;
            var b = a.sr.bounds;
            var p = new Vector2(Random.Range(b.min.x + 0.4f, b.max.x - 0.4f), Random.Range(b.min.y + 0.3f, b.center.y));
            GuestFX.Spawn("fx_star", p, new Vector2(Random.Range(-0.1f, 0.1f), -Random.Range(0.25f, 0.6f)), Random.Range(1.5f, 2.6f),
                Random.value < 0.5f ? new Color(0.8f, 0.85f, 1f, 0.9f) : new Color(1f, 0.95f, 0.75f, 0.9f), true, 0, 0, Random.Range(0.35f, 0.7f), 0.15f, 26);
        }
        // shooting stars
        shootT -= dt;
        if (shootT <= 0f && !a.leaving) { shootT = Random.Range(1.6f, 4f); GuestFX.ShootingStar(); }

        // the song
        songT -= dt;
        if (songT <= 0f && !a.leaving) Sing();
        if (songAnim >= 0f)
        {
            songAnim += dt;
            if (songRings < 3 && songAnim > songRings * 0.45f)
            {
                GuestFX.Ring(Mouth(), new Color(0.6f, 0.75f, 1f, 0.9f - songRings * 0.2f), 0.6f, 4.5f + songRings * 1.2f, 2.6f, 27);
                songRings++;
            }
            if (songAnim > 3f) songAnim = -1f;
        }

        // the tank goes starlit
        if (!a.leaving) GuestFX.Hold(new Color(0.35f, 0.45f, 1f, songAnim >= 0f ? 0.12f : 0.06f));
        Audience(dt);
    }

    Vector2 Mouth() => a.pos + new Vector2(a.dir * a.sr.bounds.extents.x * 0.75f, -0.1f);

    void Sing()
    {
        songT = Random.Range(8f, 12f);
        songAnim = 0f; songRings = 0;
        crowdFor = Mathf.Max(crowdFor, 3f);
        GuestFX.Flash(new Color(0.5f, 0.6f, 1f, 0.15f));
        AudioManager.Instance?.PlaySparkle();
        for (int i = 0; i < 2; i++) GuestFX.ShootingStar();
    }

    public override void Placed(bool flip)
    {
        stars.flipX = flip; glow.flipX = flip;
    }

    public override void Tap()
    {
        base.Tap();
        Sing();
        var b = a.sr.bounds;
        for (int i = 0; i < 40; i++)
        {
            var p = new Vector2(Random.Range(b.min.x, b.max.x), b.max.y + Random.Range(0f, 0.6f));
            GuestFX.Spawn("fx_star", p, new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.6f, 1.6f)), Random.Range(1.4f, 2.4f),
                Color.HSVToRGB(Random.Range(0.55f, 0.72f), Random.Range(0.1f, 0.5f), 1f), true, 0.9f, 0.2f, Random.Range(0.6f, 1.1f), 0.2f, 33);
        }
    }
}

// ============================================================================ SUNFIRE PHOENIX KOI
// A golden koi wreathed in flickering fire, embers streaming off it and a warm glow lighting up the
// water round it. Every so often it RISES: it sweeps up in a big loop and bursts into fireworks of
// embers and golden feathers. Tap: fireworks now.
public class PhoenixGuest : EpicGuest
{
    SpriteRenderer flames, glow;
    Sprite[] flameArt;
    float flameT, emberT, riseT = 6f, rise = -1f, flicker;
    int flameFrame;
    bool popped;

    public override float HomeY() => Random.Range(-1.4f, 2.2f);

    public override void Build(GuestActor actor)
    {
        base.Build(actor);
        a.sr.sortingOrder = 9;
        flameArt = new Sprite[4];
        for (int i = 0; i < 4; i++) flameArt[i] = GuestFX.S("koi_flames_" + i);
        flames = Layer("Flames", flameArt[0], 10, true);
        glow = Layer("Glow", GuestFX.S("koi_glow"), 7, true);
    }

    public override void Entered() { base.Entered(); GuestFX.Flash(new Color(1f, 0.65f, 0.25f, 0.18f)); }

    public override void Tick(float dt)
    {
        a.t += dt;
        if (rise >= 0f) Rise(dt);
        else
        {
            Steer(dt, a.leaving ? 2.2f : 1.25f, 1.6f, 0.35f, 2.4f);
            a.pos.y = Mathf.Clamp(a.pos.y, TankSpace.Bottom + 1.1f, TankSpace.Top - 1.2f);
        }
        a.Animate(dt, a.guest.fps);

        flameT += dt * 12f;
        if (flameT >= 1f) { flameT -= 1f; flameFrame = (flameFrame + Random.Range(1, 3)) % 4; }
        flames.sprite = flameArt[flameFrame];
        flicker = Mathf.Lerp(flicker, Random.Range(0.75f, 1f), 0.3f);
        flames.color = new Color(1, 1, 1, flicker);
        glow.color = new Color(1, 1, 1, 0.55f + flicker * 0.3f);

        // embers streaming off it, mostly from the burning tail
        emberT -= dt;
        while (emberT <= 0f)
        {
            emberT += 0.025f;
            var b = a.sr.bounds;
            float u = Random.value < 0.6f ? Random.Range(0f, 0.35f) : Random.Range(0.3f, 1f);
            float x = a.dir > 0 ? Mathf.Lerp(b.min.x, b.max.x, u) : Mathf.Lerp(b.max.x, b.min.x, u);
            var p = new Vector2(x, Random.Range(b.min.y + 0.1f, b.max.y));
            GuestFX.Spawn("fx_ember", p, new Vector2(-a.dir * Random.Range(0.1f, 0.6f), Random.Range(0.5f, 1.3f)), Random.Range(0.8f, 1.6f),
                Color.Lerp(new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.45f, 0.15f, 1f), Random.value), true, -0.2f, 0.4f, 1f, 0.4f, 31);
        }

        riseT -= dt;
        if (riseT <= 0f && rise < 0f && !a.leaving) { rise = 0f; popped = false; }

        if (!a.leaving) GuestFX.Hold(new Color(1f, 0.6f, 0.25f, 0.06f));
        Audience(dt);
    }

    // a big sweeping loop up through the water, then fireworks at the top
    void Rise(float dt)
    {
        rise += dt;
        const float T = 2.2f;
        float ang = rise / T * Mathf.PI * 2f;
        a.pos += new Vector2(Mathf.Cos(ang) * a.dir, Mathf.Sin(ang)) * (Mathf.PI * 2f * 0.9f / T * dt);
        a.pos.y = Mathf.Clamp(a.pos.y, TankSpace.Bottom + 1.1f, TankSpace.Top - 0.8f);
        if (!popped && rise > T * 0.25f) { popped = true; Fireworks(a.pos + Vector2.up * 0.3f); }
        if (rise > T) { rise = -1f; riseT = Random.Range(9f, 13f); }
    }

    void Fireworks(Vector2 at)
    {
        GuestFX.Burst("fx_ember", at, 48, 4.2f, 1.4f, i => Color.Lerp(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.35f, 0.1f), (i % 4) / 3f), 1.2f, true, 1.2f);
        GuestFX.Burst("fx_feather", at, 12, 2.2f, 2.6f, i => Color.white, 0.8f, false, 1f, 32);
        GuestFX.Burst("fx_star", at, 14, 2.6f, 1.1f, i => new Color(1f, 0.9f, 0.6f), 0f, true, 0.8f);
        GuestFX.Ring(at, new Color(1f, 0.7f, 0.25f, 1f), 0.3f, 2.6f, 1.0f);
        GuestFX.Ring(at, new Color(1f, 0.4f, 0.15f, 0.8f), 0.2f, 3.8f, 1.4f);
        GuestFX.Flash(new Color(1f, 0.7f, 0.3f, 0.2f));
        AudioManager.Instance?.PlaySparkle();
        crowdFor = Mathf.Max(crowdFor, 3f);
        GuestFX.Cheer(5);
    }

    public override void Placed(bool flip) { flames.flipX = flip; glow.flipX = flip; }

    public override void Tap()
    {
        base.Tap();
        Fireworks(a.pos);
    }
}
