using System.Collections.Generic;
using System.Linq;

public enum UtilityExclusion { None, Capability, Restriction, ActiveFlee, MissingTarget, InactiveFlee, FeedingPriority }
public enum UtilityFactor { Baseline, Hunger, Fatigue, Stress, Curiosity, Boldness, Social, Trust, Affinity, Familiarity, Rivalry, PlayerMemory, Night, ActiveFlee, Normalization, InspectionDistance }
public enum UtilityMemoryRelevance { Irrelevant, Future, OtherSubject, PositivePlayer, NegativePlayer }
public enum UtilityTeacherQuality { Ambiguous, Competitive, Clear }
public sealed class UtilityMemoryEffect
{
    public string MemoryId { get; }
    public UtilityMemoryRelevance Relevance { get; }
    public double AgeSeconds { get; }
    public float Importance { get; }
    public float Decay { get; }
    public float SignedInfluence { get; }
    public UtilityMemoryEffect(string id, UtilityMemoryRelevance relevance, double age, float importance, float decay, float influence)
    { MemoryId = id; Relevance = relevance; AgeSeconds = age; Importance = importance; Decay = decay; SignedInfluence = influence; }
}
public sealed class UtilityContribution
{
    public UtilityFactor Factor { get; }
    public float Amount { get; }
    public float SourceValue { get; }
    public UtilityContribution(UtilityFactor factor, float amount, float sourceValue) { Factor = factor; Amount = amount; SourceValue = sourceValue; }
}
public sealed class UtilityScore
{
    public FishActionType Action { get; }
    public UtilityExclusion Exclusion { get; }
    public bool Eligible => Exclusion == UtilityExclusion.None;
    public float Score { get; }
    public IReadOnlyList<UtilityContribution> Contributions { get; }
    public UtilityScore(FishActionType action, UtilityExclusion exclusion, float score, List<UtilityContribution> contributions)
    { Action = action; Exclusion = exclusion; Score = score; Contributions = contributions.AsReadOnly(); }
}
public sealed class UtilityEvaluation
{
    public float WinningUtility => Winner?.Score ?? 0;
    public float RunnerUpUtility => RunnerUp?.Score ?? 0;
    public float Margin => WinningUtility - RunnerUpUtility;
    public int EligibleActionCount { get; }
    public UtilityTeacherQuality Quality { get; }
    public long TimestampUnixMs { get; }
    public IReadOnlyList<UtilityScore> Candidates { get; }
    public UtilityScore Winner { get; }
    public UtilityScore RunnerUp { get; }
    public IReadOnlyList<UtilityMemoryEffect> MemoryEffects { get; }
    public UtilityEvaluation(long timestamp, List<UtilityScore> scores, List<UtilityMemoryEffect> memoryEffects, FishUtilitySettings settings = null)
    {
        TimestampUnixMs = timestamp; Candidates = scores.AsReadOnly();
        MemoryEffects = memoryEffects.AsReadOnly();
        // Stable action enum order breaks ties; zero scores never win.
        var ranked = scores.Where(x => x.Eligible && x.Score > 0).OrderByDescending(x => x.Score).ThenBy(x => x.Action).ToList();
        Winner = ranked.FirstOrDefault(); RunnerUp = ranked.Skip(1).FirstOrDefault();
        EligibleActionCount = scores.Count(x => x.Eligible);
        var config = settings ?? new FishUtilitySettings();
        float low = FishUtilitySettings.Weight(config.competitiveMargin), high = System.Math.Max(low, FishUtilitySettings.Weight(config.clearMargin));
        Quality = Winner == null || Margin < low ? UtilityTeacherQuality.Ambiguous : Margin < high ? UtilityTeacherQuality.Competitive : UtilityTeacherQuality.Clear;
    }
}
