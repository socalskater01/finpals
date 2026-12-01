using UnityEngine;

// Detached input boundary for simulations and future recorded observations.
// No scene references, RNG, clock reads, or gameplay setters.
public sealed class FishObservationData
{
    public long timestampUnixMs;
    public string fishId, displayName, species;
    public bool persistent = true;
    public float hunger, energy, stress, curiosity, bold, social, trust;
    public FishLifeStage lifeStage;
    public TankQuadrant zone;
    public Vector2 position;
    public Vector2? foodPosition;
    public Vector2? playerPosition, inspectionPosition, inspectionObjectPosition;
    public string nearestFishId;
    public float? foodDistance, fishDistance, reefDistance, bubbleDistance, wallDistance;
    public FishDayPhase dayPhase;
    public FishObservedAction lastAction;
    public bool scattering, courting, onPath, sleepy, resting, feeding;
    public PlayerInteractionObservation player;
    public System.Collections.Generic.IEnumerable<NearbyFishObservation> nearbyFish;
    public System.Collections.Generic.IEnumerable<FishObjectObservation> objects;
    public TankConditionObservation conditions;
}
