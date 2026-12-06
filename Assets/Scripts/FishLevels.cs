using System;
using System.Collections.Generic;
using UnityEngine;

// CARE LEVELS: every fish earns care XP when you look after it (feeding it when it's hungry,
// soothing it, watching it grow up) and levels up from 1 to 10. Each level pays shells; levels
// 5 and 10 also pay pearls. Higher levels make a fish add a little more to the tide pot.
// Saved by fish id in pf_fishlv_v1 (the frozen fish save is never touched).
public class FishLevels : MonoBehaviour
{
    public const int MaxLevel = 10;
    const string KEY = "pf_fishlv_v1";

    [Header("Care XP")]
    public int xpFed = 10;
    public int xpSoothed = 6;
    public int xpGrewUp = 25;

    [Serializable] class Entry { public string id; public int level = 1, xp; }
    [Serializable] class SaveData { public List<Entry> fish = new List<Entry>(); }

    static SaveData data;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { data = null; Changed = null; }

    static SaveData Data
    {
        get
        {
            if (data != null) return data;
            try { data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(KEY, "")); } catch { data = null; }
            if (data == null || data.fish == null) data = new SaveData();
            return data;
        }
    }

    static Entry Find(string id, bool create)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var e in Data.fish) if (e.id == id) return e;
        if (!create) return null;
        var n = new Entry { id = id };
        Data.fish.Add(n);
        return n;
    }

    static string IdOf(Component fish)
    {
        var identity = fish != null ? fish.GetComponent<FishIdentity>() : null;
        return identity != null && identity.IsPersistent ? identity.Id : null;
    }

    // XP needed to go from `level` to the next one.
    public static int XpForNext(int level) => 30 + 20 * level;
    public static int Level(Component fish) => Find(IdOf(fish), false)?.level ?? 1;
    public static int Xp(Component fish) => Find(IdOf(fish), false)?.xp ?? 0;
    public static int ShellsFor(int level) => 10 * level;
    public static int PearlsFor(int level) => level == 5 ? 1 : level == MaxLevel ? 3 : 0;

    public static void Forget(Component fish)
    {
        var e = Find(IdOf(fish), false);
        if (e == null) return;
        Data.fish.Remove(e);
        Save();
    }

    static void Save() { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); Changed?.Invoke(); }

    public static void AddXp(FishController fish, int amount)
    {
        if (fish == null || amount <= 0) return;
        var e = Find(IdOf(fish), true);
        if (e == null || e.level >= MaxLevel) return;
        e.xp += amount;
        while (e.level < MaxLevel && e.xp >= XpForNext(e.level))
        {
            e.xp -= XpForNext(e.level);
            e.level++;
            int shells = ShellsFor(e.level), pearls = PearlsFor(e.level);
            Vector2 at = (Vector2)fish.transform.position + Vector2.up * 0.5f;
            Rewards.Shells(shells, at);
            if (pearls > 0) Rewards.Pearls(pearls, at + Vector2.up * 0.35f);
            AudioManager.Instance?.PlaySparkle();
            string name = (fish.State != null ? fish.State.fishName : "FISH").ToUpperInvariant();
            if (name.Length > 12) name = name.Substring(0, 12);
            TaskToast.Show(name + " IS NOW LEVEL " + e.level + "!", pearls > 0 ? "pearl" : "shell", pearls > 0 ? pearls : shells);
        }
        if (e.level >= MaxLevel) e.xp = 0;
        Save();
    }

    void OnEnable() { FishGameplayEvents.Occurred -= OnEvent; FishGameplayEvents.Occurred += OnEvent; }
    void OnDisable() { FishGameplayEvents.Occurred -= OnEvent; }

    void OnEvent(FishGameplayEvent e)
    {
        int xp = e.Type == FishGameplayEventType.FishFed ? xpFed
               : e.Type == FishGameplayEventType.FishSoothed ? xpSoothed
               : e.Type == FishGameplayEventType.FishStageChanged ? xpGrewUp : 0;
        if (xp <= 0 || string.IsNullOrEmpty(e.SubjectFishId)) return;
        foreach (var f in FishController.All)
            if (f != null && IdOf(f) == e.SubjectFishId) { AddXp(f, xp); return; }
    }
}
