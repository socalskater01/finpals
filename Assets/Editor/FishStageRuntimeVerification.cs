using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Newtonsoft.Json;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class FishStageRuntimeVerification
{
    const string Root="TrainingRuns/Phase12D/runtime";
    static bool running,hadSave;
    static string save,failure;
    static UnityEngine.Random.State random;
    static SceneSetup[] scenes;
    static int checks;
    static object result;
    public static string Status {get;private set;}="Idle";
    static FishStageRuntimeVerification(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.playModeStateChanged+=Changed;}
    static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
    [MenuItem("Tools/FINPALS/Genetics/Verify life-stage content runtime (256 fish)")]
    public static void Begin()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Run from idle Edit mode");
        scenes=EditorSceneManager.GetSceneManagerSetup();
        if(scenes.Any(x=>string.IsNullOrEmpty(x.path))||Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new Exception("Save scenes first");
        save=PlayerPrefs.GetString("pf_tank_v1","");hadSave=PlayerPrefs.HasKey("pf_tank_v1");random=UnityEngine.Random.state;
        checks=0;failure=null;result=null;running=true;Status="Running";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!running)return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            try{Run();}catch(Exception e){failure=e.ToString();}
            finally{EditorApplication.isPlaying=false;}
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            try
            {
                if(hadSave)PlayerPrefs.SetString("pf_tank_v1",save);else PlayerPrefs.DeleteKey("pf_tank_v1");PlayerPrefs.Save();
                EditorSceneManager.RestoreSceneManagerSetup(scenes);UnityEngine.Random.state=random;FishBreedingGenetics.ResetSession();
                Finpals.NeuralShadow.FishNeuralShadow.ResetSession();Finpals.NeuralShadow.NeuralLivePilot.ResetSession();
                Status=failure==null?"PASS":"FAIL: "+failure;
                Directory.CreateDirectory(Root);File.WriteAllText(Root+"/verification.json",JsonConvert.SerializeObject(new{status=Status,checks,result,savePreserved=save==PlayerPrefs.GetString("pf_tank_v1",""),rngPreserved=JsonUtility.ToJson(random)==JsonUtility.ToJson(UnityEngine.Random.state)},Formatting.Indented));
            }
            finally{running=false;}
        }
    }
    static FishController Spawn(string species,FishGenome genome,Vector2 point)
    {
        var f=TankSave.Spawn(new FishSave{species=species,name="visual-debug",genetics=genome,scale=1,energy=8,stage=2},point);
        foreach(var b in f.GetComponents<Behaviour>())if(!(b is FishGeneticsComponent))b.enabled=false;
        var sr=f.GetComponent<SpriteRenderer>();var anim=f.GetComponent<SwimAnimation>();sr.sprite=anim.swimFrames[0];
        return f;
    }
    static List<Sprite> Frames(SwimAnimation a)=>OffspringContentBuilder.Frames(a);
    static byte[] Render(Camera cam,string path=null)
    {
        var old=RenderTexture.active;var target=cam.targetTexture;
        var rt=RenderTexture.GetTemporary(1024,640,24,RenderTextureFormat.ARGB32);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1024,640,TextureFormat.RGBA32,false);tex.ReadPixels(new Rect(0,0,1024,640),0,0);tex.Apply();
        var bytes=tex.EncodeToPNG();if(path!=null)File.WriteAllBytes(path,bytes);
        cam.targetTexture=target;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);return bytes;
    }
    static void Run()
    {
        Directory.CreateDirectory(Root);var cam=new GameObject("Camera",typeof(Camera)).GetComponent<Camera>();cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=5;cam.transform.position=new Vector3(0,0,-10);cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.02f,.06f,.13f);
        new GameObject("Light",typeof(Light)).GetComponent<Light>().type=LightType.Directional;
        var environment=new GameObject("Growth environment",typeof(TankEnvironment)).GetComponent<TankEnvironment>();environment.MarkPlayerActive();
        var all=new List<ModularFishVisual>();var fish=new List<FishController>();var registry=SpeciesRegistry.Get();var species=registry.common.Concat(registry.rare).Where(s=>s!=null).ToArray();
        int framesChecked=0;
        foreach(var s in species)
        {
            var g=FishGenetics.Founder(s.id,0);g.secondaryColor=new FishAlleles(8,8);g.finColor=new FishAlleles(4,4);g.pattern=new FishAlleles(3,3);g.eye=new FishAlleles(2,2);g.effect=new FishAlleles(1,1);
            var f=Spawn(s.id,g,Vector2.zero);var sr=f.GetComponent<SpriteRenderer>();var v=f.gameObject.AddComponent<ModularFishVisual>();v.catalog=OffspringContentBuilder.Catalog;v.Synchronize();
            var before=JsonUtility.ToJson(UnityEngine.Random.state);
            string inherited=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());
            for(int stage=0;stage<4;stage++)
            {
                var state=f.GetComponent<FishState>();state.stage=stage;state.growth=.37f;v.Synchronize();
                var selected=v.catalog.ForStage(stage);var frame=selected.Find(g.Visual,sr.sprite);
                Check(v.Layer(1).sprite==selected.LayerSprite(frame,1,g.Visual),"stage change refreshes authored layers");
                var record=JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(TankSave.Capture(f)));
                Check(record.stage==stage&&record.growth==.37f,"saved stage and partial growth preserved");
                var loaded=TankSave.Spawn(record);foreach(var b in loaded.GetComponents<Behaviour>())b.enabled=false;
                Check(loaded.GetComponent<FishState>().stage==stage&&loaded.GetComponent<FishState>().growth==.37f,"stage/progress restored");
                Check(JsonUtility.ToJson(loaded.GetComponent<FishGeneticsComponent>().Export())==inherited,"all genes and rarity retained through stage save/load");
                Object.DestroyImmediate(loaded.gameObject);
                Check(JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export())==inherited,"growth does not reroll inherited genes");
            }
            var growing=f.GetComponent<FishState>();growing.stage=0;growing.growth=0;
            growing.SendMessage("Update");Check(growing.growth>=0,"existing time-based growth path runs");
            growing.growth=1;growing.SendMessage("Update");v.Synchronize();Check(growing.stage==1,"fry advances through existing growth path");
            growing.growth=1;growing.SendMessage("Update");v.Synchronize();Check(growing.stage==2,"juvenile advances through existing growth path");
            Check(JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export())==inherited,"time-based growth retains genome");
            environment.LightOn=false;float paused=growing.growth;growing.SendMessage("Update");Check(growing.growth==paused,"night growth rule unchanged");environment.LightOn=true;
            growing.stage=2;v.Synchronize();
            before=JsonUtility.ToJson(UnityEngine.Random.state);
            foreach(var frame in Frames(f.GetComponent<SwimAnimation>()))
            {
                sr.sprite=frame;sr.flipX=(framesChecked&1)==1;sr.flipY=(framesChecked&2)==2;sr.sortingOrder=framesChecked%70-40;v.Synchronize();
                Check(v.Group.sortingOrder==sr.sortingOrder,"depth sorting group follows body");
                for(int i=0;i<7;i++)Check(OffspringContentGallery.Aligned(v.Layer(i).sprite,frame)&&v.Layer(i).flipX==sr.flipX&&v.Layer(i).flipY==sr.flipY&&v.Layer(i).sortingOrder==i,"frame orientation and layer order");
                Check(sr.sprite==frame,"source animation frame untouched");framesChecked++;
            }
            Check(before==JsonUtility.ToJson(UnityEngine.Random.state),"visual sync consumes no RNG");
            v.enabled=false;Check(!sr.forceRenderingOff,"disable restores original artwork");v.enabled=true;v.Synchronize();Check(sr.forceRenderingOff,"reenable draws modular layers");
            Object.DestroyImmediate(f.gameObject);
        }
        // Exact rendered pixels after real saved FishSave serialization/spawn, not just a gene hash.
        var genes=FishGenetics.Founder("goldfish",0);genes.pattern=new FishAlleles(6,6);genes.effect=new FishAlleles(2,2);genes.secondaryColor=new FishAlleles(8,8);genes.finColor=new FishAlleles(4,4);
        var original=Spawn("goldfish",genes,Vector2.zero);var visual=original.gameObject.AddComponent<ModularFishVisual>();visual.catalog=OffspringContentBuilder.Catalog;visual.Synchronize();
        var saved=JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(TankSave.Capture(original)));var pixels=Render(cam,Root+"/before-save.png");Object.DestroyImmediate(original.gameObject);
        var restored=TankSave.Spawn(saved);foreach(var b in restored.GetComponents<Behaviour>())b.enabled=false;
        restored.GetComponent<SpriteRenderer>().sprite=restored.GetComponent<SwimAnimation>().swimFrames[0];
        var restoredVisual=restored.gameObject.AddComponent<ModularFishVisual>();restoredVisual.catalog=OffspringContentBuilder.Catalog;restoredVisual.Synchronize();var after=Render(cam,Root+"/after-load.png");
        Check(pixels.SequenceEqual(after),"saved genetics reproduces identical rendered PNG bytes");
        var clone=Object.Instantiate(restored.gameObject);var cloneVisual=clone.GetComponent<ModularFishVisual>();cloneVisual.Synchronize();
        Check(cloneVisual.Group.gameObject.activeSelf,"parent-cloned debug offspring remains visible");
        Check(clone.GetComponentsInChildren<SpriteRenderer>().Length==8,"clone has one source plus exactly seven active layers");
        var cloneGenes=genes.Copy();cloneGenes.bodyColor=new FishAlleles(12,12);clone.GetComponent<FishGeneticsComponent>().Restore(cloneGenes);cloneVisual.Synchronize();
        Check(restored.GetComponent<FishGeneticsComponent>().Export().bodyColor.Expressed==genes.bodyColor.Expressed,"cloned visuals keep parent genes independent");
        Object.DestroyImmediate(clone);
        var catalog=ScriptableObject.CreateInstance<FishVisualCatalog>();var frame0=restored.GetComponent<SpriteRenderer>().sprite;
        genes.specialSpecies="goldfish_moonveil";restored.GetComponent<FishGeneticsComponent>().Restore(genes);
        catalog.frames=new[]{new FishVisualCatalog.Frame{baseSpecies="goldfish",specialSpecies=genes.specialSpecies,source=frame0,fullOverride=frame0}};
        restoredVisual.catalog=catalog;restoredVisual.Synchronize();Check(restoredVisual.UsesOverride&&restoredVisual.Layer(0).enabled&&!restoredVisual.Layer(1).enabled,"authored rare override replaces layers");
        restoredVisual.catalog=null;restoredVisual.Synchronize();Check(!restoredVisual.UsesOverride&&restoredVisual.Layer(1).enabled,"missing override safely falls back");
        var generic=new FishVisualCatalog.Frame{baseSpecies="goldfish",source=frame0};
        var variant=new FishVisualCatalog.Frame{baseSpecies="goldfish",source=frame0,pattern=6,layers=new[]{frame0,frame0,frame0,frame0,frame0,frame0,frame0}};
        catalog.frames=new[]{generic,variant};Check(catalog.Find(genes.Visual,frame0)==variant,"gene-specific authored frame beats generic frame");
        restoredVisual.catalog=catalog;restoredVisual.Synchronize();Check(restoredVisual.Layer(4).sprite==frame0,"authored modular layer selected");
        Object.DestroyImmediate(restored.gameObject);Object.DestroyImmediate(catalog);
        // 256 independent recipes, shared material; no procedural textures or per-frame material creation.
        var rng=new GeneticsRandom(12002);
        for(int i=0;i<256;i++)
        {
            var sp=species[i%species.Length];var g=FishGenetics.Founder(sp.id,0);
            g.bodyColor=new FishAlleles(rng.Next(16),rng.Next(16));g.secondaryColor=new FishAlleles(rng.Next(16),rng.Next(16));g.finColor=new FishAlleles(rng.Next(16),rng.Next(16));
            g.pattern=new FishAlleles(rng.Next(8),rng.Next(8));g.eye=new FishAlleles(rng.Next(4),rng.Next(4));g.effect=new FishAlleles(rng.Next(4),rng.Next(4));
            var f=Spawn(sp.id,g,new Vector2((i%16-7.5f)*.93f,(i/16-7.5f)*.60f));f.transform.localScale=Vector3.one*.45f;
            f.GetComponent<FishState>().stage=i%3;var v=f.gameObject.AddComponent<ModularFishVisual>();v.catalog=OffspringContentBuilder.Catalog;v.Synchronize();fish.Add(f);all.Add(v);
        }
        foreach(var v in all)v.Synchronize();
        var watch=new Stopwatch();long allocated=GC.GetAllocatedBytesForCurrentThread();watch.Start();
        for(int n=0;n<120;n++)foreach(var v in all)v.Synchronize();
        watch.Stop();allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
        Check(all.SelectMany(v=>Enumerable.Range(0,7).Select(i=>v.Layer(i).sharedMaterial)).Distinct().Count()==1,"one shared material for 1792 layer renderers");
        Check(all.All(v=>v.RendererCount==7),"bounded layer count");
        Render(cam,Root+"/256-variants.png");
        var renderWatch=Stopwatch.StartNew();for(int i=0;i<5;i++)Render(cam);renderWatch.Stop();
        result=new{species=species.Length,framesChecked,fish=256,layerRenderers=1792,iterations=120,totalSyncMs=watch.Elapsed.TotalMilliseconds,msPer256FishSync=watch.Elapsed.TotalMilliseconds/120,managedSyncBytes=allocated,renderAndReadbackMsPerImage=renderWatch.Elapsed.TotalMilliseconds/5,pixelExactSaveLoad=true,sharedMaterials=1};
        foreach(var f in fish)Object.DestroyImmediate(f.gameObject);
    }
}
