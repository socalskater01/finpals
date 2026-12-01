using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Finpals.NeuralShadow;

public static class SocialRetrainFoodCoverage
{
    static StreamWriter log;static double nextStress,started=-1;static int step;
    static readonly Dictionary<FishController,double> supplied=new Dictionary<FishController,double>();
    public static void Setup(){log=new StreamWriter(SocialRetrainCoverageAudit.OutputRoot+"/food-stress.jsonl");nextStress=0;started=-1;step=0;supplied.Clear();}
    public static void StartClock(){started=Time.unscaledTimeAsDouble;}
    public static void FrameStress(){if(started>=0&&log!=null)Stress(Time.unscaledTimeAsDouble-started,FishController.All);}
    static FoodPellet Spawn(Vector2 p)
    {var f=new GameObject("Disposable feeding coverage food").AddComponent<FoodPellet>();f.transform.position=p;return f;}
    public static void BeforeProbe(FishController fish,int phase,double elapsed)
    {
        if(phase%8!=1&&(phase%8!=7||elapsed%30>=15))return;
        fish.State.hunger=10;fish.State.energy=8;fish.State.curiosity=0;fish.State.social=0;fish.State.stress=0;
        if(supplied.TryGetValue(fish,out double previous)&&elapsed<previous+3)return;
        supplied[fish]=elapsed;
        if(FoodPellet.All.Count<22)Spawn((Vector2)fish.transform.position*.8f+Vector2.up*.8f);
    }
    public static void Stress(double elapsed,IEnumerable<FishController> fish)
    {
        if(elapsed<nextStress)return;
        var f=fish.FirstOrDefault(x=>NeuralLivePilot.ActiveAction(x)==3);if(f==null)return;
        var food=f.FeedingTarget;if(food==null)return;
        nextStress=elapsed+.5;int mode=step++%9;double time=Time.unscaledTimeAsDouble;
        string id=f.GetComponent<FishIdentity>().Id,foodId=food.GetInstanceID().ToString();
        string kind=new[]{"LowHunger","SevereHunger","Unavailable","Removed","Multiple","Moving","Fear","Courtship","NoFood"}[mode];
        if(mode==0)f.State.hunger=0;
        if(mode==1)f.State.hunger=10;
        if(mode==2)food.gameObject.SetActive(false);
        if(mode==3)UnityEngine.Object.DestroyImmediate(food.gameObject);
        if(mode==4)Spawn((Vector2)f.transform.position+Vector2.up*.35f);
        if(mode==5)food.transform.position+=Vector3.right*.3f;
        if(mode==6)f.Scatter((Vector2)f.transform.position+Vector2.left);
        if(mode==7)f.EnterCourtship();
        if(mode==8)foreach(var item in FoodPellet.All.ToArray())if(item!=null)UnityEngine.Object.DestroyImmediate(item.gameObject);
        log.WriteLine(JsonConvert.SerializeObject(new{elapsed,time,kind,fishId=id,foodId,activeAfter=NeuralLivePilot.ActiveAction(f)}));log.Flush();
    }
    public static void Close(){log?.Dispose();log=null;started=-1;supplied.Clear();}
}
