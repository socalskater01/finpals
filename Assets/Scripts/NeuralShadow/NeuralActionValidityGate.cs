using UnityEngine;

namespace Finpals.NeuralShadow
{
    public enum NeuralGateReason { None, InvalidSnapshot, UnknownAction, Capability, ActionLock, InactiveFlee, FeedingPriority, NoValidTarget, InvalidSelectedTarget, UnexpectedTarget }

    // Permission to retain a synchronous shadow result only. Never executes an action,
    // chooses another target, or changes the independent learned head predictions.
    public static class NeuralActionValidityGate
    {
        public static bool RequiresTarget(int action) => action==3 || action==5 || action==6 || action==7 || action==8;
        public static NeuralDecision Apply(FishObservation o, FishBrainContext c, float[] features, NeuralDecision raw, out NeuralGateReason reason)
        {
            reason=Validate(o,c,features,raw);
            if(reason!=NeuralGateReason.None){raw.action=0;raw.target=-1;}
            return raw;
        }
        public static NeuralGateReason Validate(FishObservation o, FishBrainContext c, float[] x, NeuralDecision d)
        {
            if(o==null || c==null || !ReferenceEquals(o,c.Observation) || x==null || x.Length!=398 || c.Restrictions==null)
                return NeuralGateReason.InvalidSnapshot;
            for(int i=0;i<x.Length;i++)if(!float.IsFinite(x[i]))return NeuralGateReason.InvalidSnapshot;
            if(d.action<0 || d.action>8)return NeuralGateReason.UnknownAction;
            var action=(FishActionType)d.action;
            if(!FishCapabilities.Supports(c.Capabilities,action))return NeuralGateReason.Capability;
            if(!c.Restrictions.Allows(action) || !FishActionRestrictions.FromObservation(o).Allows(action))return NeuralGateReason.ActionLock;
            bool fleeing=o.IsScattering || c.ActionLock==FishActionLock.Flee;
            if(d.action!=0 && fleeing && d.action!=4)return NeuralGateReason.ActionLock;
            if(d.action==4 && !fleeing)return NeuralGateReason.InactiveFlee;
            if(d.action==5 && (o.IsFeeding || (o.HasNearestFood && o.Hunger>=c.HungerToEat)))return NeuralGateReason.FeedingPriority;
            if(!RequiresTarget(d.action))return d.target==-1?NeuralGateReason.None:NeuralGateReason.UnexpectedTarget;
            int slots=d.action==6?3:d.action==7||d.action==8?12:1;
            bool any=false;
            for(int i=0;i<slots;i++)if(ValidTarget(o,x,d.action,i)){any=true;break;}
            if(!any)return NeuralGateReason.NoValidTarget;
            return ValidTarget(o,x,d.action,d.target)?NeuralGateReason.None:NeuralGateReason.InvalidSelectedTarget;
        }
        static bool Position(Vector2? p)=>p.HasValue && float.IsFinite(p.Value.x) && float.IsFinite(p.Value.y);
        static bool ValidTarget(FishObservation o,float[] x,int action,int slot)
        {
            if(!CanonicalTargetResolver.Eligible(x,action,slot))return false;
            if(action==3)return o.HasNearestFood && Position(o.NearestFoodPosition);
            if(action==5)return o.Player!=null && o.Player.Approachable && Position(o.Player.Position);
            if(action==6)return SocializeTieResolver.Eligible(o,slot);
            if(slot<0 || slot>=o.Objects.Count)return false;
            var t=o.Objects[slot];
            return t!=null && t.IsValid && t.Interactable && (action==7?t.Category==FishObjectCategory.Reef:
                t.Category!=FishObjectCategory.Reef && t.Category!=FishObjectCategory.Food && t.Category!=FishObjectCategory.Wall);
        }
    }
}
