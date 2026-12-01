using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum FishLifeStage { Fry, Juvenile, Adult, Elder }
public enum FishObservedAction { Unknown, Explore, SeekFood, Rest, Flee, Court }
public enum FishDayPhase { Unknown, Day, Night }
public enum TankQuadrant { Unknown, BottomLeft, BottomRight, TopLeft, TopRight }

// Detached, typed snapshots. Null distances mean unavailable, not zero distance.
public sealed class FishObservation
{
    public long TimestampUnixMs { get; private set; }
    public string FishId { get; private set; }
    public string DisplayName { get; private set; }
    public string Species { get; private set; }
    public bool IsPersistent { get; private set; }
    public float Hunger { get; private set; }
    public float Energy { get; private set; }
    public float Stress { get; private set; }
    public float Curiosity { get; private set; }
    public float Bold { get; private set; }
    public float Social { get; private set; }
    public float Trust { get; private set; }
    public FishLifeStage LifeStage { get; private set; }
    public TankQuadrant Zone { get; private set; }
    public Vector2 Position { get; private set; }
    public bool HasNearestFood { get; private set; }
    public Vector2? NearestFoodPosition { get; private set; }
    public float? NearestFoodDistance { get; private set; }
    public bool HasNearestFish { get; private set; }
    public string NearestFishId { get; private set; }
    public float? NearestFishDistance { get; private set; }
    public float? ReefDistance { get; private set; }
    public float? BubbleDistance { get; private set; }
    public float? WallDistance { get; private set; }
    public FishDayPhase DayPhase { get; private set; }
    public FishObservedAction LastAction { get; private set; }
    public FishMemoryContext MemoryContext { get; private set; }
    // Raw flags are evidence, not a mutually exclusive controller action.
    public bool IsScattering { get; private set; }
    public bool IsCourting { get; private set; }
    public bool IsOnPath { get; private set; }
    public bool IsSleepy { get; private set; }
    public bool IsResting { get; private set; }
    public bool IsFeeding { get; private set; }
    public Vector2? PlayerPosition { get; private set; }
    public Vector2? InspectionPosition { get; private set; }
    public Vector2? InspectionObjectPosition { get; private set; }
    public PlayerInteractionObservation Player { get; private set; }
    public IReadOnlyList<NearbyFishObservation> NearbyFish { get; private set; }
    public IReadOnlyList<FishObjectObservation> Objects { get; private set; }
    public TankConditionObservation Conditions { get; private set; }

    public static FishObservation FromData(FishObservationData d)
    {
        if (d == null) throw new ArgumentNullException(nameof(d));
        return new FishObservation {
            TimestampUnixMs = d.timestampUnixMs, FishId = d.fishId, DisplayName = d.displayName, Species = d.species,
            IsPersistent = d.persistent, Hunger = d.hunger, Energy = d.energy, Stress = d.stress,
            Curiosity = d.curiosity, Bold = d.bold, Social = d.social, Trust = d.trust, LifeStage = d.lifeStage,
            Zone = d.zone, Position = d.position, HasNearestFood = d.foodPosition.HasValue,
            NearestFoodPosition = d.foodPosition, NearestFoodDistance = d.foodDistance,
            HasNearestFish = !string.IsNullOrEmpty(d.nearestFishId), NearestFishId = d.nearestFishId, NearestFishDistance = d.fishDistance,
            ReefDistance = d.reefDistance, BubbleDistance = d.bubbleDistance, WallDistance = d.wallDistance,
            DayPhase = d.dayPhase, LastAction = d.lastAction, IsScattering = d.scattering, IsCourting = d.courting,
            IsOnPath = d.onPath, IsSleepy = d.sleepy, IsResting = d.resting, IsFeeding = d.feeding,
            PlayerPosition = d.player != null ? (d.player.Approachable ? d.player.Position : null) : d.playerPosition,
            Player = d.player, NearbyFish = (d.nearbyFish ?? Enumerable.Empty<NearbyFishObservation>())
                .Where(x => x != null && FishMemoryRules.HasId(x.FishId) && x.FishId != d.fishId && float.IsFinite(x.Distance) && x.Distance >= 0)
                .OrderBy(x => x.Distance).ThenBy(x => x.FishId, StringComparer.Ordinal).GroupBy(x => x.FishId).Select(x => x.First())
                .Take(FishWorldPerception.NearbyLimit).ToList().AsReadOnly(),
            Objects = (d.objects ?? Enumerable.Empty<FishObjectObservation>()).Where(x => x != null && x.IsValid)
                .OrderBy(x => x.Distance).ThenBy(x => x.RuntimeId, StringComparer.Ordinal).GroupBy(x => x.RuntimeId).Select(x => x.First())
                .Take(FishWorldPerception.ObjectLimit).ToList().AsReadOnly(), Conditions = d.conditions,
            InspectionPosition = d.inspectionPosition, InspectionObjectPosition = d.inspectionObjectPosition
        };
    }

    public static FishObservation Capture(FishController fish, int memoryContextCount = 0)
    {
        if (fish == null) throw new ArgumentNullException(nameof(fish));
        var s = fish.State != null ? fish.State : fish.GetComponent<FishState>();
        var identity = fish.GetComponent<FishIdentity>();
        var env = TankEnvironment.Instance;
        Vector2 p = fish.transform.position;
        var food = fish.NearestFood();
        var friend = fish.NearestFriend();
        var friendIdentity = friend != null ? friend.GetComponent<FishIdentity>() : null;
        var player = FishWorldPerception.Player(fish);
        var objects = FishWorldPerception.Objects(fish);
        return new FishObservation
        {
            TimestampUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            FishId = identity != null && identity.IsPersistent ? identity.Id : null,
            IsPersistent = identity != null && identity.IsPersistent,
            DisplayName = s.fishName, Species = FishSpecies.IdOf(fish),
            Hunger = s.hunger, Energy = s.energy, Stress = s.stress, Curiosity = s.curiosity,
            Bold = s.bold, Social = s.social, Trust = s.trust,
            LifeStage = (FishLifeStage)Mathf.Clamp(s.stage, 0, 3),
            Zone = env != null ? (TankQuadrant)env.ZoneOf(p) : TankQuadrant.Unknown,
            Position = p, HasNearestFood = food != null,
            NearestFoodPosition = food != null ? (Vector2?)food.transform.position : null,
            NearestFoodDistance = food != null ? (float?)Vector2.Distance(p, food.transform.position) : null,
            HasNearestFish = friend != null,
            NearestFishId = friendIdentity != null && friendIdentity.IsPersistent ? friendIdentity.Id : null,
            NearestFishDistance = friend != null ? (float?)Vector2.Distance(p, friend.transform.position) : null,
            ReefDistance = env != null && env.reef != null ? (float?)Vector2.Distance(p, env.reef.position) : null,
            BubbleDistance = env != null && env.bubbles != null ? (float?)Vector2.Distance(p, env.bubbles.position) : null,
            WallDistance = env != null ? (float?)env.WallDistance(p) : null,
            DayPhase = env == null ? FishDayPhase.Unknown : env.LightOn ? FishDayPhase.Day : FishDayPhase.Night,
            LastAction = ActionOf(s.lastAction),
            IsScattering = fish.IsScattering, IsCourting = fish.IsCourting, IsOnPath = fish.OnPath,
            IsSleepy = fish.IsSleepy, IsResting = fish.IsResting, IsFeeding = fish.IsFeeding,
            Player = player, PlayerPosition = player.Approachable ? player.Position : null,
            NearbyFish = FishWorldPerception.Nearby(fish), Objects = objects, Conditions = FishWorldPerception.Conditions(fish),
            InspectionPosition = env != null && env.reef != null ? (Vector2?)env.reef.position : null,
            InspectionObjectPosition = env != null && env.bubbles != null ? (Vector2?)env.bubbles.position : null,
            MemoryContext = memoryContextCount > 0 && identity != null && identity.IsPersistent
                ? FishMemoryContext.Capture(fish.GetComponent<FishMemoryComponent>(), friendIdentity != null ? friendIdentity.Id : null, memoryContextCount) : null
        };
    }

    static FishObservedAction ActionOf(string action)
    {
        switch (action)
        {
            case "explore": return FishObservedAction.Explore;
            case "seek_food": return FishObservedAction.SeekFood;
            case "rest": return FishObservedAction.Rest;
            case "flee": return FishObservedAction.Flee;
            case "court": return FishObservedAction.Court;
            default: return FishObservedAction.Unknown;
        }
    }
}

// Opt-in, detached context. Nearest fish remains proximity, never assumed friendship.
public sealed class FishMemoryContext
{
    public IReadOnlyList<FishMemory> ImportantMemories { get; private set; }
    public FishRelationship NearestFishRelationship { get; private set; }
    public static FishMemoryContext FromData(IEnumerable<FishMemory> memories, FishRelationship relationship = null)
    {
        var copy = new List<FishMemory>();
        if (memories != null) foreach (var memory in memories)
        {
            if (copy.Count == 3) break;
            if (memory != null) copy.Add(memory.Copy());
        }
        return new FishMemoryContext { ImportantMemories = copy.AsReadOnly(), NearestFishRelationship = relationship?.Copy() };
    }
    public static FishMemoryContext Capture(FishMemoryComponent source, string nearbyFishId, int count)
    {
        if (source == null || source.Memories == null) return null;
        return new FishMemoryContext { ImportantMemories = source.Memories.GetImportantMemories(Mathf.Clamp(count, 0, 3)),
            NearestFishRelationship = source.Relationships.Get(nearbyFishId) };
    }
}

public sealed class FishWorldSnapshot
{
    public long TimestampUnixMs { get; }
    public IReadOnlyList<FishObservation> Fish { get; }

    FishWorldSnapshot(List<FishObservation> fish)
    {
        TimestampUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Fish = fish.AsReadOnly();
    }

    public static FishWorldSnapshot Capture()
    {
        var observations = new List<FishObservation>();
        foreach (var fish in FishController.All)
        {
            if (fish == null) continue;
            var identity = fish.GetComponent<FishIdentity>();
            if (identity != null && identity.IsPersistent) observations.Add(FishObservation.Capture(fish));
        }
        return new FishWorldSnapshot(observations);
    }
}
