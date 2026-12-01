using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Finpals.TrainingV11;
using UnityEngine;

namespace Finpals.FullDatasetV11
{
    public static class CompactDatasetVerification
    {
        public static string Run()
        {
            if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode||UnityEditor.EditorApplication.isCompiling)throw new Exception("Run in Edit mode");
            FullDatasetGenerator.VerifyFrozen();var rng=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");int checks=0;
            Action<bool,string> check=(ok,why)=>{checks++;if(!ok)throw new Exception(why);};
            var threaded=Task.Run(()=>Enumerable.Range(0,1000).Select(CompactEncoding.Build).ToArray()).GetAwaiter().GetResult();
            for(int i=0;i<1000;i++)
            {
                var a=CompactEncoding.Build(i);var b=threaded[i];check(a.rejection==null&&b.rejection==null,"sample valid");
                check(a.featureBytes.SequenceEqual(b.featureBytes),"main/worker binary equality");check(a.fingerprint.SequenceEqual(b.fingerprint),"main/worker hash equality");
                check(JsonConvert.SerializeObject(a.sample)==JsonConvert.SerializeObject(b.sample),"main/worker exact typed records");
                check(CompactEncoding.Hex(a.fingerprint)==CanonicalFeatureEncoder.Fingerprint(a.sample),"authoritative fingerprint equivalence");
                check(a.split==b.split,"split deterministic");
                var features=CanonicalFeatureEncoder.EncodeInput(a.sample.input).Values;
                a.sample.metadata=null;a.sample.analysis=null;a.sample.acceptedTeacherProposal=null;a.sample.versions=null;
                check(CompactEncoding.Floats(CanonicalFeatureEncoder.EncodeInput(a.sample.input).Values).SequenceEqual(a.featureBytes),"output/metadata leakage");
            }
            foreach(ulong bucket in new ulong[]{0,8999,9000,9499,9500,9999,10000,ulong.MaxValue})
            {var bytes=new byte[32];ulong x=bucket;for(int i=7;i>=0;i--){bytes[i]=(byte)x;x>>=8;}byte expected=(byte)(bucket%10000<9000?0:bucket%10000<9500?1:2);check(CompactEncoding.Split(bytes)==expected,"split boundary");}
            var keyA=new FingerprintKey(threaded[0].fingerprint);check(keyA.Equals(new FingerprintKey(threaded[0].fingerprint)),"hash key equality");check(!keyA.Equals(new FingerprintKey(threaded[1].fingerprint)),"hash key distinction");
            check(save==PlayerPrefs.GetString("pf_tank_v1",""),"save unchanged");check(rng.Equals(UnityEngine.Random.state),"RNG unchanged");FullDatasetGenerator.VerifyFrozen();
            string report="PASS: "+checks+" compact encoding, thread equivalence, frozen fingerprint, deterministic split and leakage checks; save/RNG unchanged.";
            Directory.CreateDirectory(FullDatasetGenerator.Output);File.WriteAllText(FullDatasetGenerator.Output+"/compact-verification.txt",report+"\n");return report;
        }
    }
}
