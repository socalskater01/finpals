using UnityEngine;

// A RARE VISITOR: now and then a big sea turtle glides slowly through the tank, from one side to
// the other, with long easy strokes. Tap it while it's passing and it leaves you a gift (a pearl
// and a few shells), once per visit. It's one of the tank's "special things", so it waits its turn
// (TankEvents) and never turns up alongside the golden fish, a bottle, bubbles, etc.
// Added by EconomyHub (tank only). Art: critter_art.py (seaturtle_f0..5).
public class SeaTurtleVisits : MonoBehaviour
{
    [Header("How often (minutes, while the tank is open)")]
    public Vector2 every = new Vector2(12f, 25f);
    public Vector2 firstAfter = new Vector2(5f, 9f);

    [Header("The visit")]
    public float speed = 0.55f;                  // world units / second: a slow, calm glide
    public float strokeEvery = 2.6f;
    public Vector2Int giftShells = new Vector2Int(6, 12);
    public int giftPearls = 1;

    static SeaTurtleVisits instance;
    SpriteRenderer turtle;
    Sprite[] frames;
    float nextT, strokeT, strokeAnim = -1f, t, y0, dir;
    bool visiting, gifted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public static bool Busy => instance != null && instance.visiting;

    void Awake()
    {
        instance = this;
        nextT = Random.Range(firstAfter.x, firstAfter.y) * 60f;
        frames = new Sprite[6];
        for (int i = 0; i < 6; i++) frames[i] = Resources.Load<Sprite>("Critters/seaturtle_f" + i);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    [ContextMenu("Test: send the sea turtle now")]
    public void SendNow()
    {
        if (visiting) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        if (turtle == null)
        {
            var go = new GameObject("SeaTurtle");
            go.transform.SetParent(transform, false);
            turtle = go.AddComponent<SpriteRenderer>();
            turtle.sortingLayerName = "Default"; turtle.sortingOrder = 1;   // behind the nearest fish
        }
        dir = Random.value < 0.5f ? 1f : -1f;
        float w = frames[0] != null ? frames[0].bounds.extents.x + 0.5f : 2f;
        y0 = Random.Range(Mathf.Lerp(lo.y, hi.y, 0.45f), hi.y - 1.6f);
        turtle.transform.position = new Vector3(dir > 0 ? lo.x - w : hi.x + w, y0, 0f);
        turtle.flipX = dir < 0;
        turtle.color = new Color(0.9f, 0.95f, 0.95f, 1f);   // a touch of water haze: it's further back
        turtle.enabled = true;
        visiting = true; gifted = false; t = 0f; strokeT = 0.5f;
        TankEvents.Started();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!visiting)
        {
            if (EconomyHub.TankBusy) return;
            nextT -= dt;
            if (nextT > 0f) return;
            if (!TankEvents.CanStart) { nextT = TankEvents.Retry; return; }
            nextT = Random.Range(every.x, every.y) * 60f;
            SendNow();
            return;
        }

        t += dt;
        strokeT -= dt;
        if (strokeT <= 0f) { strokeT = strokeEvery * Random.Range(0.9f, 1.15f); strokeAnim = 0f; }
        int frame = 0;                                          // glide pose
        float surge = 0f;
        if (strokeAnim >= 0f)
        {
            strokeAnim += dt;
            int k = (int)(strokeAnim / 0.2f);
            if (k >= 6) strokeAnim = -1f; else { frame = k; surge = Mathf.Sin(strokeAnim / 1.2f * Mathf.PI) * 0.35f; }
        }
        if (frames[frame] != null) turtle.sprite = frames[frame];
        var p = turtle.transform.position;
        float x = p.x + dir * speed * (1f + surge) * dt;
        float y = y0 + Mathf.Sin(t * 0.5f) * 0.25f;
        turtle.transform.position = new Vector3(x, Mathf.Round(y * 32f) / 32f, 0f);

        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        float w = turtle.bounds.extents.x + 0.6f;
        if ((dir > 0 && x > hi.x + w) || (dir < 0 && x < lo.x - w)) { visiting = false; turtle.enabled = false; }
    }

    public static bool TryTap(Vector2 world)
    {
        var v = instance;
        if (v == null || !v.visiting || v.gifted || v.turtle == null) return false;
        var b = v.turtle.bounds; b.Expand(0.3f);
        if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) return false;
        v.gifted = true;
        Vector2 at = (Vector2)b.center + Vector2.up * 0.8f;
        int shells = Random.Range(v.giftShells.x, v.giftShells.y + 1);
        Rewards.Shells(shells, at);
        if (v.giftPearls > 0) Rewards.Pearls(v.giftPearls, at + Vector2.up * 0.35f);
        AudioManager.Instance?.PlaySparkle();
        TaskToast.Show("A SEA TURTLE LEFT YOU A GIFT!", "pearl", v.giftPearls);
        return true;
    }
}
