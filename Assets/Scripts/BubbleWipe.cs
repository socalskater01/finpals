using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Scene change as a dive: a rush of bubbles sweeps up the screen, the water behind them
// deepens to cover everything, the next scene loads underneath, then the bubbles carry on up
// and the water clears to reveal it. Survives the scene load (DontDestroyOnLoad).
public class BubbleWipe : MonoBehaviour
{
    public static float Cover = 0.7f, Reveal = 0.9f;   // seconds: bubbles cover the screen / clear again
    static Color Water => FinpalsUITheme.Current.BackgroundDeep;

    string scene;
    Image back;
    RectTransform canvasRt;
    readonly System.Collections.Generic.List<(RectTransform rt, float speed, float wob, float x)> bubbles =
        new System.Collections.Generic.List<(RectTransform, float, float, float)>();
    float t;
    bool loaded;

    public static void LoadScene(string sceneName)
    {
        var go = new GameObject("BubbleWipe");
        DontDestroyOnLoad(go);
        var w = go.AddComponent<BubbleWipe>();
        w.scene = sceneName;
    }

    void Start()
    {
        var canvas = PixelUI.CreateCanvas("BubbleWipeCanvas", 1000);
        canvas.transform.SetParent(transform, false);
        canvasRt = (RectTransform)canvas.transform;
        back = PixelUI.Fill("water", canvas.transform, 0, 0, 10, 10, new Color(Water.r, Water.g, Water.b, 0f), true);
        var brt = back.rectTransform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        Vector2 size = canvasRt.rect.size;
        if (size.x < 10f) size = new Vector2(480, 270);
        for (int i = 0; i < 70; i++)
        {
            var s = PixelUI.UISprite("wipe_bubble_" + Random.Range(0, 3));
            var img = PixelUI.Icon("b", canvas.transform, 0, 0, s, Color.white);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = new Vector2(0.5f, 0.5f);
            float x = Random.Range(0f, size.x);
            rt.anchoredPosition = new Vector2(x, -Random.Range(10f, size.y * 0.9f));
            bubbles.Add((rt, Random.Range(size.y * 0.9f, size.y * 1.6f), Random.Range(0f, 6f), x));
        }
        AudioManager.Instance?.PlayWhoosh();
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float dt = Time.unscaledDeltaTime;
        foreach (var b in bubbles)
        {
            var p = b.rt.anchoredPosition;
            b.rt.anchoredPosition = new Vector2(Mathf.Round(b.x + Mathf.Sin(t * 5f + b.wob) * 2f), Mathf.Round(p.y + b.speed * dt));
        }
        if (!loaded)
        {
            back.color = new Color(Water.r, Water.g, Water.b, Mathf.Clamp01(t / Cover));
            if (t >= Cover) { loaded = true; t = 0f; SceneManager.LoadScene(scene); }
        }
        else
        {
            back.color = new Color(Water.r, Water.g, Water.b, 1f - Mathf.Clamp01(t / Reveal));
            if (t >= Reveal + 0.6f) Destroy(gameObject);
        }
    }
}
