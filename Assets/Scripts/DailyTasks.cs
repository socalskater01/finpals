using System;
using System.Collections.Generic;
using UnityEngine;

// TANK TASKS: three small goals every day (a fresh set at midnight, picked from the pool below).
// Each one pays shells when done; finishing all three pays a bonus pearl and keeps your STREAK
// going (days in a row with all tasks done — the bonus grows with the streak). Saved in
// PlayerPrefs; the game reports progress with DailyTasks.Report("feed") etc.
public static class DailyTasks
{
    public class Def
    {
        public string id, text; public int target, shells; public bool luck;
        public Def(string id, string text, int target, int shells, bool luck = false) { this.id = id; this.text = text; this.target = target; this.shells = shells; this.luck = luck; }
    }

    // the pool (luck = depends on something turning up; at most one of those a day)
    public static readonly Def[] Pool =
    {
        new Def("feed",   "FEED 4 HUNGRY FISH",          4, 20),
        new Def("wipe",   "WIPE ALGAE OFF THE GLASS",     2, 15),
        new Def("trim",   "TRIM THE SEAGRASS",            2, 15),
        new Def("call",   "CALL YOUR FISH OVER",          2, 10),
        new Def("card",   "LOOK AT 3 FISH CARDS",         3, 10),
        new Def("prop",   "PLACE OR MOVE A PROP",         1, 10),
        new Def("jelly",  "TAP 3 JELLYFISH",              3, 20, true),
        new Def("golden", "TAP THE GOLDEN GILDFIN",       1, 25, true),
        new Def("gift",   "OPEN A GIFT CHEST",            1, 20, true),
        new Def("feed_fish", "FEED 3 DIFFERENT FISH", 3, 20),
        new Def("soothe_fish", "SOOTHE 2 FISH", 2, 15),
        new Def("check_fish", "CHECK ON 3 FISH", 3, 10),
        new Def("tank_check", "CHECK YOUR TANK", 1, 10),
        new Def("rest_card", "CHECK A RESTING FISH", 1, 10),
    };

    public const int Count = 3;
    const string K_DAY = "pf_tasks_day", K_IDS = "pf_tasks_ids", K_P = "pf_tasks_p", K_STREAK = "pf_streak", K_LAST = "pf_streak_last";

    public static event Action Changed;
    public static event Action<string, int> TaskDone;            // (text, shells)
    public static event Action<int, int, int> AllDone;           // (streak, bonus shells, pearls)
    public static event Action<string, int> Reported;            // every report (id, amount) — message-in-a-bottle notes listen

    public static string Day => DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
    static string Today => Day;
    const string K_VERSION = "pf_tasks_version", K_TARGET = "pf_tasks_target", K_SEEN = "pf_tasks_fish", K_BONUS = "pf_tasks_bonus";
    static string loadedDay;
    public const int CompletionShells = 20;

    public static Def[] Tasks { get { Ensure(); return current; } }
    static Def[] current;

    public static int Progress(int i) { Ensure(); return PlayerPrefs.GetInt(K_P + i, 0); }
    public static bool Done(int i) => Progress(i) >= Tasks[i].target;
    public static bool AllComplete { get { for (int i = 0; i < Count; i++) if (!Done(i)) return false; return true; } }
    public static int Streak
    {
        get
        {
            // Existing count becomes care days; missed days no longer erase it.
            return Mathf.Max(0, PlayerPrefs.GetInt(K_STREAK, 0));
        }
    }

    public static TimeSpan UntilNewTasks => DateTime.Today.AddDays(1) - DateTime.Now;

    static void Ensure()
    {
        string day = Today;
        if (current != null && loadedDay == day) return;
        bool sameDay = PlayerPrefs.GetString(K_DAY, "") == day;
        if (!sameDay || PlayerPrefs.GetInt(K_VERSION, 0) < 2)
        {
            int population = 0;
            foreach (var fish in FishController.All) if (fish != null && fish.GetComponent<FishIdentity>()?.IsPersistent == true) population++;
            if (population == 0) { var saved = TankSave.Load(); population = saved?.fish?.Count ?? 2; }
            var upkeep = TankUpkeep.Instance; var currency = CurrencyManager.Instance;
            bool dirty = upkeep != null && upkeep.Algae != null && currency != null && upkeep.algae >= currency.wipeDirtyCoverage;
            bool grown = upkeep != null && currency != null && upkeep.Overgrown;
            bool prop = DecorationManager.Instance != null && Decoration.All.Exists(d => d != null && d.isActiveAndEnabled && !d.Carried);
            bool resting = FishController.All.Exists(f => f != null && f.IsResting && f.GetComponent<FishIdentity>()?.IsPersistent == true);
            var picks = Choose(day, population, dirty, grown, prop, resting);
            var oldIds = PlayerPrefs.GetString(K_IDS, "").Split(',');
            bool allPreviouslyDone = sameDay;
            for (int i = 0; i < Count; i++)
            {
                Def old = i < oldIds.Length ? Array.Find(Pool, d => d.id == oldIds[i]) : null;
                bool earned = sameDay && old != null && PlayerPrefs.GetInt(K_P + i, 0) >= old.target;
                allPreviouslyDone &= earned;
                if (earned) picks[i] = old; // Keep already earned rewards; replace unfinished legacy goals.
                else PlayerPrefs.SetInt(K_P + i, 0);
                PlayerPrefs.SetInt(K_TARGET + i, picks[i].target);
                PlayerPrefs.DeleteKey(K_SEEN + i);
            }
            PlayerPrefs.SetString(K_DAY, day);
            PlayerPrefs.SetString(K_IDS, string.Join(",", Array.ConvertAll(picks, d => d.id)));
            PlayerPrefs.SetInt(K_VERSION, 2);
            PlayerPrefs.SetString(K_BONUS, allPreviouslyDone || PlayerPrefs.GetString(K_LAST, "") == day ? day : "");
            PlayerPrefs.Save();
        }
        var ids = PlayerPrefs.GetString(K_IDS, "").Split(',');
        current = new Def[Count];
        for (int i = 0; i < Count; i++)
        {
            current[i] = Pool[0];
            foreach (var d in Pool) if (i < ids.Length && d.id == ids[i])
            {
                int target = Mathf.Clamp(PlayerPrefs.GetInt(K_TARGET + i, d.target), 1, d.target);
                current[i] = new Def(d.id, Label(d, target), target, d.shells);
            }
        }
        loadedDay = day;
    }

    public static Def[] Choose(string day, int population, bool dirty, bool grown, bool prop, bool resting)
    {
        var rng = new System.Random(int.Parse(day));
        int n = Mathf.Clamp(population, 1, 3);
        var care = rng.Next(2) == 0 ? new Def("feed_fish", "", n, 20) : new Def("soothe_fish", "", Mathf.Min(2, n), 15);
        var upkeep = new List<Def>();
        if (dirty) upkeep.Add(new Def("wipe", "CLEAN THE GLASS", 1, 15));
        if (grown) upkeep.Add(new Def("trim", "TRIM OVERGROWN GRASS", 1, 15));
        if (prop) upkeep.Add(new Def("prop", "MOVE A DECORATION", 1, 10));
        if (upkeep.Count == 0) upkeep.Add(new Def("tank_check", "CHECK YOUR TANK", 1, 10));
        var discovery = resting && rng.Next(2) == 0 ? new Def("rest_card", "CHECK A RESTING FISH", 1, 10) : new Def("check_fish", "", n, 10);
        care.text = Label(care, care.target); discovery.text = Label(discovery, discovery.target);
        return new[] { care, upkeep[rng.Next(upkeep.Count)], discovery };
    }
    static string Label(Def d, int n)
    {
        if (d.id == "feed_fish") return "FEED " + n + " DIFFERENT FISH";
        if (d.id == "soothe_fish") return "SOOTHE " + n + " FISH";
        if (d.id == "check_fish") return "CHECK ON " + n + " FISH";
        return d.text;
    }
    public static void RefreshDay() { string before = loadedDay; Ensure(); if (before != loadedDay) Changed?.Invoke(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { current = null; loadedDay = null; Changed = null; TaskDone = null; AllDone = null; Reported = null; }

    // Something happened in the tank: move any matching task along.
    public static void Report(string id, int amount = 1)
    { ReportCore(id, amount, null); }

    public static void ReportFish(string id, FishState fish)
    {
        if (!Application.isPlaying || fish == null) return;
        var identity = fish.GetComponent<FishIdentity>();
        if (identity == null || !identity.IsPersistent) return;
        ReportCore(id, 1, identity.Id);
    }
    public static void CheckFish(FishState fish)
    {
        if (!Application.isPlaying || fish == null || fish.GetComponent<FishIdentity>()?.IsPersistent != true) return;
        ReportFish("check_fish", fish);
        if (fish.GetComponent<FishController>()?.IsResting == true) ReportFish("rest_card", fish);
        Report("tank_check");
    }
    static void ReportCore(string id, int amount, string fishId)
    {
        if (amount <= 0) return;
        Reported?.Invoke(id, amount);
        Ensure();
        bool wasAll = AllComplete;
        bool changed = false;
        for (int i = 0; i < Count; i++)
        {
            var d = current[i];
            if (d.id != id) continue;
            int p = PlayerPrefs.GetInt(K_P + i, 0);
            if (p >= d.target) continue;
            if (id == "feed_fish" || id == "soothe_fish" || id == "check_fish" || id == "rest_card")
            {
                if (string.IsNullOrEmpty(fishId)) continue;
                var seen = new List<string>(PlayerPrefs.GetString(K_SEEN + i, "").Split(','));
                if (seen.Contains(fishId)) continue;
                seen.Add(fishId); PlayerPrefs.SetString(K_SEEN + i, string.Join(",", seen)); amount = 1;
            }
            p += Mathf.Min(amount, d.target - p);
            PlayerPrefs.SetInt(K_P + i, p);
            changed = true;
            if (p >= d.target)
            {
                Wallet.AddShells(d.shells);
                AudioManager.Instance?.PlayCoins();
                TaskDone?.Invoke(d.text, d.shells);
            }
        }
        if (!changed) return;
        if (!wasAll && AllComplete && PlayerPrefs.GetString(K_BONUS, "") != Today)
        {
            int streak = Streak + 1;
            PlayerPrefs.SetInt(K_STREAK, streak);
            PlayerPrefs.SetString(K_LAST, Today);
            PlayerPrefs.SetString(K_BONUS, Today);
            int bonus = CompletionShells;
            Wallet.AddShells(bonus);
            Wallet.AddPearls(1);
            AudioManager.Instance?.PlayFryBorn();
            CareRewards.RecordToday();
            AllDone?.Invoke(streak, bonus, 1);
        }
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // for testing: a fresh set of tasks
    public static void ResetToday() { PlayerPrefs.DeleteKey(K_DAY); current = null; Changed?.Invoke(); }
}
