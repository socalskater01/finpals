using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

// Explicit isolated audit only. Does not change predictions, state or controller choices.
public static class SocialRetrainDiagnostics
{
    static StreamWriter writer,frames;
    static readonly UtilityBehaviorBrain teacher=new UtilityBehaviorBrain();
    static readonly NeuralFeatureEncoder encoder=new NeuralFeatureEncoder();
    static readonly float[] features=new float[398];
    static long executions,invalid,priority,socialFrames,socialTeacherDisagreements,completed;
    public static void Start()
    {
        executions=invalid=priority=socialFrames=socialTeacherDisagreements=completed=0;
        writer=new StreamWriter(SocialRetrainCoverageAudit.OutputRoot+"/pilot-diagnostics.jsonl");
        frames=new StreamWriter(SocialRetrainCoverageAudit.OutputRoot+"/social-frames.jsonl");
        NeuralLivePilot.AuditObserver=Event;NeuralLivePilot.ExecutionObserver=Executed;
    }
    static void Event(FishController fish,NeuralPilotEvent e)
    {
        if(fish==null||writer==null)return;
        var a=fish.GetComponent<FishBrainAgent>();var r=FishNeuralShadow.Latest(e.fishId);
        var o=a.LastObservation;var c=a.LastContext;
        bool exact=r!=null&&c!=null&&c.Sequence==r.sequence;
        object detail=null;
        if(e.action==6&&e.kind=="End"&&e.result=="SocialApproachCompleted")
        {
            var failure=SocialPartnerGate.Failure(fish,FishObservation.Capture(fish),e.targetId,out _,out var point);
            if(failure!=null||Vector2.Distance(fish.transform.position,point)>SocialPartnerGate.ArrivalDistance)invalid++;
            completed++;
        }
        if(e.kind=="Takeover"&&e.disagreement&&exact)
        {
            var p=teacher.Evaluate(o,c);var evaluation=teacher.LastEvaluation;
            encoder.Encode(o,c,features);var bytes=new byte[398*4];Buffer.BlockCopy(features,0,bytes,0,bytes.Length);
            var nt=o.Objects.FirstOrDefault(x=>x.RuntimeId==r.targetId);var tt=o.Objects.FirstOrDefault(x=>x.RuntimeId==r.teacherTargetId);
            detail=new {quality=evaluation.Quality.ToString(),margin=evaluation.Margin,teacherAction=(int)p.Action,
                teacherTarget=p.TargetObject?.RuntimeId,neuralTarget=r.targetId,neuralDistance=nt?.Distance,teacherDistance=tt?.Distance,
                distanceExcess=nt!=null&&tt!=null?(float?)(nt.Distance-tt.Distance):null,
                candidates=evaluation.Candidates.Select(x=>new {action=(int)x.Action,x.Score,x.Eligible}).ToArray(),
                memories=c.ImportantMemories,relationship=c.NearbyRelationship,nearbyFish=o.NearbyFish,scenario=SocialRetrainMemoryScenarios.Label(o.FishId),
                objects=o.Objects.Select(x=>new{x.RuntimeId,category=x.Category.ToString(),x.Distance,x.Interactable,position=new[]{x.Position.x,x.Position.y}}).ToArray(),
                features=Convert.ToBase64String(bytes)};
        }
        writer.WriteLine(JsonConvert.SerializeObject(new {entry=e,record=r,exact,detail,
            state=new {fish.State.energy,fish.State.hunger,fish.State.stress,fish.IsSleepy,fish.IsResting,fish.IsFeeding,fish.IsScattering,fish.IsCourting,fish.OnPath,
                fish.energyToRest,fish.energyToWake,fish.hungerToEat,fish.HasPlayerApproach,feedingTarget=fish.FeedingTarget!=null?fish.FeedingTarget.GetInstanceID().ToString():null,nearestFood=fish.NearestFood()!=null?fish.NearestFood().GetInstanceID().ToString():null,foodAvailable=fish.NearestFood()!=null},
            player=SocialRetrainCoverage.PlayerData(FishWorldPerception.Player(fish)),controllerTarget=fish.State.lastAction,position= new[]{fish.transform.position.x,fish.transform.position.y},canExplore=fish.CanNeuralExplore,atPlayerDestination=fish.AtPlayerApproachDestination}));writer.Flush();
    }
    static void Executed(FishController fish,int action)
    {
        executions++;
        var a=fish.GetComponent<FishBrainAgent>();var o=FishObservation.Capture(fish);
        var r=FishNeuralShadow.Latest(o.FishId);
        // Match FishBrainAgent's bounded memory context; omitting memory can hide
        // player-interest disagreements after startling or soothing interactions.
        var memory=FishMemoryContext.Capture(a.Memory,o.NearestFishId,3);
        var c=new FishBrainContext(o,a.Capabilities,r.sequence,memory,fish.hungerToEat,fish.energyToRest,fish.energyToWake);
        encoder.Encode(o,c,features);int slot=action==3||action==5?0:-1;
        if(action==6)slot=o.NearbyFish.ToList().FindIndex(x=>x.FishId==r.targetId);
        if(action==7||action==8)
        {
            slot=o.Objects.ToList().FindIndex(x=>x.RuntimeId==r.targetId);
            if(slot<0||!fish.CanNeuralInspect(o.Objects[slot].Position)){invalid++;return;}
        }
        if(NeuralActionValidityGate.Validate(o,c,features,new NeuralDecision{action=action,target=slot})!=NeuralGateReason.None)invalid++;
        if(action!=4&&(fish.IsScattering||fish.OnPath||fish.IsCourting||(action!=3&&(fish.IsFeeding||
            (fish.State.hunger>=fish.hungerToEat&&fish.NearestFood()!=null)))))priority++;
        if((action==7||action==8)&&(fish.IsSleepy||fish.IsResting||fish.State.energy<=fish.energyToRest))priority++;
        if(action==2&&!fish.IsSleepy)priority++;
        if(action==3)
        {
            var food=NeuralLivePilot.BoundFood(fish,r.sequence);
            if(!NeuralLivePilot.FoodAvailable(fish,food)||fish.FeedingTarget!=food||fish.NearestFood()!=food||!fish.CanNeuralSeekFood(food)||r.neuralTarget!=0)invalid++;
            if(fish.State.hunger<fish.hungerToEat)priority++;
        }
        if(action==1&&(fish.IsSleepy||fish.IsResting||fish.State.energy<=fish.energyToRest||fish.State.hunger>=fish.hungerToEat||fish.HasPlayerApproach||o.Player?.Interacting==true||o.Player?.RecentlyStartled==true))priority++;
        if(action==1&&!fish.CanNeuralExplore)invalid++;
        if(action==6)
        {
            socialFrames++;
            var freshTeacher=teacher.Evaluate(o,c);var evaluation=teacher.LastEvaluation;
            bool disagreement=freshTeacher.Action!=FishActionType.Socialize||freshTeacher.TargetFishId!=r.targetId;
            var bytes=new byte[398*4];Buffer.BlockCopy(features,0,bytes,0,bytes.Length);
            frames.WriteLine(JsonConvert.SerializeObject(new{time=Time.unscaledTimeAsDouble,fishId=o.FishId,sequence=r.sequence,
                teacherAction=(int)freshTeacher.Action,teacherTarget=freshTeacher.TargetFishId,neuralTarget=r.targetId,disagreement,
                quality=evaluation.Quality.ToString(),margin=evaluation.Margin,candidates=evaluation.Candidates.Select(x=>new{action=(int)x.Action,x.Score,x.Eligible}).ToArray(),
                memories=c.ImportantMemories,relationship=c.NearbyRelationship,nearbyFish=o.NearbyFish,features=Convert.ToBase64String(bytes)}));
            if(disagreement)socialTeacherDisagreements++;
            if(SocialPartnerGate.Failure(fish,o,r.targetId,out _,out _)!=null||SocialAdmissionGate.Failure(o,r.targetId)!=null)invalid++;
            if(fish.IsSleepy||fish.IsResting||fish.HasPlayerApproach||fish.State.energy<=fish.energyToRest||fish.State.hunger>=fish.hungerToEat)priority++;
        }
    }

    public static void Check()
    {
        if(invalid!=0||priority!=0||NeuralLivePilot.AuditFailures!=0)throw new Exception("Independent execution audit failed");
    }
    public static void Close()
    {
        NeuralLivePilot.AuditObserver=null;NeuralLivePilot.ExecutionObserver=null;
        writer?.Dispose();writer=null;frames?.Dispose();frames=null;
        File.WriteAllText(SocialRetrainCoverageAudit.OutputRoot+"/execution-audit.json",JsonConvert.SerializeObject(new{executions,invalid,priority,socialFrames,socialTeacherDisagreements,completed,auditFailures=NeuralLivePilot.AuditFailures}));
    }
}
