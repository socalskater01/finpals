using System;
using UnityEngine;

// Append-only allele IDs are sprite-layer keys, not neural inputs or gameplay stats.
public enum FishRarity { Normal, Uncommon, Rare, UltraRare, Special, Tidal }   // Special = MYTHIC; Tidal = above mythic (items only, never genes)
public enum FishPattern { Plain, Stripes, Spots, Bands, Marble, Speckle, Mosaic, Constellation }
public enum FishEye { Standard, Round, Bright, Star }
public enum FishEffect { None, SoftGlow, Iridescent, Starlight }

[Serializable]
public struct FishAlleles
{
    public int maternal, paternal;
    public FishAlleles(int a, int b) { maternal=a; paternal=b; }
    // Fixed dominance order; both alleles remain inheritable.
    public int Expressed => Math.Max(maternal,paternal);
    public bool Carries(int value) => maternal==value || paternal==value;
}

[Serializable]
public sealed class FishGenome
{
    public int version=1, generation, mutations;
    public string baseSpecies, specialSpecies;
    public FishAlleles bodyColor, secondaryColor, finColor, pattern, eye, effect;
    public FishRarity rarity;
    public FishGenome Copy() => (FishGenome)MemberwiseClone();
    public bool IsValid => version==1 && !string.IsNullOrEmpty(baseSpecies) && generation>=0 &&
        Valid(bodyColor,16)&&Valid(secondaryColor,16)&&Valid(finColor,16)&&Valid(pattern,8)&&Valid(eye,4)&&Valid(effect,4);
    static bool Valid(FishAlleles a,int n) => a.maternal>=0&&a.maternal<n&&a.paternal>=0&&a.paternal<n;
    public FishVisualGenes Visual => new FishVisualGenes {
        baseSpecies=baseSpecies,specialSpecies=specialSpecies,bodyPalette=bodyColor.Expressed,
        secondaryPalette=secondaryColor.Expressed,finPalette=finColor.Expressed,
        pattern=(FishPattern)pattern.Expressed,eye=(FishEye)eye.Expressed,effect=(FishEffect)effect.Expressed };
}

[Serializable]
public struct FishVisualGenes
{
    public string baseSpecies, specialSpecies;
    public int bodyPalette, secondaryPalette, finPalette;
    public FishPattern pattern;
    public FishEye eye;
    public FishEffect effect;
}

public static class FishGenetics
{
    // 16 palette IDs x 3 independent layers x 8 patterns x 4 eyes x 4 effects = 524,288 recipes per base species.
    // v1 palette: 0 amber, 1 coral, 2 rose, 3 magenta, 4 violet, 5 indigo, 6 blue, 7 azure,
    // 8 cyan, 9 teal, 10 green, 11 lime, 12 gold, 13 pearl, 14 midnight, 15 opal.
    public static FishGenome Founder(string species,float hue)
    {
        int color=Mathf.FloorToInt(Mathf.Repeat(hue,1)*12)%12;
        return new FishGenome {baseSpecies=string.IsNullOrEmpty(species)?"goldfish":species,
            bodyColor=new FishAlleles(color,color),secondaryColor=new FishAlleles(color,color),finColor=new FishAlleles(color,color)};
    }
    public static FishGenome Breed(FishGenome mother,FishGenome father,ref GeneticsRandom rng)
    {
        if(mother==null||father==null||!mother.IsValid||!father.IsValid)throw new ArgumentException("Valid parent genomes required");
        if(mother.baseSpecies!=father.baseSpecies)throw new ArgumentException("Existing breeding requires the same base species");
        var child=new FishGenome {baseSpecies=mother.baseSpecies,generation=checked(Math.Max(mother.generation,father.generation)+1)};
        child.bodyColor=Inherit(mother.bodyColor,father.bodyColor,16,200,ref rng,ref child.mutations);
        child.secondaryColor=Inherit(mother.secondaryColor,father.secondaryColor,16,200,ref rng,ref child.mutations);
        child.finColor=Inherit(mother.finColor,father.finColor,16,200,ref rng,ref child.mutations);
        child.pattern=Inherit(mother.pattern,father.pattern,8,100,ref rng,ref child.mutations);
        child.eye=Inherit(mother.eye,father.eye,4,100,ref rng,ref child.mutations);
        child.effect=Inherit(mother.effect,father.effect,4,50,ref rng,ref child.mutations);
        // Provisional cosmetic species recipes. Never changes FishSpecies, prefab, capabilities or AI.
        // Symmetric parent conditions, checked before the rare roll. Stable IDs can later map to art.
        if(child.baseSpecies=="goldfish" && Pair(mother.pattern,father.pattern,2,3) &&
            (mother.effect.Carries(1)||father.effect.Carries(1)) && rng.Next(10000)<100)
            child.specialSpecies="goldfish_moonveil";
        else if(child.baseSpecies=="goldfish" && Pair(mother.bodyColor,father.bodyColor,0,12) &&
            (mother.pattern.Carries(4)||father.pattern.Carries(4)) && rng.Next(10000)<100)
            child.specialSpecies="goldfish_sunflare";
        child.rarity=Classify(child);
        return child;
    }
    static bool Pair(FishAlleles a,FishAlleles b,int x,int y) => a.Carries(x)&&b.Carries(y)||a.Carries(y)&&b.Carries(x);
    static FishAlleles Inherit(FishAlleles a,FishAlleles b,int count,int mutationBasisPoints,ref GeneticsRandom rng,ref int mutations)
    {
        int x=rng.Next(2)==0?a.maternal:a.paternal,y=rng.Next(2)==0?b.maternal:b.paternal;
        return new FishAlleles(Mutate(x,count,mutationBasisPoints,ref rng,ref mutations),Mutate(y,count,mutationBasisPoints,ref rng,ref mutations));
    }
    static int Mutate(int value,int count,int chance,ref GeneticsRandom rng,ref int mutations)
    {
        if(rng.Next(10000)>=chance)return value;
        mutations++;return (value+1+rng.Next(count-1))%count;
    }
    public static FishRarity Classify(FishGenome g)
    {
        if(!string.IsNullOrEmpty(g.specialSpecies))return FishRarity.Special;
        if(g.effect.Expressed>=2)return FishRarity.UltraRare;
        if(g.pattern.Expressed>=4||g.effect.Expressed==1)return FishRarity.Rare;
        if(g.pattern.Expressed>0||g.eye.Expressed>0||g.bodyColor.Expressed>=12||g.secondaryColor.Expressed>=12||g.finColor.Expressed>=12)return FishRarity.Uncommon;
        return FishRarity.Normal;
    }
}
