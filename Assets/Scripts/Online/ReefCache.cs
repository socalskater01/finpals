using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Pictures from THE REEF and friends' tanks, kept on the phone so each one is downloaded once.
// REEF photos never change after posting (a post id always means the same picture), so a cached
// copy is always right. Friend tanks are stored with the time they were shared, and the server
// only sends a new picture when that time moves on. Oldest files go first past 120 files / 24 MB.
public static class ReefCache
{
    const int MAX_FILES = 120;
    const long MAX_BYTES = 24L * 1024 * 1024;

    static string Dir => Path.Combine(Application.persistentDataPath, "ReefCache");

    static string Safe(string key)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in key) if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
        return sb.ToString();
    }

    public static byte[] Get(string key)
    {
        try
        {
            string f = Path.Combine(Dir, Safe(key) + ".png");
            if (!File.Exists(f)) return null;
            File.SetLastWriteTimeUtc(f, System.DateTime.UtcNow);       // recently used: keep it longer
            return File.ReadAllBytes(f);
        }
        catch { return null; }
    }

    public static void Put(string key, byte[] png)
    {
        if (png == null || png.Length == 0) return;
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(Path.Combine(Dir, Safe(key) + ".png"), png);
            Trim();
        }
        catch (System.Exception e) { Debug.LogWarning("[ReefCache] " + e.Message); }
    }

    public static void Remove(string prefix)
    {
        try
        {
            if (!Directory.Exists(Dir)) return;
            foreach (var f in Directory.GetFiles(Dir, Safe(prefix) + "*.png")) File.Delete(f);
        }
        catch { }
    }

    // ids of REEF posts whose thumbnail is already here (the server then leaves those out of the list)
    public static List<string> ThumbIds(int max = 100)
    {
        var l = new List<string>();
        try
        {
            if (!Directory.Exists(Dir)) return l;
            var files = new DirectoryInfo(Dir).GetFiles("t_*.png");
            System.Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            foreach (var f in files) { if (l.Count >= max) break; l.Add(Path.GetFileNameWithoutExtension(f.Name).Substring(2)); }
        }
        catch { }
        return l;
    }

    // a friend's tank: the cached copy and the time it was shared (0 = none)
    public static long TankTime(string friendId)
    {
        try
        {
            if (!Directory.Exists(Dir)) return 0;
            foreach (var f in Directory.GetFiles(Dir, "k_" + Safe(friendId) + "_*.png"))
                if (long.TryParse(Path.GetFileNameWithoutExtension(f).Substring(3 + Safe(friendId).Length), out var t)) return t;
        }
        catch { }
        return 0;
    }

    public static byte[] Tank(string friendId, long t) => Get("k_" + friendId + "_" + t);

    public static void PutTank(string friendId, long t, byte[] png)
    {
        Remove("k_" + friendId + "_");
        Put("k_" + friendId + "_" + t, png);
    }

    static void Trim()
    {
        var files = new DirectoryInfo(Dir).GetFiles("*.png");
        long total = 0;
        foreach (var f in files) total += f.Length;
        if (files.Length <= MAX_FILES && total <= MAX_BYTES) return;
        System.Array.Sort(files, (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
        int n = files.Length;
        foreach (var f in files)
        {
            if (n <= MAX_FILES && total <= MAX_BYTES) break;
            total -= f.Length; n--;
            try { f.Delete(); } catch { }
        }
    }
}
