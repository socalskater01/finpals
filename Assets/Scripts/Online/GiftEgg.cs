using UnityEngine;

// A friend's GIFT EGG. It sinks in from the surface, settles on the sand and rocks now and then
// ("tap me!"). Tap it: it wobbles, cracks (3 frames), bursts in a puff of bubbles and a little
// fish swims out: a random fish from the shop list, as a baby. If the tank is full it waits.
public class GiftEgg : MonoBehaviour
{
    public static GiftEgg Active { get; private set; }

    const float FLOOR = -3.82f;
    const int MAX_FISH = 30;                                   // a sanity limit (breeding's cap is for fry only)
    enum S { Falling, Waiting, Cracking }
    S s = S.Falling;
    SpriteRenderer sr;
    Sprite[] frames = new Sprite[3];
    Vector2 pos;
    float vy, t, homeX, crackT;
    string from;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    public static void Drop(string from)
    {
        if (Active != null) return;
        var go = new GameObject("GiftEgg");
        var e = go.AddComponent<GiftEgg>();
        e.from = from;
        Active = e;
    }

    void OnDestroy() { if (Active == this) Active = null; }

    void Start()
    {
        for (int i = 0; i < 3; i++) frames[i] = Resources.Load<Sprite>("Friends/gift_egg_" + i);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.sortingLayerName = "Plants"; sr.sortingOrder = 30;
        var v = EconomyHub.View;
        homeX = Random.Range(v.xMin + 2f, v.xMax - 2f);
        pos = new Vector2(homeX, v.yMax + 0.6f);
        Place(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        if (s == S.Falling)
        {
            vy = Mathf.Min(vy + 2f * dt, 1.2f);
            pos.y -= vy * dt;
            pos.x = homeX + Mathf.Sin(t * 2.2f) * 0.1f * Mathf.Clamp01(pos.y - FLOOR);
            if (pos.y <= FLOOR) { pos = new Vector2(homeX, FLOOR); s = S.Waiting; t = 0f; Bubbles(4); AudioManager.Instance?.PlayBubble(); }
            Place(Mathf.Sin(t * 2.2f) * 6f);
        }
        else if (s == S.Waiting)
        {
            float k = t % 3.5f;                                  // a little rock every few seconds
            float tilt = k < 0.6f ? Mathf.Sin(k / 0.6f * Mathf.PI * 3f) * 10f * (1f - k / 0.6f) : 0f;
            Place(tilt);
        }
        else
        {
            crackT += dt;
            sr.sprite = frames[Mathf.Min(2, 1 + (int)(crackT / 0.35f))];
            Place(Mathf.Sin(crackT * 40f) * 8f * Mathf.Clamp01(crackT / 0.7f));
            if (crackT >= 0.9f) Hatch();
        }
    }

    void Place(float degrees)
    {
        transform.position = new Vector3(Px.Snap(pos.x), Px.Snap(pos.y), 0f);
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Round(degrees / 5f) * 5f);
    }

    public static bool TryTap(Vector2 world)
    {
        var e = Active;
        if (e == null || e.s != S.Waiting || e.sr == null) return false;
        var b = e.sr.bounds; b.Expand(0.3f);
        if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) return false;
        if (FishController.All.Count >= MAX_FISH)
        {
            TaskToast.Show("YOUR TANK IS FULL! MAKE ROOM TO HATCH THE EGG.", "friends_fish");
            return true;
        }
        e.s = S.Cracking; e.crackT = 0f;
        AudioManager.Instance?.PlayBubble();
        return true;
    }

    void Hatch()
    {
        var reg = SpeciesRegistry.Get();
        FishSpecies sp = null;
        if (reg != null && reg.common.Count > 0)
            for (int i = 0; i < 8 && sp == null; i++) sp = reg.common[Random.Range(0, reg.common.Count)];
        Bubbles(10);
        AudioManager.Instance?.PlayBubble();
        FriendGifts.EggHatched();
        if (sp != null && GiftManager.Instance != null)
        {
            var fc = GiftManager.Instance.SpawnRare(sp, pos + new Vector2(0f, 0.2f));
            var st = fc != null ? fc.GetComponent<FishState>() : null;
            string n = st != null ? st.fishName : "A NEW FISH";
            TaskToast.Show(n.ToUpperInvariant() + " HATCHED FROM " + (from ?? "A FRIEND") + "'S EGG!", "friends_fish");
        }
        Destroy(gameObject);
    }

    void Bubbles(int n)
    {
        var b = Resources.Load<Sprite>("bubble");
        if (b == null) return;
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Bubble");
            go.transform.position = transform.position + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.15f, 0.25f), 0f);
            var r = go.AddComponent<SpriteRenderer>(); r.sprite = b; r.sortingLayerName = "Plants"; r.sortingOrder = 35;
            go.AddComponent<Bubble>();
        }
    }
}
