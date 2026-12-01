using System.Collections.Generic;
using UnityEngine;

// One chosen fish carried from the Hatchery into the Tank scene.
[System.Serializable]
public class FishSpec
{
    public string name;
    public Color color;       // goldfish: recoloured to this (Hatchery palette)
    public float boldSeed;    // 0..10
    public float socialSeed;  // 0..10
    public string species = "goldfish";   // FishSpecies id (prefab looked up in FishShop's catalog)
    public float hueShift;    // other species keep their natural colours, give or take this

    public FishSpec() { }
    public FishSpec(string name, Color color, float boldSeed, float socialSeed)
    {
        this.name = name; this.color = color; this.boldSeed = boldSeed; this.socialSeed = socialSeed;
    }
}

// Static holder that survives a scene load within a play session (statics persist
// until the play session ends / domain reload). The Hatchery fills StartingPair;
// the Tank's FishSpawner reads it. (A future "load saved tank" path can set this
// too, then skip straight to the Tank scene.)
public static class GameData
{
    public static readonly List<FishSpec> StartingPair = new List<FishSpec>();

    public static bool HasPair => StartingPair.Count >= 2;

    public static void SetPair(FishSpec a, FishSpec b)
    {
        StartingPair.Clear();
        StartingPair.Add(a);
        StartingPair.Add(b);
    }

    public static void Clear() => StartingPair.Clear();
}
