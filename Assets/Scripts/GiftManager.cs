using UnityEngine;

// Golden gift chests that turn up at random times through the day. One sinks into the tank and
// waits (sparkling, hopping now and then) until you tap it; it opens with a burst of light and
// a bundle of shells or pearls — or, rarely, a RARE FISH from the SpeciesRegistry's Rare list.
// The schedule is saved, so a gift that arrived while you were away is waiting when you come
// back (the title screen says so too). Lives on the TankManager in the Tank scene.
public class GiftManager : MonoBehaviour
{
    public static GiftManager Instance { get; private set; }

    public GiftChest chestPrefab;

    [Header("When gifts arrive")]
    [Tooltip("Random wait between gifts (hours).")]
    public float minHours = 2f, maxHours = 5f;
    [Tooltip("A brand new player's first gift comes sooner (minutes).")]
    public float firstGiftMinutes = 4f;

    [Header("What's inside")]
    public int shellsMin = 30, shellsMax = 90;
    [Range(0f, 1f)] public float pearlChance = 0.25f;
    public int pearlsMin = 1, pearlsMax = 3;
    [Tooltip("Chance of a rare fish (from SpeciesRegistry > Rare) instead.")]
    [Range(0f, 1f)] public float rareFishChance = 0.06f;

    const string K_NEXT = "pf_gift_next", K_WAITING = "pf_gift_waiting";
    GiftChest chest;
    float check;

    public enum Kind { Shells, Pearls, RareFish }
    public struct Reward { public Kind kind; public int amount; public FishSpecies species; }

    static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static long Next
    {
        get { return long.TryParse(PlayerPrefs.GetString(K_NEXT, ""), out var v) ? v : -1; }
        set { PlayerPrefs.SetString(K_NEXT, value.ToString()); PlayerPrefs.Save(); }
    }

    // For the title screen: is there a gift in the tank right now?
    public static bool GiftWaiting => PlayerPrefs.GetInt(K_WAITING, 0) == 1 || (Next > 0 && Now >= Next);

    void Awake() { Instance = this; }

    void Start()
    {
        if (Next < 0) Next = Now + (long)(firstGiftMinutes * 60f);
    }

    void Update()
    {
        check -= Time.unscaledDeltaTime;
        if (check > 0f) return;
        check = 3f;
        if (chest == null && GiftWaiting) Drop();
    }

    [ContextMenu("Test: drop a gift now")]
    public void Drop()
    {
        if (chest != null || chestPrefab == null) return;
        PlayerPrefs.SetInt(K_WAITING, 1); PlayerPrefs.Save();
        chest = Instantiate(chestPrefab);
        chest.name = "GiftChest";
    }

    // The chest was tapped open: decide what's inside and schedule the next one.
    public Reward Open()
    {
        PlayerPrefs.SetInt(K_WAITING, 0);
        Next = Now + (long)(Random.Range(minHours, maxHours) * 3600f);
        var reg = SpeciesRegistry.Get();
        if (reg != null && reg.rare.Count > 0 && Random.value < rareFishChance)
        {
            var sp = reg.rare[Random.Range(0, reg.rare.Count)];
            if (sp != null) return new Reward { kind = Kind.RareFish, species = sp, amount = 1 };
        }
        if (Random.value < pearlChance) return new Reward { kind = Kind.Pearls, amount = Random.Range(pearlsMin, pearlsMax + 1) };
        return new Reward { kind = Kind.Shells, amount = Random.Range(shellsMin, shellsMax + 1) };
    }

    // A rare fish climbs out of the chest and joins your tank.
    public FishController SpawnRare(FishSpecies sp, Vector2 at)
    {
        var go = Instantiate(sp.gameObject, at, Quaternion.identity);
        FishIdentity.GetOrAdd(go.transform).InitializeNew(FishCreationSource.GiftFish);
        FishSpecies.NewLook(go, 0f);
        var pool = sp.names != null && sp.names.Length > 0 ? sp.names : new[] { "lucky" };
        string n = pool[Random.Range(0, pool.Length)];
        go.name = "Fish (" + n + ")";
        var st = go.GetComponent<FishState>();
        if (st != null) { st.SetupInitial(n, Random.Range(3f, 8f), Random.Range(3f, 8f)); st.stage = 1; }
        var fc = go.GetComponent<FishController>();
        if (fc != null) fc.SwimPath(new[] { at + new Vector2(0f, 1.6f) }, 0.8f, null);
        return fc;
    }

    [ContextMenu("Test: reset the gift schedule")]
    public void ResetSchedule() { PlayerPrefs.DeleteKey(K_NEXT); PlayerPrefs.DeleteKey(K_WAITING); PlayerPrefs.Save(); }
}
