using System;
using UnityEngine;

[Flags]
public enum FishCapability
{
    None = 0, Explore = 1 << 0, Rest = 1 << 1, SeekFood = 1 << 2, Flee = 1 << 3,
    ApproachPlayer = 1 << 4, Socialize = 1 << 5, InspectLocation = 1 << 6, InspectObject = 1 << 7,
    Hide = 1 << 8, Play = 1 << 9, FollowFish = 1 << 10, AvoidFish = 1 << 11,
    UseSpeciesAbility = 1 << 12, Speak = 1 << 13,
    Inflate = 1 << 14, AnchorToPlant = 1 << 15, HideInAnemone = 1 << 16,
    Camouflage = 1 << 17, Burrow = 1 << 18, CleanOtherFish = 1 << 19,
    Standard = Explore | Rest | SeekFood | Flee
}

// Optional prefab override for future species. Existing prefabs need no edits.
// Flags advertise proposals only; they never install or execute abilities.
[DisallowMultipleComponent]
public sealed class FishCapabilities : MonoBehaviour
{
    public FishCapability available = FishCapability.Standard;
    public static FishCapability Query(Component fish)
    {
        var profile = fish.GetComponent<FishCapabilities>();
        return profile != null ? profile.available : FishCapability.Standard;
    }

    public static bool Supports(FishCapability available, FishActionType action)
    {
        if (action == FishActionType.None) return true;
        // Explicit mapping so adding an enum value never silently grants a capability.
        FishCapability needed;
        switch (action)
        {
            case FishActionType.Explore: needed = FishCapability.Explore; break;
            case FishActionType.Rest: needed = FishCapability.Rest; break;
            case FishActionType.SeekFood: needed = FishCapability.SeekFood; break;
            case FishActionType.Flee: needed = FishCapability.Flee; break;
            case FishActionType.ApproachPlayer: needed = FishCapability.ApproachPlayer; break;
            case FishActionType.Socialize: needed = FishCapability.Socialize; break;
            case FishActionType.InspectLocation: needed = FishCapability.InspectLocation; break;
            case FishActionType.InspectObject: needed = FishCapability.InspectObject; break;
            case FishActionType.Hide: needed = FishCapability.Hide; break;
            case FishActionType.Play: needed = FishCapability.Play; break;
            case FishActionType.FollowFish: needed = FishCapability.FollowFish; break;
            case FishActionType.AvoidFish: needed = FishCapability.AvoidFish; break;
            case FishActionType.UseSpeciesAbility: needed = FishCapability.UseSpeciesAbility; break;
            case FishActionType.Speak: needed = FishCapability.Speak; break;
            default: return false;
        }
        return (available & needed) == needed;
    }
}
