using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Finpals.Training;
using Finpals.TrainingV11;
using Finpals.Pilot;
using UnityEditor;
using UnityEngine;

namespace Finpals.FullDatasetV11
{
    [InitializeOnLoad] public static class FullDatasetGenerator
    {
        public const string Output="TrainingData/Full-v1.1-2M";
        const int Chunk=256,Workers=1; // Benchmarked 1/4/8/12: one worker avoids Mono GC contention.
        static Job job;static string status="Idle";
        public static string Status=>job==null?status:job.Status;
        static FullDatasetGenerator(){AssemblyReloadEvents.beforeAssemblyReload-=Stop;AssemblyReloadEvents.beforeAssemblyReload+=Stop;EditorApplication.quitting-=Stop;EditorApplication.quitting+=Stop;}
        public static void Begin(bool preflight=false)
        {
            if(job!=null||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle Edit mode required");
            if(!preflight&&(!File.Exists(Output+"/preflight/python-verification.json")||(string)JObject.Parse(File.ReadAllText(Output+"/preflight/python-verification.json"))["status"]!="PASS"))throw new InvalidOperationException("Compact preflight must pass first");
            VerifyFrozen();job=new Job(preflight);status="Running";EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        static void Tick(){try{if(job.Step()){status=job.Status;job.Dispose();job=null;EditorApplication.update-=Tick;}}catch(Exception e){status="FAILED: "+e;string root=job.Root;job.Dispose();job=null;EditorApplication.update-=Tick;File.WriteAllText(root+"/generation-failure.txt",status);}}
        static void Stop(){if(job!=null){status="Interrupted: incomplete dataset is not accepted";job.Dispose();job=null;}EditorApplication.update-=Tick;}
        internal static void WriteJson(string path,object value)=>File.WriteAllText(path,JsonConvert.SerializeObject(value,Formatting.Indented)+"\n",new UTF8Encoding(false));
        internal static string HashFile(string path){using(var s=File.OpenRead(path))using(var sha=SHA256.Create())return CompactEncoding.Hex(sha.ComputeHash(s));}
        internal static void VerifyFrozen()
        {
            UtilityTeacherFreeze.Verify();var frozen=(JObject)JObject.Parse(File.ReadAllText("TrainingData/Pilot-v1.1/contract-v1.1-freeze.json"))["sha256"];
            foreach(var p in frozen.Properties())if(HashFile(p.Name)!=(string)p.Value)throw new Exception("Frozen 9B file changed: "+p.Name);
        }
        internal static Dictionary<string,string> SourceHashes()=>Directory.GetFiles("Assets/Editor/FullDatasetV11","*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).ToDictionary(x=>x.Replace('\\','/'),HashFile);
        sealed class Job:IDisposable
        {
            internal readonly string Root;readonly bool preflight;readonly int target,shardSize,auditStride;
            readonly FishPilotAnalysis analysis=new FishPilotAnalysis();readonly HashSet<FingerprintKey> unique=new HashSet<FingerprintKey>();
            readonly Queue<Task<CompactRecord[]>> pending=new Queue<Task<CompactRecord[]>>();readonly CancellationTokenSource cancel=new CancellationTokenSource();
            readonly Stopwatch elapsed=Stopwatch.StartNew();readonly UnityEngine.Random.State rng;readonly string save,started;
            readonly Dictionary<string,string> sources;readonly List<object> shards=new List<object>();
            readonly long[][] splitActions=Enumerable.Range(0,3).Select(_=>new long[9]).ToArray(),splitQuality=Enumerable.Range(0,3).Select(_=>new long[3]).ToArray();
            readonly long[][] targetSlots=Enumerable.Range(0,9).Select(_=>new long[12]).ToArray(),availableSlots=Enumerable.Range(0,9).Select(_=>new long[12]).ToArray();
            readonly long[] splitCounts=new long[3];long targeted,validPlayer;int accepted,processed,nextCandidate,phase,auditCount,regenScheduled,regenProcessed;
            int[] regenShards;long[] regenIds;CompactTrainingShard writer;StreamWriter audit,auditIndex;long compactBytes,peakManaged,peakWorkingSet;double generationSeconds,regenerationSeconds,writeSeconds;
            public string Status=>"Phase="+phase+" (0 generation / 1 selected-shard regeneration / 2 complete); unique="+accepted+"/"+target+"; candidates="+processed+"; duplicates="+analysis.duplicates+"; rejected="+analysis.rejected+"; regenerated="+regenProcessed+"; elapsed="+elapsed.Elapsed.TotalSeconds.ToString("F1")+"s";
            internal Job(bool preflight)
            {
                this.preflight=preflight;Root=preflight?Output+"/preflight":Output;target=preflight?5000:2000000;shardSize=preflight?5000:50000;auditStride=preflight?5:200;
                if(Directory.Exists(Root+"/shards"))throw new InvalidOperationException("Refuse to overwrite existing compact output");
                Directory.CreateDirectory(Root+"/shards");Directory.CreateDirectory(Root+"/audit");Directory.CreateDirectory(Root+"/checksums");
                rng=UnityEngine.Random.state;save=PlayerPrefs.GetString("pf_tank_v1","");started=DateTime.UtcNow.ToString("O");sources=SourceHashes();
                audit=new StreamWriter(Root+"/audit/samples.jsonl",false,new UTF8Encoding(false));audit.NewLine="\n";
                auditIndex=new StreamWriter(Root+"/audit/indices.tsv",false,new UTF8Encoding(false));auditIndex.NewLine="\n";auditIndex.WriteLine("row\tcandidate\tfingerprint\tsplit");Fill();
            }
            void Fill()
            {
                while(pending.Count<Workers)
                {
                    int remaining=phase==0?target-accepted-(nextCandidate-processed):regenIds.Length-regenScheduled;
                    if(remaining<=0)break;int count=Math.Min(Chunk,remaining);int start=phase==0?nextCandidate:regenScheduled;bool regen=phase==1;
                    if(regen)regenScheduled+=count;else nextCandidate+=count;
                    pending.Enqueue(Task.Run(()=>{var results=new CompactRecord[count];for(int i=0;i<count;i++){cancel.Token.ThrowIfCancellationRequested();results[i]=CompactEncoding.Build(regen?(int)regenIds[start+i]:start+i);}return results;},cancel.Token));
                }
            }
            internal bool Step()
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Generation interrupted by Play request");
                var slice=Stopwatch.StartNew();while(pending.Count>0&&pending.Peek().IsCompleted&&slice.ElapsedMilliseconds<120)
                {
                    var batch=pending.Dequeue().GetAwaiter().GetResult();foreach(var r in batch)if(phase==0)Accept(r);else Regenerate(r);
                    Fill();
                }
                peakManaged=Math.Max(peakManaged,GC.GetTotalMemory(false));
                if(accepted==target&&phase==0){if(pending.Count!=0)throw new Exception("Unexpected speculative candidate overflow");BeginRegeneration();}
                if(phase==1&&regenProcessed==regenIds.Length){Finish();phase=2;return true;}
                return false;
            }
            void Accept(CompactRecord r)
            {
                if(r.candidate!=processed)throw new Exception("Unstable candidate ordering");processed++;analysis.candidates++;
                if(processed>target*3)throw new Exception("Candidate budget exhausted");
                if(r.rejection!=null){analysis.Reject(r.rejection);return;}analysis.validCandidates++;
                if(!unique.Add(new FingerprintKey(r.fingerprint))){analysis.duplicates++;return;}
                if(writer==null)writer=new CompactTrainingShard(Root+"/shards/shard-"+(accepted/shardSize).ToString("D4"),accepted/shardSize,shardSize);
                writer.Write(r);analysis.Add(r.sample,r.features);Observe(r);
                if(accepted%auditStride==0){audit.WriteLine(TrainingContractV11.Serialize(r.sample));auditIndex.WriteLine(accepted+"\t"+r.candidate+"\t"+CompactEncoding.Hex(r.fingerprint)+"\t"+r.split);auditCount++;}
                accepted++;if(accepted%shardSize==0){shards.Add(writer.Finish());compactBytes+=writer.TotalBytes;writeSeconds+=writer.WriteSeconds;writer.Dispose();writer=null;}
            }
            void Observe(CompactRecord r)
            {
                var p=r.sample.acceptedTeacherProposal;var o=r.sample.input.observation;int a=(int)p.action;splitCounts[r.split]++;splitActions[r.split][a]++;splitQuality[r.split][(int)r.sample.analysis.teacherQuality]++;
                if(p.target==TrainingTarget.None)return;targeted++;if(p.targetIndex>=0)targetSlots[a][p.targetIndex]++;
                if(p.target==TrainingTarget.NearbyFish){for(int i=0;i<3;i++)if(o.nearbyFish[i].mask==1&&o.nearbyFish[i].available==1)availableSlots[a][i]++;}
                else if(p.target==TrainingTarget.Object||p.target==TrainingTarget.Location){for(int i=0;i<12;i++){var x=o.objects[i];if(x.mask==1&&x.interactable==1&&(p.target==TrainingTarget.Location?x.category==3:x.category!=3&&x.category!=6&&x.category!=7))availableSlots[a][i]++;}}
                else {availableSlots[a][0]++;if(p.target==TrainingTarget.Player){if(o.player.calm!=1||o.player.recentlyStartled!=0||o.player.position.mask!=1)throw new Exception("Invalid accepted player target");validPlayer++;}}
            }
            void BeginRegeneration()
            {
                generationSeconds=elapsed.Elapsed.TotalSeconds;audit.Dispose();audit=null;auditIndex.Dispose();auditIndex=null;
                analysis.unique=unique.Count;analysis.Finish();WriteJson(Root+"/analysis.json",new{Pilot=analysis,SplitCounts=splitCounts,SplitActions=splitActions,SplitQuality=splitQuality,TargetSlotCounts=targetSlots,AvailableTargetSlotsOnChosenAction=availableSlots,Targeted=targeted,ValidPlayerTargets=validPlayer});
                WriteJson(Root+"/checksums/shards.json",shards);unique.Clear();
                regenShards=preflight?new[]{0}:new[]{0,7,19,39};var ids=new List<long>();foreach(int i in regenShards)ids.AddRange(ReadCandidateIds(Root+"/shards/shard-"+i.ToString("D4")+"/candidate_ids.npy",shardSize));regenIds=ids.ToArray();phase=1;Fill();
            }
            void Regenerate(CompactRecord r)
            {
                if(r.rejection!=null)throw new Exception("Regenerated accepted input rejected: "+r.rejection);
                if(r.candidate!=regenIds[regenProcessed])throw new Exception("Regeneration order");
                if(writer==null){int index=regenShards[regenProcessed/shardSize];writer=new CompactTrainingShard(Root+"/shards/shard-"+index.ToString("D4"),index,shardSize,true);}
                writer.Write(r);regenProcessed++;if(regenProcessed%shardSize==0){writer.Finish();writer.Dispose();writer=null;}
            }
            void Finish()
            {
                regenerationSeconds=elapsed.Elapsed.TotalSeconds-generationSeconds;VerifyFrozen();var after=SourceHashes();
                if(sources.Count!=after.Count||sources.Any(x=>!after.ContainsKey(x.Key)||after[x.Key]!=x.Value))throw new Exception("Exporter sources changed during generation");
                if(save!=PlayerPrefs.GetString("pf_tank_v1","")||!rng.Equals(UnityEngine.Random.state))throw new Exception("Player save or gameplay RNG changed");
                using(var p=Process.GetCurrentProcess())peakWorkingSet=p.PeakWorkingSet64;
                if(analysis.accepted!=target||analysis.unique!=target||auditCount!=(preflight?1000:10000)||splitActions.Any(x=>x.Any(n=>n==0)))throw new Exception("Incomplete sample/action/split coverage");
                WriteJson(Root+"/metadata.json",new{Status="UnityPassed_PythonPending",TeacherVersion=TrainingContractV11.Teacher,ContractVersion=TrainingContractV11.Dataset,GeneratorVersion=TrainingContractV11.Generator,EncoderVersion=TrainingContractV11.Encoder,Format=CompactEncoding.Format,Seed=FishPilotStates.Seed,SampleCount=target,UniqueCount=analysis.unique,CandidateCount=processed,ValidCandidates=analysis.validCandidates,RejectedCandidates=analysis.rejected,Duplicates=analysis.duplicates,FeatureCount=398,ShardCount=target/shardSize,SamplesPerShard=shardSize,SplitRule=CompactEncoding.SplitRule,ActionMapping=CanonicalFeatureEncoder.Actions,TargetMapping=Enum.GetNames(typeof(TrainingTarget)),QualityMapping=Enum.GetNames(typeof(TrainingQuality)),SplitMapping=new[]{"Train","Validation","Test"},AnalysisColumns=new[]{"winnerUtility","runnerUpUtility","utilityMargin","urgency","confidence"},AuditCount=auditCount,AuditStride=auditStride,StartedAt=started,GenerationSeconds=generationSeconds,SamplesPerSecond=target/generationSeconds,RegenerationSeconds=regenerationSeconds,RegeneratedShards=regenShards,RegeneratedSamples=regenProcessed,RegenerationByteComparisonPassed=true,CompactShardBytes=compactBytes,BytesPerSample=compactBytes/(double)target,ShardWriteSeconds=writeSeconds,ShardWriteMBPerSecond=compactBytes/1e6/writeSeconds,PeakApproxManagedBytes=peakManaged,PeakProcessWorkingSetBytes=peakWorkingSet,Workers,Scheduling="Candidate order preserved; bounded 256-record detached batches; no scene access",SaveUnchanged=true,GameplayRngUnchanged=true,Frozen9BHashesUnchanged=true,ExporterHashesBefore=sources,ExporterHashesAfter=after});
                File.WriteAllText(Root+"/unity-verification.txt","PASS: "+target+" unique accepted inputs individually validated/replayed by frozen 1.1; "+regenProcessed+" selected-shard records regenerated and all binary files byte-compared; frozen hashes/save/RNG unchanged.\n");
            }
            public void Dispose(){cancel.Cancel();try{Task.WaitAll(pending.ToArray());}catch(AggregateException){}pending.Clear();writer?.Dispose();audit?.Dispose();auditIndex?.Dispose();cancel.Dispose();}
        }
        internal static long[] ReadCandidateIds(string path,int count)
        {
            using(var r=new BinaryReader(File.OpenRead(path))){var magic=r.ReadBytes(8);if(magic[0]!=0x93||magic[6]!=1)throw new Exception("NPY header");int length=r.ReadUInt16();r.ReadBytes(length);var result=new long[count];for(int i=0;i<count;i++)result[i]=r.ReadInt64();if(r.BaseStream.Position!=r.BaseStream.Length)throw new Exception("NPY size");return result;}
        }
    }
}
