using UnityEngine;

// A helper creature you can buy (the algae-eating snail, ...). On the ROOT of its prefab; its
// shop name, pictures and price are in the "Shop" section, and it's listed in CritterManager's
// catalog to be sold under FISH in the Upgrades menu. You can own up to `maxCount` of it.
public class Critter : ShopItem
{
    [Header("Critter")]
    [Min(1)] public int maxCount = 3;
}
