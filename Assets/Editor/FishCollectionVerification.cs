using System;
using System.Linq;
using UnityEngine;

public static class FishCollectionVerification
{
    public static int Run(FishCollectionService service)
    {
        int checks=0;Action<bool,string> check=(ok,message)=>{checks++;if(!ok)throw new Exception("Collection: "+message);};
        var catalog=FishCollection.Catalog();var data=new FishCollectionSave();
        var rng=JsonUtility.ToJson(UnityEngine.Random.state);
        check(catalog.Count(e=>e.kind==FishCollectionKind.Species)==11,"11 species");
        foreach(string name in new[]{"Moonveil","Sunflare","Rosemoon","Auroraveil","Crownflare","Eclipseflare"})
            check(catalog.Count(e=>e.name==name&&e.kind==FishCollectionKind.Special)==1,"featured "+name);
        check(catalog.Where(e=>e.hidden).Select(e=>e.name).OrderBy(s=>s).SequenceEqual(new[]{"Auroraveil","Eclipseflare"}),"hidden entries");
        foreach(var entry in catalog)
        {
            var genes=entry.preview;string before=JsonUtility.ToJson(genes);
            FishCollection.Record(data,catalog,genes,FishDiscoveryOrigin.Bred,1000,false);
            check(data.discoveries.Any(d=>d.key==entry.key),"discovered "+entry.key);
            int count=data.discoveries.Count;
            FishCollection.Record(data,catalog,genes,FishDiscoveryOrigin.Acquired,9999,false);
            check(data.discoveries.Count==count,"idempotent "+entry.key);
            check(data.discoveries.First(d=>d.key==entry.key).firstRecordedUnixMs==1000,"first date stable");
            check(before==JsonUtility.ToJson(genes),"genetics untouched");
            var species=SpeciesRegistry.Get().Find(genes.baseSpecies);var source=species.GetComponent<SwimAnimation>().swimFrames[0];var visual=species.GetComponent<ModularFishVisual>();
            for(int stage=0;stage<3;stage++)check(visual.catalog.ForStage(stage).Find(genes.Visual,source)?.Complete(genes.Visual)==true,"stage preview art");
        }
        var rose=catalog.Single(e=>e.name=="Rosemoon");var moon=catalog.Single(e=>e.name=="Moonveil");
        check(!moon.Matches(rose.preview),"named Special does not unlock original family appearance");
        check(moon.Matches(moon.preview),"original family appearance remains collectible");
        var moonOnly=new FishCollectionSave();FishCollection.Record(moonOnly,catalog,moon.preview,FishDiscoveryOrigin.Bred,1000,false);
        check(moonOnly.discoveries.Count==2,"original Special has one featured entry plus base species, without duplicate look");
        string json=JsonUtility.ToJson(data);check(JsonUtility.ToJson(JsonUtility.FromJson<FishCollectionSave>(json))==json,"history JSON roundtrip");
        check(FishCollection.Origin(FishCreationSource.Newborn)==FishDiscoveryOrigin.Bred,"bred origin");
        check(FishCollection.Origin(FishCreationSource.PurchasedFish)==FishDiscoveryOrigin.Acquired,"purchase origin");
        check(FishCollection.Origin(FishCreationSource.GiftFish)==FishDiscoveryOrigin.Acquired,"gift origin");
        check(FishCollection.Origin(FishCreationSource.LoadedFish)==FishDiscoveryOrigin.Unknown,"legacy unknown origin");
        string tank=PlayerPrefs.GetString("pf_tank_v1","");string collection=PlayerPrefs.GetString(FishCollection.SaveKey,"");
        try
        {
            PlayerPrefs.SetString("pf_tank_v1","{\"fish\":[{\"species\":\"goldfish\",\"name\":\"Legacy\",\"hue\":0.2}]}");
            PlayerPrefs.DeleteKey(FishCollection.SaveKey);service.Reload();
            check(service.Data.discoveries.Any(d=>d.key=="species/goldfish"&&d.migrated&&d.origin==FishDiscoveryOrigin.Unknown),"legacy discovery migration");
            string migrated=PlayerPrefs.GetString(FishCollection.SaveKey);service.Reload();check(migrated==PlayerPrefs.GetString(FishCollection.SaveKey),"migration idempotent");
            PlayerPrefs.SetString(FishCollection.SaveKey,"{\"version\":99,\"discoveries\":[]}");service.Reload();
            foreach(var fish in FishController.All)service.Observe(fish);
            check(service.ReadOnly&&PlayerPrefs.GetString(FishCollection.SaveKey).Contains("99"),"future save preserved");
            PlayerPrefs.SetString(FishCollection.SaveKey,"broken json");service.Reload();
            check(service.ReadOnly&&PlayerPrefs.GetString(FishCollection.SaveKey)=="broken json","corrupt save preserved");
            PlayerPrefs.SetString(FishCollection.SaveKey,collection);service.Reload();service.DebugReset();
            check(service.Data.discoveries.Count==0,"debug reset");service.DebugComplete();
            check(service.Entries.All(e=>service.Data.discoveries.Any(d=>d.key==e.key)),"debug completion");
            check(rng==JsonUtility.ToJson(UnityEngine.Random.state),"observer RNG neutrality");
            var preview=TankSave.Spawn(new FishSave{species="goldfish",name="Preview",scale=1,genetics=FishGenetics.Founder("goldfish",0)},preview:true);
            service.DebugReset();service.Observe(preview);check(service.Data.discoveries.Count==0,"preview excluded");UnityEngine.Object.DestroyImmediate(preview.gameObject);
            int ownedBefore=service.Owned().Count;
            var acquired=TankSave.Spawn(new FishSave{species="goldfish",name="Acquired",scale=1,fishId="collection-acquisition-check",creationSource=FishCreationSource.PurchasedFish,genetics=FishGenetics.Founder("goldfish",0)});
            service.Observe(acquired,2000);var key=FishCollection.VariantKey(acquired.GetComponent<FishGeneticsComponent>().Export());
            check(service.Data.discoveries.Any(d=>d.key==key&&d.origin==FishDiscoveryOrigin.Acquired&&d.firstRecordedUnixMs==2000),"acquisition provenance");
            check(service.Owned().Count==ownedBefore+1,"owned count increments");
            UnityEngine.Object.DestroyImmediate(acquired.gameObject);
            check(service.Owned().Count==ownedBefore&&service.Data.discoveries.Any(d=>d.key==key),"discovery retained after fish leaves");
            service.Reload();check(service.Data.discoveries.Any(d=>d.key==key&&d.firstRecordedUnixMs==2000),"unowned discovery persists");
        }
        finally
        {
            PlayerPrefs.SetString("pf_tank_v1",tank);PlayerPrefs.SetString(FishCollection.SaveKey,collection);PlayerPrefs.Save();service.Reload();
        }
        return checks;
    }
}
