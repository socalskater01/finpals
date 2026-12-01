using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

// Explicit synthetic leases test receipt accounting only. Actual admission and
// completed movement are independently checked in the real-input soak.
public static class SocialRetrainCompletionVerification
{
    public static void Run(FishController fish)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var passed=new List<string>();Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);passed.Add(label);};
        var rng=UnityEngine.Random.state;var state=JsonUtility.ToJson(fish.State);var pos=fish.transform.position;
        var fields=typeof(FishController).GetFields(flags).ToDictionary(x=>x,x=>x.GetValue(fish));
        Action<string,object> set=(name,value)=>typeof(FishController).GetField(name,flags).SetValue(fish,value);
        Action<int> lease=action=>{
            NeuralLivePilot.ResetSession();NeuralLivePilot.Enabled=true;NeuralLivePilot.ApproachPlayerPilotEnabled=true;
            var type=typeof(NeuralLivePilot).GetNestedType("Lease",BindingFlags.NonPublic);var item=Activator.CreateInstance(type,true);
            type.GetField("fish").SetValue(item,fish);type.GetField("fishId").SetValue(item,fish.GetComponent<FishIdentity>().Id);
            type.GetField("action").SetValue(item,action);type.GetField("targetId").SetValue(item,"player:0");type.GetField("start").SetValue(item,Time.unscaledTimeAsDouble-2);
            ((IDictionary)typeof(NeuralLivePilot).GetField("leases",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null))[fish]=item;
        };
        try
        {
            set("playerApproachActive",true);set("target",Vector2.one);fish.transform.position=Vector3.zero;
            lease(5);NeuralLivePilot.PlayerApproachCompleted(fish);check(NeuralLivePilot.ActiveAction(fish)==5&&NeuralLivePilot.Telemetry.completions==0,"distant fish cannot fabricate completion");
            fish.transform.position=Vector2.one;check(fish.AtPlayerApproachDestination,"controller arrival distance recognized");
            var before=JsonUtility.ToJson(fish.State);var target=typeof(FishController).GetField("target",flags).GetValue(fish);
            NeuralLivePilot.PlayerApproachCompleted(fish);
            check(NeuralLivePilot.ActiveAction(fish)==0&&NeuralLivePilot.Telemetry.completions==1&&NeuralLivePilot.Telemetry.fallbacks==0,"arrival records completion, not fallback");
            check(NeuralLivePilot.DrainEvents().Single().result=="PlayerApproachCompleted","typed action receipt has explicit arrival result");
            NeuralLivePilot.PlayerApproachCompleted(fish);check(NeuralLivePilot.Telemetry.completions==1,"duplicate arrival cannot count twice");
            check(before==JsonUtility.ToJson(fish.State)&&target.Equals(typeof(FishController).GetField("target",flags).GetValue(fish))&&fish.transform.position==(Vector3)Vector2.one,"receipt cannot move fish or mutate state/destination");
            lease(5);set("playerApproachActive",false);NeuralLivePilot.PlayerApproachCompleted(fish);check(NeuralLivePilot.Telemetry.completions==0,"wander arrival cannot become player completion");
            set("playerApproachActive",true);lease(1);NeuralLivePilot.PlayerApproachCompleted(fish);check(NeuralLivePilot.Telemetry.completions==0&&NeuralLivePilot.ActiveAction(fish)==1,"other action not relabeled");
            lease(5);NeuralLivePilot.Enabled=false;NeuralLivePilot.PlayerApproachCompleted(fish);check(NeuralLivePilot.Telemetry.completions==0,"killed approach not counted as completed");
            lease(5);NeuralLivePilot.ApproachPlayerPilotEnabled=false;check(NeuralLivePilot.ActiveCount==0,"candidate kill immediately releases player lease");
            var record=FishNeuralShadow.Latest(fish.GetComponent<FishIdentity>().Id);
            var savedRecord=JsonUtility.ToJson(record);
            try
            {
                lease(5);record.neuralAction=0;
                check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveAction(fish)==0,"prediction withdrawal releases existing player lease");
                check(NeuralLivePilot.DrainEvents().Any(e=>e.kind=="End"&&e.result=="NotPilotAction"),"prediction withdrawal records explicit safe fallback");
            }
            finally {JsonUtility.FromJsonOverwrite(savedRecord,record);}
            // Observe the original Update arrival branch with a synthetic prior lease.
            // Prepare withdraws it without real input; ordinary controller arrival still
            // chooses its normal next target, rather than leaving a stuck approach flag.
            foreach(string name in new[]{"sleepy","resting","courting"})set(name,false);
            set("scatterTimer",0f);set("path",null);set("chasing",null);set("playerApproachActive",true);set("target",Vector2.one);
            fish.State.energy=10;fish.State.hunger=0;NeuralLivePilot.ResetSession();
            typeof(FishController).GetMethod("Update",flags).Invoke(fish,null);
            check(!fish.HasPlayerApproach,"controller naturally leaves approach after arrival");
            // Receipt checks before ordinary controller movement consumed no RNG.
            UnityEngine.Random.state=rng;lease(5);set("target",(Vector2)fish.transform.position);set("playerApproachActive",true);
            NeuralLivePilot.PlayerApproachCompleted(fish);check(rng.Equals(UnityEngine.Random.state),"completion receipt consumes no RNG");
            File.WriteAllText("TrainingRuns/Phase11L/completion-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks=passed.Count,passed,syntheticReceiptCases=true},Formatting.Indented));
        }
        finally{foreach(var pair in fields)pair.Key.SetValue(fish,pair.Value);JsonUtility.FromJsonOverwrite(state,fish.State);fish.transform.position=pos;UnityEngine.Random.state=rng;NeuralLivePilot.ResetSession();}
    }
}
