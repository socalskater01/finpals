using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Bigger goals on top of the daily Tank Tasks (shown on the TASKS page):
//   WEEKLY CHEST  finish all of a day's tasks on `WeekGoal` days this week (Mon-Sun) -> claim it.
//   CARE DAYS     milestone gifts at 3, 7, 14, 30, 60 and 100 care days (DailyTasks.Streak).
// Keys: pf_week_id, pf_week_days, pf_week_claimed, pf_streak_ms.
public static class CareRewards
{
    public const int WeekGoal = 5;
    public const int WeekShells = 100, WeekPearls = 3;
    public static readonly int[] Milestones = { 3, 7, 14, 30, 60, 100 };
    static readonly int[] MilestoneShells = { 40, 0, 100, 200, 300, 500 };
    static readonly int[] MilestonePearls = { 0, 2, 3, 5, 8, 12 };

    const string K_WEEK = "pf_week_id", K_DAYS = "pf_week_days", K_CLAIMED = "pf_week_claimed", K_MS = "pf_streak_ms";

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Changed = null; }

    public static string WeekId
    {
        get
        {
            var d = DateTime.Today;
            int back = ((int)d.DayOfWeek + 6) % 7;               // Monday = 0
            return d.AddDays(-back).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }
    }

    static List<string> Days()
    {
        if (PlayerPrefs.GetString(K_WEEK, "") != WeekId) return new List<string>();
        var s = PlayerPrefs.GetString(K_DAYS, "");
        return s.Length == 0 ? new List<string>() : new List<string>(s.Split(','));
    }

    public static int WeekDays => Mathf.Min(7, Days().Count);
    public static bool WeekClaimed => PlayerPrefs.GetString(K_CLAIMED, "") == WeekId;
    public static bool WeekReady => WeekDays >= WeekGoal && !WeekClaimed;
    public static TimeSpan UntilNewWeek
    {
        get
        {
            var start = DateTime.ParseExact(WeekId, "yyyyMMdd", CultureInfo.InvariantCulture);
            return start.AddDays(7) - DateTime.Now;
        }
    }

    // Called by DailyTasks when all of today's tasks are done (and on start, to catch up).
    public static void RecordToday()
    {
        var days = Days();
        string today = DailyTasks.Day;
        if (days.Contains(today)) return;
        days.Add(today);
        PlayerPrefs.SetString(K_WEEK, WeekId);
        PlayerPrefs.SetString(K_DAYS, string.Join(",", days));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void Sync()
    {
        if (DailyTasks.AllComplete) RecordToday();
    }

    public static bool ClaimWeek(Vector2? at = null)
    {
        if (!WeekReady) return false;
        PlayerPrefs.SetString(K_CLAIMED, WeekId);
        Wallet.AddShells(WeekShells);
        Wallet.AddPearls(WeekPearls);
        PlayerPrefs.Save();
        AudioManager.Instance?.PlayGift();
        Changed?.Invoke();
        return true;
    }

    // ---- care-day milestones ---------------------------------------------------------------
    static HashSet<int> Claimed()
    {
        var set = new HashSet<int>();
        foreach (var p in PlayerPrefs.GetString(K_MS, "").Split(','))
            if (int.TryParse(p, out var n)) set.Add(n);
        return set;
    }

    // The first milestone not yet claimed (index into Milestones), or -1 when all are done.
    public static int NextMilestone
    {
        get
        {
            var claimed = Claimed();
            for (int i = 0; i < Milestones.Length; i++) if (!claimed.Contains(Milestones[i])) return i;
            return -1;
        }
    }

    public static bool MilestoneReady { get { int i = NextMilestone; return i >= 0 && DailyTasks.Streak >= Milestones[i]; } }
    public static EconomyDialog.Reward MilestoneReward(int i) => new EconomyDialog.Reward(MilestoneShells[i], MilestonePearls[i]);

    public static bool ClaimMilestone()
    {
        int i = NextMilestone;
        if (i < 0 || DailyTasks.Streak < Milestones[i]) return false;
        var claimed = Claimed(); claimed.Add(Milestones[i]);
        PlayerPrefs.SetString(K_MS, string.Join(",", claimed));
        Wallet.AddShells(MilestoneShells[i]);
        Wallet.AddPearls(MilestonePearls[i]);
        PlayerPrefs.Save();
        AudioManager.Instance?.PlayGift();
        Changed?.Invoke();
        return true;
    }

    public static bool AnyReady => WeekReady || MilestoneReady;
}
