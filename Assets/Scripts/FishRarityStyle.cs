using UnityEngine;

// Display only. Never classifies, changes or rolls genetics.
public static class FishRarityStyle
{
    public static string Label(FishRarity rarity) => rarity == FishRarity.Normal ? "Common" :
        rarity == FishRarity.UltraRare ? "Ultra-Rare" : rarity.ToString();
    public static Color Accent(FishRarity rarity)
    {
        var theme = FinpalsUITheme.Current;
        switch (rarity)
        {
            case FishRarity.Special: return theme.Turquoise;
            case FishRarity.UltraRare: return theme.Gold;
            case FishRarity.Rare: return theme.Lilac;
            case FishRarity.Uncommon: return theme.Mint;
            default: return theme.TextSecondary;
        }
    }
}
