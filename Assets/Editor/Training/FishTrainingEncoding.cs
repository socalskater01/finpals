using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Finpals.Training
{
    public sealed class TrainingFeatures { public readonly string[] Names; public readonly float[] Values; public TrainingFeatures(List<string> n,List<float> v){Names=n.ToArray();Values=v.ToArray();} }
    public static class FishTrainingEncoder
    {
        public static readonly IReadOnlyList<string> Species=Array.AsReadOnly(new[]{"Unknown","goldfish","clownfish","angelfish","betta","seahorse","discus","pufferfish","pygmy","lionfish","seadragon","gildfin"});
        public static readonly IReadOnlyList<string> Actions=Array.AsReadOnly(new[]{"Abstain","Explore","Rest","SeekFood","Flee","ApproachPlayer","Socialize","InspectLocation","InspectObject"});
        public static readonly IReadOnlyList<string> Capabilities=Array.AsReadOnly(new[]{"Explore","Rest","SeekFood","Flee","ApproachPlayer","Socialize","InspectLocation","InspectObject","Hide","Play","FollowFish","AvoidFish","UseSpeciesAbility","Speak","Inflate","AnchorToPlant","HideInAnemone","Camouflage","Burrow","CleanOtherFish"});
        public static TrainingFeatures Encode(FishTrainingSample s) { FishTrainingValidator.RequireValid(s); return EncodeInput(s.input); }
        internal static TrainingFeatures EncodeInput(TrainingInput input)
        {
            var n=new List<string>();var v=new List<float>();
            Action<string,float> add=(name,value)=>{n.Add(name);v.Add(value==0?0:value);};
            Action<string,int,int,int> cat=(name,value,count,mask)=>{for(int i=0;i<count;i++)add(name+"."+i,mask==1&&i==value?1:0);};
            Action<string,TrainingMetric,Func<float,float>> metric=(name,m,norm)=>{add(name+".mask",m.mask);add(name+".value",m.mask==1?norm(m.value):0);};
            Action<string,TrainingPoint> point=(name,p)=>{add(name+".mask",p.mask);add(name+".x",p.mask==1?p.x/10000f:0);add(name+".y",p.mask==1?p.y/10000f:0);add(name+".distance",p.mask==1?Distance(p.distance):0);};
            Action<string,TrainingRelationship> relation=(name,r)=>{add(name+".mask",r.mask);add(name+".familiarity",r.familiarity/10);add(name+".affinity",r.affinity/10);add(name+".rivalry",r.rivalry/10);add(name+".parent",(r.kindBits&1)!=0?1:0);add(name+".breedingPartner",(r.kindBits&2)!=0?1:0);};
            var o=input.observation;var c=input.brainContext;var locks=input.restrictions;
            string[] stats={"hunger","energy","stress","curiosity","bold","social","trust"};for(int i=0;i<7;i++)add(stats[i],o.stats[i]/10);
            cat("species",o.species,12,1);cat("lifeStage",o.lifeStage,4,1);cat("zone",o.zone,5,1);cat("dayPhase",o.dayPhase,3,1);cat("lastAction",o.lastAction,6,1);
            add("position.x",o.position[0]/10000f);add("position.y",o.position[1]/10000f);
            string[] flags={"scattering","courting","onPath","sleepy","resting","feeding"};for(int i=0;i<6;i++)add(flags[i],o.flags[i]);
            point("food",o.food);add("player.present",o.player.present);add("player.interacting",o.player.interacting);add("player.calm",o.player.calm);add("player.recentlyStartled",o.player.recentlyStartled);point("player.position",o.player.position);
            metric("reefDistance",o.reefDistance,Distance);metric("bubbleDistance",o.bubbleDistance,Distance);metric("wallDistance",o.wallDistance,Distance);
            add("conditions.mask",o.conditions.mask);add("conditions.population",o.conditions.population/(o.conditions.population+10f));metric("conditions.algae",o.conditions.algae,x=>x);metric("conditions.plantHeight",o.conditions.plantHeight,Distance);metric("conditions.neglect",o.conditions.neglect,x=>x);
            add("hungerToEat",c.hungerToEat/10);add("energyToRest",c.energyToRest/10);add("energyToWake",c.energyToWake/10);
            cat("lock",locks.actionLock,8,1);cat("owner",locks.owner,7,1);add("interruptible",locks.interruptible);cat("continuingAction",(int)locks.continuingAction,9,1);
            for(int i=0;i<20;i++)add("capability."+Capabilities[i],(input.capabilityBits&(1<<i))!=0?1:0);
            relation("context.nearestRelationship",c.nearestRelationship);
            for(int i=0;i<3;i++){var f=o.nearbyFish[i];string key="fish["+i+"]";add(key+".mask",f.mask);cat(key+".species",f.species,12,f.mask);cat(key+".lifeStage",f.lifeStage,4,f.mask);add(key+".available",f.available);add(key+".distance",Distance(f.distance));relation(key+".relationship",f.relationship);}
            for(int i=0;i<12;i++){var obj=o.objects[i];string key="object["+i+"]";add(key+".mask",obj.mask);cat(key+".category",obj.category,8,obj.mask);add(key+".interactable",obj.interactable);add(key+".x",obj.x/10000f);add(key+".y",obj.y/10000f);add(key+".distance",Distance(obj.distance));}
            for(int i=0;i<3;i++){var m=c.memories[i];string key="memory["+i+"]";add(key+".mask",m.mask);cat(key+".type",m.type,6,m.mask);cat(key+".valence",m.valence,3,m.mask);cat(key+".category",m.category,2,m.mask);add(key+".importance",m.importance/10f);add(key+".age",(float)((m.ageMs/1000d)/(m.ageMs/1000d+120d)));}
            return new TrainingFeatures(n,v);
        }
        static float Distance(float d)=>d/(d+10f);
        public static string Fingerprint(FishTrainingSample s)
        {
            var f=Encode(s);using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream,Encoding.UTF8,true))
            {
                w.Write(Encoding.UTF8.GetBytes(TrainingVersions.Encoder+"\n"));w.Write(f.Values.Length);
                foreach(float x in f.Values)w.Write(x==0?0f:x);w.Flush();
                using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","").ToLowerInvariant();
            }
        }
    }
    public static class FishTrainingJson
    {
        static readonly JsonSerializerSettings Settings=new JsonSerializerSettings { Culture=System.Globalization.CultureInfo.InvariantCulture,MissingMemberHandling=MissingMemberHandling.Error,DateParseHandling=DateParseHandling.None,TypeNameHandling=TypeNameHandling.None,FloatParseHandling=FloatParseHandling.Double };
        public static string Serialize(FishTrainingSample s){FishTrainingValidator.RequireValid(s);return Canonical(JToken.FromObject(s,JsonSerializer.Create(Settings))).ToString(Formatting.None);}
        public static FishTrainingSample Deserialize(string json)
        {
            if(json==null||json.Length>262144)throw new FormatException("Sample JSON missing or over 256 KiB.");
            var token=JToken.Parse(json,new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
            // No JSON strings may masquerade as numeric or boolean fields.
            CheckTokenTypes(token,JToken.FromObject(new FishTrainingSample()));
            var result=token.ToObject<FishTrainingSample>(JsonSerializer.Create(Settings));FishTrainingValidator.RequireValid(result);return result;
        }
        static void CheckTokenTypes(JToken actual,JToken shape)
        {
            if(actual.Type!=shape.Type && !(shape.Type==JTokenType.Float&&actual.Type==JTokenType.Integer))throw new FormatException("Wrong JSON type at "+actual.Path);
            if(shape is JObject obj){var a=(JObject)actual;if(a.Count!=obj.Count)throw new FormatException("Missing/unknown fields at "+actual.Path);foreach(var p in obj.Properties()){if(a[p.Name]==null)throw new FormatException("Missing "+p.Name);CheckTokenTypes(a[p.Name],p.Value);}}
            else if(shape is JArray array){var a=(JArray)actual;if(a.Count!=array.Count)throw new FormatException("Wrong array length at "+actual.Path);for(int i=0;i<a.Count;i++)CheckTokenTypes(a[i],array[i]);}
        }
        static JToken Canonical(JToken t)
        {
            if(t is JObject o)return new JObject(o.Properties().OrderBy(p=>p.Name,StringComparer.Ordinal).Select(p=>new JProperty(p.Name,Canonical(p.Value))));
            if(t is JArray a)return new JArray(a.Select(Canonical));return t.DeepClone();
        }
    }
    // Future analysis hook only. No automatic collection, filtering, weights, or rebalancing.
    public sealed class TrainingDistribution
    {
        readonly long[] actions=new long[9],quality=new long[3];
        public void Observe(FishTrainingSample s){FishTrainingValidator.RequireValid(s);actions[(int)s.acceptedTeacherProposal.action]++;quality[(int)s.analysis.teacherQuality]++;}
        public long ActionCount(TrainingAction a)=>actions[(int)a];
        public long QualityCount(TrainingQuality q)=>quality[(int)q];
    }
}
