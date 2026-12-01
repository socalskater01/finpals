using System.Collections.Generic;
using UnityEngine;

// A drifting jellyfish from a JELLYFISH BLOOM. It pulses its way up through the tank (each
// squeeze of the bell gives it a little push, then it coasts), glowing softly, and drifts out
// through the surface. Tap one for a few shells — it squeezes hard and shoots off upward.
public class Jellyfish : MonoBehaviour
{
    public static readonly List<Jellyfish> Active = new List<Jellyfish>();

    public Sprite[] frames;                    // relaxed, squeezing, squeezed, opening
    public SpriteRenderer glow;
    public int shells = 3;
    public float pulseEvery = 1.3f;

    SpriteRenderer sr;
    float vy, t, sway, seed;
    bool tapped;
    Color tint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    public void Setup(Color c)
    {
        tint = c;
        sr = GetComponent<SpriteRenderer>();
        sr.color = c;
        if (glow != null) glow.color = new Color(c.r, c.g, c.b, 0.55f);
        seed = Random.Range(0f, 10f);
        t = Random.Range(0f, pulseEvery);
        sway = Random.Range(0.15f, 0.3f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        float cycle = pulseEvery * (tapped ? 0.35f : 1f);
        if (t >= cycle) { t -= cycle; vy += tapped ? 2.2f : 0.55f; }       // the squeeze: a push upward
        vy = Mathf.MoveTowards(vy, 0.12f, 0.9f * dt);                      // then it coasts, slowly rising
        var p = transform.position;
        p.y += vy * dt;
        p.x += Mathf.Sin(Time.time * 0.7f + seed) * sway * dt;
        transform.position = p;
        // frame follows the pulse: squeeze fast, open slowly
        float u = t / cycle;
        int f = u < 0.12f ? 1 : u < 0.28f ? 2 : u < 0.55f ? 3 : 0;
        if (frames != null && frames.Length == 4) sr.sprite = frames[f];
        if (glow != null) { var g = glow.color; g.a = (tapped ? 0.9f : 0.45f) + 0.15f * Mathf.Sin(Time.time * 2f + seed); glow.color = g; }
        var cam = Camera.main;
        if (cam != null && p.y > cam.transform.position.y + cam.orthographicSize + 1.2f) Destroy(gameObject);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var j in Active)
        {
            if (j == null || j.tapped) continue;
            var b = j.sr != null ? j.sr.bounds : new Bounds(j.transform.position, Vector3.one);
            if (Mathf.Abs(world.x - b.center.x) <= b.extents.x + 0.2f && Mathf.Abs(world.y - b.center.y) <= b.extents.y + 0.2f)
            {
                j.tapped = true;
                Rewards.Shells(j.shells, (Vector2)j.transform.position + Vector2.up * 0.5f);
                DailyTasks.Report("jelly");
                AudioManager.Instance?.PlayBubble();
                AudioManager.Instance?.PlaySparkle();
                return true;
            }
        }
        return false;
    }
}
