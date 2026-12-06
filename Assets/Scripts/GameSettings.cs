using UnityEngine;

// Persisted player settings (PlayerPrefs). All reads are wrapped in try/catch with
// sensible defaults. Call Changed() after any edit to save + notify listeners
// (AudioManager applies volume live; TankUI updates the panel).
public static class GameSettings
{
    public static float MasterVolume = 0.8f;   // 0..1
    public static bool  Muted        = false;
    public static bool  LightsAuto   = false;   // false = Manual, true = Auto
    public static bool  LightsClock  = false;   // CLOCK: the tank follows the real time of day (dims in the evening, dark at night)
    public static float AutoDelay    = 20f;      // seconds of no input before lights-out
    public static bool  CalmTank     = false;   // quiet watching: no speech bubbles, few particles, long gaps between events

    // How much of the little extras (floating specks, ripples, sand puffs, wake bubbles) to show.
    // Normal is already trimmed for a calmer tank; CALM TANK keeps only a trace.
    public static float ExtrasScale => !Application.isPlaying ? 1f : CalmTank ? 0.25f : 0.6f;   // edit mode: the scene's own values

    public static event System.Action OnChanged;

    const string K_VOL = "mm_master_volume";
    const string K_MUTE = "mm_muted";
    const string K_AUTO = "mm_lights_auto";
    const string K_DELAY = "mm_auto_delay";
    const string K_CALM = "pf_calm_tank";
    const string K_CLOCK = "pf_lights_clock";

    static bool loaded;

    public static void Load()
    {
        try
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(K_VOL, 0.8f));
            Muted        = PlayerPrefs.GetInt(K_MUTE, 0) == 1;
            LightsAuto   = PlayerPrefs.GetInt(K_AUTO, 0) == 1;
            AutoDelay    = Mathf.Clamp(PlayerPrefs.GetFloat(K_DELAY, 20f), 5f, 120f);
            CalmTank     = PlayerPrefs.GetInt(K_CALM, 0) == 1;
            LightsClock  = PlayerPrefs.GetInt(K_CLOCK, 0) == 1;
        }
        catch
        {
            MasterVolume = 0.8f; Muted = false; LightsAuto = false; AutoDelay = 20f; CalmTank = false; LightsClock = false;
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
            PlayerPrefs.SetInt(K_CALM, CalmTank ? 1 : 0);
            PlayerPrefs.SetInt(K_CLOCK, LightsClock ? 1 : 0);
            PlayerPrefs.Save();
        }
        catch { /* ignore storage errors */ }

        if (OnChanged != null) OnChanged.Invoke();
    }
}
