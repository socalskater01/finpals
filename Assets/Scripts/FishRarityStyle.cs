using UnityEngine;

// Display only. Never classifies, changes or rolls genetics.
public static class FishRarityStyle
{
    // The five tiers, the same words and colours everywhere (fish, shops, cosmetics, toys, effects):
    // Common grey, Uncommon mint, Rare lilac, Ultra Rare gold, Mythic pink, and TIDAL: a rolling ocean
    // wave (deep blue <-> aqua with a white foam crest) - the only tier that moves (TidalShimmer).
    // (FishRarity.Special = MYTHIC)
    public static readonly Color Mythic = new Color(1f, 0.45f, 0.85f, 1f);
    public static readonly Color TidalBlue = new Color32(0x1E, 0x6F, 0xD9, 0xFF), TidalAqua = new Color32(0x35, 0xE0, 0xD8, 0xFF),
        TidalFoam = new Color32(0xE8, 0xFF, 0xFF, 0xFF);
    public const float TidalWave = 2.6f;          // seconds between foam crests

    // the Tidal colour right now; `along` (0..1) = how far along the card the point is (the crest travels)
    public static Color Tidal(float time, float along = 0f)
    {
        Color c = Color.Lerp(TidalBlue, TidalAqua, 0.5f + 0.5f * Mathf.Sin(time * 1.3f + along * 2f));
        float phase = Mathf.Repeat(time / TidalWave, 1f) * 1.6f - 0.3f;       // the crest sweeps -0.3 .. 1.3
        float foam = Mathf.Clamp01(1f - Mathf.Abs(phase - along) / 0.22f);
        return Color.Lerp(c, TidalFoam, foam * 0.85f);
    }
    public static float TidalCrest(float time) => Mathf.Repeat(time / TidalWave, 1f) * 1.6f - 0.3f;
    public static string Label(FishRarity rarity) => rarity == FishRarity.Normal ? "Common" :
        rarity == FishRarity.Uncommon ? "Uncommon" : rarity == FishRarity.Rare ? "Rare" :
        rarity == FishRarity.UltraRare ? "Ultra Rare" : rarity == FishRarity.Tidal ? "Tidal" : "Mythic";
    public static bool Coloured(FishRarity rarity) => rarity >= FishRarity.Uncommon;   // common stays plain
    public static Color Accent(FishRarity rarity)
    {
        var theme = FinpalsUITheme.Current;
        switch (rarity)
        {
            case FishRarity.Tidal: return Tidal(Time.unscaledTime);
            case FishRarity.Special: return Mythic;
            case FishRarity.UltraRare: return theme.Gold;
            case FishRarity.Rare: return theme.Lilac;
            case FishRarity.Uncommon: return theme.Mint;
            default: return theme.TextSecondary;
        }
    }
}
