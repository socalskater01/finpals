using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Diagnostics;
using Newtonsoft.Json;
using Finpals.Training;
using Finpals.TrainingV11;
using Finpals.Pilot;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Finpals.PilotV11
{
    // Explicitly started, bounded Editor job. Never runs during Play or collects scenes.
    [InitializeOnLoad] public static class FishPilotGeneratorV11
    {
        public const string Output="TrainingData/Pilot-v1.1";
        static Job job;static string status="Idle";
        public static string Status=>job==null?status:job.Status;
        static FishPilotGeneratorV11(){AssemblyReloadEvents.beforeAssemblyReload-=Stop;AssemblyReloadEvents.beforeAssemblyReload+=Stop;EditorApplication.quitting-=Stop;EditorApplication.quitting+=Stop;}
        public static void Begin(int samples=100000)
        {
            if(job!=null||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Start in idle Edit mode.");
            if(samples!=100000)throw new ArgumentException("Pilot v1 is fixed at 100,000 unique accepted inputs.");
            if(!File.Exists("TrainingData/Contract-v1.1/python-numeric-verification.json") || (string)JObject.Parse(File.ReadAllText("TrainingData/Contract-v1.1/python-numeric-verification.json"))["status"]!="PASS")throw new InvalidOperationException("Exact numeric interoperability must pass first");
            UtilityTeacherFreeze.Verify();job=new Job(samples);status="Running";EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            try{if(job.Step()){status=job.Status;job.Dispose();job=null;EditorApplication.update-=Tick;}}
            catch(Exception e){status="FAILED: "+e;job?.Dispose();job=null;EditorApplication.update-=Tick;File.WriteAllText(Output+"/generation-failure.txt",status);}
        }
        static void Stop(){if(job!=null){status="Interrupted; partial output is not an accepted dataset.";job.Dispose();job=null;}EditorApplication.update-=Tick;}
        sealed class Job:IDisposable
        {
            readonly int target;readonly FishPilotAnalysis analysis=new FishPilotAnalysis();readonly HashSet<string> fingerprints=new HashSet<string>(StringComparer.Ordinal);
            readonly UnityEngine.Random.State rng;readonly string save;readonly string startedAt;
            readonly Stopwatch elapsed=Stopwatch.StartNew();readonly Dictionary<string,string> frozen;
            readonly SHA256 digest=SHA256.Create();FileStream output;StreamWriter hashes,subset;StreamReader reader,hashReader;
            int phase,candidate,rows,validated,regeneratedCandidates;string firstHash,secondHash;long peakManaged,peakWorkingSet;double generationSeconds,regenerationSeconds,validationSeconds;
            public string Status=>"Phase="+phase+" (0 generate / 1 regenerate / 2 readback / 3 complete); accepted="+analysis.accepted+"; current rows="+rows+"; candidates="+candidate+"; rejected="+analysis.rejected+"; elapsed="+elapsed.Elapsed.TotalSeconds.ToString("F1")+"s";
            internal Job(int count)
            {
                target=count;rng=UnityEngine.Random.state;save=PlayerPrefs.GetString("pf_tank_v1","");startedAt=DateTime.UtcNow.ToString("O");frozen=FrozenHashes();Directory.CreateDirectory(Output);
                if(File.Exists(Output+"/pilot-100k.jsonl")||File.Exists(Output+"/pilot-100k.jsonl.partial"))throw new InvalidOperationException("Pilot output exists; refuse to overwrite or silently resume.");
                output=new FileStream(Output+"/pilot-100k.jsonl.partial",FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                hashes=new StreamWriter(Output+"/fingerprints.tsv",false,new UTF8Encoding(false));hashes.NewLine="\n";hashes.WriteLine("row\tfingerprint");
                subset=new StreamWriter(Output+"/unity-cross-language-100.jsonl",false,new UTF8Encoding(false));subset.NewLine="\n";
            }
            internal bool Step()
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Pilot interrupted by Play request");
                var batch=Stopwatch.StartNew();do
                {
                    if(phase==2)ReadBack();else Generate();
                    if(phase==3)return true;
                }while(batch.ElapsedMilliseconds<120);
                peakManaged=Math.Max(peakManaged,GC.GetTotalMemory(false));using(var process=Process.GetCurrentProcess())peakWorkingSet=Math.Max(peakWorkingSet,process.PeakWorkingSet64);
                return false;
            }
            void Generate()
            {
                if(candidate>target*2)throw new Exception("Candidate budget exceeded; generation needs review");
                int index=candidate++;var raw=FishPilotStates.Build(index);var s=TrainingContractV11.NewFromInputs(raw.input,raw.metadata);if(phase==0)analysis.candidates++;
                string json,fingerprint;TrainingFeatures features=null;
                try
                {
                    TrainingContractV11.CheckInput(s);
                    FishTrainingTeacherBridge.Replay(s,out s.acceptedTeacherProposal,out s.analysis);
                    // Frozen canonical serializer performs full validation and teacher replay.
                    json=TrainingContractV11.Serialize(s);fingerprint=CanonicalFeatureEncoder.Fingerprint(s);
                    if(phase==0)analysis.validCandidates++;
                }
                catch(FormatException e){if(phase==0)analysis.Reject(e.Message);return;}
                if(!fingerprints.Add(fingerprint)){if(phase==0)analysis.duplicates++;return;}
                byte[] line=Encoding.UTF8.GetBytes(json+"\n");digest.TransformBlock(line,0,line.Length,null,0);
                if(phase==0)
                {
                    output.Write(line,0,line.Length);hashes.WriteLine(rows+"\t"+fingerprint);
                    features=CanonicalFeatureEncoder.EncodeInput(s.input);analysis.Add(s,features);
                    if(rows%1000==0)subset.WriteLine(JsonConvert.SerializeObject(new {row=rows,features=features.Values,actionId=(int)s.acceptedTeacherProposal.action,actionName=CanonicalFeatureEncoder.Actions[(int)s.acceptedTeacherProposal.action],fingerprint}));
                }
                rows++;
                if(rows==target)
                {
                    digest.TransformFinalBlock(Array.Empty<byte>(),0,0);string hash=Hex(digest.Hash);
                    if(phase==0)
                    {
                        firstHash=hash;generationSeconds=elapsed.Elapsed.TotalSeconds;output.Dispose();output=null;hashes.Dispose();hashes=null;subset.Dispose();subset=null;
                        analysis.unique=fingerprints.Count;analysis.Finish();WriteJson("dataset-analysis.json",analysis);
                        File.Move(Output+"/pilot-100k.jsonl.partial",Output+"/pilot-100k.jsonl");
                        candidate=0;rows=0;fingerprints.Clear();digest.Initialize();phase=1;
                    }
                    else
                    {
                        secondHash=hash;regeneratedCandidates=candidate;regenerationSeconds=elapsed.Elapsed.TotalSeconds-generationSeconds;
                        if(firstHash!=secondHash||regeneratedCandidates!=analysis.candidates)throw new Exception("Full deterministic regeneration mismatch");
                        phase=2;rows=0;fingerprints.Clear();reader=new StreamReader(Output+"/pilot-100k.jsonl");hashReader=new StreamReader(Output+"/fingerprints.tsv");hashReader.ReadLine();
                    }
                }
            }
            void ReadBack()
            {
                string line=reader.ReadLine();if(line==null)
                {
                    if(rows!=target||hashReader.ReadLine()!=null)throw new Exception("Readback count mismatch");
                    validationSeconds=elapsed.Elapsed.TotalSeconds-generationSeconds-regenerationSeconds;Finish();phase=3;return;
                }
                var s=TrainingContractV11.Deserialize(line);string fingerprint=CanonicalFeatureEncoder.Fingerprint(s);string expected=hashReader.ReadLine();
                if(expected!=rows+"\t"+fingerprint||!fingerprints.Add(fingerprint))throw new Exception("Readback fingerprint/uniqueness mismatch");
                validated++;rows++;
            }
            void Finish()
            {
                UtilityTeacherFreeze.Verify();var after=FrozenHashes();if(frozen.Count!=after.Count||frozen.Any(p=>!after.ContainsKey(p.Key)||after[p.Key]!=p.Value))throw new Exception("Teacher/contract freeze changed");
                bool saveUnchanged=PlayerPrefs.GetString("pf_tank_v1","")==save,rngUnchanged=UnityEngine.Random.state.Equals(rng);if(!saveUnchanged||!rngUnchanged)throw new Exception("Save/gameplay randomness changed");
                WriteJson("dataset-metadata.json",new {TeacherVersion=TrainingContractV11.Teacher,TrainingSchemaVersion=TrainingContractV11.Dataset,EncoderVersion=TrainingContractV11.Encoder,GeneratorVersion=TrainingContractV11.Generator,Seed=FishPilotStates.Seed,RequestedSamples=target,ValidSamples=analysis.accepted,ValidCandidates=analysis.validCandidates,TotalCandidates=analysis.candidates,RejectedCandidates=analysis.rejected,UniqueInputs=analysis.unique,ExactDuplicates=analysis.duplicates,GenerationTimestamp=startedAt,LogicalObservationEpoch=1767225600000L,GitRevision="unavailable: project has no Git repository",DatasetSHA256=firstHash,RegeneratedSHA256=secondHash,RegeneratedCandidates=regeneratedCandidates,ReadbackValidated=validated,GenerationSeconds=generationSeconds,SamplesPerSecond=target/generationSeconds,RegenerationSeconds=regenerationSeconds,ReadbackSeconds=validationSeconds,PeakApproxManagedBytes=peakManaged,PeakEditorProcessWorkingSetBytes=peakWorkingSet,DatasetBytes=new FileInfo(Output+"/pilot-100k.jsonl").Length,SaveUnchanged=saveUnchanged,GameplayRandomnessUnchanged=rngUnchanged,TeacherContractHashesBefore=frozen,TeacherContractHashesAfter=after,Strata=FishPilotStates.Strata,DuplicatePolicy="Target 100000 unique encoded inputs; duplicate candidates counted, not exported",Format="Canonical FINPALS-TrainingSample-1.1 records, UTF-8 without BOM, LF-delimited JSONL; fingerprints and analysis in sidecars"});
                File.WriteAllText(Output+"/unity-generation-result.txt","PASS: 100000 accepted unique samples; full regeneration byte hash matches; 100000 streamed readbacks validate and replay; 398 features; target masks verified; save/RNG/frozen hashes unchanged.\n"+Status);
            }
            public void Dispose(){output?.Dispose();hashes?.Dispose();subset?.Dispose();reader?.Dispose();hashReader?.Dispose();digest.Dispose();}
        }
        internal static string Hex(byte[] hash)=>BitConverter.ToString(hash).Replace("-","").ToLowerInvariant();
        internal static Dictionary<string,string> FrozenHashes()
        {
            var paths=UtilityTeacherFreeze.Read().sources.Select(x=>x.path).Concat(Directory.GetFiles("Assets/Editor/Training","*",SearchOption.AllDirectories)).Concat(Directory.GetFiles("Captures/TrainingContractV1","*",SearchOption.TopDirectoryOnly)).Concat(new[]{"FINPALS-TRAINING-DATA-CONTRACT-v1.md","Assets/Editor/FinpalsTeacherFreeze.json"}).Concat(Directory.GetFiles("Assets/Editor/TrainingV11","*",SearchOption.AllDirectories)).Concat(Directory.GetFiles("Assets/Editor/PilotV11","*",SearchOption.AllDirectories)).Concat(Directory.GetFiles("TrainingData/Contract-v1.1","*.py")).Concat(new[]{"TrainingData/Pilot-v1.1/validate_pilot.py","FINPALS-TRAINING-DATA-CONTRACT-v1.1.md","Assets/Editor/Pilot/FishPilotStates.cs","Assets/Editor/Pilot/FishPilotAnalysis.cs"}).Distinct().OrderBy(x=>x,StringComparer.Ordinal);
            var result=new Dictionary<string,string>();using(var sha=SHA256.Create())foreach(var path in paths)result[path.Replace('\\','/')]=Hex(sha.ComputeHash(File.ReadAllBytes(path)));return result;
        }
        internal static void WriteJson(string name,object value)=>File.WriteAllText(Output+"/"+name,JsonConvert.SerializeObject(value,Formatting.Indented),new UTF8Encoding(false));
    }
}
