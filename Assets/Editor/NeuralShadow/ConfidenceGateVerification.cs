using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Finpals.NeuralShadow;

public static class ConfidenceGateVerification
{
    public static string Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)throw new Exception("Idle Edit mode required");
        var rng=UnityEngine.Random.state;var save=PlayerPrefs.GetString("pf_tank_v1","");
        int checks=0,rows=0,accepted=0,errors=0,low=0;
        foreach(string line in File.ReadLines("TrainingRuns/Phase10I/live/social-cases.jsonl"))
        {
            var r=JObject.Parse(line);var valid=r["neural"].ToObject<NeuralDecision>();var logits=r["logits"].ToObject<float[]>();
            var final=NeuralConfidenceGate.Apply(valid,logits,out var reason,out double p,out double margin);
            if(final.social!=valid.social || final.location!=valid.location || final.obj!=valid.obj)throw new Exception("Changed target heads");checks++;
            if(reason==NeuralConfidenceReason.None)
            {
                if(valid.action==0 || final.action!=valid.action || final.target!=valid.target || p<.99)throw new Exception("Changed accepted prediction");
                if(!(bool)r["coverage"]["valid"])throw new Exception("Invalid accepted historical pair");
                accepted++;if(final.action!=(int)r["teacherAction"] || final.target!=(int)r["teacherTargetSlot"])errors++;
            }
            else if(final.action!=0 || final.target!=-1)throw new Exception("Failed abstention");checks++;
            if(reason==NeuralConfidenceReason.LowConfidence)low++;
            rows++;
        }
        if(rows!=12958 || accepted!=7971 || errors!=69)throw new Exception("Historical threshold replay mismatch");checks++;
        for(int action=1;action<=8;action++)foreach(float top in new[]{0f,2f,6f,8f,1000f})
        {
            var logits=new float[36];logits[action]=top;
            var raw=new NeuralDecision{action=action,target=action>=3&&action!=4?0:-1,social=2,location=4,obj=11};
            var final=NeuralConfidenceGate.Apply(raw,logits,out var reason,out double p,out double margin);
            bool shouldPass=top>=8;
            if((reason==NeuralConfidenceReason.None)!=shouldPass || (shouldPass?(final.action!=action||final.target!=raw.target):(final.action!=0||final.target!=-1)))throw new Exception("Confidence truth table");checks++;
            double expected=1/(1+8*Math.Exp(-top));
            if(Math.Abs(expected-p)>1e-12 || double.IsNaN(margin))throw new Exception("Stable softmax mismatch");checks++;
            logits[0]=float.NaN;final=NeuralConfidenceGate.Apply(raw,logits,out reason,out p,out margin);
            if(reason!=NeuralConfidenceReason.InvalidScores || final.action!=0 || final.target!=-1)throw new Exception("Nonfinite score accepted");checks++;
        }
        foreach(var logits in new[]{(float[])null,new float[9]})
        {
            var d=NeuralConfidenceGate.Apply(new NeuralDecision{action=1,target=-1},logits,out var reason,out double p,out double margin);
            if(reason!=NeuralConfidenceReason.InvalidScores || d.action!=0 || d.target!=-1)throw new Exception("Invalid score shape accepted");checks++;
        }
        if(!rng.Equals(UnityEngine.Random.state) || save!=PlayerPrefs.GetString("pf_tank_v1",""))throw new Exception("Save/RNG changed");checks++;
        var result=new{status="PASS",checks,rows,accepted,errors,low,threshold=NeuralConfidenceGate.MinimumActionProbability,saveRngPreserved=true};
        string json=JsonConvert.SerializeObject(result,Formatting.Indented);File.WriteAllText("TrainingRuns/Phase10J/gate-verification.json",json);return json;
    }
}
