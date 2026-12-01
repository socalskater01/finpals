using UnityEngine;

// Persisted player settings (PlayerPrefs). All reads are wrapped in try/catch with
// sensible defaults. Call Changed() after any edit to save + notify listeners
// (AudioManager applies volume live; TankUI updates the panel).
public static class GameSettings
{
    public static float MasterVolume = 0.8f;   // 0..1
    public static bool  Muted        = false;
    public static bool  LightsAuto   = false;   // false = Manual, true = Auto
    public static float AutoDelay    = 20f;      // seconds of no input before lights-out

    public static event System.Action OnChanged;

    const string K_VOL = "mm_master_volume";
    const string K_MUTE = "mm_muted";
    const string K_AUTO = "mm_lights_auto";
    const string K_DELAY = "mm_auto_delay";

    static bool loaded;

    public static void Load()
    {
        try
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(K_VOL, 0.8f));
            Muted        = PlayerPrefs.GetInt(K_MUTE, 0) == 1;
            LightsAuto   = PlayerPrefs.GetInt(K_AUTO, 0) == 1;
            AutoDelay    = Mathf.Clamp(PlayerPrefs.GetFloat(K_DELAY, 20f), 5f, 120f);
        }
        catch
        {
            MasterVolume = 0.8f; Muted = false; LightsAuto = false; AutoDelay = 20f;
        }
        loaded = true;
    }

    public static void EnsureLoaded() { if (!loaded) Load(); }

    public static void Changed()
    {
        try
        {
            PlayerPrefs.SetFloat(K_VOL, MasterVolume);
            PlayerPrefs.SetInt(K_MUTE, Muted ? 1 : 0);
            PlayerPrefs.SetInt(K_AUTO, LightsAuto ? 1 : 0);
            PlayerPrefs.SetFloat(K_DELAY, AutoDelay);
            PlayerPrefs.Save();
        }
        catch { /* ignore storage errors */ }

        if (OnChanged != null) OnChanged.Invoke();
    }
}
