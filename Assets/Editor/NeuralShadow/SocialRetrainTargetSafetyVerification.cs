using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

// Synthetic observations exercise the same read-only continuation predicate.
// Positive end-to-end admission is separately measured with real Editor input.
public static class SocialRetrainTargetSafetyVerification
{
    const BindingFlags Fields=BindingFlags.NonPublic|BindingFlags.Instance;
    public static void Run(FishController fish)
    {
        var passed=new List<string>();Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception("Player safety: "+label);passed.Add(label);};
        var rng=UnityEngine.Random.state;var state=JsonUtility.ToJson(fish.State);var pos=fish.transform.position;
        var priv=typeof(FishController).GetFields(Fields).ToDictionary(f=>f,f=>f.GetValue(fish));
        var a=fish.GetComponent<FishBrainAgent>();var r=FishNeuralShadow.Latest(a.Identity.Id);var saved=JsonUtility.ToJson(r);
        Action<string,object> set=(name,value)=>typeof(FishController).GetField(name,Fields).SetValue(fish,value);
        var ready=new PlayerInteractionObservation(true,true,Vector2.one,Vector2.zero,true,false);
        Action reset=()=>{
            NeuralLivePilot.ResetSession();NeuralLivePilot.Enabled=true;NeuralLivePilot.ApproachPlayerPilotEnabled=true;
            foreach(string name in new[]{"sleepy","resting","courting"})set(name,false);
            set("playerApproachActive",true);set("path",null);set("chasing",null);set("scatterTimer",0f);set("target",Vector2.one);
            fish.transform.position=Vector3.zero;fish.State.hunger=0;fish.State.energy=10;
            r.neuralAction=5;r.neuralTarget=0;r.targetId="player:0";r.sequence=a.LastContext.Sequence;
            r.timestampUnixMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();r.actionProbability=1;r.confidenceReason=NeuralConfidenceReason.None;r.targetValid=true;
        };
        Func<PlayerInteractionObservation,string> failure=p=>NeuralLivePilot.PlayerContinuationFailure(fish,p,0,"player:0");
        try
        {
            reset();check(failure(ready)==null,"reachable controller-started calm approach eligible");
            for(int bits=0;bits<64;bits++)
            {
                bool present=(bits&1)!=0,pressed=(bits&2)!=0,blocked=(bits&4)!=0,position=(bits&8)!=0,calm=(bits&16)!=0,startled=(bits&32)!=0;
                var p=PlayerInteractionObservation.FromGesture(present,pressed,blocked,position?(Vector2?)Vector2.one:null,Vector2.zero,calm,startled);
                check((failure(p)==null)==(present&&pressed&&!blocked&&position&&calm&&!startled),"gesture truth table "+bits);
            }
            reset();set("playerApproachActive",false);check(failure(ready)=="ControllerPlayerNotStarted","no neural initiation");
            check(NeuralLivePilot.Prepare(fish,out _)==0,"production admission cannot initiate interest");
            reset();NeuralLivePilot.ApproachPlayerPilotEnabled=false;check(NeuralLivePilot.Prepare(fish,out _)==0,"candidate default/toggle disabled");
            reset();r.actionProbability=.9899;check(NeuralLivePilot.Prepare(fish,out _)==0,"0.99 gate retained");
            reset();r.timestampUnixMs-=2000;check(NeuralLivePilot.Prepare(fish,out _)==0,"freshness retained");
            reset();r.targetValid=false;check(NeuralLivePilot.Prepare(fish,out _)==0,"validity retained");
            reset();r.neuralAction=6;check(NeuralLivePilot.Prepare(fish,out _)==0,"Socialize controller-owned");
            foreach(int slot in new[]{-1,1,11}){reset();check(NeuralLivePilot.PlayerContinuationFailure(fish,ready,slot,"player:0")=="InvalidPlayerSlot","no invented slot "+slot);}
            reset();check(NeuralLivePilot.PlayerContinuationFailure(fish,ready,0,"other")=="InvalidPlayerSlot","player identity contract");
            foreach(string flag in new[]{"sleepy","resting","courting","scatterTimer","path","hunger","energy"})
            {
                reset();if(flag=="hunger")fish.State.hunger=fish.hungerToEat;
                else if(flag=="energy")fish.State.energy=fish.energyToRest;
                else set(flag,flag=="scatterTimer"?(object)1f:flag=="path"?(object)new[]{Vector2.one}:true);
                check(failure(ready)=="ControllerPriority","priority override "+flag);
                check(NeuralLivePilot.Prepare(fish,out _)==0,"production blocks "+flag);
            }
            foreach(var p in new[]{new Vector2(99,0),new Vector2(-99,0),new Vector2(0,99),new Vector2(0,-99)})
            {reset();check(failure(new PlayerInteractionObservation(true,true,p,Vector2.zero,true,false))=="PlayerOutOfRange","leaving tank range "+p);}
            reset();check(failure(new PlayerInteractionObservation(true,true,new Vector2(float.NaN,0),Vector2.zero,true,false))=="PlayerUnavailable","non-finite position rejected");
            reset();set("target",new Vector2(99,0));check(failure(ready)=="UnreachablePlayerDestination","controller destination revalidated");
            reset();check(failure(null)=="PlayerUnavailable","missing player rejected");
            reset();NeuralLivePilot.Enabled=false;check(NeuralLivePilot.Prepare(fish,out _)==0,"global kill blocks player");
            NeuralLivePilot.ResetSession();check(!NeuralLivePilot.ApproachPlayerPilotEnabled&&NeuralLivePilot.ActiveCount==0,"domain-reset-safe candidate cleanup");
            check(rng.Equals(UnityEngine.Random.state),"guards consume no gameplay RNG");
            File.WriteAllText("TrainingRuns/Phase11L/player-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks=passed.Count,passed,syntheticObservations=true,actualInputAdmissionSeparate=true},Formatting.Indented));
        }
        finally
        {
            JsonUtility.FromJsonOverwrite(saved,r);JsonUtility.FromJsonOverwrite(state,fish.State);
            foreach(var p in priv)p.Key.SetValue(fish,p.Value);fish.transform.position=pos;UnityEngine.Random.state=rng;NeuralLivePilot.ResetSession();
        }
    }
}
