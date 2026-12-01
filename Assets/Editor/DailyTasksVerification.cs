using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class DailyTasksVerification
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    static void Invalidate() { typeof(DailyTasks).GetField("current", Flags).SetValue(null, null); typeof(DailyTasks).GetField("loadedDay", Flags).SetValue(null, null); }
    static void Fixture(string ids = "feed_fish,tank_check,check_fish", int version = 2)
    {
        PlayerPrefs.SetString("pf_tasks_day", DailyTasks.Day); PlayerPrefs.SetString("pf_tasks_ids", ids);
        PlayerPrefs.SetInt("pf_tasks_version", version); PlayerPrefs.SetString("pf_tasks_bonus", "");
        for (int i = 0; i < 3; i++) { PlayerPrefs.SetInt("pf_tasks_p" + i, 0); PlayerPrefs.SetInt("pf_tasks_target" + i, i == 1 ? 1 : 2); PlayerPrefs.DeleteKey("pf_tasks_fish" + i); }
        Invalidate();
    }
    static void Fish(string id, string fish) => typeof(DailyTasks).GetMethod("ReportCore", Flags).Invoke(null, new object[] { id, 1, fish });
    [MenuItem("Tools/Tiny Tides/Verify Daily Tasks")]
    public static void Menu() { Debug.Log(Run()); }
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in Edit mode after compilation.");
        int passed = 0; Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception("Daily tasks: " + name); passed++; };
        var rng = UnityEngine.Random.state; string tank = PlayerPrefs.GetString("pf_tank_v1", "");
        var strings = new List<string> { "pf_tasks_day", "pf_tasks_ids", "pf_streak_last", "pf_tasks_bonus" };
        var ints = new List<string> { "pf_tasks_version", "pf_streak", "pf_shells", "pf_pearls" };
        for (int i = 0; i < 3; i++) { strings.Add("pf_tasks_fish" + i); ints.Add("pf_tasks_p" + i); ints.Add("pf_tasks_target" + i); }
        var has = strings.Concat(ints).ToDictionary(k => k, PlayerPrefs.HasKey);
        var savedStrings = strings.ToDictionary(k => k, k => PlayerPrefs.GetString(k, ""));
        var savedInts = ints.ToDictionary(k => k, k => PlayerPrefs.GetInt(k, 0));
        var fields = new[] { "current", "loadedDay", "Changed", "TaskDone", "AllDone" }.Select(n => typeof(DailyTasks).GetField(n, Flags)).ToList();
        fields.Add(typeof(Wallet).GetField("Changed", Flags));
        fields.Add(typeof(AudioManager).GetField("<Instance>k__BackingField", Flags));
        var values = fields.Select(f => f.GetValue(null)).ToList();
        try
        {
            foreach (var field in fields) field.SetValue(null, null);
            for (int day = 1; day <= 28; day++) for (int count = 1; count <= 4; count++)
            {
                string date = "202610" + day.ToString("D2");
                var a = DailyTasks.Choose(date, count, false, false, false, false);
                var b = DailyTasks.Choose(date, count, false, false, false, false);
                check(a.Length == 3 && a.Select(x => x.id).Distinct().Count() == 3, "three distinct categories");
                check(a[0].target <= count && a[2].target <= count, "population-scaled targets");
                check(a[1].id == "tank_check" && a[2].id == "check_fish" && a.All(x => !x.luck), "achievable defaults without random visitors");
                check(string.Join(",", a.Select(x => x.id)) == string.Join(",", b.Select(x => x.id)), "deterministic choice");
                var available = DailyTasks.Choose(date, count, true, true, true, true);
                check(new[] { "wipe", "trim", "prop" }.Contains(available[1].id), "existing upkeep opportunities");
            }
            Fixture(); int changes = 0; DailyTasks.Changed += () => changes++;
            int shells = Wallet.Shells, pearls = Wallet.Pearls;
            DailyTasks.Report("PlayerDroppedFood"); DailyTasks.Report("feed_fish"); DailyTasks.Report("tank_check", -1);
            check(DailyTasks.Progress(0) == 0 && changes == 0 && Wallet.Shells == shells, "unrelated, identity-free and negative reports inert");
            Fish("feed_fish", "A"); Fish("feed_fish", "A");
            check(DailyTasks.Progress(0) == 1 && changes == 1, "distinct fish once per day");
            Invalidate(); Fish("feed_fish", "A"); Fish("feed_fish", "B");
            check(DailyTasks.Done(0) && Wallet.Shells == shells + 20, "identity dedup survives reload, reward once");
            PlayerPrefs.SetInt("pf_streak", 7); PlayerPrefs.SetString("pf_streak_last", "20200101");
            check(DailyTasks.Streak == 7, "missed days never reset care count");
            DailyTasks.Report("tank_check"); Fish("check_fish", "A"); Fish("check_fish", "B");
            check(DailyTasks.AllComplete && DailyTasks.Streak == 8 && Wallet.Shells == shells + 60 && Wallet.Pearls == pearls + 1, "fixed bonus and cumulative care day");
            int after = Wallet.Shells; Invalidate(); Fish("check_fish", "B"); DailyTasks.Report("tank_check");
            check(Wallet.Shells == after && Wallet.Pearls == pearls + 1, "no replay payout");
            Fixture("feed,wipe,gift", 0); PlayerPrefs.SetInt("pf_tasks_p0", 4); PlayerPrefs.SetString("pf_streak_last", "20200101");
            var migrated = DailyTasks.Tasks;
            check(DailyTasks.Done(0) && migrated[0].id == "feed" && migrated.All(x => !x.luck) && Wallet.Shells == after, "legacy earned completion retained without payout");
            check(!migrated.Any(x => x.id == "gift"), "unfinished random visitor replaced");
            Fixture("feed,wipe,gift", 0); PlayerPrefs.SetInt("pf_tasks_p0", 4); PlayerPrefs.SetInt("pf_tasks_p1", 2); PlayerPrefs.SetInt("pf_tasks_p2", 1);
            check(DailyTasks.AllComplete && PlayerPrefs.GetString("pf_tasks_bonus") == DailyTasks.Day, "completed legacy day cannot pay again");
            PlayerPrefs.SetString("pf_tasks_day", "20200101"); Invalidate(); DailyTasks.RefreshDay();
            check(DailyTasks.Progress(0) == 0 && PlayerPrefs.GetString("pf_tasks_day") == DailyTasks.Day && DailyTasks.Streak == 8, "day rollover resets goals only");
            check(UnityEngine.Random.state.Equals(rng) && PlayerPrefs.GetString("pf_tank_v1", "") == tank, "gameplay RNG and tank save untouched");
        }
        finally
        {
            foreach (var k in strings) { if (has[k]) PlayerPrefs.SetString(k, savedStrings[k]); else PlayerPrefs.DeleteKey(k); }
            foreach (var k in ints) { if (has[k]) PlayerPrefs.SetInt(k, savedInts[k]); else PlayerPrefs.DeleteKey(k); }
            PlayerPrefs.Save();
            for (int i = 0; i < fields.Count; i++) fields[i].SetValue(null, values[i]);
        }
        return "PASS: " + passed + " daily-task checks. Existing task preferences, wallet, listeners and tank save restored.";
    }
}
