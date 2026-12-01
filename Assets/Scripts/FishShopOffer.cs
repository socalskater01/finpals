using UnityEngine;

// Runtime catalog entry, never a fish/prefab/identity. Genes are copied on acquisition.
public sealed class FishShopOffer : ShopItem
{
    public FishSpecies Species {get;private set;}
    public int Stage {get;private set;}
    public int Rotation {get;private set;}
    FishGenome genes;
    public FishGenome Genes=>genes.Copy();
    public FishRarity Rarity=>genes.rarity;
    public bool Limited=>Rarity==FishRarity.Special;
    public int CountInTank()
    {
        int count=0;var a=genes.Visual;
        foreach(var fish in FishController.All)
        {
            if(fish==null)continue;
            var genetics=fish.GetComponent<FishGeneticsComponent>();
            if(genetics==null||!genetics.TryGetVisual(out var b))continue;
            if(a.baseSpecies==b.baseSpecies&&(a.specialSpecies??"")==(b.specialSpecies??"")&&a.bodyPalette==b.bodyPalette&&
                a.secondaryPalette==b.secondaryPalette&&a.finPalette==b.finPalette&&a.pattern==b.pattern&&a.eye==b.eye&&a.effect==b.effect)count++;
        }
        return count;
    }
    public string RarityLabel=>Rarity==FishRarity.Normal?"Common":Rarity==FishRarity.UltraRare?"Ultra-Rare":Rarity.ToString();
    public override Sprite ShopIcon=>Species!=null?Species.ShopIcon:null;
    public void Configure(FishSpecies species,FishGenome genome,int stage,string label,int rotation)
    {
        Species=species;genes=genome.Copy();Stage=stage;Rotation=rotation;
        id="offer_"+species.id+"_"+stage+"_"+label;displayName=label+(stage==0?" Fry":"");
        FishShopCatalog.Price(genome.rarity,stage,out shellCost,out pearlCost);
        description=RarityLabel+" "+(stage==0?"fry":"adult")+". The appearance shown is yours to keep."+(Limited?" One per weekly rotation. Rotates Monday UTC.":"");
    }
}
