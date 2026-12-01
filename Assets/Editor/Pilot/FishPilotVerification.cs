using System;
using System.Linq;
using System.IO;
using Newtonsoft.Json;
using Finpals.Training;
using UnityEngine;
using UnityEditor;

namespace Finpals.Pilot
{
    public static class FishPilotVerification
    {
        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Run in idle Edit mode");
            UtilityTeacherFreeze.Verify();int checks=0;Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception(name);checks++;};var rng=UnityEngine.Random.state;string save=PlayerPrefs.GetString("pf_tank_v1","");
            for(int i=0;i<200;i++)
            {
                var s=FishPilotStates.Build(i);string input=JsonConvert.SerializeObject(s.input);FishTrainingValidator.CheckInput(s);check(true,"raw input");
                FishTrainingTeacherBridge.Replay(s,out s.acceptedTeacherProposal,out s.analysis);FishTrainingValidator.RequireValid(s);check(true,"label replay");
                check(JsonConvert.SerializeObject(s.input)==input,"teacher did not feed output back into input");
                var same=FishPilotStates.Build(i);FishTrainingTeacherBridge.Replay(same,out same.acceptedTeacherProposal,out same.analysis);
                check(FishTrainingJson.Serialize(same)==FishTrainingJson.Serialize(s),"deterministic full record");
                var features=FishTrainingEncoder.Encode(s);check(features.Values.Length==398,"feature length");check(FishTrainingEncoder.Fingerprint(s)==FishTrainingEncoder.Fingerprint(same),"deterministic fingerprint");
                // Internal pure encoder is used deliberately here: poisoned output/analysis
                // metadata must not reach model inputs, regardless of record validity.
                s.analysis.winnerUtility=0.987654f;s.analysis.runnerUpUtility=0.123456f;s.analysis.utilityMargin=0.864198f;s.analysis.teacherQuality=TrainingQuality.Ambiguous;
                s.acceptedTeacherProposal.action=TrainingAction.Flee;s.metadata.sampleId="LEAK-SENTINEL";s.metadata.observedAtUnixMs+=5000;s.versions.teacher="LEAK-SENTINEL";
                check(FishTrainingEncoder.EncodeInput(s.input).Values.SequenceEqual(features.Values),"label/quality/utility/absolute metadata excluded");
                var other=FishPilotStates.Build(i,FishPilotStates.Seed+1);check(!FishTrainingEncoder.EncodeInput(other.input).Values.SequenceEqual(features.Values),"different seed changes inputs");
            }
            var names=FishTrainingEncoder.EncodeInput(FishPilotStates.Build(0).input).Names;
            check(!names.Any(x=>new[]{"winnerUtility","runnerUpUtility","utilityMargin","teacherQuality","sampleId","fishId","requestId","timestamp","teacherVersion","acceptedTeacherProposal"}.Any(b=>x.IndexOf(b,StringComparison.OrdinalIgnoreCase)>=0)),"feature-name leakage audit");
            // lastAction, lock and continuingAction are pre-existing controller state,
            // not teacher labels; Build has no access to the teacher or proposal outputs.
            string source=File.ReadAllText("Assets/Editor/Pilot/FishPilotStates.cs");check(!source.Contains("UtilityBehaviorBrain")&&!source.Contains("Replay(")&&!source.Contains("acceptedTeacherProposal"),"input builder cannot consult final labels");
            check(PlayerPrefs.GetString("pf_tank_v1","")==save,"save unchanged");check(UnityEngine.Random.state.Equals(rng),"Unity RNG unchanged");UtilityTeacherFreeze.Verify();
            return "PASS: "+checks+" pilot generation/seed/input-first/leakage checks; 200 detached construction cases, no output collection; frozen teacher, save and gameplay RNG unchanged.";
        }
    }
}
