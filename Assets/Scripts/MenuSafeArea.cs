using UnityEngine;

// The title has its own integer scaler; Tank canvases retain PixelCanvasScaler.
[RequireComponent(typeof(Canvas))]
public sealed class MenuSafeArea : MonoBehaviour
{
    public RectTransform Content { get; private set; }
    Canvas canvas;
    int lastWidth, lastHeight;
    Rect lastSafe;

    public void Bind(RectTransform content)
    {
        canvas = GetComponent<Canvas>();
        Content = content;
        var oldScaler = GetComponent<PixelCanvasScaler>();
        if (oldScaler != null) oldScaler.enabled = false;
        Apply(true);
    }

    public static int ScaleFor(Rect safe)
    {
        return Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(safe.width / 480f, safe.height / 270f)));
    }

    // Round inward so every control stays inside the cutout-free area, on whole UI pixels.
    public static Rect InsetToPixels(Rect safe, int scale)
    {
        return Rect.MinMaxRect(Mathf.Ceil(safe.xMin / scale) * scale,
            Mathf.Ceil(safe.yMin / scale) * scale,
            Mathf.Floor(safe.xMax / scale) * scale, Mathf.Floor(safe.yMax / scale) * scale);
    }

    void LateUpdate() { Apply(false); }

    void Apply(bool force)
    {
        if (Content == null || Screen.width <= 0 || Screen.height <= 0) return;
        Rect safe = Screen.safeArea;
        if (!force && lastWidth == Screen.width && lastHeight == Screen.height && safe == lastSafe) return;
        lastWidth = Screen.width; lastHeight = Screen.height; lastSafe = safe;
        int scale = ScaleFor(safe);
        canvas.scaleFactor = scale;
        safe = InsetToPixels(safe, scale);
        Content.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        Content.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        Content.offsetMin = Content.offsetMax = Vector2.zero;
    }
}
