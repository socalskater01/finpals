using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

// Explicit disposable fixture; inputs to real inference vary, outputs never do.
public static class BrainReleaseInteractionCoverage
{
    static StreamWriter log;static double started,next,restoreAt;static int step;
    static FishController removed;
    static readonly Dictionary<FishController,int> phases=new Dictionary<FishController,int>();
    static readonly Dictionary<FishController,double> activeSince=new Dictionary<FishController,double>();
    public static void Setup(){log=new StreamWriter(BrainReleaseCoverageAudit.OutputRoot+"/social-stress.jsonl");started=-1;next=0;step=0;removed=null;phases.Clear();activeSince.Clear();}
    public static void Initialize(IReadOnlyList<FishController> fish)
    {
        foreach(var f in fish){int index=FishController.All.ToList().IndexOf(f);f.State.social=index%3==2?8:0;f.State.curiosity=index%3==0?10:0;f.State.bold=index%3==1?10:0;f.State.trust=0;}
    }
    public static void StartClock(){started=Time.unscaledTimeAsDouble;}
    public static void BeforeProbe(FishController f,int phase)
    {
        if(phases.TryGetValue(f,out int prior)&&prior==phase)return;
        phases[f]=phase;int index=FishController.All.ToList().IndexOf(f);f.State.social=index%3==2?8:0;f.State.curiosity=index%3==0?10:0;f.State.bold=index%3==1?10:0;f.State.trust=0;
        int mode=(phase/8)%3;
        foreach(var partner in FishController.All.Where(x=>x!=f))
        {
            string id=partner.GetComponent<FishIdentity>().Id;
            f.GetComponent<FishMemoryComponent>().Relationships.Restore(new FishRelationship{otherFishId=id,
                affinity=mode==0?10:mode==1?1:Math.Abs(StringComparer.Ordinal.Compare(id,f.GetComponent<FishIdentity>().Id))%10,
                familiarity=mode==1?1:10,rivalry=0});
        }
        log.WriteLine(JsonConvert.SerializeObject(new{time=Time.unscaledTimeAsDouble,kind="RelationshipScenario",fishId=f.GetComponent<FishIdentity>().Id,mode}));log.Flush();
    }
    public static void FrameStress()
    {
        if(log==null||started<0)return;
        double now=Time.unscaledTimeAsDouble;
        if(removed!=null&&now>=restoreAt){removed.enabled=true;removed=null;}
        foreach(var f in FishController.All)
        {
            if(NeuralLivePilot.ActiveAction(f)!=6)activeSince.Remove(f);
            else if(!activeSince.ContainsKey(f))activeSince[f]=now;
        }
        if(now-started<12||now<next)return;
        var owner=FishController.All.FirstOrDefault(f=>activeSince.TryGetValue(f,out var since)&&now-since>=.3);
        if(owner==null)return;
        var record=FishNeuralShadow.Latest(owner.GetComponent<FishIdentity>().Id);
        var partner=FishController.All.FirstOrDefault(f=>f.GetComponent<FishIdentity>().Id==record.targetId);
        if(partner==null)return;
        next=now+5;int mode=step++%11;
        string kind=new[]{"Hunger","Fear","Rest","Courtship","PartnerRemoved","PartnerFear","PartnerRest","PartnerCourtship","PartnerHunger","KillSwitch","CandidateSwitch"}[mode];
        if(mode==0)owner.State.hunger=10;
        if(mode==1)owner.Scatter((Vector2)owner.transform.position+Vector2.left);
        if(mode==2)owner.State.energy=0;
        if(mode==3)owner.EnterCourtship();
        if(mode==4){removed=partner;partner.enabled=false;restoreAt=now+.4;}
        if(mode==5)partner.Scatter((Vector2)partner.transform.position+Vector2.left);
        if(mode==6)partner.State.energy=0;
        if(mode==7)partner.EnterCourtship();
        if(mode==8)partner.State.hunger=10;
        if(mode==9){NeuralLivePilot.Enabled=false;if(NeuralLivePilot.ActiveCount!=0)throw new Exception("Social kill failed");NeuralLivePilot.Enabled=true;}
        if(mode==10){NeuralLivePilot.SocializePilotEnabled=false;if(FishController.All.Any(f=>NeuralLivePilot.ActiveAction(f)==6))throw new Exception("Social candidate kill failed");NeuralLivePilot.SocializePilotEnabled=true;}
        log.WriteLine(JsonConvert.SerializeObject(new{time=now,kind,fishId=record.fishId,targetId=record.targetId,sustainedBefore=now-activeSince[owner]}));log.Flush();
    }
    public static void Close(){if(removed!=null)removed.enabled=true;removed=null;log?.Dispose();log=null;started=-1;phases.Clear();activeSince.Clear();}
}
