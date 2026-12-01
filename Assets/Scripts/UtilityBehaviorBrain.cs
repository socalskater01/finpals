using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Pure detached input -> proposal. No scene queries, clocks, RNG, stores, or executors.
public sealed class UtilityBehaviorBrain : IBehaviorBrain
{
    readonly FishUtilitySettings settings;
    public UtilityEvaluation LastEvaluation { get; private set; }
    public UtilityBehaviorBrain(FishUtilitySettings settings = null) { this.settings = (settings ?? new FishUtilitySettings()).Copy(); }
    static float W(float x) => FishUtilitySettings.Weight(x);
    static float N(float x) => W(x / 10f);
    static bool Position(Vector2? p) => p.HasValue && Finite(p.Value.x) && Finite(p.Value.y);
    static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);

    public FishActionProposal Evaluate(FishObservation o, FishBrainContext c)
    {
        if (o == null || c == null) throw new ArgumentNullException(o == null ? nameof(o) : nameof(c));
        var scores = new List<UtilityScore>(8);
        var memoryEffects = MemoryEffects(c, o.TimestampUnixMs);
        for (int i = (int)FishActionType.Explore; i <= (int)FishActionType.InspectObject; i++)
        {
            var action = (FishActionType)i; var exclusion = Eligible(action, o, c);
            scores.Add(exclusion == UtilityExclusion.None ? Score(action, o, c, memoryEffects) : new UtilityScore(action, exclusion, 0, new List<UtilityContribution>()));
        }
        LastEvaluation = new UtilityEvaluation(o.TimestampUnixMs, scores, memoryEffects, settings);
        var winner = LastEvaluation.Winner;
        FishActionType selected = winner != null ? winner.Action : FishActionType.None;
        FishTargetType target = FishTargetType.None; Vector2? position = null; string fishId = null;
        FishObjectObservation targetObject = null;
        switch (selected)
        {
            case FishActionType.SeekFood: target = FishTargetType.Food; position = o.NearestFoodPosition; break;
            case FishActionType.ApproachPlayer: target = FishTargetType.Player; position = o.PlayerPosition; break;
            case FishActionType.Socialize: target = FishTargetType.Fish; fishId = SocialTarget(o, c)?.FishId; break;
            case FishActionType.InspectLocation: target = FishTargetType.Location; targetObject = InspectTarget(o, false); position = targetObject?.Position ?? o.InspectionPosition; break;
            case FishActionType.InspectObject: target = FishTargetType.Object; targetObject = InspectTarget(o, true); position = targetObject?.Position ?? o.InspectionObjectPosition; break;
        }
        return new FishActionProposal(c, selected, winner?.Score ?? 0, 1, winner == null ? FishReasonCode.NoEligibleUtility : FishReasonCode.UtilityWinner,
            target, position, fishId, o.TimestampUnixMs, targetObject);
    }

    UtilityExclusion Eligible(FishActionType a, FishObservation o, FishBrainContext c)
    {
        if (!FishCapabilities.Supports(c.Capabilities, a)) return UtilityExclusion.Capability;
        if (!c.Restrictions.Allows(a) || !FishActionRestrictions.FromObservation(o).Allows(a)) return UtilityExclusion.Restriction;
        bool fleeing = o.IsScattering || c.ActionLock == FishActionLock.Flee;
        if (fleeing && a != FishActionType.Flee) return UtilityExclusion.ActiveFlee;
        if (a == FishActionType.Flee && !fleeing) return UtilityExclusion.InactiveFlee;
        if (a == FishActionType.SeekFood && (!o.HasNearestFood || !Position(o.NearestFoodPosition))) return UtilityExclusion.MissingTarget;
        if (a == FishActionType.ApproachPlayer)
        {
            if (o.IsFeeding || (o.HasNearestFood && o.Hunger >= c.HungerToEat)) return UtilityExclusion.FeedingPriority;
            if (!Position(o.PlayerPosition)) return UtilityExclusion.MissingTarget;
        }
        if (a == FishActionType.Socialize && SocialTarget(o, c) == null) return UtilityExclusion.MissingTarget;
        if (a == FishActionType.InspectLocation && InspectTarget(o, false) == null && (o.Player != null || !Position(o.InspectionPosition))) return UtilityExclusion.MissingTarget;
        if (a == FishActionType.InspectObject && InspectTarget(o, true) == null && (o.Player != null || !Position(o.InspectionObjectPosition))) return UtilityExclusion.MissingTarget;
        return UtilityExclusion.None;
    }

    UtilityScore Score(FishActionType action, FishObservation o, FishBrainContext c, List<UtilityMemoryEffect> memoryEffects)
    {
        var s = settings; var contributions = new List<UtilityContribution>(); float total = 0;
        Action<UtilityFactor, float, float> add = (factor, amount, source) => { contributions.Add(new UtilityContribution(factor, amount, source)); total += amount; };
        float hunger = N(o.Hunger), fatigue = 1 - N(o.Energy), stress = N(o.Stress), bold = N(o.Bold), curious = N(o.Curiosity), social = N(o.Social), trust = N(o.Trust);
        float pressure = o.HasNearestFood ? hunger * hunger : 0;
        float stressCost = stress * (1 - W(s.boldStressResistance) * bold);
        switch (action)
        {
            case FishActionType.Flee: add(UtilityFactor.ActiveFlee, 1, 1); break;
            case FishActionType.SeekFood:
                add(UtilityFactor.Hunger, W(s.foodWeight) * hunger * hunger * hunger, hunger);
                add(UtilityFactor.Stress, -W(s.foodStress) * stress * hunger, stress); break;
            case FishActionType.Rest:
                add(UtilityFactor.Fatigue, W(s.restWeight) * fatigue * fatigue, fatigue);
                add(UtilityFactor.Hunger, -W(s.restHunger) * pressure, pressure);
                if (o.DayPhase == FishDayPhase.Night) add(UtilityFactor.Night, W(s.nightRest) * fatigue, fatigue); break;
            case FishActionType.Explore:
                add(UtilityFactor.Baseline, W(s.exploreBase), 1);
                add(UtilityFactor.Curiosity, W(s.exploreCuriosity) * curious, curious);
                add(UtilityFactor.Boldness, W(s.exploreBold) * bold, bold);
                add(UtilityFactor.Hunger, -W(s.exploreHunger) * pressure, pressure);
                add(UtilityFactor.Fatigue, -W(s.exploreFatigue) * fatigue, fatigue);
                add(UtilityFactor.Stress, -W(s.ordinaryStress) * stressCost, stress); break;
            case FishActionType.InspectLocation:
            case FishActionType.InspectObject:
                add(UtilityFactor.Baseline, W(s.inspectBase), 1);
                add(UtilityFactor.Curiosity, W(s.inspectCuriosity) * curious, curious);
                add(UtilityFactor.Boldness, W(s.inspectBold) * bold, bold);
                // A landmark can interest a fish across an area; examining a concrete
                // object is local. Curiosity and boldness extend that local interest.
                // This is a policy preference, not invented novelty/familiarity data.
                var inspection = InspectTarget(o, action == FishActionType.InspectObject);
                var fallback = action == FishActionType.InspectObject ? o.InspectionObjectPosition : o.InspectionPosition;
                float distance = inspection != null ? inspection.Distance : fallback.HasValue ? Vector2.Distance(o.Position, fallback.Value) : 0;
                float range = action == FishActionType.InspectLocation ? Range(s.landmarkInterestRange, 3.5f) :
                    Range(s.objectInterestRange, 1.5f) + Range(s.objectBoldCuriosityRange, 4f) * curious * bold;
                float distanceCost = Finite(distance) ? Mathf.Max(0, distance) / (Mathf.Max(0, distance) + range) : 1;
                add(UtilityFactor.InspectionDistance, -total * W(s.inspectionDistancePenalty) * distanceCost, distance);
                add(UtilityFactor.Stress, -W(s.ordinaryStress) * stressCost, stress);
                add(UtilityFactor.Hunger, -W(s.inspectHunger) * pressure, pressure);
                add(UtilityFactor.Fatigue, -W(s.inspectFatigue) * fatigue, fatigue); break;
            case FishActionType.Socialize:
                var partner = SocialTarget(o, c); var r = partner?.Relationship; bool known = r != null && r.otherFishId == partner.FishId;
                float affinity = known ? N(r.affinity) : 0, familiarity = known ? N(r.familiarity) : 0, rivalry = known ? N(r.rivalry) : 0;
                add(UtilityFactor.Social, W(s.socialBase) * social, social);
                add(UtilityFactor.Affinity, W(s.socialAffinity) * social * affinity, affinity);
                add(UtilityFactor.Familiarity, W(s.socialFamiliarity) * social * familiarity, familiarity);
                add(UtilityFactor.Rivalry, -W(s.socialRivalry) * rivalry, rivalry);
                add(UtilityFactor.Hunger, -W(s.socialHunger) * pressure, pressure);
                add(UtilityFactor.Fatigue, -W(s.socialFatigue) * fatigue, fatigue);
                add(UtilityFactor.Stress, -W(s.ordinaryStress) * stressCost, stress); break;
            case FishActionType.ApproachPlayer:
                add(UtilityFactor.Trust, W(s.playerTrust) * trust, trust);
                add(UtilityFactor.Social, W(s.playerSocial) * social * trust, social);
                add(UtilityFactor.Stress, -W(s.playerStress) * stress * (1 - trust), stress);
                add(UtilityFactor.Hunger, -W(s.playerHunger) * pressure, pressure);
                add(UtilityFactor.Fatigue, -W(s.playerFatigue) * fatigue, fatigue);
                float influence = 0; foreach (var effect in memoryEffects) influence += effect.SignedInfluence;
                float memory = Mathf.Clamp(influence, -1, 1) * Mathf.Min(FishUtilitySettings.MaximumMemoryModifier, W(settings.memoryModifier));
                add(UtilityFactor.PlayerMemory, memory * trust, memory); break;
        }
        float normalized = Mathf.Clamp01(total);
        if (normalized != total) add(UtilityFactor.Normalization, normalized - total, total);
        return new UtilityScore(action, UtilityExclusion.None, normalized, contributions);
    }

    List<UtilityMemoryEffect> MemoryEffects(FishBrainContext c, long now)
    {
        var effects = new List<UtilityMemoryEffect>(3); int inspected = 0;
        float halfLife = Finite(settings.memoryHalfLifeSeconds) ? Mathf.Max(1, settings.memoryHalfLifeSeconds) : FishUtilitySettings.DefaultMemoryHalfLifeSeconds;
        foreach (var m in c.ImportantMemories)
        {
            if (++inspected > 3) break;
            if (m == null) continue;
            float sign = 0;
            if ((m.type == FishMemoryType.FedByPlayer || m.type == FishMemoryType.SoothedByPlayer) && m.valence == FishMemoryValence.Positive) sign = 1;
            if (m.type == FishMemoryType.StartledByPlayer && m.valence == FishMemoryValence.Negative) sign = -1;
            double seconds = Math.Max(0, ((double)now - m.timestampUnixMs) / 1000);
            var relevance = sign > 0 ? UtilityMemoryRelevance.PositivePlayer : sign < 0 ? UtilityMemoryRelevance.NegativePlayer : UtilityMemoryRelevance.Irrelevant;
            if (m.subjectFishId != c.FishId) { relevance = UtilityMemoryRelevance.OtherSubject; sign = 0; }
            else if (m.timestampUnixMs > now) { relevance = UtilityMemoryRelevance.Future; sign = 0; }
            float importance = Mathf.Clamp01(m.importance / 10f), decay = (float)(1 / (1 + seconds / halfLife));
            effects.Add(new UtilityMemoryEffect(m.memoryId, relevance, seconds, importance, decay, sign * importance * decay));
        }
        return effects;
    }

    NearbyFishObservation SocialTarget(FishObservation o, FishBrainContext c)
    {
        var candidates = o.NearbyFish.Where(x => x.Available && FishMemoryRules.HasId(x.FishId) && x.FishId != o.FishId);
        // Legacy detached Phase 3/4 fixtures retain their explicit single-neighbor contract.
        if (o.Player == null && o.NearbyFish.Count == 0 && o.HasNearestFish && FishMemoryRules.HasId(o.NearestFishId) && o.NearestFishId != o.FishId)
            candidates = new[] { new NearbyFishObservation(o.NearestFishId, null, o.NearestFishDistance ?? 0, FishLifeStage.Adult, true, c.NearbyRelationship) };
        return candidates.OrderByDescending(x => {
            var r = x.Relationship; if (r == null || r.otherFishId != x.FishId) return 0f;
            return W(settings.socialAffinity) * N(o.Social) * N(r.affinity) + W(settings.socialFamiliarity) * N(o.Social) * N(r.familiarity) - W(settings.socialRivalry) * N(r.rivalry);
        }).ThenBy(x => x.Distance).ThenBy(x => x.FishId, StringComparer.Ordinal).FirstOrDefault();
    }
    static FishObjectObservation InspectTarget(FishObservation o, bool obj)
    {
        return o.Objects.Where(x => x.IsValid && x.Interactable && Position(x.Position) && (obj
            ? x.Category != FishObjectCategory.Reef && x.Category != FishObjectCategory.Food && x.Category != FishObjectCategory.Wall
            : x.Category == FishObjectCategory.Reef)).OrderBy(x => x.Distance).ThenBy(x => x.RuntimeId, StringComparer.Ordinal).FirstOrDefault();
    }
    static float Range(float value, float fallback) => Finite(value) ? Mathf.Clamp(value, 0.01f, 100f) : fallback;
}
