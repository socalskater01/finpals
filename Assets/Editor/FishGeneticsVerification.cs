using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Newtonsoft.Json;
using Object=UnityEngine.Object;

// Explicit development tools: local RNG only, no spawned batch fish and no player-save writes.
[InitializeOnLoad]
public static class FishGeneticsVerification
{
    const string Root="TrainingRuns/Phase12A";
    static int checks;
    static bool running,hadSave;
    static string save, failure;
    static UnityEngine.Random.State random;
    static SceneSetup[] scenes;
    public static string Status {get;private set;}="Idle";
    static FishGeneticsVerification() {EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    static void Check(bool value,string why) {checks++;if(!value)throw new Exception(why);}
    static FishAlleles[] Traits(FishGenome g) => new[]{g.bodyColor,g.secondaryColor,g.finColor,g.pattern,g.eye,g.effect};
    [MenuItem("Tools/FINPALS/Genetics/Batch 100000 (no save changes)")]
    public static void BatchMenu() {Batch(100000,12001);}
    public static object Batch(int count,uint seed)
    {
        if(count<1||count>1000000)throw new ArgumentOutOfRangeException(nameof(count));
        var unity=JsonUtility.ToJson(UnityEngine.Random.state);var before=PlayerPrefs.GetString("pf_tank_v1","");
        checks=0;var rng=new GeneticsRandom(seed);var replay=new GeneticsRandom(seed);
        var a=FishGenetics.Founder("goldfish",0);var b=FishGenetics.Founder("goldfish",.5f);
        a.pattern=new FishAlleles(2,2);b.pattern=new FishAlleles(3,3);a.effect=new FishAlleles(0,1);
        var normal=FishGenetics.Founder("goldfish",0);
        var rarity=new int[5];var ordinary=new int[5];int mutations=0,fromMother=0,fromFather=0;
        var appearances=new HashSet<string>();
        var traitNames=new[]{"bodyColor","secondaryColor","finColor","pattern","eye","effect"};
        var expression=new[]{new int[16],new int[16],new int[16],new int[8],new int[4],new int[4]};
        var maternalMatches=new int[6];var paternalMatches=new int[6];var ma=Traits(a);var pa=Traits(b);
        for(int i=0;i<count;i++)
        {
            var c=FishGenetics.Breed(a,b,ref rng);var same=FishGenetics.Breed(a,b,ref replay);
            Check(JsonUtility.ToJson(c)==JsonUtility.ToJson(same),"deterministic replay");Check(c.IsValid,"valid child");
            rarity[(int)c.rarity]++;mutations+=c.mutations;appearances.Add(JsonUtility.ToJson(c.Visual));
            if(c.bodyColor.maternal==0)fromMother++;if(c.bodyColor.paternal==6)fromFather++;
            var alleles=Traits(c);for(int t=0;t<6;t++)
            {
                expression[t][alleles[t].Expressed]++;
                if(ma[t].Carries(alleles[t].maternal))maternalMatches[t]++;
                if(pa[t].Carries(alleles[t].paternal))paternalMatches[t]++;
            }
        }
        var ordinaryRng=new GeneticsRandom(seed);
        for(int i=0;i<count;i++)ordinary[(int)FishGenetics.Breed(normal,normal,ref ordinaryRng).rarity]++;
        if(count>=10000)
        {
            Check(rarity[4]>0,"qualifying special recipe reachable");
            Check(ordinary.Take(4).All(x=>x>0),"all nonspecial rarity tiers reachable");
            Check(fromMother>count*.97&&fromFather>count*.97,"low mutation inheritance rate");
        }
        Check(ordinary[4]==0,"special blocked for nonqualifying parents");
        // Resume exactly at serialized stream state; no dependence on System.Random/runtime version.
        var resume=JsonUtility.FromJson<GeneticsRandomSave>(JsonUtility.ToJson(new GeneticsRandomSave {state=rng.State,births=count}));
        var resumed=new GeneticsRandom((uint)resume.state);
        Check(JsonUtility.ToJson(FishGenetics.Breed(a,b,ref rng))==JsonUtility.ToJson(FishGenetics.Breed(a,b,ref resumed)),"saved RNG continuation");
        var sunA=normal.Copy();var sunB=normal.Copy();sunB.bodyColor=new FishAlleles(12,12);sunA.pattern=new FishAlleles(4,4);
        bool sun=false;for(int i=0;i<10000;i++)sun|=FishGenetics.Breed(sunA,sunB,ref rng).specialSpecies=="goldfish_sunflare";
        Check(sun,"second special recipe reachable");
        bool cross=false;try {FishGenetics.Breed(normal,FishGenetics.Founder("clownfish",0),ref rng);}catch(ArgumentException){cross=true;}
        Check(cross,"cross-species remains blocked");
        Check(JsonUtility.ToJson(UnityEngine.Random.state)==unity,"batch preserves gameplay RNG");Check(PlayerPrefs.GetString("pf_tank_v1","")==before,"batch preserves save");
        var result=new {status="PASS",checks,count,seed,rarityOrder=Enum.GetNames(typeof(FishRarity)),qualifyingPair=rarity,ordinaryPair=ordinary,mutatedAlleles=mutations,bodyMaternalInherited=fromMother,bodyPaternalInherited=fromFather,uniqueRecipes=appearances.Count,
            inheritance=Enumerable.Range(0,6).Select(i=>new{trait=traitNames[i],maternalMatches=maternalMatches[i],paternalMatches=paternalMatches[i],expressionCounts=expression[i]}).ToArray()};
        Directory.CreateDirectory(Root);File.WriteAllText(Root+"/batch.json",JsonConvert.SerializeObject(result,Formatting.Indented));return result;
    }
    [MenuItem("Tools/FINPALS/Genetics/Verify save and newborn integration")]
    public static void Begin()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Start in idle Edit mode");
        scenes=EditorSceneManager.GetSceneManagerSetup();
        if(scenes.Any(x=>string.IsNullOrEmpty(x.path))||Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new Exception("Save scenes before isolated test");
        hadSave=PlayerPrefs.HasKey("pf_tank_v1");save=PlayerPrefs.GetString("pf_tank_v1","");random=UnityEngine.Random.state;
        failure=null;checks=0;running=true;Status="Running";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!running)return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            try {Integration();}catch(Exception e){failure=e.ToString();}
            finally {EditorApplication.isPlaying=false;}
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            try
            {
                if(hadSave)PlayerPrefs.SetString("pf_tank_v1",save);else PlayerPrefs.DeleteKey("pf_tank_v1");PlayerPrefs.Save();
                FishBreedingGenetics.ResetSession();UnityEngine.Random.state=random;EditorSceneManager.RestoreSceneManagerSetup(scenes);
                Finpals.NeuralShadow.FishNeuralShadow.ResetSession();Finpals.NeuralShadow.NeuralLivePilot.ResetSession();
                Status=failure==null?"PASS":"FAIL: "+failure;
                Directory.CreateDirectory(Root);File.WriteAllText(Root+"/integration.json",JsonConvert.SerializeObject(new{status=Status,checks,savePreserved=PlayerPrefs.GetString("pf_tank_v1","")==save,rngPreserved=JsonUtility.ToJson(random)==JsonUtility.ToJson(UnityEngine.Random.state)},Formatting.Indented));
            }
            finally {running=false;}
        }
    }
    static void Integration()
    {
        var camera=new GameObject("Camera",typeof(Camera));camera.tag="MainCamera";camera.GetComponent<Camera>().orthographic=true;camera.GetComponent<Camera>().orthographicSize=5;camera.transform.position=new Vector3(0,0,-10);
        new GameObject("Light",typeof(Light)).GetComponent<Light>().type=LightType.Directional;
        TankSave.Clear();
        PlayerPrefs.SetString("pf_tank_v1","{\"schemaVersion\":3,\"fish\":[]}");
        Check(FishBreedingGenetics.Capture().state>0,"legacy tank RNG migration");
        var legacy=JsonUtility.FromJson<FishSave>("{\"species\":\"goldfish\",\"name\":\"legacy\",\"scale\":1,\"energy\":8,\"stage\":2}");
        var mother=TankSave.Spawn(legacy);var father=TankSave.Spawn(legacy);
        Check(mother!=null&&father!=null,"real prefabs loaded");
        var mg=FishGeneticsComponent.Ensure(mother).Export();var fg=FishGeneticsComponent.Ensure(father).Export();
        Check(mg.IsValid&&fg.IsValid,"legacy migration");
        var preview=TankSave.Spawn(legacy,preview:true);Check(TankSave.Capture(preview)==null,"preview excluded");Object.DestroyImmediate(preview.gameObject);
        TankSave.Save();var first=TankSave.Load();Check(first.schemaVersion==4&&first.geneticsRandom.state>0,"schema and RNG persisted");
        string rngBefore=JsonUtility.ToJson(UnityEngine.Random.state);
        var predicted=FishBreedingGenetics.Newborn(mg,fg);Check(JsonUtility.ToJson(UnityEngine.Random.state)==rngBefore,"genetics consumes no gameplay RNG");
        FishBreedingGenetics.ResetSession();
        var manager=new GameObject("Breeding test",typeof(BreedingManager)).GetComponent<BreedingManager>();manager.enabled=false;
        typeof(BreedingManager).GetMethod("SpawnFry",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(manager,new object[]{mother,father,Vector2.zero});
        var baby=FishController.All.Single(f=>f!=mother&&f!=father);
        var genes=baby.GetComponent<FishGeneticsComponent>().Export();
        Check(JsonUtility.ToJson(genes)==JsonUtility.ToJson(predicted),"real cloned fry deterministic genotype");
        Check(baby.GetComponent<FishIdentity>().Id!=mother.GetComponent<FishIdentity>().Id&&baby.GetComponent<FishIdentity>().Id!=father.GetComponent<FishIdentity>().Id,"newborn unique identity");
        Check(genes.generation==1&&baby.State.stage==0,"newborn generation and stage");
        genes.bodyColor=new FishAlleles(15,15);Check(mother.GetComponent<FishGeneticsComponent>().Export().bodyColor.Expressed==mg.bodyColor.Expressed,"deep value isolation");
        var original=TankSave.Capture(baby);baby.State.fishName="renamed";Check(JsonUtility.ToJson(baby.GetComponent<FishGeneticsComponent>().Export())==JsonUtility.ToJson(original.genetics),"rename keeps genes");
        // Exercise every stored allele and the special recipe ID, not just common/default values.
        genes.secondaryColor=new FishAlleles(12,13);genes.finColor=new FishAlleles(14,15);
        genes.pattern=new FishAlleles(6,7);genes.eye=new FishAlleles(2,3);genes.effect=new FishAlleles(2,3);
        genes.specialSpecies="goldfish_moonveil";genes.rarity=FishRarity.Special;
        baby.GetComponent<FishGeneticsComponent>().Restore(genes);
        TankSave.Save();var saved=TankSave.Load();var expected=FishBreedingGenetics.Newborn(mg,fg);
        foreach(var f in FishController.All.ToArray())Object.DestroyImmediate(f.gameObject);
        FishBreedingGenetics.ResetSession();
        foreach(var s in saved.fish)
        {
            var fish=TankSave.Spawn(s);var captured=TankSave.Capture(fish);
            Check(JsonUtility.ToJson(captured.genetics)==JsonUtility.ToJson(s.genetics),"genome save/load exact");Check(captured.fishId==s.fishId,"identity preserved");
        }
        Check(JsonUtility.ToJson(FishBreedingGenetics.Newborn(mg,fg))==JsonUtility.ToJson(expected),"production RNG resumes across reload");
        long birthCount=FishBreedingGenetics.Capture().births;TankSave.HasSave.ToString();TankSave.Load();
        Check(FishBreedingGenetics.Capture().births==birthCount,"read-only load does not rewind stream");
        foreach(var f in FishController.All.ToArray())Object.DestroyImmediate(f.gameObject);
        Object.DestroyImmediate(manager.gameObject);
    }
}
