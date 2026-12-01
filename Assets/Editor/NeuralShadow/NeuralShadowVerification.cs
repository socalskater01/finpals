using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Finpals.NeuralShadow;
using Finpals.Training;
using Finpals.TrainingV11;

[InitializeOnLoad]
public static class NeuralShadowVerification
{
    const string Folder="TrainingRuns/Phase10D/";
    static NeuralInferenceSession session;
    static BinaryReader reader;
    static int rows,done,featuresChecked,actionErrors,targetErrors,headErrors,cpuResolverErrors,checks;
    static double[] maxDiff;
    static readonly List<string> disagreements=new List<string>();
    static string failure;
    static bool running;
    static UnityEngine.Random.State random;
    public static string Status=>running?$"Parity {done}/{rows}":failure??$"Complete: rows={done}, action={actionErrors}, target={targetErrors}, heads={headErrors}, resolver={cpuResolverErrors}, checks={checks}";
    static NeuralShadowVerification()
    {
        AssemblyReloadEvents.beforeAssemblyReload+=Cleanup;
        EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.ExitingPlayMode)FishNeuralShadow.Shutdown();};
    }
    static void Cleanup(){EditorApplication.update-=Tick;reader?.Dispose();reader=null;session?.Dispose();session=null;FishNeuralShadow.Shutdown();running=false;}
    static void Check(bool condition,string label){checks++;if(!condition)throw new Exception(label);}
    [MenuItem("Tools/FINPALS/Neural Shadow/Run Offline Parity")]
    public static void Begin()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||running)throw new InvalidOperationException("Idle Edit mode required");
        done=featuresChecked=actionErrors=targetErrors=headErrors=cpuResolverErrors=checks=0;failure=null;disagreements.Clear();maxDiff=new double[4];random=UnityEngine.Random.state;
        try
        {
            session=new NeuralInferenceSession();
            var encoder=new NeuralFeatureEncoder();var encoded=new float[398];
            var controlled=new List<float[]>();
            foreach(string line in File.ReadLines("TrainingRuns/Phase10B5/cases.jsonl"))
            {
                var row=JObject.Parse(line);var sample=TrainingContractV11.Deserialize(row["sample"].ToString(Formatting.None));
                NeuralProbeReplay.Restore(sample,out var o,out var c);encoder.Encode(o,c,encoded);
                var canonical=CanonicalFeatureEncoder.Encode(sample).Values;var bytes=Convert.FromBase64String((string)row["features"]);var expected=new float[398];Buffer.BlockCopy(bytes,0,expected,0,bytes.Length);
                for(int i=0;i<398;i++)Check(BitConverter.SingleToInt32Bits(encoded[i])==BitConverter.SingleToInt32Bits(expected[i])&&BitConverter.SingleToInt32Bits(canonical[i])==BitConverter.SingleToInt32Bits(expected[i]),"Feature mismatch case="+controlled.Count+" offset="+i);
                controlled.Add(expected);featuresChecked++;
            }
            var original=JArray.Parse(File.ReadAllText(Folder+"tie-probes.json"));var reference=JArray.Parse(File.ReadAllText(Folder+"canonical-scores.json"));double maxCanonical=0;
            foreach(var row in original)
            {
                int index=(int)row["case_id"],action=(int)row["action"];var x=controlled[index];var scores=new float[action==6?3:12];
                var validSlots=row["valid_slots"].ToObject<int[]>();var validScores=row["cpu_logits"].ToObject<float[]>();
                for(int i=0;i<validSlots.Length;i++)scores[validSlots[i]]=validScores[i];
                int answer=session.Resolver.Head(x,scores,0,action);Check(answer==(int)row["cuda_target"],"Original tie case="+index);
                var actual=session.Resolver.CanonicalScores(x,action);var expected=reference.First(v=>(int)v["case"]==index)["scores"].ToObject<double[]>();
                for(int i=0;i<actual.Length;i++)maxCanonical=Math.Max(maxCanonical,Math.Abs(actual[i]-expected[i]));
            }
            File.WriteAllText(Folder+"resolver-check.json",JsonConvert.SerializeObject(new{original19Passed=true,maxCanonicalBinary64Difference=maxCanonical,relativeGuard=CanonicalTargetResolver.RelativeGuard},Formatting.Indented));
            bool failed=false;try{using(var missing=new NeuralInferenceSession("FinpalsNeural/intentionally-missing")){} }catch(FileNotFoundException){failed=true;}Check(failed,"Missing model must fail closed");
            reader=new BinaryReader(File.OpenRead(Folder+"parity-probes.bin"));rows=reader.ReadInt32();running=true;EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        catch(Exception e){failure=e.ToString();Finish();throw;}
    }
    static float[] Floats(int count){var result=new float[count];var bytes=reader.ReadBytes(count*4);if(bytes.Length!=count*4)throw new EndOfStreamException();Buffer.BlockCopy(bytes,0,result,0,bytes.Length);return result;}
    static void Tick()
    {
        try
        {
            for(int n=0;n<24&&done<rows;n++,done++)
            {
                string id=System.Text.Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadInt32()));var x=Floats(398);var expected=Floats(36);var cpu=Floats(36);
                int action=reader.ReadInt32(),target=reader.ReadInt32(),social=reader.ReadInt32(),location=reader.ReadInt32(),obj=reader.ReadInt32();
                var output=new float[36];session.Infer(x,output);var result=session.Resolver.Decode(x,output);var old=session.Resolver.Decode(x,cpu);
                bool mismatch=false;
                if(result.action!=action){actionErrors++;mismatch=true;}if(result.target!=target){targetErrors++;mismatch=true;}
                if(result.social!=social||result.location!=location||result.obj!=obj){headErrors++;mismatch=true;}
                if(old.action!=action||old.target!=target||old.social!=social||old.location!=location||old.obj!=obj)cpuResolverErrors++;
                if(mismatch&&disagreements.Count<100)disagreements.Add(id+" expected="+action+","+target+","+social+","+location+","+obj+" actual="+JsonUtility.ToJson(result));
                for(int i=0;i<36;i++){int head=i<9?0:i<12?1:i<24?2:3;maxDiff[head]=Math.Max(maxDiff[head],Math.Abs((double)output[i]-expected[i]));}
                checks+=5;
            }
            if(done>=rows)Finish();
        }
        catch(Exception e){failure=e.ToString();Finish();}
    }
    static void Finish()
    {
        bool rngUnchanged=UnityEngine.Random.state.Equals(random);
        var report=new{status=failure==null&&actionErrors==0&&targetErrors==0&&headErrors==0&&cpuResolverErrors==0&&rngUnchanged?"PASS":"FAIL",rows=done,featuresChecked,featureFloatChecks=featuresChecked*398,actionErrors,targetErrors,headErrors,cpuResolverErrors,maxAbsLogitDifference=maxDiff,checks,rngUnchanged,failure,disagreements};
        File.WriteAllText(Folder+"unity-parity.json",JsonConvert.SerializeObject(report,Formatting.Indented));Cleanup();
    }
    [MenuItem("Tools/FINPALS/Neural Shadow/Export Current Session")]
    public static void ExportSession()=>File.WriteAllText(Folder+"live-session.json",JsonConvert.SerializeObject(new{telemetry=FishNeuralShadow.Telemetry,records=FishNeuralShadow.Snapshot()},Formatting.Indented));

    [MenuItem("Tools/FINPALS/Neural Shadow/Verify Broad Feature Projection")]
    public static void VerifyBroadFeatures()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle Edit mode required");
        var encoder=new NeuralFeatureEncoder();var values=new float[398];int rows=0,checks=0,rehydratedDistances=0;
        // The frozen replay adapter reconstructs player geometry with Vector2.Distance.
        // For an encoder test restore the RECORDED binary32 scalar, not a fresh sqrt.
        // This edits only disposable fixture objects, never gameplay providers or data.
        var distanceField=typeof(PlayerInteractionObservation).GetField("<Distance>k__BackingField",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        foreach(string line in File.ReadLines("TrainingData/Pilot-v1.1/pilot-100k.jsonl"))
        {
            var sample=TrainingContractV11.Deserialize(line);NeuralProbeReplay.Restore(sample,out var o,out var c);
            if(sample.input.observation.player.position.mask==1)
            {
                float recorded=sample.input.observation.player.position.distance;
                if(o.Player.Distance!=recorded)rehydratedDistances++;
                distanceField.SetValue(o.Player,(float?)recorded);
            }
            encoder.Encode(o,c,values);var expected=CanonicalFeatureEncoder.Encode(sample).Values;
            for(int i=0;i<398;i++)
            {
                if(BitConverter.SingleToInt32Bits(values[i])!=BitConverter.SingleToInt32Bits(expected[i]))throw new Exception("Broad feature mismatch row="+rows+" offset="+i);
                checks++;
            }
            if(++rows==1000)break;
        }
        File.WriteAllText(Folder+"broad-feature-check.json",JsonConvert.SerializeObject(new{status="PASS",rows,checks,rehydratedDistances,fixtureNote="Recorded player distance restored in detached fixtures to avoid re-rounding Vector2.Distance; runtime provider and dataset untouched"},Formatting.Indented));
    }
}
