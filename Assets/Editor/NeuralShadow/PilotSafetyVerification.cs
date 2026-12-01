using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

// Controlled admission/withdrawal tests use an explicitly synthetic model output,
// then restore it. The long soak consumes only actual unchanged ONNX outputs.
public static class PilotSafetyVerification
{
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;
    static readonly List<string> passed=new List<string>();
    static void Check(bool value,string label) { if(!value)throw new Exception("Pilot safety: "+label);checks++;passed.Add(label); }
    public static void Run(FishController fish)
    {
        checks=0;passed.Clear();var rng=UnityEngine.Random.state;
        string save=PlayerPrefs.GetString("pf_tank_v1","");var pos=fish.transform.position;
        var state=JsonUtility.ToJson(fish.State);var a=fish.GetComponent<FishBrainAgent>();
        var caps=fish.GetComponent<FishCapabilities>();var oldCaps=caps.available;
        var reef=TankEnvironment.Instance.reef;var reefPos=reef.position;bool reefActive=reef.gameObject.activeSelf;
        var oldMode=a.Mode;float oldTime=Time.timeScale;
        var privateState=typeof(FishController).GetFields(Fields).ToDictionary(f=>f,f=>f.GetValue(fish));
        NeuralShadowRecord r=null;string oldRecord=null;
        try
        {
            fish.State.hunger=0;fish.State.energy=10;caps.available=UtilityTeacherReport.All;
            Check(a.EvaluateNow(),"fresh accepted agent observation");UnityEngine.Object.FindFirstObjectByType<NeuralShadowDriver>().Poll();
            r=FishNeuralShadow.Latest(a.Identity.Id);Check(r!=null,"real production inference exists");oldRecord=JsonUtility.ToJson(r);
            reef.position=new Vector3(-2,0,0);fish.transform.position=Vector3.zero;
            Action reset=()=> {
                NeuralLivePilot.ResetSession();NeuralLivePilot.Enabled=true;
                foreach(string f in new[]{"sleepy","resting","courting"})typeof(FishController).GetField(f,Fields).SetValue(fish,false);
                typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,0f);
                typeof(FishController).GetField("path",Fields).SetValue(fish,null);
                typeof(FishController).GetField("chasing",Fields).SetValue(fish,null);
                fish.State.hunger=0;fish.State.energy=10;caps.available=UtilityTeacherReport.All;a.Mode=oldMode;
                reef.gameObject.SetActive(true);reef.position=new Vector3(-2,0,0);fish.transform.position=Vector3.zero;
                r.neuralAction=7;r.targetId=reef.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                r.sequence=a.LastContext.Sequence;r.timestampUnixMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                r.actionProbability=1;r.confidenceReason=NeuralConfidenceReason.None;r.targetValid=true;Time.timeScale=oldTime;
            };
            reset();var beforeTarget=typeof(FishController).GetField("target",Fields).GetValue(fish);
            Check(NeuralLivePilot.Prepare(fish,out var point)==7&&point==(Vector2)reef.position,"valid observed reef admitted");
            typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
            Check(Vector2.Distance(fish.transform.position,reef.position)<2,"controller actually moves toward neural reef");
            Check(beforeTarget.Equals(typeof(FishController).GetField("target",Fields).GetValue(fish)),"wander target preserved");
            Check(NeuralLivePilot.Telemetry.frames==1,"execution counted only at movement branch");
            NeuralLivePilot.Enabled=false;Check(NeuralLivePilot.ActiveCount==0&&NeuralLivePilot.Prepare(fish,out _)==0,"kill switch instant fallback");
            foreach(int action in new[]{0,1,2,3,5,6,8,9,-1}){reset();r.neuralAction=action;Check(NeuralLivePilot.Prepare(fish,out _)==0,"reject action "+action);}
            foreach(string flag in new[]{"sleepy","resting","courting"}){reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start before "+flag);typeof(FishController).GetField(flag,Fields).SetValue(fish,true);Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,flag+" preempts");}
            reset();fish.State.energy=fish.energyToRest;Check(NeuralLivePilot.Prepare(fish,out _)==0,"rest threshold preempts before sleepy flag");
            reset();typeof(FishController).GetField("path",Fields).SetValue(fish,new[]{Vector2.one});Check(NeuralLivePilot.Prepare(fish,out _)==0,"scripted route preempts");
            reset();var food=new GameObject("Controlled safety food").AddComponent<FoodPellet>();food.transform.position=fish.transform.position;fish.State.hunger=10;
            try {Check(NeuralLivePilot.Prepare(fish,out _)==0,"available food priority preempts");}
            finally {UnityEngine.Object.DestroyImmediate(food.gameObject);}
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start before target removed");reef.gameObject.SetActive(false);Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"target removal immediately falls back");
            reset();r.targetId="not-observed";Check(NeuralLivePilot.Prepare(fish,out _)==0,"never invent target");
            reset();reef.position=new Vector3(999,0,0);Check(NeuralLivePilot.Prepare(fish,out _)==0,"unreachable reef rejected");
            reset();r.actionProbability=.989999;Check(NeuralLivePilot.Prepare(fish,out _)==0,"0.99 confidence preserved");
            reset();r.timestampUnixMs-=2000;Check(NeuralLivePilot.Prepare(fish,out _)==0,"stale prediction rejected");
            reset();caps.available=FishCapability.None;Check(NeuralLivePilot.Prepare(fish,out _)==0,"capability removal masked");
            reset();FishNeuralShadow.Enabled=false;Check(NeuralLivePilot.Prepare(fish,out _)==0,"disabled inference falls back");FishNeuralShadow.Enabled=true;
            reset();Time.timeScale=0;Check(NeuralLivePilot.Prepare(fish,out _)==0,"paused simulation no control");Time.timeScale=oldTime;
            reset();r.neuralAction=4;r.targetId="";Check(NeuralLivePilot.Prepare(fish,out _)==0,"flee cannot initiate");
            typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,1f);NeuralLivePilot.ResetSession();NeuralLivePilot.Enabled=true;
            Check(NeuralLivePilot.Prepare(fish,out _)==4,"existing flee can continue");
            Check((float)typeof(FishController).GetField("scatterTimer",Fields).GetValue(fish)==1f,"flee timer not restarted");
            typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,0f);Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"flee expiration immediate fallback");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start for disable cleanup");NeuralLivePilot.Cancel(fish,"Disabled",true);Check(NeuralLivePilot.ActiveCount==0,"disable clears lease");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start bounded inspection");
            var table=(System.Collections.IDictionary)typeof(NeuralLivePilot).GetField("leases",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            var lease=table[fish];lease.GetType().GetField("start").SetValue(lease,Time.unscaledTimeAsDouble-5);
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"inspection time limit releases control");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start progress watchdog");
            lease=table[fish];lease.GetType().GetField("progressed").SetValue(lease,2.0);
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"no progress immediately releases control");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start identity lifecycle cleanup");NeuralLivePilot.ResetSession();
            Check(!NeuralLivePilot.Enabled&&NeuralLivePilot.ActiveCount==0,"domain reload disabled resets to off");
            Check(UnityEngine.Random.state.Equals(rng),"admission movement and fallback consume no RNG");
            Check(PlayerPrefs.GetString("pf_tank_v1","")==save,"no persistent save writes");
            File.WriteAllText("TrainingRuns/Phase11A/controlled-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks,passed,syntheticAdmissionCases=true},Formatting.Indented));
        }
        finally
        {
            NeuralLivePilot.ResetSession();FishNeuralShadow.Enabled=true;Time.timeScale=oldTime;
            if(oldRecord!=null)JsonUtility.FromJsonOverwrite(oldRecord,r);
            JsonUtility.FromJsonOverwrite(state,fish.State);foreach(var f in privateState)f.Key.SetValue(fish,f.Value);
            fish.transform.position=pos;caps.available=oldCaps;a.Mode=oldMode;reef.position=reefPos;reef.gameObject.SetActive(reefActive);
            UnityEngine.Random.state=rng;
        }
    }
}
