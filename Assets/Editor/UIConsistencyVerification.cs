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
public static class UIConsistencyVerification
{
    const string Root="TrainingRuns/Phase12M/live";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static int targetSeconds=120;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static UIConsistencyVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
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
        targetSeconds=90;
        scenes=EditorSceneManager.GetSceneManagerSetup();if(scenes.Any(s=>string.IsNullOrEmpty(s.path))||Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))throw new Exception("Save scenes first");
        Directory.CreateDirectory(Root);prefs=CapturePrefs();File.WriteAllText(Root+"/prefs-backup.json",JsonUtility.ToJson(new PrefList{items=prefs}));
        pair=GameData.StartingPair.ToArray();GameData.Clear();random=UnityEngine.Random.state;background=Application.runInBackground;Application.runInBackground=true;
        var data=new TankSaveData{schemaVersion=4};var reg=SpeciesRegistry.Get().common.Concat(SpeciesRegistry.Get().rare).Where(s=>s!=null).ToArray();var rng=new GeneticsRandom(12005);
        for(int i=0;i<11;i++)
        {
            string species=i<4?"goldfish":reg[i].id;FishGenome g;
            g=OffspringExpansionContent.Recipes()[i<4?i+6:(i-4)%6].Genome(species);
            data.fish.Add(new FishSave{species=species,name="12M "+i,genetics=i==10?null:g,stage=0,growth=0,scale=1,x=(i%6-2.5f)*1.5f,y=(i/6==0?1:-1),energy=8,hunger=2,trust=8});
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
    static void Tick()
    {
        if(!running||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        try
        {
            var fish=FishController.All.Where(f=>f!=null).ToArray();Check(fish.Length==11,"eleven production fish preserved");
            var menu=FishCardController.Instance.Menu;
            if(!controlled){NavigationChecks(menu,fish);ConsistencyChecks(menu,fish);controlled=true;}
            samples++;
            if(samples==2)menu.Open(TankMenuShell.Page.Fish);
            if(samples==4)Capture("tank");
            if(samples==6){Button(menu.Roster,"DailyTasks").onClick.Invoke();Check(menu.CurrentPage==TankMenuShell.Page.Tasks,"Daily Tasks reachable inside Tank");}
            if(samples==8)Capture("tasks");
            if(samples==10){menu.Back();menu.SelectPage(TankMenuShell.Page.Shop);menu.Shop.SelectCategory(UpgradesUI.Category.Fish);}
            if(samples==12)Capture("fish-shop");
            if(samples==14)menu.Shop.SelectCategory(UpgradesUI.Category.Fry);
            if(samples==16){Capture("fry-shop");var list=Field<TankMenuScroll>(menu.Shop,"listView");Check(list.ViewHeight>=188,"premium showcase still fits");}
            if(samples==18){menu.Shop.SelectCategory(UpgradesUI.Category.Effects);}
            if(samples==20)Capture("supplies");
            if(samples==22)menu.Shop.SelectCategory(UpgradesUI.Category.Decor);
            if(samples==24)Capture("decorations");
            if(samples==26)menu.SelectPage(TankMenuShell.Page.Breeding);
            if(samples==28)Capture("breeding");
            if(samples==30)menu.SelectPage(TankMenuShell.Page.Collection);
            if(samples==32)Capture("collection");
            if(samples==34)menu.OpenDetails(fish[0].State);
            if(samples==36){Capture("details");CheckDetails(menu.Details);}
            if(samples==38)
            {
                var list=Field<TankMenuScroll>(menu.Details,"list");list.Content.anchoredPosition=new Vector2(0,list.Content.rect.height-list.ViewHeight);
            }
            if(samples==40)Capture("details-personality");
            if(samples==42){menu.Details.OpenMemories();Check(menu.Details.HasMemoriesOpen,"memories popup opens");}
            if(samples==44){Capture("memories");menu.Back();Check(!menu.Details.HasMemoriesOpen&&menu.CurrentPage==TankMenuShell.Page.Details,"Back closes Memories first");}
            if(samples==46){menu.Details.BeginRename();Check(menu.Details.IsEditingName,"rename remains reachable");menu.Back();Check(menu.CurrentPage==TankMenuShell.Page.Collection,"Back from Details returns its parent");menu.Home();menu.OpenSettings();}
            if(samples==48){Capture("settings");Check(Button(menu.Settings,"Title").gameObject.activeInHierarchy,"title-screen save route retained");menu.Back();Check(!menu.Settings.IsOpen&&menu.CurrentPage==TankMenuShell.Page.Fish,"Back closes Settings");}
            if(samples==50){Button(menu,"Close").onClick.Invoke();}
            if(samples==52){Check(!menu.IsOpen,"X returns to aquarium");menu.Open(TankMenuShell.Page.Shop);menu.Back();Check(menu.CurrentPage==TankMenuShell.Page.Fish,"direct Shop entry Back returns Tank");menu.Back();}
            if(samples==54)Check(!menu.IsOpen,"Tank Back returns aquarium");
            if(samples==58)
            {
                var canvas=GameObject.Find("Fish Speech Canvas").GetComponent<RectTransform>();
                var settings=new FishDialogueSettings();var line=new FishDialogueLine("test","Hello, friend. Stay a little while?",FishDialogueTone.Bold);
                var speech=FishSpeechBubble.Create(canvas,fish[0],line,settings);
                Check(speech.GetComponent<SeaGlassPanel>()==null&&speech.GetComponentInChildren<FishSpeechTail>()==null,"speech remains text only");
                Check(!speech.Label.raycastTarget&&speech.Label.transform.localScale==Vector3.one,"speech cannot block input and is unscaled");
                Check(Mathf.Approximately(Field<float>(speech,"lifetime"),settings.Duration(line.Text)),"speech timing preserved");
                Check(speech.Label.fontSharedMaterial.GetFloat(TMPro.ShaderUtilities.ID_OutlineWidth)>.1f,"speech contrast outline retained");
            }
            if(samples==59)Capture("text-only-speech");
            if(samples==64)
            {
                var reveal=Object.FindFirstObjectByType<FishHatchReveal>();
                var queue=Field<Queue<FishHatchReveal.Notice>>(reveal,"pending");
                foreach(var rarity in new[]{FishRarity.Rare,FishRarity.UltraRare,FishRarity.Special})
                    queue.Enqueue(new FishHatchReveal.Notice{id="presentation-"+rarity,name="Finley",species="Goldfish",rarity=rarity,features="Soft glow · Bright eyes"});
            }
            if(samples==66||samples==74||samples==83)
            {
                var reveal=Object.FindFirstObjectByType<FishHatchReveal>();
                Check(reveal.Current!=null,"rarity reveal shown");
                Check(Field<TMPro.TMP_Text>(reveal,"heading").color==FishRarityStyle.Accent(reveal.Current.rarity),"hatch tier accent consistent");
                Check(!Field<CanvasGroup>(reveal,"group").blocksRaycasts,"hatch remains non-blocking");
                Capture("hatch-"+reveal.Current.rarity);
            }
            foreach(var f in fish)
            {
                string id=f.GetComponent<FishIdentity>().Id,genes=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());
                if(!genomes.ContainsKey(id))genomes[id]=genes;Check(genomes[id]==genes,"menu routes never change genes");
            }
            if(errors>0)throw new Exception(failure);
            double elapsed=EditorApplication.timeSinceStartup-started;
            File.WriteAllText(Root+"/progress.txt",elapsed.ToString("F0")+"s; samples="+samples+"; checks="+checks);
            if(elapsed>=targetSeconds)EditorApplication.isPlaying=false;
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
    static void Capture(string name) { ScreenCapture.CaptureScreenshot(Root+"/"+name+".png"); }
    static void NavigationChecks(TankMenuShell menu,FishController[] fish)
    {
        menu.Open();var rng=UnityEngine.Random.state;
        string save=PlayerPrefs.GetString("pf_tank_v1");int shells=Wallet.Shells,pearls=Wallet.Pearls;
        var tabs=Field<UnityEngine.UI.Button[]>(menu,"tabs");
        Check(tabs.Length==4,"exactly four major destinations");
        Check(tabs.Select(b=>b.transform.Find("label").GetComponent<UnityEngine.UI.Text>().text).SequenceEqual(new[]{"TANK","SHOP","BREEDING","COLLECTION"}),"major labels correct");
        foreach(var tab in tabs)
        {
            tab.onClick.Invoke();Check(menu.CurrentPage.ToString()==tab.name.Substring(3),"major route "+tab.name);
            Check(((RectTransform)tab.transform).rect.height==24,"major button height standardized");
            if(menu.CurrentPage!=TankMenuShell.Page.Fish){menu.Back();Check(menu.CurrentPage==TankMenuShell.Page.Fish,"major Back consistently returns Tank");}
        }
        menu.SelectPage(TankMenuShell.Page.Shop);var shop=menu.Shop;
        var sub=Field<UnityEngine.UI.Button[]>(shop,"tabButtons");
        Check(sub.Length==5&&sub.Select(b=>b.transform.Find("label").GetComponent<UnityEngine.UI.Text>().text).SequenceEqual(new[]{"FISH","FRY","CRITTERS","DECORATIONS","EFFECTS"}),"five shop child categories");
        var reached=new HashSet<ShopItem>();
        foreach(var category in new[]{UpgradesUI.Category.Fish,UpgradesUI.Category.Fry,UpgradesUI.Category.Critters,UpgradesUI.Category.Decor,UpgradesUI.Category.Effects})
        {
            shop.SelectCategory(category);foreach(var card in Cards(shop))reached.Add(card.Item);
            Check(Cards(shop).Length==shop.CardCount,"all cards active in parent category");
            if(category==UpgradesUI.Category.Fish||category==UpgradesUI.Category.Fry)
            {
                int tiers=category==UpgradesUI.Category.Fish?3:5;var originals=Cards(shop).Select(c=>c.Item).ToArray();var filtered=new HashSet<ShopItem>();
                for(int tier=0;tier<tiers;tier++)
                {
                    Button(shop,"CatalogFilter").onClick.Invoke();Check(shop.RarityFilter==tier,"filter advances deterministically");
                    foreach(var c in Cards(shop)){Check((int)((FishShopOffer)c.Item).Rarity==tier,"rarity filter exact");filtered.Add(c.Item);}
                }
                Check(filtered.SetEquals(originals),"all offers reachable across rarity filters");shop.CycleFilter();Check(shop.RarityFilter==-1&&Cards(shop).Length==originals.Length,"filter returns ALL");
            }
            if(category==UpgradesUI.Category.Critters)
            {
                var all=Cards(shop).Select(c=>c.Item).ToArray();var filtered=new HashSet<ShopItem>();
                shop.CycleFilter();foreach(var c in Cards(shop)){Check(c.Item is FishShopOffer so&&UpgradesUI.IsSeahorse(so),"Seahorses filter");filtered.Add(c.Item);}
                shop.CycleFilter();foreach(var c in Cards(shop)){Check(c.Item is Critter&&!UpgradesUI.IsPet(c.Item),"Helpers filter");filtered.Add(c.Item);}
                shop.CycleFilter();foreach(var c in Cards(shop)){Check(UpgradesUI.IsPet(c.Item),"Pets filter");filtered.Add(c.Item);}
                Check(filtered.SetEquals(all),"all critters reachable through type filters");shop.CycleFilter();
            }
            if(category==UpgradesUI.Category.Effects)
            {
                Check(Cards(shop).All(c=>c.Item is WaterEffect||c.Item is FishCosmetic),"Effects lists the auras, lighting, backdrops and fish cosmetics");
                Check(Button(shop,"BuyPearls").gameObject.activeInHierarchy,"existing pearl acquisition reachable in Effects");
                var all=Cards(shop).Select(c=>c.Item).ToArray();var filtered=new HashSet<ShopItem>();
                foreach(var kind in new[]{WaterEffect.Kind.Aura,WaterEffect.Kind.Lighting,WaterEffect.Kind.Backdrop})
                {shop.CycleFilter();foreach(var c in Cards(shop)){Check(c.Item is WaterEffect we&&we.kind==kind,"Effects "+kind+" filter");filtered.Add(c.Item);}}
                for(int type=4;type<=6;type++){shop.CycleFilter();foreach(var c in Cards(shop)){Check(c.Item is FishCosmetic fc&&UpgradesUI.CosmeticInType(fc,type),"Effects fish cosmetic filter "+type);filtered.Add(c.Item);}}
                Check(filtered.SetEquals(all),"all effects reachable through type filters");shop.CycleFilter();
            }
        }
        var expected=new HashSet<ShopItem>(FishShop.Instance.Offers.Cast<ShopItem>());
        foreach(var item in DecorationManager.Instance.catalog)if(item!=null&&ShopGate.Listed(item))expected.Add(item);   // Olive-only / out-of-season decor isn't in the shop
        foreach(var item in WaterEffectManager.Instance.catalog)if(item!=null)expected.Add(item);
        foreach(var item in CritterManager.Instance.catalog)if(item!=null&&ShopGate.Listed(item))expected.Add(item);
        if(FishCosmetics.Instance!=null)foreach(var item in FishCosmetics.Instance.catalog)if(item!=null&&FishCosmetics.Instance.InShop(item))expected.Add(item);   // seasonal/mythic only when in the shop
        Check(expected.SetEquals(reached),"every existing catalog item reachable exactly through new hierarchy");
        foreach(var item in expected)
        {
            shop.SelectCategory(UpgradesUI.CategoryFor(item));
            var card=Cards(shop).Single(c=>c.Item==item);Check(card.Action!=null,"purchase/placement handler retained: "+item.id);
        }
        shop.SelectCategory(UpgradesUI.Category.Fry);
        typeof(UpgradesUI).GetMethod("ShowConfirm",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(shop,new object[]{FishShop.Instance.Offers.First()});
        Check(shop.HasModalOpen,"purchase confirmation accessible");menu.Back();Check(!shop.HasModalOpen&&menu.CurrentPage==TankMenuShell.Page.Shop,"Back closes shop modal before leaving parent");
        Button(shop,"HowToEarn").onClick.Invoke();Check(shop.HasModalOpen,"How to Earn reachable");menu.Back();
        shop.SelectCategory(UpgradesUI.Category.Tank);Check(shop.CurrentCategory==UpgradesUI.Category.Decor,"old decor/tank route maps safely");
        shop.SelectCategory(UpgradesUI.Category.Auras);Check(shop.CurrentCategory==UpgradesUI.Category.Effects&&Cards(shop).All(c=>c.Item is WaterEffect),"old Aura route maps safely");
        shop.CycleFilter();
        foreach(var origin in new[]{TankMenuShell.Page.Fish,TankMenuShell.Page.Shop,TankMenuShell.Page.Breeding,TankMenuShell.Page.Collection,TankMenuShell.Page.Tasks})
        {
            menu.SelectPage(origin);menu.OpenDetails(fish[0].State);
            foreach(FishDetailStat stat in Enum.GetValues(typeof(FishDetailStat)))
            {
                menu.Details.OpenStat(stat);Check(menu.Details.HasInfoOpen,"all stat explanations reachable");menu.Back();Check(!menu.Details.HasInfoOpen&&menu.CurrentPage==TankMenuShell.Page.Details,"stat Back remains in Details");
            }
            menu.Back();Check(menu.CurrentPage==origin,"Details Back restores origin "+origin);
        }
        Check(shells==Wallet.Shells&&pearls==Wallet.Pearls&&save==PlayerPrefs.GetString("pf_tank_v1")&&rng.Equals(UnityEngine.Random.state),"navigation/filtering writes no wallet, tank save or gameplay RNG");
        // Reuse existing isolated offer regression checks without changing their implementation.
        int prior=(int)typeof(ShopPolishVerification).GetField("checks",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        typeof(ShopPolishVerification).GetMethod("ShopChecks",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{fish});
        checks+=(int)typeof(ShopPolishVerification).GetField("checks",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)-prior;
        menu.Home();
    }
    static void ConsistencyChecks(TankMenuShell menu,FishController[] fish)
    {
        foreach(FishRarity rarity in Enum.GetValues(typeof(FishRarity)))
        {
            var notice=new FishHatchReveal.Notice{rarity=rarity};
            Check(notice.RarityLabel==FishRarityStyle.Label(rarity),"shared hatch rarity name");
        }
        menu.SelectPage(TankMenuShell.Page.Shop);menu.Shop.SelectCategory(UpgradesUI.Category.Fry);
        foreach(var card in Cards(menu.Shop))
        {
            var offer=(FishShopOffer)card.Item;
            Check(Field<UnityEngine.UI.Text>(card,"state").color==FishRarityStyle.Accent(offer.Rarity),"shop rarity color matches shared style");
            if(offer.Rarity>=FishRarity.Rare)Check(card.transform.Find("RarityBadge").GetComponentInChildren<UnityEngine.UI.Text>().color==FishRarityStyle.Accent(offer.Rarity),"premium badge consistent");
            Check(card.transform.Find("RareMark")==null,"redundant plus marker removed");
        }
        foreach(var f in fish)
        {
            menu.OpenDetails(f.State);var g=f.GetComponent<FishGeneticsComponent>().Export();
            var rarity=Field<TMPro.TMP_Text>(menu.Details,"rarityText");
            Check(rarity.text==FishRarityStyle.Label(g.rarity).ToUpperInvariant()&&rarity.color==FishRarityStyle.Accent(g.rarity),"Details shows actual saved rarity");
        }
        menu.SelectPage(TankMenuShell.Page.Collection);
        foreach(var filter in Field<UnityEngine.UI.Button[]>(menu.Collection,"filters"))
        {
            filter.onClick.Invoke();Check(((RectTransform)filter.transform).rect.height==24,"Collection filter height standardized");
            foreach(var entry in menu.Collection.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b=>b.name.StartsWith("Entry")).Take(3).ToArray())
            {
                entry.onClick.Invoke();var label=menu.Collection.GetComponentsInChildren<TMPro.TMP_Text>().First(t=>t.name=="DiscoveryRarity");
                if(!string.IsNullOrEmpty(label.text))
                {
                    var rarity=Enum.GetValues(typeof(FishRarity)).Cast<FishRarity>().First(r=>label.text.StartsWith(FishRarityStyle.Label(r).ToUpperInvariant()));
                    Check(label.color==FishRarityStyle.Accent(rarity),"Collection rarity color consistent");
                }
            }
        }
        menu.Home();
    }
    static void CheckDetails(FishDetailsUI details)
    {
        var cards=new[]{Field<UnityEngine.UI.Image>(details,"identityCard"),Field<UnityEngine.UI.Image>(details,"bondCard"),Field<UnityEngine.UI.Image>(details,"needsCard"),Field<UnityEngine.UI.Image>(details,"personalityCard")};
        for(int i=1;i<cards.Length;i++)
        {
            var a=cards[i-1].rectTransform;var b=cards[i].rectTransform;
            Check(-b.anchoredPosition.y>=-a.anchoredPosition.y+a.rect.height+9*details.LayoutUnit,"Details section spacing/no overlap");
        }
        Check(details.GetComponentsInChildren<SeaGlassStatBar>().Length==7,"all seven stats retained");
        foreach(var label in details.GetComponentsInChildren<TMPro.TMP_Text>())Check(label.transform.localScale==Vector3.one,"TMP local scale unchanged");
        Check(Field<UnityEngine.UI.Image[]>(details,"traitChips").All(c=>c.transform.parent==cards[3].transform),"descriptive traits grouped with Personality");
        var list=Field<TankMenuScroll>(details,"list");var memories=Button(details,"Memories").GetComponent<RectTransform>();
        Check(list.Content.rect.height>=-memories.anchoredPosition.y+memories.rect.height/2,"Memories reachable inside scroll bounds");
    }
}
