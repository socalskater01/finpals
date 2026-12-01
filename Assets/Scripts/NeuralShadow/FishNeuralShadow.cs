using System;
using System.Diagnostics;
using UnityEngine;
using Unity.Profiling;

namespace Finpals.NeuralShadow
{
    [Serializable] public sealed class NeuralShadowRecord
    {
        public string fishId,targetId,teacherTargetId,currentTargetId,existingBehavior;
        public long sequence,timestampUnixMs;
        public int rawNeuralAction,rawNeuralTarget,validityAction,validityTarget;
        public int confidenceAction,confidenceTarget;
        public NeuralEligibilityReason eligibilityReason;
        public NeuralConfidenceReason confidenceReason;
        public double actionProbability,actionProbabilityMargin;
        public bool confidenceActivated,acceptedForShadowControl;
        public NeuralGateReason gateReason;
        public bool gateActivated;
        public int neuralAction,neuralTarget,teacherAction,currentAction;
        public bool teacherActionMatch,teacherTargetMatch,currentActionMatch,allowedByCapabilities,allowedByRestrictions,targetValid;
        public double inferenceMs,decodeMs,totalMs;
        public long managedBytes;
    }
    [Serializable] public sealed class NeuralShadowTelemetry
    {
        public long eligibilityFallbacks;
        public long[] rawByAction=new long[9],acceptedByAction=new long[9],disagreementsByAction=new long[9],invalidByAction=new long[9];
        public long gateActivations,confidenceFallbacks,acceptedActions,acceptedActionMatches,acceptedPairMatches,invalidAcceptedPairs;
        public long attempts,succeeded,failures,skipped,teacherActionMatches,teacherTargetMatches,canonicalFallbacks;
        public double initializationMs,totalInferenceMs,maxInferenceMs,totalObservationMs,maxObservationMs;
        public long managedBytes,maxManagedBytes;
        public long firstTimestampUnixMs,lastTimestampUnixMs;
        public double frequencyHz;
        public string allocationMeasurement="Unity GC Allocated In Frame live-counter delta during synchronous observation; all-thread managed bytes, -1 when unavailable; excludes native allocations";
        public string lastFailure;
    }
    public static class FishNeuralShadow
    {
        // No action executor, proposal injection, gameplay references or persistent writes.
        const int Capacity=1024;
        static readonly NeuralShadowRecord[] records=new NeuralShadowRecord[Capacity];
        static readonly float[] features=new float[398],outputs=new float[36];
        static readonly NeuralFeatureEncoder encoder=new NeuralFeatureEncoder();
        static NeuralInferenceSession session;
        static UtilityBehaviorBrain teacher;
        static int count,cursor;
        static bool unavailable;
        static ProfilerRecorder allocationCounter;
#if UNITY_EDITOR
        static bool failNext;
#endif
        public static NeuralShadowTelemetry Telemetry { get; private set; }=new NeuralShadowTelemetry();
        public static int RecordCount=>count;
        public static bool Available=>session!=null&&!unavailable;
        public static bool Enabled { get; set; }=true;
        // Read-only lookup; the opt-in pilot independently revalidates runtime state.
        public static NeuralShadowRecord Latest(string fishId)
        {
            for(int i=0;i<count;i++) { var r=records[(cursor-1-i+Capacity)%Capacity]; if(r.fishId==fishId)return r; }
            return null;
        }
        public static NeuralShadowRecord[] Snapshot()
        {
            var result=new NeuralShadowRecord[count];
            for(int i=0;i<count;i++)result[i]=records[(cursor-count+i+Capacity)%Capacity];return result;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetSession()
        {
            Shutdown();Array.Clear(records,0,Capacity);count=cursor=0;unavailable=false;Enabled=true;teacher=null;Telemetry=new NeuralShadowTelemetry();
#if UNITY_EDITOR
            failNext=false;
#endif
            Application.quitting-=Shutdown;Application.quitting+=Shutdown;
        }
        public static void Shutdown()
        {
            try { session?.Dispose(); } catch(Exception e) { Telemetry.lastFailure="Dispose: "+e.Message; } finally { session=null;allocationCounter.Dispose(); }
        }
        static double Elapsed(long start)=>(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
        static string TargetId(FishObservation o,NeuralDecision d)
        {
            if(d.target<0)return "";
            if(d.action==6)return o.NearbyFish[d.target].FishId;
            if(d.action==7||d.action==8)return o.Objects[d.target].RuntimeId;
            return d.action==3?"food:0":d.action==5?"player:0":"";
        }
        static string TargetId(FishActionProposal p)=>p.TargetType==FishTargetType.Fish?p.TargetFishId:p.TargetObject?.RuntimeId??(p.TargetType==FishTargetType.Food?"food:0":p.TargetType==FishTargetType.Player?"player:0":"");
        // Called ONLY for an accepted FishBrainAgent snapshot. Exceptions never cross this boundary.
        public static void Observe(FishObservation o,FishBrainContext c,FishActionProposal current)
        {
            if(!Application.isPlaying||!Enabled)return;
            if(unavailable){Telemetry.skipped++;return;}
            long begin=Stopwatch.GetTimestamp(),allocated=-1;Telemetry.attempts++;
            try
            {
#if UNITY_EDITOR
                if(failNext){failNext=false;throw new InvalidOperationException("Injected inference failure for verification");}
#endif
                if(!allocationCounter.Valid)
                {
                    try { allocationCounter=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1); }
                    catch { /* Counter unavailable in some release players; inference remains usable. */ }
                }
                if(allocationCounter.Valid)allocated=allocationCounter.CurrentValue;
                if(session==null){long init=Stopwatch.GetTimestamp();session=new NeuralInferenceSession();Telemetry.initializationMs=Elapsed(init);}
                encoder.Encode(o,c,features);
                long infer=Stopwatch.GetTimestamp();session.Infer(features,outputs);double inferenceMs=Elapsed(infer);
                long decode=Stopwatch.GetTimestamp();var raw=SocializeTieResolver.Resolve(o,session.Resolver.Decode(features,outputs),outputs);
                var valid=NeuralActionValidityGate.Apply(o,c,features,raw,out var gateReason);
                var confident=NeuralConfidenceGate.Apply(valid,outputs,out var confidenceReason,out double probability,out double probabilityMargin);
                var decision=NeuralLiveEligibility.Apply(confident,out var eligibilityReason);double decodeMs=Elapsed(decode);
                if(teacher==null)teacher=new UtilityBehaviorBrain();var expected=teacher.Evaluate(o,c);
                string targetId=TargetId(o,decision),teacherId=TargetId(expected);
                var record=new NeuralShadowRecord {confidenceAction=confident.action,confidenceTarget=confident.target,eligibilityReason=eligibilityReason,validityAction=valid.action,validityTarget=valid.target,confidenceReason=confidenceReason,actionProbability=probability,actionProbabilityMargin=probabilityMargin,confidenceActivated=confidenceReason==NeuralConfidenceReason.LowConfidence||confidenceReason==NeuralConfidenceReason.InvalidScores,acceptedForShadowControl=decision.action!=0,rawNeuralAction=raw.action,rawNeuralTarget=raw.target,gateReason=gateReason,gateActivated=gateReason!=NeuralGateReason.None,fishId=o.FishId,sequence=c.Sequence,timestampUnixMs=o.TimestampUnixMs,neuralAction=decision.action,neuralTarget=decision.target,targetId=targetId,
                    teacherAction=(int)expected.Action,teacherTargetId=teacherId,currentAction=(int)current.Action,currentTargetId=TargetId(current),existingBehavior=FishBehaviorComparison.Classify(o).ToString(),
                    teacherActionMatch=decision.action==(int)expected.Action,teacherTargetMatch=decision.action==(int)expected.Action&&targetId==teacherId,currentActionMatch=decision.action==(int)current.Action,
                    allowedByCapabilities=FishCapabilities.Supports(c.Capabilities,(FishActionType)decision.action),allowedByRestrictions=c.Restrictions.Allows((FishActionType)decision.action),
                    targetValid=NeuralActionValidityGate.Validate(o,c,features,decision)==NeuralGateReason.None,inferenceMs=inferenceMs,decodeMs=decodeMs};
                record.managedBytes=allocated>=0?Math.Max(0,allocationCounter.CurrentValue-allocated):-1;record.totalMs=Elapsed(begin);
                records[cursor]=record;cursor=(cursor+1)%Capacity;count=Math.Min(Capacity,count+1);
                Telemetry.succeeded++;if(raw.action>=0 && raw.action<9)Telemetry.rawByAction[raw.action]++;
                if(eligibilityReason==NeuralEligibilityReason.SocializeShadowOnly || eligibilityReason==NeuralEligibilityReason.UnsupportedAction)Telemetry.eligibilityFallbacks++;
                if(record.acceptedForShadowControl){Telemetry.acceptedByAction[decision.action]++;if(!record.teacherTargetMatch)Telemetry.disagreementsByAction[decision.action]++;if(!record.targetValid)Telemetry.invalidByAction[decision.action]++;}if(record.confidenceActivated)Telemetry.confidenceFallbacks++;
                if(record.acceptedForShadowControl){Telemetry.acceptedActions++;if(record.teacherActionMatch)Telemetry.acceptedActionMatches++;if(record.teacherTargetMatch)Telemetry.acceptedPairMatches++;if(!record.targetValid)Telemetry.invalidAcceptedPairs++;}if(record.gateActivated)Telemetry.gateActivations++;if(record.teacherActionMatch)Telemetry.teacherActionMatches++;if(record.teacherTargetMatch)Telemetry.teacherTargetMatches++;
                Telemetry.canonicalFallbacks=session.Resolver.Fallbacks;Telemetry.totalInferenceMs+=inferenceMs;Telemetry.maxInferenceMs=Math.Max(Telemetry.maxInferenceMs,inferenceMs);
                Telemetry.totalObservationMs+=record.totalMs;Telemetry.maxObservationMs=Math.Max(Telemetry.maxObservationMs,record.totalMs);
                if(record.managedBytes>=0){if(Telemetry.managedBytes>=0)Telemetry.managedBytes+=record.managedBytes;Telemetry.maxManagedBytes=Math.Max(Telemetry.maxManagedBytes,record.managedBytes);}else Telemetry.managedBytes=-1;
                if(Telemetry.succeeded==1)Telemetry.firstTimestampUnixMs=o.TimestampUnixMs;Telemetry.lastTimestampUnixMs=o.TimestampUnixMs;
                long elapsed=Telemetry.lastTimestampUnixMs-Telemetry.firstTimestampUnixMs;Telemetry.frequencyHz=elapsed>0?(Telemetry.succeeded-1)*1000.0/elapsed:0;
            }
            catch(Exception e)
            {
                Telemetry.failures++;Telemetry.lastFailure=e.GetType().Name+": "+e.Message;unavailable=true;Shutdown();
                // Circuit breaker until next session/reset, without repeated Console spam.
            }
        }
#if UNITY_EDITOR
        public static void FailNextInferenceForVerification() { failNext=true; }
#endif
    }
}
