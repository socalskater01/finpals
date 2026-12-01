using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

// Disposable natural-attention fixtures. Never fabricates player observations,
// changes fish speeds, extends leases, teleports fish, or forces model outputs.
public static class HardenedInteractionCoverage
{
    static StreamWriter log;static double started,next;static int step;
    static readonly Dictionary<FishController,int> phases=new Dictionary<FishController,int>();
    static readonly Dictionary<FishController,double> activeSince=new Dictionary<FishController,double>();
    public static void Setup(){log=new StreamWriter(HardenedPilotCoverageAudit.OutputRoot+"/player-stress.jsonl");started=-1;next=0;step=0;phases.Clear();activeSince.Clear();}
    public static void StartClock(){started=Time.unscaledTimeAsDouble;}
    public static void BeforeProbe(FishController f,int phase)
    {
        if(!phases.TryGetValue(f,out int previous)||previous!=phase)
        {
            phases[f]=phase;
            if(phase<3||(phase-3)%8==0||(phase-3)%8==4){f.State.trust=10;f.State.social=8;f.State.curiosity=0;f.State.bold=2;}
        }
        // Feed actual hungry fish in the calm opening through normal controller bites.
        if(phase<3&&f.State.hunger>=f.hungerToEat&&f.NearestFood()==null)
        {var food=new GameObject("Context fixture meal").AddComponent<FoodPellet>();food.transform.position=f.transform.position+Vector3.up*.5f;}
    }
    public static void FrameStress()
    {
        if(log==null||started<0)return;
        double now=Time.unscaledTimeAsDouble;
        foreach(var f in FishController.All)
        {
            if(NeuralLivePilot.ActiveAction(f)!=5)activeSince.Remove(f);
            else if(!activeSince.ContainsKey(f))activeSince[f]=now;
        }
        // First minute permits natural arrivals before sustained interruption cases.
        if(now-started<60||now<next)return;
        var owner=FishController.All.FirstOrDefault(f=>activeSince.TryGetValue(f,out var since)&&now-since>=2.25);
        if(owner==null)return;
        next=now+4;int mode=step++%8;
        string kind=new[]{"HungerNoFood","HungerFood","Fear","Courtship","Rest","Route","KillSwitch","CandidateSwitch"}[mode];
        string id=owner.GetComponent<FishIdentity>().Id;
        if(mode==0)owner.State.hunger=10;
        if(mode==1){owner.State.hunger=10;var food=new GameObject("Context interruption food").AddComponent<FoodPellet>();food.transform.position=owner.transform.position+Vector3.up;}
        if(mode==2)owner.Scatter((Vector2)owner.transform.position+Vector2.left);
        if(mode==3)owner.EnterCourtship();
        if(mode==4)owner.State.energy=1;
        if(mode==5)owner.SwimPath(new[]{Vector2.left,Vector2.right},.6f,null);
        if(mode==6){NeuralLivePilot.Enabled=false;if(NeuralLivePilot.ActiveCount!=0)throw new Exception("Context kill failed");NeuralLivePilot.Enabled=true;}
        if(mode==7){NeuralLivePilot.ApproachPlayerPilotEnabled=false;if(FishController.All.Any(f=>NeuralLivePilot.ActiveAction(f)==5))throw new Exception("Candidate kill failed");NeuralLivePilot.ApproachPlayerPilotEnabled=true;}
        log.WriteLine(JsonConvert.SerializeObject(new{time=now,kind,fishId=id,sustainedBefore=now-activeSince[owner],activeAfter=NeuralLivePilot.ActiveAction(owner)}));log.Flush();
    }
    public static void Close(){log?.Dispose();log=null;started=-1;phases.Clear();activeSince.Clear();}
}
