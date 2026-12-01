using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using Finpals.Training;
using Finpals.TrainingV11;
using Finpals.Pilot;

// Detached inputs only. Frozen Teacher 1.0 supplies every label; no Unity RNG.
[InitializeOnLoad] public static class SocialSupplementGenerator
{
    const string Root="TrainingRuns/Phase10F";
    const int Groups=6000, Variants=4;
    static StreamWriter writer; static int index; static string status="Idle";
    public static string Status=>status;
    static SocialSupplementGenerator(){AssemblyReloadEvents.beforeAssemblyReload-=Stop;AssemblyReloadEvents.beforeAssemblyReload+=Stop;}
    static void Stop(){writer?.Dispose();writer=null;EditorApplication.update-=Tick;}
    public static void Begin()
    {
        if(writer!=null||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle editor required");
        UtilityTeacherFreeze.Verify();
        if(File.Exists(Root+"/supplement.jsonl"))throw new InvalidOperationException("Do not overwrite supplement");
        writer=new StreamWriter(Root+"/supplement.jsonl");index=0;status="Running";EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try {
            for(int n=0;n<64&&index<Groups*Variants;n++,index++){
                int group=index/Variants, variant=index%Variants, family=group%5;
                var random=new FishPilotStates.Rng(10102061u,group);
                var s=FishPilotStates.Build(group,10102062u);s.versions=TrainingContractV11.Binding();
                s.metadata.sampleId="social-supp-"+index;s.metadata.source="Phase10F-detached-supplement";s.metadata.scenario="family-"+family;
                var o=s.input.observation;s.input.capabilityBits=255;
                s.input.restrictions=new TrainingRestrictions {interruptible=1};
                o.flags=new int[6];o.lastAction=1;o.food=new TrainingPoint();o.player=new TrainingPlayer();
                o.stats[0]=random.Range(0,3);o.stats[1]=random.Range(6,10);o.stats[2]=random.Range(0,2);
                o.stats[5]=random.Range(6,10);o.stats[3]=random.Range(0,5);o.stats[4]=random.Range(0,5);
                if(family==4){o.stats[5]=random.Range(2,9);o.stats[3]=random.Range(3,9);o.stats[1]=random.Range(2,8);}
                o.stats[3]=Math.Max(0,Math.Min(10,o.stats[3]+(variant-1.5f)*0.04f));
                float affinity=group%3==0?10:random.Range(7,10), familiarity=group%2==0?10:random.Range(7,10);
                float distance=random.Range(.1f,2);int availableBits=family==3?group/5%8:7;
                for(int slot=0;slot<3;slot++){
                    distance+=family==1?(.001f+random.Range(0,.03f)):random.Range(.1f,3);
                    string id="partner-"+slot;
                    o.nearbyFish[slot]=new TrainingNearbyFish {mask=1,fishId=id,species=1+random.Int(11),lifeStage=2,available=(availableBits>>slot)&1,distance=distance,
                        relationship=new TrainingRelationship {mask=1,otherFishId=id,affinity=affinity,familiarity=familiarity,rivalry=0}};
                    if(family==2&&slot==group%3)o.nearbyFish[slot].relationship.rivalry=random.Range(6,10);
                    if(family==1&&slot<group/5%3)o.nearbyFish[slot].available=0;
                }
                s.input.brainContext.nearestRelationship=o.nearbyFish[0].relationship;
                TrainingContractV11.CheckInput(s);
                FishTrainingTeacherBridge.Replay(s,out s.acceptedTeacherProposal,out s.analysis);
                TrainingContractV11.RequireValid(s);
                var x=CanonicalFeatureEncoder.Encode(s).Values;var bytes=new byte[x.Length*4];Buffer.BlockCopy(x,0,bytes,0,bytes.Length);
                // Episode/variant siblings always stay in one split. No held-out live data used.
                int bucket=(group/5)%10, split=bucket<8?0:bucket==8?1:2;
                writer.WriteLine(JsonConvert.SerializeObject(new {group,variant,family,split,features=Convert.ToBase64String(bytes),action=(int)s.acceptedTeacherProposal.action,target=s.acceptedTeacherProposal.targetIndex,quality=(int)s.analysis.teacherQuality,margin=s.analysis.utilityMargin}));
            }
            status="Generated "+index+" / "+Groups*Variants;
            if(index==Groups*Variants){Stop();status="PASS: "+index+" teacher-validated samples";File.WriteAllText(Root+"/generation-status.txt",status);}
        }catch(Exception e){status="FAILED: "+e;Stop();File.WriteAllText(Root+"/generation-status.txt",status);}
    }
}
