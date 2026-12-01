using System;
using Newtonsoft.Json;

// Plain records only. No Unity types, scene references, collectors or player-save fields.
namespace Finpals.Training
{
    public enum TrainingAction { Abstain=0, Explore=1, Rest=2, SeekFood=3, Flee=4, ApproachPlayer=5, Socialize=6, InspectLocation=7, InspectObject=8 }
    public enum TrainingTarget { None=0, Food=1, NearbyFish=2, Player=3, Location=4, Object=5 }
    public enum TrainingQuality { Ambiguous=0, Competitive=1, Clear=2 }
    public static class TrainingVersions
    {
        public const string Dataset="FINPALS-TrainingSample-1.0", Teacher="FINPALS-Teacher-1.0", Encoder="FINPALS-Features-1.0";
        public const string Observation="FishObservation-1.0-Phase5", Context="FishBrainContext-TrainingProjection-1.0";
        public const string Restrictions="FishActionRestrictions-1.0", Capabilities="FishCapabilities-1.0", Proposal="FishActionProposal-TrainingProjection-1.0";
        public const string Memory="FishMemoryContext-TrainingProjection-1.0", Relationship="FishRelationshipContext-TrainingProjection-1.0";
    }
    [Serializable] public sealed class TrainingSchemaBinding
    {
        [JsonRequired] public string dataset=TrainingVersions.Dataset, teacher=TrainingVersions.Teacher, encoder=TrainingVersions.Encoder;
        [JsonRequired] public string observation=TrainingVersions.Observation, brainContext=TrainingVersions.Context;
        [JsonRequired] public string restrictions=TrainingVersions.Restrictions, capabilities=TrainingVersions.Capabilities, proposal=TrainingVersions.Proposal;
        [JsonRequired] public string memory=TrainingVersions.Memory, relationship=TrainingVersions.Relationship;
    }
    [Serializable] public sealed class TrainingMetric
    { [JsonRequired] public int mask; [JsonRequired] public float value; }
    [Serializable] public sealed class TrainingPoint
    { [JsonRequired] public int mask; [JsonRequired] public float x,y,distance; }
    [Serializable] public sealed class TrainingRelationship
    {
        [JsonRequired] public int mask;
        [JsonRequired] public string otherFishId="";
        [JsonRequired] public float familiarity,affinity,rivalry;
        [JsonRequired] public int kindBits;
    }
    [Serializable] public sealed class TrainingNearbyFish
    {
        [JsonRequired] public int mask;
        [JsonRequired] public string fishId="";
        [JsonRequired] public int species,lifeStage,available;
        [JsonRequired] public float distance;
        [JsonRequired] public TrainingRelationship relationship=new TrainingRelationship();
    }
    [Serializable] public sealed class TrainingObject
    {
        [JsonRequired] public int mask;
        [JsonRequired] public string objectId="";
        [JsonRequired] public int category,interactable;
        [JsonRequired] public float x,y,distance;
    }
    [Serializable] public sealed class TrainingMemory
    {
        [JsonRequired] public int mask;
        [JsonRequired] public string memoryId="",subjectFishId="";
        [JsonRequired] public int type,valence,category,importance;
        [JsonRequired] public long ageMs;
    }
    [Serializable] public sealed class TrainingPlayer
    {
        [JsonRequired] public int present,interacting,calm,recentlyStartled;
        [JsonRequired] public TrainingPoint position=new TrainingPoint();
    }
    [Serializable] public sealed class TrainingConditions
    {
        [JsonRequired] public int mask,population;
        [JsonRequired] public TrainingMetric algae=new TrainingMetric(),plantHeight=new TrainingMetric(),neglect=new TrainingMetric();
    }
    [Serializable] public sealed class TrainingObservation
    {
        [JsonRequired] public string fishId="";
        [JsonRequired] public int species,lifeStage,zone,dayPhase,lastAction;
        // hunger, energy, stress, curiosity, bold, social, trust
        [JsonRequired] public float[] stats=new float[7];
        [JsonRequired] public float[] position=new float[2];
        // scattering, courting, onPath, sleepy, resting, feeding
        [JsonRequired] public int[] flags=new int[6];
        [JsonRequired] public TrainingPoint food=new TrainingPoint();
        [JsonRequired] public TrainingPlayer player=new TrainingPlayer();
        [JsonRequired] public TrainingMetric reefDistance=new TrainingMetric(),bubbleDistance=new TrainingMetric(),wallDistance=new TrainingMetric();
        [JsonRequired] public TrainingConditions conditions=new TrainingConditions();
        [JsonRequired] public TrainingNearbyFish[] nearbyFish={new TrainingNearbyFish(),new TrainingNearbyFish(),new TrainingNearbyFish()};
        [JsonRequired] public TrainingObject[] objects=EmptyObjects();
        static TrainingObject[] EmptyObjects(){var result=new TrainingObject[12];for(int i=0;i<12;i++)result[i]=new TrainingObject();return result;}
    }
    [Serializable] public sealed class TrainingBrainContext
    {
        [JsonRequired] public float hungerToEat=6,energyToRest=3,energyToWake=7;
        [JsonRequired] public TrainingMemory[] memories={new TrainingMemory(),new TrainingMemory(),new TrainingMemory()};
        [JsonRequired] public TrainingRelationship nearestRelationship=new TrainingRelationship();
    }
    [Serializable] public sealed class TrainingRestrictions
    { [JsonRequired] public int actionLock,owner,interruptible=1; [JsonRequired] public TrainingAction continuingAction=TrainingAction.Abstain; }
    [Serializable] public sealed class TrainingInput
    {
        [JsonRequired] public TrainingObservation observation=new TrainingObservation();
        [JsonRequired] public TrainingBrainContext brainContext=new TrainingBrainContext();
        [JsonRequired] public TrainingRestrictions restrictions=new TrainingRestrictions();
        [JsonRequired] public int capabilityBits;
    }
    [Serializable] public sealed class TrainingProposal
    {
        [JsonRequired] public TrainingAction action;
        [JsonRequired] public TrainingTarget target;
        // -1 for no indexed target; food/player use dedicated slot 0.
        [JsonRequired] public int targetIndex=-1;
        [JsonRequired] public string targetId="",subjectFishId="",requestId="";
        [JsonRequired] public long sequence,createdAtUnixMs;
        [JsonRequired] public int positionMask;
        [JsonRequired] public float x,y,urgency,confidence;
    }
    [Serializable] public sealed class TrainingAnalysis
    {
        [JsonRequired] public float winnerUtility,runnerUpUtility,utilityMargin;
        [JsonRequired] public TrainingQuality teacherQuality;
        [JsonRequired] public int eligibleActionCount;
    }
    [Serializable] public sealed class TrainingMetadata
    {
        [JsonRequired] public string sampleId="",requestId="",source="",scenario="",notes="";
        [JsonRequired] public long observedAtUnixMs,acceptedAtUnixMs,sequence;
    }
    [Serializable] public sealed class FishTrainingSample
    {
        [JsonRequired] public TrainingSchemaBinding versions=new TrainingSchemaBinding();
        [JsonRequired] public TrainingInput input=new TrainingInput();
        [JsonRequired] public TrainingProposal acceptedTeacherProposal=new TrainingProposal();
        [JsonRequired] public TrainingAnalysis analysis=new TrainingAnalysis();
        [JsonRequired] public TrainingMetadata metadata=new TrainingMetadata();
    }
}
