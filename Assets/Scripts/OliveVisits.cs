using System.Collections.Generic;
using UnityEngine;

// OLIVE, the travelling octopus SHOPKEEPER - the tank's second merchant. She comes every 30 minutes
// of real time (counting while the app is closed), never at the same time as Sheldon or another
// tank event: her visits keep SPACING minutes clear of his, so the two take turns (she turns up
// roughly halfway between his visits). She swims in from the edge of the screen, settles on the sand and stays open a few minutes. She sells:
//   FOOD  : packs of special fish food (bloodworms, brine shrimp, algae wafers, golden flakes)
//   GARDEN: live plants that grow (Sea Fern, Coral Bloom, Glow Kelp) and PLANT FOOD
//   FRIENDS: toys the fish play with (hoop, ball), the CLEANER SHRIMP, garden eels, sea bunny, axolotl, the MIDNIGHT RAY (stingray)
//   GARDEN also has her garden pieces (bubble coral ... moonflower); TIDAL: mermaid, whirlpool, storm clam
//   TOYS  : this visit's pick of RARE / ULTRA RARE / MYTHIC toys (a few each visit, only ones you
//           don't own yet; mythic ones turn up on about a third of her visits)
// Each visit one thing is on special (25% off). Her plants / toys / shrimp are only sold by her
// (ShopItem.soldByOlive); once you own them they're in your DECOR / CRITTERS lists as usual.
// Added by EconomyHub (tank only). Key: pf_olive_next_utc.
public class OliveVisits : MonoBehaviour
{
    public static OliveVisits Instance { get; private set; }

    public float everyMinutes = 30f;
    public float firstVisitMinutes = 6f;
    public float stayMinutes = 3f;

    const string K_NEXT = "pf_olive_next_utc";
    const float SPACING = 12f;          // minutes Olive keeps clear of Sheldon's visits, before and after
    System.DateTime nextUtc;
    float checkT;
    bool loaded, wasHere;

    // WHOSE TURN: the two merchants take turns. Whoever visited last waits for the other one, so
    // opening the app after a while away doesn't always bring Sheldon (he's quicker off the mark).
    const string K_LAST = "pf_merchant_last";      // "s" = Sheldon visited last, "o" = Olive
    public static bool OlivesTurn => PlayerPrefs.GetString(K_LAST, "s") != "o";
    public static void MarkVisit(bool olive) { PlayerPrefs.SetString(K_LAST, olive ? "o" : "s"); PlayerPrefs.Save(); }
    /// <summary>Realtime when Olive last crawled off (Sheldon gives her a moment before he arrives).</summary>
    public static float LeftAt = -999f;
    /// <summary>True when Olive is due (or about to be) and it's her turn: Sheldon waits for her.</summary>
    public bool WantsTurn => loaded && OlivesTurn && nextUtc <= System.DateTime.UtcNow.AddMinutes(2);
    public System.DateTime NextUtc => nextUtc;
    public bool Loaded => loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        var now = System.DateTime.UtcNow;
        long ticks;
        if (PlayerPrefs.HasKey(K_NEXT) && long.TryParse(PlayerPrefs.GetString(K_NEXT), out ticks))
            nextUtc = new System.DateTime(ticks, System.DateTimeKind.Utc);
        else nextUtc = now.AddMinutes(firstVisitMinutes);
        Settle(now);
        Save();
        loaded = true;
    }

    void Settle(System.DateTime now)
    {
        if (nextUtc <= now) nextUtc = now.AddSeconds(OlivesTurn ? 6 : 20);   // came due while you were away: soon after opening
        var longest = now.AddMinutes(everyMinutes + stayMinutes);
        if (nextUtc > longest) nextUtc = longest;
    }

    void Save() { PlayerPrefs.SetString(K_NEXT, nextUtc.Ticks.ToString()); PlayerPrefs.Save(); }

    void OnApplicationPause(bool paused)
    {
        if (!loaded) return;
        if (paused) { Save(); return; }
        if (OliveMerchant.Active == null) { Settle(System.DateTime.UtcNow); Save(); }
    }
    void OnApplicationQuit() { if (loaded) Save(); }

    void Update()
    {
        if (OliveMerchant.Active != null) { wasHere = true; return; }
        if (wasHere) { wasHere = false; LeftAt = Time.realtimeSinceStartup; }
        checkT -= Time.unscaledDeltaTime;
        if (checkT > 0f) return;
        checkT = 1f;
        if (KeepClearOfSheldon(System.DateTime.UtcNow)) Save();
        if (System.DateTime.UtcNow < nextUtc) return;
        // one special thing at a time - but on her turn she only waits for what's actually in the tank,
        // not the full quiet gap (short phone sessions would otherwise never see her)
        bool clear = OlivesTurn ? !TankEvents.AnyActive : TankEvents.CanStart;
        if (!clear || EconomyHub.TankBusy) { checkT = OlivesTurn ? 2f : TankEvents.Retry; return; }
        nextUtc = System.DateTime.UtcNow.AddMinutes(stayMinutes + everyMinutes);
        Save();
        Send();
    }

    // Moves Olive's next visit later if it lands near Sheldon's: while he's in the tank, or within
    // SPACING minutes of his next two visits. Only ever moves her later, so it settles quickly.
    bool KeepClearOfSheldon(System.DateTime now)
    {
        var mv = MerchantVisits.Instance;
        if (mv == null || !mv.Loaded) return false;
        var gap = System.TimeSpan.FromMinutes(SPACING);
        var cycle = System.TimeSpan.FromMinutes(mv.everyMinutes + mv.stayMinutes);
        bool movedAny = false;
        bool myTurn = OlivesTurn;           // on her turn Sheldon waits for her instead
        for (int pass = 0; pass < 4; pass++)
        {
            bool moved = false;
            var h = HermitMerchant.Active;
            if (h != null)
            {
                var leaves = now.AddSeconds(h.StayLeft + 20f);              // + crawling off
                if (myTurn) leaves = leaves.AddMinutes(1f - SPACING);         // her turn: just after he's gone
                if (nextUtc < leaves + gap) { nextUtc = leaves + gap; moved = true; }
            }
            for (int k = 0; k < 2 && !myTurn; k++)
            {
                var start = mv.NextUtc + System.TimeSpan.FromTicks(cycle.Ticks * k);
                var end = start.AddMinutes(mv.stayMinutes);
                if (nextUtc > start - gap && nextUtc < end + gap) { nextUtc = end + gap; moved = true; }
            }
            if (!moved) break;
            movedAny = true;
        }
        return movedAny;
    }

    public System.TimeSpan TimeUntilNext
    {
        get { var d = nextUtc - System.DateTime.UtcNow; return d < System.TimeSpan.Zero ? System.TimeSpan.Zero : d; }
    }

    void Send()
    {
        TankEvents.Started();
        MarkVisit(true);
        var mv = MerchantVisits.Instance;
        OliveMerchant.Arrive(stayMinutes * 60f, OliveStock.Roll(), mv != null ? mv.crabMaterial : null, "Plants", 31);
    }

    [ContextMenu("Test: send Olive now")]
    public void SendNow() { if (OliveMerchant.Active == null) Send(); }
}

// Everything Olive sells, and this visit's special.
public class OliveStock
{
    public enum Tab { Food, Garden, Friends, Toys, Tidal }

    // Olive's special toys by rarity (Resources/CareItems/Toy_*.prefab)
    // her garden pieces (common -> mythic) and the three TIDAL showpieces (olive_items_art.py)
    public static readonly string[] GARDEN_DECOR = { "bubble_coral", "lantern_shell", "glow_mushrooms", "sea_anemone", "crystal_kelp", "moonflower" };
    public static readonly string[] TIDAL_WARES = { "mermaid", "whirlpool", "storm_clam" };
    public static readonly string[] RARE_TOYS = { "toy_rings", "toy_slide", "toy_pinwheel" };
    public static readonly string[] ULTRA_TOYS = { "toy_drums", "toy_disco", "toy_race" };
    public static readonly string[] MYTHIC_TOYS = { "toy_moonhoop", "toy_comet", "toy_harp", "toy_geyser" };
    public enum What { FoodPack, PlantFood, Decor, Critter }

    public class Ware
    {
        public Tab tab; public What what; public string name, blurb, icon;
        public FishFood.Kind food; public int amount;
        public ShopItem item;                     // a plant / toy (Decoration) or the shrimp (Critter)
        public int shells, pearls, percentOff;
    }

    public readonly List<Ware> wares = new List<Ware>();
    public Ware special;

    public const float PLANT_FOOD_HOURS = 24f;

    public static OliveStock Roll()
    {
        var st = new OliveStock();
        st.Food(FishFood.Kind.Bloodworm, 10, 40, 0);
        st.Food(FishFood.Kind.Brine, 10, 35, 0);
        st.Food(FishFood.Kind.Wafer, 10, 30, 0);
        st.Food(FishFood.Kind.Golden, 5, 0, 2);
        st.Item(Tab.Garden, "olive_fern");
        st.Item(Tab.Garden, "olive_coral");
        st.Item(Tab.Garden, "olive_kelp");
        st.wares.Add(new Ware { tab = Tab.Garden, what = What.PlantFood, name = "PLANT FOOD", icon = "olive_plantfood", shells = 60,
            blurb = "ALL YOUR PLANTS GROW 4X FASTER FOR A WHOLE DAY." });
        foreach (var id in GARDEN_DECOR) st.Item(Tab.Garden, id);
        st.Item(Tab.Friends, "toy_hoop");
        st.Item(Tab.Friends, "toy_ball");
        st.Item(Tab.Friends, "cleaner_shrimp");
        st.Item(Tab.Friends, "garden_eels");
        st.Item(Tab.Friends, "sea_bunny");
        st.Item(Tab.Friends, "axolotl");
        st.Item(Tab.Friends, "stingray");
        foreach (var id in TIDAL_WARES) st.Item(Tab.Tidal, id);
        st.ToyPicks();

        // one thing a quarter off this visit (something you can actually buy)
        var pool = st.wares.FindAll(w => (w.what != What.Decor || !ShopGate.Owns(w.item)) && w.tab != Tab.Tidal);   // never the Tidal pieces
        if (pool.Count > 0)
        {
            st.special = pool[Random.Range(0, pool.Count)];
            st.special.percentOff = 25;
            if (st.special.shells > 0) st.special.shells = Mathf.Max(5, Mathf.RoundToInt(st.special.shells * 0.75f / 5f) * 5);
            if (st.special.pearls > 1) st.special.pearls = Mathf.Max(1, Mathf.RoundToInt(st.special.pearls * 0.75f));
        }
        return st;
    }

    // this visit's toys: 2 rare, usually an ultra rare, sometimes a mythic; topped up to 4 (never mythic)
    void ToyPicks()
    {
        var rare = Unowned(RARE_TOYS); var ultra = Unowned(ULTRA_TOYS); var mythic = Unowned(MYTHIC_TOYS);
        var picks = new List<string>();
        for (int i = 0; i < 2 && rare.Count > 0; i++) { picks.Add(rare[0]); rare.RemoveAt(0); }
        if (ultra.Count > 0 && Random.value < 0.75f) { picks.Add(ultra[0]); ultra.RemoveAt(0); }
        if (mythic.Count > 0 && Random.value < 0.35f) { picks.Add(mythic[0]); mythic.RemoveAt(0); }
        var rest = new List<string>(rare); rest.AddRange(ultra);
        while (picks.Count < 4 && rest.Count > 0) { picks.Add(rest[0]); rest.RemoveAt(0); }
        // rarer last, like a little treasure at the end of the row
        picks.Sort((a, b) => Tier(a).CompareTo(Tier(b)));
        foreach (var id in picks) Item(Tab.Toys, id);
    }

    static int Tier(string id) => System.Array.IndexOf(MYTHIC_TOYS, id) >= 0 ? 2 : System.Array.IndexOf(ULTRA_TOYS, id) >= 0 ? 1 : 0;

    static List<string> Unowned(string[] ids)
    {
        var dm = DecorationManager.Instance;
        var list = new List<string>();
        foreach (var id in ids)
        {
            var it = dm != null ? dm.catalog.Find(d => d != null && d.id == id) : null;
            if (it != null && !dm.Owned(it)) list.Add(id);
        }
        for (int i = list.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = list[i]; list[i] = list[j]; list[j] = t; }
        return list;
    }

    void Food(FishFood.Kind k, int n, int shells, int pearls)
    {
        wares.Add(new Ware { tab = Tab.Food, what = What.FoodPack, food = k, amount = n, name = FishFood.Names[(int)k],
            icon = FishFood.Icons[(int)k], shells = shells, pearls = pearls, blurb = FishFood.Blurbs[(int)k] });
    }

    void Item(Tab tab, string id)
    {
        ShopItem it = null;
        var dm = DecorationManager.Instance;
        if (dm != null) it = dm.catalog.Find(d => d != null && d.id == id);
        var cm = CritterManager.Instance;
        if (it == null && cm != null) it = cm.catalog.Find(c => c != null && c.id == id);
        if (it == null) return;
        wares.Add(new Ware { tab = tab, what = it is Critter ? What.Critter : What.Decor, item = it, name = it.displayName.ToUpperInvariant(),
            blurb = it.description.ToUpperInvariant(), shells = it.shellCost, pearls = it.pearlCost });
    }
}
