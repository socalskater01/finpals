// One passive subscriber, no per-fish static registry or Update loop.
public static class FishMemoryRecorder
{
    public static void EnsureSubscribed()
    {
        // Safe even after SubsystemRegistration clears the bus with domain reload off.
        FishGameplayEvents.Occurred -= Observe;
        FishGameplayEvents.Occurred += Observe;
    }

    static FishMemoryComponent Find(string id)
    {
        if (!FishMemoryRules.HasId(id)) return null;
        foreach (var fish in FishController.All)
        {
            if (fish == null) continue;
            var identity = fish.GetComponent<FishIdentity>();
            if (identity != null && identity.IsPersistent && identity.Id == id)
                return fish.GetComponent<FishMemoryComponent>();
        }
        return null;
    }

    static void Observe(FishGameplayEvent e)
    {
        var subject = Find(e.SubjectFishId);
        if (subject == null) return;
        if (e.Type == FishGameplayEventType.FishBreedingCompleted)
        {
            var partner = Find(e.RelatedFishId);
            if (partner == null || partner == subject) return;
            if (subject.Accept(e)) subject.Relationships.ObserveBreeding(partner.OwnerId, e.TimestampUnixMs);
            if (partner.Accept(e)) partner.Relationships.ObserveBreeding(subject.OwnerId, e.TimestampUnixMs);
            return;
        }
        if (!FishMemoryRules.TryBuild(e, out var memory) || !subject.Accept(e)) return;
        subject.Memories.Add(memory);
        if (e.Type == FishGameplayEventType.FishBorn)
        {
            subject.Relationships.ObserveParent(e.RelatedFishId, e.TimestampUnixMs);
            if (e.SecondRelatedFishId != e.RelatedFishId)
                subject.Relationships.ObserveParent(e.SecondRelatedFishId, e.TimestampUnixMs);
        }
    }
}
