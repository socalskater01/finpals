using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

public static class SocialRetrainAdmissionVerification
{
    public static void Run()
    {
        var passed=new List<string>();Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);passed.Add(label);};
        var rng=UnityEngine.Random.state;var save=PlayerPrefs.GetString("pf_tank_v1","");
        Func<int,FishObservation> observation=mode=>FishObservation.FromData(new FishObservationData{
            timestampUnixMs=1700000000000,fishId="guard-test",species="goldfish",persistent=true,trust=10,social=8,
            energy=mode==1?0:10,hunger=mode==2?10:0,stress=mode==3?10:0,scattering=mode==3,courting=mode==4,onPath=mode==5,
            sleepy=mode==1,resting=mode==1,foodPosition=mode==2?(Vector2?)Vector2.one:null,foodDistance=mode==2?(float?)1:null,
            player=PlayerInteractionObservation.FromGesture(true,mode!=6,mode==7,Vector2.one,Vector2.zero,mode!=8,mode==8)});
        Func<FishObservation,FishBrainContext> context=o=>new FishBrainContext(o,UtilityTeacherReport.All,1,FishMemoryContext.FromData(new[]{
            new FishMemory{memoryId="guard-memory",subjectFishId=o.FishId,type=FishMemoryType.SoothedByPlayer,
                category=FishMemoryCategory.Player,valence=FishMemoryValence.Positive,importance=10,timestampUnixMs=o.TimestampUnixMs-1000}}));
        var healthy=observation(0);var c=context(healthy);
        check(ApproachPlayerAdmissionGate.Failure(healthy,c,true)==null,"clear healthy player proposal retained");
        check(ApproachPlayerAdmissionGate.Failure(healthy,c,false)=="PlayerRecordedTeacherMismatch","recorded disagreement cannot admit");
        check(ApproachPlayerAdmissionGate.Failure(healthy,null,true)=="PlayerContextUnavailable","missing context fails closed");
        check(ApproachPlayerAdmissionGate.Failure(observation(0),c,true)=="PlayerContextUnavailable","mismatched snapshot fails closed");
        for(int mode=1;mode<=8;mode++)
        {var o=observation(mode);check(ApproachPlayerAdmissionGate.Failure(o,context(o),true)!=null,"stale agreed prediction withdrawn for priority/input "+mode);}
        // Sweep a fatigue boundary: preserve comfortably clear cases and withdraw
        // before the teacher switches to Rest. No runtime state is modified.
        int accepted=0,rejected=0;
        for(int i=0;i<=100;i++)
        {
            var o=FishObservation.FromData(new FishObservationData{timestampUnixMs=1700000000000,fishId="guard-test",persistent=true,energy=i/10f,
                trust=10,social=8,player=new PlayerInteractionObservation(true,true,Vector2.one,Vector2.zero,true,false)});
            var ctx=context(o);var teacher=new UtilityBehaviorBrain();var proposal=teacher.Evaluate(o,ctx);
            bool expected=proposal.Action==FishActionType.ApproachPlayer&&proposal.TargetType==FishTargetType.Player&&teacher.LastEvaluation.Margin>=.03f;
            bool allowed=ApproachPlayerAdmissionGate.Failure(o,ctx,true)==null;
            check(allowed==expected,"fresh fatigue margin boundary "+i);
            if(allowed)accepted++;else rejected++;
        }
        check(accepted>0&&rejected>0,"gate retains coverage and rejects fatigue boundary");
        check(rng.Equals(UnityEngine.Random.state)&&save==PlayerPrefs.GetString("pf_tank_v1",""),"gate leaves save and RNG unchanged");
        File.WriteAllText("TrainingRuns/Phase11L/admission-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks=passed.Count,accepted,rejected,passed},Formatting.Indented));
    }
}
