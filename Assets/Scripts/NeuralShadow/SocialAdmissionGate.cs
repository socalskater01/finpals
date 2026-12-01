using UnityEngine;

namespace Finpals.NeuralShadow
{
    // Conservative permission filter, not an action selector or a teacher veto.
    // No clocks, RNG, cached contexts, subscriptions, or relationship mutations.
    public static class SocialAdmissionGate
    {
        public const float MinimumAffinity=4, MinimumFamiliarity=4, MaximumRivalry=2;
        public const float MinimumEnergy=7, MaximumHunger=3, MaximumStress=2;
        public const float MinimumExploreMargin=0.03f;
        static float N(float value)=>FishUtilitySettings.Weight(value/10f);
        // Frozen Teacher 1.0's two local utility formulas only. No teacher winner,
        // recorded teacher label, target replacement, or full-policy evaluation.
        public static float ExploreMargin(FishObservation o,int slot)
        {
            float hunger=N(o.Hunger),fatigue=1-N(o.Energy),bold=N(o.Bold);
            float pressure=o.HasNearestFood?hunger*hunger:0;
            float stress=N(o.Stress)*(1-.6f*bold);
            float social=.1f*N(o.Social)+SocializeTieResolver.Utility(o,slot)-.5f*pressure-.35f*fatigue-.35f*stress;
            float explore=.12f+.25f*N(o.Curiosity)+.15f*bold-.5f*pressure-.1f*fatigue-.35f*stress;
            return Mathf.Clamp01(social)-Mathf.Clamp01(explore);
        }
        public static string Failure(FishObservation observation,string partnerId)
        {
            if(observation==null)return "SocialAdmissionContext";
            int slot=-1;
            for(int i=0;i<observation.NearbyFish.Count;i++)if(observation.NearbyFish[i].FishId==partnerId){slot=i;break;}
            if(slot<0||!SocializeTieResolver.Eligible(observation,slot))return "SocialAdmissionPartner";
            var relationship=observation.NearbyFish[slot].Relationship;
            if(relationship==null||relationship.otherFishId!=partnerId||
                !(relationship.affinity>=MinimumAffinity)||!(relationship.familiarity>=MinimumFamiliarity)||
                !(relationship.rivalry<=MaximumRivalry))return "SocialWeakRelationship";
            float selected=SocializeTieResolver.Utility(observation,slot);
            for(int i=0;i<observation.NearbyFish.Count;i++)
                if(SocializeTieResolver.Eligible(observation,i)&&SocializeTieResolver.Utility(observation,i)>selected)
                    return "SocialDominatedPartner";
            if(!float.IsFinite(observation.Energy)||!float.IsFinite(observation.Hunger)||!float.IsFinite(observation.Stress)||
                observation.Energy<MinimumEnergy||observation.Hunger>MaximumHunger||observation.Stress>MaximumStress)
                return "SocialNeedsBuffer";
            if(ExploreMargin(observation,slot)<MinimumExploreMargin)return "SocialExploreCompetition";
            return null;
        }
    }
}
