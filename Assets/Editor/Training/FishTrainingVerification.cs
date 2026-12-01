using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Finpals.Training
{
    public static class FishTrainingVerification
    {
        static FishTrainingSample Copy(FishTrainingSample s)=>JsonConvert.DeserializeObject<FishTrainingSample>(JsonConvert.SerializeObject(s));
        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Run in idle Edit mode.");
            UtilityTeacherFreeze.Verify();int checks=0;Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Training contract: "+name);checks++;};
            var rng=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");
            var samples=FishTrainingGoldenSamples.Build();var counts=new TrainingDistribution();
            var fingerprints=File.ReadAllLines(FishTrainingGoldenSamples.DirectoryPath+"/golden-fingerprints.tsv").Skip(1).Select(x=>x.Split('\t')).ToDictionary(x=>x[0],x=>x.Last());
            string[] layout=File.ReadAllLines(FishTrainingGoldenSamples.DirectoryPath+"/feature-layout.tsv").Skip(1).Select(x=>x.Split('\t')[1]).ToArray();
            foreach(var s in samples)
            {
                string json=FishTrainingJson.Serialize(s);var round=FishTrainingJson.Deserialize(json);var features=FishTrainingEncoder.Encode(s);string fingerprint=FishTrainingEncoder.Fingerprint(s);
                check(json==FishTrainingJson.Serialize(round),"canonical roundtrip");
                check(json==File.ReadAllText(FishTrainingGoldenSamples.DirectoryPath+"/"+s.metadata.scenario+".json").Trim(),"golden serialized reference "+s.metadata.scenario);
                check(fingerprint==fingerprints[s.metadata.scenario],"golden fingerprint "+s.metadata.scenario);check(features.Names.SequenceEqual(layout),"fixed feature order");check(features.Names.Distinct().Count()==features.Names.Length,"unique feature names");
                foreach(float f in features.Values)check(float.IsFinite(f)&&f>=-1&&f<=1,"bounded normalized feature");
                for(int i=0;i<10;i++)
                {
                    var replay=Copy(s);FishTrainingGoldenSamples.Label(replay);
                    check(FishTrainingEncoder.Encode(replay).Values.SequenceEqual(features.Values),"repeated encoded input");check(FishTrainingEncoder.Fingerprint(replay)==fingerprint,"repeated fingerprint");check(FishTrainingJson.Serialize(replay)==json,"repeated teacher semantic label");
                }
                var shifted=Copy(s);shifted.metadata.observedAtUnixMs+=1000;shifted.metadata.acceptedAtUnixMs+=1000;shifted.acceptedTeacherProposal.createdAtUnixMs+=1000;shifted.metadata.sampleId="different-sample";shifted.metadata.notes="metadata only";
                check(FishTrainingEncoder.Fingerprint(shifted)==fingerprint,"absolute clock/sample metadata excluded");
                counts.Observe(s);
            }
            foreach(TrainingAction a in Enum.GetValues(typeof(TrainingAction)))check(counts.ActionCount(a)==(a==TrainingAction.Abstain?2:1),"all nine labels counted "+a);
            check(Enumerable.Range(0,3).Sum(i=>counts.QualityCount((TrainingQuality)i))==10,"quality counts only");
            Action<int,Action<FishTrainingSample>,string> reject=(index,mutate,name)=>{var s=Copy(samples[index]);mutate(s);check(FishTrainingValidator.Validate(s).Length>0,"reject "+name);};
            reject(0,s=>s.versions.teacher="other","teacher");
            foreach(var property in JObject.FromObject(new TrainingSchemaBinding()).Properties().Select(p=>p.Name))
            {var t=JObject.FromObject(samples[0]);t["versions"][property]="other";check(FishTrainingValidator.Validate(t.ToObject<FishTrainingSample>()).Length>0,"schema "+property);}
            reject(0,s=>s.input.observation.stats[0]=float.NaN,"NaN");reject(0,s=>s.input.observation.stats[1]=float.PositiveInfinity,"Infinity");reject(0,s=>s.input.observation.stats[2]=11,"range");
            reject(0,s=>s.input.observation.stats=null,"missing array");reject(0,s=>s.input.observation.objects=new TrainingObject[13],"oversized array");reject(0,s=>s.input.observation.nearbyFish[0]=null,"null slot");
            reject(0,s=>s.input.observation.food.mask=2,"mask");reject(0,s=>s.input.observation.food.mask=0,"hidden target");reject(0,s=>s.input.observation.objects[0].x=float.NaN,"masked NaN");
            reject(0,s=>s.input.observation.food.distance=9,"geometry");reject(0,s=>s.acceptedTeacherProposal.targetIndex=1,"food slot");reject(0,s=>s.acceptedTeacherProposal.target=TrainingTarget.None,"missing target");
            reject(0,s=>s.input.capabilityBits&=~4,"capability");reject(0,s=>s.input.capabilityBits=1<<20,"unknown capability");reject(0,s=>s.input.restrictions.interruptible=0,"restriction");
            reject(0,s=>s.metadata.acceptedAtUnixMs+=4001,"stale");reject(0,s=>s.acceptedTeacherProposal.subjectFishId="other","subject");reject(0,s=>s.acceptedTeacherProposal.requestId=Guid.Empty.ToString(),"request");reject(0,s=>s.acceptedTeacherProposal.sequence++,"sequence");
            reject(3,s=>s.input.observation.nearbyFish[1]=s.input.observation.nearbyFish[0],"duplicate fish");reject(3,s=>s.input.observation.nearbyFish[0].available=0,"unavailable target");reject(3,s=>s.acceptedTeacherProposal.targetIndex=2,"empty fish target");
            reject(3,s=>s.input.observation.nearbyFish[0].relationship.otherFishId="other","relationship ID");reject(3,s=>s.input.observation.nearbyFish[0].relationship.affinity=11,"relationship range");
            reject(4,s=>s.input.observation.objects[1]=s.input.observation.objects[0],"duplicate object");reject(4,s=>s.input.observation.objects[0].interactable=0,"unavailable object");reject(4,s=>s.input.observation.objects[0].category=7,"wrong typed target");
            reject(6,s=>s.input.observation.player.present=0,"player consistency");reject(6,s=>s.input.observation.player.recentlyStartled=1,"player target eligibility");
            reject(7,s=>s.input.brainContext.memories[0].ageMs=-1,"future memory");reject(7,s=>s.input.brainContext.memories[0].subjectFishId="other","memory subject");reject(7,s=>s.input.brainContext.memories[0].valence=1,"memory semantics");reject(7,s=>s.input.brainContext.memories[1]=s.input.brainContext.memories[0],"memory duplicate");
            reject(7,s=>{s.input.brainContext.memories[1]=JsonConvert.DeserializeObject<TrainingMemory>(JsonConvert.SerializeObject(s.input.brainContext.memories[0]));s.input.brainContext.memories[1].memoryId="aaa";},"memory ordering");
            reject(3,s=>s.input.observation.nearbyFish[0].fishId=s.input.observation.fishId,"self fish");
            reject(4,s=>{s.input.observation.objects[1]=s.input.observation.objects[0];s.input.observation.objects[0]=new TrainingObject();},"non-prefix padding");
            reject(0,s=>s.analysis.winnerUtility=float.NaN,"quality NaN");reject(0,s=>s.analysis.teacherQuality=TrainingQuality.Ambiguous,"quality replay");reject(0,s=>s.acceptedTeacherProposal.action=TrainingAction.Explore,"wrong teacher label");
            foreach(string malformed in new[]{"{}","null",FishTrainingJson.Serialize(samples[0]).Replace("\"hungerToEat\":6.0","\"hungerToEat\":\"6\""),"{\"input\":0,\"input\":1}"})
            {bool failed=false;try{FishTrainingJson.Deserialize(malformed);}catch(Exception){failed=true;}check(failed,"strict JSON rejection");}
            var missing=JObject.Parse(FishTrainingJson.Serialize(samples[0]));((JObject)missing["metadata"]).Remove("notes");bool missingRejected=false;try{FishTrainingJson.Deserialize(missing.ToString());}catch(Exception){missingRejected=true;}check(missingRejected,"required fields");
            var zero=Copy(samples[0]);zero.input.observation.food.x=zero.input.observation.food.distance=0;FishTrainingGoldenSamples.Label(zero);
            var absent=Copy(zero);absent.input.observation.food=new TrainingPoint();FishTrainingGoldenSamples.Label(absent);check(FishTrainingEncoder.Fingerprint(zero)!=FishTrainingEncoder.Fingerprint(absent),"valid zero vs absent");
            var fzero=FishTrainingEncoder.Encode(zero);check(fzero.Values[Array.IndexOf(fzero.Names,"food.mask")]==1&&fzero.Values[Array.IndexOf(fzero.Names,"food.distance")]==0,"zero mask encoding");
            var food=FishTrainingEncoder.Encode(samples[0]);check(food.Values[Array.IndexOf(food.Names,"hunger")]==1&&food.Values[Array.IndexOf(food.Names,"food.distance")]==1f/11f,"normalization endpoints");
            var withoutMemory=Copy(samples[7]);withoutMemory.input.brainContext.memories[0]=new TrainingMemory();FishTrainingGoldenSamples.Label(withoutMemory);check(withoutMemory.acceptedTeacherProposal.action==TrainingAction.ApproachPlayer,"negative memory changes marginal player choice");
            var older=Copy(samples[7]);older.input.brainContext.memories[0].ageMs=120000;FishTrainingGoldenSamples.Label(older);var oldFeatures=FishTrainingEncoder.Encode(older);check(oldFeatures.Values[Array.IndexOf(oldFeatures.Names,"memory[0].age")]==0.5f,"relative age normalization");check(FishTrainingEncoder.Fingerprint(older)!=FishTrainingEncoder.Fingerprint(samples[7]),"relative age is an intentional feature");
            var renamed=Copy(samples[7]);renamed.input.observation.fishId="another-subject";renamed.input.brainContext.memories[0].subjectFishId="another-subject";renamed.input.brainContext.memories[0].memoryId="another-memory-id";FishTrainingGoldenSamples.Label(renamed);check(FishTrainingEncoder.Fingerprint(renamed)==FishTrainingEncoder.Fingerprint(samples[7]),"identity strings excluded from features");
            var negativePosition=Copy(samples[0]);negativePosition.input.observation.position[0]=-10;negativePosition.input.observation.food.x=-9;FishTrainingGoldenSamples.Label(negativePosition);var negativeFeatures=FishTrainingEncoder.Encode(negativePosition);check(negativeFeatures.Values[Array.IndexOf(negativeFeatures.Names,"position.x")]==-0.001f,"signed coordinate normalization");
            var social=Copy(samples[3]);social.input.observation.nearbyFish[1]=social.input.observation.nearbyFish[0];social.input.observation.nearbyFish[1].distance=2;social.input.observation.nearbyFish[0]=new TrainingNearbyFish {mask=1,fishId="near-unbonded",species=1,lifeStage=2,distance=1,available=1};social.input.brainContext.nearestRelationship=new TrainingRelationship();FishTrainingGoldenSamples.Label(social);check(social.acceptedTeacherProposal.targetIndex==1,"social target slot one");
            var obj=Copy(samples[4]);obj.input.observation.objects[4]=obj.input.observation.objects[0];for(int i=0;i<4;i++)obj.input.observation.objects[i]=new TrainingObject {mask=1,objectId="blocked-"+i,category=7,x=i*0.1f,distance=i*0.1f};FishTrainingGoldenSamples.Label(obj);check(obj.acceptedTeacherProposal.targetIndex==4,"object target slot four");
            check(PlayerPrefs.GetString("pf_tank_v1","")==save,"player save unchanged");check(UnityEngine.Random.state.Equals(rng),"gameplay RNG unchanged");UtilityTeacherFreeze.Verify();check(true,"frozen source/settings/vocabulary hashes unchanged");
            return "PASS: "+checks+" training contract checks; 10 golden samples; "+layout.Length+" features; all nine actions; deterministic JSON/encoding/fingerprint/teacher replay; save/RNG unchanged.";
        }
        [MenuItem("Tools/Tiny Tides/Verify Training Contract")]
        static void Menu()=>Debug.Log(Run());
    }
}
