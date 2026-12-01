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
public static class FishMoreMenuVerification
{
    const string Root="TrainingRuns/Phase12N-MoreMenu/live";
    [Serializable] sealed class Pref {public string key,text;public int kind,integer;public float number;}
    static List<Pref> prefs;static SceneSetup[] scenes;static UnityEngine.Random.State random;
    static FishSpec[] pair;static bool running,background;static double started,next;static int checks,samples,errors;static string failure;
    static int targetSeconds=120;
    static bool controlled;static readonly HashSet<string> stages=new HashSet<string>();static readonly Dictionary<string,string> genomes=new Dictionary<string,string>();
    static readonly Dictionary<string,Vector3> positions=new Dictionary<string,Vector3>();static int moved;
    static FishMoreMenuVerification(){EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;}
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
        targetSeconds=20;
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
        if(!running||!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        try
        {
            var controller=FishCardController.Instance;var menu=controller.Menu;var fish=FishController.All.First();samples++;
            Check(FishController.All.Count==11,"eleven fish retained");
            if(samples==1){Check(!menu.IsOpen,"tank starts clear");controller.HandleWorldClick(fish.transform.position);}
            if(samples==3){Check(menu.CurrentPage==TankMenuShell.Page.Details,"tap opens Details");var more=Button(menu,"DetailsBack");Check(more.GetComponentInChildren<TMPro.TMP_Text>().text=="MORE","Details button says MORE");ScreenCapture.CaptureScreenshot(Root+"/details-more.png");}
            if(samples==5){Button(menu,"DetailsBack").onClick.Invoke();Check(menu.CurrentPage==TankMenuShell.Page.Fish&&menu.IsOpen&&menu.Roster.RowCount==11,"MORE opens roster with all fish");}
            if(samples==7)ScreenCapture.CaptureScreenshot(Root+"/tank-menu.png");
            if(samples==9)
            {
                var tabs=Field<UnityEngine.UI.Button[]>(menu,"tabs");
                Check(tabs.Select(b=>b.GetComponentInChildren<UnityEngine.UI.Text>().text).SequenceEqual(new[]{"TANK","BREEDING","COLLECTION","TASKS"}),"menu tabs correct");
                foreach(var tab in tabs){tab.onClick.Invoke();Check(menu.CurrentPage.ToString()==tab.name.Substring(3),"tab destination");}
                menu.SelectPage(TankMenuShell.Page.Fish);menu.Roster.GetComponentsInChildren<UnityEngine.UI.Button>().Last(b=>b.name=="FishRow0").onClick.Invoke();Check(menu.CurrentPage==TankMenuShell.Page.Details,"roster row opens Details");Button(menu,"DetailsBack").onClick.Invoke();Check(menu.Roster.RowCount==11,"MORE returns full list");
            }
            if(samples==11)menu.Close();
            if(samples==13)Check(!menu.IsOpen&&!controller.MenuOpen,"close returns clear aquarium");
            File.WriteAllText(Root+"/progress.txt",samples+" samples; "+checks+" checks");
            if(EditorApplication.timeSinceStartup-started>=targetSeconds)EditorApplication.isPlaying=false;
        }
        catch(Exception e){failure=e.ToString();EditorApplication.isPlaying=false;}
    }
}
