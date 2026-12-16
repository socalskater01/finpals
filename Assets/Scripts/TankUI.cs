using UnityEngine;
using UnityEngine.UI;

// Builds the Tank scene's HUD in code and owns the day/night visuals:
//   - a full-screen dark TINT overlay (alpha lerps 0<->0.5 as LightOn changes, ~1.5s)
//   - Auto lights-out (turn light off after N seconds of no input; any tap wakes it)
//   - gentle night slow-down for the fish (via TankEnvironment.SwimSpeedMultiplier)
// No on-screen HUD buttons: the light is switched in Settings (fish card -> MORE -> SETTINGS),
// or with the L key.
public class TankUI : MonoBehaviour
{
    const float NIGHT_ALPHA = 0.5f;
    const float FADE_SECONDS = 1.5f;
    const float NIGHT_SPEED = 0.6f;
    const float SWIM_PACE = 0.8f;      // overall swim pace: calmer, more aquarium-like (2026-12-10)

    Image tint;
    float darkness;

    void Start()
    {
        GameSettings.EnsureLoaded();
        FishCardController.EnsureEventSystem();

        BuildTint();

        var env = TankEnvironment.Instance;
        darkness = (env != null && env.LightOn) ? 0f : NIGHT_ALPHA;
    }

    void Update()
    {
        var env = TankEnvironment.Instance;
        if (env == null) return;

        // Auto lights-out: light follows activity — on while input is recent, off after
        // the delay. A tap (MarkPlayerActive) resets the timer and wakes it immediately.
        float clockDark = -1f;
        if (GameSettings.LightsClock)
        {
            // CLOCK: follows the real time of day - bright from 8 to 6, dimming through the evening,
            // dark at night (lights off: the fish sleep), brightening again from 6 in the morning
            clockDark = ClockDarkness(LightingMood.testHour >= 0f ? LightingMood.testHour : (float)System.DateTime.Now.TimeOfDay.TotalHours);
            bool shouldBeOn = clockDark < NIGHT_ALPHA * 0.6f;
            if (env.LightOn != shouldBeOn) env.SetLight(shouldBeOn);
        }
        else if (GameSettings.LightsAuto)
        {
            bool shouldBeOn = env.TimeSinceInput < GameSettings.AutoDelay;
            if (env.LightOn != shouldBeOn) env.SetLight(shouldBeOn);
        }

        // Smoothly fade the tint between day (0) and night (NIGHT_ALPHA).
        float target = clockDark >= 0f ? clockDark : env.LightOn ? 0f : NIGHT_ALPHA;
        darkness = Mathf.MoveTowards(darkness, target, (NIGHT_ALPHA / FADE_SECONDS) * Time.deltaTime);
        var c = tint.color; c.a = darkness; tint.color = c;

        // Sleepier fish at night (subtle).
        float dayFactor = 1f - darkness / NIGHT_ALPHA;
        env.SwimSpeedMultiplier = Mathf.Lerp(NIGHT_SPEED, 1f, dayFactor) * SWIM_PACE;
    }

    // how dark the tank is at this hour with CLOCK lights (0 day .. NIGHT_ALPHA night)
    public static float ClockDarkness(float hour)
    {
        float k;
        if (hour < 6f || hour >= 22f) k = 1f;
        else if (hour < 8f) k = 1f - (hour - 6f) / 2f;         // sunrise
        else if (hour < 18f) k = 0f;
        else k = (hour - 18f) / 4f;                             // evening: dims slowly until 10 pm
        return Mathf.SmoothStep(0f, 1f, k) * NIGHT_ALPHA;
    }

    void BuildTint()
    {
        var go = new GameObject("TintCanvas", typeof(Canvas), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
        var img = new GameObject("Tint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        img.transform.SetParent(go.transform, false);
        var rt = img.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        tint = img.GetComponent<Image>(); tint.color = new Color(0f, 0.02f, 0.08f, 0f); tint.raycastTarget = false; // never blocks input
    }

}
