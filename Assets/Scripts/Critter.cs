using UnityEngine;

// A helper creature you can buy (the algae-eating snail, ...). On the ROOT of its prefab; its
// shop name, pictures and price are in the "Shop" section, and it's listed in CritterManager's
// catalog to be sold under FISH in the Upgrades menu. You can own up to `maxCount` of it.
public class Critter : ShopItem
{
    [Header("Critter")]
    [Min(1)] public int maxCount = 3;
    public FishRarity rarity = FishRarity.Normal;     // TIDAL pets (the orca) only come with Sheldon, now and then
    public override FishRarity ShopRarity => rarity;
}

// A critter's own behaviour script: CritterManager calls Place when it puts one in the tank.
// index = which one of its kind this is (0, 1, 2...), e.g. to give each starfish its own colour.
public interface ICritter
{
    void Place(bool dropIn, int index);
}
