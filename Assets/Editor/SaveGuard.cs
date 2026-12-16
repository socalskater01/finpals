using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Microsoft.Win32;

// Editor-only save backup for Play-mode tests. Reads Unity's REAL editor PlayerPrefs (from inside the
// editor process - tools outside Unity may see a sandboxed/virtualised copy of HKCU that never changes),
// restores through the PlayerPrefs API (Unity keeps its own copy in memory), and verifies byte-for-byte.
//   SaveGuard.Snapshot("mockups/save_backups/x.tsv")  -> key count
//   SaveGuard.Restore("mockups/save_backups/x.tsv")   -> deletes keys not in the file, sets every key, saves
//   SaveGuard.Diff("mockups/save_backups/x.tsv")      -> "0 differences" when the save matches the file
public static class SaveGuard
{
    const string PATH = @"Software\Unity\UnityEditor\DefaultCompany\pocketfish";
    static readonly string[] Volatile = { "unity.player_session", "unity_connect.", "unity.cloud_userid" };

    static string Strip(string raw) { int i = raw.LastIndexOf("_h"); return i > 0 && raw.Substring(i + 2).All(char.IsDigit) ? raw.Substring(0, i) : raw; }

    static Dictionary<string, (RegistryValueKind kind, string data)> Read()
    {
        var d = new Dictionary<string, (RegistryValueKind, string)>();
        using (var k = Registry.CurrentUser.OpenSubKey(PATH))
        {
            if (k == null) return d;
            foreach (var n in k.GetValueNames())
            {
                object v = k.GetValue(n);
                // ints come back as int (DWORD), floats as long (QWORD: the bits of a double), strings as bytes
                var kind = v is long ? RegistryValueKind.QWord : v is int ? RegistryValueKind.DWord : RegistryValueKind.Binary;
                string data = v is byte[] b ? System.Convert.ToBase64String(b) : System.Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
                d[n] = (kind, data);
            }
        }
        return d;
    }

    public static int Snapshot(string file)
    {
        PlayerPrefs.Save();
        var d = Read();
        File.WriteAllLines(file, d.Select(kv => kv.Key + "\t" + kv.Value.kind + "\t" + kv.Value.data).ToArray());
        return d.Count;
    }

    static Dictionary<string, (RegistryValueKind kind, string data)> Load(string file)
    {
        var d = new Dictionary<string, (RegistryValueKind, string)>();
        foreach (var line in File.ReadAllLines(file))
        {
            var p = line.Split('\t'); if (p.Length < 3) continue;
            d[p[0]] = ((RegistryValueKind)System.Enum.Parse(typeof(RegistryValueKind), p[1]), p[2]);
        }
        return d;
    }

    public static string Restore(string file)
    {
        if (EditorApplication.isPlaying) return "stop Play first";
        var want = Load(file);
        var have = Read();
        int del = 0, set = 0;
        foreach (var n in have.Keys) if (!want.ContainsKey(n)) { PlayerPrefs.DeleteKey(Strip(n)); del++; }
        foreach (var kv in want)
        {
            string key = Strip(kv.Key);
            if (have.TryGetValue(kv.Key, out var cur) && cur.kind == kv.Value.kind && cur.data == kv.Value.data) continue;
            PlayerPrefs.DeleteKey(key);
            if (kv.Value.kind == RegistryValueKind.DWord) PlayerPrefs.SetInt(key, (int)long.Parse(kv.Value.data));
            else if (kv.Value.kind == RegistryValueKind.QWord) PlayerPrefs.SetFloat(key, (float)System.BitConverter.Int64BitsToDouble(long.Parse(kv.Value.data)));
            else if (kv.Value.kind == RegistryValueKind.Binary)
            {
                var b = System.Convert.FromBase64String(kv.Value.data);
                bool isString = b.Length > 0 && b[b.Length - 1] == 0 && System.Array.IndexOf(b, (byte)0) == b.Length - 1;
                if (isString) PlayerPrefs.SetString(key, Encoding.UTF8.GetString(b, 0, b.Length - 1));
                else if (b.Length == 8) PlayerPrefs.SetFloat(key, (float)System.BitConverter.ToDouble(b, 0));
                else if (b.Length == 1 && b[0] == 0) PlayerPrefs.SetString(key, "");
                else PlayerPrefs.SetString(key, Encoding.UTF8.GetString(b));
            }
            set++;
        }
        PlayerPrefs.Save();
        return "deleted " + del + ", set " + set + "; " + Diff(file);
    }

    public static string Diff(string file)
    {
        PlayerPrefs.Save();
        var want = Load(file);
        var have = Read();
        var sb = new StringBuilder(); int n = 0;
        foreach (var kv in want)
        {
            if (Volatile.Any(v => kv.Key.StartsWith(v))) continue;
            if (!have.TryGetValue(kv.Key, out var cur)) { n++; sb.Append(" missing " + Strip(kv.Key)); }
            else if (cur.data != kv.Value.data) { n++; sb.Append(" changed " + Strip(kv.Key)); }
        }
        foreach (var k in have.Keys) if (!want.ContainsKey(k) && !Volatile.Any(v => k.StartsWith(v))) { n++; sb.Append(" extra " + Strip(k)); }
        return n + " differences" + sb;
    }
}
