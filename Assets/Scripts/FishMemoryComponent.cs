using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FishMemoryComponent : MonoBehaviour
{
    [NonSerialized] string ownerId;
    [NonSerialized] FishMemoryStore memories;
    [NonSerialized] FishRelationshipStore relationships;
    [NonSerialized] List<FishEventReceipt> receipts;
    public string OwnerId => ownerId;
    public FishMemoryStore Memories => memories;
    public FishRelationshipStore Relationships => relationships;

    // Explicit initialization also discards everything on a cloned parent.
    public static FishMemoryComponent Initialize(FishIdentity identity)
    {
        var component = identity.GetComponent<FishMemoryComponent>();
        if (component == null) component = identity.gameObject.AddComponent<FishMemoryComponent>();
        component.ownerId = identity.IsPersistent ? identity.Id : null;
        component.memories = new FishMemoryStore();
        component.relationships = new FishRelationshipStore(component.ownerId);
        component.receipts = new List<FishEventReceipt>();
        return component;
    }

    public FishExperienceSave Export()
    {
        if (!FishMemoryRules.HasId(ownerId)) return null;
        return new FishExperienceSave { maxMemories = memories.Capacity, maxRelationships = relationships.Capacity,
            memories = memories.Export(), relationships = relationships.Export(), recentEvents = receipts.Select(x => x.Copy()).ToList() };
    }

    public void Restore(FishExperienceSave saved, string savedOwnerId)
    {
        if (saved == null || !FishMemoryRules.HasId(ownerId)) return;
        memories.SetCapacity(saved.maxMemories > 0 ? saved.maxMemories : FishMemoryRules.DefaultCapacity);
        relationships.SetCapacity(saved.maxRelationships > 0 ? saved.maxRelationships : FishMemoryRules.DefaultCapacity);
        if (saved.memories != null) foreach (var item in saved.memories)
        {
            if (item == null || !FishMemoryRules.HasId(savedOwnerId) || item.subjectFishId != savedOwnerId) continue;
            var copy = item.Copy(); copy.subjectFishId = ownerId; memories.Add(copy);
        }
        if (saved.relationships != null) foreach (var item in saved.relationships) relationships.Restore(item);
        if (saved.recentEvents != null) foreach (var item in saved.recentEvents)
            if (item != null && FishMemoryRules.HasId(item.eventId)) Remember(item.Copy());
    }

    internal bool Accept(FishGameplayEvent e)
    {
        if (!FishMemoryRules.HasId(ownerId) || !FishMemoryRules.HasId(e.EventId)) return false;
        if (receipts.Any(x => x.eventId == e.EventId) || memories.Export().Any(x => x.eventId == e.EventId)) return false;
        bool duplicate = e.Type != FishGameplayEventType.FishFed && receipts.Any(x =>
            x.type == e.Type && x.relatedFishId == e.RelatedFishId && x.secondRelatedFishId == e.SecondRelatedFishId &&
            x.metadata == FishMemoryRules.Small(e.Metadata) && x.hasValue == e.Value.HasValue &&
            (!x.hasValue || x.value == e.Value.Value) && Math.Abs((double)x.timestampUnixMs - e.TimestampUnixMs) <= FishMemoryRules.DuplicateWindowMs);
        Remember(new FishEventReceipt { eventId = e.EventId, type = e.Type, timestampUnixMs = e.TimestampUnixMs,
            relatedFishId = e.RelatedFishId, secondRelatedFishId = e.SecondRelatedFishId,
            metadata = FishMemoryRules.Small(e.Metadata), hasValue = e.Value.HasValue, value = e.Value ?? 0 });
        return !duplicate;
    }

    void Remember(FishEventReceipt receipt)
    {
        receipt.metadata = FishMemoryRules.Small(receipt.metadata);
        receipts.Add(receipt);
        if (receipts.Count > FishMemoryRules.ReceiptCapacity) receipts.RemoveAt(0);
    }
}
