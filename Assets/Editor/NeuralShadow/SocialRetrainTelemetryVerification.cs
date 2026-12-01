using System;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using Finpals.NeuralShadow;

public static class SocialRetrainTelemetryVerification
{
    public static string Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Idle Edit mode required");
        var rng=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");int checks=0;
        var type=typeof(NeuralLivePilot).GetNestedType("Lease",BindingFlags.NonPublic);
        var end=typeof(NeuralLivePilot).GetMethod("End",BindingFlags.Static|BindingFlags.NonPublic);
        try
        {
            foreach(string reason in new[]{"Arrived","FleeFinished","RestFinished","FoodConsumed","PlayerApproachCompleted","SocialApproachCompleted","NotPilotAction","SocialPartnerUnavailable","KillSwitch"})
            for(int action=1;action<=8;action++)
            {
                NeuralLivePilot.ResetSession();var lease=Activator.CreateInstance(type,true);type.GetField("action").SetValue(lease,action);
                bool expected=((action==7||action==8)&&reason=="Arrived")||(action==4&&reason=="FleeFinished")||
                    (action==2&&reason=="RestFinished")||(action==3&&reason=="FoodConsumed")||
                    (action==5&&reason=="PlayerApproachCompleted")||(action==6&&reason=="SocialApproachCompleted");
                end.Invoke(null,new[]{lease,(object)reason});var t=NeuralLivePilot.Telemetry;
                if(t.completions!=(expected?1:0)||t.fallbacks!=(expected?0:1)||t.fallbacksByAction[action]!=(expected?0:1))throw new Exception("Wrong completion ownership "+action+" "+reason);
                checks++;
            }
            if(save!=PlayerPrefs.GetString("pf_tank_v1","")||!rng.Equals(UnityEngine.Random.state))throw new Exception("Telemetry test mutation");
            string result=JsonConvert.SerializeObject(new{status="PASS",checks,saveRngPreserved=true});File.WriteAllText("TrainingRuns/Phase11L/telemetry-safety.json",result);return result;
        }
        finally{NeuralLivePilot.ResetSession();}
    }
}
