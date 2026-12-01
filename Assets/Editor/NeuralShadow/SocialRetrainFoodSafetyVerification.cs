using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

public static class SocialRetrainFoodSafetyVerification
{
    const BindingFlags Fields=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly List<string> passed=new List<string>();
    static void Check(bool ok,string label){if(!ok)throw new Exception("Feeding safety: "+label);passed.Add(label);}
    public static void Run(FishController fish)
    {
        passed.Clear();var rng=UnityEngine.Random.state;var state=JsonUtility.ToJson(fish.State);var pos=fish.transform.position;
        var priv=typeof(FishController).GetFields(Fields).ToDictionary(f=>f,f=>f.GetValue(fish));
        var agent=fish.GetComponent<FishBrainAgent>();var caps=fish.GetComponent<FishCapabilities>();var oldCaps=caps.available;
        var record=FishNeuralShadow.Latest(agent.Identity.Id);var saved=JsonUtility.ToJson(record);
        var food=new GameObject("Controlled feeding pellet").AddComponent<FoodPellet>();FoodPellet other=null;
        try
        {
            Action reset=()=>{
                NeuralLivePilot.ResetSession();NeuralLivePilot.Enabled=true;NeuralLivePilot.SeekFoodPilotEnabled=true;
                food.gameObject.SetActive(true);food.enabled=true;food.transform.position=new Vector3(2,0,0);
                foreach(string name in new[]{"sleepy","resting","courting","playerApproachActive"})typeof(FishController).GetField(name,Fields).SetValue(fish,false);
                typeof(FishController).GetField("path",Fields).SetValue(fish,null);typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,0f);
                typeof(FishController).GetField("chasing",Fields).SetValue(fish,food);
                fish.transform.position=Vector3.zero;fish.State.hunger=10;fish.State.energy=8;caps.available=UtilityTeacherReport.All;
                record.neuralAction=3;record.neuralTarget=0;record.targetId="food:0";record.sequence=agent.LastContext.Sequence;
                record.timestampUnixMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();record.actionProbability=1;record.confidenceReason=NeuralConfidenceReason.None;record.targetValid=true;
                NeuralLivePilot.ObserveFood(fish,FishObservation.Capture(fish),record.sequence);
            };
            reset();NeuralLivePilot.SeekFoodPilotEnabled=false;Check(NeuralLivePilot.Prepare(fish,out _)==0,"SeekFood toggle still disables promoted action");
            reset();typeof(FishController).GetField("chasing",Fields).SetValue(fish,null);
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"neural prediction cannot initiate feeding");
            typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
            Check(fish.FeedingTarget==food&&NeuralLivePilot.Telemetry.frames==0,"controller starts its own feeding chase");
            Check(NeuralLivePilot.Prepare(fish,out _)==1-1,"same rejected sequence waits for new inference");
            reset();Check(NeuralLivePilot.Prepare(fish,out var point)==3&&point==(Vector2)food.transform.position,"controller feeding continuation admitted");
            typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
            Check(fish.FeedingTarget==food&&NeuralLivePilot.Telemetry.frames==1,"execution counted only in controller food branch");
            reset();fish.State.hunger=fish.hungerToEat-.01f;Check(NeuralLivePilot.Prepare(fish,out _)==0,"low hunger rejected even with chasing flag");
            reset();fish.State.hunger=fish.hungerToEat;Check(NeuralLivePilot.Prepare(fish,out _)==3,"controller hunger threshold admitted");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"severe hunger continuation admitted");
            foreach(string kind in new[]{"disabled","inactive","consumed"})
            {
                reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"start before "+kind);
                if(kind=="disabled")food.enabled=false;if(kind=="inactive")food.gameObject.SetActive(false);if(kind=="consumed")FoodPellet.All.Remove(food);
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"unavailable food immediately releases "+kind);
                if(kind=="consumed")FoodPellet.All.Add(food);
            }
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"start moving food");food.transform.position=new Vector3(2,.3f,0);
            Check(NeuralLivePilot.Prepare(fish,out point)==3&&point==(Vector2)food.transform.position,"moving target revalidated at current position");
            food.transform.position=new Vector3(99,0,0);Check(NeuralLivePilot.Prepare(fish,out _)==0,"unreachable moving food releases");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"start multi-food case");
            other=new GameObject("Controlled second pellet").AddComponent<FoodPellet>();other.transform.position=Vector3.up;
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"nearer pellet cannot inherit old food slot lease");
            UnityEngine.Object.DestroyImmediate(other.gameObject);other=null;
            reset();NeuralLivePilot.ObserveFood(fish,FishObservation.Capture(fish),record.sequence+1);
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"sequence mismatch cannot bind a pellet");
            reset();record.neuralTarget=1;Check(NeuralLivePilot.Prepare(fish,out _)==0,"invalid food slot rejected");
            reset();record.actionProbability=.9899;Check(NeuralLivePilot.Prepare(fish,out _)==0,"confidence gate preserved");
            reset();caps.available=FishCapability.None;Check(NeuralLivePilot.Prepare(fish,out _)==0,"capability masking preserved");
            foreach(string priority in new[]{"scatterTimer","courting","path"})
            {
                reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"food before "+priority);
                typeof(FishController).GetField(priority,Fields).SetValue(fish,priority=="scatterTimer"?(object)1f:priority=="courting"?(object)true:new[]{Vector2.one});
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"higher priority interrupts food: "+priority);
            }
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"food before kill");NeuralLivePilot.Enabled=false;
            Check(NeuralLivePilot.ActiveCount==0,"kill switch instant food release");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"food before candidate switch");NeuralLivePilot.SeekFoodPilotEnabled=false;
            Check(NeuralLivePilot.ActiveCount==0,"candidate switch instant food release");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"food before bounded lease");
            var table=(System.Collections.IDictionary)typeof(NeuralLivePilot).GetField("leases",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            var lease=table[fish];lease.GetType().GetField("start").SetValue(lease,Time.unscaledTimeAsDouble-5);
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"feeding lease bounded");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==3,"food before removal");UnityEngine.Object.DestroyImmediate(food.gameObject);food=null;
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"destroyed food releases before next frame");
            NeuralLivePilot.ResetSession();Check(NeuralLivePilot.BoundFood(fish,record.sequence)==null&&!NeuralLivePilot.SeekFoodPilotEnabled,"reset clears food binding and candidate");
            Check(UnityEngine.Random.state.Equals(rng),"food guards and approach add no RNG calls");
            File.WriteAllText("TrainingRuns/Phase11L/food-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks=passed.Count,passed,syntheticAdmissionCases=true},Formatting.Indented));
        }
        finally
        {
            if(food!=null)UnityEngine.Object.DestroyImmediate(food.gameObject);if(other!=null)UnityEngine.Object.DestroyImmediate(other.gameObject);
            JsonUtility.FromJsonOverwrite(saved,record);JsonUtility.FromJsonOverwrite(state,fish.State);foreach(var pair in priv)pair.Key.SetValue(fish,pair.Value);
            fish.transform.position=pos;caps.available=oldCaps;UnityEngine.Random.state=rng;NeuralLivePilot.ResetSession();
        }
    }
}
