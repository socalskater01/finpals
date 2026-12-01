using System;
using UnityEngine;

public enum FishGameplayEventType
{
    FishFed, FishStartled, FishSoothed, FishBorn,
    FishRenamed, FishStageChanged, PlayerDroppedFood, FishBreedingCompleted
}

// A confirmed experience, not a command. No references to live fish escape here.
// StageChanged.Value = new stage; Renamed.Metadata = new display name;
// Born.RelatedFishId = mother (both parents are also retained by FishIdentity).
// Soothed is emitted once per fish per player hold; DroppedFood has no subject.
public readonly struct FishGameplayEvent
{
    public FishGameplayEventType Type { get; }
    public long TimestampUnixMs { get; }
    public string SubjectFishId { get; }
    public string RelatedFishId { get; }
    public float? Value { get; }
    public string Metadata { get; }
    public string EventId { get; }
    public string SecondRelatedFishId { get; }

    public FishGameplayEvent(FishGameplayEventType type, string subjectFishId = null,
        string relatedFishId = null, float? value = null, string metadata = null,
        string eventId = null, long? timestampUnixMs = null, string secondRelatedFishId = null)
    {
        Type = type;
        TimestampUnixMs = timestampUnixMs ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        EventId = eventId ?? Guid.NewGuid().ToString("N");
        SecondRelatedFishId = secondRelatedFishId;
        SubjectFishId = subjectFishId;
        RelatedFishId = relatedFishId;
        Value = value;
        Metadata = metadata;
    }
}

public static class FishGameplayEvents
{
    public static event Action<FishGameplayEvent> Occurred;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Occurred = null; }

    // Preview fish are deliberately excluded. This method never creates identity.
    public static void Emit(FishGameplayEventType type, Component subject,
        string relatedFishId = null, float? value = null, string metadata = null, string secondRelatedFishId = null)
    {
        var identity = subject != null ? subject.GetComponent<FishIdentity>() : null;
        if (identity == null || !identity.IsPersistent) return;
        Publish(new FishGameplayEvent(type, identity.Id, relatedFishId, value, metadata, secondRelatedFishId: secondRelatedFishId));
    }

    public static void Publish(FishGameplayEvent experience)
    {
        FishMemoryRecorder.EnsureSubscribed();
        var listeners = Occurred;
        if (listeners == null) return;
        foreach (Action<FishGameplayEvent> listener in listeners.GetInvocationList())
        {
            // A failed observer must not interrupt feeding, rewards or other gameplay.
            try { listener(experience); }
            catch (Exception e) { Debug.LogWarning("[FishGameplayEvents] Observer failed: " + e.Message); }
        }
    }
}
