using System;
using UnityEngine;

// Content weights are recommendations for a future distribution pass and gallery curation ONLY.
// Never referenced by breeding, saving, RNG, rewards or the neural brain.
[CreateAssetMenu(menuName="FINPALS/Genetics/Offspring Content")]
public sealed class OffspringVisualContent : ScriptableObject
{
    [Serializable] public sealed class Swatch {public string name;public Color color;public int[] compatibleAccents;}
    [Serializable] public sealed class Tier {public string name;public int weight;}
    [Serializable] public sealed class Recipe
    {
        public string name,tier,specialSpecies;
        public bool hiddenDiscovery;
        public string parentHint; // Developer gallery only; never shown before discovery.
        public int body,secondary,fin,pattern,eye,effect;
        public FishGenome Genome(string species)
        {
            var g=FishGenetics.Founder(species,0);g.bodyColor=new FishAlleles(body,body);g.secondaryColor=new FishAlleles(secondary,secondary);
            g.finColor=new FishAlleles(fin,fin);g.pattern=new FishAlleles(pattern,pattern);g.eye=new FishAlleles(eye,eye);g.effect=new FishAlleles(effect,effect);
            g.specialSpecies=specialSpecies;g.rarity=FishGenetics.Classify(g);return g;
        }
    }
    public Swatch[] palettes;
    public Tier[] rarityWeights;
    public Recipe[] recipes;
    public int Compatible(int body,int accent)
    {
        if(palettes==null||body<0||body>=palettes.Length)return accent;
        var allowed=palettes[body].compatibleAccents;
        if(allowed==null||allowed.Length==0)return body;
        foreach(int id in allowed)if(id==accent)return accent;
        // Preserve saved alleles; choose an authored display accent deterministically, without RNG.
        return allowed[Math.Abs(accent)%allowed.Length];
    }
    public Color ColorFor(FishVisualGenes g,int layer)
    {
        if(layer==5)return Color.white;
        int index=layer<=1?g.bodyPalette:Compatible(g.bodyPalette,layer==3?g.finPalette:g.secondaryPalette);
        return palettes!=null&&index>=0&&index<palettes.Length?palettes[index].color:Color.white;
    }
}
