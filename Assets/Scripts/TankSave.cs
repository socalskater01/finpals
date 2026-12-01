using System.Collections.Generic;
using UnityEngine;

// Saves your tank's fish (species, name, colour, needs, traits, trust, age, what you've
// discovered about them, where they were) so they're still there next time: the title screen
// shows them swimming and CONTINUE carries on. Props, auras, shells and pearls already save
// themselves. Stored as JSON in PlayerPrefs.
[System.Serializable]
public class FishSave
{
    public string fishId, motherId, fatherId;
    public long createdAtUnixMs;
    public FishCreationSource creationSource;
    public FishExperienceSave experiences;
    public FishGenome genetics;
    public string species, name;
    public float hue, sat = 1f, bri = 1f, scale = 1f;
    public float hunger, energy, stress, curiosity, bold, social, trust, growth, x, y;
    public int stage;
    public bool sawDart, sawFollow, sawReefVisit, sawEat, sawRest, sawStress, sawTrust, isParent;
}

[System.Serializable]
public class TankSaveData
{
    // Missing in legacy JSON (0); new writes explicitly use CurrentSchemaVersion.
    public int schemaVersion;
    public GeneticsRandomSave geneticsRandom;
    public List<FishSave> fish = new List<FishSave>();
}

public static class TankSave
{
    public const int CurrentSchemaVersion = 4;
    const string KEY = "pf_tank_v1";

    public static TankSaveData Load()
    {
        string json = PlayerPrefs.GetString(KEY, "");
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<TankSaveData>(json); }
        catch { return null; }
    }

    public static bool HasSave { get { var d = Load(); return d != null && d.fish != null && d.fish.Count > 0; } }

    public static void Save()
    {
        if (FishController.All.Count == 0) return;             // never overwrite a tank with nothing
        var data = new TankSaveData { schemaVersion = CurrentSchemaVersion };
        foreach (var f in FishController.All)
        {
            if (f == null) continue;
            var saved = Capture(f);
            if (saved != null) data.fish.Add(saved);
        }
        if (data.fish.Count == 0) return; // A title-screen preview must never replace the save.
        data.geneticsRandom = FishBreedingGenetics.Capture();
        PlayerPrefs.SetString(KEY, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    public static void Clear() { PlayerPrefs.DeleteKey(KEY); FishBreedingGenetics.ResetSession(); PlayerPrefs.Save(); }

    public static FishSave Capture(FishController f)
    {
        var identity = FishIdentity.EnsurePersistent(f);
        if (identity == null) return null;
        var st = f.State; var rc = f.GetComponent<FishRecolor>();
        var p = f.transform.position;
        return new FishSave
        {
            fishId = identity.Id, createdAtUnixMs = identity.CreatedAtUnixMs,
            experiences = f.GetComponent<FishMemoryComponent>()?.Export(),
            genetics = FishGeneticsComponent.Ensure(f).Export(),
            motherId = identity.MotherId, fatherId = identity.FatherId, creationSource = identity.CreationSource,
            species = FishSpecies.IdOf(f), name = st.fishName,
            hue = rc != null ? rc.hueShift : 0f, sat = rc != null ? rc.saturation : 1f, bri = rc != null ? rc.brightness : 1f,
            scale = Mathf.Abs(f.transform.localScale.y),
            hunger = st.hunger, energy = st.energy, stress = st.stress, curiosity = st.curiosity,
            bold = st.bold, social = st.social, trust = st.trust, growth = st.growth, stage = st.stage,
            x = p.x, y = p.y,
            sawDart = st.sawDart, sawFollow = st.sawFollow, sawReefVisit = st.sawReefVisit, sawEat = st.sawEat,
            sawRest = st.sawRest, sawStress = st.sawStress, sawTrust = st.sawTrust, isParent = st.isParent,
        };
    }

    // Bring a saved fish back (at `at`, or where it was).
    public static FishController Spawn(FishSave s, Vector2? at = null, bool preview = false)
    {
        if (s == null) return null;
        var reg = SpeciesRegistry.Get();
        var sp = reg != null ? reg.Find(s.species) : null;
        if (sp == null && reg != null) sp = reg.Find("goldfish");
        if (sp == null) return null;
        var go = Object.Instantiate(sp.gameObject, at ?? new Vector2(s.x, s.y), Quaternion.identity);
        var identity = FishIdentity.GetOrAdd(go.transform);
        if (preview) identity.InitializePreview();
        else identity.Restore(s);
        go.name = "Fish (" + s.name + ")";
        go.transform.localScale = new Vector3(s.scale, s.scale, 1f);
        var rc = go.GetComponent<FishRecolor>();
        if (rc != null) { rc.hueShift = s.hue; rc.saturation = s.sat; rc.brightness = s.bri; rc.Apply(); }
        FishGeneticsComponent.Ensure(go.transform).Restore(s.genetics);
        var st = go.GetComponent<FishState>();
        if (st != null) st.Restore(s);
        return go.GetComponent<FishController>();
    }
}
