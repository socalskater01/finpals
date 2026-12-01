using System;
using System.Linq;
using System.Collections.Generic;
using Finpals.Training;

namespace Finpals.Pilot
{
    // Detached, input-first stratification. No teacher calls or label feedback here.
    internal static class FishPilotStates
    {
        internal const string Version="FINPALS-DatasetGenerator-1.0";
        internal const uint Seed=9102026;
        internal static readonly string[] Strata={"broad-0","broad-1","broad-2","broad-3","broad-4","broad-5","urgent-food","critical-energy","active-flee","social-opportunity-0","social-opportunity-1","player-opportunity-0","player-opportunity-1","object-opportunity-0","object-opportunity-1","landmark-opportunity-0","landmark-opportunity-1","courtship","traversal","protected-action"};
        // Explicit xorshift32; independent stream per candidate, no System/Unity RNG.
        internal sealed class Rng
        {
            uint state;
            internal Rng(uint seed,int index){state=unchecked(seed^((uint)index+1)*0x9e3779b9u);if(state==0)state=0x6d2b79f5u;}
            internal uint Next(){uint x=state;x^=x<<13;x^=x>>17;x^=x<<5;return state=x;}
            internal int Int(int n)=>(int)(Next()%(uint)n);
            internal float Range(float low,float high)=>low+(high-low)*((Next()>>8)*(1f/16777216f));
            internal bool Coin()=>Int(2)==0;
            internal float Band(int band)=>band==0?Range(0,3):band==1?Range(3,7):Range(7,10);
        }
        internal static FishTrainingSample Build(int index,uint seed=Seed)
        {
            var random=new Rng(seed,index);int stratum=index%20;var s=new FishTrainingSample();var o=s.input.observation;
            s.metadata=new TrainingMetadata {sampleId="pilot-"+index.ToString("D6"),requestId="00000000-0000-0000-0000-"+(index+1).ToString("D12"),source="detached-stratified-synthetic",scenario=Strata[stratum],notes="Input-first opportunity stratum; no action quotas or label-based selection.",observedAtUnixMs=1767225600000L+index*1000L,acceptedAtUnixMs=1767225600000L+index*1000L,sequence=index};
            o.fishId="synthetic-subject";o.species=1+random.Int(11);o.lifeStage=random.Int(4);o.dayPhase=random.Coin()?1:2;
            o.position=new[]{random.Range(-7,7),random.Range(-3,3)};
            o.zone=o.position[1]<0?(o.position[0]<0?1:2):(o.position[0]<0?3:4);
            for(int j=0;j<7;j++)o.stats[j]=random.Band(random.Int(3));
            o.lastAction=1;int previous=random.Int(6);if(previous==0)o.lastAction=0; // Unknown previous action is legitimate.
            if(previous==1){o.flags[3]=1;o.flags[4]=1;o.lastAction=3;} // Existing resting state, before any teacher evaluation.
            bool food=random.Coin();int playerMode=random.Int(5),fishCount=random.Int(4),objectCount=random.Int(13);
            // Standard profile, all eight experimental actions, or restricted subsets.
            int capMode=random.Int(5);s.input.capabilityBits=capMode==0?15:capMode<=2?255:random.Int(256);
            if(stratum==6){o.stats[0]=random.Range(9.7f,10);o.stats[1]=random.Range(4,10);o.stats[2]=random.Range(0,3);food=true;s.input.capabilityBits=255;}
            if(stratum==7){o.stats[1]=random.Range(0,0.7f);o.stats[0]=random.Range(0,3);o.stats[2]=random.Range(0,3);s.input.capabilityBits=255;}
            if(stratum>=9&&stratum<=16)
            {
                o.stats[0]=random.Range(0,2);o.stats[1]=random.Range(8.5f,10);o.stats[2]=random.Range(0,1.5f);
                o.flags=new int[6];o.lastAction=1;s.input.capabilityBits=255;
            }
            if(stratum==9||stratum==10){o.stats[5]=random.Range(8,10);fishCount=1+random.Int(3);o.stats[3]=random.Range(0,5);playerMode=random.Int(2);}
            if(stratum==11||stratum==12){o.stats[6]=random.Range(8,10);o.stats[5]=random.Range(6,10);o.stats[3]=random.Range(0,4);playerMode=2;}
            if(stratum>=13&&stratum<=16){o.stats[3]=random.Range(8,10);o.stats[4]=random.Range(4,10);playerMode=random.Int(2);fishCount=random.Int(2);objectCount=1+random.Int(12);}
            if(food)o.food=Point(random,o,random.Range(0.05f,12));
            if(previous==2&&food&&stratum<8){o.flags=new int[6];o.flags[5]=1;o.lastAction=2;}
            o.player.present=playerMode==0?0:1;
            if(playerMode>=2){o.player.interacting=1;o.player.calm=playerMode==2?1:0;o.player.recentlyStartled=playerMode==4?1:0;o.player.position=Point(random,o,random.Range(0.05f,12));}
            if(playerMode<2&&random.Int(5)==0)o.player.recentlyStartled=1;
            var neighbors=new List<TrainingNearbyFish>();
            for(int j=0;j<fishCount;j++)
            {
                var f=new TrainingNearbyFish {mask=1,fishId="neighbor-"+j,species=1+random.Int(11),lifeStage=random.Int(4),available=random.Int(4)==0?0:1,distance=random.Range(0.1f,12)};
                if(random.Int(4)!=0)f.relationship=new TrainingRelationship {mask=1,otherFishId=f.fishId,familiarity=random.Range(0,10),affinity=random.Range(0,10),rivalry=random.Range(0,10),kindBits=random.Int(4)};
                if((stratum==9||stratum==10)&&j==fishCount-1){f.available=1;f.relationship=new TrainingRelationship {mask=1,otherFishId=f.fishId,familiarity=random.Range(7,10),affinity=random.Range(7,10),rivalry=random.Range(0,1),kindBits=2};}
                neighbors.Add(f);
            }
            var sorted=neighbors.OrderBy(x=>x.distance).ThenBy(x=>x.fishId,StringComparer.Ordinal).ToArray();for(int j=0;j<sorted.Length;j++)o.nearbyFish[j]=sorted[j];
            if(sorted.Length>0)s.input.brainContext.nearestRelationship=Copy(sorted[0].relationship);
            var objects=new List<TrainingObject>();
            for(int j=0;j<objectCount;j++)
            {
                int category=random.Int(8);bool opportunity=stratum>=13&&stratum<=16;
                if(opportunity)category=stratum<15?(category==3?5:category):3;
                var p=Point(random,o,random.Range(0.15f,15));var obj=new TrainingObject {mask=1,objectId="object-"+j.ToString("D2"),category=category,interactable=category==7?0:random.Int(4)==0?0:1,x=p.x,y=p.y,distance=p.distance};
                if(opportunity&&j==objectCount-1){p=Point(random,o,random.Range(0.1f,1.5f));obj.category=stratum<15?1:3;obj.interactable=1;obj.x=p.x;obj.y=p.y;obj.distance=p.distance;}
                objects.Add(obj);
            }
            var ordered=objects.OrderBy(x=>x.distance).ThenBy(x=>x.objectId,StringComparer.Ordinal).ToArray();for(int j=0;j<ordered.Length;j++)o.objects[j]=ordered[j];
            var reef=ordered.FirstOrDefault(x=>x.category==3);if(reef!=null)o.reefDistance=new TrainingMetric {mask=1,value=reef.distance};
            var bubbles=ordered.FirstOrDefault(x=>x.category==4);if(bubbles!=null)o.bubbleDistance=new TrainingMetric {mask=1,value=bubbles.distance};
            o.wallDistance=new TrainingMetric {mask=1,value=Math.Min(8-Math.Abs(o.position[0]),4-Math.Abs(o.position[1]))};
            o.conditions=new TrainingConditions {mask=1,population=fishCount+1+random.Int(12),algae=new TrainingMetric {mask=1,value=random.Range(0,1)},plantHeight=new TrainingMetric {mask=1,value=random.Range(0,7)},neglect=new TrainingMetric {mask=1,value=random.Coin()?0:1}};
            if(random.Int(8)==0)o.conditions=new TrainingConditions();
            MakeMemories(s,random);
            // Locks refer to controller ownership, never the teacher's eventual output.
            if(stratum==8){o.flags=new int[6];o.flags[0]=1;o.lastAction=4;s.input.capabilityBits|=8;s.input.restrictions=new TrainingRestrictions {actionLock=1,owner=1,interruptible=0,continuingAction=TrainingAction.Flee};}
            else if(stratum==17){o.flags=new int[6];o.flags[1]=1;o.lastAction=5;s.input.restrictions=new TrainingRestrictions {actionLock=2,owner=2,interruptible=0};}
            else if(stratum==18){o.flags=new int[6];o.flags[2]=1;o.lastAction=1;s.input.restrictions=new TrainingRestrictions {actionLock=3,owner=3,interruptible=0};}
            else if(stratum==19)
            {
                o.flags=new int[6];o.lastAction=1;int mode=random.Int(4);
                if(mode==0){s.input.restrictions=new TrainingRestrictions {actionLock=4,owner=4,interruptible=0,continuingAction=TrainingAction.SeekFood};o.flags[5]=1;o.lastAction=2;s.input.capabilityBits|=4;if(o.food.mask==0)o.food=Point(random,o,random.Range(0.1f,12));}
                else if(mode==1){s.input.restrictions=new TrainingRestrictions {actionLock=5,owner=3,interruptible=0};o.flags[2]=1;}
                else if(mode==2)s.input.restrictions=new TrainingRestrictions {actionLock=6,owner=5,interruptible=0};
                else {s.input.restrictions=new TrainingRestrictions {actionLock=7,owner=6,interruptible=0};o.lastAction=0;}
            }
            else s.input.restrictions=new TrainingRestrictions {owner=o.flags[5]==1?4:0,interruptible=1};
            return s;
        }
        static TrainingRelationship Copy(TrainingRelationship r)=>new TrainingRelationship {mask=r.mask,otherFishId=r.otherFishId,familiarity=r.familiarity,affinity=r.affinity,rivalry=r.rivalry,kindBits=r.kindBits};
        static TrainingPoint Point(Rng random,TrainingObservation o,float distance)
        {
            // Rational direction avoids platform transcendental dependencies.
            float dx=random.Range(-1,1),dy=random.Range(-1,1);float magnitude=(float)Math.Sqrt(dx*dx+dy*dy);if(magnitude<0.001f){dx=1;dy=0;magnitude=1;}
            float x=Math.Max(-7.8f,Math.Min(7.8f,o.position[0]+dx/magnitude*distance)),y=Math.Max(-3.8f,Math.Min(3.8f,o.position[1]+dy/magnitude*distance));
            float actual=(float)Math.Sqrt((double)(x-o.position[0])*(x-o.position[0])+(double)(y-o.position[1])*(y-o.position[1]));
            return new TrainingPoint {mask=1,x=x,y=y,distance=actual};
        }
        static void MakeMemories(FishTrainingSample s,Rng random)
        {
            int mode=random.Int(5);if(mode==0)return;int count=1+random.Int(3);var list=new List<TrainingMemory>();
            for(int j=0;j<count;j++)
            {
                int type=mode==1?(random.Coin()?0:2):mode==2?1:mode==3?(j%2==0?0:1):random.Int(6);
                long[] ages={0,1000,15000,120000,600000,3600000,86400000,2592000000};
                list.Add(new TrainingMemory {mask=1,memoryId="memory-"+j,subjectFishId=s.input.observation.fishId,type=type,valence=type==1?2:type==4?0:1,category=type==3||type==5?1:0,importance=random.Int(11),ageMs=ages[random.Int(ages.Length)]+random.Int(1000)});
            }
            var sorted=list.OrderByDescending(x=>x.importance).ThenBy(x=>x.ageMs).ThenBy(x=>x.memoryId,StringComparer.Ordinal).ToArray();for(int j=0;j<sorted.Length;j++)s.input.brainContext.memories[j]=sorted[j];
        }
    }
}
