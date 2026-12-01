using System;
using System.Collections.Generic;

public enum FishMemoryType { FedByPlayer, StartledByPlayer, SoothedByPlayer, Born, Renamed, StageChanged }
public enum FishMemoryValence { Neutral, Positive, Negative }
public enum FishMemoryCategory { Player, LifeEvent }

[Serializable]
public sealed class FishMemory
{
    public string memoryId, eventId;
    public FishMemoryType type;
    public long timestampUnixMs;
    public string subjectFishId, relatedFishId, secondRelatedFishId;
    public FishMemoryCategory category;
    public FishMemoryValence valence;
    public int importance;
    public bool hasValue;
    public float value;
    public string detail; // e.g. a display name, never generated prose
    public int recallCount;
    public long lastRecalledUnixMs;
    public FishMemory Copy() => (FishMemory)MemberwiseClone();
}

[Serializable]
public sealed class FishEventReceipt
{
    public string eventId, relatedFishId, secondRelatedFishId, metadata;
    public FishGameplayEventType type;
    public long timestampUnixMs;
    public bool hasValue;
    public float value;
    public FishEventReceipt Copy() => (FishEventReceipt)MemberwiseClone();
}

[Serializable]
public sealed class FishExperienceSave
{
    public int maxMemories = FishMemoryRules.DefaultCapacity;
    public int maxRelationships = FishMemoryRules.DefaultCapacity;
    public List<FishMemory> memories = new List<FishMemory>();
    public List<FishRelationship> relationships = new List<FishRelationship>();
    public List<FishEventReceipt> recentEvents = new List<FishEventReceipt>();
}

// All Phase 2 policy constants live here. They affect passive data only.
public static class FishMemoryRules
{
    public const int DefaultCapacity = 32, HardCapacity = 128, ReceiptCapacity = 128;
    public const long DuplicateWindowMs = 250;
    public const float ParentFamiliarity = 2f, ParentAffinity = 1f;
    public const float BreedingFamiliarity = 1f, BreedingAffinity = 0.5f;

    public static bool TryBuild(FishGameplayEvent e, out FishMemory memory)
    {
        memory = new FishMemory
        {
            memoryId = e.EventId, eventId = e.EventId, timestampUnixMs = e.TimestampUnixMs,
            subjectFishId = e.SubjectFishId, relatedFishId = e.RelatedFishId,
            secondRelatedFishId = e.SecondRelatedFishId, category = FishMemoryCategory.Player,
            hasValue = e.Value.HasValue, value = e.Value.GetValueOrDefault(), detail = Small(e.Metadata)
        };
        switch (e.Type)
        {
            case FishGameplayEventType.FishFed:
                memory.type = FishMemoryType.FedByPlayer; memory.valence = FishMemoryValence.Positive; memory.importance = 4; break;
            case FishGameplayEventType.FishStartled:
                memory.type = FishMemoryType.StartledByPlayer; memory.valence = FishMemoryValence.Negative; memory.importance = 6; break;
            case FishGameplayEventType.FishSoothed:
                memory.type = FishMemoryType.SoothedByPlayer; memory.valence = FishMemoryValence.Positive; memory.importance = 4; break;
            case FishGameplayEventType.FishBorn:
                memory.type = FishMemoryType.Born; memory.valence = FishMemoryValence.Positive; memory.importance = 10; memory.category = FishMemoryCategory.LifeEvent; break;
            case FishGameplayEventType.FishRenamed:
                memory.type = FishMemoryType.Renamed; memory.importance = 3; break;
            case FishGameplayEventType.FishStageChanged:
                memory.type = FishMemoryType.StageChanged; memory.valence = FishMemoryValence.Positive; memory.importance = 7; memory.category = FishMemoryCategory.LifeEvent; break;
            default: memory = null; return false;
        }
        return true;
    }

    public static string Small(string text) => text == null ? null : text.Substring(0, Math.Min(64, text.Length));
    public static bool HasId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128;
}
