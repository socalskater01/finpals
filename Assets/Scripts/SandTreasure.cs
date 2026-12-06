using System.Collections.Generic;
using UnityEngine;

// SAND TREASURE: every few minutes something glints in the sand. Tap the little mound to dig it
// up for a handful of shells (sometimes a pearl). It sinks back out of sight if you leave it.
public class SandTreasure : MonoBehaviour
{
    [Header("Timing (seconds, while the tank is open)")]
    public Vector2 every = new Vector2(150f, 300f);
    public float firstAfter = 45f;
    public float lasts = 90f;

    [Header("Reward")]
    public Vector2Int shells = new Vector2Int(6, 14);
    [Range(0f, 1f)] public float pearlChance = 0.08f;

    class Spot { public Transform root; public SpriteRenderer mound, glint; public float age, digT = -1f; }
    readonly List<Spot> spots = new List<Spot>();
    static SandTreasure instance;
    float nextT;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public static bool Busy => instance != null && instance.spots.Count > 0;

    void Awake() { instance = this; nextT = firstAfter; }
    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (spots.Count == 0 && !EconomyHub.TankBusy)
        {
            nextT -= dt;
            if (nextT <= 0f && !TankEvents.CanStart) nextT = TankEvents.Retry;     // one special thing at a time
            else if (nextT <= 0f) { TankEvents.Started(); Spawn(); nextT = Random.Range(every.x, every.y); }
        }
        for (int i = spots.Count - 1; i >= 0; i--)
        {
            var s = spots[i];
            s.age += dt;
            if (s.digT >= 0f)
            {
                // dug up: the sand puff plays, then it's gone
                s.digT += dt;
                int f = Mathf.Min(2, (int)(s.digT / 0.09f));
                s.mound.sprite = EconomyHub.Art("puff_" + f);
                s.glint.enabled = false;
                if (s.digT > 0.3f) { Destroy(s.root.gameObject); spots.RemoveAt(i); }
                continue;
            }
            // twinkle: a quick flash every ~1.2 s
            float ph = (s.age * 0.85f) % 1f;
            int frame = ph < 0.08f ? 0 : ph < 0.16f ? 1 : ph < 0.26f ? 2 : ph < 0.34f ? 1 : -1;
            s.glint.enabled = frame >= 0;
            if (frame >= 0) s.glint.sprite = EconomyHub.Art("glint_" + frame);
            float fade = Mathf.Clamp01((lasts - s.age) / 3f) * Mathf.Clamp01(s.age / 0.6f);
            var c = s.mound.color; c.a = fade; s.mound.color = c; s.glint.color = c;
            if (s.age >= lasts) { Destroy(s.root.gameObject); spots.RemoveAt(i); }
        }
    }

    void Spawn()
    {
        var v = EconomyHub.View;
        float x = 0f;
        for (int tries = 0; tries < 16; tries++)
        {
            x = Random.Range(v.xMin + 1.4f, v.xMax - 1.4f);
            if (EconomyHub.FloorFree(x, 0.4f)) break;
        }
        var root = new GameObject("SandTreasure").transform;
        root.SetParent(transform, false);
        root.position = new Vector3(EconomyHub.Snap(x), EconomyHub.Snap(EconomyHub.FloorY - 0.04f), 0);
        var s = new Spot { root = root };
        s.mound = EconomyHub.MakeSprite("Mound", root, "mound", 24);
        s.glint = EconomyHub.MakeSprite("Glint", root, "glint_0", 25);
        s.glint.transform.localPosition = new Vector3(EconomyHub.Snap(Random.Range(-0.12f, 0.12f)), 0.22f, 0);
        spots.Add(s);
    }

    public static bool TryTap(Vector2 world)
    {
        if (instance == null) return false;
        foreach (var s in instance.spots)
        {
            if (s.digT >= 0f) continue;
            var p = (Vector2)s.root.position + Vector2.up * 0.12f;
            if (Mathf.Abs(world.x - p.x) > 0.55f || Mathf.Abs(world.y - p.y) > 0.45f) continue;
            s.digT = 0f;
            Vector2 at = p + Vector2.up * 0.6f;
            if (Random.value < instance.pearlChance)
            {
                Rewards.Pearls(1, at);
                AudioManager.Instance?.PlaySparkle();
                TaskToast.Show("A PEARL WAS BURIED IN THE SAND!", "pearl", 1);
            }
            else
            {
                Rewards.Shells(Random.Range(instance.shells.x, instance.shells.y + 1), at);
                AudioManager.Instance?.PlayCoins();
            }
            DailyTasks.Report("dig");
            return true;
        }
        return false;
    }
}
