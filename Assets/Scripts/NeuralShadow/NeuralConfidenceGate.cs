using System;

namespace Finpals.NeuralShadow
{
    public enum NeuralConfidenceReason { None, NotActionable, LowConfidence, InvalidScores }

    // Experimental shadow retention gate. This score is NOT calibrated correctness.
    // Threshold fixed using Phase 10I only, before the Phase 10J prospective soak.
    // No teacher inputs, mutable state, subscriptions, target selection or execution.
    public static class NeuralConfidenceGate
    {
        public const double MinimumActionProbability=0.99;
        public static NeuralDecision Apply(NeuralDecision valid, float[] logits,
            out NeuralConfidenceReason reason, out double probability, out double probabilityMargin)
        {
            probability=probabilityMargin=0;
            if(valid.action==0){reason=NeuralConfidenceReason.NotActionable;valid.target=-1;return valid;}
            reason=NeuralConfidenceReason.InvalidScores;
            if(valid.action<1 || valid.action>8 || logits==null || logits.Length!=36)return Abstain(valid);
            double maximum=double.NegativeInfinity;
            for(int i=0;i<9;i++)
            {
                if(!float.IsFinite(logits[i]))return Abstain(valid);
                maximum=Math.Max(maximum,logits[i]);
            }
            double total=0,other=0;
            for(int i=0;i<9;i++)
            {
                double score=Math.Exp((double)logits[i]-maximum);total+=score;
                if(i!=valid.action)other=Math.Max(other,score);
            }
            probability=Math.Exp((double)logits[valid.action]-maximum)/total;
            probabilityMargin=probability-other/total;
            reason=probability>=MinimumActionProbability?NeuralConfidenceReason.None:NeuralConfidenceReason.LowConfidence;
            return reason==NeuralConfidenceReason.None?valid:Abstain(valid);
        }
        static NeuralDecision Abstain(NeuralDecision d){d.action=0;d.target=-1;return d;}
    }
}
