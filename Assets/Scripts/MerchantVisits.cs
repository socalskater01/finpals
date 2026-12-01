using System.Collections.Generic;
using UnityEngine;

// When SHELDON the hermit crab merchant visits, and what he brings. Lives on the TankManager.
// He comes every `everyMinutes` of time spent in the tank (saved, so it carries over between
// sessions; a brand-new player meets him sooner), crawls in along the sand, stays open for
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

    const string K_NEXT = "pf_merchant_next";       // seconds of tank time until he comes
    float left, saveT;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start() { left = PlayerPrefs.HasKey(K_NEXT) ? PlayerPrefs.GetFloat(K_NEXT) : firstVisitMinutes * 60f; }

    void Update()
    {
        if (HermitMerchant.Active != null) return;     // the clock waits while he's here
        left -= Time.deltaTime;
        saveT -= Time.deltaTime;
        if (saveT <= 0f) { saveT = 10f; Save(); }
        if (left <= 0f)
        {
            left = everyMinutes * 60f;
            Save();
            Send();
        }
    }

    void Save() { PlayerPrefs.SetFloat(K_NEXT, Mathf.Max(0f, left)); PlayerPrefs.Save(); }
    void OnApplicationPause(bool paused) { if (paused) Save(); }
    void OnApplicationQuit() { Save(); }

    void Send() => HermitMerchant.Arrive(stayMinutes * 60f, MerchantStock.Roll(this), crabMaterial, sortingLayer, sortingOrder);

    [ContextMenu("Test: send Sheldon now")]
    public void SendNow() { if (HermitMerchant.Active == null) Send(); }
}

// What Sheldon has on him this visit.
public class MerchantStock
{
    public class Deal { public ShopItem item; public int shells, pearls, percentOff; public bool sold; }

    public readonly List<Deal> deals = new List<Deal>();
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
        if (dm != null) foreach (var d in dm.catalog) if (d != null && !dm.Owned(d)) decor.Add(d);
        var wm = WaterEffectManager.Instance;
        if (wm != null) foreach (var w in wm.catalog) if (w != null && !wm.Owned(w)) auras.Add(w);
        var fs = FishShop.Instance;
        if (fs != null) foreach (var f in fs.Catalog) if (f != null) fish.Add(f);

        var picks = new List<ShopItem>();
        foreach (var pool in new[] { decor, auras, fish }) TakeOne(pool, picks);
        var rest = new List<ShopItem>(); rest.AddRange(decor); rest.AddRange(auras); rest.AddRange(fish);
        while (picks.Count < cfg.dealCount && rest.Count > 0) TakeOne(rest, picks);
        while (picks.Count > cfg.dealCount) picks.RemoveAt(picks.Count - 1);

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
