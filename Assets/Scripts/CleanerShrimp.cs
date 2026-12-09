using System.Collections.Generic;
using UnityEngine;

// The CLEANER SHRIMP from OLIVE: part of the clean-up crew with the snail. It trots along the
// sand at the front of the tank, stopping to pick at the sand, and tidies away any food left
// lying on the bottom (so leftovers don't sit there). Tap it and it hops. Up to 3.
// Art: Resources/Care/shrimp_walk_0..3, shrimp_pick_0..1 (facing right, pivot at the feet).
public class CleanerShrimp : MonoBehaviour, ICritter
{
    public static readonly List<CleanerShrimp> Active = new List<CleanerShrimp>();

    public float speed = 0.28f;
    public float floorY = -4.14f;
    public float stepLength = 0.05f;
    public Color[] tints = { Color.white, new Color(1f, 0.85f, 0.8f), new Color(0.9f, 0.95f, 1f) };

    Sprite[] walk, pick;
    SpriteRenderer sr;
    float x, y, goal, travelled, pickT, waitT, hopT = -1f, dropV;
    bool right, dropping;
    FoodPellet chasing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        walk = new Sprite[4]; pick = new Sprite[2];
        for (int i = 0; i < 4; i++) walk[i] = Resources.Load<Sprite>("Care/shrimp_walk_" + i);
        for (int i = 0; i < 2; i++) pick[i] = Resources.Load<Sprite>("Care/shrimp_pick_" + i);
    }

    public void Place(bool dropIn, int index)
    {
        var v = EconomyHub.View;
        x = Random.Range(v.xMin + 1f, v.xMax - 1f);
        y = dropIn ? v.yMax + 0.3f : floorY;
        dropping = dropIn;
        goal = x;
        right = Random.value < 0.5f;
        if (tints != null && tints.Length > 0) sr.color = tints[index % tints.Length];
        if (MerchantVisits.Instance != null && MerchantVisits.Instance.crabMaterial != null) sr.sharedMaterial = MerchantVisits.Instance.crabMaterial;
        sr.sortingLayerName = EconomyHub.Layer; sr.sortingOrder = 24;
        waitT = Random.Range(0.5f, 2f);
        Draw(walk[0]);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dropping)
        {
            dropV = Mathf.MoveTowards(dropV, 0.9f, 2f * dt);           // drifts down through the water
            y -= dropV * dt;
            x += Mathf.Sin(Time.time * 2f) * 0.1f * dt;
            if (y <= floorY) { y = floorY; dropping = false; AudioManager.Instance?.PlayBubble(); }
            Draw(walk[0]);
            return;
        }

        // leftover food lying on the sand: go and tidy it
        if (chasing == null || !chasing.Landed || !FoodPellet.All.Contains(chasing))
        {
            chasing = null;
            float best = 4f;
            foreach (var f in FoodPellet.All)
                if (f != null && f.Landed && f.transform.position.y < floorY + 0.6f && Mathf.Abs(f.transform.position.x - x) < best && !Claimed(f))
                { best = Mathf.Abs(f.transform.position.x - x); chasing = f; }
            if (chasing != null) { goal = chasing.transform.position.x; waitT = 0f; pickT = 0f; }
        }

        Sprite frame;
        float hop = 0f;
        if (hopT >= 0f) { hopT += dt; hop = Mathf.Sin(Mathf.Min(hopT / 0.45f, 1f) * Mathf.PI) * 0.35f; if (hopT >= 0.45f) hopT = -1f; }

        if (pickT > 0f)
        {
            pickT -= dt;
            frame = pick[(int)(pickT * 6f) % 2];
            if (pickT <= 0f && chasing != null && Mathf.Abs(chasing.transform.position.x - x) < 0.15f) { chasing.Tidy(); chasing = null; }
        }
        else if (Mathf.Abs(goal - x) > 0.02f)
        {
            float step = Mathf.Min(speed * (chasing != null ? 1.5f : 1f) * dt, Mathf.Abs(goal - x));
            right = goal > x;
            x += Mathf.Sign(goal - x) * step;
            travelled += step;
            frame = walk[(int)(travelled / stepLength) % 4];
            if (Mathf.Abs(goal - x) <= 0.02f) pickT = chasing != null ? 1.2f : Random.Range(1.5f, 3.5f);
        }
        else
        {
            frame = walk[0];
            waitT -= dt;
            if (waitT <= 0f)
            {
                var v = TankSpace.Rect;                       // it potters along the whole floor
                goal = Mathf.Clamp(x + Random.Range(-2.5f, 2.5f), v.xMin + 0.6f, v.xMax - 0.6f);
                waitT = Random.Range(1f, 4f);
            }
        }
        Draw(frame, hop);
    }

    static bool Claimed(FoodPellet f)
    {
        foreach (var s in Active) if (s != null && s.chasing == f) return true;
        return false;
    }

    void Draw(Sprite s, float hop = 0f)
    {
        if (s != null) sr.sprite = s;
        sr.flipX = !right;
        transform.position = new Vector3(EconomyHub.Snap(x), EconomyHub.Snap(y + hop), 0f);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var s in Active)
            if (s != null && !s.dropping && EconomyHub.Hit(s.sr, world, 0.25f))
            {
                s.hopT = 0f;
                AudioManager.Instance?.PlayBubble();
                return true;
            }
        return false;
    }
}
