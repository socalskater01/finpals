namespace Finpals.NeuralShadow
{
    public enum NeuralEligibilityReason { None, NotActionable, SocializeShadowOnly, UnsupportedAction }

    // Hypothetical eligibility only; this does not install a gameplay executor.
    // Apply AFTER the unchanged runtime validity and confidence gates.
    public static class NeuralLiveEligibility
    {
        public static NeuralDecision Apply(NeuralDecision shadow, out NeuralEligibilityReason reason)
        {
            if(shadow.action==6&&!NeuralLivePilot.SocializePilotEnabled)reason=NeuralEligibilityReason.SocializeShadowOnly;
            else if(shadow.action==0)reason=NeuralEligibilityReason.NotActionable;
            else if(shadow.action<1 || shadow.action>8)reason=NeuralEligibilityReason.UnsupportedAction;
            else {reason=NeuralEligibilityReason.None;return shadow;}
            shadow.action=0;shadow.target=-1;return shadow;
        }
    }
}
