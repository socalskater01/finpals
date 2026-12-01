using UnityEngine;

namespace Finpals.NeuralShadow
{
    // Read-only, stable-identity validation. Never replaces a lost partner with another fish.
    public static class SocialPartnerGate
    {
        public const float ArrivalDistance = 0.6f;
        public static string Failure(FishController fish, FishObservation observation, string id,
            out int slot, out Vector2 point)
        {
            slot=-1;point=default;
            if(fish==null||observation==null||!FishMemoryRules.HasId(id))return "SocialPartnerMissing";
            if(fish.IsScattering||fish.OnPath||fish.IsCourting||fish.IsFeeding||fish.IsSleepy||fish.IsResting||
                !float.IsFinite(fish.State.energy)||!float.IsFinite(fish.State.hunger)||
                fish.State.energy<=fish.energyToRest||fish.State.hunger>=fish.hungerToEat)return "ControllerPriority";
            if(fish.HasPlayerApproach||observation.Player?.Interacting==true||observation.Player?.RecentlyStartled==true)return "SocialPlayerPriority";
            for(int i=0;i<observation.NearbyFish.Count;i++)if(observation.NearbyFish[i].FishId==id){slot=i;break;}
            if(slot<0||!SocializeTieResolver.Eligible(observation,slot))return "SocialPartnerUnavailable";
            FishController partner=null;
            foreach(var other in FishController.All)
            {
                if(other==null||other==fish||!other.isActiveAndEnabled||other.gameObject.scene!=fish.gameObject.scene)continue;
                var identity=other.GetComponent<FishIdentity>();
                if(identity==null||!identity.IsPersistent||identity.Id!=id)continue;
                if(partner!=null)return "SocialDuplicateIdentity";
                partner=other;
            }
            if(partner==null)return "SocialPartnerRemoved";
            if(partner.IsScattering||partner.IsCourting||partner.OnPath||partner.IsFeeding||partner.IsSleepy||partner.IsResting||
                !float.IsFinite(partner.State.energy)||!float.IsFinite(partner.State.hunger)||
                partner.State.energy<=partner.energyToRest||partner.State.hunger>=partner.hungerToEat)return "SocialPartnerBusy";
            int tie=SocializeTieResolver.MaximumTieWinner(observation);
            if(tie>=0&&observation.NearbyFish[tie].FishId!=id)return "SocialTieChanged";
            point=partner.transform.position;
            if(!fish.CanNeuralInspect(point))return "SocialPartnerUnreachable";
            return null;
        }
    }
}
