using System;
using System.Collections.Generic;
using UnityEngine;

public enum FishCreationSource
{
    DebugOther = 0, StartingFish = 1, LoadedFish = 2,
    Newborn = 3, PurchasedFish = 4, GiftFish = 5
}

// Runtime identity belongs to an individual, never to a prefab or a display name.
// Explicit spawn hooks initialize it before the fish's first Update.
[DisallowMultipleComponent]
public sealed class FishIdentity : MonoBehaviour
{
    [NonSerialized] string id, motherId, fatherId;
    [NonSerialized] long createdAtUnixMs;
    [NonSerialized] FishCreationSource creationSource;
    [NonSerialized] bool preview;

    public string Id => id;
    public long CreatedAtUnixMs => createdAtUnixMs;
    public string MotherId => motherId;
    public string FatherId => fatherId;
    public FishCreationSource CreationSource => creationSource;
    public bool IsPreview => preview;
    public bool IsPersistent => !preview && !string.IsNullOrEmpty(id);

    static readonly Dictionary<string, FishIdentity> owners =
        new Dictionary<string, FishIdentity>(StringComparer.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { owners.Clear(); }

    public static FishIdentity GetOrAdd(Component fish)
    {
        var identity = fish.GetComponent<FishIdentity>();
        return identity != null ? identity : fish.gameObject.AddComponent<FishIdentity>();
    }

    public static FishIdentity EnsurePersistent(Component fish)
    {
        var identity = GetOrAdd(fish);
        if (identity.preview) return null;
        if (!identity.IsPersistent) identity.InitializeNew(FishCreationSource.DebugOther);
        else identity.ClaimId();
        return identity;
    }

    public void InitializePreview()
    {
        ReleaseId();
        preview = true;
        id = motherId = fatherId = null;
        createdAtUnixMs = 0;
        creationSource = FishCreationSource.DebugOther;
        FishMemoryComponent.Initialize(this);
        FishBrainAgent.Initialize(this);
    }

    // Always replaces any cloned identity, even when called on a parent clone.
    public void InitializeNew(FishCreationSource source, string mother = null, string father = null)
    {
        ReleaseId();
        preview = false;
        id = null;
        motherId = mother;
        fatherId = father;
        createdAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        creationSource = source;
        ClaimId();
        FishMemoryComponent.Initialize(this);
        FishBrainAgent.Initialize(this);
    }

    public void Restore(FishSave saved)
    {
        ReleaseId();
        preview = false;
        bool legacy = string.IsNullOrWhiteSpace(saved.fishId);
        id = legacy ? null : saved.fishId;
        createdAtUnixMs = saved.createdAtUnixMs > 0 ? saved.createdAtUnixMs : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        motherId = saved.motherId;
        fatherId = saved.fatherId;
        // Loading is not a new birth: preserve recorded provenance where it exists.
        creationSource = legacy ? FishCreationSource.LoadedFish : saved.creationSource;
        ClaimId();
        FishMemoryComponent.Initialize(this).Restore(saved.experiences, saved.fishId);
        FishBrainAgent.Initialize(this);
    }

    void ClaimId()
    {
        FishIdentity owner;
        if (string.IsNullOrWhiteSpace(id) ||
            (owners.TryGetValue(id, out owner) && owner != null && owner != this))
        {
            do { id = Guid.NewGuid().ToString("N"); }
            while (owners.ContainsKey(id) || id == motherId || id == fatherId);
        }
        owners[id] = this;
    }

    void ReleaseId()
    {
        if (!string.IsNullOrEmpty(id) && owners.TryGetValue(id, out var owner) && owner == this)
            owners.Remove(id);
    }

    void OnDestroy() { ReleaseId(); }
}
