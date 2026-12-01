using System;
using System.Collections.Generic;
using System.Linq;
using Finpals.Training;

namespace Finpals.Pilot
{
    internal sealed class PilotFeatureStats
    {
        public string name;public double min=double.PositiveInfinity,max=double.NegativeInfinity,mean,m2,standardDeviation;public long zero,one,count;public bool constant,alwaysZero,alwaysOne,binary;public int outOfRange;
        public void Add(float value){count++;min=Math.Min(min,value);max=Math.Max(max,value);double delta=value-mean;mean+=delta/count;m2+=delta*(value-mean);if(value==0)zero++;if(value==1)one++;if(!float.IsFinite(value)||value < -1||value>1)outOfRange++;}
        public void Finish(){standardDeviation=Math.Sqrt(m2/count);constant=min==max;alwaysZero=zero==count;alwaysOne=one==count;binary=zero+one==count;}
    }
    internal sealed class PilotCondition
    {public long opportunities,wins;public double percent;public void Add(bool eligible,bool won){if(eligible){opportunities++;if(won)wins++;}}public void Finish(){percent=opportunities==0?0:100d*wins/opportunities;}}
    internal sealed class FishPilotAnalysis
    {
        public long accepted,unique,duplicates,validCandidates,candidates,rejected,targetedLabels,targetSlotsVerified;
        public readonly long[] actions=new long[9],quality=new long[3];
        public readonly long[][] statBands=Enumerable.Range(0,7).Select(_=>new long[3]).ToArray();
        public readonly SortedDictionary<string,long[]> strata=new SortedDictionary<string,long[]>(StringComparer.Ordinal);
        public readonly SortedDictionary<string,long> rejectionReasons=new SortedDictionary<string,long>(StringComparer.Ordinal){{"wrong target",0},{"restriction violation",0},{"invalid mask",0},{"invalid capability",0},{"malformed numeric value",0},{"teacher replay mismatch",0},{"duplicate observation IDs",0},{"other validation reason",0}};
        public readonly SortedDictionary<string,long> ambiguousPairs=new SortedDictionary<string,long>(StringComparer.Ordinal);
        public readonly SortedDictionary<string,PilotCondition> conditional=new SortedDictionary<string,PilotCondition>(StringComparer.Ordinal);
        public PilotFeatureStats[] features;
        public FishPilotAnalysis(){foreach(string key in new[]{"starving_food","critical_energy_no_urgent_food","active_flee","high_social_bonded","high_trust_valid_player","curious_near_object","curious_near_landmark"}){conditional[key]=new PilotCondition();conditional[key+"_unlocked_capable"]=new PilotCondition();}}
        public void Reject(string reason)
        {
            rejected++;string lower=reason.ToLowerInvariant();string key=lower.Contains("capabil")?"invalid capability":lower.Contains("restriction")?"restriction violation":lower.Contains("mask")||lower.Contains("padding")?"invalid mask":lower.Contains("numeric")||lower.Contains("nonfinite")||lower.Contains("range")?"malformed numeric value":lower.Contains("duplicate")?"duplicate observation IDs":lower.Contains("target")?"wrong target":lower.Contains("replay")?"teacher replay mismatch":"other validation reason";rejectionReasons[key]++;
        }
        public void Add(FishTrainingSample s,TrainingFeatures f)
        {
            accepted++;var o=s.input.observation;var p=s.acceptedTeacherProposal;int action=(int)p.action;actions[action]++;quality[(int)s.analysis.teacherQuality]++;
            if(!strata.ContainsKey(s.metadata.scenario))strata[s.metadata.scenario]=new long[9];strata[s.metadata.scenario][action]++;
            for(int j=0;j<7;j++)statBands[j][o.stats[j]<3?0:o.stats[j]<7?1:2]++;
            if(features==null)features=f.Names.Select(n=>new PilotFeatureStats {name=n}).ToArray();if(f.Values.Length!=398)throw new Exception("Feature count changed");for(int j=0;j<398;j++)features[j].Add(f.Values[j]);
            if(p.target!=TrainingTarget.None)
            {
                targetedLabels++;int i=p.targetIndex;string root=p.target==TrainingTarget.NearbyFish?"fish["+i+"].mask":p.target==TrainingTarget.Object||p.target==TrainingTarget.Location?"object["+i+"].mask":p.target==TrainingTarget.Food?"food.mask":"player.position.mask";
                int offset=Array.IndexOf(f.Names,root);if(offset<0||f.Values[offset]!=1)throw new Exception("Encoded target mask invalid: "+root);targetSlotsVerified++;
            }
            bool ordinary=s.input.restrictions.interruptible==1&&o.flags[0]+o.flags[1]+o.flags[2]==0;
            Action<string,bool,TrainingAction> condition=(key,eligible,expected)=>{conditional[key].Add(eligible,p.action==expected);bool capability=(s.input.capabilityBits&(1<<((int)expected-1)))!=0;conditional[key+"_unlocked_capable"].Add(eligible&&ordinary&&capability,p.action==expected);};
            condition("starving_food",o.stats[0]>=9.7f&&o.food.mask==1,TrainingAction.SeekFood);
            condition("critical_energy_no_urgent_food",o.stats[1]<=0.7f&&!(o.food.mask==1&&o.stats[0]>=6),TrainingAction.Rest);
            // Flee is itself an ownership lock; its capable denominator is handled separately.
            conditional["active_flee"].Add(o.flags[0]==1,p.action==TrainingAction.Flee);conditional["active_flee_unlocked_capable"].Add(o.flags[0]==1&&(s.input.capabilityBits&8)!=0,p.action==TrainingAction.Flee);
            condition("high_social_bonded",o.stats[5]>=7&&o.nearbyFish.Any(x=>x.mask==1&&x.available==1&&x.relationship.mask==1&&x.relationship.affinity>=7&&x.relationship.familiarity>=7&&x.relationship.rivalry<=3),TrainingAction.Socialize);
            condition("high_trust_valid_player",o.stats[6]>=7&&o.player.position.mask==1&&o.player.calm==1&&o.player.recentlyStartled==0,TrainingAction.ApproachPlayer);
            condition("curious_near_object",o.stats[3]>=7&&o.objects.Any(x=>x.mask==1&&x.interactable==1&&x.distance<=1.5f&&x.category!=3&&x.category!=6&&x.category!=7),TrainingAction.InspectObject);
            condition("curious_near_landmark",o.stats[3]>=7&&o.objects.Any(x=>x.mask==1&&x.interactable==1&&x.distance<=1.5f&&x.category==3),TrainingAction.InspectLocation);
            if(s.analysis.teacherQuality==TrainingQuality.Ambiguous)
            {
                string key="Abstain / no positive eligible winner";
                if(p.action!=TrainingAction.Abstain)
                {
                    // Ask the same frozen teacher for the runner-up by excluding only its
                    // winner. Scores do not depend on the capability mask; verify its score.
                    var probe=new FishTrainingSample {metadata=s.metadata,input=new TrainingInput {observation=o,brainContext=s.input.brainContext,restrictions=s.input.restrictions,capabilityBits=s.input.capabilityBits&~(1<<(action-1))}};
                    FishTrainingTeacherBridge.Replay(probe,out var runner,out var analysis);
                    if(analysis.winnerUtility!=s.analysis.runnerUpUtility)throw new Exception("Runner-up counterfactual did not reproduce recorded utility");
                    key=p.action+" / "+(runner.action==TrainingAction.Abstain?"no positive runner":runner.action.ToString());
                }
                if(!ambiguousPairs.ContainsKey(key))ambiguousPairs[key]=0;ambiguousPairs[key]++;
            }
        }
        public void Finish(){foreach(var f in features)f.Finish();foreach(var c in conditional.Values)c.Finish();}
    }
}
