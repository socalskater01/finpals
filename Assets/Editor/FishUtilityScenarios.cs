using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class FishUtilityScenario
{
    public string Name;
    public FishObservationData State;
    public FishRelationship Relationship;
    public List<FishMemory> Memories = new List<FishMemory>();
    public FishCapability Capabilities = FishCapability.Standard | FishCapability.ApproachPlayer | FishCapability.Socialize | FishCapability.InspectLocation | FishCapability.InspectObject;
    public FishBrainContext Context(FishObservation o) => new FishBrainContext(o, Capabilities, 1, FishMemoryContext.FromData(Memories, Relationship));
}
public sealed class FishUtilityPair
{
    public string Name;
    public FishUtilityScenario Lower, Higher;
    public FishActionType[] Actions;
}
public static class FishUtilityScenarios
{
    public const long Timestamp = 1700000000000;
    public static FishUtilityScenario Create(string name)
    {
        return new FishUtilityScenario { Name = name,
            State = new FishObservationData { fishId = "utility-fish", displayName = "Utility fixture", species = "goldfish", timestampUnixMs = Timestamp,
                energy = 8, hunger = 2, bold = 5, social = 5, curiosity = 5, trust = 2, lifeStage = FishLifeStage.Adult,
                dayPhase = FishDayPhase.Day, lastAction = FishObservedAction.Explore, nearestFishId = "neighbor", fishDistance = 1,
                inspectionPosition = Vector2.one, inspectionObjectPosition = Vector2.right, playerPosition = Vector2.left },
            Relationship = new FishRelationship { otherFishId = "neighbor", familiarity = 5, affinity = 5 } };
    }
    public static FishMemory PlayerMemory(bool positive, long ageMs = 1000, int importance = 4) => new FishMemory {
        memoryId = "memory", eventId = "event", subjectFishId = "utility-fish", timestampUnixMs = Timestamp - ageMs,
        type = positive ? FishMemoryType.SoothedByPlayer : FishMemoryType.StartledByPlayer,
        valence = positive ? FishMemoryValence.Positive : FishMemoryValence.Negative, importance = importance, category = FishMemoryCategory.Player };

    public static List<FishUtilityPair> Pairs()
    {
        var pairs = new List<FishUtilityPair>();
        Add(pairs, "Sociality", FishActionType.Socialize, s => { s.State.social = 1; s.Relationship.affinity = 10; }, s => { s.State.social = 9; s.Relationship.affinity = 10; });
        Add(pairs, "Curiosity", FishActionType.Explore, s => s.State.curiosity = 1, s => s.State.curiosity = 9);
        pairs[1].Actions = new[] { FishActionType.Explore, FishActionType.InspectLocation, FishActionType.InspectObject };
        Add(pairs, "Boldness under stress", FishActionType.InspectLocation, s => { s.State.bold = 1; s.State.stress = 5; }, s => { s.State.bold = 9; s.State.stress = 5; });
        Add(pairs, "Affinity", FishActionType.Socialize, s => { s.State.social = 9; s.Relationship.affinity = 1; }, s => { s.State.social = 9; s.Relationship.affinity = 9; });
        Add(pairs, "Rivalry suppression", FishActionType.Socialize, s => { s.State.social = 9; s.Relationship.affinity = 9; s.Relationship.rivalry = 9; }, s => { s.State.social = 9; s.Relationship.affinity = 9; s.Relationship.rivalry = 1; });
        Add(pairs, "Player trust", FishActionType.ApproachPlayer, s => s.State.trust = 1, s => s.State.trust = 9);
        Add(pairs, "Player memory", FishActionType.ApproachPlayer, s => { s.State.trust = 8; s.Memories.Add(PlayerMemory(false)); }, s => { s.State.trust = 8; s.Memories.Add(PlayerMemory(true)); });
        return pairs;
    }
    static void Add(List<FishUtilityPair> pairs, string name, FishActionType action, Action<FishUtilityScenario> lower, Action<FishUtilityScenario> higher)
    {
        var a = Create(name + " lower"); var b = Create(name + " higher"); lower(a); higher(b);
        pairs.Add(new FishUtilityPair { Name = name, Lower = a, Higher = b, Actions = new[] { action } });
    }
    public static List<FishUtilityScenario> CompetingNeeds()
    {
        var list = new List<FishUtilityScenario>();
        var s = Create("Hungry + tired"); s.State.hunger = 10; s.State.energy = 1; s.State.foodPosition = Vector2.up; list.Add(s);
        s = Create("Hungry + bonded social opportunity"); s.State.hunger = 10; s.State.social = 10; s.Relationship.affinity = 10; s.State.foodPosition = Vector2.up; list.Add(s);
        s = Create("Tired + curious"); s.State.energy = 1; s.State.curiosity = 10; list.Add(s);
        s = Create("High stress + food"); s.State.hunger = 10; s.State.stress = 10; s.State.foodPosition = Vector2.up; list.Add(s);
        s = Create("High trust + player + hunger"); s.State.trust = 10; s.State.hunger = 10; s.State.foodPosition = Vector2.up; list.Add(s);
        s = Create("Social + bonded neighbor + low energy"); s.State.social = 10; s.Relationship.affinity = 10; s.State.energy = 1; list.Add(s);
        return list;
    }
}
