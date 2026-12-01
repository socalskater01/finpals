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
public static class TankHomeVerification
{
    const string Root="TrainingRuns/Phase12N-Home/live";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static int targetSeconds=120;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static TankHomeVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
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
        targetSeconds=35;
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
    static void Tick()
    {
        if(!running||!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        try
        {
            var fish=FishController.All.Where(f=>f!=null).ToArray();var controller=FishCardController.Instance;var menu=controller.Menu;
            Check(fish.Length==11,"all eleven fish retained");samples++;
            if(samples==1)
            {
                Check(menu.IsOpen&&menu.CurrentPage==TankMenuShell.Page.Fish,"home navigation available at startup");
                Check(!menu.BlocksAquarium&&!controller.MenuOpen,"home does not block aquarium input");
                Check(!menu.transform.Find("Backdrop").gameObject.activeSelf,"no home dimming");
                var panel=Field<RectTransform>(menu,"panel");
                Check(!panel.GetComponent<UnityEngine.UI.Image>().raycastTarget,"no invisible home panel blocker");
                Check(panel.GetComponentsInChildren<SeaGlassGraphic>().All(g=>g.transform.parent!=panel),"no central home background border or shadow");
                Check(menu.Roster.RowCount==0,"old fish list remains removed");
                var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=new Vector2(Screen.width*.5f,Screen.height*.5f)};
                var hits=new List<UnityEngine.EventSystems.RaycastResult>();UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer,hits);
                Check(hits.Count==0,"center of aquarium has no blocking UI raycast");
                ScreenCapture.CaptureScreenshot(Root+"/home-hint.png");
            }
            if(samples==6)
            {
                Check(Field<CanvasGroup>(menu.Roster,"hint").alpha==0,"hint fully faded after four seconds");
                ScreenCapture.CaptureScreenshot(Root+"/home-clear.png");
            }
            if(samples==8)
            {
                Check(controller.HandleWorldClick(fish[0].transform.position),"world fish tap handled from home");
                Check(menu.CurrentPage==TankMenuShell.Page.Details&&controller.MenuOpen,"fish tap opens modal Details");
            }
            if(samples==10)ScreenCapture.CaptureScreenshot(Root+"/details.png");
            if(samples==12)
            {
                menu.Back();Check(menu.CurrentPage==TankMenuShell.Page.Fish&&!controller.MenuOpen,"Details Back restores interactive aquarium home");
                menu.OpenSettings();Check(controller.MenuOpen,"settings still blocks world input");menu.Back();Check(!controller.MenuOpen,"settings Back restores world input");
            }
            if(samples==14)
            {
                foreach(var tab in Field<UnityEngine.UI.Button[]>(menu,"tabs"))
                {
                    tab.onClick.Invoke();Check(menu.CurrentPage.ToString()==tab.name.Substring(3),"navigation route "+tab.name);
                    if(menu.CurrentPage!=TankMenuShell.Page.Fish){Check(controller.MenuOpen,"destination modal blocks input");menu.Back();}
                }
                menu.SelectPage(TankMenuShell.Page.Collection);
            }
            if(samples==16)ScreenCapture.CaptureScreenshot(Root+"/collection.png");
            if(samples==18){menu.Back();menu.Close();}
            if(samples==20){Check(!menu.IsOpen&&!controller.MenuOpen,"compact X can hide overlay");controller.OpenRoster();}
            foreach(var f in fish)
            {
                var id=f.GetComponent<FishIdentity>().Id;var g=JsonUtility.ToJson(f.GetComponent<FishGeneticsComponent>().Export());
                if(!genomes.ContainsKey(id))genomes[id]=g;Check(genomes[id]==g,"identity and genes retained");
            }
            double elapsed=EditorApplication.timeSinceStartup-started;
            File.WriteAllText(Root+"/progress.txt",elapsed.ToString("F0")+"s; samples="+samples+"; checks="+checks);
            if(elapsed>=targetSeconds)EditorApplication.isPlaying=false;
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
}
