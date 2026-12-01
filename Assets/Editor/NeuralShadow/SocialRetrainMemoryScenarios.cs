using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

// Seeded histories belong only to disposable test fish. No fabricated live events.
public static class SocialRetrainMemoryScenarios
{
    static readonly Dictionary<string,string> labels=new Dictionary<string,string>();
    public static string Label(string id)=>labels.TryGetValue(id,out var label)?label:"unknown";
    public static void Initialize(IReadOnlyList<FishController> fish)
    {
        labels.Clear();var records=new List<object>();long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string[] names={"recent-fed","recent-soothed","repeated-positive-attention","mixed-player-history","recent-startle","old-positive-ignored","no-player-history","bonded-positive","rival-positive","fatigue-competition","hunger-competition"};
        for(int i=0;i<fish.Count;i++)
        {
            var f=fish[i];var m=f.GetComponent<FishMemoryComponent>();var id=f.GetComponent<FishIdentity>().Id;
            labels[id]=names[i%names.Length];
            f.State.trust=10;f.State.social=8;f.State.bold=2;f.State.curiosity=0;
            // Existing spawn placement and ordinary movement are retained.
            if(i!=6)
            {
                for(int j=0;j<3;j++)
                {
                    bool negative=i==4||(i==3&&j==0);
                    var type=negative?FishMemoryType.StartledByPlayer:(i==0?FishMemoryType.FedByPlayer:FishMemoryType.SoothedByPlayer);
                    m.Memories.Add(new FishMemory{memoryId="11h-seed-"+i+"-"+j,eventId="11h-seed-event-"+i+"-"+j,subjectFishId=id,
                        type=type,category=FishMemoryCategory.Player,valence=negative?FishMemoryValence.Negative:FishMemoryValence.Positive,
                        timestampUnixMs=now-(i==5?86400000:10000+j*10000),importance=8,detail="disposable seeded history"});
                }
            }
            for(int j=0;j<fish.Count;j++)if(j!=i)
                m.Relationships.Restore(new FishRelationship{otherFishId=fish[j].GetComponent<FishIdentity>().Id,
                    affinity=i==7?10:i==8?0:3,familiarity=i==6?0:8,rivalry=i==8?10:0});
            records.Add(new{fishId=id,scenario=labels[id],history=m.Export()});
        }
        File.WriteAllText(SocialRetrainCoverageAudit.OutputRoot+"/seeded-contexts.json",JsonConvert.SerializeObject(records,Formatting.Indented));
    }
}
