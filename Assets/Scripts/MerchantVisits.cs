using System.Collections.Generic;
using UnityEngine;

// When SHELDON the hermit crab merchant visits, and what he brings. Lives on the TankManager.
// He comes every `everyMinutes` of real time, counting while the app is closed or in the background
// (a brand-new player meets him sooner), crawls in along the sand, stays open for
// `stayMinutes`, then crawls off. Each visit he brings fresh stock (MerchantStock):
//   3 treasures  — decor / auras / fish from the normal shop, 20-40% off (things you don't own yet)
//   pearl swap   — a few pearls for shells
//   mystery shell— pearls in, a surprise out: a pile of shells, a handful of pearls, or (rarely) a rare fish
public class MerchantVisits : MonoBehaviour
{
    public static MerchantVisits Instance { get; private set; }

    [Header("Visits")]
    public float everyMinutes = 30f;
    [Tooltip("A brand new player's first visit comes sooner (minutes).")]
    public float firstVisitMinutes = 3f;
    public float stayMinutes = 3f;
    public Material crabMaterial;                     // FishHueShift: picks up the tank's light and haze
    public string sortingLayer = "Plants";
    public int sortingOrder = 30;                     // in front of the front-row decor (+20)

    [Header("Treasures")]
    public int dealCount = 3;
    [Range(0f, 0.9f)] public float discountMin = 0.2f, discountMax = 0.4f;

    [Header("Pearl swap")]
    public int swapShells = 75;
    public int swapStock = 3;

    [Header("Mystery shell")]
    public int mysteryPearls = 2;
    public int mysteryStock = 1;
    public int mysteryShellsMin = 80, mysteryShellsMax = 200;
    [Range(0f, 1f)] public float mysteryPearlChance = 0.25f;
    public int mysteryPearlsMin = 3, mysteryPearlsMax = 5;
    [Range(0f, 1f)] public float mysteryRareFishChance = 0.06f;

    [Header("Mythic cosmetics")]
    [Tooltip("Chance Sheldon brings one MYTHIC fish cosmetic (one you don't own) to the shop on a visit.")]
    [Range(0f, 1f)] public float mythicChance = 0.25f;

    [Header("Tidal pets")]
    [Tooltip("Chance Sheldon brings a TIDAL pet (the orca...) you don't own yet. Very rare on purpose.")]
    [Range(0f, 1f)] public float tidalChance = 0.1f;

    // Real-world clock: the visit time is saved as a UTC timestamp, so time keeps passing while the
    // app is in the background or closed. If he came due while you were away, he arrives just after
    // you open the tank (one visit, missed visits don't stack up).
    const string K_NEXT_UTC = "pf_merchant_next_utc";  // UTC ticks of his next visit
    const string K_NEXT_OLD = "pf_merchant_next";      // old saves: seconds of tank time left
    const float ARRIVE_ON_OPEN = 4f;                   // seconds after opening when he's overdue
    System.DateTime nextUtc;
    float checkT;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        var now = System.DateTime.UtcNow;
        long ticks;
        if (PlayerPrefs.HasKey(K_NEXT_UTC) && long.TryParse(PlayerPrefs.GetString(K_NEXT_UTC), out ticks))
            nextUtc = new System.DateTime(ticks, System.DateTimeKind.Utc);
        else if (PlayerPrefs.HasKey(K_NEXT_OLD))               // carry an old save's countdown over
            nextUtc = now.AddSeconds(Mathf.Max(0f, PlayerPrefs.GetFloat(K_NEXT_OLD)));
        else
            nextUtc = now.AddMinutes(firstVisitMinutes);
        Settle(now);
        Save();
        loaded = true;
    }
    bool loaded;   // Unity sends OnApplicationPause(false) before Start; ignore it until the save is read

    // Overdue -> come shortly after opening; clock set backwards -> never wait longer than a full cycle.
    void Settle(System.DateTime now)
    {
        if (nextUtc <= now) nextUtc = now.AddSeconds(ARRIVE_ON_OPEN);
        var longest = now.AddMinutes(everyMinutes + stayMinutes);
        if (nextUtc > longest) nextUtc = longest;
    }

    void Update()
    {
        if (HermitMerchant.Active != null) return;     // he's here: nothing to count down to
        checkT -= Time.unscaledDeltaTime;
        if (checkT > 0f) return;
        checkT = 0.5f;
        var now = System.DateTime.UtcNow;
        if (now < nextUtc) return;
        if (OliveMerchant.Active != null) { checkT = 5f; return; }   // Olive's here: he waits his turn
        var ov = OliveVisits.Instance;                                // her turn and she's due: she goes first
        if (ov != null && ov.WantsTurn) { checkT = 2f; return; }
        if (Time.realtimeSinceStartup - OliveVisits.LeftAt < 45f) { checkT = 2f; return; }   // a breather after she leaves
        nextUtc = now.AddMinutes(stayMinutes + everyMinutes);   // next one is `everyMinutes` after he leaves
        Save();
        Send();
    }

    void Save() { PlayerPrefs.SetString(K_NEXT_UTC, nextUtc.Ticks.ToString()); PlayerPrefs.Save(); }

    void OnApplicationPause(bool paused)
    {
        if (!loaded) return;
        if (paused) { Save(); return; }
        if (HermitMerchant.Active == null) { Settle(System.DateTime.UtcNow); Save(); }   // back from the background
    }
    void OnApplicationQuit() { if (loaded) Save(); }

    /// <summary>When Sheldon is next due (UTC). Olive plans her visits around it.</summary>
    public System.DateTime NextUtc => nextUtc;
    public bool Loaded => loaded;

    /// <summary>How long until Sheldon's next visit (zero if he's due or here).</summary>
    public System.TimeSpan TimeUntilNext
    {
        get { var d = nextUtc - System.DateTime.UtcNow; return d < System.TimeSpan.Zero ? System.TimeSpan.Zero : d; }
    }

    void Send()
    {
        OliveVisits.MarkVisit(false);
        HermitMerchant.Arrive(stayMinutes * 60f, MerchantStock.Roll(this), crabMaterial, sortingLayer, sortingOrder);
    }

    [ContextMenu("Test: send Sheldon now")]
    public void SendNow() { if (HermitMerchant.Active == null) Send(); }
}

// What Sheldon has on him this visit.
public class MerchantStock
{
    public class Deal { public ShopItem item; public int shells, pearls, percentOff; public bool sold; }

    public readonly List<Deal> deals = new List<Deal>();
    public FishCosmetic mythic;                       // a MYTHIC fish cosmetic in the shop this visit (null most visits)
    public ShopItem tidal;                            // a TIDAL pet (the orca) - only on a rare visit
    public static ShopItem VisitingTidal { get { var m = HermitMerchant.Active; return m != null && m.Stock != null ? m.Stock.tidal : null; } }
    public int swapShells, swapLeft;
    public int mysteryPearls, mysteryLeft;

    public static MerchantStock Roll(MerchantVisits cfg)
    {
        var st = new MerchantStock
        {
            swapShells = cfg.swapShells, swapLeft = cfg.swapStock,
            mysteryPearls = cfg.mysteryPearls, mysteryLeft = cfg.mysteryStock,
        };

        // one of each kind first (decor, aura, fish), then fill up with whatever's left
        var decor = new List<ShopItem>(); var auras = new List<ShopItem>(); var fish = new List<ShopItem>();
        var dm = DecorationManager.Instance;
        if (dm != null) foreach (var d in dm.catalog) if (d != null && !dm.Owned(d) && ShopGate.Listed(d)) decor.Add(d);   // not Olive's plants/toys or out-of-season decor
        var wm = WaterEffectManager.Instance;
        if (wm != null) foreach (var w in wm.catalog) if (w != null && !wm.Owned(w)) auras.Add(w);
        var fs = FishShop.Instance;
        if (fs != null) foreach (var f in fs.Catalog) if (f != null) fish.Add(f);

        var picks = new List<ShopItem>();
        foreach (var pool in new[] { decor, auras, fish }) TakeOne(pool, picks);
        var rest = new List<ShopItem>(); rest.AddRange(decor); rest.AddRange(auras); rest.AddRange(fish);
        while (picks.Count < cfg.dealCount && rest.Count > 0) TakeOne(rest, picks);
        while (picks.Count > cfg.dealCount) picks.RemoveAt(picks.Count - 1);

        // now and then: a MYTHIC fish cosmetic, only in the shop while he's here
        var fc = FishCosmetics.Instance;
        if (fc != null && Random.value < cfg.mythicChance)
        {
            var mythics = new List<FishCosmetic>();
            foreach (var c in fc.catalog) if (c != null && c.Mythic && !fc.Owned(c)) mythics.Add(c);
            if (mythics.Count > 0) st.mythic = mythics[Random.Range(0, mythics.Count)];
        }

        // rarer still: a TIDAL pet, only in the shop while he's here
        var cm = CritterManager.Instance;
        if (cm != null && Random.value < cfg.tidalChance)
        {
            var tidals = new List<ShopItem>();
            foreach (var c in cm.catalog) if (c != null && c.ShopRarity == FishRarity.Tidal && !cm.Full(c)) tidals.Add(c);
            if (tidals.Count > 0) st.tidal = tidals[Random.Range(0, tidals.Count)];
        }

        foreach (var it in picks)
        {
            int pct = Mathf.RoundToInt(Random.Range(cfg.discountMin, cfg.discountMax) * 20f) * 5;   // 20, 25, 30...
            float k = 1f - pct / 100f;
            int sh = it.shellCost > 0 ? Mathf.Max(5, Mathf.RoundToInt(it.shellCost * k / 5f) * 5) : 0;
            int pe = it.pearlCost > 0 ? Mathf.Max(1, Mathf.RoundToInt(it.pearlCost * k)) : 0;
            st.deals.Add(new Deal { item = it, shells = sh, pearls = pe, percentOff = pct });
        }
        return st;
    }

    static void TakeOne(List<ShopItem> pool, List<ShopItem> picks)
    {
        for (int tries = 0; tries < 8 && pool.Count > 0; tries++)
        {
            int i = Random.Range(0, pool.Count);
            var it = pool[i]; pool.RemoveAt(i);
            if (!picks.Contains(it)) { picks.Add(it); return; }
        }
    }
}
