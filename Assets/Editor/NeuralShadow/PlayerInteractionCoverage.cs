using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

// No simulated input provider. Mutates only disposable fish AFTER real input has
// initiated a controller approach and actual ONNX inference has admitted a lease.
public static class PlayerInteractionCoverage
{
    static StreamWriter log;static int step;static double next;
    public static void Setup(){log=new StreamWriter(PlayerPilotCoverageAudit.OutputRoot+"/player-stress.jsonl");step=0;next=0;}
    public static void BeforeProbe(FishController f,int phase)
    {
        if(phase%8!=4&&FishWorldPerception.Player(f).Interacting==false)return;
        f.State.trust=10;f.State.social=10;f.State.curiosity=0;f.State.bold=0;
    }
    public static void FrameStress()
    {
        if(log==null||Time.unscaledTimeAsDouble<next)return;
        var f=FishController.All.FirstOrDefault(x=>NeuralLivePilot.ActiveAction(x)==5);if(f==null)return;
        next=Time.unscaledTimeAsDouble+.4;int mode=step++%9;
        string kind=new[]{"StableHold","HungerNoFood","HungerFood","Fear","Courtship","Rest","Route","KillSwitch","CandidateSwitch"}[mode];
        string id=f.GetComponent<FishIdentity>().Id;double time=Time.unscaledTimeAsDouble;
        if(mode==1)f.State.hunger=10;
        if(mode==2){f.State.hunger=10;var food=new GameObject("Player interruption food").AddComponent<FoodPellet>();food.transform.position=f.transform.position+Vector3.up;}
        if(mode==3)f.Scatter((Vector2)f.transform.position+Vector2.left);
        if(mode==4)f.EnterCourtship();
        if(mode==5)f.State.energy=1;
        if(mode==6)f.SwimPath(new[]{Vector2.left,Vector2.right},.6f,null);
        if(mode==7){NeuralLivePilot.Enabled=false;if(NeuralLivePilot.ActiveCount!=0)throw new Exception("Player global kill failed");NeuralLivePilot.Enabled=true;}
        if(mode==8){NeuralLivePilot.ApproachPlayerPilotEnabled=false;if(FishController.All.Any(x=>NeuralLivePilot.ActiveAction(x)==5))throw new Exception("Player candidate kill failed");NeuralLivePilot.ApproachPlayerPilotEnabled=true;}
        log.WriteLine(JsonConvert.SerializeObject(new{time,kind,fishId=id,activeAfter=NeuralLivePilot.ActiveAction(f)}));log.Flush();
    }
    public static void Close(){log?.Dispose();log=null;}
}
