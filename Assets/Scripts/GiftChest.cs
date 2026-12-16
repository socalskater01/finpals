using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A golden gift chest in the tank. It sinks in from the surface and lands on the sand, then
// waits: a warm pool of glowing light breathes round it, golden motes drift up, twinkles pop off it and it
// hops now and then so you notice it. Tap it: it wiggles, the lid bursts open (4 frames) in a flash and a
// shockwave ring, a fountain of light pours up and coins / pearls fly out — or a rare fish climbs out —
// then it fades away. The light is all glowing particles (GlowFX, 2026-12-14); the old pixel glow,
// light fan and pixel sparkles on the prefab are switched off.
public class GiftChest : MonoBehaviour
{
    public static readonly List<GiftChest> Active = new List<GiftChest>();

    public SpriteRenderer body, glow, beam;
    public Sprite[] frames;                    // closed, ajar, lifting, open
    public ParticleSystem twinkles;
    public Sprite[] coinFrames;
    public Sprite pearlSprite;
    public float floorY = -3.72f;               // where it rests (centre of the sprite)

    enum S { Falling, Waiting, Opening, Done }
    S s = S.Falling;
    Vector2 pos;
    float vy, hopT, homeX;
    bool opened;
    ParticleSystem fxHalo, fxMotes, fxTwinkle, fxFlash, fxRing, fxStars, fxDots, fxFountain;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Start()
    {
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        homeX = Random.Range(lo.x + 2f, hi.x - 2f);
        pos = new Vector2(homeX, hi.y + 1f);
        body.sprite = frames[0];
        if (beam != null) beam.color = new Color(1, 1, 1, 0);
        if (glow != null) glow.color = new Color(1, 1, 1, 0);
        BuildFX();
        Draw();
    }

    void BuildFX()
    {
        if (glow != null) glow.enabled = false;            // the pixel-art glow and light fan are replaced by particles
        if (beam != null) beam.enabled = false;
        if (twinkles != null) { twinkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var tr = twinkles.GetComponent<ParticleSystemRenderer>(); if (tr != null) tr.enabled = false; }
        string layer = body.sortingLayerName; int o = body.sortingOrder;
        Vector2 at = transform.position;
        Color gold = GlowFX.GOLD, cream = GlowFX.CREAM;
        fxHalo = GlowFX.Make("GlowHalo", transform, at + new Vector2(0f, -0.05f), GlowFX.DOT, layer, o - 1, 1.2f, 1.6f, 2.0f, 2.6f,
            new Color(gold.r, gold.g, gold.b, 0.3f), new Color(cream.r, cream.g, cream.b, 0.2f), 0f, 0f, Vector2.zero, 0f, 0f, GlowFX.Swell);
        fxMotes = GlowFX.Make("GlowMotes", transform, at, GlowFX.DOT, layer, o + 2, 1.2f, 2.0f, 0.07f, 0.15f, gold, cream, 0f, 0.55f, new Vector2(0.1f, 0.45f), 0f, 0f, null);
        fxTwinkle = GlowFX.Make("GlowTwinkles", transform, at + new Vector2(0f, 0.1f), GlowFX.SPARKLE, layer, o + 3, 0.5f, 0.9f, 0.25f, 0.5f, cream, Color.white, 0f, 0.5f, Vector2.zero, 0f, 0f, GlowFX.Twinkle);
        fxFlash = GlowFX.Make("GlowFlash", transform, at, GlowFX.DOT, layer, o + 4, 0.45f, 0.45f, 4.5f, 4.5f, new Color(1f, 0.95f, 0.8f, 0.85f), new Color(1f, 0.95f, 0.8f, 0.85f), 0f, 0f, Vector2.zero, 0f, 0f, GlowFX.Grow);
        fxRing = GlowFX.Make("GlowRing", transform, at, GlowFX.RING, layer, o + 4, 0.55f, 0.55f, 4f, 4f, new Color(1f, 0.9f, 0.55f, 0.85f), new Color(1f, 0.9f, 0.55f, 0.85f), 0f, 0f, Vector2.zero, 0f, 0f, GlowFX.Grow);
        fxStars = GlowFX.Make("GlowStars", transform, at, GlowFX.SPARKLE, layer, o + 3, 0.8f, 1.3f, 0.28f, 0.6f, gold, Color.white, 0f, 0f, Vector2.zero, 2.2f, 0.15f, GlowFX.Twinkle);
        fxDots = GlowFX.Make("GlowDots", transform, at, GlowFX.DOT, layer, o + 3, 0.7f, 1.2f, 0.08f, 0.2f, gold, cream, 0f, 0f, Vector2.zero, 2f, -0.1f, null);
        // a fountain of light pouring up out of the open lid (instead of the old pixel fan)
        fxFountain = GlowFX.Make("GlowFountain", transform, at + new Vector2(0f, 0.35f), GlowFX.DOT, layer, o + 2, 0.7f, 1.1f, 0.08f, 0.2f, gold, cream, 0f, 0.3f, new Vector2(0.35f, 2.2f), 0f, 0f, null);
    }

    static void Rate(ParticleSystem ps, float r) { if (ps == null) return; var e = ps.emission; e.rateOverTime = r; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (s == S.Falling)
        {
            vy = Mathf.Min(vy + 2.5f * dt, 1.6f);
            pos.y -= vy * dt;
            pos.x = homeX + Mathf.Sin(Time.time * 2.5f) * 0.08f * Mathf.Clamp01(pos.y - floorY);
            if (pos.y <= floorY)
            {
                pos = new Vector2(homeX, floorY);
                s = S.Waiting;
                bool calm = GameSettings.CalmTank;
                Rate(fxHalo, 6f); Rate(fxMotes, calm ? 5f : 10f); Rate(fxTwinkle, calm ? 1.5f : 3f);
                Bubbles(6);
                AudioManager.Instance?.PlayBubble();
            }
            Draw();
        }
        else if (s == S.Waiting)
        {
            hopT += dt;
            float hop = hopT % 3f < 0.3f ? Mathf.Round(Mathf.Sin((hopT % 3f) / 0.3f * Mathf.PI) * 3f) / 32f : 0f;   // "tap me!"
            transform.position = new Vector3(Snap(pos.x), Snap(pos.y + hop), 0f);
        }
    }

    void Draw() => transform.position = new Vector3(Snap(pos.x), Snap(pos.y), 0f);
    static float Snap(float v) => Px.Snap(v);

    public static bool TryTap(Vector2 world)
    {
        foreach (var c in Active)
        {
            if (c == null || c.s != S.Waiting || c.opened) continue;
            var b = c.body.bounds;
            if (Mathf.Abs(world.x - b.center.x) <= b.extents.x + 0.25f && Mathf.Abs(world.y - b.center.y) <= b.extents.y + 0.35f)
            {
                c.StartCoroutine(c.OpenRoutine());
                return true;
            }
        }
        return false;
    }

    IEnumerator OpenRoutine()
    {
        opened = true; s = S.Opening;
        // wiggle with excitement
        for (int i = 0; i < 8; i++)
        {
            transform.position = new Vector3(Snap(pos.x) + (i % 2 == 0 ? 1f : -1f) / 32f, Snap(pos.y), 0f);
            yield return new WaitForSeconds(0.05f);
        }
        Draw();
        AudioManager.Instance?.PlayGift();
        for (int f = 1; f < frames.Length; f++) { body.sprite = frames[f]; yield return new WaitForSeconds(0.07f); }
        var reward = GiftManager.Instance != null ? GiftManager.Instance.Open() : new GiftManager.Reward { kind = GiftManager.Kind.Shells, amount = 40 };
        DailyTasks.Report("gift");
        // the burst of light
        Vector2 lid = (Vector2)transform.position + new Vector2(0f, 0.3f);
        GlowFX.Emit(fxFlash, 1, lid, 0f, 0f, 0f);
        GlowFX.Emit(fxRing, 1, lid, 0f, 0f, 0f);
        GlowFX.Emit(fxStars, 26, lid, 0.2f, 1.6f, 4.2f, new Vector2(0f, 1.2f));
        GlowFX.Emit(fxDots, 30, lid, 0.25f, 0.8f, 3.2f, new Vector2(0f, 0.8f));
        Rate(fxFountain, 45f); Rate(fxHalo, 10f); Rate(fxMotes, 18f);
        float t = 0f;
        StartCoroutine(Items(reward));
        while (t < 0.35f) { t += Time.deltaTime; yield return null; }
        Vector2 top = (Vector2)transform.position + new Vector2(0f, 0.4f);
        if (reward.kind == GiftManager.Kind.RareFish && GiftManager.Instance != null)
        {
            GiftManager.Instance.SpawnRare(reward.species, top);
            AudioManager.Instance?.PlayFryBorn();              // the chime
            AudioManager.Instance?.PlaySparkle();
        }
        yield return new WaitForSeconds(0.9f);
        Rate(fxFountain, 0f);
        yield return new WaitForSeconds(0.7f);
        GlowFX.Release(gameObject);                    // the glow lets go and fades out on its own
        // fade away
        t = 0f;
        var srs = GetComponentsInChildren<SpriteRenderer>();
        while (t < 0.8f)
        {
            t += Time.deltaTime;
            foreach (var r in srs) { var c = r.color; c.a = Mathf.Min(c.a, 1f - t / 0.8f); r.color = c; }
            yield return null;
        }
        s = S.Done;
        Destroy(gameObject, 1.5f);                     // let the last sparkles finish
        foreach (var r in srs) r.enabled = false;
    }

    // coins or pearls arcing out of the chest (the wallet is credited with the popup)
    IEnumerator Items(GiftManager.Reward r)
    {
        Vector2 from = (Vector2)transform.position + new Vector2(0f, 0.3f);
        if (r.kind == GiftManager.Kind.Shells) { Rewards.Shells(r.amount, from + Vector2.up * 0.7f); AudioManager.Instance?.PlayCoins(); }
        else if (r.kind == GiftManager.Kind.Pearls) Rewards.Pearls(r.amount, from + Vector2.up * 0.7f);
        if (r.kind == GiftManager.Kind.RareFish) yield break;
        int n = r.kind == GiftManager.Kind.Pearls ? 3 + r.amount * 2 : 10;
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Loot");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Foreground"; sr.sortingOrder = 30;
            var loot = go.AddComponent<Loot>();
            loot.frames = r.kind == GiftManager.Kind.Pearls ? new[] { pearlSprite } : coinFrames;
            go.transform.position = from;
            loot.vel = new Vector2(Random.Range(-1.4f, 1.4f), Random.Range(2.2f, 3.4f));
            yield return new WaitForSeconds(0.05f);
        }
    }

    void Bubbles(int n)
    {
        var b = Resources.Load<Sprite>("bubble");
        if (b == null) return;
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Bubble");
            go.transform.position = transform.position + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.2f, 0.2f), 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = b; sr.sortingLayerName = "Plants"; sr.sortingOrder = 35;
            go.AddComponent<Bubble>();
        }
    }

    // a coin / pearl flying out: arcs up, tumbles (spins), fades
    class Loot : MonoBehaviour
    {
        public Sprite[] frames; public Vector2 vel;
        SpriteRenderer sr; float age;
        void Start() { sr = GetComponent<SpriteRenderer>(); }
        void Update()
        {
            age += Time.deltaTime;
            vel.y -= 4.5f * Time.deltaTime;
            vel.x *= 1f - 0.8f * Time.deltaTime;
            transform.position += (Vector3)(vel * Time.deltaTime);
            if (frames != null && frames.Length > 0) sr.sprite = frames[(int)(age * 12f) % frames.Length];
            if (age > 0.7f) { var c = sr.color; c.a = 1f - (age - 0.7f) / 0.5f; sr.color = c; }
            if (age > 1.2f) Destroy(gameObject);
        }
    }
}
