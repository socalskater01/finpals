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
public static class HermitShopVerification
{
    const string Root="TrainingRuns/Phase12N/live";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static int targetSeconds=120;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static HermitShopVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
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
        targetSeconds=100;
        scenes=EditorSceneManager.GetSceneManagerSetup();if(scenes.Any(s=>string.IsNullOrEmpty(s.path))||Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new Exception("Save scenes first");
        Directory.CreateDirectory(Root);prefs=CapturePrefs();File.WriteAllText(Root+"/prefs-backup.json",JsonUtility.ToJson(new PrefList{items=prefs}));
        pair=GameData.StartingPair.ToArray();GameData.Clear();random=UnityEngine.Random.state;background=Application.runInBackground;Application.runInBackground=true;
        var data=new TankSaveData{schemaVersion=4};var reg=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();var rng=new GeneticsRandom(12005);
        for(int i=0;i<11;i++)
        {
            string species=i<4?"goldfish":reg[i].id;FishGenome g;
            g=OffspringExpansionContent.Recipes()[i<4?i+6:(i-4)%6].Genome(species);
            data.fish.Add(new FishSave{species=species,name="12N "+i,genetics=i==10?null:g,stage=0,growth=0,scale=1,x=(i%6-2.5f)*1.5f,y=(i/6==0?1:-1),energy=8,hunger=2,trust=8});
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
    static T Field<T>(object target,string name) => (T)target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    static UnityEngine.UI.Button Button(Component root,string name) => root.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b=>b.name==name);
    static ShopItemCard[] Cards(UpgradesUI shop) => shop.GetComponentsInChildren<ShopItemCard>().Where(c=>c.gameObject.activeInHierarchy).ToArray();
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
    static void Call(object target,string name)=>target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
    static HermitMerchant crab;
    static float visitLeft;
    static ShopItem[] extras;
    static void Tick()
    {
        if(!running||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        try
        {
            var fish=FishController.All.Where(f=>f!=null).ToArray();Check(fish.Length==11,"eleven production fish");
            var menu=FishCardController.Instance.Menu;
            if(!controlled)
            {
                Navigation(menu,fish);
                Check(HermitMerchant.Active==null,"merchant initially absent");
                menu.Open(TankMenuShell.Page.Shop);Check(MerchantUI.Instance==null||!MerchantUI.Instance.IsOpen,"shop unavailable between visits");
                var visits=MerchantVisits.Instance;
                Check(visits.everyMinutes==30&&visits.firstVisitMinutes==3&&visits.stayMinutes==3,"production repeated visit schedule retained");
                visits.SendNow(); crab=HermitMerchant.Active; Check(crab!=null,"merchant arrives");
                MerchantUI.Show(crab);Check(MerchantUI.Instance==null||!MerchantUI.Instance.IsOpen,"cannot shop during arrival");
                // Fast-forward just the crab's travel for this fixture; normal state transition still runs.
                Set(crab,"x",Field<float>(crab,"targetX"));controlled=true;
            }
            samples++;
            if(samples==3)
            {
                Check(crab.IsReady,"arrival opens merchant");Check(HermitMerchant.TryTap(crab.GetComponent<SpriteRenderer>().bounds.center),"real crab hit test opens shop");Check(MerchantUI.Instance.IsOpen,"tap route opens merchant catalog");
                Check(!menu.IsOpen,"merchant replaces prior menu");CatalogChecks(MerchantUI.Instance.Catalog,fish);
                visitLeft=crab.StayLeft;
            }
            if(samples==5){Check(crab.StayLeft==visitLeft,"visit timer pauses while browsing");Capture("fish");}
            if(samples==7)MerchantUI.Instance.Catalog.SelectCategory(UpgradesUI.Category.Fry);
            if(samples==9)Capture("fry");
            if(samples==11)MerchantUI.Instance.Catalog.SelectCategory(UpgradesUI.Category.Seahorses);
            if(samples==13)Capture("seahorses");
            if(samples==15)MerchantUI.Instance.Catalog.SelectCategory(UpgradesUI.Category.Decor);
            if(samples==17)Capture("decorations");
            if(samples==19)MerchantUI.Instance.Catalog.SelectCategory(UpgradesUI.Category.Supplies);
            if(samples==21)Capture("supplies");
            if(samples==23)
            {
                MerchantUI.Instance.ShowSpecials();var stock=crab.Stock;int s=Wallet.Shells,p=Wallet.Pearls,n=stock.swapLeft;
                Call(MerchantUI.Instance,"Swap");Check(stock.swapLeft==n-1&&Wallet.Shells==s-stock.swapShells&&Wallet.Pearls==p+1,"original pearl swap and price reachable");
            }
            if(samples==25)Capture("visit-specials");
            if(samples==27){MerchantUI.Instance.ShowCatalog();Check(MerchantUI.Instance.Catalog.IsOpen,"specials Back returns catalog");}
            if(samples==29)
            {
                var stock=crab.Stock;int n=stock.swapLeft;MerchantUI.Instance.Close();MerchantUI.Show(crab);
                Check(object.ReferenceEquals(stock,crab.Stock)&&crab.Stock.swapLeft==n,"close/reopen never replenishes visit stock");
                var shop=MerchantUI.Instance.Catalog;shop.SelectCategory(UpgradesUI.Category.Fish);
                var card=Cards(shop).First(c=>c.Item is FishShopOffer);var offer=(FishShopOffer)card.Item;
                var ids=fish.Select(f=>f.GetComponent<FishIdentity>().Id).ToArray();int shells=Wallet.Shells,pearls=Wallet.Pearls;
                card.Action.onClick.Invoke();Check(shop.HasModalOpen,"card opens purchase confirmation");
                Field<UnityEngine.UI.Button>(shop,"cBtn").onClick.Invoke();
                var bought=FishController.All.Single(f=>!ids.Contains(f.GetComponent<FishIdentity>().Id));
                Check(shells-Wallet.Shells==offer.shellCost&&pearls-Wallet.Pearls==offer.pearlCost,"real UI purchase exact price");
                Check(!MerchantUI.Instance.IsOpen,"purchase returns aquarium");
                var saved=TankSave.Capture(bought);Object.DestroyImmediate(bought.gameObject);
                var loaded=TankSave.Spawn(JsonUtility.FromJson<FishSave>(JsonUtility.ToJson(saved)));
                Check(loaded.GetComponent<FishIdentity>().Id==saved.fishId,"UI purchase identity survives save/load");Object.DestroyImmediate(loaded.gameObject);
                menu.Open();
            }
            if(samples==31)Capture("tank");
            if(samples==33)menu.SelectPage(TankMenuShell.Page.Tasks);
            if(samples==35)Capture("tasks");
            if(samples==37)menu.SelectPage(TankMenuShell.Page.Breeding);
            if(samples==39)Capture("breeding");
            if(samples==41)menu.SelectPage(TankMenuShell.Page.Collection);
            if(samples==43)Capture("collection");
            if(samples==45)menu.OpenDetails(fish[0].State);
            if(samples==47)Capture("details");
            if(samples==49){menu.Back();Check(menu.CurrentPage==TankMenuShell.Page.Fish,"Details returns Tank");menu.CloseImmediately();}
            if(samples==51)
            {
                MerchantUI.Show(crab);Set(crab,"stayLeft",.1f);visitLeft=crab.StayLeft;
            }
            if(samples==53){Check(crab.StayLeft==visitLeft&&!crab.IsLeaving,"browse protects expiring visit");MerchantUI.Instance.Close();}
            if(samples==55){Check(crab.IsLeaving,"closed shop permits departure");MerchantUI.Show(crab);Check(!MerchantUI.Instance.IsOpen,"departing merchant rejects browsing");Set(crab,"x",Field<float>(crab,"exitX"));}
            if(samples==57){Check(HermitMerchant.Active==null,"merchant leaves tank");Set(MerchantVisits.Instance,"nextUtc",DateTime.UtcNow);}
            if(samples==59){Check(HermitMerchant.Active!=null,"next visit returns via existing scheduler");crab=HermitMerchant.Active;Set(crab,"x",Field<float>(crab,"targetX"));}
            if(samples==61){MerchantUI.Show(crab);Check(MerchantUI.Instance.IsOpen,"next visit catalog opens");MerchantUI.Instance.Close();}
            if(samples==65) extras=DecorationManager.Instance.catalog.Cast<ShopItem>().Concat(WaterEffectManager.Instance.catalog).Concat(CritterManager.Instance.catalog).Where(x=>x!=null).ToArray();
            if(samples>=66&&samples<66+extras.Length) BuyExtra(extras[samples-66]);
            if(samples==80)
            {
                MerchantUI.Show(crab);MerchantUI.Instance.ShowSpecials();int n=crab.Stock.mysteryLeft;
                var ids=FishController.All.Select(f=>f.GetComponent<FishIdentity>().Id).ToArray();
                Call(MerchantUI.Instance,"OpenMystery");Check(crab.Stock.mysteryLeft==n-1,"mystery purchase retained");
                foreach(var f in FishController.All.Where(f=>!ids.Contains(f.GetComponent<FishIdentity>().Id)).ToArray())Object.DestroyImmediate(f.gameObject);
                MerchantUI.Instance.Close();
            }
            foreach(var f in fish)
            {
                string id=f.GetComponent<FishIdentity>().Id,g=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());
                if(!genomes.ContainsKey(id))genomes[id]=g;Check(genomes[id]==g,"genes unchanged");
            }
            double elapsed=EditorApplication.timeSinceStartup-started;
            File.WriteAllText(Root+"/progress.txt",elapsed.ToString("F0")+"s; samples="+samples+"; checks="+checks);
            if(elapsed>=targetSeconds)EditorApplication.isPlaying=false;
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
    static void Capture(string name)=>ScreenCapture.CaptureScreenshot(Root+"/"+name+".png");
    static void BuyExtra(ShopItem item)
    {
        // Isolated fixture preferences only; the complete original preference set is restored on exit.
        string key=item is Decoration?"pf_deco_"+item.id+"_owned":item is WaterEffect?"pf_aura_"+item.id+"_owned":"pf_critter_"+item.id+"_count";
        PlayerPrefs.DeleteKey(key);MerchantUI.Show(crab);var shop=MerchantUI.Instance.Catalog;
        shop.SelectCategory(item is Decoration?UpgradesUI.Category.Decor:UpgradesUI.Category.Supplies);
        int sh=Wallet.Shells,pe=Wallet.Pearls;
        Cards(shop).Single(c=>c.Item==item).Action.onClick.Invoke();Check(shop.HasModalOpen,"extra confirmation: "+item.id);
        Field<UnityEngine.UI.Button>(shop,"cBtn").onClick.Invoke();
        Check(sh-Wallet.Shells==item.shellCost&&pe-Wallet.Pearls==item.pearlCost,"exact extra price: "+item.id);
        Check(PlayerPrefs.GetInt(key)==1&&!MerchantUI.Instance.IsOpen,"extra ownership persisted and shop closes: "+item.id);
        if(item is Decoration){Check(DecorationManager.Instance.Placing,"decoration placement reachable");DecorationManager.Instance.FinishPlacement();}
        if(item is WaterEffect w)Check(WaterEffectManager.Instance.IsOn(w),"aura active after purchase");
    }
    static void Navigation(TankMenuShell menu,FishController[] fish)
    {
        menu.Open();var tabs=Field<UnityEngine.UI.Button[]>(menu,"tabs");
        Check(tabs.Select(b=>b.transform.Find("label").GetComponent<UnityEngine.UI.Text>().text).SequenceEqual(new[]{"TANK","COLLECTION","BREEDING","TASKS"}),"exact four main tabs");
        foreach(var tab in tabs)
        {
            tab.onClick.Invoke();Check(menu.CurrentPage.ToString()==tab.name.Substring(3),"main tab route");
            Check(menu.GetComponentsInChildren<CurrencyCounterUI>().Length==0,"no wallet outside Hermit");
            menu.OpenDetails(fish[0].State);menu.Details.OpenMemories();menu.Back();Check(!menu.Details.HasMemoriesOpen,"Memories Back closes popup");
            menu.Back();Check(menu.CurrentPage==TankMenuShell.Page.Fish,"Details always returns Tank");
        }
        Check(menu.Roster.RowCount==0&&menu.Roster.GetComponentsInChildren<UnityEngine.UI.Button>().Length==0,"Your Fish list and duplicate Tasks removed");
        Check(menu.Roster.GetComponentInChildren<UnityEngine.UI.Text>().text=="Tap a fish to inspect.","Tank hint only");
    }
    static void CatalogChecks(UpgradesUI shop,FishController[] fish)
    {
        var tabs=Field<UnityEngine.UI.Button[]>(shop,"tabButtons");
        Check(tabs.Select(b=>b.transform.Find("label").GetComponent<UnityEngine.UI.Text>().text).SequenceEqual(new[]{"FISH","FRY","SEAHORSES","DECORATIONS","SUPPLIES"}),"five merchant categories");
        var reached=new HashSet<ShopItem>();
        foreach(var category in new[]{UpgradesUI.Category.Fish,UpgradesUI.Category.Fry,UpgradesUI.Category.Seahorses,UpgradesUI.Category.Decor,UpgradesUI.Category.Supplies})
        {
            shop.SelectCategory(category);foreach(var card in Cards(shop))
            {
                Check(reached.Add(card.Item),"each offer in exactly one category");Check(card.CardHeight<=112,"compact cards");
                if(card.Item is FishShopOffer o)Check(UpgradesUI.IsSeahorse(o)==(category==UpgradesUI.Category.Seahorses),"seahorses separated");
                Check(card.Action!=null,"purchase handler reachable");
            }
            if(category==UpgradesUI.Category.Fish||category==UpgradesUI.Category.Fry||category==UpgradesUI.Category.Seahorses)
            {
                int tiers=category==UpgradesUI.Category.Fry?5:3;var all=Cards(shop).Select(c=>c.Item).ToArray();var filtered=new HashSet<ShopItem>();
                for(int i=0;i<tiers;i++){shop.CycleFilter();foreach(var c in Cards(shop)){Check((int)((FishShopOffer)c.Item).Rarity==i,"rarity filter exact");filtered.Add(c.Item);}}
                shop.CycleFilter();Check(filtered.SetEquals(all)&&shop.RarityFilter==-1,"filter union retains all offers");
            }
        }
        var expected=new HashSet<ShopItem>(FishShop.Instance.Offers.Cast<ShopItem>());
        foreach(var item in DecorationManager.Instance.catalog)if(item!=null)expected.Add(item);
        foreach(var item in WaterEffectManager.Instance.catalog)if(item!=null)expected.Add(item);
        foreach(var item in CritterManager.Instance.catalog)if(item!=null)expected.Add(item);
        Check(expected.SetEquals(reached),"all existing purchasable catalog items reachable");
        Button(shop,"HowToEarn").onClick.Invoke();Check(shop.HasModalOpen,"earn help reachable");
        shop.GetComponentInParent<HermitShopWindow>().Back();Check(!shop.HasModalOpen&&MerchantUI.Instance.IsOpen,"modal Back retains shop");
        int prior=(int)typeof(ShopPolishVerification).GetField("checks",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        typeof(ShopPolishVerification).GetMethod("ShopChecks",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{fish});
        checks+=(int)typeof(ShopPolishVerification).GetField("checks",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)-prior;
        shop.SelectCategory(UpgradesUI.Category.Fish);
    }
}
