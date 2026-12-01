using System;
using UnityEngine;

// Independent, versioned age record: the frozen tank/brain contract stays intact.
// An absolute UTC anchor advances even when the app is closed. No RNG is used.
public sealed class FishGrowthClock
{
    public const double JuvenileSeconds = 4 * 3600, AdultSeconds = 24 * 3600;
    public const string KeyPrefix = "pf_fish_age_v1_";
    [Serializable] public sealed class Record
    {
        public int version = 1, rewardedStage;
        public double ageSeconds;
        public long anchorUnixMs;
    }
    Record record;
    string id;
    double maximumAge;
#if UNITY_EDITOR
    // Session-only; never compiled into players, never stored in prefabs/preferences.
    public static bool DeveloperFastGrowth;
    double debugSeconds;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDeveloperMode() { DeveloperFastGrowth = false; }
#endif
    public static double LegacyAge(int stage, float progress) => stage >= 2 ? AdultSeconds :
        stage == 1 ? JuvenileSeconds + Mathf.Clamp01(progress) * (AdultSeconds - JuvenileSeconds) :
        Mathf.Clamp01(progress) * JuvenileSeconds;
    public static int StageAt(double age) => age >= AdultSeconds ? 2 : age >= JuvenileSeconds ? 1 : 0;
    public static float ProgressAt(double age) => age >= AdultSeconds ? 1f : age >= JuvenileSeconds ?
        (float)((age - JuvenileSeconds) / (AdultSeconds - JuvenileSeconds)) : (float)(Math.Max(0, age) / JuvenileSeconds);

    public void Initialize(FishState fish, long now)
    {
        var identity = fish.GetComponent<FishIdentity>();
        if (identity == null || !identity.IsPersistent) return;
        id = identity.Id;
        try { record = JsonUtility.FromJson<Record>(PlayerPrefs.GetString(KeyPrefix + id, "")); }
        catch { record = null; }
        if (record == null || record.version != 1 || record.anchorUnixMs <= 0 ||
            double.IsNaN(record.ageSeconds) || double.IsInfinity(record.ageSeconds) || record.ageSeconds < 0)
        {
            // Legacy saves retain their stage and proportional progress, rather than
            // retroactively aging from an old identity timestamp.
            record = new Record { ageSeconds = LegacyAge(fish.stage, fish.growth),
                anchorUnixMs = now, rewardedStage = fish.stage };
            Store();
        }
        maximumAge = Math.Max(LegacyAge(fish.stage, fish.growth), record.ageSeconds);
    }
    void Store() { PlayerPrefs.SetString(KeyPrefix + id, JsonUtility.ToJson(record)); }
    public void Advance(FishState fish, long now, float elapsed)
    {
        var identity = fish.GetComponent<FishIdentity>();
        if (identity == null || !identity.IsPersistent) return;
        if (record == null || id != identity.Id) Initialize(fish, now);
        if (record == null) return;
        double age = record.ageSeconds + Math.Max(0, (now - record.anchorUnixMs) / 1000.0);
#if UNITY_EDITOR
        if (DeveloperFastGrowth) debugSeconds += Math.Max(0, elapsed) * 3600;
        age += debugSeconds;
#endif
        // Clock rollback cannot de-age fish; saved stage/progress is also a floor.
        maximumAge = Math.Max(maximumAge, Math.Max(age, LegacyAge(fish.stage, fish.growth)));
        int target = Math.Max(fish.stage, StageAt(maximumAge));
        for (int stage = fish.stage + 1; stage <= target; stage++)
        {
            fish.stage = stage;
            if (stage > record.rewardedStage)
            {
                record.rewardedStage = stage;
                Store(); // Wallet's normal save flushes this before another load can award twice.
                CurrencyManager.Instance?.StageReached(fish, stage);
                FishGameplayEvents.Emit(FishGameplayEventType.FishStageChanged, fish, value: stage);
            }
        }
        fish.growth = fish.stage >= 2 ? 0f : Mathf.Min(.999999f, ProgressAt(maximumAge));
        // Existing elders remain elders; new fish finish growth at Adult.
    }
}
