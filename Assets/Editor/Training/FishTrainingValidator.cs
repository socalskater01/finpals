using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Finpals.Training
{
    public static class FishTrainingValidator
    {
        public static string[] Validate(FishTrainingSample s)
        {
            try { CheckInput(s);CheckLabel(s);return Array.Empty<string>(); }
            catch(FormatException e){return new[]{e.Message};}
        }
        public static void RequireValid(FishTrainingSample s){var errors=Validate(s);if(errors.Length!=0)throw new FormatException(errors[0]);}
        static void Need(bool ok,string reason){if(!ok)throw new FormatException(reason);}
        static void Range(float x,float lo,float hi,string name)=>Need(!float.IsNaN(x)&&!float.IsInfinity(x)&&x>=lo&&x<=hi,"Nonfinite/out-of-range "+name);
        static void Int(int x,int lo,int hi,string name)=>Need(x>=lo&&x<=hi,"Invalid "+name);
        static void Bit(int x,string name)=>Int(x,0,1,name);
        static void Id(string s,string name)=>Need(!string.IsNullOrWhiteSpace(s)&&s.Length<=128,"Invalid ID: "+name);
        static void ArraySize<T>(T[] a,int count,string name)=>Need(a!=null&&a.Length==count,"Wrong array length: "+name);
        static void NonNull(object o,string name)=>Need(o!=null,"Missing "+name);
        static void Empty(object o,object blank,string name)=>Need(JToken.DeepEquals(JToken.FromObject(o),JToken.FromObject(blank)),"Nonzero/malformed padding: "+name);
        static void Metric(TrainingMetric m,float max,string name)
        {NonNull(m,name);Bit(m.mask,name+" mask");Range(m.value,0,max,name);if(m.mask==0)Need(m.value==0,"Nonzero masked "+name);}
        static void Geometry(float x,float y,float d,TrainingObservation o,string name)
        {
            Range(x,-10000,10000,name+" x");Range(y,-10000,10000,name+" y");Range(d,0,30000,name+" distance");
            double dx=x-o.position[0],dy=y-o.position[1],expected=Math.Sqrt(dx*dx+dy*dy);
            Need(Math.Abs(d-expected)<=Math.Max(0.0001,expected*0.00001),"Inconsistent geometry: "+name);
        }
        static void Point(TrainingPoint p,TrainingObservation o,string name)
        {NonNull(p,name);Bit(p.mask,name+" mask");if(p.mask==0)Empty(p,new TrainingPoint(),name);else Geometry(p.x,p.y,p.distance,o,name);}
        static void Relation(TrainingRelationship r,string other,string name)
        {
            NonNull(r,name);Bit(r.mask,name+" mask");Range(r.familiarity,0,10,name);Range(r.affinity,0,10,name);Range(r.rivalry,0,10,name);Int(r.kindBits,0,3,name);
            if(r.mask==0)Empty(r,new TrainingRelationship(),name);else {Id(r.otherFishId,name);Need(r.otherFishId==other,"Relationship subject mismatch: "+name);}
        }
        static void Order(float d,string id,ref float last,ref string lastId,string name)
        {Need(d>last||(d==last&&StringComparer.Ordinal.Compare(id,lastId)>0),"Unsorted/duplicated "+name);last=d;lastId=id;}
        internal static void CheckInput(FishTrainingSample s)
        {
            NonNull(s,"sample");NonNull(s.versions,"versions");Empty(s.versions,new TrainingSchemaBinding(),"schema/teacher binding");
            NonNull(s.input,"input");NonNull(s.metadata,"metadata");var m=s.metadata;
            Id(m.sampleId,"sampleId");Id(m.requestId,"requestId");Need(Guid.TryParse(m.requestId,out var unused),"Malformed request GUID");
            Need(m.source!=null&&m.source.Length>0&&m.source.Length<=128&&m.scenario!=null&&m.scenario.Length<=128&&m.notes!=null&&m.notes.Length<=1024,"Malformed analysis metadata");
            Need(m.observedAtUnixMs>0&&m.observedAtUnixMs<=253402300799999L&&m.acceptedAtUnixMs>=m.observedAtUnixMs&&m.acceptedAtUnixMs-m.observedAtUnixMs<=4000&&m.sequence>=0,"Stale/future/invalid proposal metadata");
            var o=s.input.observation;var c=s.input.brainContext;var r=s.input.restrictions;
            NonNull(o,"observation");NonNull(c,"brainContext");NonNull(r,"restrictions");Id(o.fishId,"subject");
            Int(o.species,0,11,"species");Int(o.lifeStage,0,3,"stage");Int(o.zone,0,4,"zone");Int(o.dayPhase,0,2,"day");Int(o.lastAction,0,5,"last action");
            ArraySize(o.stats,7,"stats");ArraySize(o.position,2,"position");ArraySize(o.flags,6,"flags");
            foreach(var x in o.stats)Range(x,0,10,"stats");foreach(var x in o.position)Range(x,-10000,10000,"position");foreach(var x in o.flags)Bit(x,"state flag");
            Point(o.food,o,"food");NonNull(o.player,"player");var player=o.player;
            Bit(player.present,"player present");Bit(player.interacting,"player interacting");Bit(player.calm,"player calm");Bit(player.recentlyStartled,"player startled");Point(player.position,o,"player position");
            Need(player.interacting<=player.present&&player.calm<=player.interacting&&player.position.mask<=player.interacting,"Contradictory player state");
            Metric(o.reefDistance,30000,"reef");Metric(o.bubbleDistance,30000,"bubble");Metric(o.wallDistance,30000,"wall");
            NonNull(o.conditions,"conditions");var tank=o.conditions;Bit(tank.mask,"conditions mask");Int(tank.population,0,10000,"population");Metric(tank.algae,1,"algae");Metric(tank.plantHeight,30000,"plants");Metric(tank.neglect,1,"neglect");Need(tank.neglect.value==0||tank.neglect.value==1,"Nonbinary neglect");if(tank.mask==0)Empty(tank,new TrainingConditions(),"conditions");
            Range(c.hungerToEat,0,10,"hunger threshold");Range(c.energyToRest,0,10,"rest threshold");Range(c.energyToWake,0,10,"wake threshold");Need(c.energyToRest<=c.energyToWake,"Inverted energy thresholds");
            Int(r.actionLock,0,7,"lock");Int(r.owner,0,6,"owner");Bit(r.interruptible,"interruptible");Int((int)r.continuingAction,0,8,"continuing action");Int(s.input.capabilityBits,0,(1<<20)-1,"capabilities");
            ArraySize(o.nearbyFish,3,"nearbyFish");ArraySize(o.objects,12,"objects");ArraySize(c.memories,3,"memories");
            var ids=new HashSet<string>(StringComparer.Ordinal);bool padded=false;float last=-1;string lastId="";
            foreach(var f in o.nearbyFish)
            {
                NonNull(f,"fish slot");Bit(f.mask,"fish mask");NonNull(f.relationship,"fish relationship");
                if(f.mask==0){Empty(f,new TrainingNearbyFish(),"fish slot");padded=true;continue;}
                Need(!padded,"Fish after padding");Id(f.fishId,"nearby fish");Need(f.fishId!=o.fishId&&ids.Add(f.fishId),"Duplicate/self nearby fish ID");
                Range(f.distance,0,30000,"fish distance");Int(f.species,0,11,"nearby species");Int(f.lifeStage,0,3,"nearby stage");Bit(f.available,"available");Relation(f.relationship,f.fishId,"nearby relationship");Order(f.distance,f.fishId,ref last,ref lastId,"fish slots");
            }
            Relation(c.nearestRelationship,o.nearbyFish[0].mask==1?o.nearbyFish[0].fishId:null,"context nearest relationship");
            if(c.nearestRelationship.mask==1)Empty(c.nearestRelationship,o.nearbyFish[0].relationship,"context/nearest relationship mismatch");
            ids.Clear();padded=false;last=-1;lastId="";
            foreach(var obj in o.objects)
            {
                NonNull(obj,"object slot");Bit(obj.mask,"object mask");if(obj.mask==0){Empty(obj,new TrainingObject(),"object slot");padded=true;continue;}
                Need(!padded,"Object after padding");Id(obj.objectId,"object");Need(ids.Add(obj.objectId),"Duplicate object ID");Int(obj.category,0,7,"object category");Bit(obj.interactable,"interactable");Geometry(obj.x,obj.y,obj.distance,o,"object");Order(obj.distance,obj.objectId,ref last,ref lastId,"objects");
            }
            ids.Clear();padded=false;TrainingMemory previous=null;
            foreach(var memory in c.memories)
            {
                NonNull(memory,"memory slot");Bit(memory.mask,"memory mask");if(memory.mask==0){Empty(memory,new TrainingMemory(),"memory slot");padded=true;continue;}
                Need(!padded,"Memory after padding");Id(memory.memoryId,"memory");Need(ids.Add(memory.memoryId),"Duplicate memory ID");Need(memory.subjectFishId==o.fishId,"Other-subject memory");
                Int(memory.type,0,5,"memory type");Int(memory.valence,0,2,"memory valence");Int(memory.category,0,1,"memory category");Int(memory.importance,0,10,"memory importance");
                Need(memory.ageMs>=0&&memory.ageMs<=315360000000L&&memory.ageMs<=m.observedAtUnixMs,"Future/out-of-range memory age");
                int valence=memory.type==1?2:memory.type==4?0:1,category=memory.type==3||memory.type==5?1:0;
                Need(memory.valence==valence&&memory.category==category,"Malformed memory type/valence/category");
                if(previous!=null)Need(memory.importance<previous.importance||(memory.importance==previous.importance&&(memory.ageMs>previous.ageMs||(memory.ageMs==previous.ageMs&&StringComparer.Ordinal.Compare(memory.memoryId,previous.memoryId)>0))),"Unsorted important memories");
                previous=memory;
            }
        }
        static void CheckLabel(FishTrainingSample s)
        {
            NonNull(s.acceptedTeacherProposal,"proposal");NonNull(s.analysis,"analysis");var p=s.acceptedTeacherProposal;var a=s.analysis;var m=s.metadata;var o=s.input.observation;
            Int((int)p.action,0,8,"action");Int((int)p.target,0,5,"target type");Int(p.targetIndex,-1,11,"target index");Bit(p.positionMask,"target position mask");Range(p.x,-10000,10000,"target x");Range(p.y,-10000,10000,"target y");Range(p.urgency,0,1,"urgency");Range(p.confidence,0,1,"confidence");
            Need(p.targetId!=null&&p.targetId.Length<=128,"Malformed target ID");Need(p.subjectFishId==o.fishId&&p.requestId==m.requestId&&p.sequence==m.sequence&&p.createdAtUnixMs==m.observedAtUnixMs,"Stale/mismatched subject or request");
            Need(p.action==TrainingAction.Abstain||(s.input.capabilityBits&(1<<((int)p.action-1)))!=0,"Unavailable action capability");
            var r=s.input.restrictions;Need(p.action==TrainingAction.Abstain||r.interruptible==1||r.continuingAction==p.action,"Restriction violation");
            Range(a.winnerUtility,0,1,"winner utility");Range(a.runnerUpUtility,0,1,"runner utility");Range(a.utilityMargin,0,1,"utility margin");Int((int)a.teacherQuality,0,2,"quality");Int(a.eligibleActionCount,0,8,"eligible count");
            FishTrainingTeacherBridge.Replay(s,out var expected,out var expectedAnalysis);
            // Exact float round trips and the same frozen C# teacher are required. No label repair.
            Empty(p,expected,"proposal/target differs from frozen teacher replay");Empty(a,expectedAnalysis,"quality differs from frozen teacher replay");
        }
    }
}
