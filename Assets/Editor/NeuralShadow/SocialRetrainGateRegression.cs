using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEditor;
using Finpals.NeuralShadow;

public static class SocialRetrainGateRegression
{
    public static string Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)throw new Exception("Idle Edit mode required");
        var rng=UnityEngine.Random.state;var save=PlayerPrefs.GetString("pf_tank_v1","");int checks=0,blocked=0,history=0;
        for(int action=-1;action<=14;action++)for(int target=-1;target<12;target++)
        {
            var raw=new NeuralDecision{action=action,target=target,social=2,location=7,obj=11};
            var d=NeuralLiveEligibility.Apply(raw,out var reason);bool pass=action>=1 && action<=8 && action!=6;
            if((reason==NeuralEligibilityReason.None)!=pass || (pass?(d.action!=action || d.target!=target):(d.action!=0 || d.target!=-1)))throw new Exception("Eligibility truth table mismatch");checks++;
            if(d.social!=raw.social || d.location!=raw.location || d.obj!=raw.obj)throw new Exception("Target heads changed");checks++;
        }
        foreach(string line in File.ReadLines("TrainingRuns/Phase10J/live/social-cases.jsonl"))
        {
            var r=JObject.Parse(line);var raw=r["neural"].ToObject<NeuralDecision>();var d=NeuralLiveEligibility.Apply(raw,out var reason);
            if(raw.action==6){blocked++;if(d.action!=0 || d.target!=-1 || reason!=NeuralEligibilityReason.SocializeShadowOnly)throw new Exception("Socialize leaked");}
            else if(JsonConvert.SerializeObject(d)!=JsonConvert.SerializeObject(raw))throw new Exception("Other historical action changed");
            history++;checks++;
        }
        if(history!=13090 || blocked!=475)throw new Exception("Historical replay count mismatch");checks++;
        var rows=new List<object>();var encoder=new NeuralFeatureEncoder();var x=new float[398];var logits=new float[36];
        using(var session=new NeuralInferenceSession("FinpalsNeuralPhase11L/student-social","FinpalsNeuralPhase11L/canonical-weights"))for(int i=0;i<8192;i++)
        {
            var sample=UtilityTeacherReport.Evaluate(UtilityTeacherReport.Data(i),i%3);var o=sample.Observation;var c=sample.Context;
            encoder.Encode(o,c,x);session.Infer(x,logits);var raw=SocializeTieResolver.Resolve(o,session.Resolver.Decode(x,logits),logits);
            var valid=NeuralActionValidityGate.Apply(o,c,x,raw,out var safety);
            var confident=NeuralConfidenceGate.Apply(valid,logits,out var confidence,out double p,out double margin);
            var final=NeuralLiveEligibility.Apply(confident,out var eligibility);
            if(final.action==6 || NeuralActionValidityGate.Validate(o,c,x,final)!=NeuralGateReason.None)throw new Exception("Invalid accepted controlled pair");checks++;
            var teacher=sample.Proposal;int target=teacher.TargetType==FishTargetType.Food||teacher.TargetType==FishTargetType.Player?0:teacher.TargetType==FishTargetType.Fish?o.NearbyFish.ToList().FindIndex(f=>f.FishId==teacher.TargetFishId):teacher.TargetObject!=null?o.Objects.ToList().FindIndex(t=>t.RuntimeId==teacher.TargetObject.RuntimeId):-1;
            var candidate=sample.Evaluation.Candidates.FirstOrDefault(t=>(int)t.Action==final.action);
            rows.Add(new{index=i,raw,valid,confident,final,teacherAction=(int)teacher.Action,teacherTarget=target,match=final.action==(int)teacher.Action&&final.target==target,safety=safety.ToString(),confidence=confidence.ToString(),eligibility=eligibility.ToString(),probability=p,quality=sample.Evaluation.Quality.ToString(),teacherMargin=sample.Evaluation.Margin,regret=Math.Max(0,sample.Evaluation.WinningUtility-(candidate?.Score??0)),stats=new[]{o.Hunger,o.Energy,o.Stress,o.Curiosity,o.Bold,o.Social,o.Trust},flags=new[]{o.IsScattering,o.IsCourting,o.IsOnPath,o.IsSleepy,o.IsResting,o.IsFeeding}});
        }
        if(!rng.Equals(UnityEngine.Random.state)||save!=PlayerPrefs.GetString("pf_tank_v1",""))throw new Exception("Save/RNG changed");checks++;
        File.WriteAllText("TrainingRuns/Phase11L/controlled.json",JsonConvert.SerializeObject(rows));
        string result=JsonConvert.SerializeObject(new{status="PASS",checks,history,blocked,controlled=rows.Count,saveRngPreserved=true},Formatting.Indented);
        File.WriteAllText("TrainingRuns/Phase11L/verification.json",result);return result;
    }
}
