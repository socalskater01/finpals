using System.Collections.Generic;
using UnityEngine;

// The TREASURE CHEST: the EXPLORER'S SATCHEL in the tank. Everyone gets one (Decoration.freeGift):
// it's set down on a clear patch of sand on the reef side the first time the tank loads, and moves
// like any other decoration (hold it, or the DECOR list).
//   - it fills up as the satchel does (a few coins -> a heap -> overflowing, see Satchel.ChestFill)
//   - with new finds waiting the lid sits ajar with light leaking out and glints
//   - tap it: the lid flies open in a burst of sparkles and the satchel opens; it shuts when you close it
// Built by FINPALS > Build Satchel (SatchelBuilder); art from satchel_art.py.
public class TreasureChest : MonoBehaviour
{
    public SpriteRenderer body, glow;
    public Sprite shut, mid;
    public Sprite[] open = new Sprite[3];
    public Sprite[] sparks;
    public Color sparkColor = new Color(1f, 0.9f, 0.55f, 1f);

    static readonly List<TreasureChest> all = new List<TreasureChest>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { all.Clear(); }

    static readonly float[] GLINT_X = { -0.28f, 0f, 0.28f };     // the gold bands and the lock
    Decoration deco;
    bool isOpen;
    float openT, glintT = 2f, glowA;
    readonly List<(Transform tr, SpriteRenderer sr, Vector2 v, float age, float life)> live = new List<(Transform, SpriteRenderer, Vector2, float, float)>();

    void OnEnable() { all.Add(this); SatchelUI.Closed += Shut; }
    void OnDisable() { all.Remove(this); SatchelUI.Closed -= Shut; }
    void Awake() { deco = GetComponent<Decoration>(); }

    float Scale => deco != null ? deco.RowScale : 1f;
    int Order => (deco != null ? deco.SortBase : 20) + 8;
    bool Busy => deco != null && (deco.Carried || deco.Sinking);

    public static bool TryTap(Vector2 world)
    {
        if (DiveScreen.AnyOpen) return false;
        foreach (var c in all)
            if (c != null && !c.Busy && c.deco != null && c.deco.Contains(world)) { c.Open(); return true; }
        return false;
    }

    void Open()
    {
        if (isOpen) return;
        isOpen = true; openT = 0f;
        AudioManager.Instance?.PlaySparkle();
        for (int i = 0; i < 14; i++) Spark(new Vector2(Random.Range(-0.4f, 0.4f), 0.05f), new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.5f, 1.2f)), Random.Range(0.6f, 1.1f));
    }

    void Shut() { isOpen = false; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (isOpen)
        {
            openT += dt;
            body.sprite = openT < 0.08f ? mid : open[Mathf.Clamp(Satchel.ChestFill, 0, 2)];
            if (openT >= 0.35f && openT - dt < 0.35f) SatchelUI.Open();
            glowA = Mathf.MoveTowards(glowA, 0.95f, dt * 4f);
        }
        else
        {
            bool waiting = Satchel.AnyNew;
            body.sprite = waiting ? mid : shut;
            float target = waiting ? 0.35f + 0.15f * Mathf.Sin(Time.time * 2.4f) : 0f;
            glowA = Mathf.MoveTowards(glowA, target, dt * 2f);
            if (!Busy && !GameSettings.CalmTank && (glintT -= dt) <= 0f)
            {
                glintT = waiting ? Random.Range(0.4f, 0.9f) : Random.Range(3f, 6f);
                Vector2 at = waiting ? new Vector2(Random.Range(-0.35f, 0.35f), 0.02f) : new Vector2(GLINT_X[Random.Range(0, 3)], Random.Range(-0.15f, 0.05f));
                Spark(at, waiting ? new Vector2(Random.Range(-0.1f, 0.1f), 0.35f) : Vector2.zero, waiting ? 0.9f : 0.5f);
            }
        }
        if (glow != null) { var c = glow.color; c.a = glowA; glow.color = c; glow.enabled = glowA > 0.01f; }

        for (int i = live.Count - 1; i >= 0; i--)
        {
            var s = live[i];
            s.age += dt;
            if (s.tr == null || s.age >= s.life) { if (s.tr != null) Destroy(s.tr.gameObject); live.RemoveAt(i); continue; }
            s.tr.position += (Vector3)(s.v * dt);
            float k = s.age / s.life;
            var col = sparkColor; col.a = sparkColor.a * (k < 0.2f ? k / 0.2f : 1f - (k - 0.2f) / 0.8f);
            s.sr.color = col;
            s.sr.sprite = sparks[(int)(s.age * 6f) % sparks.Length];
            live[i] = s;
        }
    }

    void Spark(Vector2 local, Vector2 vel, float life)
    {
        if (sparks == null || sparks.Length == 0) return;
        var go = new GameObject("Glint");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sparks[0];
        if (glow != null) sr.sharedMaterial = glow.sharedMaterial;
        sr.sortingLayerID = body.sortingLayerID; sr.sortingOrder = Order;
        sr.color = new Color(1, 1, 1, 0);
        go.transform.position = transform.TransformPoint(local * Scale);
        go.transform.localScale = Vector3.one * Scale;
        live.Add((go.transform, sr, vel * Scale, 0f, life));
    }

    void OnDestroy() { foreach (var s in live) if (s.tr != null) Destroy(s.tr.gameObject); live.Clear(); }
}

