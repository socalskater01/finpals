using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

// Controlled admission/withdrawal tests use an explicitly synthetic model output,
// then restore it. The long soak consumes only actual unchanged ONNX outputs.
public static class SustainedPilotSafetyVerification
{
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;
    static readonly List<string> passed=new List<string>();
    static void Check(bool value,string label) { if(!value)throw new Exception("Pilot safety: "+label);checks++;passed.Add(label); }
    public static void Run(FishController fish)
    {
        checks=0;passed.Clear();var rng=UnityEngine.Random.state;
        string save=PlayerPrefs.GetString("pf_tank_v1","");var pos=fish.transform.position;
        var state=JsonUtility.ToJson(fish.State);var a=fish.GetComponent<FishBrainAgent>();
        var caps=fish.GetComponent<FishCapabilities>();var oldCaps=caps.available;
        var reef=TankEnvironment.Instance.reef;var reefPos=reef.position;bool reefActive=reef.gameObject.activeSelf;
        var oldMode=a.Mode;float oldTime=Time.timeScale;
        var privateState=typeof(FishController).GetFields(Fields).ToDictionary(f=>f,f=>f.GetValue(fish));
        NeuralShadowRecord r=null;string oldRecord=null;
        try
        {
            fish.State.hunger=0;fish.State.energy=10;caps.available=UtilityTeacherReport.All;
            Check(a.EvaluateNow(),"fresh accepted agent observation");UnityEngine.Object.FindFirstObjectByType<NeuralShadowDriver>().Poll();
            r=FishNeuralShadow.Latest(a.Identity.Id);Check(r!=null,"real production inference exists");oldRecord=JsonUtility.ToJson(r);
            reef.position=new Vector3(-2,0,0);fish.transform.position=Vector3.zero;
            Action reset=()=> {
                NeuralLivePilot.ResetSession();NeuralLivePilot.InspectObjectPilotEnabled=true;NeuralLivePilot.Enabled=true;
                foreach(string f in new[]{"sleepy","resting","courting","playerApproachActive"})typeof(FishController).GetField(f,Fields).SetValue(fish,false);
                typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,0f);
                typeof(FishController).GetField("path",Fields).SetValue(fish,null);
                typeof(FishController).GetField("chasing",Fields).SetValue(fish,null);
                fish.State.hunger=0;fish.State.energy=10;caps.available=UtilityTeacherReport.All;a.Mode=oldMode;
                reef.gameObject.SetActive(true);reef.position=new Vector3(-2,0,0);fish.transform.position=Vector3.zero;
                r.neuralAction=7;r.targetId=reef.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                r.sequence=a.LastContext.Sequence;r.timestampUnixMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                r.actionProbability=1;r.confidenceReason=NeuralConfidenceReason.None;r.targetValid=true;Time.timeScale=oldTime;
            };
            reset();var beforeTarget=typeof(FishController).GetField("target",Fields).GetValue(fish);
            Check(NeuralLivePilot.Prepare(fish,out var point)==7&&point==(Vector2)reef.position,"valid observed reef admitted");
            typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
            Check(Vector2.Distance(fish.transform.position,reef.position)<2,"controller actually moves toward neural reef");
            Check(beforeTarget.Equals(typeof(FishController).GetField("target",Fields).GetValue(fish)),"wander target preserved");
            Check(NeuralLivePilot.Telemetry.frames==1,"execution counted only at movement branch");
            NeuralLivePilot.Enabled=false;Check(NeuralLivePilot.ActiveCount==0&&NeuralLivePilot.Prepare(fish,out _)==0,"kill switch instant fallback");
            foreach(int action in new[]{0,1,3,5,6,9,-1}){reset();r.neuralAction=action;Check(NeuralLivePilot.Prepare(fish,out _)==0,"reject action "+action);}
            foreach(string flag in new[]{"sleepy","resting","courting"}){reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start before "+flag);typeof(FishController).GetField(flag,Fields).SetValue(fish,true);Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,flag+" preempts");}
            reset();fish.State.energy=fish.energyToRest;Check(NeuralLivePilot.Prepare(fish,out _)==0,"rest threshold preempts before sleepy flag");
            reset();typeof(FishController).GetField("path",Fields).SetValue(fish,new[]{Vector2.one});Check(NeuralLivePilot.Prepare(fish,out _)==0,"scripted route preempts");
            reset();var food=new GameObject("Controlled safety food").AddComponent<FoodPellet>();food.transform.position=fish.transform.position;fish.State.hunger=10;
            try {Check(NeuralLivePilot.Prepare(fish,out _)==0,"available food priority preempts");}
            finally {UnityEngine.Object.DestroyImmediate(food.gameObject);}
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start before target removed");reef.gameObject.SetActive(false);Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"target removal immediately falls back");
            reset();r.targetId="not-observed";Check(NeuralLivePilot.Prepare(fish,out _)==0,"never invent target");
            reset();reef.position=new Vector3(999,0,0);Check(NeuralLivePilot.Prepare(fish,out _)==0,"unreachable reef rejected");
            reset();r.actionProbability=.989999;Check(NeuralLivePilot.Prepare(fish,out _)==0,"0.99 confidence preserved");
            reset();r.timestampUnixMs-=2000;Check(NeuralLivePilot.Prepare(fish,out _)==0,"stale prediction rejected");
            reset();caps.available=FishCapability.None;Check(NeuralLivePilot.Prepare(fish,out _)==0,"capability removal masked");
            reset();FishNeuralShadow.Enabled=false;Check(NeuralLivePilot.Prepare(fish,out _)==0,"disabled inference falls back");FishNeuralShadow.Enabled=true;
            reset();Time.timeScale=0;Check(NeuralLivePilot.Prepare(fish,out _)==0,"paused simulation no control");Time.timeScale=oldTime;
            reset();r.neuralAction=4;r.targetId="";Check(NeuralLivePilot.Prepare(fish,out _)==0,"flee cannot initiate");
            typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,1f);NeuralLivePilot.ResetSession();NeuralLivePilot.InspectObjectPilotEnabled=true;NeuralLivePilot.Enabled=true;
            Check(NeuralLivePilot.Prepare(fish,out _)==4,"existing flee can continue");
            Check((float)typeof(FishController).GetField("scatterTimer",Fields).GetValue(fish)==1f,"flee timer not restarted");
            typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish,0f);Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"flee expiration immediate fallback");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start for disable cleanup");NeuralLivePilot.Cancel(fish,"Disabled",true);Check(NeuralLivePilot.ActiveCount==0,"disable clears lease");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start bounded inspection");
            var table=(System.Collections.IDictionary)typeof(NeuralLivePilot).GetField("leases",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            var lease=table[fish];lease.GetType().GetField("start").SetValue(lease,Time.unscaledTimeAsDouble-5);
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"inspection time limit releases control");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start progress watchdog");
            lease=table[fish];lease.GetType().GetField("progressed").SetValue(lease,2.0);
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"no progress immediately releases control");
            reset();Check(NeuralLivePilot.Prepare(fish,out _)==7,"start identity lifecycle cleanup");NeuralLivePilot.ResetSession();
            Check(!NeuralLivePilot.Enabled&&NeuralLivePilot.ActiveCount==0,"domain reload disabled resets to off");
            // Rest uses existing controller hysteresis/recovery, never a new rest spot policy.
            reset();r.neuralAction=2;r.targetId="";
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"Rest cannot start above controller threshold");
            reset();r.neuralAction=2;r.targetId="";fish.State.energy=1;
            Check(NeuralLivePilot.Prepare(fish,out _)==2,"low-energy Rest admitted");
            typeof(FishController).GetField("sleepy",Fields).SetValue(fish,true);
            typeof(FishController).GetField("restSpot",Fields).SetValue(fish,Vector2.zero);
            float energyBefore=fish.State.energy;
            typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
            Check(fish.IsResting&&fish.State.energy>energyBefore&&NeuralLivePilot.Telemetry.secondsByAction[2]>0,"Rest uses real recovery branch");
            fish.State.energy=fish.energyToWake;
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"Rest cannot prolong wake threshold");
            reset();r.neuralAction=2;r.targetId="";fish.State.energy=1;reef.gameObject.SetActive(false);
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"Rest rejects inactive reef");
            reset();r.neuralAction=2;r.targetId="";fish.State.energy=1;
            var priorityFood=new GameObject("Rest priority food").AddComponent<FoodPellet>();priorityFood.transform.position=fish.transform.position;fish.State.hunger=10;
            try {Check(NeuralLivePilot.Prepare(fish,out _)==0,"feeding priority overrides Rest");}
            finally {UnityEngine.Object.DestroyImmediate(priorityFood.gameObject);}
            foreach(int act in new[]{2,8})foreach(string flag in new[]{"courting","path","scatterTimer"})
            {
                reset();r.neuralAction=act;r.targetId="";fish.State.energy=act==2?1:10;
                typeof(FishController).GetField(flag,Fields).SetValue(fish,flag=="courting"?(object)true:flag=="path"?new[]{Vector2.one}:(object)1f);
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"priority "+flag+" overrides "+act);
            }
            var obj=new GameObject("Controlled inspection object").AddComponent<Decoration>();
            try
            {
                obj.groundY=0;obj.floorY=0;obj.SetX(2);obj.transform.position=new Vector3(2,0,0);
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                Check(NeuralLivePilot.Prepare(fish,out point)==8&&point==(Vector2)obj.transform.position,"typed object target admitted");
                typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
                Check(Vector2.Distance(fish.transform.position,obj.transform.position)<2&&NeuralLivePilot.Telemetry.secondsByAction[8]>0,"InspectObject uses controller movement");
                obj.Carry(obj.transform.position);
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"carried object immediately releases control");
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"carried object mask prevents readmission");
                obj.SetX(2);obj.transform.position=new Vector3(2,0,0);
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                Check(NeuralLivePilot.Prepare(fish,out _)==8,"object revalidated after release");obj.gameObject.SetActive(false);
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"removed object releases control");obj.gameObject.SetActive(true);
                reset();r.neuralAction=8; // still reef ID from reset
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"InspectObject cannot reinterpret reef as object");
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);fish.State.energy=fish.energyToRest;
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"rest priority overrides object inspection");
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);r.actionProbability=.98;
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"object confidence gate preserved");
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);caps.available=FishCapability.Standard;
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"object capability removal respected");
                reset();r.neuralAction=8;r.targetId=obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                Check(NeuralLivePilot.Prepare(fish,out _)==8,"start object kill-switch check");NeuralLivePilot.Enabled=false;
                Check(NeuralLivePilot.ActiveCount==0,"kill switch clears object control");
            }
            finally {UnityEngine.Object.DestroyImmediate(obj.gameObject);}
            // Every Rest withdrawal leaves the controller rest cycle intact.
            foreach(string reason in new[]{"LowConfidence","Unsupported","LeaseLimit","KillSwitch"})
            {
                reset();r.neuralAction=2;r.targetId="";fish.State.energy=1;
                typeof(FishController).GetField("sleepy",Fields).SetValue(fish,true);
                typeof(FishController).GetField("restSpot",Fields).SetValue(fish,Vector2.zero);
                Check(NeuralLivePilot.Prepare(fish,out _)==2,"Rest starts for "+reason);
                var restBefore=typeof(FishController).GetField("restSpot",Fields).GetValue(fish);float energy=fish.State.energy;
                if(reason=="LowConfidence"){r.neuralAction=0;r.confidenceReason=NeuralConfidenceReason.LowConfidence;}
                if(reason=="Unsupported")r.neuralAction=1;
                if(reason=="LeaseLimit"){lease=table[fish];lease.GetType().GetField("start").SetValue(lease,Time.unscaledTimeAsDouble-31);}
                if(reason=="KillSwitch")NeuralLivePilot.Enabled=false;
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"Rest releases for "+reason);
                Check(fish.IsSleepy&&fish.State.energy==energy&&restBefore.Equals(typeof(FishController).GetField("restSpot",Fields).GetValue(fish)),"Rest fallback preserves recovery state "+reason);
                typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
                Check(fish.IsResting&&fish.State.energy>energy,"controller recovery continues after "+reason);
            }
            var dynamicObject=new GameObject("Dynamic safety object").AddComponent<Decoration>();
            Decoration fresh=null;
            try
            {
                dynamicObject.groundY=0;dynamicObject.floorY=0;dynamicObject.SetRow(Decoration.Row.Front);dynamicObject.SetX(2);
                Action objectStart=()=>{reset();r.neuralAction=8;r.targetId=dynamicObject.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);};
                objectStart();Check(NeuralLivePilot.Prepare(fish,out point)==8,"dynamic object starts");
                dynamicObject.SetX(2.5f);
                Check(NeuralLivePilot.Prepare(fish,out point)==8&&point==(Vector2)dynamicObject.transform.position,"same prediction follows current moved position");
                fresh=new GameObject("New nearer safety object").AddComponent<Decoration>();fresh.groundY=0;fresh.floorY=0;fresh.SetRow(Decoration.Row.Front);fresh.SetX(1);
                Check(NeuralLivePilot.Prepare(fish,out point)==8&&point==(Vector2)dynamicObject.transform.position,"new nearer object cannot steal target ID after slot reorder");
                dynamicObject.groundY=-99;dynamicObject.floorY=-99;dynamicObject.SetRow(Decoration.Row.Front);
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"moved unreachable object releases before movement");
                dynamicObject.groundY=0;dynamicObject.floorY=0;dynamicObject.SetRow(Decoration.Row.Front);dynamicObject.SetX(2);
                objectStart();Check(NeuralLivePilot.Prepare(fish,out _)==8,"start before destroy");
                UnityEngine.Object.DestroyImmediate(dynamicObject.gameObject);dynamicObject=null;
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"destroyed target never replaced implicitly by nearby object");
                reset();r.neuralAction=8;r.targetId=fresh.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
                Check(NeuralLivePilot.Prepare(fish,out point)==8&&point==(Vector2)fresh.transform.position,"new decoration selectable by explicit new prediction ID");
                fresh.enabled=false;
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"disabled decoration component releases control");
            }
            finally {if(dynamicObject!=null)UnityEngine.Object.DestroyImmediate(dynamicObject.gameObject);if(fresh!=null)UnityEngine.Object.DestroyImmediate(fresh.gameObject);}
            NeuralLivePilot.AuditObserver=(f,e)=>{};NeuralLivePilot.ExecutionObserver=(f,act)=>{};
            NeuralLivePilot.ResetSession();Check(NeuralLivePilot.AuditObserver==null&&NeuralLivePilot.ExecutionObserver==null,"audit subscriptions reset with domain reload disabled");
            // Only three promoted defaults; candidates require separate opt-in.
            reset();NeuralLivePilot.InspectObjectPilotEnabled=false;r.neuralAction=8;
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"InspectObject off by default");
            reset();r.neuralAction=1;r.targetId="";
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"Explore off by default");
            Action exploreStart=()=>{reset();NeuralLivePilot.ExplorePilotEnabled=true;r.neuralAction=1;r.targetId="";typeof(FishController).GetField("target",Fields).SetValue(fish,new Vector2(2,0));};
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore candidate admitted explicitly");
            var wanderBefore=typeof(FishController).GetField("target",Fields).GetValue(fish);
            typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
            Check(fish.transform.position.x>0&&wanderBefore.Equals(typeof(FishController).GetField("target",Fields).GetValue(fish)),"Explore continues original controller destination");
            Check(NeuralLivePilot.Telemetry.frames==1,"Explore counted at actual wandering branch");
            foreach(string flag in new[]{"sleepy","resting","courting","path","scatterTimer","playerApproachActive"})
            {
                exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before "+flag);
                typeof(FishController).GetField(flag,Fields).SetValue(fish,flag=="path"?(object)new[]{Vector2.one}:flag=="scatterTimer"?(object)1f:(object)true);
                Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"Explore immediately yields to "+flag);
            }
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before hunger");fish.State.hunger=fish.hungerToEat;
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"hunger preempts Explore even without food");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before tiredness");fish.State.energy=fish.energyToRest;
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"rest threshold preempts Explore");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before inspection handoff");r.neuralAction=7;r.targetId=reef.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"inspection prediction withdraws Explore and preserves cooldown");
            Check(NeuralLivePilot.DrainEvents().Any(e=>e.action==1&&e.kind=="End"&&e.result=="PredictionChanged"),"inspection interruption logged");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before confidence loss");r.actionProbability=.9899;
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"Explore preserves 0.99 gate");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before pilot switch");NeuralLivePilot.ExplorePilotEnabled=false;
            Check(NeuralLivePilot.ActiveCount==0,"candidate switch releases Explore immediately");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before global kill");NeuralLivePilot.Enabled=false;
            Check(NeuralLivePilot.ActiveCount==0,"global kill releases Explore immediately");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore lease starts");lease=table[fish];lease.GetType().GetField("start").SetValue(lease,Time.unscaledTimeAsDouble-5);
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"Explore bounded lease limit");
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore watchdog starts");lease=table[fish];lease.GetType().GetField("progressed").SetValue(lease,2.0);
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"Explore watchdog releases stationary control");
            foreach(int forbidden in new[]{3,5,6}){exploreStart();r.neuralAction=forbidden;Check(NeuralLivePilot.Prepare(fish,out _)==0,"never controls forbidden action "+forbidden);}
            exploreStart();Check(NeuralLivePilot.Prepare(fish,out _)==1,"Explore before destination becomes unreachable");
            typeof(FishController).GetField("target",Fields).SetValue(fish,new Vector2(0,-99));
            Check(NeuralLivePilot.Prepare(fish,out _)==0&&NeuralLivePilot.ActiveCount==0,"unreachable wander destination releases before movement");
            Check(NeuralLivePilot.DrainEvents().Any(e=>e.kind=="End"&&e.result=="UnreachableWanderTarget"),"unreachable wander reason logged");
            exploreStart();typeof(FishController).GetField("target",Fields).SetValue(fish,new Vector2(float.NaN,0));
            Check(NeuralLivePilot.Prepare(fish,out _)==0,"nonfinite wander destination cannot be accepted");
            // Reproduce the existing slow-fish/depth-floor conflict with neural control off.
            exploreStart();NeuralLivePilot.Enabled=false;
            var depth=fish.Depth;var depthFields=typeof(FishDepth).GetFields(Fields).ToDictionary(f=>f,f=>f.GetValue(depth));
            float savedDepth=depth.depth,savedSpeed=fish.speed;
            try
            {
                fish.speed=.7f;depth.depth=.9f;
                typeof(FishDepth).GetField("target",Fields).SetValue(depth,.9f);
                typeof(FishDepth).GetField("wanderT",Fields).SetValue(depth,1000f);
                typeof(FishDepth).GetField("comeForwardUntil",Fields).SetValue(depth,-1f);
                float floor=fish.BottomY+depth.FloorLift;
                var destination=new Vector2(0,fish.BottomY+.025f);
                typeof(FishController).GetField("target",Fields).SetValue(fish,destination);
                fish.transform.position=new Vector3(0,floor,0);
                var begin=fish.transform.position;
                int steps=Mathf.CeilToInt(2f/Mathf.Max(Time.deltaTime,.0001f));
                for(int i=0;i<steps;i++)
                {
                    typeof(FishController).GetMethod("Update",Fields).Invoke(fish,null);
                    typeof(FishDepth).GetMethod("Update",Fields).Invoke(depth,null);
                }
                float movement=Vector2.Distance(begin,fish.transform.position),gap=Vector2.Distance(fish.transform.position,destination);
                Check(movement<.015f&&gap>fish.arriveDistance,"controller-only depth floor reproduces slow-fish no progress");
                Check(!fish.CanNeuralExplore,"current depth floor invalidates stale wander destination");
                NeuralLivePilot.Enabled=true;
                Check(NeuralLivePilot.Prepare(fish,out _)==0,"Explore refuses controller-only stuck destination");
                File.WriteAllText("TrainingRuns/Phase11G/depth-floor-reproduction.json",JsonConvert.SerializeObject(new{steps,movement,gap,floor,destinationY=destination.y,neuralEnabledDuringReproduction=false}));
            }
            finally{foreach(var pair in depthFields)pair.Key.SetValue(depth,pair.Value);depth.depth=savedDepth;fish.speed=savedSpeed;}
            NeuralLivePilot.ResetSession();Check(!NeuralLivePilot.ExplorePilotEnabled&&!NeuralLivePilot.InspectObjectPilotEnabled,"reset clears both opt-ins");
            Check(UnityEngine.Random.state.Equals(rng),"admission movement and fallback consume no RNG");
            Check(PlayerPrefs.GetString("pf_tank_v1","")==save,"no persistent save writes");
            File.WriteAllText("TrainingRuns/Phase11G/controlled-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks,passed,syntheticAdmissionCases=true},Formatting.Indented));
        }
        finally
        {
            NeuralLivePilot.ResetSession();FishNeuralShadow.Enabled=true;Time.timeScale=oldTime;
            if(oldRecord!=null)JsonUtility.FromJsonOverwrite(oldRecord,r);
            JsonUtility.FromJsonOverwrite(state,fish.State);foreach(var f in privateState)f.Key.SetValue(fish,f.Value);
            fish.transform.position=pos;caps.available=oldCaps;a.Mode=oldMode;reef.position=reefPos;reef.gameObject.SetActive(reefActive);
            UnityEngine.Random.state=rng;
        }
    }
}
