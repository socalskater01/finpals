using UnityEngine;

// The player's shells and pearls, plus one-time achievements — saved with PlayerPrefs so they
// persist between sessions. UI listens to Changed; spending is ready for the upgrades menu.
public static class Wallet
{
    const string K_SHELLS = "pf_shells", K_PEARLS = "pf_pearls", K_ACH = "pf_ach_";

    public static event System.Action Changed;

    // TESTFLIGHT TESTING: unlimited shells and pearls on the phone (shows 999,999, buying costs nothing).
    // The Unity editor ignores it, so the save on the dev PC is untouched.
    // !!! SET TO false BEFORE ANY APP STORE RELEASE (App Store builds are promoted TestFlight builds) !!!
    public const bool TESTFLIGHT_UNLIMITED = true;
    public static bool Unlimited => TESTFLIGHT_UNLIMITED && !Application.isEditor;
    const int UNLIMITED_SHOWN = 999999;

    public static int Shells => Unlimited ? UNLIMITED_SHOWN : PlayerPrefs.GetInt(K_SHELLS, 0);
    public static int Pearls => Unlimited ? UNLIMITED_SHOWN : PlayerPrefs.GetInt(K_PEARLS, 0);

    static int Stored(string key) => PlayerPrefs.GetInt(key, 0);
    public static void AddShells(int n) { if (n != 0) Set(K_SHELLS, Stored(K_SHELLS) + n); }
    public static void AddPearls(int n) { if (n != 0) Set(K_PEARLS, Stored(K_PEARLS) + n); }

    public static bool TrySpendShells(int n) { if (n < 0 || Shells < n) return false; if (!Unlimited) Set(K_SHELLS, Stored(K_SHELLS) - n); else Changed?.Invoke(); return true; }
    public static bool TrySpendPearls(int n) { if (n < 0 || Pearls < n) return false; if (!Unlimited) Set(K_PEARLS, Stored(K_PEARLS) - n); else Changed?.Invoke(); return true; }

    public static bool CanAfford(int shells, int pearls) => Shells >= Mathf.Max(0, shells) && Pearls >= Mathf.Max(0, pearls);

    // Spend both at once, or nothing if either is short.
    public static bool TrySpend(int shells, int pearls)
    {
        if (!CanAfford(shells, pearls)) return false;
        if (Unlimited) { Changed?.Invoke(); return true; }
        PlayerPrefs.SetInt(K_SHELLS, Shells - Mathf.Max(0, shells));
        PlayerPrefs.SetInt(K_PEARLS, Pearls - Mathf.Max(0, pearls));
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    public static bool HasAchievement(string id) => PlayerPrefs.GetInt(K_ACH + id, 0) == 1;
    public static void Unlock(string id) { PlayerPrefs.SetInt(K_ACH + id, 1); PlayerPrefs.Save(); }

    static void Set(string key, int v)
    {
        PlayerPrefs.SetInt(key, Mathf.Max(0, v));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
