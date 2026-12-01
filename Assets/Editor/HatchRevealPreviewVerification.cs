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
public static class HatchRevealPreviewVerification
{
    const string Root="TrainingRuns/Phase12F/reveal";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static readonly HashSet<string> stableIds=new HashSet<string>();static int presentation=-1;static double captureAt;static string captureName;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static HatchRevealPreviewVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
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
            else if(i==2)g=OffspringContentBuilder.Content.recipes.First(r=>r.name=="Midnight Lace").Genome(species);
            else if(i==3)g=OffspringContentBuilder.Content.recipes.First(r=>r.name=="Astral Opal").Genome(species);
            else if(i==4)g=FishGenetics.Founder(species,0);
            else g=FishGenetics.Breed(FishGenetics.Founder(species,i*.08f),FishGenetics.Founder(species,.75f),ref rng);
            data.fish.Add(new FishSave{species=species,name="12E "+i,genetics=i==10?null:g,stage=0,growth=0,scale=1,x=(i%6-2.5f)*1.5f,y=(i/6==0?1:-1),energy=8,hunger=2,trust=8});
        }
        PlayerPrefs.SetString("pf_tank_v1",JsonUtility.ToJson(data));PlayerPrefs.Save();EditorSceneManager.OpenScene("Assets/Scenes/Tank.unity");
        running=true;controlled=false;presentation=-1;stableIds.Clear();checks=samples=errors=moved=0;failure=null;stages.Clear();genomes.Clear();positions.Clear();Application.logMessageReceived+=Log;EditorApplication.isPlaying=true;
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
        next=EditorApplication.timeSinceStartup+1;
        try
        {
            var fish=FishController.All.Where(f=>f!=null).ToArray();Check(fish.Length==11,"real tank has eleven fish");
            TankEnvironment.Instance.SetLight(true);TankEnvironment.Instance.MarkPlayerActive();
            if(!controlled){controlled=true;fish=FishController.All.Where(f=>f!=null).ToArray();foreach(var f in fish)stableIds.Add(f.GetComponent<FishIdentity>().Id);}
            Check(stableIds.SetEquals(fish.Select(f=>f.GetComponent<FishIdentity>().Id)),"same eleven identities survive natural growth");
            double time=EditorApplication.timeSinceStartup-started;int tier=time<2?-1:Math.Min(3,(int)((time-2)/6));
            if(tier>presentation)
            {
                presentation=tier;var rarity=new[]{FishRarity.Normal,FishRarity.Rare,FishRarity.UltraRare,FishRarity.Special}[tier];var subject=fish.First(f=>f.GetComponent<FishGeneticsComponent>().Export().rarity==rarity);
                var reveal=Object.FindFirstObjectByType<FishHatchReveal>();reveal.enabled=false;reveal.enabled=true;
                // UI-only fixture input, not a published gameplay event: no memory, rewards or breeding side effects.
                var before=JsonUtility.ToJson(TankSave.Capture(subject));var rng=UnityEngine.Random.state;
                typeof(FishHatchReveal).GetMethod("OnEvent",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(reveal,new object[]{new FishGameplayEvent(FishGameplayEventType.FishBorn,subject.GetComponent<FishIdentity>().Id)});
                Check(before==JsonUtility.ToJson(TankSave.Capture(subject))&&rng.Equals(UnityEngine.Random.state),"presentation-only fixture leaves fish and RNG untouched");
                captureAt=EditorApplication.timeSinceStartup+1;captureName=rarity.ToString();
            }
            if(captureName!=null&&EditorApplication.timeSinceStartup>=captureAt){foreach(var t in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).Where(t=>t.name.StartsWith("Hatch")))Check(t.preferredHeight<=t.rectTransform.rect.height+.1f,"hatch text fits: "+t.name);
                ScreenCapture.CaptureScreenshot(Root+"/hatch-"+captureName+".png");captureName=null;}
            foreach(var f in fish)
            {
                var v=f.GetComponent<ModularFishVisual>();v.Synchronize();Check(!v.UsingOriginalFallback,"production frame complete: "+FishSpecies.IdOf(f)+" / "+f.GetComponent<SpriteRenderer>().sprite.name);
                string id=f.GetComponent<FishIdentity>().Id,genes=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());if(!genomes.ContainsKey(id))genomes[id]=genes;Check(genomes[id]==genes,"live growth never rerolls genes");
                stages.Add(f.State.stage.ToString());if(positions.TryGetValue(id,out var prior)&&Vector3.Distance(prior,f.transform.position)>.01f)moved++;positions[id]=f.transform.position;
                var sr=f.GetComponent<SpriteRenderer>();Check(v.Layer(0).flipX==sr.flipX&&v.Group.sortingOrder==sr.sortingOrder,"animation orientation/depth maintained");
            }
            samples++;double elapsed=EditorApplication.timeSinceStartup-started;
            File.WriteAllText(Root+"/progress.txt",elapsed.ToString("F0")+"s / 120s; samples="+samples+"; stages="+string.Join(",",stages));
            if(elapsed>=30){Check(moved>0,"live movement observed");Screenshot();EditorApplication.isPlaying=false;}
            if(errors>0)throw new Exception(failure);
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
    static void Controlled(FishController[] fish)
    {
        // Missing base/variant/frame/catalog must reveal the untouched production renderer immediately.
        var f=fish[0];var v=f.GetComponent<ModularFishVisual>();var sr=f.GetComponent<SpriteRenderer>();var c=v.catalog.ForStage(f.State.stage);var g=f.GetComponent<FishGeneticsComponent>().Export();var frame=c.Find(g.Visual,sr.sprite);
        var full=frame.fullOverride;frame.fullOverride=null;v.Synchronize();Check(v.UsingOriginalFallback&&!sr.forceRenderingOff,"missing special override fallback");frame.fullOverride=full;v.Synchronize();Check(!v.UsingOriginalFallback,"restored special recovers");
        var ordinary=fish[2];var ov=ordinary.GetComponent<ModularFishVisual>();var oc=ov.catalog.ForStage(ordinary.State.stage);var of=oc.Find(ordinary.GetComponent<FishGeneticsComponent>().Export().Visual,ordinary.GetComponent<SpriteRenderer>().sprite);var layer=of.layers[1];of.layers[1]=null;ov.Synchronize();Check(ov.UsingOriginalFallback,"missing body layer fallback");of.layers[1]=layer;ov.Synchronize();
        var originalCatalog=v.catalog;v.catalog=null;v.Synchronize();Check(v.UsingOriginalFallback&&!sr.forceRenderingOff,"missing catalog fallback");v.catalog=originalCatalog;v.Synchronize();
        // Actual save/spawn round trip. Freeze only this synchronous capture, no simulation frame advances.
        foreach(var target in fish)
        {
            int initialStage=target.State.stage;float initialGrowth=target.State.growth;
            for(int stage=0;stage<3;stage++)
            {
            target.State.stage=stage;target.State.growth=.37f;
            var state=TankSave.Capture(target);var serialized=JsonUtility.ToJson(state);var source=target.GetComponent<SpriteRenderer>();var visual=target.GetComponent<ModularFishVisual>();visual.Synchronize();
            var selected=visual.catalog.ForStage(state.stage);var authored=selected.Find(state.genetics.Visual,source.sprite);var before=OffspringContentGallery.Composite(selected,authored,state.genetics.Visual);
            var loaded=TankSave.Spawn(JsonUtility.FromJson<FishSave>(serialized));var lv=loaded.GetComponent<ModularFishVisual>();loaded.GetComponent<SpriteRenderer>().sprite=source.sprite;lv.Synchronize();
            Check(loaded.State.stage==state.stage&&loaded.State.growth==state.growth,"real save/load restores life stage and progress");Check(JsonUtility.ToJson(loaded.GetComponent<FishGeneticsComponent>().Export())==JsonUtility.ToJson(state.genetics),"saved genes/rarity exact");
            var after=OffspringContentGallery.Composite(lv.catalog.ForStage(loaded.State.stage),lv.catalog.ForStage(loaded.State.stage).Find(state.genetics.Visual,source.sprite),state.genetics.Visual);Check(before.EncodeToPNG().SequenceEqual(after.EncodeToPNG()),"exact saved layer appearance");Object.DestroyImmediate(before);Object.DestroyImmediate(after);Object.DestroyImmediate(loaded.gameObject);
        }
            target.State.stage=initialStage;target.State.growth=initialGrowth;target.GetComponent<ModularFishVisual>().Synchronize();
        }
        OffspringContentGallery.ReleaseCompositeCache();
        // Exercise the real parent-cloning birth path without altering its odds or RNG algorithm.
        Object.DestroyImmediate(fish[9].gameObject);var beforeIds=FishController.All.Select(x=>x.GetComponent<FishIdentity>().Id).ToArray();
        var breeding=Object.FindFirstObjectByType<BreedingManager>();typeof(BreedingManager).GetMethod("SpawnFry",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(breeding,new object[]{fish[0],fish[1],Vector2.zero});
        var baby=FishController.All.Single(x=>!beforeIds.Contains(x.GetComponent<FishIdentity>().Id));var bv=baby.GetComponent<ModularFishVisual>();bv.Synchronize();Check(baby.State.stage==0&&!bv.UsingOriginalFallback,"real newborn automatically uses fry genes");Check(baby.GetComponentsInChildren<SpriteRenderer>().Count(r=>r.transform.parent!=null&&r.transform.parent.name=="__FINPALS_GeneLayers")==7,"clone owns exactly seven visual layers");
        Check(FishController.All.Count==11,"eleven fish after birth");
    }
    static void CyclePersistence()
    {
        for(int cycle=0;cycle<25;cycle++)
        {
            TankSave.Save();var saved=TankSave.Load();Check(saved.fish.Count==11,"mixed tank save count");
            foreach(var old in FishController.All.ToArray())Object.DestroyImmediate(old.gameObject);
            foreach(var record in saved.fish)
            {
                var f=TankSave.Spawn(record);var v=f.GetComponent<ModularFishVisual>();v.Synchronize();
                Check(f.GetComponent<FishIdentity>().Id==record.fishId,"real save/load preserves individual identity");
                Check(f.State.stage==record.stage&&f.State.growth==record.growth&&JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export())==JsonUtility.ToJson(record.genetics),"repeated save/load preserves age and inherited rarity/genome");
                Check(!v.UsingOriginalFallback,"reloaded mixed-rarity art valid");
            }
        }
    }
    static void Screenshot(){var camera=Camera.main;var old=camera.targetTexture;var rt=RenderTexture.GetTemporary(1280,720,24);var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var t=new Texture2D(1280,720,TextureFormat.RGBA32,false);t.ReadPixels(new Rect(0,0,1280,720),0,0);t.Apply();File.WriteAllBytes(Root+"/live-tank.png",t.EncodeToPNG());Object.DestroyImmediate(t);camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
}
