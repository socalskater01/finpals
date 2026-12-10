using System.Collections.Generic;
using UnityEngine;

// Effects for the LEGENDARY wild guests (EpicGuests.cs): a tiny particle system (embers, stars,
// feathers, light rings, shooting stars) drawn with pixel sprites, a tank-wide light WASH that tints
// the whole aquarium, and a "the fish all come to look" crowd helper. One updater for all of it.
public class GuestFX : MonoBehaviour
{
    class P
    {
        public SpriteRenderer sr; public Vector2 pos, vel; public float life, age, gravity, drag, s0, s1, a0, spin;
        public Color col; public bool grow;
    }

    static GuestFX inst;
    readonly List<P> live = new List<P>();
    readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    SpriteRenderer wash;
    Color washTarget = Color.clear, washNow = Color.clear;
    float washFlash; Color flashCol;
    static Material add, normal;
    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; add = null; normal = null; sprites.Clear(); }

    static GuestFX I
    {
        get
        {
            if (inst == null) inst = new GameObject("GuestFX").AddComponent<GuestFX>();
            return inst;
        }
    }

    public static Material Additive
    {
        get
        {
            if (add == null)
            {
                var chest = Resources.Load<GameObject>("CareItems/SatchelChest");
                var gl = chest != null ? chest.transform.Find("Glow") : null;
                if (gl != null) add = gl.GetComponent<SpriteRenderer>().sharedMaterial;
            }
            return add;
        }
    }

    public static Sprite S(string name)
    {
        if (!sprites.TryGetValue(name, out var s) || s == null) { s = Resources.Load<Sprite>("Guests/" + name); sprites[name] = s; }
        return s;
    }

    // ---------------------------------------------------------------- particles
    public static void Spawn(string sprite, Vector2 pos, Vector2 vel, float life, Color col, bool additive = true,
                             float gravity = 0f, float drag = 0f, float scale = 1f, float endScale = -1f, int order = 30, float spin = 0f)
    {
        var fx = I;
        var sp = S(sprite);
        if (sp == null) return;
        SpriteRenderer sr = fx.pool.Count > 0 ? fx.pool.Pop() : null;
        if (sr == null)
        {
            var go = new GameObject("fx");
            go.transform.SetParent(fx.transform, false);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Default";
        }
        sr.gameObject.SetActive(true);
        sr.sprite = sp;
        sr.sharedMaterial = additive && Additive != null ? Additive : Normal(sr);
        sr.sortingOrder = order;
        sr.color = col;
        sr.transform.rotation = Quaternion.identity;
        fx.live.Add(new P { sr = sr, pos = pos, vel = vel, life = life, gravity = gravity, drag = drag, s0 = scale, s1 = endScale < 0 ? scale : endScale, a0 = col.a, col = col, spin = spin });
        sr.transform.localScale = Vector3.one * scale;
        sr.transform.position = pos;
    }

    static Material Normal(SpriteRenderer sr)
    {
        if (normal == null) normal = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default"));
        return normal;
    }

    // a ring of light that grows out from a point: from / to are radii in world units (the art is 1.5 across)
    public static void Ring(Vector2 at, Color col, float from = 0.3f, float to = 4f, float life = 1.6f, int order = 29)
    {
        col.a *= 0.55f;                                          // soft: bright colours + bloom would go pure white
        Spawn("fx_ring", at, Vector2.zero, life, col, true, 0, 0, from / 1.5f, to / 1.5f, order);
    }

    // a burst of n sprites flying outward
    public static void Burst(string sprite, Vector2 at, int n, float speed, float life, System.Func<int, Color> col, float gravity = 0f, bool additive = true, float scale = 1f, int order = 31)
    {
        for (int i = 0; i < n; i++)
        {
            float a = (i + Random.value * 0.6f) / n * Mathf.PI * 2f;
            var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * Random.Range(0.55f, 1.1f);
            Spawn(sprite, at, v, life * Random.Range(0.7f, 1.15f), col(i), additive, gravity, 1.4f, scale, scale * 0.6f, order, additive ? 0f : Random.Range(-200f, 200f));
        }
    }

    // a shooting star streaking down across the top of the tank
    public static void ShootingStar()
    {
        var v = TankSpace.View;
        bool left = Random.value < 0.5f;
        var from = new Vector2(left ? Random.Range(v.xMin, v.center.x) : Random.Range(v.center.x, v.xMax), v.yMax - Random.Range(0.2f, 1.6f));
        var vel = new Vector2(left ? 1f : -1f, -0.42f).normalized * Random.Range(7f, 10f);
        Spawn("fx_streak", from, vel, 0.9f, new Color(1, 1, 1, 1), true, 0, 0, 1.4f, 1.0f, 28);
        // the streak points along its flight
        var p = I.live[I.live.Count - 1];
        p.sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg);
    }

    // ---------------------------------------------------------------- the light wash over the whole tank
    // Hold: call every frame while a guest wants the tank tinted. Flash: a quick bright pulse.
    public static void Hold(Color c) { var fx = I; if (c.a > fx.washTarget.a) fx.washTarget = c; }
    public static void Flash(Color c) { var fx = I; fx.flashCol = c; fx.washFlash = 1f; }

    // ---------------------------------------------------------------- the fish come to look
    public static void Crowd(Vector2 at, float radius = 2.2f)
    {
        foreach (var f in FishController.All)
        {
            if (f == null || !f.isActiveAndEnabled || f.State == null) continue;
            if (f.IsFeeding || f.IsSleepy || f.IsCourting || f.IsScattering || f.OnPath) continue;
            var off = Random.insideUnitCircle.normalized * Random.Range(radius * 0.8f, radius * 1.3f);
            var p = at + off;
            p.x = Mathf.Clamp(p.x, TankSpace.Left + 0.8f, TankSpace.Right - 0.8f);
            p.y = Mathf.Clamp(p.y, TankSpace.Bottom + 1.2f, TankSpace.Top - 0.9f);
            f.ApproachPoint(p);
        }
    }

    // happy hearts popping off a few fish
    public static void Cheer(int n)
    {
        var all = FishController.All;
        for (int i = 0; i < n && all.Count > 0; i++)
        {
            var f = all[Random.Range(0, all.Count)];
            if (f != null && f.isActiveAndEnabled) Heart.Spawn((Vector2)f.transform.position + Vector2.up * 0.4f, 0.6f);
        }
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var p = live[i];
            p.age += dt;
            if (p.age >= p.life || p.sr == null)
            {
                if (p.sr != null) { p.sr.gameObject.SetActive(false); pool.Push(p.sr); }
                live.RemoveAt(i);
                continue;
            }
            float t = p.age / p.life;
            p.vel.y -= p.gravity * dt;
            p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
            p.pos += p.vel * dt;
            p.sr.transform.position = new Vector3(Px.Snap(p.pos.x), Px.Snap(p.pos.y), 0f);
            p.sr.transform.localScale = Vector3.one * Mathf.Lerp(p.s0, p.s1, t);
            if (p.spin != 0f) p.sr.transform.Rotate(0, 0, p.spin * dt);
            var c = p.col; c.a = p.a0 * (t < 0.15f ? t / 0.15f : 1f - Mathf.Pow((t - 0.15f) / 0.85f, 1.6f));
            p.sr.color = c;
        }

        // the wash: eases toward what's being held this frame, plus any flash
        if (wash == null)
        {
            var go = new GameObject("TankWash");
            go.transform.SetParent(transform, false);
            wash = go.AddComponent<SpriteRenderer>();
            var tex = Texture2D.whiteTexture;
            wash.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            wash.sortingLayerName = "Default"; wash.sortingOrder = 60;
            wash.sharedMaterial = Normal(wash);                  // a plain see-through tint: additive + bloom blows the tank out
        }
        washNow = Color.Lerp(washNow, washTarget, 1f - Mathf.Exp(-dt * 2.5f));
        washTarget = Color.clear;
        washFlash = Mathf.Max(0f, washFlash - dt * 1.6f);
        var r = TankSpace.Rect;
        wash.transform.position = new Vector3(r.center.x, r.center.y, 0f);
        wash.transform.localScale = new Vector3(r.width + 2f, r.height + 2f, 1f);
        float fa = washFlash * flashCol.a;
        var wc = fa > washNow.a ? flashCol : washNow;              // the brighter of the steady tint and the flash
        wc.a = Mathf.Max(washNow.a, fa);
        wash.color = wc;
        wash.enabled = wc.a > 0.002f;
    }
}
