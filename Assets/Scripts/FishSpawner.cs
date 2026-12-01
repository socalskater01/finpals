using UnityEngine;

// Fills the tank on Start:
//   a NEW pair was picked on the title screen  -> a fresh tank with that pair (old save cleared)
//   otherwise, a saved tank exists             -> your fish, back as they were (CONTINUE)
//   neither (e.g. Play pressed on the Tank scene with no save) -> two default goldfish
public class FishSpawner : MonoBehaviour
{
    [Header("Prefab")]
    public GameObject fishPrefab;

    [Header("Spawn positions")]
    public Vector2 posA = new Vector2(-2f, 1f);
    public Vector2 posB = new Vector2(2f, -0.5f);

    void Start()
    {
        if (fishPrefab == null)
        {
            Debug.LogError("[FishSpawner] fishPrefab not assigned.");
            return;
        }

        if (GameData.HasPair)
        {
            TankSave.Clear();                                   // a brand new tank
            Spawn(GameData.StartingPair[0], posA);
            Spawn(GameData.StartingPair[1], posB);
            GameData.Clear();                                   // used: CONTINUE later loads the save
            FishProductionGrowth.PrepareSave();TankSave.Save();
            return;
        }
        var saved = TankSave.Load();
        if (saved != null && saved.fish != null && saved.fish.Count > 0)
        {
            foreach (var s in saved.fish) TankSave.Spawn(s);
        }
        else
        {
            // Fallback defaults (Play-directly-on-Tank) — two distinct hues.
            Spawn(new FishSpec("mira", Hex("#FF8C1A"), 5f, 5f), posA);   // orange
            Spawn(new FishSpec("bolt", Hex("#35C7E6"), 5f, 5f), posB);   // cyan
        }
    }

    void Spawn(FishSpec spec, Vector2 pos)
    {
        bool gold = string.IsNullOrEmpty(spec.species) || spec.species == "goldfish";
        var go = Instantiate(PrefabFor(spec.species), pos, Quaternion.identity);
        FishIdentity.GetOrAdd(go.transform).InitializeNew(FishCreationSource.StartingFish);
        go.name = "Fish (" + spec.name + ")";

        var rc = go.GetComponent<FishRecolor>();
        if (rc != null && gold) rc.SetFromColor(spec.color);      // goldfish: hue-shift to the chosen colour
        else if (rc != null) rc.SetHue(spec.hueShift);            // other species: natural colours
        else { var sr = go.GetComponent<SpriteRenderer>(); if (sr != null) sr.color = spec.color; }

        var st = go.GetComponent<FishState>();
        if (st != null) st.SetupInitial(spec.name, spec.boldSeed, spec.socialSeed);
    }

    // the species' prefab from the fish shop's list (falls back to the goldfish prefab)
    GameObject PrefabFor(string species)
    {
        var reg = SpeciesRegistry.Get();
        var sp = reg != null ? reg.Find(species) : null;
        return sp != null ? sp.gameObject : fishPrefab;
    }

    static Color Hex(string h) { Color c; ColorUtility.TryParseHtmlString(h, out c); return c; }
}
