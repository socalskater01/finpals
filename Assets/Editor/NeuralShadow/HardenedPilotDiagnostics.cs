using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

// Explicit isolated audit only. Does not change predictions, state or controller choices.
public static class HardenedPilotDiagnostics
{
    static StreamWriter writer,frames;
    static readonly UtilityBehaviorBrain teacher=new UtilityBehaviorBrain();
    static readonly NeuralFeatureEncoder encoder=new NeuralFeatureEncoder();
    static readonly float[] features=new float[398];
    static long executions,invalid,priority,approachFrames,approachTeacherDisagreements,completed;
    public static void Start()
    {
        executions=invalid=priority=approachFrames=approachTeacherDisagreements=completed=0;
        writer=new StreamWriter(HardenedPilotCoverageAudit.OutputRoot+"/pilot-diagnostics.jsonl");
        frames=new StreamWriter(HardenedPilotCoverageAudit.OutputRoot+"/approach-frames.jsonl");
        NeuralLivePilot.AuditObserver=Event;NeuralLivePilot.ExecutionObserver=Executed;
    }
    static void Event(FishController fish,NeuralPilotEvent e)
    {
        if(fish==null||writer==null)return;
        var a=fish.GetComponent<FishBrainAgent>();var r=FishNeuralShadow.Latest(e.fishId);
        var o=a.LastObservation;var c=a.LastContext;
        bool exact=r!=null&&c!=null&&c.Sequence==r.sequence;
        object detail=null;
        if(e.action==5&&e.kind=="End"&&e.result=="PlayerApproachCompleted")
        {
            var destination=(Vector2)typeof(FishController).GetField("target",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(fish);
            if(!fish.HasPlayerApproach||Vector2.Distance(fish.transform.position,destination)>fish.arriveDistance)invalid++;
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
                memories=c.ImportantMemories,relationship=c.NearbyRelationship,nearbyFish=o.NearbyFish,scenario=HardenedMemoryScenarios.Label(o.FishId),
                objects=o.Objects.Select(x=>new{x.RuntimeId,category=x.Category.ToString(),x.Distance,x.Interactable,position=new[]{x.Position.x,x.Position.y}}).ToArray(),
                features=Convert.ToBase64String(bytes)};
        }
        writer.WriteLine(JsonConvert.SerializeObject(new {entry=e,record=r,exact,detail,
            state=new {fish.State.energy,fish.State.hunger,fish.State.stress,fish.IsSleepy,fish.IsResting,fish.IsFeeding,fish.IsScattering,fish.IsCourting,fish.OnPath,
                fish.energyToRest,fish.energyToWake,fish.hungerToEat,fish.HasPlayerApproach,feedingTarget=fish.FeedingTarget!=null?fish.FeedingTarget.GetInstanceID().ToString():null,nearestFood=fish.NearestFood()!=null?fish.NearestFood().GetInstanceID().ToString():null,foodAvailable=fish.NearestFood()!=null},
            player=HardenedPilotCoverage.PlayerData(FishWorldPerception.Player(fish)),controllerTarget=fish.State.lastAction,position= new[]{fish.transform.position.x,fish.transform.position.y},canExplore=fish.CanNeuralExplore,atPlayerDestination=fish.AtPlayerApproachDestination}));writer.Flush();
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
        if(action==5)
        {
            approachFrames++;
            var freshTeacher=teacher.Evaluate(o,c);
            var evaluation=teacher.LastEvaluation;
            var bytes=new byte[398*4];Buffer.BlockCopy(features,0,bytes,0,bytes.Length);
            frames.WriteLine(JsonConvert.SerializeObject(new{time=Time.unscaledTimeAsDouble,timestamp=o.TimestampUnixMs,fishId=o.FishId,scenario=HardenedMemoryScenarios.Label(o.FishId),sequence=r.sequence,
                teacherAction=(int)freshTeacher.Action,teacherTarget=freshTeacher.TargetType.ToString(),disagreement=freshTeacher.Action!=FishActionType.ApproachPlayer||freshTeacher.TargetType!=FishTargetType.Player,
                quality=evaluation.Quality.ToString(),margin=evaluation.Margin,candidates=evaluation.Candidates.Select(x=>new{action=(int)x.Action,x.Score,x.Eligible}).ToArray(),
                memories=c.ImportantMemories,relationship=c.NearbyRelationship,nearbyFish=o.NearbyFish,features=Convert.ToBase64String(bytes)}));
            if(freshTeacher.Action!=FishActionType.ApproachPlayer||freshTeacher.TargetType!=FishTargetType.Player)approachTeacherDisagreements++;
            var player=o.Player;var camera=Camera.main;
            if(player==null||!player.Approachable||!player.Distance.HasValue||!float.IsFinite(player.Distance.Value)||camera==null||!fish.HasPlayerApproach||!fish.CanNeuralExplore||r.neuralTarget!=0||r.targetId!="player:0")invalid++;
            else {var v=camera.WorldToViewportPoint(player.Position.Value);if(v.z<=0||v.x<0||v.x>1||v.y<0||v.y>1)invalid++;}
            if(fish.IsSleepy||fish.IsResting||fish.State.energy<=fish.energyToRest||fish.State.hunger>=fish.hungerToEat)priority++;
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
        File.WriteAllText(HardenedPilotCoverageAudit.OutputRoot+"/execution-audit.json",JsonConvert.SerializeObject(new{executions,invalid,priority,approachFrames,approachTeacherDisagreements,completed,auditFailures=NeuralLivePilot.AuditFailures}));
    }
}
