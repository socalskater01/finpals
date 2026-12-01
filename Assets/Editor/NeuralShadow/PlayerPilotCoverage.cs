using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Finpals.NeuralShadow;

// Disposable Editor-only fixtures. No runtime code, assets, policies or saves edited.
public static class PlayerPilotCoverage
{
    static readonly List<Decoration> props=new List<Decoration>();
    static StreamWriter input;
    static TankManager manager;
    static int placementPhase=-1,mutation,exploreMutation; static double nextMutation,nextExploreMutation; static StreamWriter mutations,exploreMutations;
    static readonly FieldInfo gesture=typeof(TankManager).GetField("g",BindingFlags.NonPublic|BindingFlags.Instance);
    static long inputSamples,pressed,calm,blocked,starts,releases,invalid,capabilityViolations,restrictionViolations,memoryChecks;
    static readonly long[] slotPresent=new long[12],slotEligible=new long[12],slotSelected=new long[12];
    static string lastGesture;static double nextInput;static Sprite sprite;
    public static void Setup(TankManager m)
    {
        manager=m;placementPhase=-1;mutation=0;nextMutation=0;props.Clear();
        exploreMutation=0;nextExploreMutation=0;exploreMutations=new StreamWriter(PlayerPilotCoverageAudit.OutputRoot+"/explore-interruptions.jsonl");
        mutations=new StreamWriter(PlayerPilotCoverageAudit.OutputRoot+"/decorations.jsonl");inputSamples=pressed=calm=blocked=starts=releases=invalid=capabilityViolations=restrictionViolations=memoryChecks=0;
        Array.Clear(slotPresent,0,12);Array.Clear(slotEligible,0,12);Array.Clear(slotSelected,0,12);lastGesture="";nextInput=0;
        input=new StreamWriter(PlayerPilotCoverageAudit.OutputRoot+"/input.jsonl",false);
        var cam=Camera.main;cam.backgroundColor=new Color(.015f,.05f,.12f);cam.clearFlags=CameraClearFlags.SolidColor;
        sprite=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),new Vector2(.5f,.5f),16);
        for(int i=0;i<36;i++)
        {
            var go=new GameObject("Coverage prop "+i);go.transform.position=new Vector3(-7+(i%12)*1.2f,-3+(i/12)*.4f);
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.color=new Color(.15f,.65f,.7f);go.transform.localScale=Vector3.one*3;
            var d=go.AddComponent<Decoration>();d.id="coverage-only-"+i;d.groundY=-3+(i/12)*.4f;d.floorY=d.groundY;d.SetRow(Decoration.Row.Front);d.SetX(-7+(i%12)*1.2f);props.Add(d);
        }
        new GameObject("Coverage mouse recorder").AddComponent<PlayerPilotInputRecorder>();
        var canvas=new GameObject("Disposable input blocker",typeof(Canvas),typeof(GraphicRaycaster));canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var panel=new GameObject("Blue block - input must not feed or soothe",typeof(RectTransform),typeof(Image));panel.transform.SetParent(canvas.transform,false);panel.GetComponent<Image>().color=new Color(.15f,.35f,.8f);
        var rect=panel.GetComponent<RectTransform>();rect.anchorMin=new Vector2(0,1);rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(12,-12);rect.sizeDelta=new Vector2(180,90);
        new GameObject("Coverage event system",typeof(EventSystem),typeof(StandaloneInputModule));
    }
    public static void ReadInput()
    {
        if(manager==null||input==null)return;
        bool down=Input.GetMouseButtonDown(0),up=Input.GetMouseButtonUp(0),held=Input.GetMouseButton(0);
        string g=gesture.GetValue(manager).ToString();bool ui=EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject();
        var p=manager.ObservePlayer(Vector2.zero);
        if(down)starts++;if(up)releases++;
        if(!down&&!up&&g==lastGesture&&(!held||Time.unscaledTimeAsDouble<nextInput))return;
        lastGesture=g;nextInput=Time.unscaledTimeAsDouble+.2;inputSamples++;if(p.Interacting)pressed++;if(p.CalmCall)calm++;if(ui&&held)blocked++;
        input.WriteLine(JsonConvert.SerializeObject(new{time=Time.unscaledTimeAsDouble,down,up,held,focused=Application.isFocused,ui,gesture=g,player=PlayerData(p)}));input.Flush();
        if(ui&&p.Interacting)throw new Exception("UI input leaked into player observation");
    }
    public static object PlayerData(PlayerInteractionObservation p)=>new{p.Present,p.Interacting,p.PositionValid,p.CalmCall,p.RecentlyStartled,p.Approachable,p.Distance,x=p.Position?.x,y=p.Position?.y};
    public static void AdvancePlacement(double elapsed) { }
    public static void BeforeProbe(FishController f,int phase)
    {
        bool inspect=phase%8==0,objects=phase%8==7;
        var env=TankEnvironment.Instance;env.reef.position=new Vector3(0,-1,0);env.bubbles.gameObject.SetActive(!inspect);
        if(inspect||objects){f.State.curiosity=10;f.State.social=0;f.State.hunger=0;f.State.energy=10;}
        // First half of each healthy window favors genuine Explore predictions.
        if(inspect && Time.unscaledTimeAsDouble%30<15){f.State.curiosity=0;f.State.bold=10;}
        if(placementPhase==phase)return;placementPhase=phase;
        for(int i=0;i<props.Count;i++)
        {
            var d=props[i];if(d==null)continue;d.gameObject.SetActive(true);
            var p=new Vector2(-7+(i%12)*1.2f,-3+(i/12)*.4f);
            d.groundY=p.y;d.floorY=p.y;d.SetRow(Decoration.Row.Front);
            if(inspect)d.Carry(p);else d.SetX(p.x);
        }
    }
    // Mutate after probes, then let normal controller frames revalidate before moving.
    public static void Stress(double elapsed,IEnumerable<FishController> fish)
    {
        StressExplore(elapsed,fish);
        if(elapsed<nextMutation)return;nextMutation=elapsed+5;
        var owner=fish.FirstOrDefault(f=>NeuralLivePilot.ActiveAction(f)==8);
        if(owner==null)return;
        var r=FishNeuralShadow.Latest(owner.GetComponent<FishIdentity>().Id);
        var leases=(System.Collections.IDictionary)typeof(NeuralLivePilot).GetField("leases",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        var lease=leases[owner];string activeId=(string)lease.GetType().GetField("targetId").GetValue(lease);
        var d=props.FirstOrDefault(x=>x!=null&&x.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture)==activeId);
        if(d==null)return;
        int mode=mutation++%5;string id=activeId;var before=d.transform.position;string added=null;double time=Time.unscaledTimeAsDouble;
        if(mode==0){d.SetX(d.HomeX+.25f);}
        if(mode==1){d.groundY=-99;d.floorY=-99;d.SetRow(Decoration.Row.Front);d.SetX(d.HomeX);}
        if(mode==2){d.gameObject.SetActive(false);}
        if(mode==3||mode==4)
        {
            int index=props.IndexOf(d);
            if(mode==3){props.RemoveAt(index);UnityEngine.Object.DestroyImmediate(d.gameObject);}
            var go=new GameObject("New stability decoration "+mutation);
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.color=new Color(.15f,.65f,.7f);
            var fresh=go.AddComponent<Decoration>();fresh.id="stability-new-"+mutation;fresh.groundY=-2.6f;fresh.floorY=-2.6f;fresh.SetRow(Decoration.Row.Front);fresh.SetX(owner.transform.position.x+.4f);
            added=fresh.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(mode==3)props.Insert(index,fresh);else props.Add(fresh);
        }
        mutations.WriteLine(JsonConvert.SerializeObject(new{elapsed,time,mode,kind=new[]{"Move","Unreachable","Deactivate","DestroyReplace","Add"}[mode],fishId=r.fishId,target=id,added,before=new[]{before.x,before.y}}));mutations.Flush();
    }
    static void StressExplore(double elapsed,IEnumerable<FishController> fish)
    {
        if(elapsed<nextExploreMutation)return;
        var f=fish.FirstOrDefault(x=>NeuralLivePilot.ActiveAction(x)==1);if(f==null)return;
        nextExploreMutation=elapsed+3;int mode=exploreMutation++%7;double time=Time.unscaledTimeAsDouble;
        string id=f.GetComponent<FishIdentity>().Id;string kind=new[]{"Hunger","Fear","Rest","Courtship","PlayerInteraction","Inspection","Route"}[mode];
        if(mode==0){f.State.hunger=10;var food=new GameObject("Explore interruption food").AddComponent<FoodPellet>();food.transform.position=f.transform.position+Vector3.right*f.mouthOffset;}
        if(mode==1)f.Scatter((Vector2)f.transform.position+Vector2.left);
        if(mode==2)f.State.energy=1;
        if(mode==3)f.EnterCourtship();
        if(mode==4)f.ApproachPoint(Vector2.zero);
        if(mode==5)
        {
            f.State.curiosity=10;f.State.bold=0;f.State.social=0;
            TankEnvironment.Instance.reef.position=f.transform.position*.8f;
            f.GetComponent<FishBrainAgent>().EvaluateNow();UnityEngine.Object.FindFirstObjectByType<NeuralShadowDriver>().Poll();
        }
        if(mode==6)f.SwimPath(new[]{new Vector2(-3,2),new Vector2(3,2)},.6f,null);
        var record=FishNeuralShadow.Latest(id);
        exploreMutations.WriteLine(JsonConvert.SerializeObject(new{elapsed,time,fishId=id,kind,activeAfter=NeuralLivePilot.ActiveAction(f),prediction=record.neuralAction,sequence=record.sequence}));exploreMutations.Flush();
    }
    public static object Measure(FishObservation o,FishBrainContext c,NeuralDecision d,float[] x,int phase)
    {
        bool needs=d.action==3||d.action==5||d.action==6||d.action==7||d.action==8;
        bool valid=!needs||CanonicalTargetResolver.Eligible(x,d.action,d.target);
        bool caps=FishCapabilities.Supports(c.Capabilities,(FishActionType)d.action),locks=c.Restrictions.Allows((FishActionType)d.action);
        if(!valid)invalid++;if(!caps)capabilityViolations++;if(!locks)restrictionViolations++;
        for(int i=0;i<o.Objects.Count;i++){slotPresent[i]++;if(CanonicalTargetResolver.Eligible(x,8,i))slotEligible[i]++;}
        if(d.action==8&&d.target>=0)slotSelected[d.target]++;
        return new{valid,capabilitiesValid=caps,restrictionsValid=locks,objectCount=o.Objects.Count,unavailableFish=o.NearbyFish.Count(f=>!f.Available),locationPilotFixture=phase%8==0||phase%8==7};
    }
    public static void CheckMemory(FishController f)
    {
        var m=f.GetComponent<FishMemoryComponent>();var e=m.Export();memoryChecks++;
        if(e.memories.Count>e.maxMemories||e.relationships.Count>e.maxRelationships||e.recentEvents.Count>FishMemoryRules.ReceiptCapacity)throw new Exception("Unbounded memory/relationship state");
        if(e.memories.Any(x=>x.subjectFishId!=m.OwnerId)||e.memories.Select(x=>x.memoryId).Distinct().Count()!=e.memories.Count)throw new Exception("Invalid memory owner/identity");
        if(e.relationships.Any(x=>x.otherFishId==m.OwnerId||!FishMemoryRules.HasId(x.otherFishId)||!float.IsFinite(x.affinity)||!float.IsFinite(x.familiarity)||!float.IsFinite(x.rivalry)||x.affinity<0||x.affinity>10||x.familiarity<0||x.familiarity>10||x.rivalry<0||x.rivalry>10))throw new Exception("Invalid relationship");
    }
    public static string Status=>JsonConvert.SerializeObject(new{inputSamples,starts,releases,pressed,calm,blocked,invalid,capabilityViolations,restrictionViolations,memoryChecks,slotPresent,slotEligible,slotSelected});
    public static void Close(){input?.Dispose();input=null;mutations?.Dispose();mutations=null;exploreMutations?.Dispose();exploreMutations=null;File.WriteAllText(PlayerPilotCoverageAudit.OutputRoot+"/coverage.json",Status);props.Clear();manager=null;if(sprite!=null)UnityEngine.Object.DestroyImmediate(sprite);sprite=null;}
}

[DefaultExecutionOrder(31000)]
public sealed class PlayerPilotInputRecorder:MonoBehaviour
{
    void LateUpdate(){PlayerPilotCoverage.ReadInput();PlayerFoodCoverage.FrameStress();PlayerInteractionCoverage.FrameStress();}
}
