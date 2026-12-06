using System.Collections.Generic;
using UnityEngine;

// GOLDEN BUBBLES: now and then a stream of golden bubbles rises from the sand. Pop them before
// they reach the surface: each one is a couple of shells, and catching the whole stream pays
// a bonus. Popped on finger DOWN (they drift, a release would often miss).
public class GoldenBubbles : MonoBehaviour
{
    [Header("Timing (seconds, while the tank is open)")]
    public Vector2 every = new Vector2(240f, 480f);
    public float firstAfter = 100f;

    [Header("Stream")]
    public int count = 7;
    public float spacing = 0.55f;
    public float riseSpeed = 0.95f;

    [Header("Reward")]
    public int shellsEach = 2;
    public int perfectBonus = 8;

    class Bubble { public SpriteRenderer sr; public float x0, age, popT = -1f, phase; public bool tapped; }
    readonly List<Bubble> bubbles = new List<Bubble>();
    static GoldenBubbles instance;
    float nextT, emitT;
    int toEmit, popped, streamSize;
    float streamX;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public static bool Busy => instance != null && (instance.toEmit > 0 || instance.bubbles.Count > 0);

    void Awake() { instance = this; nextT = firstAfter; }
    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        float dt = Time.deltaTime;
        var v = EconomyHub.View;
        if (toEmit == 0 && bubbles.Count == 0 && !EconomyHub.TankBusy)
        {
            nextT -= dt;
            if (nextT <= 0f && !TankEvents.CanStart) nextT = TankEvents.Retry;     // one special thing at a time
            else if (nextT <= 0f)
            {
                TankEvents.Started();
                nextT = Random.Range(every.x, every.y);
                toEmit = streamSize = count; popped = 0; emitT = 0f;
                streamX = Random.Range(v.xMin + 2.5f, v.xMax - 2.5f);
            }
        }
        if (toEmit > 0)
        {
            emitT -= dt;
            if (emitT <= 0f) { emitT = spacing; toEmit--; Emit(); }
        }
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            var b = bubbles[i];
            b.age += dt;
            if (b.popT >= 0f)
            {
                b.popT += dt;
                b.sr.sprite = EconomyHub.Art(b.popT < 0.08f ? "gpop_0" : "gpop_1");
                if (b.popT > 0.18f) { Destroy(b.sr.gameObject); bubbles.RemoveAt(i); }
                continue;
            }
            var p = b.sr.transform.position;
            p.y += riseSpeed * dt * (1f + 0.15f * Mathf.Sin(b.age * 3f + b.phase));
            p.x = b.x0 + Mathf.Sin(b.age * 2.2f + b.phase) * 0.18f;
            b.sr.transform.position = new Vector3(EconomyHub.Snap(p.x), p.y, 0);
            if (p.y > v.yMax - 0.5f) { b.popT = 0f; }                       // reached the surface: gone
        }
        if (toEmit == 0 && bubbles.Count == 0 && streamSize > 0)
        {
            if (popped == streamSize && perfectBonus > 0)
            {
                Wallet.AddShells(perfectBonus);
                TaskToast.Show("ALL GOLDEN BUBBLES POPPED!", "shell", perfectBonus);
            }
            streamSize = 0;
        }
    }

    void Emit()
    {
        var sr = EconomyHub.MakeSprite("GoldenBubble", transform, "gbubble", 34);
        sr.transform.position = new Vector3(EconomyHub.Snap(streamX), EconomyHub.FloorY + 0.25f, 0);
        bubbles.Add(new Bubble { sr = sr, x0 = streamX + Random.Range(-0.08f, 0.08f), phase = Random.Range(0f, 6.28f) });
        if (bubbles.Count == 1) AudioManager.Instance?.PlayBubble();
    }

    public static bool TryTap(Vector2 world)
    {
        if (instance == null) return false;
        foreach (var b in instance.bubbles)
        {
            if (b.popT >= 0f) continue;
            if (Vector2.Distance(world, b.sr.transform.position) > 0.42f) continue;
            b.popT = 0f; b.tapped = true;
            instance.popped++;
            Rewards.Shells(instance.shellsEach, (Vector2)b.sr.transform.position + Vector2.up * 0.3f);
            AudioManager.Instance?.PlayBubble();
            DailyTasks.Report("bubble");
            return true;
        }
        return false;
    }
}
