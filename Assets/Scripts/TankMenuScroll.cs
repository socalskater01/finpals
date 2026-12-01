using UnityEngine;
using UnityEngine.UI;

// A clipped touch/scroll-wheel list with a small, noninteractive pixel position marker.
public sealed class TankMenuScroll : MonoBehaviour
{
    public RectTransform Content { get; private set; }
    public ScrollRect Scroll { get; private set; }
    public float Width => Content.sizeDelta.x;
    public float ViewHeight => Scroll.viewport.rect.height;
    Image track, thumb;

    public static TankMenuScroll Create(Transform parent, float x, float y, float width, float height)
    {
        var root = PixelUI.Rect("List", parent, x, y, width, height);
        var list = root.gameObject.AddComponent<TankMenuScroll>();
        var viewport = PixelUI.Rect("Viewport", root, 0, 0, width - 6, height);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        list.Content = PixelUI.Rect("Content", viewport, 0, 0, width - 6, 0);
        list.Scroll = viewport.gameObject.AddComponent<ScrollRect>();
        list.Scroll.viewport = viewport; list.Scroll.content = list.Content;
        list.Scroll.horizontal = false; list.Scroll.movementType = ScrollRect.MovementType.Clamped;
        list.Scroll.scrollSensitivity = 24;
        list.track = PixelUI.Fill("Track", root, width - 3, 0, 2, height, PixelUI.SEG_OFF);
        list.thumb = PixelUI.Fill("Thumb", list.track.transform, 0, 0, 2, 10, TankMenuStyle.Aqua);
        return list;
    }

    public void SetHeight(float height)
    {
        Content.sizeDelta = new Vector2(Width, height);
        Scroll.StopMovement();
        Content.anchoredPosition = new Vector2(0, Mathf.Clamp(Content.anchoredPosition.y, 0, Mathf.Max(0, height - ViewHeight)));
    }

    public void Reveal(int index, float rowHeight)
    {
        Scroll.StopMovement();
        Content.anchoredPosition = new Vector2(0, Mathf.Clamp(index * rowHeight - (ViewHeight - rowHeight) / 2,
            0, Mathf.Max(0, Content.sizeDelta.y - ViewHeight)));
    }

    void LateUpdate()
    {
        float extra = Content.sizeDelta.y - ViewHeight;
        track.gameObject.SetActive(extra > 1);
        if (extra <= 1) return;
        float height = Mathf.Max(8, Mathf.Round(ViewHeight * ViewHeight / Content.sizeDelta.y));
        thumb.rectTransform.sizeDelta = new Vector2(2, height);
        thumb.rectTransform.anchoredPosition = new Vector2(0, -Mathf.Round((ViewHeight - height) * Mathf.Clamp01(Content.anchoredPosition.y / extra)));
    }
}
