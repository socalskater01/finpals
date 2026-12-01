using System;

namespace Finpals.NeuralShadow
{
    // Shadow post-processing only. Teacher 1.0's exact maximum-utility tie rule;
    // never a fuzzy score band, policy replacement, or gameplay executor.
    public static class SocializeTieResolver
    {
        static float N(float v) => FishUtilitySettings.Weight(v / 10f);
        public static bool Eligible(FishObservation o, int slot)
        {
            if (slot < 0 || slot >= o.NearbyFish.Count) return false;
            var f = o.NearbyFish[slot];
            return f.Available && FishMemoryRules.HasId(f.FishId) && f.FishId != o.FishId;
        }
        public static float Utility(FishObservation o, int slot)
        {
            var f = o.NearbyFish[slot]; var r = f.Relationship;
            if (r == null || r.otherFishId != f.FishId) return 0f;
            // Identical float operations/order to frozen UtilityBehaviorBrain.SocialTarget.
            return .35f * N(o.Social) * N(r.affinity) + .15f * N(o.Social) * N(r.familiarity) - .5f * N(r.rivalry);
        }
        public static int MaximumTieWinner(FishObservation o)
        {
            int winner = -1, ties = 0; float top = float.NegativeInfinity;
            for (int i = 0; i < o.NearbyFish.Count; i++)
            {
                if (!Eligible(o, i)) continue;
                float score = Utility(o, i);
                if (score > top) { top = score; winner = i; ties = 1; }
                else if (score == top)
                {
                    ties++;
                    var next = o.NearbyFish[i]; var best = o.NearbyFish[winner];
                    if (next.Distance < best.Distance || (next.Distance == best.Distance && StringComparer.Ordinal.Compare(next.FishId, best.FishId) < 0)) winner = i;
                }
            }
            return ties >= 2 ? winner : -1;
        }
        public static NeuralDecision Resolve(FishObservation o, NeuralDecision decision, float[] logits)
        {
            if (o == null || logits == null || logits.Length != 36) throw new ArgumentException("Observation and 36 outputs required");
            int learned = decision.social;
            // CanonicalTargetResolver already masks projected availability. Check raw
            // identity validity as well; never fabricate a partner for an empty mask.
            if (!Eligible(o, learned))
            {
                learned = -1;
                for (int i = 0; i < o.NearbyFish.Count; i++)
                    if (Eligible(o, i) && (learned < 0 || logits[9 + i] > logits[9 + learned])) learned = i;
            }
            int tied = MaximumTieWinner(o);
            decision.social = tied >= 0 ? tied : learned;
            if (decision.action == 6)
            {
                decision.target = decision.social;
                // No candidate is a validity failure, not a teacher tie. Abstain,
                // rather than emitting an actionable Socialize with target -1.
                if (decision.target < 0) decision.action = 0;
            }
            return decision;
        }
    }
}
