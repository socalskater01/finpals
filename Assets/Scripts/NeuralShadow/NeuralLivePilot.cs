using System;
using System.Collections.Generic;
using UnityEngine;

namespace Finpals.NeuralShadow
{
    [Serializable] public sealed class NeuralPilotEvent
    {
        public long id, sequence;
        public string fishId, targetId, kind, result, foodId;
        public int action;
        public double time, duration;
        public bool disagreement;
    }
    [Serializable] public sealed class NeuralPilotTelemetry
    {
        public long takeovers, fallbacks, completions, rejected, disagreements, frames, droppedLogs;
        public long[] byAction=new long[9];
        public long[] fallbacksByAction=new long[9],disagreementsByAction=new long[9],invalidByAction=new long[9],priorityByAction=new long[9],stuckByAction=new long[9];
        public double[] secondsByAction=new double[9];
        public long invalidActions, priorityViolations, stuckTimeouts, validationFailures;
    }
    // Main-thread guarded leases. Five promoted actions; candidates are opt-in.
    public static class NeuralLivePilot
    {
        sealed class Lease
        {
            public FishController fish;
            public string fishId, targetId;
            public int action;
            public long seen;
            public double start, cooldown, progressed;
            public Vector2 position;
            public bool disagreement;
            public FoodPellet food;
            public string foodId;
        }
        sealed class FoodBinding { public long sequence; public FoodPellet food; }
        static readonly Dictionary<FishController,FoodBinding> foodBindings=new Dictionary<FishController,FoodBinding>();
        static readonly Dictionary<FishController,Lease> leases=new Dictionary<FishController,Lease>();
        static readonly Queue<NeuralPilotEvent> events=new Queue<NeuralPilotEvent>();
        static readonly NeuralFeatureEncoder encoder=new NeuralFeatureEncoder();
        static readonly float[] features=new float[398];
        static bool enabled;
        static bool explorePilot,objectPilot,seekFoodPilot,playerPilot,socialPilot;
        static long eventId;
#if UNITY_EDITOR
        // Explicit audit hooks, absent from players and cleared even without domain reload.
        public static Action<FishController,NeuralPilotEvent> AuditObserver;
        public static Action<FishController,int> ExecutionObserver;
        public static long AuditFailures { get; private set; }
#endif
        public static NeuralPilotTelemetry Telemetry { get; private set; }=new NeuralPilotTelemetry();
        public static bool ExplorePilotEnabled { get=>explorePilot; set { explorePilot=value;if(!value)foreach(var l in leases.Values)if(l.action==1)End(l,"PilotDisabled"); } }
        public static bool InspectObjectPilotEnabled { get=>objectPilot; set { objectPilot=value;if(!value)foreach(var l in leases.Values)if(l.action==8)End(l,"PilotDisabled"); } }
        public static bool SeekFoodPilotEnabled { get=>seekFoodPilot; set { seekFoodPilot=value;if(!value)foreach(var l in leases.Values)if(l.action==3)End(l,"PilotDisabled"); } }
        public static bool ApproachPlayerPilotEnabled { get=>playerPilot; set { playerPilot=value;if(!value)foreach(var l in leases.Values)if(l.action==5)End(l,"PilotDisabled"); } }
        public static bool SocializePilotEnabled { get=>socialPilot; set { socialPilot=value;if(!value)foreach(var l in leases.Values)if(l.action==6)End(l,"PilotDisabled"); } }
        public static bool Enabled
        {
            get=>enabled;
            set { if(enabled==value)return; enabled=value; if(!value)foreach(var l in leases.Values)End(l,"KillSwitch"); }
        }
        public static int ActiveCount { get { int n=0;foreach(var l in leases.Values)if(l.action!=0)n++;return n; } }
        public static int ActiveAction(FishController f)=>leases.TryGetValue(f,out var l)?l.action:0;
        public static NeuralPilotEvent[] DrainEvents() { var a=events.ToArray();events.Clear();return a; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void StartRuntimeSession() { ResetSession();enabled=true;explorePilot=true;seekFoodPilot=true; }
        // Explicit audit/reset API stays disabled. Normal runtime initialization enables
        // only promoted actions, even when domain reload is disabled.
        public static void ResetSession() {
            enabled=false;explorePilot=objectPilot=seekFoodPilot=playerPilot=socialPilot=false;leases.Clear();foodBindings.Clear();events.Clear();eventId=0;Telemetry=new NeuralPilotTelemetry();
#if UNITY_EDITOR
            AuditObserver=null;ExecutionObserver=null;AuditFailures=0;
#endif
        }
        static double Now=>Time.unscaledTimeAsDouble;
        static bool Allowed(int action)=>action==2||action==4||action==7||(action==8&&objectPilot)||(action==1&&explorePilot)||(action==3&&seekFoodPilot)||(action==5&&playerPilot)||(action==6&&socialPilot);
        // Read-only continuation check shared by admission and per-frame revalidation.
        // Range means the visible tank, not a new teacher radius or a new destination.
        public static string PlayerContinuationFailure(FishController fish,PlayerInteractionObservation player,int slot,string targetId)
        {
            if(fish.IsScattering||fish.OnPath||fish.IsCourting||fish.IsFeeding||fish.IsSleepy||fish.IsResting||
                !float.IsFinite(fish.State.energy)||!float.IsFinite(fish.State.hunger)||
                fish.State.energy<=fish.energyToRest||fish.State.hunger>=fish.hungerToEat)return "ControllerPriority";
            if(!fish.HasPlayerApproach)return "ControllerPlayerNotStarted";
            if(player==null||!player.Approachable||!player.Distance.HasValue||!float.IsFinite(player.Distance.Value))return "PlayerUnavailable";
            if(slot!=0||targetId!="player:0")return "InvalidPlayerSlot";
            var camera=Camera.main;
            if(camera==null)return "PlayerOutOfRange";
            var view=camera.WorldToViewportPoint(player.Position.Value);
            if(!float.IsFinite(view.x)||!float.IsFinite(view.y)||view.z<=0||view.x<0||view.x>1||view.y<0||view.y>1)return "PlayerOutOfRange";
            if(!fish.CanNeuralExplore)return "UnreachablePlayerDestination";
            return null;
        }
        // Runtime identity sidecar only: frozen slot 0/features/model remain unchanged.
        public static void ObserveFood(FishController fish,FishObservation observation,long sequence)
        {
            var food=fish.NearestFood();
            bool exact=food!=null&&observation.HasNearestFood&&observation.NearestFoodPosition.HasValue&&
                (Vector2)food.transform.position==observation.NearestFoodPosition.Value;
            foodBindings[fish]=new FoodBinding {sequence=sequence,food=exact?food:null};
        }
        public static FoodPellet BoundFood(FishController fish,long sequence)=>foodBindings.TryGetValue(fish,out var b)&&b.sequence==sequence?b.food:null;
        public static bool FoodAvailable(FishController fish,FoodPellet food)=>food!=null&&food.isActiveAndEnabled&&
            food.gameObject.scene==fish.gameObject.scene&&FoodPellet.All.Contains(food);
        public static void FoodConsumed(FishController fish,FoodPellet food)
        { if(leases.TryGetValue(fish,out var l)&&l.action==3&&l.food==food)End(l,"FoodConsumed"); }
        // Passive receipt from the controller's existing arrival branch. Never moves
        // the fish, changes its next destination, or treats a withdrawn lease as arrival.
        public static void PlayerApproachCompleted(FishController fish)
        { if(fish.AtPlayerApproachDestination&&leases.TryGetValue(fish,out var l)&&l.action==5)End(l,"PlayerApproachCompleted"); }
        static bool Inspection(int action)=>action==7||action==8;
        public static void EnsurePromotedCapabilities(FishController fish)
        {
            // Do not edit frozen capability rules or authored per-fish restrictions.
            // Unprofiled persistent fish receive an explicit runtime-only approved profile.
            if(!Application.isPlaying||fish.GetComponent<FishCapabilities>()!=null||fish.GetComponent<FishIdentity>()?.IsPersistent!=true)return;
            var profile=fish.gameObject.AddComponent<FishCapabilities>();
            profile.hideFlags=HideFlags.DontSave;
            profile.available=FishCapability.Standard|FishCapability.InspectLocation;
        }
        static void Log(Lease l,string kind,string result,double duration=0)
        {
            if(events.Count>=4096){events.Dequeue();Telemetry.droppedLogs++;}
            var entry=new NeuralPilotEvent {id=++eventId,sequence=l.seen,fishId=l.fishId,targetId=l.targetId,action=l.action,
                kind=kind,result=result,time=Now,duration=duration,disagreement=l.disagreement,foodId=l.foodId};
            events.Enqueue(entry);
#if UNITY_EDITOR
            try { AuditObserver?.Invoke(l.fish,entry); } catch { AuditFailures++; }
#endif
        }
        static void End(Lease l,string reason)
        {
            if(l.action==0)return;
            Log(l,"End",reason,Now-l.start);
            if((Inspection(l.action)&&reason=="Arrived")||(l.action==4&&reason=="FleeFinished")||
                (l.action==2&&reason=="RestFinished")||(l.action==3&&reason=="FoodConsumed")||
                (l.action==5&&reason=="PlayerApproachCompleted")||(l.action==6&&reason=="SocialApproachCompleted"))Telemetry.completions++;
            else {Telemetry.fallbacks++;Telemetry.fallbacksByAction[l.action]++;}
            if(reason=="NoProgress"){Telemetry.stuckTimeouts++;Telemetry.stuckByAction[l.action]++;}
            l.action=0;l.cooldown=Now+1;
        }
        public static void Cancel(FishController fish,string reason,bool forget=false)
        {
            if(forget)foodBindings.Remove(fish);
            if(!leases.TryGetValue(fish,out var l))return;
            End(l,reason);l.cooldown=Now+1;
            if(forget)leases.Remove(fish);
        }
        // Called by FishController before its existing priorities. It never moves a fish.
        public static int Prepare(FishController fish,out Vector2 point)
        {
            try { return PrepareCore(fish,out point); }
            catch(Exception) { Telemetry.validationFailures++;Cancel(fish,"ValidationFailure");point=default;return 0; }
        }
        static int PrepareCore(FishController fish,out Vector2 point)
        {
            point=default;
            if(!enabled)return 0;
            if(Time.timeScale<=0){Cancel(fish,"Paused");return 0;}
            var identity=fish.GetComponent<FishIdentity>();var agent=fish.GetComponent<FishBrainAgent>();
            if(identity==null||!identity.IsPersistent||agent==null||!agent.isActiveAndEnabled||agent.Mode==FishBrainMode.Disabled)
            { Cancel(fish,"AgentUnavailable");return 0; }
            if(!leases.TryGetValue(fish,out var l))leases.Add(fish,l=new Lease {fish=fish,fishId=identity.Id});
            var r=FishNeuralShadow.Latest(identity.Id);
            string reason=Validate(fish,agent,r,out point);
            if(l.action==3&&reason==null&&l.food!=BoundFood(fish,r.sequence)){End(l,"FoodTargetChanged");return 0;}
            if(l.action!=0 && reason==null && (r.neuralAction!=l.action||r.targetId!=l.targetId))End(l,"PredictionChanged");
            if(reason!=null)
            {
                if(l.action!=0)End(l,l.action==4&&!fish.IsScattering?"FleeFinished":reason);
                if(r!=null && r.sequence!=l.seen)
                {
                    l.seen=r.sequence;
                    if(Allowed(r.neuralAction))
                    {
                        Telemetry.rejected++;
                        Log(new Lease {fish=fish,fishId=l.fishId,seen=r.sequence,action=r.neuralAction,targetId=r.targetId},"Rejected",reason);
                    }
                }
                return 0;
            }
            if(l.action==2 && Now-l.start>=30){End(l,"LeaseLimit");return 0;}
            if(l.action==3)
            {
                if(Now-l.start>=4){End(l,"LeaseLimit");return 0;}
                // Nibbling legitimately holds position; monitor approach only outside bite range.
                if(Vector2.Distance(fish.transform.position,point)<=fish.mouthOffset+fish.biteReach+.2f||Vector2.Distance(fish.transform.position,l.position)>.015f)
                {l.position=fish.transform.position;l.progressed=0;}
                else l.progressed+=Time.deltaTime;
                if(l.progressed>1){End(l,"NoProgress");return 0;}
            }
            if(l.action==6 && Vector2.Distance(fish.transform.position,point)<=SocialPartnerGate.ArrivalDistance){End(l,"SocialApproachCompleted");return 0;}
            if(l.action==1||l.action==5||l.action==6)
            {
                if(Now-l.start>=4){End(l,"LeaseLimit");return 0;}
                if(Vector2.Distance(fish.transform.position,l.position)>.015f){l.position=fish.transform.position;l.progressed=0;}
                else l.progressed+=Time.deltaTime;
                if(l.progressed>1){End(l,"NoProgress");return 0;}
            }
            if(Inspection(l.action))
            {
                if(Vector2.Distance(fish.transform.position,point)<=fish.arriveDistance){End(l,"Arrived");return 0;}
                if(Now-l.start>=4){End(l,"LeaseLimit");return 0;}
                // Count simulated movement time, not wall-clock Editor stalls.
                if(Vector2.Distance(fish.transform.position,l.position)>.015f){l.position=fish.transform.position;l.progressed=0;}
                else l.progressed+=Time.deltaTime;
                if(l.progressed>1){End(l,"NoProgress");return 0;}
            }
            if(l.action==0)
            {
                if(r.sequence==l.seen||Now<l.cooldown||Time.timeScale<=0)return 0;
                l.seen=r.sequence;
                if(Inspection(r.neuralAction) && Vector2.Distance(fish.transform.position,point)<=fish.arriveDistance)return 0;
                if(r.neuralAction==6 && Vector2.Distance(fish.transform.position,point)<=SocialPartnerGate.ArrivalDistance)return 0;
                l.action=r.neuralAction;l.targetId=r.targetId;l.start=Now;l.progressed=0;l.position=fish.transform.position;
                l.food=l.action==3?BoundFood(fish,r.sequence):null;
                l.foodId=l.food!=null?l.food.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture):null;
                l.disagreement=!r.teacherTargetMatch;
                Telemetry.takeovers++;Telemetry.byAction[l.action]++;if(l.disagreement){Telemetry.disagreements++;Telemetry.disagreementsByAction[l.action]++;}
                Log(l,"Takeover","Accepted");
            }
            l.seen=r.sequence;
            return l.action;
        }
        static string Validate(FishController fish,FishBrainAgent agent,NeuralShadowRecord r,out Vector2 point)
        {
            point=default;
            if(!FishNeuralShadow.Enabled||!FishNeuralShadow.Available)return "InferenceUnavailable";
            if(r==null||agent.LastContext==null||r.sequence!=agent.LastContext.Sequence)return "NoCurrentPrediction";
            if(!Allowed(r.neuralAction))return "NotPilotAction";
            double age=(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-r.timestampUnixMs)/1000.0;
            if(age<0||age>1.5)return "Expired";
            if(r.confidenceReason!=NeuralConfidenceReason.None||!double.IsFinite(r.actionProbability)||r.actionProbability<NeuralConfidenceGate.MinimumActionProbability||!r.targetValid)return "GateRejected";
            var s=fish.State;
            if(r.neuralAction!=4 && (fish.IsScattering||fish.OnPath||fish.IsCourting))return "ControllerPriority";
            if(r.neuralAction!=4&&r.neuralAction!=3&&(fish.IsFeeding||(s.hunger>=fish.hungerToEat&&fish.NearestFood()!=null)))return "ControllerPriority";
            if(r.neuralAction==3)
            {
                if(!float.IsFinite(s.hunger)||s.hunger<fish.hungerToEat)return "FeedingNotNeeded";
                var food=BoundFood(fish,r.sequence);
                if(!FoodAvailable(fish,food))return "FoodUnavailable";
                if(!fish.IsFeeding||fish.FeedingTarget!=food)return "ControllerFeedingNotStarted";
                if(fish.NearestFood()!=food)return "FoodTargetChanged";
                if(r.neuralTarget!=0||r.targetId!="food:0")return "InvalidFoodSlot";
                if(!fish.CanNeuralSeekFood(food))return "UnreachableFood";
                point=food.transform.position;
            }
            if((Inspection(r.neuralAction)||r.neuralAction==1) && (fish.IsSleepy||fish.IsResting||s.energy<=fish.energyToRest))return "ControllerPriority";
            if(r.neuralAction==1 && (s.hunger>=fish.hungerToEat||fish.HasPlayerApproach))return "ExploreControllerPriority";
            if(r.neuralAction==1 && !fish.CanNeuralExplore)return "UnreachableWanderTarget";
            if(r.neuralAction==2)
            {
                var reef=TankEnvironment.Instance!=null?TankEnvironment.Instance.reef:null;
                if(reef==null||!reef.gameObject.activeInHierarchy||reef.gameObject.scene!=fish.gameObject.scene)return "RestUnavailable";
                if(!float.IsFinite(s.energy)||(!fish.IsSleepy&&s.energy>fish.energyToRest)||(fish.IsSleepy&&s.energy>=fish.energyToWake))return "RestFinished";
            }
            var o=FishObservation.Capture(fish);
            if(r.neuralAction==5)
            {
                var playerFailure=PlayerContinuationFailure(fish,o.Player,r.neuralTarget,r.targetId);
                if(playerFailure!=null)return playerFailure;
                point=o.Player.Position.Value;
            }
            if(r.neuralAction==1 && (o.Player?.Interacting==true||o.Player?.RecentlyStartled==true))return "ExplorePlayerPriority";
            // Only the opt-in player pilot needs the additional teacher-assisted veto.
            // Capture fresh bounded memory and relationships on every continuation check.
            var memory=(r.neuralAction==5||r.neuralAction==6)?FishMemoryContext.Capture(agent.Memory,o.NearestFishId,3):null;
            var c=new FishBrainContext(o,agent.Capabilities,r.sequence,memory,fish.hungerToEat,fish.energyToRest,fish.energyToWake);
            if(r.neuralAction==5)
            {
                if(agent.Memory==null||agent.Memory.Memories==null)return "PlayerContextUnavailable";
                var admissionFailure=ApproachPlayerAdmissionGate.Failure(o,c,r.teacherTargetMatch);
                if(admissionFailure!=null)return admissionFailure;
            }
            int slot=-1;
            if(r.neuralAction==6)
            {
                if(agent.Memory==null||agent.Memory.Memories==null)return "SocialContextUnavailable";
                var socialFailure=SocialPartnerGate.Failure(fish,o,r.targetId,out slot,out point);
                if(socialFailure!=null)return socialFailure;
                var admissionFailure=SocialAdmissionGate.Failure(o,r.targetId);
                if(admissionFailure!=null)return admissionFailure;
            }
            if(r.neuralAction==3||r.neuralAction==5)slot=0;
            if(Inspection(r.neuralAction))
            {
                for(int i=0;i<o.Objects.Count;i++)if(o.Objects[i].RuntimeId==r.targetId){slot=i;point=o.Objects[i].Position;break;}
                if(slot<0)return "TargetLost";
                if(!fish.CanNeuralInspect(point))return "UnreachableTarget";
            }
            encoder.Encode(o,c,features);
            var decision=new NeuralDecision {action=r.neuralAction,target=slot};
            var result=NeuralActionValidityGate.Validate(o,c,features,decision);
            return result==NeuralGateReason.None?null:"Runtime"+result;
        }
        // Controller energy use occurs after Prepare. Recheck immediately before
        // steering so a newly crossed admission boundary cannot execute one stale frame.
        public static bool RevalidateSocial(FishController fish,out Vector2 point)
        {
            point=default;
            if(!enabled||!leases.TryGetValue(fish,out var lease)||lease.action!=6)return false;
            try
            {
                var agent=fish.GetComponent<FishBrainAgent>();
                string failure=Validate(fish,agent,FishNeuralShadow.Latest(lease.fishId),out point);
                if(failure==null)return true;
                End(lease,failure);return false;
            }
            catch(Exception){Telemetry.validationFailures++;End(lease,"ValidationFailure");return false;}
        }
        // Called only at the controller movement branch actually used this frame.
        public static void Executed(FishController fish,int action)
        {
            if(!enabled||!leases.TryGetValue(fish,out var l)||l.action!=action)return;
            Telemetry.frames++;Telemetry.secondsByAction[action]+=Time.deltaTime;
            if(!Allowed(action)){Telemetry.invalidActions++;if(action>=0&&action<9)Telemetry.invalidByAction[action]++;}
            bool priority=(action!=4&&(fish.IsScattering||fish.OnPath||fish.IsCourting))||(action!=4&&action!=3&&fish.IsFeeding)||
                ((Inspection(action)||action==1)&&fish.IsSleepy)||(action==2&&!fish.IsSleepy)||
                (action==1&&(fish.HasPlayerApproach||fish.State.hunger>=fish.hungerToEat));
            if(action==3&&(!FoodAvailable(fish,l.food)||fish.FeedingTarget!=l.food||fish.NearestFood()!=l.food||!fish.CanNeuralSeekFood(l.food)))
            {Telemetry.invalidActions++;Telemetry.invalidByAction[action]++;}
            if(action==3&&fish.State.hunger<fish.hungerToEat)priority=true;
            if(action==5&&PlayerContinuationFailure(fish,FishWorldPerception.Player(fish),0,l.targetId)!=null)
            {Telemetry.invalidActions++;Telemetry.invalidByAction[action]++;}
            if(action==6&&SocialPartnerGate.Failure(fish,FishObservation.Capture(fish),l.targetId,out _,out _)!=null)
            {Telemetry.invalidActions++;Telemetry.invalidByAction[action]++;}
            if(action==6&&(fish.State.energy<=fish.energyToRest||fish.State.hunger>=fish.hungerToEat||fish.IsSleepy||fish.HasPlayerApproach))priority=true;
            if(priority){Telemetry.priorityViolations++;Telemetry.priorityByAction[action]++;}
#if UNITY_EDITOR
            try { ExecutionObserver?.Invoke(fish,action); } catch { AuditFailures++; }
#endif
        }
    }
}
