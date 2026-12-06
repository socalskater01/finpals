using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum FishDialogueIntentType
{
    None, Greeting, HappyToSeePlayer, RequestFood, VeryHungry, Tired, Stressed,
    ThankForFood, ThankForSoothe, ReactToStartle, NoticeObject, CuriousAboutObject,
    CommentOnFriend, CommentOnRival, FeelingSocial, FeelingIndependent,
    RememberPositivePlayerEvent, RememberNegativePlayerEvent, IdleThought
}
public enum FishDialogueTone { Neutral, Bold, Shy, Social, Independent, Curious }
public enum FishDialogueTier { Low, Medium, High }
public enum FishDialogueSuppression { None, NoOpportunity, Cooldown, Repetition, BubbleLimit, GlobalSpacing, LowerPriority }
public enum FishDialogueReason { NoContext, ConfirmedEvent, SurvivalNeed, PlayerReturn, ObservedRelationship, ActualMemory, ObservedObject, Personality, QuietMoment }

[Serializable]
public sealed class FishDialogueSettings
{
    public float normalCooldown = 120, importantCooldown = 20, repeatIntentCooldown = 300;
    public float initialStagger = 12, fadeSeconds = .2f, globalGap = 20;          // calm pass: bubbles come less often
    public float highTierGap = 60, mediumTierGap = 120, lowTierGap = 300;
    public float memoryTankGap = 180;
    public float idleInitialDelay = 180, idleCooldown = 360, objectRepeatCooldown = 600, memoryRepeatCooldown = 600;
    public float evaluationInterval = 2, shortDuration = 2.6f, normalDuration = 3.5f, longDuration = 4.5f;
    public int maximumBubbles = 1, recentTemplateCount = 4;
    public float eventWindow = 15, memoryWindow = 86400, returnAbsence = 60, greetingWindow = 18;
    public float hungryThreshold = 6, veryHungryThreshold = 9, tiredThreshold = 3, stressedThreshold = 6;
    public float affinityThreshold = 7, rivalryThreshold = 6, relationshipDistance = 3.5f, objectDistance = 3.5f;
    public float supportFontSize = 36, bubbleWidth = 420, edgePadding = 20, hudInset = 112;
    public FishDialogueSettings Copy() => (FishDialogueSettings)MemberwiseClone();
    public float TierGap(FishDialogueTier tier) => Math.Max(globalGap, tier == FishDialogueTier.High ? highTierGap : tier == FishDialogueTier.Medium ? mediumTierGap : lowTierGap);
    public float Duration(string text)
    {
        int words = 0; bool inWord = false;
        foreach (char c in text ?? "") { if (char.IsWhiteSpace(c)) inWord = false; else if (!inWord) { words++; inWord = true; } }
        return Mathf.Clamp(words <= 4 ? shortDuration : words <= 8 ? normalDuration : longDuration, 2, 5);
    }
}

// A bounded read-only adapter. No controller setters, scene references, memory recall,
// or brain commands cross the dialogue boundary. Names are not interpolated into TMP.
public sealed class FishDialogueContext
{
    public FishObservation Observation { get; }
    public long NowUnixMs { get; }
    public bool GreetingOpportunity { get; }
    public bool IdleOpportunity { get; }
    public FishGameplayEvent? RecentEvent { get; }
    readonly FishMemory[] memories;
    public IReadOnlyList<FishMemory> Memories => Array.AsReadOnly(memories.Select(x => x.Copy()).ToArray());
    public bool Valid => Observation != null && Observation.IsPersistent && FishMemoryRules.HasId(Observation.FishId);
    public FishDialogueContext(FishObservation observation, long nowUnixMs, IEnumerable<FishMemory> memories = null,
        FishGameplayEvent? recentEvent = null, bool greeting = false, bool idle = false)
    {
        Observation = observation; NowUnixMs = nowUnixMs; GreetingOpportunity = greeting; IdleOpportunity = idle;
        this.memories = (memories ?? Enumerable.Empty<FishMemory>()).Where(x => x != null).Take(3).Select(x => x.Copy()).ToArray();
        RecentEvent = recentEvent.HasValue && observation != null && recentEvent.Value.SubjectFishId == observation.FishId ? recentEvent : null;
    }
    public static FishDialogueContext Capture(FishController fish, FishGameplayEvent? recentEvent = null, bool greeting = false, bool idle = false)
    {
        var o = FishObservation.Capture(fish);
        var m = fish.GetComponent<FishMemoryComponent>();
        return new FishDialogueContext(o, o.TimestampUnixMs, m?.Memories?.GetImportantMemories(3), recentEvent, greeting, idle);
    }
}

public sealed class FishDialogueIntent
{
    public FishDialogueIntentType Type { get; }
    public FishDialogueReason Reason { get; }
    public int Priority { get; }
    public string FishId { get; }
    public string MemoryId { get; }
    public string RelatedFishId { get; }
    public string EventId { get; }
    public FishObjectObservation Object { get; }
    public bool Important => Reason == FishDialogueReason.ConfirmedEvent;
    public FishDialogueTier Tier => Type == FishDialogueIntentType.None || Type == FishDialogueIntentType.IdleThought ||
        Type == FishDialogueIntentType.FeelingSocial || Type == FishDialogueIntentType.FeelingIndependent ? FishDialogueTier.Low :
        Important || Type == FishDialogueIntentType.VeryHungry || Reason == FishDialogueReason.ActualMemory ? FishDialogueTier.High : FishDialogueTier.Medium;
    internal FishDialogueIntent(FishDialogueContext c, FishDialogueIntentType type, FishDialogueReason reason, int priority,
        string memory = null, string related = null, FishObjectObservation obj = null, string eventId = null)
    { FishId = c?.Observation?.FishId; Type = type; Reason = reason; Priority = priority; MemoryId = memory; RelatedFishId = related; Object = obj; EventId = eventId; }
}

public sealed class FishDialogueLine
{
    public string TemplateId { get; }
    public string Text { get; }
    public FishDialogueTone Tone { get; }
    public FishDialogueLine(string id, string text, FishDialogueTone tone) { TemplateId = id; Text = text; Tone = tone; }
}
