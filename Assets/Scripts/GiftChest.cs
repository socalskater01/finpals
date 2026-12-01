using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A golden gift chest in the tank. It sinks in from the surface and lands on the sand, then
// waits: a warm glow breathes under it, light glints across the gold, sparkles pop off it and it
// hops now and then so you notice it. Tap it: it wiggles, the lid bursts open (4 frames), a fan
// of light shines out and coins / pearls fly out — or a rare fish climbs out — then it fades away.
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
    float vy, hopT, twinkleT, homeX;
    bool opened;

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
        Draw();
    }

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
                Bubbles(6);
                AudioManager.Instance?.PlayBubble();
            }
            Draw();
        }
        else if (s == S.Waiting)
        {
            if (glow != null) glow.color = new Color(1, 1, 1, 0.5f + 0.35f * Mathf.Sin(Time.time * 2f));
            twinkleT -= dt;
            if (twinkleT <= 0f && twinkles != null) { twinkleT = Random.Range(0.2f, 0.6f); twinkles.Emit(1); }
            hopT += dt;
            float hop = hopT % 3f < 0.3f ? Mathf.Round(Mathf.Sin((hopT % 3f) / 0.3f * Mathf.PI) * 3f) / 32f : 0f;   // "tap me!"
            transform.position = new Vector3(Snap(pos.x), Snap(pos.y + hop), 0f);
        }
    }

    void Draw() => transform.position = new Vector3(Snap(pos.x), Snap(pos.y), 0f);
    static float Snap(float v) => Mathf.Round(v * 32f) / 32f;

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
        if (twinkles != null) twinkles.Emit(18);
        // the burst of light
        float t = 0f;
        StartCoroutine(Items(reward));
        while (t < 0.35f) { t += Time.deltaTime; if (beam != null) beam.color = new Color(1, 1, 1, Mathf.Clamp01(t / 0.25f)); yield return null; }
        Vector2 top = (Vector2)transform.position + new Vector2(0f, 0.4f);
        if (reward.kind == GiftManager.Kind.RareFish && GiftManager.Instance != null)
        {
            GiftManager.Instance.SpawnRare(reward.species, top);
            AudioManager.Instance?.PlayFryBorn();              // the chime
            AudioManager.Instance?.PlaySparkle();
        }
        yield return new WaitForSeconds(1.6f);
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
