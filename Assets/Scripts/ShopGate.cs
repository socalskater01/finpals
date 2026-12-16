// Is a decoration / critter in the Upgrades shop right now?
//   - OLIVE's wares (plants, toys, the cleaner shrimp) are only sold by her; once you own one it's
//     listed so you can move it like any other prop.
//   - Seasonal decor (snowman, blossom tree, beach pail, pumpkin) is only listed in its season,
//     unless you already own it.
public static class ShopGate
{
    public static bool Listed(ShopItem item)
    {
        if (item == null) return false;
        if (Owns(item)) return true;
        if (item.soldByOlive) return false;
        if (item is Decoration sd && sd.souvenir) return false;
        if (item.ShopRarity == FishRarity.Tidal) return MerchantStock.VisitingTidal == item;   // only while Sheldon has it
        var d = item as Decoration;
        if (d != null && d.seasonOnly >= 0 && d.seasonOnly != FishCosmetic.CurrentSeason) return false;
        return true;
    }

    public static bool Owns(ShopItem item)
    {
        var d = item as Decoration;
        if (d != null) return DecorationManager.Instance != null && DecorationManager.Instance.Owned(d);
        var c = item as Critter;
        if (c != null) return CritterManager.Instance != null && CritterManager.Instance.Count(c) > 0;
        return false;
    }
}
