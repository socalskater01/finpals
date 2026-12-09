using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum FishDiscoveryOrigin { Unknown, Acquired, Bred }
public enum FishCollectionKind { Species, Variant, Special }
[Serializable] public sealed class FishDiscovery
{
    public string key;
    public long firstRecordedUnixMs;
    public bool migrated;
    public FishDiscoveryOrigin origin;
    public FishGenome appearance;
}
[Serializable] public sealed class FishCollectionSave
{
    public int version=1;
    public List<FishDiscovery> discoveries=new List<FishDiscovery>();
    public bool Add(string key,FishGenome genome,FishDiscoveryOrigin origin,long date,bool migrated)
    {
        if(discoveries.Any(d=>d!=null&&d.key==key))return false;
        discoveries.Add(new FishDiscovery{key=key,appearance=genome.Copy(),origin=origin,firstRecordedUnixMs=date,migrated=migrated});return true;
    }
}
public sealed class FishCollectionEntry
{
    public string key,name,species,hint;
    public FishCollectionKind kind;
    public FishGenome preview;
    public bool hidden;
    public string[] excludedLooks;
    public bool Matches(FishGenome g)=>g!=null&&g.IsValid&&(kind==FishCollectionKind.Species?g.baseSpecies==species:
        key.StartsWith("family/")?key=="family/"+g.specialSpecies&&!(excludedLooks?.Contains(FishCollection.VariantKey(g))??false):key==FishCollection.VariantKey(g));
}

// Account-level discovery history lives beside pf_tank_v1. Never rewrites a fish or the tank save.
public static class FishCollection
{
    public const string SaveKey="pf_collection_v1";
    public static FishGenome SavedAppearance(FishSave fish)
    {
        // Unity may materialize an empty nested genome for absent legacy JSON fields.
        var g=fish.genetics;
        if(g==null||(string.IsNullOrEmpty(g.baseSpecies)&&g.version<=1))return FishGenetics.Founder(fish.species,fish.hue);
        return g.IsValid?g:null;
    }
    public static string VariantKey(FishGenome g)
    {
        var v=g.Visual;return "look/"+v.baseSpecies+"/"+(v.specialSpecies??"")+"/"+v.bodyPalette+"/"+v.secondaryPalette+"/"+v.finPalette+"/"+(int)v.pattern+"/"+(int)v.eye+"/"+(int)v.effect;
    }
    public static FishDiscoveryOrigin Origin(FishCreationSource source,string mother=null,string father=null)
        =>source==FishCreationSource.Newborn||!string.IsNullOrEmpty(mother)||!string.IsNullOrEmpty(father)?FishDiscoveryOrigin.Bred:
          source==FishCreationSource.LoadedFish||source==FishCreationSource.DebugOther?FishDiscoveryOrigin.Unknown:FishDiscoveryOrigin.Acquired;
    public static List<FishCollectionEntry> Catalog()
    {
        var list=new List<FishCollectionEntry>();var reg=SpeciesRegistry.Get();if(reg==null)return list;
        foreach(var species in reg.common.Concat(reg.rare).Concat(reg.dive).Where(s=>s!=null))
        {
            list.Add(new FishCollectionEntry{key="species/"+species.id,name=species.displayName,species=species.id,kind=FishCollectionKind.Species,preview=FishGenetics.Founder(species.id,0)});
            var content=species.GetComponent<ModularFishVisual>()?.catalog?.content;if(content?.recipes==null)continue;
            foreach(var recipe in content.recipes)
            {
                bool special=!string.IsNullOrEmpty(recipe.specialSpecies);if(special&&species.id!="goldfish")continue;
                var genome=recipe.Genome(species.id);bool family=recipe.name=="Moonveil"||recipe.name=="Sunflare";
                list.Add(new FishCollectionEntry{key=family?"family/"+recipe.specialSpecies:VariantKey(genome),name=recipe.name,species=species.id,
                    kind=special?FishCollectionKind.Special:FishCollectionKind.Variant,preview=genome,hidden=recipe.hiddenDiscovery,
                    excludedLooks=family?content.recipes.Where(r=>r.specialSpecies==recipe.specialSpecies&&r.name!="Moonveil"&&r.name!="Sunflare").Select(r=>VariantKey(r.Genome(species.id))).ToArray():null,
                    hint=special?(recipe.specialSpecies=="goldfish_moonveil"?"Goldfish parents: Spots + Bands, with Soft Glow.":"Goldfish parents: Amber + Gold, with Marble."):null});
            }
        }
        return list.GroupBy(e=>e.key).Select(g=>g.First()).ToList();
    }
    public static bool Record(FishCollectionSave data,List<FishCollectionEntry> catalog,FishGenome genome,FishDiscoveryOrigin origin,long date,bool migrated)
    {
        if(genome==null||!genome.IsValid)return false;bool changed=false;
        foreach(var e in catalog)if(e.Matches(genome))changed|=data.Add(e.key,genome,origin,date,migrated);
        // Every expressed look remains collectible, including combinations outside the curated list.
        bool exact=catalog.Any(e=>e.kind!=FishCollectionKind.Species&&e.Matches(genome));
        if(!exact)changed|=data.Add(VariantKey(genome),genome,origin,date,migrated);
        return changed;
    }
    public static FishCollectionEntry Additional(FishDiscovery d)=>new FishCollectionEntry{key=d.key,species=d.appearance.baseSpecies,
        name=(SpeciesRegistry.Get()?.Find(d.appearance.baseSpecies)?.displayName??d.appearance.baseSpecies)+" variation",
        kind=string.IsNullOrEmpty(d.appearance.specialSpecies)?FishCollectionKind.Variant:FishCollectionKind.Special,preview=d.appearance};
}

// Scene-independent passive observer. BeforeSceneLoad runs after event-bus subsystem resets.
public sealed class FishCollectionService : MonoBehaviour
{
    public static FishCollectionService Instance {get;private set;}
    public FishCollectionSave Data {get;private set;}
    public List<FishCollectionEntry> Entries {get;private set;}
    public int Revision {get;private set;}
    public bool ReadOnly {get;private set;}
    float nextScan;
    readonly Dictionary<string,string> observed=new Dictionary<string,string>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics(){Instance=null;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void StartService(){Ensure();}
    public static FishCollectionService Ensure()
    {
        if(Instance==null){var go=new GameObject("Fish Collection");go.AddComponent<FishCollectionService>();}return Instance;
    }
    void Awake()
    {
        if(Instance!=null&&Instance!=this){Destroy(gameObject);return;}
        Instance=this;DontDestroyOnLoad(gameObject);Reload();
    }
    void OnEnable(){FishGameplayEvents.Occurred-=OnExperience;FishGameplayEvents.Occurred+=OnExperience;}
    void OnDisable(){FishGameplayEvents.Occurred-=OnExperience;}
    public void Reload()
    {
        observed.Clear();Entries=FishCollection.Catalog();Data=new FishCollectionSave();ReadOnly=false;
        string json=PlayerPrefs.GetString(FishCollection.SaveKey,"");
        if(!string.IsNullOrEmpty(json))
        {
            try
            {
                var loaded=JsonUtility.FromJson<FishCollectionSave>(json);
                if(loaded==null||loaded.version!=1||loaded.discoveries==null)throw new Exception("Unsupported collection payload");
                Data=loaded;Data.discoveries.RemoveAll(d=>d==null||string.IsNullOrEmpty(d.key)||d.appearance==null||!d.appearance.IsValid);
                Data.discoveries=Data.discoveries.GroupBy(d=>d.key).Select(g=>g.OrderBy(d=>d.firstRecordedUnixMs).First()).ToList();
                foreach(var d in Data.discoveries)if(d.firstRecordedUnixMs<0||d.firstRecordedUnixMs>253402300799999L)d.firstRecordedUnixMs=0;
            }
            catch {ReadOnly=true;} // Preserve unknown/corrupt payload; never overwrite with an empty book.
        }
        else
        {
            var saved=TankSave.Load();foreach(var fish in saved?.fish??new List<FishSave>())
            {
                if(fish==null)continue;
                var genes=FishCollection.SavedAppearance(fish);
                FishCollection.Record(Data,Entries,genes,FishCollection.Origin(fish.creationSource,fish.motherId,fish.fatherId),DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),true);
            }
            Persist();
        }
        AddExtraEntries();Revision++;
    }
    void AddExtraEntries()
    {
        foreach(var d in Data.discoveries)if(d.key.StartsWith("look/")&&!Entries.Any(e=>e.key==d.key))Entries.Add(FishCollection.Additional(d));
    }
    void Persist(){if(ReadOnly)return;PlayerPrefs.SetString(FishCollection.SaveKey,JsonUtility.ToJson(Data));PlayerPrefs.Save();}
    public void Observe(FishController fish,long? date=null)
    {
        if(ReadOnly||fish==null)return;var identity=fish.GetComponent<FishIdentity>();if(identity==null||!identity.IsPersistent||identity.IsPreview)return;
        var genome=fish.GetComponent<FishGeneticsComponent>()?.Export();if(genome==null||!genome.IsValid)return;
        string signature=FishCollection.VariantKey(genome);
        if(observed.TryGetValue(identity.Id,out var previous)&&previous==signature)return;
        observed[identity.Id]=signature;
        if(FishCollection.Record(Data,Entries,genome,FishCollection.Origin(identity.CreationSource,identity.MotherId,identity.FatherId),date??DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),false))
        {AddExtraEntries();Revision++;Persist();}
    }
    void OnExperience(FishGameplayEvent e)
    {
        if(e.Type!=FishGameplayEventType.FishBorn)return;
        Observe(FishController.All.FirstOrDefault(f=>f!=null&&f.GetComponent<FishIdentity>()?.Id==e.SubjectFishId),e.TimestampUnixMs);
    }
    void Update()
    {
        if(Time.unscaledTime<nextScan)return;nextScan=Time.unscaledTime+1;
        var activeIds=new HashSet<string>(FishController.All.Where(f=>f!=null).Select(f=>f.GetComponent<FishIdentity>()?.Id).Where(id=>id!=null));
        foreach(var id in observed.Keys.Where(id=>!activeIds.Contains(id)).ToArray())observed.Remove(id);
        foreach(var fish in FishController.All)Observe(fish);
    }
    public List<FishGenome> Owned()
    {
        var live=FishController.All.Where(f=>f!=null&&f.GetComponent<FishIdentity>()?.IsPersistent==true).ToArray();
        if(live.Length>0||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Tank")
            return live.GroupBy(f=>f.GetComponent<FishIdentity>().Id).Select(g=>g.First().GetComponent<FishGeneticsComponent>()?.Export()).Where(g=>g!=null&&g.IsValid).ToList();
        return (TankSave.Load()?.fish??new List<FishSave>()).Where(f=>f!=null).Select(f=>FishCollection.SavedAppearance(f)).Where(g=>g!=null&&g.IsValid).ToList();
    }
#if UNITY_EDITOR
    public void DebugComplete()
    {
        ReadOnly=false;foreach(var e in Entries)Data.Add(e.key,e.preview,FishDiscoveryOrigin.Unknown,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),false);Persist();Revision++;
    }
    public void DebugReset(){observed.Clear();Data=new FishCollectionSave();ReadOnly=false;Entries=FishCollection.Catalog();Persist();Revision++;}
#endif
}
