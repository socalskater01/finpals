using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using Finpals.NeuralShadow;

public static class SocialRetrainGateVerification
{
    public static void Run()
    {
        var rng=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");int checks=0;
        Action<bool,string> check=(ok,name)=>{checks++;if(!ok)throw new Exception("Social gate: "+name);};
        Func<float,float,float,float,float,float,FishObservation> observation=(energy,hunger,stress,affinity,familiarity,rivalry)=>FishObservation.FromData(new FishObservationData{
            fishId="subject",social=10,energy=energy,hunger=hunger,stress=stress,
            nearbyFish=new[]{new NearbyFishObservation("partner","goldfish",2,FishLifeStage.Adult,true,
                new FishRelationship{otherFishId="partner",affinity=affinity,familiarity=familiarity,rivalry=rivalry})}});
        check(SocialAdmissionGate.Failure(observation(7,3,2,10,10,0),"partner")==null,"inclusive limits accepted");
        check(SocialAdmissionGate.Failure(null,"partner")!=null,"missing context rejected");
        check(SocialAdmissionGate.Failure(observation(10,0,0,10,10,0),"missing")!=null,"unknown partner rejected");
        foreach(float energy in new[]{0f,6.999f,float.NaN,float.PositiveInfinity})check(SocialAdmissionGate.Failure(observation(energy,0,0,10,10,0),"partner")!=null,"energy fail closed");
        check(SocialAdmissionGate.Failure(observation(10,3.001f,0,10,10,0),"partner")!=null,"hunger buffer");
        check(SocialAdmissionGate.Failure(observation(10,0,2.001f,10,10,0),"partner")!=null,"stress buffer");
        check(SocialAdmissionGate.Failure(observation(10,0,0,3.999f,10,0),"partner")!=null,"weak affinity");
        check(SocialAdmissionGate.Failure(observation(10,0,0,10,3.999f,0),"partner")!=null,"weak familiarity");
        check(SocialAdmissionGate.Failure(observation(10,0,0,10,10,2.001f),"partner")!=null,"rivalry");
        var teacher=new UtilityBehaviorBrain();var encoder=new NeuralFeatureEncoder();var features=new float[398];var logits=new float[36];
        int proposals=0,accepted=0,beforeErrors=0,afterErrors=0,targetErrors=0;var reasons=new Dictionary<string,int>();var examples=new List<object>();
        using(var session=new NeuralInferenceSession("FinpalsNeuralPhase11L/student-social","FinpalsNeuralPhase11L/canonical-weights"))for(int i=0;i<8192;i++)
        {
            int k=i;Func<int,int> take=n=>{int v=k%n;k/=n;return v;};
            int energy=take(4),hunger=take(4),personality=take(4),bonds=take(4),mask=take(8),history=take(4);
            var nearby=Enumerable.Range(0,3).Select(j=>new NearbyFishObservation("partner-"+j,"goldfish",1+j,FishLifeStage.Adult,(mask&(1<<j))!=0,
                new FishRelationship{otherFishId="partner-"+j,affinity=bonds==0?1:bonds==1?10:bonds==2?4+j*3:10-j*3,familiarity=bonds==0?1:10,rivalry=0})).ToArray();
            var o=FishObservation.FromData(new FishObservationData{fishId="subject",timestampUnixMs=1700000000000,persistent=true,species="goldfish",
                energy=new[]{3f,6.9f,7f,10f}[energy],hunger=new[]{0f,3f,3.1f,6f}[hunger],stress=history==3?3:0,
                social=personality==0?3:10,curiosity=personality==2?10:0,bold=personality==3?10:0,trust=history==2?10:0,
                nearbyFish=nearby,player=new PlayerInteractionObservation(true,false,null,Vector2.zero,false,false)});
            var memory=FishMemoryContext.FromData(new[]{new FishMemory{memoryId="controlled",subjectFishId="subject",type=history==1?FishMemoryType.StartledByPlayer:FishMemoryType.SoothedByPlayer,
                category=FishMemoryCategory.Player,valence=history==1?FishMemoryValence.Negative:FishMemoryValence.Positive,importance=8,timestampUnixMs=o.TimestampUnixMs-1000}});
            var c=new FishBrainContext(o,UtilityTeacherReport.All,i,memory);var expected=teacher.Evaluate(o,c);
            encoder.Encode(o,c,features);session.Infer(features,logits);
            var raw=SocializeTieResolver.Resolve(o,session.Resolver.Decode(features,logits),logits);
            var valid=NeuralActionValidityGate.Apply(o,c,features,raw,out _);var confident=NeuralConfidenceGate.Apply(valid,logits,out _,out _,out _);
            // Verify the local utility formula against frozen teacher scores on every case.
            var socialScore=teacher.LastEvaluation.Candidates.First(t=>t.Action==FishActionType.Socialize);
            var exploreScore=teacher.LastEvaluation.Candidates.First(t=>t.Action==FishActionType.Explore);
            if(socialScore.Eligible&&exploreScore.Eligible)
            {
                int selected=Array.FindIndex(nearby,f=>f.FishId==((NearbyFishObservation)typeof(UtilityBehaviorBrain).GetMethod("SocialTarget",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(teacher,new object[]{o,c})).FishId);
                check(Math.Abs(SocialAdmissionGate.ExploreMargin(o,selected)-(socialScore.Score-exploreScore.Score))<.000001f,"local score matches frozen teacher formula");
            }
            if(confident.action==6)
            {
                proposals++;string id=o.NearbyFish[confident.target].FishId;bool error=expected.Action!=FishActionType.Socialize||expected.TargetFishId!=id;
                if(error)beforeErrors++;string reason=SocialAdmissionGate.Failure(o,id);
                if(reason==null)
                {
                    accepted++;if(error){afterErrors++;if(expected.Action==FishActionType.Socialize)targetErrors++;if(examples.Count<20)examples.Add(new{i,expected=expected.Action.ToString(),expected.TargetFishId,selected=id,margin=teacher.LastEvaluation.Margin,quality=teacher.LastEvaluation.Quality.ToString()});}
                    check(NeuralActionValidityGate.Validate(o,c,features,confident)==NeuralGateReason.None,"valid retained pair");
                }
                else {if(!reasons.ContainsKey(reason))reasons[reason]=0;reasons[reason]++;}
            }
            checks++;
        }
        check(proposals>0&&accepted>0,"nonzero candidate coverage");
        check(rng.Equals(UnityEngine.Random.state)&&save==PlayerPrefs.GetString("pf_tank_v1",""),"no save/RNG changes");
        File.WriteAllText("TrainingRuns/Phase11L/social-gate-safety.json",JsonConvert.SerializeObject(new{status="PASS",checks,cases=8192,proposals,accepted,beforeErrors,afterErrors,targetErrors,reasons,examples},Formatting.Indented));
    }
}
