using System;
using System.Collections.Generic;
using UnityEngine;

// A LIGHTING MOOD (EFFECTS shop, TYPE: LIGHTING): changes the light in the whole tank — the sun
// colour on the fish, the water haze, the light shafts — plus a soft colour grade (AuraPost).
// Put it on an effect prefab root with WaterEffect (kind = Lighting) and AuraPost. Fades in and
// out with the effect (WaterEffect.blend). One lighting mood at a time; it stacks with an aura
// and a backdrop. LIVE SKY follows the player's own clock: dawn, day, evening and night.
// The tank's own settings come back exactly when no mood is on (TankLookMixer).
[RequireComponent(typeof(WaterEffect))]
[RequireComponent(typeof(AuraPost))]
public class LightingMood : MonoBehaviour
{
    public enum Mood { AmberEvening, Moonlight, DeepSea, LiveSky }
    public Mood mood = Mood.AmberEvening;

    public static readonly List<LightingMood> All = new List<LightingMood>();

    [Serializable]
    public struct Look
    {
        public Color sun, deep, hazeTop, hazeBottom, shaft;
        public float shaftK;                                  // x the tank's own shaft strength
        public float temperature, exposure, contrast, saturation;
        public float bloom, bloomThreshold, vignette;
        public Color vignetteColor;
        public bool split; public Color shadows, highlights; public float balance;

        public static Look Lerp(Look a, Look b, float t)
        {
            return new Look
            {
                sun = Color.Lerp(a.sun, b.sun, t), deep = Color.Lerp(a.deep, b.deep, t),
                hazeTop = Color.Lerp(a.hazeTop, b.hazeTop, t), hazeBottom = Color.Lerp(a.hazeBottom, b.hazeBottom, t),
                shaft = Color.Lerp(a.shaft, b.shaft, t), shaftK = Mathf.Lerp(a.shaftK, b.shaftK, t),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t), exposure = Mathf.Lerp(a.exposure, b.exposure, t),
                contrast = Mathf.Lerp(a.contrast, b.contrast, t), saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                bloom = Mathf.Lerp(a.bloom, b.bloom, t), bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, t),
                vignette = Mathf.Lerp(a.vignette, b.vignette, t), vignetteColor = Color.Lerp(a.vignetteColor, b.vignetteColor, t),
                split = t < 0.5f ? a.split : b.split,
                shadows = Color.Lerp(a.split ? a.shadows : Grey, b.split ? b.shadows : Grey, t),
                highlights = Color.Lerp(a.split ? a.highlights : Grey, b.split ? b.highlights : Grey, t),
                balance = Mathf.Lerp(a.balance, b.balance, t),
            };
        }
    }

    static readonly Color Grey = new Color(0.5f, 0.5f, 0.5f);
    static Color C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

    // ---- the looks (tank defaults for reference: sun 255,240,200  haze 40,94,88 / 9,33,37)
    public static readonly Look Morning = new Look
    {
        sun = C(255, 226, 190), deep = C(90, 130, 170), hazeTop = C(48, 96, 96), hazeBottom = C(12, 34, 42),
        shaft = C(255, 230, 200), shaftK = 1.1f, temperature = 12f, exposure = 0.05f, contrast = 0f, saturation = 5f,
        bloom = 0.6f, bloomThreshold = 0.9f, vignette = 0.12f, vignetteColor = Color.black,
    };
    public static readonly Look Noon = new Look
    {
        sun = C(255, 250, 225), deep = C(70, 125, 175), hazeTop = C(44, 104, 98), hazeBottom = C(10, 38, 42),
        shaft = C(255, 250, 232), shaftK = 1.35f, temperature = 0f, exposure = 0.12f, contrast = 5f, saturation = 10f,
        bloom = 0.5f, bloomThreshold = 0.95f, vignette = 0.08f, vignetteColor = Color.black,
    };
    public static readonly Look Evening = new Look
    {
        sun = C(255, 178, 118), deep = C(120, 90, 140), hazeTop = C(72, 78, 72), hazeBottom = C(26, 22, 36),
        shaft = C(255, 186, 118), shaftK = 1.25f, temperature = 32f, exposure = 0f, contrast = 8f, saturation = 12f,
        bloom = 1.0f, bloomThreshold = 0.75f, vignette = 0.3f, vignetteColor = C(40, 10, 24),
        split = true, shadows = C(96, 64, 120), highlights = C(255, 190, 120), balance = -20f,
    };
    public static readonly Look Night = new Look
    {
        sun = C(170, 200, 255), deep = C(60, 80, 160), hazeTop = C(24, 48, 78), hazeBottom = C(6, 12, 30),
        shaft = C(190, 212, 255), shaftK = 0.6f, temperature = -35f, exposure = -0.35f, contrast = 6f, saturation = -10f,
        bloom = 1.6f, bloomThreshold = 0.65f, vignette = 0.4f, vignetteColor = C(5, 10, 40),
    };
    public static readonly Look Deep = new Look
    {
        sun = C(120, 190, 220), deep = C(30, 60, 120), hazeTop = C(10, 34, 60), hazeBottom = C(2, 8, 20),
        shaft = C(120, 190, 220), shaftK = 0.25f, temperature = -15f, exposure = -0.7f, contrast = 15f, saturation = -5f,
        bloom = 2.0f, bloomThreshold = 0.6f, vignette = 0.45f, vignetteColor = Color.black,
    };

    // Live Sky: the look for an hour of the day (0..24), easing between dawn, day, dusk and night.
    static readonly float[] HOURS = { 0f, 5f, 7f, 11f, 15f, 18.5f, 20.5f, 24f };
    static Look AtSlot(int i) { switch (i) { case 2: return Morning; case 3: case 4: return Noon; case 5: return Evening; default: return Night; } }
    public static Look SkyAt(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        for (int i = 0; i < HOURS.Length - 1; i++)
            if (hour <= HOURS[i + 1])
                return Look.Lerp(AtSlot(i), AtSlot(i + 1), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HOURS[i], HOURS[i + 1], hour)));
        return Night;
    }

    // Test hook: set >= 0 to pretend it's that hour (Live Sky).
    [NonSerialized] public static float testHour = -1f;

    WaterEffect effect;
    AuraPost post;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); testHour = -1f; }

    void Awake() { effect = GetComponent<WaterEffect>(); post = GetComponent<AuraPost>(); }
    void OnEnable() { if (!Application.isPlaying) return; All.Add(this); TankLookMixer.Ensure(); }
    void OnDisable() { All.Remove(this); }

    public float Blend => effect != null ? effect.blend : 1f;

    public Look Current
    {
        get
        {
            switch (mood)
            {
                case Mood.Moonlight: return Night;
                case Mood.DeepSea: return Deep;
                case Mood.LiveSky:
                    float h = testHour >= 0f ? testHour : (float)DateTime.Now.TimeOfDay.TotalHours;
                    return SkyAt(h);
                default: return Evening;
            }
        }
    }

    void Update()
    {
        if (post == null) return;
        var l = Current;                                       // the colour grade (AuraPost renders it)
        post.bloomOn = true; post.bloomIntensity = l.bloom; post.bloomThreshold = l.bloomThreshold; post.bloomPulse = 0f;
        post.colorOn = true; post.exposure = l.exposure; post.contrast = l.contrast; post.saturation = l.saturation;
        post.colorFilter = Color.white; post.hueSwing = 0f;
        post.whiteBalanceOn = Mathf.Abs(l.temperature) > 0.5f; post.temperature = l.temperature; post.tint = 0f;
        post.splitOn = l.split; post.shadows = l.shadows; post.highlights = l.highlights; post.balance = l.balance;
        post.fringe = 0f;
        post.vignetteOn = l.vignette > 0.01f; post.vignetteColor = l.vignetteColor; post.vignetteIntensity = l.vignette;
    }
}
