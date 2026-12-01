// Optional typed boundary only. No collector, serialization, or dataset generation.
public sealed class BrainTrainingSample
{
    public FishObservation Observation { get; }
    public FishBrainContext Context { get; }
    public FishActionProposal AcceptedProposal { get; }
    public UtilityEvaluation TeacherDiagnostics { get; private set; }
    public FishUtilitySettings TeacherSettings { get { return teacherSettings?.Copy(); } }
    FishUtilitySettings teacherSettings;
    public static bool TryCreate(FishObservation observation, FishBrainContext context, FishActionProposal proposal, UtilityEvaluation diagnostics, FishUtilitySettings settings, out BrainTrainingSample sample)
    {
        if (!TryCreate(observation, context, proposal, out sample)) return false;
        // Reproduce and verify the supplied label and diagnostics before attaching them.
        var teacher = new UtilityBehaviorBrain(settings); var expected = teacher.Evaluate(observation, context);
        if (diagnostics == null || expected.Action != proposal.Action || expected.TargetFishId != proposal.TargetFishId || expected.TargetPosition != proposal.TargetPosition ||
            teacher.LastEvaluation.WinningUtility != diagnostics.WinningUtility || teacher.LastEvaluation.Margin != diagnostics.Margin || teacher.LastEvaluation.Quality != diagnostics.Quality)
        { sample = null; return false; }
        sample.TeacherDiagnostics = teacher.LastEvaluation; sample.teacherSettings = (settings ?? new FishUtilitySettings()).Copy(); return true;
    }
    BrainTrainingSample(FishObservation observation, FishBrainContext context, FishActionProposal proposal)
    { Observation = observation; Context = context; AcceptedProposal = proposal; }
    public static bool TryCreate(FishObservation observation, FishBrainContext context, FishActionProposal acceptedProposal, out BrainTrainingSample sample)
    {
        sample = null;
        if (observation == null || !observation.IsPersistent || !FishMemoryRules.HasId(observation.FishId) || context == null || observation.FishId != context.FishId ||
            FishProposalValidator.Validate(acceptedProposal, context) != FishProposalRejection.None) return false;
        sample = new BrainTrainingSample(observation, context, acceptedProposal);
        return true;
    }
}
