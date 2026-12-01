using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Finpals.Training;
using Finpals.TrainingV11;

namespace Finpals.FullDatasetV11
{
    internal sealed class CompactRecord
    {
        internal int candidate;internal FishTrainingSample sample;internal TrainingFeatures features;
        internal byte[] featureBytes,fingerprint;internal byte split;internal string rejection;
    }
    internal struct FingerprintKey:IEquatable<FingerprintKey>
    {
        readonly ulong a,b,c,d;
        internal FingerprintKey(byte[] x){a=BitConverter.ToUInt64(x,0);b=BitConverter.ToUInt64(x,8);c=BitConverter.ToUInt64(x,16);d=BitConverter.ToUInt64(x,24);}
        public bool Equals(FingerprintKey x)=>a==x.a&&b==x.b&&c==x.c&&d==x.d;
        public override bool Equals(object o)=>o is FingerprintKey && Equals((FingerprintKey)o);
        public override int GetHashCode()=>unchecked((int)(a^(a>>32)^b^(b>>32)^c^(c>>32)^d^(d>>32)));
    }
    internal static class CompactEncoding
    {
        internal const string Format="FINPALS-NPY-Shards-1.0";
        internal const string SplitRule="u64_big_endian(first 8 SHA256 bytes) modulo 10000: [0,9000)=Train(0), [9000,9500)=Validation(1), [9500,10000)=Test(2)";
        internal static byte Split(byte[] sha){ulong value=0;for(int i=0;i<8;i++)value=(value<<8)|sha[i];ulong bucket=value%10000;return (byte)(bucket<9000?0:bucket<9500?1:2);}
        internal static string Hex(byte[] bytes)=>BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        internal static byte[] Floats(float[] values){var b=new byte[values.Length*4];Buffer.BlockCopy(values,0,b,0,b.Length);if(!BitConverter.IsLittleEndian)for(int i=0;i<b.Length;i+=4)Array.Reverse(b,i,4);return b;}
        internal static byte[] Fingerprint(byte[] features)
        {
            if(features.Length!=1592)throw new FormatException("Expected 398 binary32 values");
            using(var m=new MemoryStream())using(var w=new BinaryWriter(m,Encoding.UTF8,true))using(var sha=SHA256.Create())
            {w.Write(Encoding.UTF8.GetBytes(TrainingContractV11.Encoder+"\n"));w.Write(398);w.Write(features);w.Flush();return sha.ComputeHash(m.ToArray());}
        }
        internal static CompactRecord Build(int candidate)
        {
            var result=new CompactRecord {candidate=candidate};
            try{
                var raw=Finpals.Pilot.FishPilotStates.Build(candidate);var s=TrainingContractV11.NewFromInputs(raw.input,raw.metadata);
                TrainingContractV11.CheckInput(s);FishTrainingTeacherBridge.Replay(s,out s.acceptedTeacherProposal,out s.analysis);
                // The frozen public encoder performs full 1.1 validation and an
                // independent teacher replay before returning this exact vector.
                var features=CanonicalFeatureEncoder.Encode(s);var bytes=Floats(features.Values);var fingerprint=Fingerprint(bytes);
                result.sample=s;result.features=features;result.featureBytes=bytes;result.fingerprint=fingerprint;result.split=Split(fingerprint);
            }catch(FormatException e){result.rejection=e.Message;}
            return result;
        }
    }
    // NPY v1.0, C order, fixed little-endian numeric dtypes. No NumPy dependency in Unity.
    internal sealed class NpySink:IDisposable
    {
        internal readonly string name,dtype;internal readonly int rows,width;internal long bytes;
        readonly Stream stream;readonly SHA256 sha=SHA256.Create();readonly bool compare;
        readonly byte[] compareBuffer=new byte[65536];internal string hash;
        internal NpySink(string path,string dtype,int rows,int width,bool compare)
        {
            name=Path.GetFileName(path);this.dtype=dtype;this.rows=rows;this.width=width;this.compare=compare;
            stream=new BufferedStream(new FileStream(path,compare?FileMode.Open:FileMode.CreateNew,compare?FileAccess.Read:FileAccess.Write,FileShare.Read),1048576);
            string shape=width==1?"("+rows+",)":"("+rows+", "+width+")";
            string header="{'descr': '"+dtype+"', 'fortran_order': False, 'shape': "+shape+", }";
            int padding=(64-((10+header.Length+1)%64))%64;var text=Encoding.ASCII.GetBytes(header+new string(' ',padding)+"\n");
            Write(new byte[]{0x93,78,85,77,80,89,1,0,(byte)(text.Length&255),(byte)(text.Length>>8)});Write(text);
        }
        internal void Write(byte[] data)
        {
            if(compare){int offset=0;while(offset<data.Length){int n=Math.Min(compareBuffer.Length,data.Length-offset),read=0;while(read<n){int got=stream.Read(compareBuffer,read,n-read);if(got==0)throw new Exception("Regeneration truncated "+name);read+=got;}for(int j=0;j<n;j++)if(compareBuffer[j]!=data[offset+j])throw new Exception("Regeneration byte mismatch "+name+" at "+(bytes+offset+j));offset+=n;}}
            else stream.Write(data,0,data.Length);
            sha.TransformBlock(data,0,data.Length,null,0);bytes+=data.Length;
        }
        internal void Finish(){if(hash!=null)return;if(compare&&stream.ReadByte()!=-1)throw new Exception("Regeneration trailing bytes "+name);stream.Flush();sha.TransformFinalBlock(Array.Empty<byte>(),0,0);hash=CompactEncoding.Hex(sha.Hash);}
        public void Dispose(){stream.Dispose();sha.Dispose();}
    }
    internal sealed class CompactTrainingShard:IDisposable
    {
        readonly string directory;readonly int index,count;readonly bool compare;readonly List<NpySink> files=new List<NpySink>();
        int written;internal double WriteSeconds;internal long TotalBytes;
        internal CompactTrainingShard(string directory,int index,int count,bool compare=false)
        {
            this.directory=directory;this.index=index;this.count=count;this.compare=compare;if(!compare)Directory.CreateDirectory(directory);
            Add("features.npy","<f4",398);Add("actions.npy","|u1",1);Add("targets.npy","<i2",2);Add("quality.npy","|u1",1);
            Add("analysis.npy","<f4",5);Add("eligible.npy","|u1",1);Add("splits.npy","|u1",1);Add("fingerprints.npy","|u1",32);
            Add("candidate_ids.npy","<i8",1);Add("target_positions.npy","<f4",2);Add("target_position_masks.npy","|u1",1);
        }
        void Add(string name,string dtype,int width)=>files.Add(new NpySink(Path.Combine(directory,name),dtype,count,width,compare));
        internal void Write(CompactRecord r)
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();var p=r.sample.acceptedTeacherProposal;var a=r.sample.analysis;
            if(written>=count)throw new Exception("Shard overflow");
            files[0].Write(r.featureBytes);files[1].Write(new[]{(byte)p.action});
            using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){w.Write((short)p.target);w.Write((short)p.targetIndex);files[2].Write(m.ToArray());}
            files[3].Write(new[]{(byte)a.teacherQuality});files[4].Write(CompactEncoding.Floats(new[]{a.winnerUtility,a.runnerUpUtility,a.utilityMargin,p.urgency,p.confidence}));
            files[5].Write(new[]{(byte)a.eligibleActionCount});files[6].Write(new[]{r.split});files[7].Write(r.fingerprint);
            using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){w.Write((long)r.candidate);files[8].Write(m.ToArray());}
            files[9].Write(CompactEncoding.Floats(new[]{p.x,p.y}));files[10].Write(new[]{(byte)p.positionMask});written++;
            WriteSeconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-start)/(double)System.Diagnostics.Stopwatch.Frequency;
        }
        internal object Finish()
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();if(written!=count)throw new Exception("Incomplete shard");foreach(var f in files)f.Finish();
            var summary=new {Format=CompactEncoding.Format,TeacherVersion=TrainingContractV11.Teacher,ContractVersion=TrainingContractV11.Dataset,GeneratorVersion=TrainingContractV11.Generator,EncoderVersion=TrainingContractV11.Encoder,Seed=Finpals.Pilot.FishPilotStates.Seed,ShardIndex=index,SampleCount=count,FeatureCount=398,Files=files.Select(f=>new{Filename=f.name,DType=f.dtype,Shape=f.width==1?new[]{count}:new[]{count,f.width},SampleCount=count,ByteSize=f.bytes,SHA256=f.hash}).ToArray()};
            string json=JsonConvert.SerializeObject(summary,Formatting.Indented)+"\n";string path=Path.Combine(directory,"metadata.json");
            if(compare){if(File.ReadAllText(path)!=json)throw new Exception("Regeneration metadata mismatch");}else File.WriteAllText(path,json,new UTF8Encoding(false));
            TotalBytes=files.Sum(f=>f.bytes)+Encoding.UTF8.GetByteCount(json);WriteSeconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-start)/(double)System.Diagnostics.Stopwatch.Frequency;return summary;
        }
        public void Dispose(){foreach(var f in files)f.Dispose();}
    }
}
