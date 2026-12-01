using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class WorldPerceptionVerification
{
    [MenuItem("Tools/Tiny Tides/Verify World Perception and Teacher")]
    public static void Menu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run after compilation in Edit mode.");
        int passed = 0; Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception("World teacher: " + name); passed++; };
        var rng = UnityEngine.Random.state; string save = PlayerPrefs.GetString("pf_tank_v1", "");
        var rows = UtilityTeacherReport.Run();
        check(rows.Count == 6272, "bounded sweep size");
        check(UtilityTeacherReport.Format(rows) == UtilityTeacherReport.Format(UtilityTeacherReport.Run()), "deterministic full report");
        foreach (var row in rows)
        {
            check(FishProposalValidator.Validate(row.Proposal, row.Context) == FishProposalRejection.None, "valid sweep proposal");
            check(Mathf.Abs(row.Evaluation.Margin - (row.Evaluation.WinningUtility - row.Evaluation.RunnerUpUtility)) < 0.000001f, "exact margin");
            check(row.Evaluation.EligibleActionCount == row.Evaluation.Candidates.Count(x => x.Eligible), "eligible count includes zero scores");
            if (row.DesignedFor.HasValue) check(row.Proposal.Action == row.DesignedFor.Value, "dedicated viability " + row.DesignedFor);
            if (row.Observation.IsScattering) check(row.Proposal.Action == FishActionType.Flee, "flee safety across personalities/memories");
            if (row.Observation.IsCourting) check(row.Proposal.Action == FishActionType.None, "protected actions abstain");
            if (row.Context.IsInterruptible && row.Observation.Hunger >= 9 && row.Observation.HasNearestFood) check(row.Proposal.Action == FishActionType.SeekFood, "starvation across personalities/memories");
            if (row.Context.IsInterruptible && row.Observation.Energy <= 1 && !(row.Observation.HasNearestFood && row.Observation.Hunger >= 6)) check(row.Proposal.Action == FishActionType.Rest, "critical energy across personalities/memories");
        }
        var d = UtilityTeacherReport.Data(0); d.hunger = 0; d.energy = 10; d.stress = 0; d.curiosity = 0; d.bold = 0; d.social = 10; d.trust = 10;
        d.scattering = d.courting = false; d.foodPosition = null; d.objects = new FishObjectObservation[0]; d.nearbyFish = new NearbyFishObservation[0];
        d.player = PlayerInteractionObservation.FromGesture(true, true, false, Vector2.left, Vector2.zero, true, false);
        check(UtilityTeacherReport.Evaluate(d).Proposal.Action == FishActionType.ApproachPlayer && d.player.Distance == 1, "valid calm target");
        d.player = PlayerInteractionObservation.FromGesture(true, true, false, null, Vector2.zero, true, false);
        check(!d.player.PositionValid && !UtilityTeacherReport.Evaluate(d).Evaluation.Candidates.Single(x => x.Action == FishActionType.ApproachPlayer).Eligible, "no fabricated target");
        d.player = PlayerInteractionObservation.FromGesture(true, true, true, Vector2.left, Vector2.zero, true, false);
        check(d.player.Present && !d.player.Interacting && !d.player.PositionValid && !d.player.Approachable && UtilityTeacherReport.Evaluate(d).Proposal.Action != FishActionType.ApproachPlayer, "menu excluded via runtime gesture filter");
        d.player = PlayerInteractionObservation.FromGesture(true, true, false, Vector2.left, Vector2.zero, true, true);
        check(!d.player.Approachable, "recent scatter blocks approach");
        check(!new PlayerInteractionObservation(false, true, Vector2.one, Vector2.zero, true, false).Approachable, "absent player cannot approach even with contradictory input");
        d.player = new PlayerInteractionObservation(false, false, null, Vector2.zero, false, false);
        var partners = new[] { UtilityTeacherReport.Partner("C", 0.5f, 2, 7), UtilityTeacherReport.Partner("B", 1, 8, 0), new NearbyFishObservation("stranger", "betta", 2, FishLifeStage.Adult, true), UtilityTeacherReport.Partner("far", 8, 10, 0) };
        d.nearbyFish = partners;
        var social = UtilityTeacherReport.Evaluate(d);
        check(social.Observation.NearbyFish.Count == 3 && social.Observation.NearbyFish.All(x => x.FishId != "far"), "closest three bounded");
        check(social.Observation.NearbyFish.Single(x => x.FishId == "stranger").Relationship == null, "proximity is not affinity");
        check(social.Proposal.Action == FishActionType.Socialize && social.Proposal.TargetFishId == "B", "bond B beats rival C despite C closer");
        var copy = partners[1].Relationship; copy.affinity = 0;
        check(partners[1].Relationship.affinity == 8, "relationship detached defensive copy");
        d.nearbyFish = new[] { new NearbyFishObservation("locked", "goldfish", 1, FishLifeStage.Adult, false) };
        check(!UtilityTeacherReport.Evaluate(d).Evaluation.Candidates.Single(x => x.Action == FishActionType.Socialize).Eligible, "busy neighbor excluded");
        d.curiosity = 10; d.objects = new[] { UtilityTeacherReport.Object(true) };
        var inspection = UtilityTeacherReport.Evaluate(d);
        check(inspection.Proposal.Action == FishActionType.InspectObject && inspection.Proposal.TargetObject.Category == FishObjectCategory.Castle && inspection.Proposal.TargetObject.RuntimeId == "castle-1" && inspection.Proposal.TargetPosition.HasValue, "typed inspection");
        d.objects = new[] { UtilityTeacherReport.Object(false) };
        check(UtilityTeacherReport.Evaluate(d).Proposal.TargetObject.Category == FishObjectCategory.Reef, "typed reef location");
        d.objects = new[] { new FishObjectObservation("reef-1", FishObjectCategory.Reef, Vector2.zero, 0, true),
            new FishObjectObservation("castle-1", FishObjectCategory.Castle, Vector2.zero, 0, true) };
        var tie = UtilityTeacherReport.Evaluate(d);
        check(tie.Evaluation.Margin == 0 && tie.Evaluation.Quality == UtilityTeacherQuality.Ambiguous && tie.Proposal.Confidence == 1, "tie ambiguous separate from confidence");
        BrainTrainingSample sample;
        check(BrainTrainingSample.TryCreate(tie.Observation, tie.Context, tie.Proposal, tie.Evaluation, new FishUtilitySettings(), out sample) && sample.TeacherSettings != null, "reproducible training boundary without recording");
        check(!BrainTrainingSample.TryCreate(tie.Observation, tie.Context, tie.Proposal, social.Evaluation, null, out sample), "mismatched diagnostics rejected");
        var forged = new FishObjectObservation("not-observed", FishObjectCategory.Castle, Vector2.one, 1, true);
        check(FishProposalValidator.Validate(new FishActionProposal(tie.Context, FishActionType.InspectObject, 1, 1,
            FishReasonCode.UtilityWinner, FishTargetType.Object, forged.Position, targetObject: forged), tie.Context) == FishProposalRejection.Invalid, "unobserved object rejected");
        check(FishProposalValidator.Validate(new FishActionProposal(social.Context, FishActionType.Socialize, 1, 1,
            FishReasonCode.UtilityWinner, FishTargetType.Fish, targetFishId: "invented"), social.Context) == FishProposalRejection.Invalid, "unobserved fish rejected");
        d.objects = new[] { forged, forged, new FishObjectObservation("bad", (FishObjectCategory)999, Vector2.zero, 1, true),
            new FishObjectObservation("", FishObjectCategory.Castle, Vector2.zero, 1, true), new FishObjectObservation("nan", FishObjectCategory.Castle, Vector2.zero, float.NaN, true) };
        check(FishObservation.FromData(d).Objects.Count == 1, "malformed and duplicate objects excluded");
        d.nearbyFish = new[] { partners[1], partners[1], UtilityTeacherReport.Partner(d.fishId, 0, 10, 0), UtilityTeacherReport.Partner("invalid", float.NaN, 10, 0) };
        check(FishObservation.FromData(d).NearbyFish.Count == 1, "self duplicate and malformed nearby fish excluded");
        var margins = new[] { 0f, 0.029f, 0.03f, 0.149f, 0.15f, 1f };
        var expectedQuality = new[] { UtilityTeacherQuality.Ambiguous, UtilityTeacherQuality.Ambiguous, UtilityTeacherQuality.Competitive,
            UtilityTeacherQuality.Competitive, UtilityTeacherQuality.Clear, UtilityTeacherQuality.Clear };
        for (int i = 0; i < margins.Length; i++)
        {
            var scores = new System.Collections.Generic.List<UtilityScore> { new UtilityScore(FishActionType.Explore, UtilityExclusion.None,
                margins[i], new System.Collections.Generic.List<UtilityContribution>()) };
            var evaluation = new UtilityEvaluation(FishUtilityScenarios.Timestamp, scores, new System.Collections.Generic.List<UtilityMemoryEffect>());
            check(evaluation.Quality == expectedQuality[i], "teacher quality threshold " + margins[i]);
        }
        for (int mask = 0; mask < 256; mask++) for (int restriction = 0; restriction < 8; restriction++) for (int memory = 0; memory < 3; memory++)
        {
            var state = UtilityTeacherReport.Data(mask * 24 + restriction * 3 + memory);
            state.scattering = restriction == 1 || restriction == 5;
            state.courting = restriction == 2 || restriction == 5;
            state.onPath = restriction == 3; state.feeding = restriction == 4;
            var observation = FishObservation.FromData(state);
            var locked = restriction == 6 ? new FishActionRestrictions(FishActionLock.External, FishActionOwner.External, false) :
                restriction == 7 ? new FishActionRestrictions(FishActionLock.ProtectedFeeding, FishActionOwner.Feeding, false, FishActionType.SeekFood) : null;
            var memories = memory == 0 ? new FishMemory[0] : new[] { FishUtilityScenarios.PlayerMemory(memory == 1) };
            var context = new FishBrainContext(observation, (FishCapability)mask, 1, FishMemoryContext.FromData(memories), restrictions: locked);
            var evaluator = new UtilityBehaviorBrain(); var proposal = evaluator.Evaluate(observation, context);
            check(FishProposalValidator.Validate(proposal, context) == FishProposalRejection.None, "capability/restriction/memory matrix valid");
            check(FishCapabilities.Supports(context.Capabilities, proposal.Action) && context.Restrictions.Allows(proposal.Action) &&
                FishActionRestrictions.FromObservation(observation).Allows(proposal.Action), "both authoritative and explicit locks respected");
        }
        foreach (var pair in FishUtilityScenarios.Pairs())
        {
            var low = new UtilityBehaviorBrain(); var high = new UtilityBehaviorBrain();
            var lo = FishObservation.FromData(pair.Lower.State); var hi = FishObservation.FromData(pair.Higher.State);
            low.Evaluate(lo, pair.Lower.Context(lo)); high.Evaluate(hi, pair.Higher.Context(hi));
            foreach (var action in pair.Actions) check(high.LastEvaluation.Candidates.Single(x => x.Action == action).Score > low.LastEvaluation.Candidates.Single(x => x.Action == action).Score, "controlled tendency " + pair.Name);
        }
        check(UnityEngine.Random.state.Equals(rng) && PlayerPrefs.GetString("pf_tank_v1", "") == save, "no gameplay RNG or player save mutation");
        return "PASS: " + passed + " world/teacher checks; 6272-case deterministic sweep repeated plus 6144 capability/restriction/memory cases; targets, safety, traits, memory and relationship checks. Prior suites additionally cover all species, clone independence, previews and memory immutability.";
    }
}
