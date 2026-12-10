using System.Collections.Generic;
using UnityEngine;

// OLIVE's little sand friends: the SEA BUNNY (inches along, wiggles its ears) and the AXOLOTL
// (waddles about, blinks, and smiles + hops when you tap it). They drift down when you buy them,
// then potter along the sand at the front of the whole tank, stopping now and then for a rest.
// Art: Resources/OliveItems/<prefix>_walk_N, <prefix>_idle_N (+ _blink, _happy) - olive_items_art.py.
public class SandCritter : MonoBehaviour, ICritter
{
    public static readonly List<SandCritter> Active = new List<SandCritter>();

    public string prefix = "sea_bunny";
    public int walkFrames = 2, idleFrames = 2;
    public float speed = 0.12f, stepLength = 0.06f, idleFps = 2f;
    public float floorY = -4.16f;
    public int order = 24;
    public bool hasBlink, hasHappy;
    public Color[] tints = { Color.white };

    Sprite[] walk, idle;
    Sprite blink, happy;
    SpriteRenderer sr;
    float x, y, goal, travelled, waitT, idleT, hopT = -1f, dropV, blinkT, nextBlink, happyT;
    bool right, dropping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        walk = Load("walk", walkFrames); idle = Load("idle", idleFrames);
        if (hasBlink) blink = Resources.Load<Sprite>("OliveItems/" + prefix + "_blink");
        if (hasHappy) happy = Resources.Load<Sprite>("OliveItems/" + prefix + "_happy");
        nextBlink = Random.Range(2f, 5f);
    }

    Sprite[] Load(string what, int n)
    {
        var a = new Sprite[n];
        for (int i = 0; i < n; i++) a[i] = Resources.Load<Sprite>("OliveItems/" + prefix + "_" + what + "_" + i);
        return a;
    }

    public void Place(bool dropIn, int index)
    {
        var v = EconomyHub.View;
        x = Random.Range(v.xMin + 1f, v.xMax - 1f);
        y = dropIn ? v.yMax + 0.3f : floorY;
        dropping = dropIn;
        goal = x; right = Random.value < 0.5f;
        if (tints != null && tints.Length > 0) sr.color = tints[index % tints.Length];
        sr.sortingLayerName = EconomyHub.Layer; sr.sortingOrder = order;
        waitT = Random.Range(0.5f, 2f);
        Draw(idle[0]);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dropping)
        {
            dropV = Mathf.MoveTowards(dropV, 0.8f, 2f * dt);
            y -= dropV * dt;
            x += Mathf.Sin(Time.time * 2f) * 0.1f * dt;
            if (y <= floorY) { y = floorY; dropping = false; AudioManager.Instance?.PlayBubble(); }
            Draw(idle[0]);
            return;
        }

        float hop = 0f;
        if (hopT >= 0f) { hopT += dt; hop = Mathf.Sin(Mathf.Min(hopT / 0.5f, 1f) * Mathf.PI) * 0.3f; if (hopT >= 0.5f) hopT = -1f; }
        if (happyT > 0f) happyT -= dt;

        Sprite frame;
        if (Mathf.Abs(goal - x) > 0.02f && happyT <= 0f)
        {
            float step = Mathf.Min(speed * dt, Mathf.Abs(goal - x));
            right = goal > x;
            x += Mathf.Sign(goal - x) * step;
            travelled += step;
            frame = walk[(int)(travelled / stepLength) % walk.Length];
            if (Mathf.Abs(goal - x) <= 0.02f) waitT = Random.Range(2f, 6f);
        }
        else
        {
            idleT += dt;
            frame = idle[(int)(idleT * idleFps) % idle.Length];
            if ((waitT -= dt) <= 0f)
            {
                var v = TankSpace.Rect;                                  // anywhere along the floor
                goal = Mathf.Clamp(x + Random.Range(-2.5f, 2.5f), v.xMin + 0.6f, v.xMax - 0.6f);
            }
        }
        if (happyT > 0f && happy != null) frame = happy;
        else if (blink != null)
        {
            if (blinkT > 0f) { blinkT -= dt; frame = blink; }
            else if ((nextBlink -= dt) <= 0f) { blinkT = 0.14f; nextBlink = Random.Range(2.5f, 6f); }
        }
        Draw(frame, hop);
    }

    void Draw(Sprite s, float hop = 0f)
    {
        if (s != null) sr.sprite = s;
        sr.flipX = !right;
        transform.position = new Vector3(EconomyHub.Snap(x), EconomyHub.Snap(y + hop), 0f);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var c in Active)
            if (c != null && !c.dropping && EconomyHub.Hit(c.sr, world, 0.25f))
            {
                c.hopT = 0f; c.happyT = 1.2f;
                AudioManager.Instance?.PlayBubble();
                return true;
            }
        return false;
    }
}
