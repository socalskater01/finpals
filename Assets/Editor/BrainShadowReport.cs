using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public sealed class BrainScenarioResult
{
    public FishBrainScenario Scenario;
    public FishActionProposal Proposal;
    public FishProposalRejection Rejection;
    public ExistingFishAction ExistingAction;
    public FishComparison Comparison;
    public bool? ExpectedMatch;
}

public sealed class BrainScenarioReport
{
    public readonly List<BrainScenarioResult> Results = new List<BrainScenarioResult>();
    public string BrainName;
    public int Valid => Results.Count(x => x.Rejection == FishProposalRejection.None);
    public int Rejected => Results.Count - Valid;
    public int Matches => Results.Count(x => x.ExpectedMatch == true);
    public int Mismatches => Results.Count(x => x.ExpectedMatch == false);
    public int Unscored => Results.Count(x => !x.ExpectedMatch.HasValue);
    public int Rejections(FishProposalRejection reason) => Results.Count(x => x.Rejection == reason);

    // Exclude wall-clock timestamps and random correlation IDs: those are request safety
    // metadata, not scenario outcomes. No files or datasets are written by this report.
    public string Format()
    {
        var b = new StringBuilder();
        b.AppendLine("Brain Shadow Report — " + BrainName);
        b.AppendLine($"Scenarios {Results.Count}; valid {Valid}; rejected {Rejected}; expected matches {Matches}; mismatches {Mismatches}; experimental unscored {Unscored}");
        b.AppendLine($"Capability rejections {Rejections(FishProposalRejection.Capability)}; action-lock {Rejections(FishProposalRejection.ActionLock)}; stale {Rejections(FishProposalRejection.Stale)}; invalid {Rejections(FishProposalRejection.Invalid)}");
        b.AppendLine("Validator probes use deliberately invalid proposals; their expected rejection is a passing result. Experimental preferences are not match-rate targets.");
        Group(b, "Action", x => x.Proposal == null ? "NoProposal" : x.Proposal.Action.ToString());
        Group(b, "Need", x => x.Scenario.Need.ToString());
        Group(b, "Personality", x => x.Scenario.Personality.ToString());
        Group(b, "Relationship", x => x.Scenario.Relationship.ToString());
        Group(b, "Memory", x => x.Scenario.Memory.ToString());
        Group(b, "Capabilities", x => x.Scenario.Capabilities.ToString());
        foreach (var r in Results)
            b.AppendLine($"{r.Scenario.Kind} | {r.Scenario.Name} | {Describe(r.Proposal)} | {r.Rejection} | expected {(r.ExpectedMatch.HasValue ? (r.ExpectedMatch.Value ? "match" : "MISMATCH") : "unscored")} | controller {r.ExistingAction}/{r.Comparison}");
        return b.ToString();
    }
    static string Describe(FishActionProposal p)
    {
        if (p == null) return "NoProposal";
        return FormattableString.Invariant($"{p.Action} urgency={p.Urgency:R} confidence={p.Confidence:R} reason={p.Reason} target={p.TargetType}/{p.TargetFishId}/{p.TargetPosition?.x:R},{p.TargetPosition?.y:R}");
    }
    void Group(StringBuilder b, string name, Func<BrainScenarioResult, string> key)
    {
        b.AppendLine(name + ":");
        foreach (var g in Results.GroupBy(key).OrderBy(x => x.Key, StringComparer.Ordinal))
            b.AppendLine($"  {g.Key}: total {g.Count()}, valid {g.Count(x => x.Rejection == FishProposalRejection.None)}, rejected {g.Count(x => x.Rejection != FishProposalRejection.None)}, expected matches {g.Count(x => x.ExpectedMatch == true)}, mismatches {g.Count(x => x.ExpectedMatch == false)}, unscored {g.Count(x => !x.ExpectedMatch.HasValue)}");
    }
}

public static class BrainShadowReport
{
    [MenuItem("Tools/Tiny Tides/Brain Shadow Report")]
    public static void RunFromMenu() { Debug.Log(FishUtilityReport.Run().Format()); }
    [MenuItem("Tools/Tiny Tides/Live Brain Shadow Statistics")]
    public static void LiveFromMenu() { Debug.Log(LiveStatistics()); }

    public static BrainScenarioReport Run(IBehaviorBrain brain = null)
    {
        brain = brain ?? new RuleBehaviorBrain();
        var report = new BrainScenarioReport { BrainName = brain.GetType().Name };
        foreach (var s in FishBrainScenarios.Create())
        {
            var observation = s.BuildObservation(); var context = s.BuildContext(observation);
            IBehaviorBrain evaluator = s.Probe == BrainProbe.None ? brain : new ProbeBrain(s.Probe);
            FishActionProposal proposal = null; FishProposalRejection rejection;
            try { proposal = evaluator.Evaluate(observation, context); rejection = FishProposalValidator.Validate(proposal, context); }
            catch { rejection = FishProposalRejection.Invalid; }
            bool? expected = null;
            if (s.Kind == BrainScenarioKind.Regression || s.ExpectedAllowed.Length > 0)
                expected = rejection == s.ExpectedRejection && (rejection != FishProposalRejection.None ||
                    (proposal != null && s.ExpectedAllowed.Contains(proposal.Action) && proposal.Urgency >= s.MinimumUrgency));
            report.Results.Add(new BrainScenarioResult { Scenario = s, Proposal = proposal, Rejection = rejection,
                ExpectedMatch = expected, ExistingAction = FishBehaviorComparison.Classify(observation),
                Comparison = rejection == FishProposalRejection.None ? FishBehaviorComparison.Compare(observation, proposal) : FishComparison.Unknown });
        }
        return report;
    }

    // A deliberately wrong backend tests the production validator, not copied rules.
    sealed class ProbeBrain : IBehaviorBrain
    {
        readonly BrainProbe probe;
        public ProbeBrain(BrainProbe probe) { this.probe = probe; }
        public FishActionProposal Evaluate(FishObservation o, FishBrainContext c)
        {
            if (probe == BrainProbe.Stale) c = new FishBrainContext(o, c.Capabilities, c.Sequence + 1);
            return new FishActionProposal(c, FishActionType.Explore, probe == BrainProbe.Invalid ? float.NaN : 0.5f, 1, FishReasonCode.Ordinary);
        }
    }

    public static string LiveStatistics()
    {
        var b = new StringBuilder("Live shadow statistics (development only; not saved)\n");
        long evaluations = 0, accepted = 0, rejected = 0, matches = 0, different = 0, unknown = 0;
        var counts = new long[Enum.GetValues(typeof(FishActionType)).Length];
        foreach (var fish in FishController.All.Where(x => x != null).OrderBy(x => x.GetComponent<FishIdentity>()?.Id, StringComparer.Ordinal))
        {
            var a = fish.GetComponent<FishBrainAgent>(); if (a == null || a.Identity == null || !a.Identity.IsPersistent) continue;
            var t = a.Telemetry;
            evaluations += t.Evaluations; accepted += t.Accepted; rejected += t.Rejected; matches += t.Matches; different += t.Differences; unknown += t.Unknown;
            b.AppendLine($"{a.Identity.Id}: evaluations {t.Evaluations}, accepted {t.Accepted}, rejected {t.Rejected}, comparable {t.Comparable}, matches {t.Matches}, different {t.Differences}, unknown {t.Unknown}");
            foreach (FishActionType action in Enum.GetValues(typeof(FishActionType))) counts[(int)action] += t.Count(action);
        }
        b.AppendLine($"TOTAL evaluations {evaluations}; accepted {accepted}; rejected {rejected}; comparable {matches + different}; matches {matches}; differences {different}; unknown {unknown}");
        b.AppendLine("Action counts include all submitted proposals (accepted and rejected), not controller actions:");
        foreach (FishActionType action in Enum.GetValues(typeof(FishActionType))) b.AppendLine(action + ": " + counts[(int)action]);
        return b.ToString();
    }
}
