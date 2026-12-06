using System.Collections.Generic;
using UnityEngine;

// FISH COSMETICS back end. The catalog is every FishCosmetic prefab in Resources/Cosmetics.
// Each cosmetic is owned ONCE and worn by ONE fish (saved by the fish's identity id); putting it
// on another fish moves it. A fish wears at most one of each kind (trail, glow, sheen, buddy,
// topper, mood bubble).
//   Seasonal ones are only in the shop in their season; Earned ones are free once you've done the
//   thing (counted here); Mythic ones are only in the shop when Sheldon brings one (MerchantStock).
// Keys: pf_cos_<id>_owned, pf_cos_<id>_fish, pf_cos_stat_pets / _fry, pf_cos_stat_lv10.
// Added by EconomyHub (tank only).
public class FishCosmetics : MonoBehaviour
{
    public static FishCosmetics Instance { get; private set; }
    public readonly List<FishCosmetic> catalog = new List<FishCosmetic>();

    public const string SET_ROYAL = "royal";
    const string K_PETS = "pf_cos_stat_pets", K_FRY = "pf_cos_stat_fry", K_LV10 = "pf_cos_stat_lv10";
    static readonly int KINDS = System.Enum.GetValues(typeof(FishCosmetic.Kind)).Length;

    float refreshT;
    readonly FishCosmetic[] wearing = new FishCosmetic[KINDS];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake()
    {
        Instance = this;
        catalog.AddRange(Resources.LoadAll<FishCosmetic>("Cosmetics"));
        // by kind; within a kind: shop items cheapest to rarest, then seasonal, earned, mythic
        catalog.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind)
            : a.source != b.source ? a.source.CompareTo(b.source)
            : a.rarity != b.rarity ? a.rarity.CompareTo(b.rarity) : a.shellCost.CompareTo(b.shellCost));
    }

    void OnEnable()
    {
        FishGameplayEvents.Occurred += OnFishEvent;
        FishGreeting.Arrived += OnGreeted;
        FishLevels.Changed += OnLevels;
    }
    void OnDisable()
    {
        FishGameplayEvents.Occurred -= OnFishEvent;
        FishGreeting.Arrived -= OnGreeted;
        FishLevels.Changed -= OnLevels;
    }
    void OnDestroy() { if (Instance == this) Instance = null; }

    static string Key(FishCosmetic c, string what) => "pf_cos_" + c.id + "_" + what;
    public bool Owned(FishCosmetic c) => c != null && PlayerPrefs.GetInt(Key(c, "owned"), 0) == 1;
    public string WearerId(FishCosmetic c) => c != null ? PlayerPrefs.GetString(Key(c, "fish"), "") : "";

    public static string IdOf(FishController fish)
    {
        var identity = fish != null ? fish.GetComponent<FishIdentity>() : null;
        return identity != null && identity.IsPersistent ? identity.Id : null;
    }

    static FishController FishById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var f in FishController.All) if (f != null && IdOf(f) == id) return f;
        return null;
    }

    // The fish wearing it right now (null if nobody, or that fish isn't in the tank any more).
    public FishController Wearer(FishCosmetic c) => FishById(WearerId(c));

    // What this fish is wearing of a kind (null = nothing).
    public FishCosmetic On(FishController fish, FishCosmetic.Kind kind)
    {
        string id = IdOf(fish);
        if (id == null) return null;
        foreach (var c in catalog) if (c.kind == kind && Owned(c) && WearerId(c) == id) return c;
        return null;
    }

    // ---------------------------------------------------------------- where it comes from
    // Is it in the shop right now? (Owned ones are always listed so you can move them.)
    public bool InShop(FishCosmetic c)
    {
        if (c == null) return false;
        if (Owned(c)) return true;
        switch (c.source)
        {
            case FishCosmetic.Source.Seasonal: return c.season == FishCosmetic.CurrentSeason;
            case FishCosmetic.Source.Mythic: return VisitingMythic == c;
            default: return true;
        }
    }

    // The mythic Sheldon brought this visit (null most visits).
    public static FishCosmetic VisitingMythic
    {
        get { var m = HermitMerchant.Active; return m != null && m.Stock != null ? m.Stock.mythic : null; }
    }

    public static int Pets => PlayerPrefs.GetInt(K_PETS, 0);
    public static int FryHatched => PlayerPrefs.GetInt(K_FRY, 0);

    public int EarnProgress(FishCosmetic c)
    {
        switch (c.earn)
        {
            case FishCosmetic.Earn.Pets: return Pets;
            case FishCosmetic.Earn.Fry: return FryHatched;
            case FishCosmetic.Earn.Level: return Mathf.Max(PlayerPrefs.GetInt(K_LV10, 0) == 1 ? FishLevels.MaxLevel : 0, BestLevel());
            default: return 0;
        }
    }

    static int BestLevel()
    {
        int best = 1;
        foreach (var f in FishController.All) if (f != null) best = Mathf.Max(best, FishLevels.Level(f));
        if (best >= FishLevels.MaxLevel) { PlayerPrefs.SetInt(K_LV10, 1); }
        return best;
    }

    public bool Earned(FishCosmetic c) => c != null && (c.source != FishCosmetic.Source.Earned || EarnProgress(c) >= c.earnGoal);

    public string EarnText(FishCosmetic c)
    {
        int have = Mathf.Min(EarnProgress(c), c.earnGoal);
        switch (c.earn)
        {
            case FishCosmetic.Earn.Pets: return "PET YOUR FISH " + c.earnGoal + " TIMES (" + have + "/" + c.earnGoal + ")";
            case FishCosmetic.Earn.Fry: return "HATCH " + c.earnGoal + " BABY FISH (" + have + "/" + c.earnGoal + ")";
            case FishCosmetic.Earn.Level: return "RAISE A FISH TO LEVEL " + c.earnGoal + " (BEST " + have + ")";
            default: return "";
        }
    }

    void OnFishEvent(FishGameplayEvent e)
    {
        if (e.Type == FishGameplayEventType.FishSoothed) { Bump(K_PETS, "pets"); Mood(e.SubjectFishId); }
        else if (e.Type == FishGameplayEventType.FishBorn) Bump(K_FRY, "fry");
        else if (e.Type == FishGameplayEventType.FishFed) Mood(e.SubjectFishId);
    }

    // the first time any fish reaches the top care level, level-earned cosmetics unlock
    void OnLevels()
    {
        if (PlayerPrefs.GetInt(K_LV10, 0) == 1 || BestLevel() < FishLevels.MaxLevel) return;
        foreach (var c in catalog)
            if (c.source == FishCosmetic.Source.Earned && c.earn == FishCosmetic.Earn.Level && !Owned(c))
            {
                AudioManager.Instance?.PlaySparkle();
                TaskToast.Show("UNLOCKED " + c.displayName.ToUpperInvariant() + "! CLAIM IT IN THE SHOP");
            }
    }

    void OnGreeted(FishController fish) { var fx = fish != null ? fish.GetComponent<FishCosmeticFX>() : null; if (fx != null) fx.PopMood(); }

    void Mood(string fishId)
    {
        var f = FishById(fishId);
        var fx = f != null ? f.GetComponent<FishCosmeticFX>() : null;
        if (fx != null) fx.PopMood();
    }

    // count it; tell the player the moment an earned cosmetic unlocks
    void Bump(string key, string what)
    {
        int n = PlayerPrefs.GetInt(key, 0) + 1;
        PlayerPrefs.SetInt(key, n);
        foreach (var c in catalog)
            if (c.source == FishCosmetic.Source.Earned && !Owned(c) && c.earnGoal == n
                && ((what == "pets" && c.earn == FishCosmetic.Earn.Pets) || (what == "fry" && c.earn == FishCosmetic.Earn.Fry)))
            {
                AudioManager.Instance?.PlaySparkle();
                TaskToast.Show("UNLOCKED " + c.displayName.ToUpperInvariant() + "! CLAIM IT IN THE SHOP");
            }
    }

    // ---------------------------------------------------------------- getting & wearing
    // Pay (or claim, if earned) and put it straight on this fish.
    public bool Buy(FishCosmetic c, FishController fish)
    {
        if (c == null || Owned(c) || IdOf(fish) == null || !Earned(c)) return false;
        if (!Wallet.TrySpend(c.shellCost, c.pearlCost)) return false;
        PlayerPrefs.SetInt(Key(c, "owned"), 1);
        AudioManager.Instance?.PlayFryBorn();
        PutOn(c, fish);
        return true;
    }

    // Put an owned cosmetic on a fish (it comes off whoever had it; the fish's old one of the
    // same kind comes off too).
    public bool PutOn(FishCosmetic c, FishController fish) => PutOn(c, fish, false);
    public bool PutOn(FishCosmetic c, FishController fish, bool quiet)
    {
        string id = IdOf(fish);
        if (!Owned(c) || id == null) return false;
        var old = On(fish, c.kind);
        if (old != null && old != c) PlayerPrefs.SetString(Key(old, "fish"), "");
        PlayerPrefs.SetString(Key(c, "fish"), id);
        PlayerPrefs.Save();
        AudioManager.Instance?.PlaySparkle();
        if (quiet) { Refresh(); return true; }
        var state = fish.State;
        string name = state != null ? FishDetailsUI.DisplayName(state.fishName).ToUpperInvariant() : "YOUR FISH";
        if (!string.IsNullOrEmpty(c.set) && SetCount(fish, c.set) >= SetSize(c.set))
            TaskToast.Show(name + " HAS THE FULL " + c.set.ToUpperInvariant() + " SET!");
        else
            TaskToast.Show(name + " IS WEARING " + c.displayName.ToUpperInvariant() + "!");
        Refresh();
        return true;
    }

    public void TakeOff(FishCosmetic c)
    {
        if (c == null) return;
        PlayerPrefs.SetString(Key(c, "fish"), "");
        PlayerPrefs.Save();
        Refresh();
    }

    // ---------------------------------------------------------------- sets
    public int SetSize(string set)
    {
        int n = 0;
        foreach (var c in catalog) if (c.set == set) n++;
        return n;
    }

    public int SetCount(FishController fish, string set)
    {
        string id = IdOf(fish);
        if (id == null || string.IsNullOrEmpty(set)) return 0;
        int n = 0;
        foreach (var c in catalog) if (c.set == set && Owned(c) && WearerId(c) == id) n++;
        return n;
    }

    public bool FullSet(FishController fish, string set) => !string.IsNullOrEmpty(set) && SetCount(fish, set) >= SetSize(set) && SetSize(set) > 0;

    void Update()
    {
        refreshT -= Time.deltaTime;
        if (refreshT <= 0f) { refreshT = 0.5f; Refresh(); }
    }

    // Make sure every fish shows exactly what it's wearing.
    public void Refresh()
    {
        foreach (var f in FishController.All)
        {
            if (f == null) continue;
            bool any = false;
            for (int k = 0; k < KINDS; k++) { wearing[k] = On(f, (FishCosmetic.Kind)k); any |= wearing[k] != null; }
            var fx = f.GetComponent<FishCosmeticFX>();
            if (!any) { if (fx != null) Destroy(fx); continue; }
            if (fx == null) fx = f.gameObject.AddComponent<FishCosmeticFX>();
            fx.Set(wearing, FullSet(f, SET_ROYAL));
        }
    }

    [ContextMenu("Test: reset all cosmetics (unowned, off)")]
    public void ResetAll()
    {
        foreach (var c in catalog) { PlayerPrefs.DeleteKey(Key(c, "owned")); PlayerPrefs.DeleteKey(Key(c, "fish")); }
        PlayerPrefs.Save();
        Refresh();
    }
}
