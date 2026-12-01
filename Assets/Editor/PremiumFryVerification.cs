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
public static class PremiumFryVerification
{
    const string Root="TrainingRuns/Phase12K/live";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static int targetSeconds=120;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static PremiumFryVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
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
    public static void BeginCountsOnly(){Begin(true);targetSeconds=10;}
    public static void Begin(bool quick=false)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Idle Edit mode required");
        targetSeconds=quick?60:120;
        scenes=EditorSceneManager.GetSceneManagerSetup();if(scenes.Any(s=>string.IsNullOrEmpty(s.path))||Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new Exception("Save scenes first");
        Directory.CreateDirectory(Root);prefs=CapturePrefs();File.WriteAllText(Root+"/prefs-backup.json",JsonUtility.ToJson(new PrefList{items=prefs}));
        pair=GameData.StartingPair.ToArray();GameData.Clear();random=UnityEngine.Random.state;background=Application.runInBackground;Application.runInBackground=true;
        var data=new TankSaveData{schemaVersion=4};var reg=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();var rng=new GeneticsRandom(12005);
        for(int i=0;i<11;i++)
        {
            string species=i<4?"goldfish":reg[i].id;FishGenome g;
            g=OffspringExpansionContent.Recipes()[i<4?i+6:(i-4)%6].Genome(species);
            data.fish.Add(new FishSave{species=species,name="12K "+i,genetics=i==10?null:g,stage=0,growth=0,scale=1,x=(i%6-2.5f)*1.5f,y=(i/6==0?1:-1),energy=8,hunger=2,trust=8});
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
                File.WriteAllText(Root+"/verification.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{mode=targetSeconds<120?"targeted follow-up":"full live",status=failure==null?"PASS":"FAIL",failure,checks,samples,seconds=EditorApplication.timeSinceStartup-started,errors,moved,observedStages=stages.ToArray(),frozen=FinpalsBrainReleaseLock.Verify(true),saveAndRngRestored=true},Newtonsoft.Json.Formatting.Indented));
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
            if(!controlled){Controlled(fish);GrowthChecks();controlled=true;fish=FishController.All.Where(f=>f!=null).ToArray();}
            foreach(var f in fish)
            {
                var v=f.GetComponent<ModularFishVisual>();v.Synchronize();Check(!v.UsingOriginalFallback||v.UsingLegacyArtwork,"production frame complete: "+FishSpecies.IdOf(f)+" / "+f.GetComponent<SpriteRenderer>().sprite.name);
                string id=f.GetComponent<FishIdentity>().Id,genes=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());if(!genomes.ContainsKey(id))genomes[id]=genes;Check(genomes[id]==genes,"live growth never rerolls genes");
                stages.Add(f.State.stage.ToString());if(positions.TryGetValue(id,out var prior)&&Vector3.Distance(prior,f.transform.position)>.01f)moved++;positions[id]=f.transform.position;
                var sr=f.GetComponent<SpriteRenderer>();Check(v.UsingLegacyArtwork?!sr.forceRenderingOff:v.Layer(0).flipX==sr.flipX&&v.Group.sortingOrder==sr.sortingOrder,"animation orientation/depth maintained");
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
            if(samples==26){var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.Open(TankMenuShell.Page.Shop);menu.Shop.SelectCategory(UpgradesUI.Category.Fry);}
            if(samples==28)ScreenCapture.CaptureScreenshot(Root+"/fry-shop.png");
            if(samples==31){var menu=Object.FindFirstObjectByType<FishCardController>().Menu;var special=FishShop.Instance.Offers.Last();
                typeof(UpgradesUI).GetMethod("ShowConfirm",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(menu.Shop,new object[]{special});}
            if(samples==33)ScreenCapture.CaptureScreenshot(Root+"/special-confirm.png");
            if(samples==35)
            {
                var menu=Object.FindFirstObjectByType<FishCardController>().Menu;var offer=FishShop.Instance.Offers.Last();
                var ids=FishController.All.Select(f=>f.GetComponent<FishIdentity>().Id).ToArray();int balance=Wallet.Shells;
                int born=Object.FindFirstObjectByType<FishHatchReveal>().ReceivedCount;
                typeof(UpgradesUI).GetMethod("DoUnlock",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(menu.Shop,null);
                var acquired=FishController.All.Single(f=>!ids.Contains(f.GetComponent<FishIdentity>().Id));
                Check(Wallet.Shells==balance-offer.shellCost&&!menu.IsOpen,"real confirm button pays and returns to tank");
                Check(Object.FindFirstObjectByType<FishHatchReveal>().ReceivedCount==born,"acquisition is not a false bred hatch");
                Check(JsonUtility.ToJson(acquired.GetComponent<FishGeneticsComponent>().Export())==JsonUtility.ToJson(offer.Genes),"button flow keeps exact premium appearance");
                Object.DestroyImmediate(acquired.gameObject);menu.Open(TankMenuShell.Page.Shop);
            }
            if(samples==29)
            {
                var premium=Object.FindObjectsByType<ShopItemCard>(FindObjectsSortMode.None).Where(c=>c.Item is FishShopOffer o&&o.Stage==0&&o.Rarity>=FishRarity.Rare).ToArray();
                var visibleHeight=((TankMenuScroll)typeof(UpgradesUI).GetField("listView",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(Object.FindFirstObjectByType<FishCardController>().Menu.Shop)).ViewHeight;
                Check(18+170<=visibleHeight,"weekly card and purchase row fit initial viewport");
                Check(premium.Length==6,"six featured offers including weekly Special");
                foreach(var card in premium)
                {
                    Check(card.CardHeight==170,"premium card enlarged");
                    for(int stage=0;stage<3;stage++) Check(card.transform.Find("Stage"+stage)!=null&&card.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.name.StartsWith("PreviewLayer"+stage+"_")),"authored stage preview present");
                    Check(card.transform.Find("RarityBadge")!=null,"clear rarity badge");
                }
                Check(premium.Single(c=>((FishShopOffer)c.Item).Limited).GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text.Contains("LIMIT 1 / WEEK")&&t.text.Contains("ROTATES")),"weekly stock/countdown readable");
            }
            if(samples==30)
            {
                var menu=Object.FindFirstObjectByType<FishCardController>().Menu;
                var view=(RectTransform)typeof(UpgradesUI).GetField("content",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(menu.Shop);
                view.anchoredPosition=new Vector2(0,196);
                ScreenCapture.CaptureScreenshot(Root+"/featured-fry.png");
            }
            if(samples==36){var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.Shop.HideModals();menu.Shop.SelectCategory(UpgradesUI.Category.Fish);}
            if(samples==38)ScreenCapture.CaptureScreenshot(Root+"/adult-shop.png");
            if(samples==42){var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.SelectPage(TankMenuShell.Page.Collection);FishCollectionService.Ensure().DebugReset();menu.Collection.Refresh();}
            if(samples==44)ScreenCapture.CaptureScreenshot(Root+"/unknown-collection.png");
            if(samples==47)
            {
                var menu=Object.FindFirstObjectByType<FishCardController>().Menu;menu.OpenDetails(fish[0].State);menu.BackFromDetails();Check(menu.CurrentPage==TankMenuShell.Page.Collection,"Details returns to originating menu");
                menu.OpenDetails(fish[0].State);menu.SelectPage(TankMenuShell.Page.Shop);menu.BackFromShop();menu.BackFromDetails();Check(menu.CurrentPage==TankMenuShell.Page.Collection,"Shop detour retains Details origin");menu.CloseImmediately();
                menu.OpenDetails(fish[0].State);menu.BackFromDetails();Check(menu.CurrentPage==TankMenuShell.Page.Fish,"world Details returns to Tank roster");menu.CloseImmediately();
            }
            if(samples==51)Object.FindFirstObjectByType<FishCardController>().Menu.OpenDetails(fish[3].State);
            if(samples==53)ScreenCapture.CaptureScreenshot(Root+"/dark-special.png");
            if(samples==55)Object.FindFirstObjectByType<FishCardController>().Menu.CloseImmediately();
            double elapsed=EditorApplication.timeSinceStartup-started;
            File.WriteAllText(Root+"/progress.txt",elapsed.ToString("F0")+"s / "+targetSeconds+"s; samples="+samples+"; stages="+string.Join(",",stages));
            if(elapsed>=targetSeconds){Check(stages.SetEquals(new[]{"0"}),"production growth remains Fry during two-minute run");Check(moved>0,"live movement observed");EditorApplication.isPlaying=false;}
            if(errors>0)throw new Exception(failure);
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
    static void Controlled(FishController[] fish)
    {
        checks+=FishCollectionVerification.Run(FishCollectionService.Ensure());
        ShopChecks(fish);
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
    static void GrowthChecks()
    {
        Check(!FishGrowthClock.DeveloperFastGrowth,"developer acceleration defaults off");
        var rng=UnityEngine.Random.state;
        long epoch=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach(double seconds in new[]{0d,14399d,14400d,86399d,86400d,172800d})
        {
            var save=new FishSave{species="goldfish",name="growth check",stage=0,scale=1,energy=8};
            var f=TankSave.Spawn(save);var clock=new FishGrowthClock();clock.Initialize(f.State,epoch);
            string id=f.GetComponent<FishIdentity>().Id;string genes=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());
            int before=Wallet.Shells;
            var beforeGrowthRng=UnityEngine.Random.state;
            clock.Advance(f.State,epoch+(long)(seconds*1000),0);
            Check(beforeGrowthRng.Equals(UnityEngine.Random.state),"growth makes no RNG draws");
            int expected=seconds>=86400?2:seconds>=14400?1:0;
            Check(f.State.stage==expected,"exact production age boundary "+seconds);
            Check(Wallet.Shells-before==expected*CurrencyManager.Instance.shellsNewLifeStage,"one reward per crossed stage");
            var snapshot=TankSave.Capture(f);Object.DestroyImmediate(f.gameObject);
            f=TankSave.Spawn(JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(snapshot)));
            clock=new FishGrowthClock();clock.Initialize(f.State,epoch+(long)(seconds*1000));
            before=Wallet.Shells;clock.Advance(f.State,epoch+(long)(seconds*1000),0);
            Check(f.State.stage==expected&&Wallet.Shells==before,"restart neither double-ages nor duplicates rewards");
            clock.Advance(f.State,epoch-100000,0);
            Check(f.State.stage==expected&&f.GetComponent<FishIdentity>().Id==id,"rollback retains age and stable identity");
            Check(JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export())==genes,"growth never rerolls genes");
            Object.DestroyImmediate(f.gameObject);
        }
        // Close at one hour, reopen 24h after initial migration: no live frames in between.
        var offline=TankSave.Spawn(new FishSave{species="goldfish",name="offline",stage=0,scale=1});
        var first=new FishGrowthClock();first.Initialize(offline.State,epoch);first.Advance(offline.State,epoch+3600000,0);
        var saved=TankSave.Capture(offline);Object.DestroyImmediate(offline.gameObject);PlayerPrefs.Save();
        offline=TankSave.Spawn(saved);var resumed=new FishGrowthClock();resumed.Initialize(offline.State,epoch+86400000);resumed.Advance(offline.State,epoch+86400000,0);
        Check(offline.State.stage==2,"23 hours closed completes Adult at total age 24h");Object.DestroyImmediate(offline.gameObject);
        foreach(int stage in new[]{0,1,2,3})
        {
            var f=TankSave.Spawn(new FishSave{species="goldfish",name="legacy migration",stage=stage,growth=.5f,scale=1});
            var clock=new FishGrowthClock();clock.Initialize(f.State,epoch);clock.Advance(f.State,epoch,0);
            Check(f.State.stage==stage,"legacy stage preserved "+stage);
            if(stage<2)Check(Mathf.Abs(f.State.growth-.5f)<.0001f,"legacy proportional progress preserved");
            Object.DestroyImmediate(f.gameObject);
        }
        var preview=TankSave.Spawn(new FishSave{species="goldfish",stage=0,scale=1},null,true);
        var pc=new FishGrowthClock();pc.Advance(preview.State,epoch+86400000,10);Check(preview.State.stage==0,"preview excluded from persistent growth");Object.DestroyImmediate(preview.gameObject);
        var fast=TankSave.Spawn(new FishSave{species="goldfish",stage=0,scale=1});
        var fc=new FishGrowthClock();fc.Initialize(fast.State,epoch);FishGrowthClock.DeveloperFastGrowth=true;
        try{fc.Advance(fast.State,epoch,24);Check(fast.State.stage==2,"editor-only 24-second fast growth");}finally{FishGrowthClock.DeveloperFastGrowth=false;Object.DestroyImmediate(fast.gameObject);}

    }
    static void ShopChecks(FishController[] fish)
    {
        var shop=FishShop.Instance;var offers=shop.Offers.ToArray();Check(offers.Length>=24,"adults, fry, ultra-rare and special catalog");
        int shells=Wallet.Shells,pearls=Wallet.Pearls;Wallet.AddShells(100000);Wallet.AddPearls(1000);PlayerPrefs.DeleteKey(FishShopCatalog.StockKey);
        foreach(var offer in offers)
        {
            int sh=Wallet.Shells,pe=Wallet.Pearls,owned=offer.CountInTank();var before=offer.Genes;
            int expectedShells=(offer.Stage==0?new[]{150,300,650,1200,2500}:new[]{250,500,900})[(int)offer.Rarity];
            int expectedPearls=new[]{0,0,1,3,6}[(int)offer.Rarity];
            Check(offer.shellCost==expectedShells&&offer.pearlCost==expectedPearls,"exact requested tier price");
            Check(FishGenetics.Classify(before)==offer.Rarity,"offer uses genuine frozen rarity classification");
            var bought=shop.BuyOffer(offer);Check(bought!=null,"offer purchase succeeds");
            Check(offer.CountInTank()==owned+1,"variant count increments only for matching purchased appearance");
            Check(sh-Wallet.Shells==expectedShells&&pe-Wallet.Pearls==expectedPearls,"exact dual currency debit");
            Check(bought.State.stage==offer.Stage&&bought.State.growth==0,"correct acquired life stage");
            Check(JsonUtility.ToJson(before)==JsonUtility.ToJson(bought.GetComponent<FishGeneticsComponent>().Export()),"preview genes match purchased genes");
            Check(bought.GetComponent<FishIdentity>().CreationSource==FishCreationSource.PurchasedFish,"purchase provenance");
            var save=TankSave.Capture(bought);var loaded=TankSave.Spawn(JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(save)));
            Check(offer.CountInTank()==owned+2,"variant count survives null/empty special-ID save normalization");
            Check(JsonUtility.ToJson(loaded.GetComponent<FishGeneticsComponent>().Export())==JsonUtility.ToJson(before)&&loaded.State.stage==offer.Stage,"purchased genes rarity stage survive real save/spawn");
            loaded.GetComponent<ModularFishVisual>().Synchronize();Check(!loaded.GetComponent<ModularFishVisual>().UsingOriginalFallback,"premium and curated art present after load");
            Object.DestroyImmediate(loaded.gameObject);Object.DestroyImmediate(bought.gameObject);
        }
        var special=offers.Single(o=>o.Limited);int balance=Wallet.Shells;var rng=UnityEngine.Random.state;
        Check(shop.BuyOffer(special)==null&&Wallet.Shells==balance&&rng.Equals(UnityEngine.Random.state),"sold-out purchase changes neither wallet nor RNG");
        Check(PlayerPrefs.GetInt(FishShopCatalog.StockKey)==FishShopCatalog.CurrentWeek,"limited stock persists");
        var rareOffer=offers.First(o=>o.Rarity==FishRarity.Rare);int pearlsBefore=Wallet.Pearls;Wallet.AddPearls(-pearlsBefore);rng=UnityEngine.Random.state;
        Check(shop.BuyOffer(rareOffer)==null&&Wallet.Shells==balance&&rng.Equals(UnityEngine.Random.state),"missing pearls cannot partially charge shells");Wallet.AddPearls(pearlsBefore);
        var next=FishShopCatalog.Build(shop.transform,FishShopCatalog.CurrentWeek+1);Check(next.Single(o=>o.Limited).displayName!=special.displayName,"weekly special rotates");
        foreach(var o in next)Object.DestroyImmediate(o.gameObject);
        PlayerPrefs.SetInt(FishShopCatalog.StockKey,FishShopCatalog.CurrentWeek+1);Check(!FishShopCatalog.Available(special),"clock rollback does not replenish stock");
        Wallet.AddShells(-Wallet.Shells);Wallet.AddPearls(-Wallet.Pearls);rng=UnityEngine.Random.state;
        Check(shop.BuyOffer(offers.First())==null&&rng.Equals(UnityEngine.Random.state),"unaffordable purchase creates no fish or RNG draw");
        Wallet.AddShells(shells+10000);Wallet.AddPearls(pearls+100);PlayerPrefs.DeleteKey(FishShopCatalog.StockKey);
        // Natural-color founders are restored for all existing species; inherited amber remains authored.
        foreach(var species in SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare))
        {
            var saved=new FishSave{species=species.id,name="legacy",stage=2,scale=1,hue=0,sat=1,bri=1};
            var legacy=TankSave.Spawn(saved);var visual=legacy.GetComponent<ModularFishVisual>();visual.Synchronize();
            Check(visual.UsingLegacyArtwork&&!legacy.GetComponent<SpriteRenderer>().forceRenderingOff,"legacy species keeps original native artwork");
            var inherited=legacy.GetComponent<FishGeneticsComponent>().Export();inherited.generation=1;
            legacy.GetComponent<FishGeneticsComponent>().Restore(inherited);visual.enabled=false;visual.enabled=true;visual.Synchronize();
            Check(!visual.UsingLegacyArtwork&&!visual.UsingOriginalFallback,"real inherited amber genes remain amber");
            Object.DestroyImmediate(legacy.gameObject);
        }
        Check(FishController.All.Count==11,"shop fixtures cleaned up");
    }
    static void PresentationChecks(FishController[] fish)
    {
        var menu=Object.FindFirstObjectByType<FishCardController>().Menu;
        menu.CloseImmediately();
        foreach(var subject in fish)
        {
            var source=subject.GetComponent<SpriteRenderer>();var visual=subject.GetComponent<ModularFishVisual>();var original=source.color;
            source.color=new Color(0,0,0,.6f);visual.Synchronize();
            Check(visual.UsingLegacyArtwork||visual.Layer(0).color==new Color(1,1,1,.6f),"legacy black tint cannot blacken authored genes; fade retained");
            source.color=original;visual.Synchronize();
            var canvas=PixelUI.CreateCanvas("Preview test",100);var go=new GameObject("Preview",typeof(RectTransform),typeof(UnityEngine.UI.Image));go.transform.SetParent(canvas.transform,false);
            ((RectTransform)go.transform).sizeDelta=new Vector2(180,90);var preview=go.AddComponent<FishDetailsPreview>();
            var recolor=subject.GetComponent<FishRecolor>();float brightness=recolor!=null?recolor.brightness:1;if(recolor!=null)recolor.brightness=0;
            preview.Bind(subject.State);Check(preview.UsesGenes!=visual.UsingLegacyArtwork,"Details agrees with tank visual selection");
            Check(visual.UsingLegacyArtwork||go.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.name.StartsWith("GenePreview")&&i.sprite!=null&&i.color.maxColorComponent>0),"gene preview remains visible");
            preview.Advance(.5f);Check(preview.FrameCount>0,"gene preview retains swim animation");
            if(recolor!=null)recolor.brightness=brightness;Object.DestroyImmediate(canvas.gameObject);
        }
    }
    static void Screenshot(){var camera=Camera.main;var old=camera.targetTexture;var rt=RenderTexture.GetTemporary(1280,720,24);var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var t=new Texture2D(1280,720,TextureFormat.RGBA32,false);t.ReadPixels(new Rect(0,0,1280,720),0,0);t.Apply();File.WriteAllBytes(Root+"/live-tank.png",t.EncodeToPNG());Object.DestroyImmediate(t);camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
}
