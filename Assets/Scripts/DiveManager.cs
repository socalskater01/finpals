using System.Collections;
using UnityEngine;

// Runs the dives in the tank (see Dives): brings fish home when their dive is over (one at a time,
// each with a little "what it found" pop-up), drops the DEEP-SEA EGGS they found onto the sand one by
// one, and makes sure a fish that's out diving isn't also swimming in the tank (if the app closed
// before the tank save caught up). Added by EconomyHub (tank only).
public class DiveManager : MonoBehaviour
{
    public static DiveManager Instance { get; private set; }
    float checkT = 2.5f, eggT = 6f, sparkT = 5f;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    IEnumerator Start()
    {
        yield return null;                                   // after FishSpawner has brought the saved fish back
        yield return null;
        bool removed = false;
        foreach (var f in FishController.All.ToArray())
        {
            if (f == null) continue;
            var id = FishIdentity.EnsurePersistent(f)?.Id;
            if (id != null && Dives.IsDiving(id)) { f.gameObject.SetActive(false); Destroy(f.gameObject); removed = true; }
        }
        if (removed) TankSave.Save();
        yield return null;                                   // the decorations are down
        Souvenirs.Sync();
        DiveSparkle.Refresh();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        checkT -= dt; eggT -= dt;
        if ((sparkT -= dt) <= 0f) { sparkT = 5f; DiveSparkle.Refresh(); }
        bool busy = EconomyHub.TankBusy || EconomyDialog.IsOpen || TankPan.Moving;
        if (checkT <= 0f)
        {
            checkT = 1f;
            if (!busy) ReturnOne();
        }
        if (eggT <= 0f)
        {
            eggT = 4f;
            if (!busy && DiveEgg.Active == null && Dives.PendingEggs.Count > 0) DiveEgg.Drop(Dives.PendingEggs[0]);
        }
    }

    // the first dive that's over: the fish comes home and shows what it found
    void ReturnOne()
    {
        long now = EconomyHub.NowUtc;
        Dives.Dive due = null;
        foreach (var d in Dives.Active) if (d.end <= now) { due = d; break; }
        if (due == null) return;
        var v = EconomyHub.View;
        Vector2 at = new Vector2(Random.Range(v.xMin + 2f, v.xMax - 2f), v.yMin + 1.1f);
        var fish = TankSave.Spawn(due.fish, at);
        if (fish != null) fish.gameObject.AddComponent<FishSurfaceSwim>();
        var haul = Dives.Complete(due, at + Vector2.up * 1.6f);
        TankSave.Save();
        AudioManager.Instance?.PlayGift();
        if (haul.encounter) DiveSparkle.Refresh();
        var card = haul.card;
        // a rare encounter: its special postcard opens straight after (anything else waits in the album)
        EconomyDialog.Show(haul.encounter ? "A RARE ENCOUNTER!" : due.Name + " IS HOME!", Dives.Describe(due, haul), new EconomyDialog.Reward(haul.shells, haul.pearls),
            haul.encounter ? "SEE POSTCARD" : "YAY!", haul.encounter ? (System.Action)(() => PostcardAlbum.Open(card)) : null);
    }

    [ContextMenu("Test: finish every dive now")]
    public void FinishAllNow()
    {
        foreach (var d in Dives.Active) d.end = EconomyHub.NowUtc;
        checkT = 0f;
    }
}

// A DEEP-SEA EGG a diver brought home. It sinks in, settles on the sand glowing softly, and rocks now
// and then; tap it and it cracks open and a dive-only fish swims out (Lanternfin, Starbelly or the rare
// Ghostwing) as a baby. One egg at a time; the rest wait in pf_dive_eggs.
public class DiveEgg : MonoBehaviour
{
    public static DiveEgg Active { get; private set; }

    const float FLOOR = -3.82f;
    const int MAX_FISH = 30;
    enum S { Falling, Waiting, Cracking }
    S s = S.Falling;
    SpriteRenderer sr;
    Sprite[] frames = new Sprite[3];
    Vector2 pos;
    float vy, t, homeX, crackT;
    string species;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    public static void Drop(string species)
    {
        if (Active != null) return;
        var go = new GameObject("DiveEgg");
        var e = go.AddComponent<DiveEgg>();
        e.species = species;
        Active = e;
    }

    void OnDestroy() { if (Active == this) Active = null; }

    void Start()
    {
        for (int i = 0; i < 3; i++) frames[i] = Resources.Load<Sprite>("Dive/dive_egg_" + i);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.sortingLayerName = "Plants"; sr.sortingOrder = 30;
        var v = EconomyHub.View;
        homeX = Random.Range(v.xMin + 2f, v.xMax - 2f);
        pos = new Vector2(homeX, v.yMax + 0.6f);
        Place(0f);
        TaskToast.Show("A DEEP-SEA EGG! TAP IT WHEN IT LANDS.", "dive_helmet");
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
            if (pos.y <= FLOOR) { pos = new Vector2(homeX, FLOOR); s = S.Waiting; t = 0f; AudioManager.Instance?.PlayBubble(); }
            Place(Mathf.Sin(t * 2.2f) * 6f);
        }
        else if (s == S.Waiting)
        {
            float k = t % 3.5f;
            Place(k < 0.6f ? Mathf.Sin(k / 0.6f * Mathf.PI * 3f) * 10f * (1f - k / 0.6f) : 0f);
            float glow = 0.85f + 0.15f * Mathf.Sin(t * 2.4f);           // a slow deep-sea glow
            sr.color = new Color(glow, 1f, glow + 0.1f, 1f);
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
            TaskToast.Show("YOUR TANK IS FULL! MAKE ROOM TO HATCH THE EGG.", "dive_helmet");
            return true;
        }
        e.s = S.Cracking; e.crackT = 0f; e.sr.color = Color.white;
        AudioManager.Instance?.PlayBubble();
        return true;
    }

    void Hatch()
    {
        var reg = SpeciesRegistry.Get();
        var sp = reg != null ? reg.Find(species) : null;
        Dives.EggHatched();
        AudioManager.Instance?.PlaySparkle();
        if (sp != null && sp.id == species && GiftManager.Instance != null)
        {
            var fc = GiftManager.Instance.SpawnRare(sp, pos + new Vector2(0f, 0.2f));
            var st = fc != null ? fc.GetComponent<FishState>() : null;
            string n = st != null ? st.fishName.ToUpperInvariant() : "A NEW FISH";
            TaskToast.Show(n + " THE " + sp.displayName.ToUpperInvariant() + " HATCHED!", "dive_helmet");
            if (fc != null) TankSave.Save();
        }
        Destroy(gameObject);
    }
}
