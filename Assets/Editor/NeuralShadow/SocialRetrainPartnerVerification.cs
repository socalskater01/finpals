using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

public static class SocialRetrainPartnerVerification
{
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run(IReadOnlyList<FishController> fish)
    {
        int checks=0;var passed=new List<string>();Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception("Social test: "+label);checks++;passed.Add(label);};
        var rng=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");
        var states=fish.Select(f=>JsonUtility.ToJson(f.State)).ToArray();var positions=fish.Select(f=>f.transform.position).ToArray();
        var fields=fish.Select(f=>typeof(FishController).GetFields(Fields).ToDictionary(x=>x,x=>x.GetValue(f))).ToArray();
        var memories=fish.Select(f=>f.GetComponent<FishMemoryComponent>().Export()).ToArray();
        var subject=fish[0];var a=subject.GetComponent<FishBrainAgent>();NeuralShadowRecord r=null;string old=null;
        try
        {
            Action reset=()=>{
                NeuralLivePilot.ResetSession();NeuralLivePilot.SocializePilotEnabled=true;NeuralLivePilot.Enabled=true;
                for(int i=0;i<fish.Count;i++)
                {
                    var f=fish[i];f.enabled=true;f.transform.position=new Vector3(i==0?0:i==1?2:i==2?-3:6,0,0);
                    f.State.energy=10;f.State.hunger=0;f.State.stress=0;f.State.social=10;
                    foreach(string name in new[]{"sleepy","resting","courting","playerApproachActive"})typeof(FishController).GetField(name,Fields).SetValue(f,false);
                    typeof(FishController).GetField("scatterTimer",Fields).SetValue(f,0f);typeof(FishController).GetField("path",Fields).SetValue(f,null);typeof(FishController).GetField("chasing",Fields).SetValue(f,null);
                    if(i>0)subject.GetComponent<FishMemoryComponent>().Relationships.Restore(new FishRelationship{otherFishId=f.GetComponent<FishIdentity>().Id,affinity=10,familiarity=10});
                }
                if(r!=null){r.neuralAction=6;r.neuralTarget=0;r.targetId=fish[1].GetComponent<FishIdentity>().Id;r.sequence=a.LastContext.Sequence;r.timestampUnixMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();r.actionProbability=1;r.confidenceReason=NeuralConfidenceReason.None;r.targetValid=true;}
            };
            reset();check(a.EvaluateNow(),"real context available");UnityEngine.Object.FindFirstObjectByType<NeuralShadowDriver>().Poll();r=FishNeuralShadow.Latest(a.Identity.Id);old=JsonUtility.ToJson(r);
            reset();check(NeuralLivePilot.Prepare(subject,out var point)==6&&point==(Vector2)fish[1].transform.position,"valid stable partner admitted");
            var target=typeof(FishController).GetField("target",Fields).GetValue(subject);
            typeof(FishController).GetMethod("Update",Fields).Invoke(subject,null);
            check(subject.transform.position.x>0&&target.Equals(typeof(FishController).GetField("target",Fields).GetValue(subject)),"social movement preserves controller destination");
            check(NeuralLivePilot.Telemetry.frames==1,"social executed once");
            foreach(string flag in new[]{"sleepy","resting","courting","playerApproachActive"})
            {reset();check(NeuralLivePilot.Prepare(subject,out _)==6,"admit before "+flag);typeof(FishController).GetField(flag,Fields).SetValue(subject,true);check(NeuralLivePilot.Prepare(subject,out _)==0&&NeuralLivePilot.ActiveCount==0,"subject priority "+flag);}
            for(int owner=0;owner<2;owner++)foreach(string flag in new[]{"sleepy","resting","courting"})
            {reset();check(NeuralLivePilot.Prepare(subject,out _)==6,"admit for partner/subject flags");typeof(FishController).GetField(flag,Fields).SetValue(fish[owner],true);check(NeuralLivePilot.Prepare(subject,out _)==0,"partner/subject unavailable "+flag);}
            for(int owner=0;owner<2;owner++)for(int mode=0;mode<4;mode++)
            {
                reset();check(NeuralLivePilot.Prepare(subject,out _)==6,"admit before priority stress");
                if(mode==0)fish[owner].State.hunger=10;if(mode==1)fish[owner].State.energy=0;
                if(mode==2)typeof(FishController).GetField("scatterTimer",Fields).SetValue(fish[owner],1f);
                if(mode==3)typeof(FishController).GetField("path",Fields).SetValue(fish[owner],new[]{Vector2.one});
                check(NeuralLivePilot.Prepare(subject,out _)==0,"subject/partner hunger rest fear route");
            }
            reset();check(NeuralLivePilot.Prepare(subject,out _)==6,"start before removal");fish[1].enabled=false;check(NeuralLivePilot.Prepare(subject,out _)==0,"removed partner no replacement");
            reset();r.targetId="missing";check(NeuralLivePilot.Prepare(subject,out _)==0,"unknown ID rejected");
            reset();r.targetId=a.Identity.Id;check(NeuralLivePilot.Prepare(subject,out _)==0,"self target rejected");
            reset();r.actionProbability=.989;check(NeuralLivePilot.Prepare(subject,out _)==0,"confidence gate preserved");
            reset();r.timestampUnixMs-=2000;check(NeuralLivePilot.Prepare(subject,out _)==0,"stale prediction rejected");
            reset();check(NeuralLivePilot.Prepare(subject,out _)==6,"start moving partner");fish[1].transform.position=new Vector3(2.4f,0);check(NeuralLivePilot.Prepare(subject,out point)==6&&point.x==2.4f,"moving target refreshed");
            fish[2].transform.position=new Vector3(-1,0);check(NeuralLivePilot.Prepare(subject,out _)==0,"new equal-utility distance winner withdraws old lease");
            reset();NeuralLivePilot.Prepare(subject,out _);fish[1].transform.position=new Vector3(.5f,0);check(NeuralLivePilot.Prepare(subject,out _)==0&&NeuralLivePilot.Telemetry.completions==1,"arrival completion bounded at partner");
            reset();NeuralLivePilot.Prepare(subject,out _);NeuralLivePilot.SocializePilotEnabled=false;check(NeuralLivePilot.ActiveCount==0,"candidate switch immediate");
            reset();NeuralLivePilot.Prepare(subject,out _);NeuralLivePilot.Enabled=false;check(NeuralLivePilot.ActiveCount==0,"global kill immediate");
            reset();NeuralLivePilot.Prepare(subject,out _);r.neuralAction=0;check(NeuralLivePilot.Prepare(subject,out _)==0,"prediction withdrawal");
            reset();subject.State.energy=7.0001f;check(NeuralLivePilot.Prepare(subject,out _)==6,"admit just above needs buffer");
            subject.State.SpendEnergy(.01f);check(!NeuralLivePilot.RevalidateSocial(subject,out _)&&NeuralLivePilot.ActiveCount==0,"energy crossing vetoed immediately before movement");
            reset();NeuralLivePilot.Prepare(subject,out _);subject.GetComponent<FishMemoryComponent>().Relationships.Restore(new FishRelationship{otherFishId=r.targetId,affinity=5,familiarity=10});
            check(NeuralLivePilot.Prepare(subject,out _)==0,"unequal-utility ranking change withdraws without retargeting");
            reset();NeuralLivePilot.Prepare(subject,out _);subject.GetComponent<FishMemoryComponent>().Relationships.Restore(new FishRelationship{otherFishId=r.targetId,affinity=1,familiarity=1});
            check(!NeuralLivePilot.RevalidateSocial(subject,out _),"weakened relationship withdraws before movement");
            NeuralLivePilot.ResetSession();check(!NeuralLivePilot.SocializePilotEnabled,"default reset controller-owned");
            // Exhaustive raw target ordering with masked partners, utility and distance ties.
            var teacher=new UtilityBehaviorBrain();var method=typeof(UtilityBehaviorBrain).GetMethod("SocialTarget",Fields);var logits=new float[36];
            for(int mask=0;mask<8;mask++)for(int utilities=0;utilities<27;utilities++)for(int distances=0;distances<27;distances++)
            {
                var nearby=Enumerable.Range(0,3).Select(i=>new NearbyFishObservation("partner-"+(2-i),"goldfish",1+(distances/(int)Math.Pow(3,i))%3,FishLifeStage.Adult,(mask&(1<<i))!=0,
                    new FishRelationship{otherFishId="partner-"+(2-i),affinity=(utilities/(int)Math.Pow(3,i))%3*5,familiarity=5})).ToArray();
                var o=FishObservation.FromData(new FishObservationData{fishId="subject",social=10,energy=10,nearbyFish=nearby});var c=new FishBrainContext(o,UtilityTeacherReport.All,1,FishMemoryContext.FromData(null));
                var d=SocializeTieResolver.Resolve(o,new NeuralDecision{action=6,social=2,target=2},logits);int tie=SocializeTieResolver.MaximumTieWinner(o);
                check(d.action==0?!nearby.Any(x=>x.Available):SocializeTieResolver.Eligible(o,d.target),"mask grid valid or abstain");
                if(tie>=0){var expected=(NearbyFishObservation)method.Invoke(teacher,new object[]{o,c});check(o.NearbyFish[d.target].FishId==expected.FishId,"exact teacher utility distance stable-ID tie");}
                else if(SocializeTieResolver.Eligible(o,2))check(d.social==2,"untied learned ranking preserved");
            }
            check(save==PlayerPrefs.GetString("pf_tank_v1","")&&rng.Equals(UnityEngine.Random.state),"save and RNG unchanged");
            File.WriteAllText("TrainingRuns/Phase11L/social-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks,gridCases=5832,syntheticAdmissions=true,passed=passed.Take(70)},Formatting.Indented));
        }
        finally
        {
            NeuralLivePilot.ResetSession();if(old!=null)JsonUtility.FromJsonOverwrite(old,r);
            for(int i=0;i<fish.Count;i++){var f=fish[i];f.enabled=true;JsonUtility.FromJsonOverwrite(states[i],f.State);foreach(var pair in fields[i])pair.Key.SetValue(f,pair.Value);f.transform.position=positions[i];var id=f.GetComponent<FishIdentity>();FishMemoryComponent.Initialize(id).Restore(memories[i],id.Id);}
            UnityEngine.Random.state=rng;
        }
    }
}
