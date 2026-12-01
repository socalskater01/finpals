using System;
using System.Diagnostics;

// Fixed-size development counters; no sample history, subscriptions, or save fields.
public sealed class FishBrainTelemetry
{
    readonly long[] actions = new long[Enum.GetValues(typeof(FishActionType)).Length];
    readonly long[] rejections = new long[Enum.GetValues(typeof(FishProposalRejection)).Length];
    public long Evaluations { get; private set; }
    public long Accepted { get; private set; }
    public long Rejected { get; private set; }
    public long Matches { get; private set; }
    public long Differences { get; private set; }
    public long Unknown { get; private set; }
    public long Comparable => Matches + Differences;
    public long Count(FishActionType action) => (int)action >= 0 && (int)action < actions.Length ? actions[(int)action] : 0;
    public long Count(FishProposalRejection rejection) => (int)rejection >= 0 && (int)rejection < rejections.Length ? rejections[(int)rejection] : 0;
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public void Evaluated() { Evaluations++; }
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public void Record(FishActionProposal proposal, FishProposalRejection rejection, FishComparison comparison = FishComparison.Unknown)
    {
        if (proposal != null && Enum.IsDefined(typeof(FishActionType), proposal.Action)) actions[(int)proposal.Action]++;
        if (rejection != FishProposalRejection.None) { Rejected++; rejections[(int)rejection]++; return; }
        Accepted++;
        if (comparison == FishComparison.Match) Matches++;
        else if (comparison == FishComparison.Different) Differences++;
        else Unknown++;
    }
}
