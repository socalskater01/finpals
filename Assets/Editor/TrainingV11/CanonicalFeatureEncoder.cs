using System;
using Finpals.Training;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Finpals.TrainingV11
{
    public static class CanonicalFeatureEncoder
    {
        public static readonly IReadOnlyList<string> Species=Array.AsReadOnly(new[]{"Unknown","goldfish","clownfish","angelfish","betta","seahorse","discus","pufferfish","pygmy","lionfish","seadragon","gildfin"});
        public static readonly IReadOnlyList<string> Actions=Array.AsReadOnly(new[]{"Abstain","Explore","Rest","SeekFood","Flee","ApproachPlayer","Socialize","InspectLocation","InspectObject"});
        public static readonly IReadOnlyList<string> Capabilities=Array.AsReadOnly(new[]{"Explore","Rest","SeekFood","Flee","ApproachPlayer","Socialize","InspectLocation","InspectObject","Hide","Play","FollowFish","AvoidFish","UseSpeciesAbility","Speak","Inflate","AnchorToPlant","HideInAnemone","Camouflage","Burrow","CleanOtherFish"});
        public static TrainingFeatures Encode(FishTrainingSample s) { TrainingContractV11.RequireValid(s); return EncodeInput(s.input); }
        internal static TrainingFeatures EncodeInput(TrainingInput input)
        {
            var n=new List<string>();var v=new List<float>();
            Action<string,double> add=(name,value)=>{n.Add(name);v.Add(CanonicalNumbers.Emit(value,name.EndsWith(".x",StringComparison.Ordinal)||name.EndsWith(".y",StringComparison.Ordinal)));};
            Action<string,int,int,int> cat=(name,value,count,mask)=>{for(int i=0;i<count;i++)add(name+"."+i,mask==1&&i==value?1:0);};
            Action<string,TrainingMetric,Func<float,double>> metric=(name,m,norm)=>{add(name+".mask",m.mask);add(name+".value",m.mask==1?norm(m.value):0);};
            Action<string,TrainingPoint> point=(name,p)=>{add(name+".mask",p.mask);add(name+".x",p.mask==1?CanonicalNumbers.Coordinate(p.x):0);add(name+".y",p.mask==1?CanonicalNumbers.Coordinate(p.y):0);add(name+".distance",p.mask==1?Distance(p.distance):0);};
            Action<string,TrainingRelationship> relation=(name,r)=>{add(name+".mask",r.mask);add(name+".familiarity",CanonicalNumbers.Stat(r.familiarity));add(name+".affinity",CanonicalNumbers.Stat(r.affinity));add(name+".rivalry",CanonicalNumbers.Stat(r.rivalry));add(name+".parent",(r.kindBits&1)!=0?1:0);add(name+".breedingPartner",(r.kindBits&2)!=0?1:0);};
            var o=input.observation;var c=input.brainContext;var locks=input.restrictions;
            string[] stats={"hunger","energy","stress","curiosity","bold","social","trust"};for(int i=0;i<7;i++)add(stats[i],CanonicalNumbers.Stat(o.stats[i]));
            cat("species",o.species,12,1);cat("lifeStage",o.lifeStage,4,1);cat("zone",o.zone,5,1);cat("dayPhase",o.dayPhase,3,1);cat("lastAction",o.lastAction,6,1);
            add("position.x",CanonicalNumbers.Coordinate(o.position[0]));add("position.y",CanonicalNumbers.Coordinate(o.position[1]));
            string[] flags={"scattering","courting","onPath","sleepy","resting","feeding"};for(int i=0;i<6;i++)add(flags[i],o.flags[i]);
            point("food",o.food);add("player.present",o.player.present);add("player.interacting",o.player.interacting);add("player.calm",o.player.calm);add("player.recentlyStartled",o.player.recentlyStartled);point("player.position",o.player.position);
            metric("reefDistance",o.reefDistance,Distance);metric("bubbleDistance",o.bubbleDistance,Distance);metric("wallDistance",o.wallDistance,Distance);
            add("conditions.mask",o.conditions.mask);add("conditions.population",CanonicalNumbers.Population(o.conditions.population));metric("conditions.algae",o.conditions.algae,x=>x);metric("conditions.plantHeight",o.conditions.plantHeight,Distance);metric("conditions.neglect",o.conditions.neglect,x=>x);
            add("hungerToEat",CanonicalNumbers.Stat(c.hungerToEat));add("energyToRest",CanonicalNumbers.Stat(c.energyToRest));add("energyToWake",CanonicalNumbers.Stat(c.energyToWake));
            cat("lock",locks.actionLock,8,1);cat("owner",locks.owner,7,1);add("interruptible",locks.interruptible);cat("continuingAction",(int)locks.continuingAction,9,1);
            for(int i=0;i<20;i++)add("capability."+Capabilities[i],(input.capabilityBits&(1<<i))!=0?1:0);
            relation("context.nearestRelationship",c.nearestRelationship);
            for(int i=0;i<3;i++){var f=o.nearbyFish[i];string key="fish["+i+"]";add(key+".mask",f.mask);cat(key+".species",f.species,12,f.mask);cat(key+".lifeStage",f.lifeStage,4,f.mask);add(key+".available",f.available);add(key+".distance",Distance(f.distance));relation(key+".relationship",f.relationship);}
            for(int i=0;i<12;i++){var obj=o.objects[i];string key="object["+i+"]";add(key+".mask",obj.mask);cat(key+".category",obj.category,8,obj.mask);add(key+".interactable",obj.interactable);add(key+".x",CanonicalNumbers.Coordinate(obj.x));add(key+".y",CanonicalNumbers.Coordinate(obj.y));add(key+".distance",Distance(obj.distance));}
            for(int i=0;i<3;i++){var m=c.memories[i];string key="memory["+i+"]";add(key+".mask",m.mask);cat(key+".type",m.type,6,m.mask);cat(key+".valence",m.valence,3,m.mask);cat(key+".category",m.category,2,m.mask);add(key+".importance",CanonicalNumbers.Divide((double)m.importance,10.0));add(key+".age",CanonicalNumbers.Age(m.ageMs));}
            return new TrainingFeatures(n,v);
        }
        static double Distance(float d)=>CanonicalNumbers.Distance(d);
        public static string Fingerprint(FishTrainingSample s)
        {
            var f=Encode(s);using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream,Encoding.UTF8,true))
            {
                w.Write(Encoding.UTF8.GetBytes(TrainingContractV11.Encoder+"\n"));w.Write(f.Values.Length);
                foreach(float x in f.Values)w.Write(x==0?0f:x);w.Flush();
                using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","").ToLowerInvariant();
            }
        }
    }
}
