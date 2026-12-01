using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public sealed class TeacherCase
{
    public FishObservation Observation;
    public FishBrainContext Context;
    public FishActionProposal Proposal;
    public UtilityEvaluation Evaluation;
    public FishActionType? DesignedFor;
}

// Development analysis only. Bounded deterministic inputs; never a dataset writer.
public static class UtilityTeacherReport
{
    public const int MatrixSize = 6144, DedicatedPerAction = 16;
    public const FishCapability All = FishCapability.Standard | FishCapability.ApproachPlayer | FishCapability.Socialize | FishCapability.InspectLocation | FishCapability.InspectObject;
    [MenuItem("Tools/Tiny Tides/Utility Teacher Report")]
    public static void Menu() { Debug.Log(Format(Run())); }
    static uint Hash(uint x) { unchecked { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; return x ^ (x >> 16); } }
    static int Axis(int row, int axis, int count) => (int)(Hash((uint)(row * 37 + axis * 104729)) % (uint)count);
    public static FishObservationData Data(int row)
    {
        var levels = new float[] { 0, 2, 5, 8, 10 };
        var d = new FishObservationData { fishId = "utility-fish", species = "goldfish", timestampUnixMs = FishUtilityScenarios.Timestamp,
            hunger = levels[Axis(row, 0, 5)], energy = levels[Axis(row, 1, 5)], stress = levels[Axis(row, 2, 5)],
            curiosity = levels[Axis(row, 3, 5)], bold = levels[Axis(row, 4, 5)], social = levels[Axis(row, 5, 5)], trust = levels[Axis(row, 6, 5)],
            lifeStage = FishLifeStage.Adult, dayPhase = Axis(row, 7, 2) == 0 ? FishDayPhase.Day : FishDayPhase.Night };
        int food = Axis(row, 8, 3); d.foodPosition = food == 0 ? (Vector2?)null : new Vector2(food == 1 ? 0.4f : 7f, 0); d.foodDistance = d.foodPosition?.magnitude;
        bool player = Axis(row, 9, 2) == 1;
        d.player = new PlayerInteractionObservation(player, player, player ? (Vector2?)Vector2.left : null, Vector2.zero, player, false);
        int partner = Axis(row, 10, 4);
        d.nearbyFish = partner == 0 ? new NearbyFishObservation[0] : new[] { Partner("B", 1, partner == 1 ? 8 : 2, partner == 3 ? 7 : 0) };
        int objects = Axis(row, 11, 4);
        d.objects = objects == 0 ? new FishObjectObservation[0] : objects == 1 ? new[] { Object(false) } : objects == 2 ? new[] { Object(true) } : new[] { Object(false), Object(true) };
        int restriction = Axis(row, 12, 8); d.courting = restriction == 0; d.scattering = restriction == 1;
        return d;
    }
    public static NearbyFishObservation Partner(string id, float distance, float affinity, float rivalry) => new NearbyFishObservation(id, "goldfish", distance, FishLifeStage.Adult, true,
        new FishRelationship { otherFishId = id, affinity = affinity, familiarity = 5, rivalry = rivalry });
    public static FishObjectObservation Object(bool obj) => new FishObjectObservation(obj ? "castle-1" : "reef-1", obj ? FishObjectCategory.Castle : FishObjectCategory.Reef, Vector2.one, 1.4142f, true);
    public static TeacherCase Evaluate(FishObservationData d, int memory = 0, FishActionType? designed = null, FishUtilitySettings settings = null)
    {
        var o = FishObservation.FromData(d);
        var memories = memory == 0 ? new FishMemory[0] : new[] { FishUtilityScenarios.PlayerMemory(memory == 1) };
        var c = new FishBrainContext(o, All, 1, FishMemoryContext.FromData(memories)); var brain = new UtilityBehaviorBrain(settings);
        var proposal = brain.Evaluate(o, c);
        return new TeacherCase { Observation = o, Context = c, Proposal = proposal, Evaluation = brain.LastEvaluation, DesignedFor = designed };
    }
    public static List<TeacherCase> Run(FishUtilitySettings settings = null)
    {
        var rows = new List<TeacherCase>(MatrixSize + 8 * DedicatedPerAction);
        for (int i = 0; i < MatrixSize; i++) rows.Add(Evaluate(Data(i), Axis(i, 13, 3), settings: settings));
        for (int action = 1; action <= 8; action++) for (int variation = 0; variation < DedicatedPerAction; variation++)
        {
            var d = new FishObservationData { fishId = "utility-fish", timestampUnixMs = FishUtilityScenarios.Timestamp, energy = 10, bold = 2,
                player = new PlayerInteractionObservation(false, false, null, Vector2.zero, false, false) };
            var a = (FishActionType)action;
            switch (a)
            {
                case FishActionType.Rest: d.energy = variation % 2; d.curiosity = 10; break;
                case FishActionType.SeekFood: d.hunger = 10; d.energy = variation % 2; d.foodPosition = Vector2.up; break;
                case FishActionType.Flee: d.scattering = true; break;
                case FishActionType.ApproachPlayer: d.trust = 9; d.player = new PlayerInteractionObservation(true, true, Vector2.left, Vector2.zero, true, false); break;
                case FishActionType.Socialize: d.social = 10; d.nearbyFish = new[] { Partner("B", 1, 8, 0), Partner("C", 1, 2, 7) }; break;
                case FishActionType.InspectObject: d.curiosity = 10; d.objects = new[] { Object(true) }; break;
                case FishActionType.InspectLocation: d.curiosity = 10; d.objects = new[] { Object(false) }; break;
            }
            d.stress = (variation % 4) * 0.1f; rows.Add(Evaluate(d, variation % 3, a, settings));
        }
        return rows;
    }
    static string Percent(int n, int total) => total == 0 ? "n/a" : (100.0 * n / total).ToString("F2", CultureInfo.InvariantCulture) + "%";
    static string Distribution(IEnumerable<TeacherCase> source)
    {
        var rows = source.ToList();
        return "n=" + rows.Count + ": " + string.Join(", ", Enumerable.Range(0, 9).Select(i => {
            int n = rows.Count(r => (int)r.Proposal.Action == i);
            return (i == 0 ? "Abstain" : ((FishActionType)i).ToString()) + "=" + n + " (" + Percent(n, rows.Count) + ")";
        }));
    }
    public static string Format(List<TeacherCase> rows)
    {
        var b = new StringBuilder("UTILITY TEACHER REPORT — shadow analysis only\n");
        b.AppendLine("6144 deterministic hashed matrix cases + 128 dedicated viability cases. No Unity RNG or sample files.");
        b.AppendLine("All eight capabilities enabled for analysis; actual fish defaults remain Standard. Near/far food do not yet alter utility.");
        b.AppendLine(Distribution(rows));
        foreach (UtilityTeacherQuality q in Enum.GetValues(typeof(UtilityTeacherQuality))) b.AppendLine(q + ": " + Percent(rows.Count(r => r.Evaluation.Quality == q), rows.Count));
        b.AppendLine("Mean winning utility=" + rows.Average(r => r.Evaluation.WinningUtility).ToString("F4", CultureInfo.InvariantCulture) + "; mean margin=" + rows.Average(r => r.Evaluation.Margin).ToString("F4", CultureInfo.InvariantCulture));
        b.AppendLine("Margin thresholds: competitive >=0.03; clear >=0.15. Abstention is ambiguous; not probabilistic confidence.");
        var axes = new Dictionary<string, Func<FishObservation, float>> { { "Hunger", o => o.Hunger }, { "Energy", o => o.Energy }, { "Stress", o => o.Stress }, { "Bold", o => o.Bold }, { "Social", o => o.Social }, { "Curiosity", o => o.Curiosity }, { "Trust", o => o.Trust } };
        foreach (var axis in axes) for (int band = 0; band < 3; band++)
            b.AppendLine(axis.Key + " " + (band == 0 ? "low[0,3]" : band == 1 ? "middle(3,7)" : "high[7,10]") + " " + Distribution(rows.Where(r => Band(axis.Value(r.Observation)) == band)));
        Conditional(b, rows, "Starving + food (ordinary)", r => r.Context.IsInterruptible && r.Observation.Hunger >= 9 && r.Observation.HasNearestFood, FishActionType.SeekFood);
        Conditional(b, rows, "Critical energy (ordinary; includes starving competition)", r => r.Context.IsInterruptible && r.Observation.Energy <= 1, FishActionType.Rest);
        Conditional(b, rows, "Critical energy without urgent food (ordinary)", r => r.Context.IsInterruptible && r.Observation.Energy <= 1 && !(r.Observation.HasNearestFood && r.Observation.Hunger >= 6), FishActionType.Rest);
        Conditional(b, rows, "Active flee", r => r.Observation.IsScattering, FishActionType.Flee);
        Conditional(b, rows, "High social + bond (ordinary)", r => r.Context.IsInterruptible && r.Observation.Social >= 8 && r.Observation.NearbyFish.Any(f => f.Relationship?.affinity >= 8), FishActionType.Socialize);
        Conditional(b, rows, "High curiosity + object (ordinary)", r => r.Context.IsInterruptible && r.Observation.Curiosity >= 8 && r.Observation.Objects.Any(x => x.Category == FishObjectCategory.Castle), FishActionType.InspectObject);
        Conditional(b, rows, "High trust + valid player (ordinary)", r => r.Context.IsInterruptible && r.Observation.Trust >= 8 && r.Observation.Player?.Approachable == true, FishActionType.ApproachPlayer);
        var general = rows.Take(MatrixSize).Where(r => r.Context.IsInterruptible && r.Observation.Hunger < 6 && r.Observation.Energy > 3).ToList();
        b.AppendLine("General non-emergency matrix: " + Distribution(general));
        foreach (var group in general.GroupBy(r => r.Proposal.Action)) if (group.Count() > general.Count * 0.7) b.AppendLine("FLAG: ordinary dominance >70%: " + group.Key);
        foreach (var group in rows.Where(r => r.DesignedFor.HasValue).GroupBy(r => r.DesignedFor.Value))
        { int wins = group.Count(r => r.Proposal.Action == group.Key); b.AppendLine("Dedicated " + group.Key + ": " + wins + "/" + group.Count()); if (wins == 0) b.AppendLine("FLAG: never wins designed viable cases: " + group.Key); }
        var bothInspections = rows.Where(r => r.Evaluation.Candidates.Any(x => x.Action == FishActionType.InspectLocation && x.Eligible) &&
            r.Evaluation.Candidates.Any(x => x.Action == FishActionType.InspectObject && x.Eligible)).ToList();
        b.AppendLine(InspectionSummary(bothInspections));
        return b.ToString();
    }
    public static string InspectionSummary(IEnumerable<TeacherCase> source)
    {
        var rows = source.Where(r => r.Evaluation.Candidates.Any(x => x.Action == FishActionType.InspectLocation && x.Eligible) &&
            r.Evaluation.Candidates.Any(x => x.Action == FishActionType.InspectObject && x.Eligible)).ToList();
        Func<TeacherCase, float> margin = r => r.Evaluation.Candidates.Single(x => x.Action == FishActionType.InspectObject).Score -
            r.Evaluation.Candidates.Single(x => x.Action == FishActionType.InspectLocation).Score;
        int location = rows.Count(r => r.Proposal.Action == FishActionType.InspectLocation), obj = rows.Count(r => r.Proposal.Action == FishActionType.InspectObject);
        return "Both inspections eligible=" + rows.Count + "; overall location wins=" + location + "; overall object wins=" + obj +
            "; other/abstain=" + (rows.Count - location - obj) + "; exact score ties=" + rows.Count(r => margin(r) == 0) +
            "; positive-score ties=" + rows.Count(r => margin(r) == 0 && r.Evaluation.Candidates.Single(x => x.Action == FishActionType.InspectObject).Score > 0) +
            "; mean absolute inspection margin=" + (rows.Count == 0 ? 0 : rows.Average(r => Math.Abs(margin(r)))).ToString("F6", CultureInfo.InvariantCulture) +
            "; mean signed object-minus-location=" + (rows.Count == 0 ? 0 : rows.Average(margin)).ToString("F6", CultureInfo.InvariantCulture) +
            (rows.Count > 0 && (location == 0 || obj == 0) ? "\nFLAG: inspection category never wins this opportunity set." : "");
    }
    static int Band(float x) => x <= 3 ? 0 : x < 7 ? 1 : 2;
    static void Conditional(StringBuilder b, List<TeacherCase> rows, string name, Func<TeacherCase, bool> predicate, FishActionType action)
    { var subset = rows.Where(predicate).ToList(); int n = subset.Count(r => r.Proposal.Action == action); b.AppendLine(name + ": " + action + " " + n + "/" + subset.Count + " = " + Percent(n, subset.Count)); }
}
