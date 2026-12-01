using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Curated acquisitions, separate from breeding odds and RNG. No mutation rolls.
public static class FishShopCatalog
{
    public const string StockKey="pf_shop_special_v1";
    public static int Week(DateTimeOffset utc)=>(int)((utc.ToUnixTimeSeconds()/86400+3)/7);
    public static int CurrentWeek=>Week(DateTimeOffset.UtcNow);
    public static bool Available(FishShopOffer offer)=>offer!=null&&(!offer.Limited||
        offer.Rotation==CurrentWeek&&PlayerPrefs.GetInt(StockKey,-1)<offer.Rotation);
    public static void Consume(FishShopOffer offer){if(offer.Limited)PlayerPrefs.SetInt(StockKey,offer.Rotation);}
    public static void Price(FishRarity rarity,int stage,out int shells,out int pearls)
    {
        if(stage!=0&&rarity>FishRarity.Rare)throw new ArgumentException("Premium fish are Fry only");
        shells=(stage==0?new[]{150,300,650,1200,2500}:new[]{250,500,900})[(int)rarity];
        pearls=rarity==FishRarity.Rare?1:rarity==FishRarity.UltraRare?3:rarity==FishRarity.Special?6:0;
    }
    public static FishRarity AdultTier(string id)=>id=="lionfish"||id=="seadragon"||id=="gildfin"?FishRarity.Rare:
        id=="seahorse"||id=="discus"||id=="pufferfish"||id=="pygmy"?FishRarity.Uncommon:FishRarity.Normal;
    static FishGenome Standard(FishSpecies species,FishRarity tier)
    {
        int body=species.id=="goldfish"?0:species.id=="clownfish"?1:species.id=="angelfish"?6:species.id=="betta"?5:
            species.id=="discus"?8:species.id=="pygmy"?2:species.id=="seadragon"?10:species.id=="gildfin"?12:9;
        var g=FishGenetics.Founder(species.id,0);
        g.bodyColor=new FishAlleles(body,body);g.secondaryColor=new FishAlleles(8,8);g.finColor=new FishAlleles(body,body);
        // Distinct from the legacy mono-color founder signature, including cyan species.
        if(body==8)g.finColor=new FishAlleles(6,6);
        if(tier==FishRarity.Uncommon)g.eye=new FishAlleles(1,1);
        if(tier==FishRarity.Rare)g.pattern=new FishAlleles(4,4);
        g.rarity=FishGenetics.Classify(g);return g;
    }
    public static List<FishShopOffer> Build(Transform parent,int week)
    {
        var result=new List<FishShopOffer>();var registry=SpeciesRegistry.Get();
        foreach(var species in registry.common.Concat(registry.rare).Where(x=>x!=null))
        {
            var genes=Standard(species,AdultTier(species.id));
            Add(result,parent,species,genes,2,species.displayName,week);
            Add(result,parent,species,genes,0,species.displayName,week);
        }
        var goldfish=registry.Find("goldfish");var content=goldfish.GetComponent<ModularFishVisual>().catalog.content;
        foreach(var recipe in content.recipes.Where(r=>!r.hiddenDiscovery&&string.IsNullOrEmpty(r.specialSpecies)&&r.Genome("goldfish").rarity==FishRarity.UltraRare).Take(2))
            Add(result,parent,goldfish,recipe.Genome("goldfish"),0,recipe.name,week);
        var specials=content.recipes.Where(r=>!r.hiddenDiscovery&&!string.IsNullOrEmpty(r.specialSpecies)).ToArray();
        if(specials.Length>0){var recipe=specials[(week%specials.Length+specials.Length)%specials.Length];Add(result,parent,goldfish,recipe.Genome("goldfish"),0,recipe.name,week);}
        return result;
    }
    static void Add(List<FishShopOffer> list,Transform parent,FishSpecies species,FishGenome genes,int stage,string name,int week)
    {
        var go=new GameObject("Shop offer: "+name);go.SetActive(false);go.transform.SetParent(parent,false);
        var offer=go.AddComponent<FishShopOffer>();offer.Configure(species,genes,stage,name,week);list.Add(offer);
    }
}
