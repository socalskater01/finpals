using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Finpals.NeuralShadow;

public static class ValidityGateVerification
{
    public static string Run()
    {
        var rng=UnityEngine.Random.state;var save=PlayerPrefs.GetString("pf_tank_v1","");int checks=0;
        var encoder=new NeuralFeatureEncoder();var x=new float[398];
        // Exercise every action with every in-range and out-of-range target,
        // independently of whether the trained network happens to propose it.
        for(int variant=0;variant<7;variant++)for(int action=-1;action<=9;action++)for(int target=-2;target<=13;target++)
        {
            var data=UtilityTeacherReport.Data(0);data.fishId="gate-fish";
            data.scattering=variant==1;data.courting=variant==2;data.onPath=false;
            data.foodPosition=variant==3?null:(Vector2?)Vector2.one;data.foodDistance=1;
            data.feeding=variant==4;data.hunger=0;
            data.player=PlayerInteractionObservation.FromGesture(true,true,variant==3,Vector2.one,Vector2.zero,true,false);
            data.nearbyFish=new[]{new NearbyFishObservation("partner","goldfish",1,FishLifeStage.Adult,variant!=3)};
            data.objects=new[]{new FishObjectObservation("reef",FishObjectCategory.Reef,Vector2.one,1,variant!=3),new FishObjectObservation("prop",FishObjectCategory.Plant,Vector2.one,2,variant!=3)};
            var o=FishObservation.FromData(data);var c=new FishBrainContext(o,variant==5?FishCapability.None:UtilityTeacherReport.All,1,
                restrictions:variant==6?new FishActionRestrictions(FishActionLock.External,FishActionOwner.External,false):null);
            encoder.Encode(o,c,x);
            var raw=new NeuralDecision{action=action,target=target,social=0,location=0,obj=1};
            var d=NeuralActionValidityGate.Apply(o,c,x,raw,out var reason);
            bool allowed=action>=0 && action<=8 && (action==0 || variant!=5) &&
                (action==0 || (variant!=2 && variant!=6 && (variant!=1 || action==4))) &&
                (action!=4 || variant==1) && !(action==5 && variant==4);
            bool validTarget=action==3||action==5||action==6?variant!=3 && target==0:
                action==7?variant!=3 && target==0:action==8?variant!=3 && target==1:target==-1;
            bool expected=allowed && validTarget;
            if((reason==NeuralGateReason.None)!=expected)throw new Exception("Gate truth table mismatch "+variant+"/"+action+"/"+target+": "+reason);
            if(d.social!=raw.social || d.location!=raw.location || d.obj!=raw.obj ||
                (expected?(d.action!=raw.action || d.target!=raw.target):(d.action!=0 || d.target!=-1)))throw new Exception("Gate changed target head or forced target");
            if(NeuralActionValidityGate.Validate(o,c,x,d)!=NeuralGateReason.None)throw new Exception("Invalid retained pair");
            checks+=3;
        }
        var obs=FishObservation.FromData(UtilityTeacherReport.Data(0));var ctx=new FishBrainContext(obs,UtilityTeacherReport.All,1);
        encoder.Encode(obs,ctx,x);x[0]=float.NaN;
        var output=NeuralActionValidityGate.Apply(obs,ctx,x,new NeuralDecision{action=1,target=-1},out var invalid);
        if(invalid!=NeuralGateReason.InvalidSnapshot || output.action!=0 || output.target!=-1)throw new Exception("Nonfinite features accepted");checks++;
        if(save!=PlayerPrefs.GetString("pf_tank_v1","") || !rng.Equals(UnityEngine.Random.state))throw new Exception("Gate tests changed save/RNG");checks++;
        string result="PASS: "+checks+" checks; all actions, invalid/missing targets, capability/ownership restrictions, fleeing, feeding priority, unchanged heads and pass-through, safe abstention, nonfinite input, save/RNG invariance.";
        File.WriteAllText("TrainingRuns/Phase10I/gate-verification.txt",result);return result;
    }
}
