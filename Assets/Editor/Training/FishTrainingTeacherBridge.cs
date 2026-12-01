using System;
using System.Linq;
using UnityEngine;

namespace Finpals.Training
{
    // Editor-only replay adapter. Explicit maps isolate the wire contract from runtime enum order.
    internal static class FishTrainingTeacherBridge
    {
        internal static readonly FishActionType[] Actions={FishActionType.None,FishActionType.Explore,FishActionType.Rest,FishActionType.SeekFood,FishActionType.Flee,FishActionType.ApproachPlayer,FishActionType.Socialize,FishActionType.InspectLocation,FishActionType.InspectObject};
        static readonly FishActionLock[] Locks={FishActionLock.None,FishActionLock.Flee,FishActionLock.Courtship,FishActionLock.Traversal,FishActionLock.ProtectedFeeding,FishActionLock.ProtectedPath,FishActionLock.External,FishActionLock.Ambiguous};
        static readonly FishActionOwner[] Owners={FishActionOwner.Controller,FishActionOwner.Flee,FishActionOwner.Courtship,FishActionOwner.ScriptedRoute,FishActionOwner.Feeding,FishActionOwner.External,FishActionOwner.Unclear};
        static readonly FishLifeStage[] Stages={FishLifeStage.Fry,FishLifeStage.Juvenile,FishLifeStage.Adult,FishLifeStage.Elder};
        static readonly TankQuadrant[] Zones={TankQuadrant.Unknown,TankQuadrant.BottomLeft,TankQuadrant.BottomRight,TankQuadrant.TopLeft,TankQuadrant.TopRight};
        static readonly FishDayPhase[] Days={FishDayPhase.Unknown,FishDayPhase.Day,FishDayPhase.Night};
        static readonly FishObservedAction[] Observed={FishObservedAction.Unknown,FishObservedAction.Explore,FishObservedAction.SeekFood,FishObservedAction.Rest,FishObservedAction.Flee,FishObservedAction.Court};
        static readonly FishObjectCategory[] Categories={FishObjectCategory.UnknownDecoration,FishObjectCategory.Castle,FishObjectCategory.Plant,FishObjectCategory.Reef,FishObjectCategory.BubbleSource,FishObjectCategory.Other,FishObjectCategory.Food,FishObjectCategory.Wall};
        static readonly FishMemoryType[] MemoryTypes={FishMemoryType.FedByPlayer,FishMemoryType.StartledByPlayer,FishMemoryType.SoothedByPlayer,FishMemoryType.Born,FishMemoryType.Renamed,FishMemoryType.StageChanged};
        static readonly FishMemoryValence[] Valences={FishMemoryValence.Neutral,FishMemoryValence.Positive,FishMemoryValence.Negative};
        static readonly FishMemoryCategory[] MemoryCategories={FishMemoryCategory.Player,FishMemoryCategory.LifeEvent};
        static readonly FishCapability[] Caps={FishCapability.Explore,FishCapability.Rest,FishCapability.SeekFood,FishCapability.Flee,FishCapability.ApproachPlayer,FishCapability.Socialize,FishCapability.InspectLocation,FishCapability.InspectObject,FishCapability.Hide,FishCapability.Play,FishCapability.FollowFish,FishCapability.AvoidFish,FishCapability.UseSpeciesAbility,FishCapability.Speak,FishCapability.Inflate,FishCapability.AnchorToPlant,FishCapability.HideInAnemone,FishCapability.Camouflage,FishCapability.Burrow,FishCapability.CleanOtherFish};
        static Vector2? Point(TrainingPoint p)=>p.mask==1?(Vector2?)new Vector2(p.x,p.y):null;
        static float? Metric(TrainingMetric m)=>m.mask==1?(float?)m.value:null;
        static FishRelationship Relation(TrainingRelationship r)=>r.mask==0?null:new FishRelationship { otherFishId=r.otherFishId,familiarity=r.familiarity,affinity=r.affinity,rivalry=r.rivalry,kind=((r.kindBits&1)!=0?FishRelationshipKind.Parent:0)|((r.kindBits&2)!=0?FishRelationshipKind.BreedingPartner:0) };

        // Caller must validate all raw fields BEFORE constructors that can sanitize/truncate.
        internal static void Replay(FishTrainingSample s,out TrainingProposal label,out TrainingAnalysis analysis)
        {
            var o=s.input.observation;var c=s.input.brainContext;var r=s.input.restrictions;
            var position=new Vector2(o.position[0],o.position[1]);
            var player=new PlayerInteractionObservation(o.player.present==1,o.player.interacting==1,Point(o.player.position),position,o.player.calm==1,o.player.recentlyStartled==1);
            var first=o.nearbyFish.FirstOrDefault(x=>x.mask==1);
            var data=new FishObservationData {
                timestampUnixMs=s.metadata.observedAtUnixMs,fishId=o.fishId,displayName="",species=FishTrainingEncoder.Species[o.species],persistent=true,
                hunger=o.stats[0],energy=o.stats[1],stress=o.stats[2],curiosity=o.stats[3],bold=o.stats[4],social=o.stats[5],trust=o.stats[6],
                lifeStage=Stages[o.lifeStage],zone=Zones[o.zone],dayPhase=Days[o.dayPhase],lastAction=Observed[o.lastAction],position=position,
                scattering=o.flags[0]==1,courting=o.flags[1]==1,onPath=o.flags[2]==1,sleepy=o.flags[3]==1,resting=o.flags[4]==1,feeding=o.flags[5]==1,
                foodPosition=Point(o.food),foodDistance=o.food.mask==1?(float?)o.food.distance:null,player=player,playerPosition=player.Approachable?player.Position:null,
                nearestFishId=first?.fishId,fishDistance=first==null?null:(float?)first.distance,
                reefDistance=Metric(o.reefDistance),bubbleDistance=Metric(o.bubbleDistance),wallDistance=Metric(o.wallDistance),
                nearbyFish=o.nearbyFish.Where(x=>x.mask==1).Select(x=>new NearbyFishObservation(x.fishId,FishTrainingEncoder.Species[x.species],x.distance,Stages[x.lifeStage],x.available==1,Relation(x.relationship))),
                objects=o.objects.Where(x=>x.mask==1).Select(x=>new FishObjectObservation(x.objectId,Categories[x.category],new Vector2(x.x,x.y),x.distance,x.interactable==1)),
                conditions=o.conditions.mask==0?null:new TankConditionObservation(o.conditions.population,Metric(o.conditions.algae),Metric(o.conditions.plantHeight),o.conditions.neglect.mask==0?null:(bool?)(o.conditions.neglect.value==1))
            };
            var observation=FishObservation.FromData(data);
            var memories=c.memories.Where(x=>x.mask==1).Select(x=>new FishMemory { memoryId=x.memoryId,eventId=x.memoryId,subjectFishId=x.subjectFishId,type=MemoryTypes[x.type],valence=Valences[x.valence],category=MemoryCategories[x.category],importance=x.importance,timestampUnixMs=s.metadata.observedAtUnixMs-x.ageMs });
            FishCapability caps=0;for(int i=0;i<Caps.Length;i++)if((s.input.capabilityBits&(1<<i))!=0)caps|=Caps[i];
            var context=new FishBrainContext(observation,caps,s.metadata.sequence,FishMemoryContext.FromData(memories,Relation(c.nearestRelationship)),c.hungerToEat,c.energyToRest,c.energyToWake,new FishActionRestrictions(Locks[r.actionLock],Owners[r.owner],r.interruptible==1,Actions[(int)r.continuingAction]));
            var brain=new UtilityBehaviorBrain();var p=brain.Evaluate(observation,context);var e=brain.LastEvaluation;
            if(FishProposalValidator.Validate(p,context)!=FishProposalRejection.None)throw new FormatException("Teacher replay produced a rejected proposal.");
            int action=Array.IndexOf(Actions,p.Action);if(action<0)throw new FormatException("Unsupported teacher action.");
            var target=p.TargetType==FishTargetType.Food?TrainingTarget.Food:p.TargetType==FishTargetType.Fish?TrainingTarget.NearbyFish:p.TargetType==FishTargetType.Player?TrainingTarget.Player:p.TargetType==FishTargetType.Location?TrainingTarget.Location:p.TargetType==FishTargetType.Object?TrainingTarget.Object:TrainingTarget.None;
            int slot=target==TrainingTarget.None?-1:target==TrainingTarget.Food||target==TrainingTarget.Player?0:target==TrainingTarget.NearbyFish?Array.FindIndex(o.nearbyFish,x=>x.mask==1&&x.fishId==p.TargetFishId):Array.FindIndex(o.objects,x=>x.mask==1&&x.objectId==p.TargetObject.RuntimeId);
            label=new TrainingProposal { action=(TrainingAction)action,target=target,targetIndex=slot,targetId=target==TrainingTarget.NearbyFish?p.TargetFishId:p.TargetObject?.RuntimeId??"",subjectFishId=p.SubjectFishId,requestId=s.metadata.requestId,sequence=p.Sequence,createdAtUnixMs=p.CreatedTimestampUnixMs,positionMask=p.TargetPosition.HasValue?1:0,x=p.TargetPosition?.x??0,y=p.TargetPosition?.y??0,urgency=p.Urgency,confidence=p.Confidence };
            analysis=new TrainingAnalysis { winnerUtility=e.WinningUtility,runnerUpUtility=e.RunnerUpUtility,utilityMargin=e.Margin,teacherQuality=e.Quality==UtilityTeacherQuality.Clear?TrainingQuality.Clear:e.Quality==UtilityTeacherQuality.Competitive?TrainingQuality.Competitive:TrainingQuality.Ambiguous,eligibleActionCount=e.EligibleActionCount };
        }
    }
}
