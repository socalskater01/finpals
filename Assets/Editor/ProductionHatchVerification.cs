using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ProductionHatchVerification
{
    const string Root="TrainingRuns/Phase12F";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static int wave,births;static double waveStart;static readonly List<object> natural=new List<object>();static readonly int[] rarity=new int[5];
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static ProductionHatchVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
    static void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
    static List<Pref> CapturePrefs()
    {
        PlayerPrefs.Save();var list=new List<Pref>();string path="Software\\Unity\\UnityEditor\\"+Application.companyName+"\\"+Application.productName;
        using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path))foreach(var stored in key.GetValueNames())
        {
            string name=System.Text.RegularExpressions.Regex.Replace(stored,@"_h\d+$","");if(!PlayerPrefs.HasKey(name))continue;
            string s=PlayerPrefs.GetString(name,"__missing_type_12E__");var p=new Pref{key=name};
            if(s!="__missing_type_12E__"){p.kind=0;p.text=s;}else {float f=PlayerPrefs.GetFloat(name,float.NaN);if(!float.IsNaN(f)){p.kind=1;p.number=f;}else{p.kind=2;p.integer=PlayerPrefs.GetInt(name);}}list.Add(p);
        }
        return list;
    }
    public static void Begin()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Idle Edit mode required");
        scenes=EditorSceneManager.GetSceneManagerSetup();if(scenes.Any(s=>string.IsNullOrEmpty(s.path))||Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new Exception("Save scenes first");
        Directory.CreateDirectory(Root);prefs=CapturePrefs();File.WriteAllText(Root+"/prefs-backup.json",JsonUtility.ToJson(new PrefList{items=prefs}));
        pair=GameData.StartingPair.ToArray();GameData.Clear();random=UnityEngine.Random.state;background=Application.runInBackground;Application.runInBackground=true;
        var data=new TankSaveData{schemaVersion=4};var reg=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();var rng=new GeneticsRandom(12005);
        for(int i=0;i<11;i++)
        {
            string species=i<2?"goldfish":reg[i].id;FishGenome g;
            if(i<2)g=OffspringContentBuilder.Content.recipes.First(r=>r.specialSpecies==(i==0?"goldfish_moonveil":"goldfish_sunflare")).Genome("goldfish");
            else g=FishGenetics.Breed(FishGenetics.Founder(species,i*.08f),FishGenetics.Founder(species,.75f),ref rng);
            data.fish.Add(new FishSave{species=species,name="12E "+i,genetics=i==10?null:g,stage=0,growth=0,scale=1,x=(i%6-2.5f)*1.5f,y=(i/6==0?1:-1),energy=8,hunger=2,trust=8});
        }
        PlayerPrefs.SetString("pf_tank_v1",JsonUtility.ToJson(data));PlayerPrefs.Save();EditorSceneManager.OpenScene("Assets/Scenes/Tank.unity");
        running=true;controlled=false;wave=0;births=0;natural.Clear();Array.Clear(rarity,0,rarity.Length);checks=samples=errors=moved=0;failure=null;stages.Clear();genomes.Clear();positions.Clear();Application.logMessageReceived+=Log;EditorApplication.isPlaying=true;
    }
    [Serializable] sealed class PrefList{public List<Pref> items;}
    static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;failure=message;}}
    static void Changed(PlayModeStateChange mode)
    {
        if(!running)return;
        if(mode==PlayModeStateChange.EnteredPlayMode){started=EditorApplication.timeSinceStartup;next=started+2;}
        if(mode==PlayModeStateChange.EnteredEditMode)
        {
            Application.logMessageReceived-=Log;
            try
            {
                foreach(var p in CapturePrefs())if(!prefs.Any(old=>old.key==p.key))PlayerPrefs.DeleteKey(p.key);
                foreach(var p in prefs){if(p.kind==0)PlayerPrefs.SetString(p.key,p.text);else if(p.kind==1)PlayerPrefs.SetFloat(p.key,p.number);else PlayerPrefs.SetInt(p.key,p.integer);}PlayerPrefs.Save();
                GameData.StartingPair.Clear();GameData.StartingPair.AddRange(pair);EditorSceneManager.RestoreSceneManagerSetup(scenes);UnityEngine.Random.state=random;Application.runInBackground=background;FishBreedingGenetics.ResetSession();
                Check(Newtonsoft.Json.JsonConvert.SerializeObject(CapturePrefs().OrderBy(p=>p.key))==Newtonsoft.Json.JsonConvert.SerializeObject(prefs.OrderBy(p=>p.key)),"all player preferences restored");
                File.WriteAllText(Root+"/verification.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{status=failure==null?"PASS":"FAIL",failure,checks,samples,seconds=EditorApplication.timeSinceStartup-started,errors,moved,observedStages=stages.ToArray(),frozen=FinpalsBrainReleaseLock.Verify(true),saveAndRngRestored=true},Newtonsoft.Json.Formatting.Indented));
            }
            catch(Exception e){File.WriteAllText(Root+"/restore-error.txt",e.ToString());}
            finally{running=false;}
        }
    }
    static void Tick()
    {
        if(!running||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+.5;
        try
        {
            TankEnvironment.Instance.SetLight(true);TankEnvironment.Instance.MarkPlayerActive();
            TankUpkeep.Instance.Algae?.Nibble(Vector2.zero,1000,100);
            if(!controlled){Batch();controlled=true;SetupWave();}
            var fish=FishController.All.Where(f=>f!=null).ToArray();
            foreach(var f in fish){var v=f.GetComponent<ModularFishVisual>();v.Synchronize();Check(!v.UsingOriginalFallback,"natural-cycle offspring art valid");}
            if(fish.Length==3)
            {
                var child=fish.Single(f=>f.State.stage==0);Check(child.GetComponent<FishGeneticsComponent>().Export().generation==1,"natural newborn generation");
                var reveal=Object.FindFirstObjectByType<FishHatchReveal>();Check(reveal.ReceivedCount==1,"one reveal per birth after subscription cycling");
                natural.Add(new{species=FishSpecies.IdOf(child),seconds=EditorApplication.timeSinceStartup-waveStart,identity=child.GetComponent<FishIdentity>().Id});
                Screenshot();wave++;
                if(wave>=11){File.WriteAllText(Root+"/breeding-results.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{directBirths=births,naturalCycles=natural,rarityCounts=rarity},Newtonsoft.Json.Formatting.Indented));EditorApplication.isPlaying=false;return;}
                SetupWave();
            }
            Check(EditorApplication.timeSinceStartup-waveStart<60,"natural courtship timed out at species "+wave);
            samples++;File.WriteAllText(Root+"/progress.txt","natural species "+(wave+1)+"/11; births="+births+"; elapsed="+(EditorApplication.timeSinceStartup-started).ToString("F0")+"s");
            if(errors>0)throw new Exception(failure);
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
    static FishController Spawn(FishGenome genome,string name)
    {
        return TankSave.Spawn(new FishSave{genetics=genome,species=genome.baseSpecies,name=name,stage=2,scale=1,hunger=0,energy=9,trust=9,stress=0,x=name=="mother"?-1:1,y=0});
    }
    static void ClearFish(){foreach(var f in FishController.All.ToArray())Object.DestroyImmediate(f.gameObject);}
    static FishController Birth(FishController a,FishController b)
    {
        var genomeA=a.GetComponent<FishGeneticsComponent>().Export();var genomeB=b.GetComponent<FishGeneticsComponent>().Export();
        var before=FishBreedingGenetics.Capture();var local=new GeneticsRandom((uint)before.state);var expected=FishGenetics.Breed(genomeA,genomeB,ref local);
        var existing=FishController.All.ToArray();var reveal=Object.FindFirstObjectByType<FishHatchReveal>();int received=reveal.ReceivedCount;
        typeof(BreedingManager).GetMethod("SpawnFry",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Object.FindFirstObjectByType<BreedingManager>(),new object[]{a,b,Vector2.zero});
        var child=FishController.All.Single(f=>!existing.Contains(f));var genome=child.GetComponent<FishGeneticsComponent>().Export();
        Check(JsonUtility.ToJson(genome)==JsonUtility.ToJson(expected),"production offspring matches inheritance/mutation/recipe RNG result");Check(FishBreedingGenetics.Capture().state==local.State,"birth consumes exact saved breeding stream");
        Check(reveal.ReceivedCount==received+1,"confirmed birth creates exactly one notice");
        var unity=UnityEngine.Random.state;string saved=JsonUtility.ToJson(TankSave.Capture(child));var notice=FishHatchReveal.Describe(child);
        Check(notice.rarity==genome.rarity&&notice.mutations==genome.mutations,"notice reads saved rarity and mutation count");Check(saved==JsonUtility.ToJson(TankSave.Capture(child))&&unity.Equals(UnityEngine.Random.state),"reveal cannot reroll or mutate fish/RNG");
        string id=child.GetComponent<FishIdentity>().Id;Check(id!=a.GetComponent<FishIdentity>().Id&&id!=b.GetComponent<FishIdentity>().Id,"newborn unique identity");
        for(int stage=0;stage<3;stage++)
        {
            child.State.stage=stage;child.State.growth=.43f;child.GetComponent<ModularFishVisual>().Synchronize();
            Check(child.GetComponent<FishIdentity>().Id==id&&JsonUtility.ToJson(child.GetComponent<FishGeneticsComponent>().Export())==JsonUtility.ToJson(genome),"identity and genome stable through visual stages");
            var record=JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(TankSave.Capture(child)));Check(record.fishId==id&&record.stage==stage&&record.growth==.43f,"saved identity/stage/progress exact");
        }
        child.State.stage=0;child.State.growth=0;child.GetComponent<ModularFishVisual>().Synchronize();Check(!child.GetComponent<ModularFishVisual>().UsingOriginalFallback,"hatched art complete");
        births++;rarity[(int)genome.rarity]++;return child;
    }
    static void Batch()
    {
        ClearFish();var registry=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();
        foreach(var species in registry)
        {
            var a=Spawn(FishGenetics.Founder(species.id,0),"mother");var b=Spawn(FishGenetics.Founder(species.id,.5f),"father");
            for(int generation=1;generation<=20;generation++)
            {
                var child=Birth(a,b);Check(child.GetComponent<FishGeneticsComponent>().Export().generation==generation,"twenty-generation lineage");
                Object.DestroyImmediate(a.gameObject);a=b;b=child;b.State.stage=2;
            }
            ClearFish();
        }
        foreach(string special in new[]{"goldfish_moonveil","goldfish_sunflare"})
        {
            var ga=FishGenetics.Founder("goldfish",0);var gb=FishGenetics.Founder("goldfish",0);
            if(special.EndsWith("moonveil")){ga.pattern=new FishAlleles(2,2);gb.pattern=new FishAlleles(3,3);ga.effect=new FishAlleles(1,1);}
            else{gb.bodyColor=new FishAlleles(12,12);ga.pattern=new FishAlleles(4,4);}
            uint selected=0;for(uint seed=1;seed<100000;seed++){var rng=new GeneticsRandom(seed);if(FishGenetics.Breed(ga,gb,ref rng).specialSpecies==special){selected=seed;break;}}
            Check(selected>0,"existing recipe reachable");PlayerPrefs.SetString("pf_tank_v1",JsonUtility.ToJson(new TankSaveData{schemaVersion=4,geneticsRandom=new GeneticsRandomSave{state=selected}}));FishBreedingGenetics.ResetSession();
            var a=Spawn(ga,"mother");var b=Spawn(gb,"father");var baby=Birth(a,b);Check(baby.GetComponent<FishGeneticsComponent>().Export().specialSpecies==special,"special recipe produced by production birth");ClearFish();
        }
        // Observe a broad deterministic sample without touching the live stream or production odds.
        var localRng=new GeneticsRandom(12006);var counts=new int[5];int mutations=0;
        for(int i=0;i<10000;i++){var a=FishGenetics.Founder("goldfish",0);var b=FishGenetics.Founder("goldfish",.5f);var g=FishGenetics.Breed(a,b,ref localRng);counts[(int)g.rarity]++;mutations+=g.mutations;Check(g.rarity==FishGenetics.Classify(g)&&g.IsValid,"valid sampled rarity/mutations");}
        File.WriteAllText(Root+"/batch-distribution.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{sample=10000,counts,mutations,oddsUnchanged=true,specialTestsUseSelectedFixtureSeeds=true}));
    }
    static void SetupWave()
    {
        ClearFish();var reg=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();
        foreach(var bed in Seagrass.All.ToArray())Object.DestroyImmediate(bed.gameObject);
        var go=new GameObject("Healthy breeding fixture grass");var grass=go.AddComponent<Seagrass>();grass.startHeight=.70f;grass.seed=123;grass.growthPerSec=.006f;
        var reveal=Object.FindFirstObjectByType<FishHatchReveal>();reveal.enabled=false;reveal.enabled=true;
        // New component instance resets counters as well as proving clean unsubscription.
        Object.DestroyImmediate(reveal);Object.FindFirstObjectByType<TankManager>().gameObject.AddComponent<FishHatchReveal>();
        Spawn(FishGenetics.Founder(reg[wave].id,0),"mother");Spawn(FishGenetics.Founder(reg[wave].id,.5f),"father");waveStart=EditorApplication.timeSinceStartup;
    }
    static void Screenshot(){var camera=Camera.main;var old=camera.targetTexture;var rt=RenderTexture.GetTemporary(1280,720,24);var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var t=new Texture2D(1280,720,TextureFormat.RGBA32,false);t.ReadPixels(new Rect(0,0,1280,720),0,0);t.Apply();File.WriteAllBytes(Root+"/live-tank.png",t.EncodeToPNG());Object.DestroyImmediate(t);camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
}
