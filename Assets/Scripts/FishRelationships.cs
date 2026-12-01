using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Flags]
public enum FishRelationshipKind { None = 0, Parent = 1, BreedingPartner = 2 }

[Serializable]
public sealed class FishRelationship
{
    public string otherFishId;
    public float familiarity, affinity, rivalry; // all 0..10; entirely separate from player trust
    public int interactions;
    public long lastInteractionTimestamp;
    public FishRelationshipKind kind;
    public FishRelationship Copy() => (FishRelationship)MemberwiseClone();
}

public sealed class FishRelationshipStore
{
    readonly string ownerId;
    readonly Dictionary<string, FishRelationship> items = new Dictionary<string, FishRelationship>(StringComparer.Ordinal);
    public int Capacity { get; private set; }
    public int Count => items.Count;
    public FishRelationshipStore(string owner, int capacity = FishMemoryRules.DefaultCapacity) { ownerId = owner; SetCapacity(capacity); }
    public void SetCapacity(int capacity) { Capacity = Mathf.Clamp(capacity, 1, FishMemoryRules.HardCapacity); Trim(); }

    public FishRelationship Get(string otherId) => FishMemoryRules.HasId(otherId) && items.TryGetValue(otherId, out var r) ? r.Copy() : null;
    public List<FishRelationship> Export() => items.Values.OrderBy(x => x.otherFishId, StringComparer.Ordinal).Select(x => x.Copy()).ToList();

    public void Restore(FishRelationship relationship)
    {
        if (relationship == null || !FishMemoryRules.HasId(relationship.otherFishId) || relationship.otherFishId == ownerId) return;
        var r = relationship.Copy();
        r.familiarity = Score(r.familiarity); r.affinity = Score(r.affinity); r.rivalry = Score(r.rivalry);
        r.interactions = Math.Max(0, r.interactions); r.lastInteractionTimestamp = Math.Max(0, r.lastInteractionTimestamp);
        r.kind &= FishRelationshipKind.Parent | FishRelationshipKind.BreedingPartner;
        items[r.otherFishId] = r;
        Trim();
    }

    public void ObserveParent(string other, long timestamp) => Observe(other, timestamp, FishMemoryRules.ParentFamiliarity, FishMemoryRules.ParentAffinity, FishRelationshipKind.Parent);
    public void ObserveBreeding(string other, long timestamp) => Observe(other, timestamp, FishMemoryRules.BreedingFamiliarity, FishMemoryRules.BreedingAffinity, FishRelationshipKind.BreedingPartner);

    void Observe(string other, long timestamp, float familiarity, float affinity, FishRelationshipKind kind)
    {
        if (!FishMemoryRules.HasId(other) || other == ownerId) return;
        if (!items.TryGetValue(other, out var r)) r = new FishRelationship { otherFishId = other };
        r.familiarity = Score(r.familiarity + familiarity); r.affinity = Score(r.affinity + affinity);
        if (r.interactions < int.MaxValue) r.interactions++;
        r.lastInteractionTimestamp = Math.Max(r.lastInteractionTimestamp, timestamp); r.kind |= kind;
        items[other] = r;
        Trim();
    }

    static float Score(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0 : Mathf.Clamp(v, 0, 10);
    void Trim()
    {
        while (items.Count > Capacity)
        {
            var victim = items.Values.OrderBy(x => (x.kind & FishRelationshipKind.Parent) != 0 ? 1 : 0)
                .ThenBy(x => x.familiarity).ThenBy(x => x.affinity).ThenBy(x => x.lastInteractionTimestamp)
                .ThenBy(x => x.otherFishId, StringComparer.Ordinal).First();
            items.Remove(victim.otherFishId);
        }
    }
}
