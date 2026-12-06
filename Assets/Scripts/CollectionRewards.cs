using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// COLLECTION BOOK REWARDS: the first time you discover each fish in the book you can claim a
// reward (species and looks pay shells, specials pay pearls), and finding every look of a
// species completes its SET for a pearl bonus (claimed on that species' page).
// Claimed keys saved in pf_book_claims (the discovery book itself is never changed).
public static class CollectionRewards
{
    const string KEY = "pf_book_claims";
    public const int SpeciesShells = 25, VariantShells = 15, SpecialPearls = 2, SetPearls = 3;

    static HashSet<string> claimed;
    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { claimed = null; Changed = null; }

    static HashSet<string> Claimed
    {
        get
        {
            if (claimed != null) return claimed;
            claimed = new HashSet<string>(PlayerPrefs.GetString(KEY, "").Split('\n').Where(s => s.Length > 0));
            return claimed;
        }
    }

    static void Save() { PlayerPrefs.SetString(KEY, string.Join("\n", Claimed)); PlayerPrefs.Save(); Changed?.Invoke(); }

    public static EconomyDialog.Reward RewardFor(FishCollectionEntry e)
        => e.kind == FishCollectionKind.Special ? new EconomyDialog.Reward(0, SpecialPearls)
         : new EconomyDialog.Reward(e.kind == FishCollectionKind.Species ? SpeciesShells : VariantShells, 0);

    static bool Discovered(FishCollectionService s, string key) => s.Data.discoveries.Any(d => d.key == key);

    public static bool EntryClaimable(FishCollectionService s, FishCollectionEntry e)
        => s != null && !s.ReadOnly && e != null && Discovered(s, e.key) && !Claimed.Contains(e.key);

    // The looks that make up a species' set (curated, non-hidden looks of that species).
    public static List<FishCollectionEntry> SetOf(FishCollectionService s, string species)
        => s.Entries.Where(e => e.species == species && e.kind == FishCollectionKind.Variant && !e.hidden && !IsExtra(s, e)).ToList();

    static bool IsExtra(FishCollectionService s, FishCollectionEntry e) => e.name != null && e.name.EndsWith(" variation");

    public static (int found, int total) SetProgress(FishCollectionService s, string species)
    {
        var set = SetOf(s, species);
        return (set.Count(e => Discovered(s, e.key)), set.Count);
    }

    public static bool SetClaimable(FishCollectionService s, string species)
    {
        if (s == null || s.ReadOnly || Claimed.Contains("set/" + species)) return false;
        var (found, total) = SetProgress(s, species);
        return total > 0 && found >= total;
    }

    public static bool AnyClaimable(FishCollectionService s)
    {
        if (s == null || s.Entries == null) return false;
        foreach (var e in s.Entries)
        {
            if (EntryClaimable(s, e)) return true;
            if (e.kind == FishCollectionKind.Species && SetClaimable(s, e.species)) return true;
        }
        return false;
    }

    public static bool ClaimEntry(FishCollectionService s, FishCollectionEntry e)
    {
        if (!EntryClaimable(s, e)) return false;
        var r = RewardFor(e);
        Claimed.Add(e.key);
        Wallet.AddShells(r.shells); Wallet.AddPearls(r.pearls);
        Save();
        AudioManager.Instance?.PlayCoins();
        return true;
    }

    public static bool ClaimSet(FishCollectionService s, string species)
    {
        if (!SetClaimable(s, species)) return false;
        Claimed.Add("set/" + species);
        Wallet.AddPearls(SetPearls);
        Save();
        AudioManager.Instance?.PlayGift();
        return true;
    }
}
