using UnityEngine;

// What kind of fish this is. On the ROOT of every fish prefab (one prefab per species: its
// own swim / tilt / far-back frames on SwimAnimation). Shop fields (name, description,
// pictures, shell / pearl price of one fish) are in the "Shop" section; list the prefab in
// FishShop's catalog to sell it under FISH in the Upgrades menu. Fry are clones of their
// mum, so they're the same species; only fish of the same species pair up to breed.
[DisallowMultipleComponent]
public class FishSpecies : ShopItem
{
    [Header("Species")]
    [Range(0f, 1f)] public float baseHue = 0.055f;  // the art's main colour (card / roster accents)
    public Sprite cardIcon;                         // fits the fish card & roster (43 x 27); null = swim frame
    public Sprite miniIcon;                         // the slider knob on the card (15 x 9); null = goldfish mini
    public string[] names = { "finn", "coral", "pip", "nemo", "luna", "koi" };
    [Tooltip("Each new one comes in a random vivid colour (e.g. the Rainbow Seahorse).")]
    public bool randomColour;

    // the species' tier in the shop (display only: Common / Uncommon / Rare)
    public override FishRarity ShopRarity => FishShopCatalog.AdultTier(id);

    // give a brand new fish of this species its look (random colour species get theirs here)
    public static void NewLook(GameObject fish, float naturalVariation = 0.025f)
    {
        var sp = fish.GetComponent<FishSpecies>();
        var rc = fish.GetComponent<FishRecolor>();
        if (rc == null) return;
        if (sp != null && sp.randomColour) { rc.saturation = Random.Range(1.0f, 1.3f); rc.SetHue(Random.value); }
        else if (naturalVariation > 0f) rc.SetHue(Random.Range(-naturalVariation, naturalVariation));
    }

    public static string DisplayName(Component fish)
    {
        var s = fish != null ? fish.GetComponent<FishSpecies>() : null;
        return s != null ? s.displayName : "Goldfish";
    }

    public static string IdOf(Component fish)
    {
        var s = fish != null ? fish.GetComponent<FishSpecies>() : null;
        return s != null ? s.id : "goldfish";
    }
}
