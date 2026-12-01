using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public sealed class FishUtilityReport
{
    public sealed class Row
    {
        public string Name, Classification;
        public FishActionProposal Rule, Utility;
        public UtilityEvaluation Evaluation;
        public FishProposalRejection Validation;
    }
    public sealed class Differentiation
    {
        public string Name; public FishActionType Action; public float Lower, Higher;
        public bool Passed => Higher - Lower > 0.02f;
    }
    public BrainScenarioReport RuleBaseline, UtilityBaseline;
    public readonly List<Row> Rows = new List<Row>();
    public readonly List<Differentiation> Differentiations = new List<Differentiation>();
    public int ExperimentalDifferences => Rows.Count(r => r.Classification == "Experimental" && r.Rule.Action != r.Utility.Action);
    public static FishUtilityReport Run()
    {
        var result = new FishUtilityReport { RuleBaseline = BrainShadowReport.Run(), UtilityBaseline = BrainShadowReport.Run(new UtilityBehaviorBrain()) };
        foreach (var s in FishBrainScenarios.Create())
        {
            if (s.Probe != BrainProbe.None) continue; // nine adversarial validator probes reported separately
            var o = s.BuildObservation(); result.Add(s.Name, s.Kind.ToString(), o, s.BuildContext(o));
        }
        foreach (var pair in FishUtilityScenarios.Pairs())
        {
            var lo = pair.Lower; var hi = pair.Higher;
            var a = lo.State; var b = hi.State;
            var oa = FishObservation.FromData(a); var ob = FishObservation.FromData(b);
            var ra = result.Add(lo.Name, "Experimental", oa, lo.Context(oa));
            var rb = result.Add(hi.Name, "Experimental", ob, hi.Context(ob));
            foreach (var action in pair.Actions) result.Differentiations.Add(new Differentiation {
                Name = pair.Name, Action = action, Lower = ra.Evaluation.Candidates.Single(x => x.Action == action).Score,
                Higher = rb.Evaluation.Candidates.Single(x => x.Action == action).Score });
        }
        foreach (var s in FishUtilityScenarios.CompetingNeeds())
        { var o = FishObservation.FromData(s.State); result.Add(s.Name, "Experimental", o, s.Context(o)); }
        return result;
    }
    Row Add(string name, string classification, FishObservation o, FishBrainContext c)
    {
        var brain = new UtilityBehaviorBrain(); var proposal = brain.Evaluate(o, c);
        var row = new Row { Name = name, Classification = classification, Rule = new RuleBehaviorBrain().Evaluate(o, c), Utility = proposal,
            Evaluation = brain.LastEvaluation, Validation = FishProposalValidator.Validate(proposal, c) };
        Rows.Add(row); return row;
    }
    public string Format()
    {
        var b = new StringBuilder("Phase 4 — Rule vs Utility (shadow only)\n");
        b.AppendLine($"Scenarios {Rows.Count + 9}: {Rows.Count} brain comparisons + 9 adversarial validator probes. No dataset generated.");
        b.AppendLine($"Phase 3.5 regression expectations: Rule {RuleBaseline.Matches} passed/{RuleBaseline.Mismatches} failed; Utility {UtilityBaseline.Matches} passed/{UtilityBaseline.Mismatches} failed.");
        b.AppendLine($"Experimental action differences {ExperimentalDifferences}; differentiation checks {Differentiations.Count(x => x.Passed)}/{Differentiations.Count} passed.");
        b.AppendLine($"Utility valid proposals {Rows.Count(x => x.Validation == FishProposalRejection.None)}/{Rows.Count}; validator probe rejections capability={UtilityBaseline.Rejections(FishProposalRejection.Capability)}, lock={UtilityBaseline.Rejections(FishProposalRejection.ActionLock)}, stale={UtilityBaseline.Rejections(FishProposalRejection.Stale)}, invalid={UtilityBaseline.Rejections(FishProposalRejection.Invalid)}.");
        b.AppendLine("Candidate exclusions (before scoring):");
        foreach (var g in Rows.SelectMany(r => r.Evaluation.Candidates).Where(x => !x.Eligible).GroupBy(x => x.Exclusion).OrderBy(x => x.Key)) b.AppendLine($"  {g.Key}: {g.Count()}");
        b.AppendLine("Proposal distributions and mean candidate utilities (eligible only):");
        foreach (FishActionType action in Enum.GetValues(typeof(FishActionType)))
        {
            var scores = Rows.SelectMany(r => r.Evaluation.Candidates).Where(x => x.Action == action && x.Eligible).ToList();
            b.AppendLine(FormattableString.Invariant($"  {action}: Rule {Rows.Count(x => x.Rule.Action == action)}, Utility {Rows.Count(x => x.Utility.Action == action)}; mean {(scores.Count == 0 ? 0 : scores.Average(x => x.Score)):0.0000}; eligible n={scores.Count}"));
        }
        b.AppendLine("Paired factor checks (all other inputs held equal):");
        foreach (var d in Differentiations) b.AppendLine(FormattableString.Invariant($"  {d.Name}/{d.Action}: {d.Lower:0.0000} -> {d.Higher:0.0000}; delta {d.Higher - d.Lower:0.0000}; {(d.Passed ? "PASS" : "FAIL")}"));
        b.AppendLine("Scenario comparisons and full signed explanations (zero/negative totals clamp to zero):");
        foreach (var r in Rows)
        {
            b.AppendLine(FormattableString.Invariant($"{r.Name} | Rule {r.Rule.Action} | Utility {r.Utility.Action} {r.Utility.Urgency:0.0000} | {r.Classification}{(r.Rule.Action != r.Utility.Action ? " difference" : " agreement")} | {r.Validation}"));
            foreach (var s in r.Evaluation.Candidates)
            {
                b.AppendLine(FormattableString.Invariant($"  {s.Action}: {s.Score:R}; {s.Exclusion}"));
                foreach (var term in s.Contributions) b.AppendLine(FormattableString.Invariant($"    {term.Factor}: {term.Amount:R}; source={term.SourceValue:R}"));
            }
            foreach (var memory in r.Evaluation.MemoryEffects) b.AppendLine(FormattableString.Invariant($"  Memory {memory.MemoryId}: {memory.Relevance}; age={memory.AgeSeconds:R}s; importance={memory.Importance:R}; decay={memory.Decay:R}; signed={memory.SignedInfluence:R}"));
        }
        return b.ToString();
    }
}
