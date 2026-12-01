using System;
using UnityEngine;

public enum FishVisualLayer { BaseBody, BodyColor, SecondaryColor, Fins, Pattern, Eyes, Glow }

[CreateAssetMenu(menuName="FINPALS/Genetics/Visual Catalog")]
public sealed class FishVisualCatalog : ScriptableObject
{
    [Serializable] public sealed class Frame
    {
        public string baseSpecies, specialSpecies;
        [Tooltip("Exact existing swim/tilt/turn/depth sprite that selects this authored frame.")]
        public Sprite source;
        [Tooltip("Optional gene filters; -1 matches any variant. More specific matches win.")]
        public int pattern=-1, eye=-1, effect=-1;
        public int secondaryPalette=-1,finPalette=-1;
        public int bodyPalette=-1; // Visual subvariants use existing saved alleles, never new genetics.
        [Tooltip("Optional complete rare-species frame; replaces all modular layers for this frame.")]
        public Sprite fullOverride;
        [Tooltip("Seven entries in FishVisualLayer order, aligned pivot/PPU/size. Null layers are hidden.")]
        public Sprite[] layers=new Sprite[7];
        [Tooltip("Optional independent authored variants; null arrays keep the original frame-layer behavior.")]
        public Sprite[] patternVariants,eyeVariants,effectVariants;
        // Content integrity distinguishes intentionally empty art from deleted sprite references.
        public bool integrityRecorded,expectsOverride;
        public int expectedLayers,expectedPatterns,expectedEyes,expectedEffects;
        public void RecordIntegrity()
        {
            integrityRecorded=true;expectsOverride=fullOverride!=null;
            expectedLayers=Mask(layers);expectedPatterns=Mask(patternVariants);expectedEyes=Mask(eyeVariants);expectedEffects=Mask(effectVariants);
        }
        static int Mask(Sprite[] sprites){int mask=0;if(sprites!=null)for(int i=0;i<sprites.Length;i++)if(sprites[i]!=null)mask|=1<<i;return mask;}
        static bool Present(Sprite[] sprites,int mask,int index)=>index>=0&&index<31&&((mask&(1<<index))==0||(sprites!=null&&index<sprites.Length&&sprites[index]!=null));
        public bool Complete(FishVisualGenes g)
        {
            if(!integrityRecorded)return false;
            if(expectsOverride)return fullOverride!=null;
            for(int i=0;i<4;i++)if(!Present(layers,expectedLayers,i))return false;
            return Present(patternVariants,expectedPatterns,(int)g.pattern)&&Present(eyeVariants,expectedEyes,(int)g.eye)&&Present(effectVariants,expectedEffects,(int)g.effect);
        }
    }
    public Frame[] frames=Array.Empty<Frame>();
    public OffspringVisualContent content;
    [Tooltip("Optional authored native-pixel stage catalogs. Missing stages retain this catalog. Elder uses Adult art.")]
    public FishVisualCatalog fry,juvenile;
    public FishVisualCatalog ForStage(int stage)=>stage<=0&&fry!=null?fry:stage==1&&juvenile!=null?juvenile:this;
    public Sprite LayerSprite(Frame frame,int layer,FishVisualGenes genes)
    {
        var variants=layer==4?frame.patternVariants:layer==5?frame.eyeVariants:layer==6?frame.effectVariants:null;
        int index=layer==4?(int)genes.pattern:layer==5?(int)genes.eye:(int)genes.effect;
        if(variants!=null&&variants.Length>index)return variants[index];
        return frame.layers!=null&&layer<frame.layers.Length?frame.layers[layer]:null;
    }
    public Frame Find(FishVisualGenes genes,Sprite source)
    {
        Frame best=null;int bestScore=-1;
        if(frames==null)return null;
        foreach(var f in frames)
        {
            if(f==null||f.source!=source||f.baseSpecies!=genes.baseSpecies)continue;
            bool special=!string.IsNullOrEmpty(f.specialSpecies);
            if(special&&f.specialSpecies!=genes.specialSpecies)continue;
            if(f.pattern>=0&&f.pattern!=(int)genes.pattern||f.eye>=0&&f.eye!=(int)genes.eye||f.effect>=0&&f.effect!=(int)genes.effect)continue;
            if(f.bodyPalette>=0&&f.bodyPalette!=genes.bodyPalette||f.secondaryPalette>=0&&f.secondaryPalette!=genes.secondaryPalette||f.finPalette>=0&&f.finPalette!=genes.finPalette)continue;
            int score=(f.secondaryPalette>=0?1:0)+(f.finPalette>=0?1:0)+(f.bodyPalette>=0?1:0)+(special?8:0)+(f.pattern>=0?1:0)+(f.eye>=0?1:0)+(f.effect>=0?1:0);
            if(score>bestScore){best=f;bestScore=score;}
        }
        return best;
    }
}
