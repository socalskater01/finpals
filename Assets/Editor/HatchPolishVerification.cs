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
public static class HatchPolishVerification
{
    const string Root="TrainingRuns/Phase12I/live";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static HatchPolishVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
    static void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
    static List<Pref> CapturePrefs()
    {
        PlayerPrefs.Save();var list=new List<Pref>();string path="Software\\Unity\\UnityEditor\\"+Application.companyName+"\\"+Application.productName;
        using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path))foreach(var stored in key.GetValueNames())
        {
            string name=System.Text.RegularExpressions.Regex.Replace(stored,@"_h\d+$","");if(!PlayerPrefs.HasKey(name))continue;
            string s=PlayerPrefs.GetString(name,"__missing_type_12I__");var p=new Pref{key=name};
            if(s!="__missing_type_12I__"){p.kind=0;p.text=s;}else {float f=PlayerPrefs.GetFloat(name,float.NaN);if(!float.IsNaN(f)){p.kind=1;p.number=f;}else{p.kind=2;p.integer=PlayerPrefs.GetInt(name);}}list.Add(p);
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
            string species=i<4?"goldfish":reg[i].id;FishGenome g;
            g=OffspringExpansionContent.Recipes()[i<4?i+6:(i-4)%6].Genome(species);
            data.fish.Add(new FishSave{species=species,name="12I "+i,genetics=i==10?null:g,stage=0,growth=0,scale=1,x=(i%6-2.5f)*1.5f,y=(i/6==0?1:-1),energy=8,hunger=2,trust=8});
        }
        PlayerPrefs.SetString("pf_tank_v1",JsonUtility.ToJson(data));PlayerPrefs.Save();EditorSceneManager.OpenScene("Assets/Scenes/Tank.unity");
        running=true;controlled=false;checks=samples=errors=moved=0;failure=null;stages.Clear();genomes.Clear();positions.Clear();Application.logMessageReceived+=Log;EditorApplication.isPlaying=true;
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
            if(!controlled){Controlled(fish);controlled=true;fish=FishController.All.Where(f=>f!=null).ToArray();}
            foreach(var f in fish)
            {
                var v=f.GetComponent<ModularFishVisual>();v.Synchronize();Check(!v.UsingOriginalFallback,"production frame complete: "+FishSpecies.IdOf(f)+" / "+f.GetComponent<SpriteRenderer>().sprite.name);
                string id=f.GetComponent<FishIdentity>().Id,genes=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());if(!genomes.ContainsKey(id))genomes[id]=genes;Check(genomes[id]==genes,"live growth never rerolls genes");
                stages.Add(f.State.stage.ToString());if(positions.TryGetValue(id,out var prior)&&Vector3.Distance(prior,f.transform.position)>.01f)moved++;positions[id]=f.transform.position;
                var sr=f.GetComponent<SpriteRenderer>();Check(v.Layer(0).flipX==sr.flipX&&v.Group.sortingOrder==sr.sortingOrder,"animation orientation/depth maintained");
            }
            samples++;
            if(samples==3){Object.FindFirstObjectByType<FishCardController>().Menu.CloseImmediately();}
            if(samples==5)ScreenCapture.CaptureScreenshot(Root+"/new-hatch.png");
            if(samples==12){var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.Open(TankMenuShell.Page.Breeding);}
            if(samples==14)ScreenCapture.CaptureScreenshot(Root+"/breeding.png");
            if(samples==17){var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.SelectPage(TankMenuShell.Page.Shop);menu.BackFromShop();Check(menu.CurrentPage==TankMenuShell.Page.Breeding,"shop returns to breeding");menu.CloseImmediately();}
            if(samples==20){var rect=(RectTransform)GameObject.Find("Fish Speech Canvas").transform;
                var settings=new FishDialogueSettings();var line=new FishDialogueLine("test","Hello, friend.",FishDialogueTone.Bold);
                var speech=FishSpeechBubble.Create(rect,fish[0],line,settings);
                Check(speech.GetComponent<SeaGlassPanel>()==null&&speech.GetComponentInChildren<FishSpeechTail>()==null,"speech has no panel or pointer");
                Check(Mathf.Approximately((float)typeof(FishSpeechBubble).GetField("lifetime",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(speech),settings.Duration(line.Text)),"speech duration unchanged");}
            if(samples==21)ScreenCapture.CaptureScreenshot(Root+"/text-only.png");
            if(samples==26||samples==38||samples==50)
            {
                var rarity=samples==26?FishRarity.Rare:samples==38?FishRarity.UltraRare:FishRarity.Special;
                var subject=fish.First(x=>x.GetComponent<FishGeneticsComponent>().Export().rarity==rarity);
                var reveal=Object.FindFirstObjectByType<FishHatchReveal>();reveal.enabled=false;reveal.enabled=true;
                string before=JsonUtility.ToJson(TankSave.Capture(subject));var rng=UnityEngine.Random.state;
                typeof(FishHatchReveal).GetMethod("OnEvent",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(reveal,new object[]{new FishGameplayEvent(FishGameplayEventType.FishBorn,subject.GetComponent<FishIdentity>().Id)});
                Check(before==JsonUtility.ToJson(TankSave.Capture(subject))&&rng.Equals(UnityEngine.Random.state),"reveal cannot reroll genes or consume RNG");
            }
            if(samples==28||samples==40||samples==52)
            {
                var reveal=Object.FindFirstObjectByType<FishHatchReveal>();Check(reveal.Current!=null,"rarity reveal visible");
                var cg=GameObject.Find("Hatch reveal").GetComponent<CanvasGroup>();Check(!cg.blocksRaycasts&&!cg.interactable,"reveal is click-through");
                foreach(var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Where(t=>t.name.StartsWith("Hatch")))Check(!t.isTextTruncated,"hatch copy fits: "+t.name);
                ScreenCapture.CaptureScreenshot(Root+"/hatch-"+reveal.Current.rarity+".png");
            }
            if(samples==65)Object.FindFirstObjectByType<FishCardController>().Menu.OpenDetails(fish[3].State);
            if(samples==67)ScreenCapture.CaptureScreenshot(Root+"/dark-special-details.png");
            if(samples==70)Object.FindFirstObjectByType<FishCardController>().Menu.SelectPage(TankMenuShell.Page.Shop);
            if(samples==72)ScreenCapture.CaptureScreenshot(Root+"/shop.png");
            if(samples==74)Object.FindFirstObjectByType<FishCardController>().Menu.CloseImmediately();
            double elapsed=EditorApplication.timeSinceStartup-started;
            File.WriteAllText(Root+"/progress.txt",elapsed.ToString("F0")+"s / 120s; samples="+samples+"; stages="+string.Join(",",stages));
            if(elapsed>=120){Check(stages.Contains("0")&&stages.Contains("1")&&stages.Contains("2"),"natural fry juvenile adult transitions");Check(moved>0,"live movement observed");EditorApplication.isPlaying=false;}
            if(errors>0)throw new Exception(failure);
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
    static void Controlled(FishController[] fish)
    {
        checks+=FishCollectionVerification.Run(FishCollectionService.Ensure());
        PresentationChecks(fish);
        // Missing base/variant/frame/catalog must reveal the untouched production renderer immediately.
        var f=fish[0];var v=f.GetComponent<ModularFishVisual>();var sr=f.GetComponent<SpriteRenderer>();var c=v.catalog.ForStage(f.State.stage);var g=f.GetComponent<FishGeneticsComponent>().Export();var frame=c.Find(g.Visual,sr.sprite);
        var full=frame.fullOverride;frame.fullOverride=null;v.Synchronize();Check(v.UsingOriginalFallback&&!sr.forceRenderingOff,"missing special override fallback");frame.fullOverride=full;v.Synchronize();Check(!v.UsingOriginalFallback,"restored special recovers");
        var ordinary=fish[4];var ov=ordinary.GetComponent<ModularFishVisual>();var oc=ov.catalog.ForStage(ordinary.State.stage);var of=oc.Find(ordinary.GetComponent<FishGeneticsComponent>().Export().Visual,ordinary.GetComponent<SpriteRenderer>().sprite);var layer=of.layers[1];of.layers[1]=null;ov.Synchronize();Check(ov.UsingOriginalFallback,"missing body layer fallback");of.layers[1]=layer;ov.Synchronize();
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
        var book=FishCollectionService.Ensure();for(int cycle=0;cycle<3;cycle++){book.enabled=false;book.enabled=true;}book.DebugReset();
        Object.DestroyImmediate(fish[9].gameObject);var beforeIds=FishController.All.Select(x=>x.GetComponent<FishIdentity>().Id).ToArray();
        var breeding=Object.FindFirstObjectByType<BreedingManager>();typeof(BreedingManager).GetMethod("SpawnFry",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(breeding,new object[]{fish[0],fish[1],Vector2.zero});
        Check(!Object.FindFirstObjectByType<FishCardController>().Menu.IsOpen,"confirmed birth does not interrupt tank with Details");
        var baby=FishController.All.Single(x=>!beforeIds.Contains(x.GetComponent<FishIdentity>().Id));var bv=baby.GetComponent<ModularFishVisual>();bv.Synchronize();Check(baby.State.stage==0&&!bv.UsingOriginalFallback,"real newborn automatically uses fry genes");Check(baby.GetComponentsInChildren<SpriteRenderer>().Count(r=>r.transform.parent!=null&&r.transform.parent.name=="__FINPALS_GeneLayers")==7,"clone owns exactly seven visual layers");
        Check(FishController.All.Count==11,"eleven fish after birth");
        Object.FindFirstObjectByType<FishCardController>().OpenCardFor(baby.State);
        Check(Object.FindFirstObjectByType<FishCardController>().Menu.CurrentPage==TankMenuShell.Page.Details,"manual newborn tap still opens Details");
        Object.FindFirstObjectByType<FishCardController>().Menu.CloseImmediately();
        var newbornKey=FishCollection.VariantKey(baby.GetComponent<FishGeneticsComponent>().Export());
        Check(book.Data.discoveries.Any(d=>d.key==newbornKey&&d.origin==FishDiscoveryOrigin.Bred),"confirmed hatch immediately discovers offspring");
        var first=book.Data.discoveries.First(d=>d.key==newbornKey);long date=first.firstRecordedUnixMs;int records=book.Data.discoveries.Count;
        book.Observe(baby,date+10000);Check(records==book.Data.discoveries.Count&&date==first.firstRecordedUnixMs,"repeat observation preserves first discovery");
        foreach(var owned in FishController.All)book.Observe(owned);
        Check(book.Owned().Count==11,"owned count excludes temporary previews");
        string savedBook=PlayerPrefs.GetString(FishCollection.SaveKey);book.Reload();Check(savedBook==JsonUtility.ToJson(book.Data),"collection survives service reload");
        var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.Open(TankMenuShell.Page.Collection);
        Check(menu.CurrentPage==TankMenuShell.Page.Collection&&menu.Collection.IsOpen,"collection navigation");
        menu.SelectPage(TankMenuShell.Page.Shop);menu.BackFromShop();Check(menu.CurrentPage==TankMenuShell.Page.Collection,"shop returns to collection");
        menu.SelectPage(TankMenuShell.Page.Tasks);menu.SelectPage(TankMenuShell.Page.Fish);menu.Open(TankMenuShell.Page.Collection);
        string realBook=PlayerPrefs.GetString(FishCollection.SaveKey);book.DebugReset();menu.Collection.Refresh();
        menu.Collection.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="BookFilter2").onClick.Invoke();
        var text=string.Join(" ",menu.Collection.GetComponentsInChildren<TMPro.TMP_Text>().Select(t=>t.text));
        Check(!text.Contains("Auroraveil")&&!text.Contains("Eclipseflare")&&!text.Contains("Goldfish parents"),"hidden entries and recipes are secret");
        PlayerPrefs.SetString(FishCollection.SaveKey,realBook);book.Reload();menu.Collection.Refresh();
        Check(menu.Collection.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text=="Auroraveil"),"discovered hidden entry visible");

    }
    static void PresentationChecks(FishController[] fish)
    {
        var menu=Object.FindFirstObjectByType<FishCardController>().Menu;
        menu.CloseImmediately();
        foreach(var subject in fish)
        {
            var source=subject.GetComponent<SpriteRenderer>();var visual=subject.GetComponent<ModularFishVisual>();var original=source.color;
            source.color=new Color(0,0,0,.6f);visual.Synchronize();
            Check(visual.Layer(0).color==new Color(1,1,1,.6f),"legacy black tint cannot blacken authored genes; fade retained");
            source.color=original;visual.Synchronize();
            var canvas=PixelUI.CreateCanvas("Preview test",100);var go=new GameObject("Preview",typeof(RectTransform),typeof(UnityEngine.UI.Image));go.transform.SetParent(canvas.transform,false);
            ((RectTransform)go.transform).sizeDelta=new Vector2(180,90);var preview=go.AddComponent<FishDetailsPreview>();
            var recolor=subject.GetComponent<FishRecolor>();float brightness=recolor!=null?recolor.brightness:1;if(recolor!=null)recolor.brightness=0;
            preview.Bind(subject.State);Check(preview.UsesGenes,"Details uses saved genes rather than legacy brightness");
            Check(go.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.name.StartsWith("GenePreview")&&i.sprite!=null&&i.color.maxColorComponent>0),"gene preview remains visible");
            preview.Advance(.5f);Check(preview.FrameCount>0,"gene preview retains swim animation");
            if(recolor!=null)recolor.brightness=brightness;Object.DestroyImmediate(canvas.gameObject);
        }
    }
    static void Screenshot(){var camera=Camera.main;var old=camera.targetTexture;var rt=RenderTexture.GetTemporary(1280,720,24);var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var t=new Texture2D(1280,720,TextureFormat.RGBA32,false);t.ReadPixels(new Rect(0,0,1280,720),0,0);t.Apply();File.WriteAllBytes(Root+"/live-tank.png",t.EncodeToPNG());Object.DestroyImmediate(t);camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
}
