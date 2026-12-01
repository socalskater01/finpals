using UnityEngine;

namespace Finpals.NeuralShadow
{
    // Teacher-assisted veto, not a new action selector. The controller still initiates
    // interest and owns its destination, movement, needs and higher priorities.
    // Stateless: no session subscriptions, cached contexts, or domain-reload state.
    public static class ApproachPlayerAdmissionGate
    {
        public const float MinimumUtilityMargin = 0.03f;

        public static string Failure(FishObservation observation, FishBrainContext context, bool recordedTeacherAgreement)
        {
            if (!recordedTeacherAgreement) return "PlayerRecordedTeacherMismatch";
            if (observation == null || context == null || context.Observation != observation)
                return "PlayerContextUnavailable";
            var teacher = new UtilityBehaviorBrain();
            var proposal = teacher.Evaluate(observation, context);
            if (proposal.Action != FishActionType.ApproachPlayer || proposal.TargetType != FishTargetType.Player)
                return "PlayerTeacherPreference";
            float margin = teacher.LastEvaluation.Margin;
            if (!float.IsFinite(margin) || margin < MinimumUtilityMargin)
                return "PlayerTeacherMargin";
            return null;
        }
    }
}
