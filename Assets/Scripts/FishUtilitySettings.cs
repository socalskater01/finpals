using System;
using UnityEngine;

// Shared defaults, injected by value into a brain; future profiles can supply other values.
[Serializable]
public sealed class FishUtilitySettings
{
    public const float MaximumMemoryModifier = 0.1f, DefaultMemoryHalfLifeSeconds = 120f;
    [Header("Needs")]
    public float foodWeight = 0.98f, foodStress = 0.04f, restWeight = 0.9f, restHunger = 0.2f, nightRest = 0.04f;
    [Header("Explore / inspect")]
    public float exploreBase = 0.12f, exploreCuriosity = 0.25f, exploreBold = 0.15f, exploreHunger = 0.5f, exploreFatigue = 0.1f;
    public float inspectBase = 0.05f, inspectCuriosity = 0.5f, inspectBold = 0.12f, inspectHunger = 0.6f, inspectFatigue = 0.2f;
    public float ordinaryStress = 0.35f, boldStressResistance = 0.6f;
    [Header("Inspection opportunity (world units; attenuation only)")]
    public float inspectionDistancePenalty = 0.25f;
    public float landmarkInterestRange = 3.5f, objectInterestRange = 1.5f, objectBoldCuriosityRange = 4f;
    [Header("Social relationships")]
    public float socialBase = 0.1f, socialAffinity = 0.35f, socialFamiliarity = 0.15f, socialRivalry = 0.5f;
    public float socialHunger = 0.5f, socialFatigue = 0.35f;
    [Header("Player")]
    public float playerTrust = 0.45f, playerSocial = 0.15f, playerStress = 0.5f, playerHunger = 0.65f, playerFatigue = 0.25f;
    [Header("Memory (bounded influence)")]
    public float memoryModifier = 0.08f, memoryHalfLifeSeconds = DefaultMemoryHalfLifeSeconds;

    public FishUtilitySettings Copy() => (FishUtilitySettings)MemberwiseClone();
    [Header("Teacher diagnostics only (not probability)")]
    public float competitiveMargin = 0.03f, clearMargin = 0.15f;
    // Every coefficient is sanitized at use; malformed settings cannot produce NaN scores.
    public static float Weight(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Mathf.Clamp01(value);
}
