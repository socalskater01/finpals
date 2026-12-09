using System.Collections.Generic;
using UnityEngine;

// THE list of fish species (Assets/Resources/SpeciesRegistry.asset — select it to edit).
//   Common : sold in the Upgrades shop (FISH tab) and swimming on the title screen.
//   Dive   : never sold — they hatch from deep-sea eggs that diving fish bring home.
//   Rare   : never sold — they turn up in golden gift chests. Drop more rare fish prefabs
//            (with a FishSpecies on the root) into this list and gifts can give them.
// Saved tanks also look species up here, so every species you use must be in one of the lists.
[CreateAssetMenu(menuName = "Finpals/Species Registry", fileName = "SpeciesRegistry")]
public class SpeciesRegistry : ScriptableObject
{
    [Tooltip("Sold in the shop and shown on the title screen.")]
    public List<FishSpecies> common = new List<FishSpecies>();
    [Tooltip("Rare fish: only found in gift chests. Add more here!")]
    public List<FishSpecies> rare = new List<FishSpecies>();
    [Tooltip("Dive-only fish: only hatch from the deep-sea eggs divers bring home (Dives).")]
    public List<FishSpecies> dive = new List<FishSpecies>();

    static SpeciesRegistry cached;

    public static SpeciesRegistry Get()
    {
        if (cached == null) cached = Resources.Load<SpeciesRegistry>("SpeciesRegistry");
        return cached;
    }

    public FishSpecies Find(string id)
    {
        if (string.IsNullOrEmpty(id)) id = "goldfish";
        foreach (var s in common) if (s != null && s.id == id) return s;
        foreach (var s in rare) if (s != null && s.id == id) return s;
        foreach (var s in dive) if (s != null && s.id == id) return s;
        return null;
    }

    public bool IsRare(string id)
    {
        foreach (var s in rare) if (s != null && s.id == id) return true;
        return false;
    }
}
