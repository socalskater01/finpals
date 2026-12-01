using System;
using System.Collections.Generic;
using UnityEngine;

// Runs before frozen FishState.Update: its old accelerated increment is disabled,
// while needs, traits, controller and the brain release remain byte-for-byte intact.
[DefaultExecutionOrder(-10000)]
public sealed class FishProductionGrowth : MonoBehaviour
{
    static FishProductionGrowth instance;
    readonly Dictionary<FishState, FishGrowthClock> clocks = new Dictionary<FishState, FishGrowthClock>();
    readonly List<FishState> removed = new List<FishState>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { instance = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Production Fish Growth");
        instance = go.AddComponent<FishProductionGrowth>();
        DontDestroyOnLoad(go);
    }
    public static void PrepareSave()
    {
        if (instance == null && Application.isPlaying) Install();
        if (instance != null) instance.Refresh(false);
    }
    void Update() { Refresh(true); }
    void Refresh(bool advance)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var fish in FishController.All)
        {
            if (fish == null || fish.State == null) continue;
            var state = fish.State;
            state.growthPerSec = 0; // Always, including title-screen previews.
            var identity = state.GetComponent<FishIdentity>();
            if (identity == null || !identity.IsPersistent) continue;
            if (!clocks.TryGetValue(state, out var clock))
            {
                clock = new FishGrowthClock(); clocks.Add(state, clock); clock.Initialize(state, now);
            }
            if (advance) clock.Advance(state, now, Time.unscaledDeltaTime);
        }
        removed.Clear();
        foreach (var item in clocks) if (item.Key == null) removed.Add(item.Key);
        foreach (var state in removed) clocks.Remove(state);
    }
#if UNITY_EDITOR
    [ContextMenu("Developer/Toggle fast growth (3600x, Editor session only)")]
    void ToggleFastGrowth()
    {
        FishGrowthClock.DeveloperFastGrowth = !FishGrowthClock.DeveloperFastGrowth;
        Debug.Log("Editor fast growth: " + FishGrowthClock.DeveloperFastGrowth + ". Applies to this test tank; resets next Play session.");
    }
#endif
    void OnDestroy() { if (instance == this) instance = null; }
}
