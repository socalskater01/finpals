using System;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using Finpals.NeuralShadow;

[InitializeOnLoad] public static class SocialCandidateParity
{
    static BinaryReader reader;static NeuralInferenceSession session;
    static int count,done,errors;static double maxDifference;static string status="Idle";
    public static string Status=>status;
    static SocialCandidateParity(){AssemblyReloadEvents.beforeAssemblyReload-=Close;AssemblyReloadEvents.beforeAssemblyReload+=Close;}
    static void Close(){reader?.Dispose();reader=null;session?.Dispose();session=null;EditorApplication.update-=Tick;}
    public static void Begin(){
        if(reader!=null||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle editor required");
        session=new NeuralInferenceSession("FinpalsNeuralPhase10F/student-social","FinpalsNeuralPhase10F/canonical-weights");
        reader=new BinaryReader(File.OpenRead("TrainingRuns/Phase10F/unity-probes.bin"));count=reader.ReadInt32();done=errors=0;maxDifference=0;status="Running";EditorApplication.update+=Tick;
    }
    static void Tick(){try{
        for(int k=0;k<16&&done<count;k++,done++){
            var x=new float[398];var expected=new float[36];var output=new float[36];var decisions=new int[5];
            for(int i=0;i<x.Length;i++)x[i]=reader.ReadSingle();for(int i=0;i<36;i++)expected[i]=reader.ReadSingle();for(int i=0;i<5;i++)decisions[i]=reader.ReadInt32();
            session.Infer(x,output);var d=session.Resolver.Decode(x,output);
            if(d.action!=decisions[0]||d.target!=decisions[1]||d.social!=decisions[2]||d.location!=decisions[3]||d.obj!=decisions[4])errors++;
            if(d.action==6&&d.target<0)throw new Exception("Invalid Socialize prediction");
            for(int i=0;i<36;i++)maxDifference=Math.Max(maxDifference,Math.Abs((double)output[i]-expected[i]));
        }
        status="Parity "+done+"/"+count;
        if(done==count){status=errors==0?"PASS":"FAIL";File.WriteAllText("TrainingRuns/Phase10F/unity-parity.json",JsonConvert.SerializeObject(new{status,count,errors,maxDifference},Formatting.Indented));Close();}
    }catch(Exception e){status="FAILED: "+e;Close();File.WriteAllText("TrainingRuns/Phase10F/unity-parity-failure.txt",status);}}
}
