using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum FishObjectCategory { UnknownDecoration, Castle, Plant, Reef, BubbleSource, Other, Food, Wall }

// Runtime IDs identify an object within this loaded scene, never across saves.
public sealed class FishObjectObservation
{
    public string RuntimeId { get; }
    public FishObjectCategory Category { get; }
    public Vector2 Position { get; }
    public float Distance { get; }
    public bool Interactable { get; }
    public bool IsValid => !string.IsNullOrWhiteSpace(RuntimeId) && Enum.IsDefined(typeof(FishObjectCategory), Category) &&
        float.IsFinite(Position.x) && float.IsFinite(Position.y) && float.IsFinite(Distance) && Distance >= 0;
    public FishObjectObservation(string id, FishObjectCategory category, Vector2 position, float distance, bool interactable)
    { RuntimeId = id; Category = category; Position = position; Distance = distance; Interactable = interactable; }
}

public sealed class NearbyFishObservation
{
    public string FishId { get; }
    public string Species { get; }
    public float Distance { get; }
    public FishLifeStage Stage { get; }
    public bool Available { get; }
    readonly FishRelationship relationship;
    public FishRelationship Relationship => relationship?.Copy();
    public NearbyFishObservation(string id, string species, float distance, FishLifeStage stage, bool available, FishRelationship relationship = null)
    { FishId = id; Species = species; Distance = distance; Stage = stage; Available = available; this.relationship = relationship?.Copy(); }
}

public sealed class PlayerInteractionObservation
{
    public static PlayerInteractionObservation FromGesture(bool present, bool pressed, bool blockedByUI, Vector2? position, Vector2 fishPosition, bool calm, bool startled)
        => new PlayerInteractionObservation(present, pressed && !blockedByUI, position, fishPosition, calm && !blockedByUI, startled);
    public bool Present { get; }
    public bool Interacting { get; }
    public Vector2? Position { get; }
    public bool PositionValid => Position.HasValue;
    public float? Distance { get; }
    public bool CalmCall { get; }
    public bool RecentlyStartled { get; }
    public bool Approachable => Interacting && PositionValid && CalmCall && !RecentlyStartled;
    public PlayerInteractionObservation(bool present, bool interacting, Vector2? position, Vector2 fishPosition, bool calm, bool startled)
    {
        Present = present; Interacting = present && interacting; CalmCall = Interacting && calm; RecentlyStartled = startled;
        Position = Interacting && position.HasValue && float.IsFinite(position.Value.x) && float.IsFinite(position.Value.y) ? position : null;
        Distance = Position.HasValue ? (float?)Vector2.Distance(fishPosition, Position.Value) : null;
    }
}

public sealed class TankConditionObservation
{
    public int Population { get; }
    public float? AlgaeCoverage { get; }
    public float? MaximumPlantHeight { get; }
    public bool? NeglectStressActive { get; }
    public TankConditionObservation(int population, float? algae, float? plants, bool? neglect)
    { Population = population; AlgaeCoverage = algae; MaximumPlantHeight = plants; NeglectStressActive = neglect; }
}

// Read-only adapter. No registries/subscriptions and no gameplay state changes.
public static class FishWorldPerception
{
    public const int NearbyLimit = 3, ObjectLimit = 12;
    public static IReadOnlyList<NearbyFishObservation> Nearby(FishController subject)
    {
        var memory = subject.GetComponent<FishMemoryComponent>();
        var result = new List<NearbyFishObservation>();
        foreach (var f in FishController.All)
        {
            if (f == null || f == subject || !f.isActiveAndEnabled || f.gameObject.scene != subject.gameObject.scene) continue;
            var id = f.GetComponent<FishIdentity>();
            if (id == null || !id.IsPersistent) continue;
            result.Add(new NearbyFishObservation(id.Id, FishSpecies.IdOf(f), Vector2.Distance(subject.transform.position, f.transform.position),
                (FishLifeStage)Mathf.Clamp(f.State.stage, 0, 3), !f.IsScattering && !f.IsCourting && !f.OnPath && !f.IsFeeding && !f.IsSleepy,
                memory?.Relationships?.Get(id.Id)));
        }
        return result.OrderBy(x => x.Distance).ThenBy(x => x.FishId, StringComparer.Ordinal).Take(NearbyLimit).ToList().AsReadOnly();
    }
    public static PlayerInteractionObservation Player(FishController fish)
    {
        foreach (var manager in UnityEngine.Object.FindObjectsByType<TankManager>(FindObjectsSortMode.InstanceID))
            if (manager.isActiveAndEnabled && manager.gameObject.scene == fish.gameObject.scene) return manager.ObservePlayer(fish.transform.position);
        return new PlayerInteractionObservation(Application.isFocused, false, null, fish.transform.position, false, false);
    }
    public static IReadOnlyList<FishObjectObservation> Objects(FishController fish)
    {
        var result = new List<FishObjectObservation>(); Vector2 p = fish.transform.position;
        Action<Component, FishObjectCategory, bool> add = (obj, category, available) => {
            if (obj != null && obj.gameObject.activeInHierarchy && obj.gameObject.scene == fish.gameObject.scene)
                result.Add(new FishObjectObservation(obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture), category,
                    obj.transform.position, Vector2.Distance(p, obj.transform.position), available));
        };
        add(fish.NearestFood(), FishObjectCategory.Food, true);
        var env = TankEnvironment.Instance;
        if (env != null && env.gameObject.scene == fish.gameObject.scene)
        {
            add(env.reef, FishObjectCategory.Reef, true); add(env.bubbles, FishObjectCategory.BubbleSource, true);
            Vector2 wall = env.NearestWallPoint(p);
            result.Add(new FishObjectObservation("tank-bounds", FishObjectCategory.Wall, wall, Vector2.Distance(p, wall), false));
        }
        foreach (var d in Decoration.All)
            if (d != null) add(d, d.GetComponent<CastleFx>() != null ? FishObjectCategory.Castle : FishObjectCategory.UnknownDecoration, !d.Carried && !d.Sinking);
        var upkeep = TankUpkeep.Instance;
        if (upkeep != null && upkeep.gameObject.scene == fish.gameObject.scene)
            foreach (var bed in upkeep.Beds) add(bed, FishObjectCategory.Plant, true);
        return result.OrderBy(x => x.Distance).ThenBy(x => x.RuntimeId, StringComparer.Ordinal).Take(ObjectLimit).ToList().AsReadOnly();
    }
    public static TankConditionObservation Conditions(FishController fish)
    {
        int population = FishController.All.Count(f => f != null && f.gameObject.scene == fish.gameObject.scene && f.GetComponent<FishIdentity>()?.IsPersistent == true);
        var upkeep = TankUpkeep.Instance;
        if (upkeep == null || upkeep.gameObject.scene != fish.gameObject.scene) return new TankConditionObservation(population, null, null, null);
        float? algae = upkeep.Algae != null ? (float?)upkeep.Algae.Coverage : null;
        float? plants = upkeep.Beds.Any(b => b != null) ? (float?)upkeep.MaxBedHeight() : null;
        bool? neglect = algae.HasValue ? (bool?)(algae.Value > upkeep.algaeStressThreshold || upkeep.Overgrown) : null;
        return new TankConditionObservation(population, algae, plants, neglect);
    }
}
