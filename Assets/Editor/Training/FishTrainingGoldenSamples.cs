using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Finpals.Training
{
    // Ten explicitly authored fixtures only. No scene collector or scenario sweep export.
    public static class FishTrainingGoldenSamples
    {
        public const string DirectoryPath="Captures/TrainingContractV1";
        static readonly string[] Names={"starving-food","critical-rest","active-flee","social-bond","curious-object","curious-landmark","trusted-player","negative-memory","protected-courtship","protected-traversal"};
        internal static readonly TrainingAction[] Expected={TrainingAction.SeekFood,TrainingAction.Rest,TrainingAction.Flee,TrainingAction.Socialize,TrainingAction.InspectObject,TrainingAction.InspectLocation,TrainingAction.ApproachPlayer,TrainingAction.Explore,TrainingAction.Abstain,TrainingAction.Abstain};
        internal static FishTrainingSample Base(int index)
        {
            var s=new FishTrainingSample();s.metadata=new TrainingMetadata { sampleId="golden-"+Names[index],requestId="00000000-0000-0000-0000-"+(index+1).ToString("D12"),source="hand-authored-golden",scenario=Names[index],notes="Contract reference fixture, not a collected training example.",observedAtUnixMs=1800000000000,acceptedAtUnixMs=1800000000000,sequence=index };
            s.input.capabilityBits=255;var o=s.input.observation;o.fishId="golden-subject";o.species=1;o.lifeStage=2;o.dayPhase=1;o.lastAction=1;o.stats[1]=10;
            return s;
        }
        internal static void Label(FishTrainingSample s){FishTrainingValidator.CheckInput(s);FishTrainingTeacherBridge.Replay(s,out s.acceptedTeacherProposal,out s.analysis);FishTrainingValidator.RequireValid(s);}
        public static FishTrainingSample[] Build()
        {
            UtilityTeacherFreeze.Verify();var samples=Enumerable.Range(0,10).Select(Base).ToArray();
            samples[0].input.observation.stats[0]=10;samples[0].input.observation.food=new TrainingPoint {mask=1,x=1,distance=1};
            samples[1].input.observation.stats[1]=0;samples[1].input.observation.dayPhase=2;
            samples[2].input.observation.flags[0]=1;samples[2].input.observation.lastAction=4;samples[2].input.restrictions=new TrainingRestrictions {actionLock=1,owner=1,interruptible=0,continuingAction=TrainingAction.Flee};
            samples[3].input.observation.stats[5]=10;samples[3].input.observation.nearbyFish[0]=new TrainingNearbyFish {mask=1,fishId="bonded-friend",species=4,lifeStage=2,available=1,distance=1,relationship=new TrainingRelationship {mask=1,otherFishId="bonded-friend",familiarity=10,affinity=10,kindBits=2}};
            samples[3].input.brainContext.nearestRelationship=JsonConvert.DeserializeObject<TrainingRelationship>(JsonConvert.SerializeObject(samples[3].input.observation.nearbyFish[0].relationship));
            foreach(int i in new[]{4,5}){var o=samples[i].input.observation;o.stats[3]=10;o.stats[4]=10;o.objects[0]=new TrainingObject {mask=1,objectId=i==4?"castle":"reef",category=i==4?1:3,interactable=1,x=0.5f,distance=0.5f};}
            samples[5].input.observation.reefDistance=new TrainingMetric {mask=1,value=0.5f};
            foreach(int i in new[]{6,7})samples[i].input.observation.player=new TrainingPlayer {present=1,interacting=1,calm=1,position=new TrainingPoint {mask=1,x=1,distance=1}};
            samples[6].input.observation.stats[6]=10;samples[6].input.observation.stats[5]=10;
            samples[7].input.observation.stats[6]=3;samples[7].input.brainContext.memories[0]=new TrainingMemory {mask=1,memoryId="recent-startle",subjectFishId="golden-subject",type=1,valence=2,category=0,importance=10,ageMs=0};
            samples[8].input.observation.flags[1]=1;samples[8].input.observation.lastAction=5;samples[8].input.restrictions=new TrainingRestrictions {actionLock=2,owner=2,interruptible=0};
            samples[9].input.observation.flags[2]=1;samples[9].input.restrictions=new TrainingRestrictions {actionLock=3,owner=3,interruptible=0};
            for(int i=0;i<10;i++){Label(samples[i]);if(samples[i].acceptedTeacherProposal.action!=Expected[i])throw new Exception("Golden expected action mismatch: "+Names[i]+" -> "+samples[i].acceptedTeacherProposal.action);}
            return samples;
        }
        // One-time explicit reference authoring. Refuses to overwrite approved fixtures.
        public static string WriteReferences()
        {
            var samples=Build();if(Directory.Exists(DirectoryPath)&&Directory.GetFiles(DirectoryPath,"*.json").Length>0)throw new InvalidOperationException("References already exist; do not auto-regenerate golden baselines.");
            Directory.CreateDirectory(DirectoryPath);
            foreach(var s in samples)File.WriteAllText(Path.Combine(DirectoryPath,s.metadata.scenario+".json"),FishTrainingJson.Serialize(s)+"\n");
            var first=FishTrainingEncoder.Encode(samples[0]);File.WriteAllLines(Path.Combine(DirectoryPath,"feature-layout.tsv"),new[]{"index\tfeature"}.Concat(first.Names.Select((x,i)=>i+"\t"+x)));
            File.WriteAllLines(Path.Combine(DirectoryPath,"golden-fingerprints.tsv"),new[]{"scenario\taction\tquality\twinner\trunnerUp\tmargin\tsha256"}.Concat(samples.Select(s=>s.metadata.scenario+"\t"+s.acceptedTeacherProposal.action+"\t"+s.analysis.teacherQuality+"\t"+s.analysis.winnerUtility.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"\t"+s.analysis.runnerUpUtility.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"\t"+s.analysis.utilityMargin.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"\t"+FishTrainingEncoder.Fingerprint(s))));
            return "Authored exactly ten reference samples; "+first.Values.Length+" features.";
        }
    }
}
