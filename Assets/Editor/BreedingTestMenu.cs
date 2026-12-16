using UnityEditor;
using UnityEngine;

// Top menu bar: FINPALS > Test: Hatch a Fry Now (Play mode only).
// Hatches a fry from the first two same-species fish, skipping the courtship dance,
// so the hatch celebration can be watched any time. The fry and reward are real and get saved.
static class BreedingTestMenu
{
    [MenuItem("FINPALS/Test: Hatch a Fry Now")]
    static void HatchNow()
    {
        var bm = Object.FindFirstObjectByType<BreedingManager>();
        if (bm == null) { Debug.LogWarning("[Breeding] No BreedingManager in this scene - open the Tank scene."); return; }
        bm.TestHatch();
    }

    [MenuItem("FINPALS/Test: Hatch a Fry Now", true)]
    static bool HatchNowValid() => Application.isPlaying;
}
