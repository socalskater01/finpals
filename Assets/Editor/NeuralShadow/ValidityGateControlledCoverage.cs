using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using Finpals.NeuralShadow;

public static class ValidityGateControlledCoverage
{
    public static string Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle Edit mode required");
        var random=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");
        var history=Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText("TrainingRuns/Phase10H/controlled.json"));int rawFailures=0;
        var rows=new List<object>();var encoder=new NeuralFeatureEncoder();var x=new float[398];var logits=new float[36];
        using(var session=new NeuralInferenceSession())
        {
            // Every sole-eligible object slot, including 9/10/11, with varied
            // personalities, player gestures, memories and partner availability.
            for(int slot=0;slot<12;slot++)for(int variation=0;variation<24;variation++)for(int gesture=0;gesture<8;gesture++)
            {
                var d=UtilityTeacherReport.Data(variation);d.fishId="coverage-subject";d.position=Vector2.zero;
                d.scattering=d.courting=d.onPath=d.sleepy=d.resting=d.feeding=false;
                d.hunger=0;d.energy=10;d.stress=0;d.curiosity=10;d.social=variation%3==0?10:0;d.trust=10;d.bold=variation%2==0?0:10;
                d.foodPosition=null;d.foodDistance=null;d.nearbyFish=Enumerable.Range(0,3).Select(i=>new NearbyFishObservation("partner-"+i,"goldfish",i+1,FishLifeStage.Adult,(variation&(1<<i))!=0,new FishRelationship{otherFishId="partner-"+i,affinity=10,familiarity=10}));
                // gesture: absent, click, calm, UI-blocked, recently startled,
                // missing position, released, nonfinite position.
                Vector2? p=gesture==5?null:(Vector2?)new Vector2(gesture==7?float.NaN:1,0);
                d.player=PlayerInteractionObservation.FromGesture(gesture!=0,gesture!=6,gesture==3,p,Vector2.zero,gesture!=1,gesture==4);
                d.objects=Enumerable.Range(0,12).Select(i=>new FishObjectObservation("object-"+i,FishObjectCategory.UnknownDecoration,new Vector2((i+1)*.1f,0),(i+1)*.1f,i==slot));
                var row=UtilityTeacherReport.Evaluate(d,variation%3);encoder.Encode(row.Observation,row.Context,x);session.Infer(x,logits);
                var raw=SocializeTieResolver.Resolve(row.Observation,session.Resolver.Decode(x,logits),logits);
                var prior=history[rows.Count];
                if((int)prior["neural"]["action"]!=raw.action || (int)prior["neural"]["target"]!=raw.target)throw new Exception("Historical raw replay mismatch");
                if(!(bool)prior["valid"])rawFailures++;
                var decision=NeuralActionValidityGate.Apply(row.Observation,row.Context,x,raw,out var reason);
                if(NeuralActionValidityGate.Validate(row.Observation,row.Context,x,decision)!=NeuralGateReason.None)throw new Exception("Gate retained invalid pair");
                if(decision.obj!=slot)throw new Exception("Sole eligible object mask failed slot "+slot);
                bool targetAction=decision.action==3||decision.action==5||decision.action==6||decision.action==7||decision.action==8;
                bool valid=!targetAction||CanonicalTargetResolver.Eligible(x,decision.action,decision.target);
                rows.Add(new{slot,variation,gesture,teacherAction=(int)row.Proposal.Action,rawNeural=raw,gateReason=reason.ToString(),neural=decision,valid,player=ValidityGateCoverage.PlayerData(row.Observation.Player),quality=row.Evaluation.Quality.ToString(),margin=row.Evaluation.Margin});
            }
        }
        if(!random.Equals(UnityEngine.Random.state)||save!=PlayerPrefs.GetString("pf_tank_v1",""))throw new Exception("Controlled check changed save/RNG");
        if(rawFailures!=290)throw new Exception("Expected exact 290 historical failures");
        File.WriteAllText("TrainingRuns/Phase10I/controlled.json",JsonConvert.SerializeObject(rows));
        return "Completed "+rows.Count+" controlled cases; sole-eligible slots 0-11 passed; save/RNG preserved. See results for model action validity/disagreement.";
    }
}
