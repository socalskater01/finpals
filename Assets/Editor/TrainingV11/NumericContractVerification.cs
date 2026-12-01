using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Finpals.Training;
using Finpals.Pilot;
using UnityEditor;
using UnityEngine;

namespace Finpals.TrainingV11
{
    [InitializeOnLoad] public static class NumericContractVerification
    {
        const string Root="TrainingData/Contract-v1.1";
        static StreamWriter writer;static int row,checks;static string status="Idle";
        static UnityEngine.Random.State rng;static string save;
        public static string Status=>status;
        static NumericContractVerification(){AssemblyReloadEvents.beforeAssemblyReload-=Stop;AssemblyReloadEvents.beforeAssemblyReload+=Stop;EditorApplication.quitting-=Stop;EditorApplication.quitting+=Stop;}
        static void Stop(){writer?.Dispose();writer=null;EditorApplication.update-=Tick;}
        static void Need(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        static uint Bits(float f)=>BitConverter.ToUInt32(BitConverter.GetBytes(f),0);
        static float Float(uint u)=>BitConverter.ToSingle(BitConverter.GetBytes(u),0);
        static void Reject(Action action,string why){bool rejected=false;try{action();}catch(FormatException){rejected=true;}Need(rejected,"Accepted invalid "+why);}
        static string Bytes(TrainingFeatures f){using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){foreach(var v in f.Values)w.Write(v);return Convert.ToBase64String(m.ToArray());}}
        static object Reference(FishTrainingSample s)
        {
            var f=CanonicalFeatureEncoder.Encode(s);var hash=CanonicalFeatureEncoder.Fingerprint(s);var json=TrainingContractV11.Serialize(s);
            Need(f.Values.Length==398,"count");Need(f.Names.SequenceEqual(FishTrainingEncoder.EncodeInput(s.input).Names),"feature order");
            var back=TrainingContractV11.Deserialize(json);
            Need(Bytes(f)==Bytes(CanonicalFeatureEncoder.Encode(back)),"roundtrip bytes");Need(hash==CanonicalFeatureEncoder.Fingerprint(back),"roundtrip hash");
            Need(JToken.DeepEquals(JToken.FromObject(s.acceptedTeacherProposal),JToken.FromObject(back.acceptedTeacherProposal)),"teacher roundtrip");
            // Only raw inputs enter the internal encoder. Poison every label/metadata
            // group to prove these cannot leak into its numeric output.
            var poison=JsonConvert.DeserializeObject<FishTrainingSample>(JsonConvert.SerializeObject(s));
            poison.metadata=null;poison.acceptedTeacherProposal=null;poison.analysis=null;
            Need(Bytes(f)==Bytes(CanonicalFeatureEncoder.EncodeInput(poison.input)),"label leakage");
            return new {sample=JObject.Parse(json),float32LE=Bytes(f),fingerprint=hash};
        }
        static void Locales(FishTrainingSample s)
        {
            string expected=TrainingContractV11.Serialize(s),hash=CanonicalFeatureEncoder.Fingerprint(s);var prior=CultureInfo.CurrentCulture;
            try{foreach(string locale in new[]{"en-US","fr-FR","de-DE"}){CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(locale);
                Need(TrainingContractV11.Serialize(s)==expected,"locale JSON");Need(CanonicalFeatureEncoder.Fingerprint(s)==hash,"locale hash");
                var pretty=JObject.Parse(expected).ToString(Formatting.Indented);Need(CanonicalFeatureEncoder.Fingerprint(TrainingContractV11.Deserialize(pretty))==hash,"pretty JSON");}}
            finally{CultureInfo.CurrentCulture=prior;}
        }
        public static void Begin()
        {
            if(writer!=null||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle Edit mode required");
            if(File.Exists(Root+"/numeric-stress.jsonl"))throw new InvalidOperationException("Refusing to overwrite numeric reference evidence");
            Directory.CreateDirectory(Root+"/goldens");rng=UnityEngine.Random.state;save=PlayerPrefs.GetString("pf_tank_v1","");row=checks=0;
            UtilityTeacherFreeze.Verify();var goldens=FishTrainingGoldenSamples.Build();
            foreach(var old in goldens){var s=TrainingContractV11.FromV10(old);File.WriteAllText(Root+"/goldens/"+s.metadata.scenario+".json",JsonConvert.SerializeObject(Reference(s),Formatting.Indented),new UTF8Encoding(false));Locales(s);}
            File.WriteAllLines(Root+"/feature-layout.tsv",new[]{"index\tfeature"}.Concat(CanonicalFeatureEncoder.Encode(TrainingContractV11.FromV10(goldens[0])).Names.Select((x,i)=>i+"\t"+x)));
            var valid=TrainingContractV11.FromV10(goldens[0]);
            Action<Action<FishTrainingSample>,string> invalid=(mutate,name)=>{var s=TrainingContractV11.Deserialize(TrainingContractV11.Serialize(valid));mutate(s);Reject(()=>TrainingContractV11.RequireValid(s),name);};
            invalid(s=>s.versions.dataset=TrainingVersions.Dataset,"schema");invalid(s=>s.versions.encoder=TrainingVersions.Encoder,"encoder");invalid(s=>s.versions.teacher="wrong","teacher");
            invalid(s=>s.input.observation.stats[0]=-float.Epsilon,"stat below zero");invalid(s=>s.input.observation.stats[0]=Float(Bits(10f)+1),"stat above ten");
            invalid(s=>s.input.observation.stats[0]=float.NaN,"NaN");invalid(s=>s.input.observation.stats[0]=float.PositiveInfinity,"Infinity");
            invalid(s=>s.input.observation.food.mask=0,"mask");invalid(s=>s.input.capabilityBits=0,"capabilities");invalid(s=>s.acceptedTeacherProposal.targetIndex=3,"target index");
            invalid(s=>s.input.restrictions.interruptible=0,"restriction");invalid(s=>s.metadata.acceptedAtUnixMs+=5000,"stale");invalid(s=>s.analysis.winnerUtility=0,"teacher replay");
            Need(TrainingContractV11.Validate(valid,"bad").Length==1,"bad hash accepted");Reject(()=>FishTrainingValidator.RequireValid(valid),"old validator accepts new");
            Reject(()=>TrainingContractV11.RequireValid(goldens[0]),"new accepts old");
            foreach(string key in new[]{"dataset","encoder","teacher","generator"}){var token=JObject.Parse(TrainingContractV11.Serialize(valid));token["versions"][key]="wrong";Reject(()=>TrainingContractV11.Deserialize(token.ToString()),key+" wire");}
            var probes=new List<object>();foreach(double x in new[]{-2.0,-1.0000000000000002,-1.0,-0.0000000000000001,-0.0,0.0,double.Epsilon,0.9999999999999999,1.0,1.0000000000000002,2.0})foreach(bool signed in new[]{false,true})probes.Add(new{value=x,signed,bits=Bits(CanonicalNumbers.Emit(x,signed))});
            foreach(double x in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})Reject(()=>CanonicalNumbers.Emit(x),"nonfinite emission");
            File.WriteAllText(Root+"/clamp-probes.json",JsonConvert.SerializeObject(probes,Formatting.Indented));
            writer=new StreamWriter(Root+"/numeric-stress.jsonl",false,new UTF8Encoding(false));writer.NewLine="\n";status="Running 0/10000";EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        static FishTrainingSample Stress(int i)
        {
            var original=FishPilotStates.Build(i);var s=TrainingContractV11.NewFromInputs(original.input,original.metadata);var o=s.input.observation;
            float[] stats={0,float.Epsilon,0.000001f,0.1f,1f,3.33333325f,Float(Bits(10f)-1),10};
            for(int k=0;k<7;k++)o.stats[k]=stats[(i+k)%stats.Length];
            float[] distances={0,float.Epsilon,0.000001f,Float(Bits(1f)-1),1,Float(Bits(1f)+1),3.37754321f,10,29999.998f,30000};
            o.reefDistance=new TrainingMetric {mask=i%3==0?0:1,value=i%3==0?0:distances[i%10]};
            o.bubbleDistance=new TrainingMetric {mask=1,value=distances[(i+3)%10]};o.wallDistance=new TrainingMetric {mask=1,value=distances[(i+7)%10]};
            if(o.conditions.mask==1){o.conditions.population=i%2==0?0:10000;o.conditions.algae=new TrainingMetric{mask=1,value=i%2==0?0:Float(Bits(1f)-1)};}
            long[] ages={0,1,999,1000,119999,120000,120001,315360000000L};
            foreach(var m in s.input.brainContext.memories)if(m.mask==1)m.ageMs=ages[i%ages.Length];
            s.input.brainContext.memories=s.input.brainContext.memories.OrderByDescending(m=>m.mask).ThenByDescending(m=>m.importance).ThenBy(m=>m.ageMs).ThenBy(m=>m.memoryId,StringComparer.Ordinal).ToArray();
            if(i%10==0){o.position=new[]{i%20==0?-10000f:10000f,0f};o.food=new TrainingPoint{mask=1,x=-o.position[0],distance=20000};o.player=new TrainingPlayer();o.objects=Enumerable.Range(0,12).Select(x=>new TrainingObject()).ToArray();}
            TrainingContractV11.CheckInput(s);FishTrainingTeacherBridge.Replay(s,out s.acceptedTeacherProposal,out s.analysis);return s;
        }
        static void Tick()
        {
            try{
                var watch=System.Diagnostics.Stopwatch.StartNew();do{var s=Stress(row);writer.WriteLine(JsonConvert.SerializeObject(Reference(s)));if(row%100==0)Locales(s);row++;}while(row<10000&&watch.ElapsedMilliseconds<120);
                status="Running "+row+"/10000";
                if(row==10000){Need(save==PlayerPrefs.GetString("pf_tank_v1",""),"save changed");Need(rng.Equals(UnityEngine.Random.state),"RNG changed");UtilityTeacherFreeze.Verify();status="PASS";Stop();
                    File.WriteAllText(Root+"/unity-numeric-verification.json",JsonConvert.SerializeObject(new{status,stressInputs=row,goldens=10,checks,localeSamples=110,locales=new[]{"en-US","fr-FR","de-DE"},saveUnchanged=true,rngUnchanged=true},Formatting.Indented));}
            }catch(Exception e){status="FAILED "+e;Stop();File.WriteAllText(Root+"/numeric-failure.txt",status);}
        }
    }
}
