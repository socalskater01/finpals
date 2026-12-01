using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class InspectionTeacherVerification
{
    static FishObjectObservation Target(string id, bool landmark, float distance) => new FishObjectObservation(id,
        landmark ? FishObjectCategory.Reef : FishObjectCategory.UnknownDecoration, new Vector2(distance, 0), distance, true);
    public static FishObservationData Data(float reef, float obj, float curiosity = 10, float bold = 8, float stress = 0) =>
        new FishObservationData { fishId = "inspection-fish", timestampUnixMs = FishUtilityScenarios.Timestamp, energy = 10,
            curiosity = curiosity, bold = bold, stress = stress, lifeStage = FishLifeStage.Adult,
            player = new PlayerInteractionObservation(false, false, null, Vector2.zero, false, false),
            objects = new[] { Target("reef", true, reef), Target("object", false, obj) } };
    static float Score(TeacherCase row, FishActionType action) => row.Evaluation.Candidates.Single(x => x.Action == action).Score;
    public static List<TeacherCase> DistanceSweep()
    {
        var result = new List<TeacherCase>();
        foreach (float curiosity in new[] { 0f, 2f, 5f, 8f, 10f })
        foreach (float bold in new[] { 0f, 2f, 5f, 8f, 10f })
        foreach (float stress in new[] { 0f, 5f, 10f })
        foreach (float reef in new[] { 0.25f, 1.5f, 3.5f, 7f })
        foreach (float obj in new[] { 0.25f, 1.5f, 3.5f, 7f })
            result.Add(UtilityTeacherReport.Evaluate(Data(reef, obj, curiosity, bold, stress)));
        return result;
    }
    [MenuItem("Tools/Tiny Tides/Verify Inspection Teacher")]
    public static void Menu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in idle Edit mode.");
        int passed = 0; Action<bool, string> check = (ok, label) => { if (!ok) throw new Exception("Inspection teacher: " + label); passed++; };
        var random = UnityEngine.Random.state; string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var oldSettings = new FishUtilitySettings { inspectionDistancePenalty = 0 };
        var before = UtilityTeacherReport.Run(oldSettings); var after = UtilityTeacherReport.Run();
        check(before.Count == 6272 && after.Count == before.Count, "identical Phase 5 inputs for before/after");
        for (int i = 0; i < after.Count; i++) foreach (var score in after[i].Evaluation.Candidates)
        {
            float old = Score(before[i], score.Action);
            bool inspection = score.Action == FishActionType.InspectLocation || score.Action == FishActionType.InspectObject;
            check(inspection ? score.Score <= old + 0.000001f : score.Score == old, "only inspection attenuated; other candidates unchanged");
        }
        var report = new StringBuilder("PHASE 5.1 INSPECTION TEACHER VERIFICATION\n");
        var cases = new Dictionary<string, FishObservationData> {
            { "Object dominant", Data(7, 0.25f) }, { "Location dominant", Data(0.25f, 7) },
            { "Equal distance curious/bold", Data(1.5f, 1.5f, 10, 10) },
            { "Equal distance cautious", Data(1.5f, 1.5f, 10, 1) },
            { "High stress shy", Data(7, 0.25f, 10, 1, 10) },
            { "Low curiosity/boldness", Data(7, 0.25f, 2, 1) },
            { "High curiosity/boldness", Data(7, 0.25f, 10, 10) } };
        var evaluated = cases.ToDictionary(x => x.Key, x => UtilityTeacherReport.Evaluate(x.Value));
        foreach (var pair in evaluated)
            report.AppendLine(pair.Key + ": location=" + Score(pair.Value, FishActionType.InspectLocation).ToString("F6") +
                "; object=" + Score(pair.Value, FishActionType.InspectObject).ToString("F6") + "; winner=" + pair.Value.Proposal.Action);
        check(evaluated["Object dominant"].Proposal.Action == FishActionType.InspectObject, "near object wins");
        check(evaluated["Location dominant"].Proposal.Action == FishActionType.InspectLocation, "near landmark wins");
        check(evaluated["Equal distance curious/bold"].Proposal.Action == FishActionType.InspectObject, "equal-distance specific-object interest for curious bold fish");
        check(evaluated["Equal distance cautious"].Proposal.Action == FishActionType.InspectLocation, "equal-distance broad landmark interest for cautious fish");
        foreach (var action in new[] { FishActionType.InspectLocation, FishActionType.InspectObject })
        {
            check(Score(evaluated["High stress shy"], action) < Score(UtilityTeacherReport.Evaluate(Data(7, 0.25f, 10, 1)), action), "stress suppresses both inspections");
            check(Score(evaluated["High curiosity/boldness"], action) > Score(evaluated["Low curiosity/boldness"], action), "curiosity/boldness supports both inspections");
        }
        var multi = Data(7, 4); multi.objects = multi.objects.Concat(new[] { Target("nearer", false, 0.1f) });
        var selected = UtilityTeacherReport.Evaluate(multi);
        check(selected.Proposal.TargetObject.RuntimeId == "nearer" && selected.Proposal.TargetPosition == new Vector2(0.1f, 0), "nearest valid concrete target chosen");
        multi.objects = multi.objects.Reverse(); var reversed = UtilityTeacherReport.Evaluate(multi);
        check(reversed.Proposal.TargetObject.RuntimeId == selected.Proposal.TargetObject.RuntimeId && reversed.Evaluation.WinningUtility == selected.Evaluation.WinningUtility, "input order independent");
        foreach (var row in evaluated.Values)
            check(FishProposalValidator.Validate(row.Proposal, row.Context) == FishProposalRejection.None &&
                (row.Proposal.Action != FishActionType.InspectObject && row.Proposal.Action != FishActionType.InspectLocation || row.Proposal.TargetObject.IsValid), "valid typed proposal");
        var valid = evaluated["Location dominant"];
        foreach (var forged in new[] { Target("invented", true, 1), Target("", true, 1), new FishObjectObservation("reef", FishObjectCategory.Reef, Vector2.one, float.NaN, true) })
            check(FishProposalValidator.Validate(new FishActionProposal(valid.Context, FishActionType.InspectLocation, 1, 1,
                FishReasonCode.UtilityWinner, FishTargetType.Location, forged.Position, targetObject: forged), valid.Context) == FishProposalRejection.Invalid, "nonexistent/malformed location rejected");
        var sweep = DistanceSweep(); check(sweep.Count == 1200, "distance sweep bounded");
        check(UtilityTeacherReport.Format(after) == UtilityTeacherReport.Format(UtilityTeacherReport.Run()), "main sweep deterministic");
        var repeat = DistanceSweep();
        for (int i = 0; i < sweep.Count; i++)
        {
            var a = sweep[i]; var b = repeat[i];
            check(a.Proposal.Action == b.Proposal.Action && a.Proposal.TargetObject?.RuntimeId == b.Proposal.TargetObject?.RuntimeId &&
                a.Evaluation.Candidates.Zip(b.Evaluation.Candidates, (x, y) => x.Score == y.Score).All(x => x), "distance sweep deterministic");
            check(FishProposalValidator.Validate(a.Proposal, a.Context) == FishProposalRejection.None, "distance sweep valid targets");
        }
        check(sweep.Any(x => x.Proposal.Action == FishActionType.InspectObject) && sweep.Any(x => x.Proposal.Action == FishActionType.InspectLocation), "both categories viable across distances");
        check(UnityEngine.Random.state.Equals(random) && PlayerPrefs.GetString("pf_tank_v1", "") == save, "RNG and save unchanged");
        report.AppendLine("Original inputs BEFORE:\n" + UtilityTeacherReport.Format(before));
        report.AppendLine("Original inputs AFTER:\n" + UtilityTeacherReport.Format(after));
        report.AppendLine("Additional 1200-case distance/trait/stress sweep:\n" + UtilityTeacherReport.InspectionSummary(sweep));
        foreach (var g in sweep.GroupBy(x => x.Proposal.Action)) report.AppendLine(g.Key + "=" + g.Count());
        report.AppendLine("PASS: " + passed + " inspection checks.");
        System.IO.File.WriteAllText("Captures/phase51-teacher-report.txt", report.ToString());
        return "PASS: " + passed + " inspection checks; unchanged-input before/after plus 1200 distance cases repeated.";
    }
}
