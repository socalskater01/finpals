using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

public static class SocialRetrainMemoryVerification
{
    public static void Run(FishController fish)
    {
        var checks=new List<string>();Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);checks.Add(label);};
        var a=fish.GetComponent<FishBrainAgent>();var random=UnityEngine.Random.state;string before=JsonUtility.ToJson(TankSave.Capture(fish));
        var o=FishObservation.Capture(fish);var capture=FishMemoryContext.Capture(a.Memory,o.NearestFishId,3);
        var c=new FishBrainContext(o,a.Capabilities,123,capture,fish.hungerToEat,fish.energyToRest,fish.energyToWake);
        var encoder=new NeuralFeatureEncoder();var full=new float[398];encoder.Encode(o,c,full);
        check(c.ImportantMemories.Count==Math.Min(3,a.Memory.Memories.Count),"full bounded memory included");
        check(JsonConvert.SerializeObject(c.NearbyRelationship)==JsonConvert.SerializeObject(capture.NearestFishRelationship),"nearest relationship included");
        check(o.NearbyFish.All(n=>JsonConvert.SerializeObject(n.Relationship)==JsonConvert.SerializeObject(a.Memory.Relationships.Get(n.FishId))),"every bounded neighbor relationship included");
        var empty=new FishBrainContext(o,a.Capabilities,123,null,fish.hungerToEat,fish.energyToRest,fish.energyToWake);
        var omitted=new float[398];encoder.Encode(o,empty,omitted);
        check(full.Where((v,i)=>v!=omitted[i]).Any(),"audit detects omitted memory features");
        var teacher=new UtilityBehaviorBrain();teacher.Evaluate(o,c);
        check(teacher.LastEvaluation.MemoryEffects.Count>0,"teacher evaluates captured memory effects");
        foreach(var valence in new[]{FishMemoryValence.Positive,FishMemoryValence.Negative})
        foreach(long age in new long[]{0,60000,86400000})
        {
            var memory=new FishMemory{memoryId="controlled",subjectFishId=o.FishId,type=valence==FishMemoryValence.Positive?FishMemoryType.SoothedByPlayer:FishMemoryType.StartledByPlayer,
                valence=valence,category=FishMemoryCategory.Player,importance=10,timestampUnixMs=o.TimestampUnixMs-age};
            var test=new FishBrainContext(o,a.Capabilities,124,FishMemoryContext.FromData(new[]{memory},c.NearbyRelationship),fish.hungerToEat,fish.energyToRest,fish.energyToWake);
            teacher.Evaluate(o,test);var effect=teacher.LastEvaluation.MemoryEffects.Single();
            check(valence==FishMemoryValence.Positive?effect.SignedInfluence>0:effect.SignedInfluence<0,"correct memory sign at age "+age+" / "+valence);
        }
        check(before==JsonUtility.ToJson(TankSave.Capture(fish)),"audit leaves state and experience unchanged");
        check(random.Equals(UnityEngine.Random.state),"audit consumes no gameplay RNG");
        File.WriteAllText("TrainingRuns/Phase11L/memory-context-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks=checks.Count,passed=checks},Formatting.Indented));
    }
}
