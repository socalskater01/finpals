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
        if (GameSettings.LightsAuto)
        {
            bool shouldBeOn = env.TimeSinceInput < GameSettings.AutoDelay;
            if (env.LightOn != shouldBeOn) env.SetLight(shouldBeOn);
        }

        // Smoothly fade the tint between day (0) and night (NIGHT_ALPHA).
        float target = env.LightOn ? 0f : NIGHT_ALPHA;
        darkness = Mathf.MoveTowards(darkness, target, (NIGHT_ALPHA / FADE_SECONDS) * Time.deltaTime);
        var c = tint.color; c.a = darkness; tint.color = c;

        // Sleepier fish at night (subtle).
        float dayFactor = 1f - darkness / NIGHT_ALPHA;
        env.SwimSpeedMultiplier = Mathf.Lerp(NIGHT_SPEED, 1f, dayFactor);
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
