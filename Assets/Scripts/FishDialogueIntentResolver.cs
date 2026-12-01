using System.Linq;

// Pure intent selection. A shadow proposal is deliberately not evidence that an action occurred.
public sealed class FishDialogueIntentResolver
{
    readonly FishDialogueSettings settings;
    public FishDialogueIntentResolver(FishDialogueSettings settings = null) { this.settings = (settings ?? new FishDialogueSettings()).Copy(); }
    public FishDialogueIntent Resolve(FishDialogueContext c)
    {
        if (c == null || !c.Valid) return new FishDialogueIntent(c, FishDialogueIntentType.None, FishDialogueReason.NoContext, 0);
        var o = c.Observation; var s = settings;
        if (c.RecentEvent.HasValue)
        {
            var e = c.RecentEvent.Value; double age = (c.NowUnixMs - (double)e.TimestampUnixMs) / 1000;
            if (age >= 0 && age <= s.eventWindow && FishMemoryRules.HasId(e.EventId))
            {
                if (e.Type == FishGameplayEventType.FishStartled) return Event(c, FishDialogueIntentType.ReactToStartle, e.EventId, 100);
                // A newer active startle/stress takes precedence over stale gratitude.
                if (!o.IsScattering && o.Stress < s.stressedThreshold)
                {
                    if (e.Type == FishGameplayEventType.FishFed && o.Hunger < s.hungryThreshold) return Event(c, FishDialogueIntentType.ThankForFood, e.EventId, 90);
                    if (e.Type == FishGameplayEventType.FishSoothed) return Event(c, FishDialogueIntentType.ThankForSoothe, e.EventId, 85);
                }
            }
        }
        if (o.IsScattering || o.Stress >= s.stressedThreshold) return State(c, FishDialogueIntentType.Stressed, 95);
        if (o.Hunger >= s.veryHungryThreshold) return State(c, FishDialogueIntentType.VeryHungry, 80);
        if (o.Energy <= s.tiredThreshold) return State(c, FishDialogueIntentType.Tired, 75);
        if (o.Hunger >= s.hungryThreshold) return State(c, FishDialogueIntentType.RequestFood, 70);
        if (c.GreetingOpportunity) return new FishDialogueIntent(c, o.Trust >= 6 ? FishDialogueIntentType.HappyToSeePlayer : FishDialogueIntentType.Greeting, FishDialogueReason.PlayerReturn, 60);
        var relationship = o.NearbyFish.Where(x => x.Available && x.FishId != o.FishId && FishMemoryRules.HasId(x.FishId) && x.Distance <= s.relationshipDistance)
            .Select(x => new { Fish = x, Relation = x.Relationship }).Where(x => x.Relation != null && x.Relation.otherFishId == x.Fish.FishId)
            .OrderByDescending(x => x.Relation.rivalry).ThenByDescending(x => x.Relation.affinity).ThenBy(x => x.Fish.FishId, System.StringComparer.Ordinal).ToList();
        var rival = relationship.FirstOrDefault(x => x.Relation.rivalry >= s.rivalryThreshold);
        if (rival != null) return new FishDialogueIntent(c, FishDialogueIntentType.CommentOnRival, FishDialogueReason.ObservedRelationship, 55, related: rival.Fish.FishId);
        var friend = relationship.Where(x => x.Relation.affinity >= s.affinityThreshold && x.Relation.rivalry < s.rivalryThreshold)
            .OrderByDescending(x => x.Relation.affinity).ThenBy(x => x.Fish.FishId, System.StringComparer.Ordinal).FirstOrDefault();
        if (friend != null && o.Social >= 6) return new FishDialogueIntent(c, FishDialogueIntentType.CommentOnFriend, FishDialogueReason.ObservedRelationship, 50, related: friend.Fish.FishId);
        var memory = c.Memories.Where(x => x.subjectFishId == o.FishId && FishMemoryRules.HasId(x.memoryId) &&
            x.timestampUnixMs <= c.NowUnixMs && c.NowUnixMs - (double)x.timestampUnixMs <= s.memoryWindow * 1000 &&
            ((x.type == FishMemoryType.StartledByPlayer && x.valence == FishMemoryValence.Negative) ||
             ((x.type == FishMemoryType.FedByPlayer || x.type == FishMemoryType.SoothedByPlayer) && x.valence == FishMemoryValence.Positive)))
            .OrderByDescending(x => x.timestampUnixMs).ThenByDescending(x => x.importance).ThenBy(x => x.memoryId, System.StringComparer.Ordinal).FirstOrDefault();
        if (memory != null) return new FishDialogueIntent(c, memory.valence == FishMemoryValence.Negative ? FishDialogueIntentType.RememberNegativePlayerEvent : FishDialogueIntentType.RememberPositivePlayerEvent,
            FishDialogueReason.ActualMemory, 45, memory: memory.memoryId);
        var obj = o.Objects.Where(x => x.IsValid && x.Interactable && x.Distance <= s.objectDistance && x.Category != FishObjectCategory.Food && x.Category != FishObjectCategory.Wall)
            .OrderBy(x => x.Distance).ThenBy(x => x.RuntimeId, System.StringComparer.Ordinal).FirstOrDefault();
        if (obj != null && o.Curiosity >= 4 && c.NowUnixMs >= o.TimestampUnixMs && c.NowUnixMs - (double)o.TimestampUnixMs <= (s.evaluationInterval + 2) * 1000)
            return new FishDialogueIntent(c, o.Curiosity >= 7 ? FishDialogueIntentType.CuriousAboutObject : FishDialogueIntentType.NoticeObject, FishDialogueReason.ObservedObject, 35, obj: obj);
        if (c.IdleOpportunity)
        {
            if (o.Social >= 7) return new FishDialogueIntent(c, FishDialogueIntentType.FeelingSocial, FishDialogueReason.Personality, 20);
            if (o.Social <= 3) return new FishDialogueIntent(c, FishDialogueIntentType.FeelingIndependent, FishDialogueReason.Personality, 20);
            return new FishDialogueIntent(c, FishDialogueIntentType.IdleThought, FishDialogueReason.QuietMoment, 10);
        }
        return new FishDialogueIntent(c, FishDialogueIntentType.None, FishDialogueReason.NoContext, 0);
    }
    static FishDialogueIntent State(FishDialogueContext c, FishDialogueIntentType type, int priority) => new FishDialogueIntent(c, type, FishDialogueReason.SurvivalNeed, priority);
    static FishDialogueIntent Event(FishDialogueContext c, FishDialogueIntentType type, string id, int priority) => new FishDialogueIntent(c, type, FishDialogueReason.ConfirmedEvent, priority, eventId: id);
}
