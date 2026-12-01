using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Finpals.NeuralShadow;
using Finpals.Training;
using Finpals.TrainingV11;

// Explicit, read-only replay of frozen samples and previously captured live contexts.
[InitializeOnLoad]
public static class SocializeResolverVerification
{
    const string Folder="TrainingRuns/Phase10G/";
    static BinaryReader reader;
    static FishTrainingSample[] controlled;
    static readonly NeuralFeatureEncoder encoder=new NeuralFeatureEncoder();
    static readonly UtilityBehaviorBrain teacher=new UtilityBehaviorBrain();
    static readonly MethodInfo socialTarget=typeof(UtilityBehaviorBrain).GetMethod("SocialTarget",BindingFlags.Instance|BindingFlags.NonPublic);
    static int done,total,checks,ties,live;
    static string status="Idle",save,random;
    public static string Status=>reader!=null?$"Raw replay {done}/{total}; checks={checks}":status;
    static SocializeResolverVerification(){AssemblyReloadEvents.beforeAssemblyReload+=Cleanup;}
    static void Cleanup(){EditorApplication.update-=Tick;reader?.Dispose();reader=null;}
    static void Need(bool ok,string label){checks++;if(!ok)throw new Exception(label+" row="+done);}
    static NeuralDecision Decision(int[] a)=>new NeuralDecision{action=a[0],target=a[1],social=a[2],location=a[3],obj=a[4]};
    static int[] Values(NeuralDecision d)=>new[]{d.action,d.target,d.social,d.location,d.obj};
    static int[] ReadDecision()=>Enumerable.Range(0,5).Select(_=>reader.ReadInt32()).ToArray();
    public static void Begin()
    {
        if(reader!=null||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle editor required");
        UtilityTeacherFreeze.Verify();done=checks=ties=live=0;
        save=PlayerPrefs.GetString("pf_tank_v1","");random=JsonUtility.ToJson(UnityEngine.Random.state);
        controlled=File.ReadLines("TrainingRuns/Phase10B5/cases.jsonl").Select(l=>TrainingContractV11.Deserialize(JObject.Parse(l)["sample"].ToString(Formatting.None))).ToArray();
        reader=new BinaryReader(File.OpenRead(Folder+"dataset-probes.bin"));total=reader.ReadInt32();
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
    }
    static void CheckResolved(FishObservation o,FishBrainContext c,NeuralDecision baseline,int[] expected,float[] logits)
    {
        var d=SocializeTieResolver.Resolve(o,baseline,logits);
        Need(Values(d).SequenceEqual(expected),"Runtime / offline resolver mismatch");
        Need(d.action!=6||SocializeTieResolver.Eligible(o,d.target),"Invalid selected Socialize");
        int winner=SocializeTieResolver.MaximumTieWinner(o);
        if(winner>=0){ties++;var oracle=(NearbyFishObservation)socialTarget.Invoke(teacher,new object[]{o,c});Need(oracle.FishId==o.NearbyFish[winner].FishId,"Exact teacher tie ordering");}
        else if(SocializeTieResolver.Eligible(o,baseline.social))Need(d.social==baseline.social,"Untied learned ranking changed");
        Need(d.location==baseline.location&&d.obj==baseline.obj,"Other heads changed");
    }
    static void Tick()
    {
        try
        {
            for(int batch=0;batch<128&&done<total;batch++,done++)
            {
                int split=reader.ReadInt32(),id=reader.ReadInt32(),action=reader.ReadInt32();reader.ReadInt32();
                var x=new float[398];var logits=new float[36];for(int i=0;i<x.Length;i++)x[i]=reader.ReadSingle();for(int i=0;i<36;i++)logits[i]=reader.ReadSingle();
                var baseline=Decision(ReadDecision());var expected=ReadDecision();
                FishTrainingSample sample;
                if(split==2)sample=controlled[id];else{var raw=Finpals.Pilot.FishPilotStates.Build(id);sample=TrainingContractV11.NewFromInputs(raw.input,raw.metadata);}
                TrainingContractV11.CheckInput(sample);NeuralProbeReplay.Restore(sample,out var o,out var c);
                // Full stored vectors use the frozen DTO encoder. The replay helper
                // recomputes player distance from positions; do not substitute it for
                // the stored vector. Social fields must also match runtime encoding.
                var canonical=CanonicalFeatureEncoder.EncodeInput(sample.input).Values;
                var actual=new float[398];encoder.Encode(o,c,actual);
                for(int i=0;i<398;i++)Need(BitConverter.SingleToInt32Bits(x[i])==BitConverter.SingleToInt32Bits(canonical[i]),"Frozen feature bytes offset="+i);
                for(int i=125;i<200;i++)Need(BitConverter.SingleToInt32Bits(x[i])==BitConverter.SingleToInt32Bits(actual[i]),"Runtime social feature bytes offset="+i);
                Need(x[5]==actual[5],"Runtime social trait");
                Need((int)teacher.Evaluate(o,c).Action==action,"Frozen teacher label");
                CheckResolved(o,c,baseline,expected,logits);
            }
            if(done<total)return;
            ReplayLive();UnitCases();Need(save==PlayerPrefs.GetString("pf_tank_v1","")&&random==JsonUtility.ToJson(UnityEngine.Random.state),"Save/RNG preservation");
            status=$"PASS: original/control rows={done}; historical live={live}; exact ties={ties}; checks={checks}";
            File.WriteAllText(Folder+"unity-resolver-verification.txt",status);Cleanup();
        }
        catch(Exception e){status="FAIL: "+e;File.WriteAllText(Folder+"unity-resolver-verification.txt",status);Cleanup();}
    }
    static void ReplayLive()
    {
        foreach(string file in Directory.GetFiles(Folder,"10*-cases.jsonl"))foreach(string line in File.ReadLines(file))
        {
            var row=JObject.Parse(line);var s=row["source"];
            var data=new FishObservationData{fishId=(string)s["fishId"],social=(float)s["stats"][5],nearbyFish=s["nearby"].Select(f=>new NearbyFishObservation((string)f["id"],"",(float)f["distance"],FishLifeStage.Adult,(bool)f["available"],f["relationship"].Type==JTokenType.Null?null:f["relationship"].ToObject<FishRelationship>()))};
            var o=FishObservation.FromData(data);
            CheckResolved(o,null,Decision(row["baseline"].ToObject<int[]>()),row["expected"].ToObject<int[]>(),new float[36]);live++;
        }
    }
    static FishObservation Observation(params NearbyFishObservation[] fish)=>FishObservation.FromData(new FishObservationData{fishId="self",social=8,nearbyFish=fish});
    static NearbyFishObservation Fish(string id,float distance,bool available=true,float affinity=5)=>new NearbyFishObservation(id,"",distance,FishLifeStage.Adult,available,new FishRelationship{otherFishId=id,affinity=affinity,familiarity=5});
    static void UnitCases()
    {
        var o=Observation(Fish("z",1),Fish("a",2));Need(SocializeTieResolver.MaximumTieWinner(o)==0,"Distance before ID");
        o=Observation(Fish("z",1),Fish("a",1));Need(o.NearbyFish[SocializeTieResolver.MaximumTieWinner(o)].FishId=="a","Ordinal ID final tie");
        float adjacent=BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(1f)+1);
        o=Observation(Fish("z",1),Fish("a",adjacent));Need(o.NearbyFish[SocializeTieResolver.MaximumTieWinner(o)].FishId=="z","Raw adjacent distance ordering");
        o=Observation(Fish("a",1,true,4),Fish("b",2,true,4),Fish("c",3,true,6));Need(SocializeTieResolver.MaximumTieWinner(o)==-1,"Lower utility ties do not override");
        var wrong=new NeuralDecision{action=6,target=0,social=0,location=3,obj=7};Need(SocializeTieResolver.Resolve(o,wrong,new float[36]).social==0,"Unique maximum preserves learned ranking");
        o=Observation(Fish("a",1,true,5),Fish("b",2,true,5.001f));Need(SocializeTieResolver.MaximumTieWinner(o)==-1,"No near-tie band");
        o=Observation(Fish("a",1,false),Fish("b",2));Need(SocializeTieResolver.Resolve(o,wrong,new float[36]).social==1,"Invalid learned partner masked");
        o=Observation(Fish("a",1,false),Fish("self",0),Fish(" ",0));var d=SocializeTieResolver.Resolve(o,wrong,new float[36]);Need(d.action==0&&d.target==-1,"No valid partner abstains");
    }
}
