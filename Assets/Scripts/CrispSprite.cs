using UnityEngine;
using UnityEngine.UI;

// Draws a world sprite on a full-resolution overlay instead of through the tank camera.
// The tank renders on the 1x pixel grid (480 x 270, upscaled); a few small, detailed pieces
// (the request bubbles) are drawn on their own finer grid and must not be squeezed onto it.
// The SpriteRenderer keeps its position / scale / colour logic; this just mirrors it.
[RequireComponent(typeof(SpriteRenderer))]
public sealed class CrispSprite : MonoBehaviour
{
    static Canvas overlay;
    SpriteRenderer sr;
    Image image;

    static Canvas Overlay()
    {
        if (overlay != null) return overlay;
        var go = new GameObject("CrispSprites");
        overlay = go.AddComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = -50;                // under every menu canvas
        overlay.pixelPerfect = true;
        return overlay;
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(Overlay().transform, false);
        image = go.AddComponent<Image>();
        image.raycastTarget = false;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || sr == null || image == null) return;
        sr.enabled = false;
        var s = sr.sprite;
        image.enabled = s != null && gameObject.activeInHierarchy;
        if (s == null) return;
        if (image.sprite != s) image.sprite = s;
        image.color = sr.color;
        var c = Overlay();
        float k = c.scaleFactor > 0 ? c.scaleFactor : 1f;
        Vector3 p = cam.WorldToScreenPoint(transform.position);
        float pxPerUnit = cam.WorldToScreenPoint(transform.position + Vector3.up).y - p.y;
        Vector2 size = s.rect.size / s.pixelsPerUnit * pxPerUnit * transform.lossyScale.y;
        var rt = image.rectTransform;
        rt.pivot = new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
        rt.sizeDelta = new Vector2(Mathf.Round(size.x), Mathf.Round(size.y)) / k;
        rt.position = new Vector3(Mathf.Round(p.x), Mathf.Round(p.y), 0f);
    }

    void OnDisable() { if (image != null) image.enabled = false; }
    void OnDestroy() { if (image != null) Destroy(image.gameObject); }
}
