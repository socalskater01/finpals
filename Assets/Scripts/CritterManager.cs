using System.Collections.Generic;
using UnityEngine;

// Helper critters (the snail...): sells them (Upgrades -> FISH), remembers how many you own
// (PlayerPrefs pf_critter_<id>_count) and puts them back in the tank each time it loads.
// A new one is dropped in when you buy it. Lives on the TankManager (and on the title screen,
// so your snails show there too).
public class CritterManager : MonoBehaviour
{
    public static CritterManager Instance { get; private set; }
    public List<Critter> catalog = new List<Critter>();

    static string Key(Critter c) => "pf_critter_" + c.id + "_count";
    public int Count(Critter c) => c != null ? PlayerPrefs.GetInt(Key(c), 0) : 0;
    public bool Full(Critter c) => c != null && Count(c) >= c.maxCount;

    void Awake()
    {
        Instance = this;
        foreach (var folder in new[] { "CareItems", "Tidal" }) foreach (var c in Resources.LoadAll<Critter>(folder))   // OLIVE's shrimp + the TIDAL pets (orca)
            if (c != null && !catalog.Exists(x => x != null && x.id == c.id)) catalog.Add(c);
    }

    void Start()
    {
        foreach (var c in catalog)
            if (c != null) for (int i = 0; i < Count(c); i++) Spawn(c, false, i);
    }

    public bool Buy(Critter c) => c != null && Buy(c, c.shellCost, c.pearlCost);

    // ...at a given price (OLIVE's special of the visit).
    public bool Buy(Critter c, int shells, int pearls)
    {
        if (c == null || Full(c) || !Wallet.TrySpend(shells, pearls)) return false;
        PlayerPrefs.SetInt(Key(c), Count(c) + 1); PlayerPrefs.Save();
        Spawn(c, true, Count(c) - 1);
        AudioManager.Instance?.PlayFryBorn();
        return true;
    }

    void Spawn(Critter c, bool dropIn, int index)
    {
        var go = Instantiate(c.gameObject);
        go.name = c.name;
        var critter = go.GetComponent<ICritter>();
        if (critter != null) critter.Place(dropIn, index);
    }

    [ContextMenu("Test: remove all critters")]
    public void ResetAll() { foreach (var c in catalog) if (c != null) PlayerPrefs.DeleteKey(Key(c)); PlayerPrefs.Save(); }
}
