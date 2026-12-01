using UnityEngine;

// Legacy founders store a relative hue shift, not the species' absolute body hue.
// Preserve their original art; never rewrite their saved/inheritable alleles.
public static class FishVisualSelection
{
    public static bool IsLegacyFounder(FishGenome g)
    {
        if(g==null||!g.IsValid||g.generation!=0||g.mutations!=0||g.rarity!=FishRarity.Normal||!string.IsNullOrEmpty(g.specialSpecies))return false;
        int c=g.bodyColor.maternal;
        return g.bodyColor.paternal==c&&g.secondaryColor.maternal==c&&g.secondaryColor.paternal==c&&g.finColor.maternal==c&&g.finColor.paternal==c&&
            g.pattern.maternal==0&&g.pattern.paternal==0&&g.eye.maternal==0&&g.eye.paternal==0&&g.effect.maternal==0&&g.effect.paternal==0;
    }
}
