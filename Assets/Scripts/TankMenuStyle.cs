using System;
using UnityEngine;
using UnityEngine.UI;

// Shared presentation primitives for Tank menus. No gameplay state or subscriptions.
public static class TankMenuStyle
{
    public static Color Navy => FinpalsUITheme.Current.BackgroundPanel;
    public static Color Row => FinpalsUITheme.Current.BackgroundCard;
    public static Color Selected => FinpalsUITheme.Current.BackgroundRaised;
    public static Color Aqua => FinpalsUITheme.Current.Seafoam;
    public static Color Text => FinpalsUITheme.Current.TextPrimary;
    public static Color Muted => FinpalsUITheme.Current.TextMuted;
    public static Color Gold => FinpalsUITheme.Current.Gold;
    public const float PageWidth = 444, PageHeight = 178;
    public const float NavigationHeight = 24, NavigationGap = 6, PagePadding = 10;

    public static void PlaceNavigation(Button button, float x, float y, float width)
    {
        var rt = (RectTransform)button.transform;
        PixelUI.Place(rt, x, y, width, NavigationHeight);
        rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition += new Vector2(width / 2, -NavigationHeight / 2);
        PixelUI.Place(button.transform.Find("label").GetComponent<RectTransform>(), 0, 8, width, 9);
    }

    public static RectTransform Stretch(string name, Transform parent)
    {
        var rect = PixelUI.Rect(name, parent, 0, 0, 0, 0);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    public static Button Button(string name, Transform parent, float x, float y, float w, float h,
        string label, Action action, bool positive = false, float hitPadding = 2f)
    {
        var button = PixelUI.Button(name, parent, x, y, w, h, label, action);
        var rect = (RectTransform)button.transform;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition += new Vector2(w * .5f, -h * .5f);
        PixelUI.SetBoxColors(button.GetComponent<Image>(), positive ? Gold : FinpalsUITheme.Current.ButtonSecondary, positive ? Gold : Aqua);
        button.transform.Find("label").GetComponent<Text>().color = positive ? Navy : Text;
        SeaGlassUI.ButtonStates(button);
        if (positive) GoldPrimaryButton.Apply(button, true, Row, Aqua, Text);
        if (hitPadding > 0)
        {
            var hit = button.transform.Find("TouchArea") as RectTransform;
            if (hit == null)
            {
                hit = Stretch("TouchArea", button.transform);
                hit.gameObject.AddComponent<Image>().color = Color.clear;
            }
            float vertical = Mathf.Max(hitPadding, (FinpalsUITheme.Current.MinimumTouchHeight - h) / 2);
            hit.offsetMin = new Vector2(-hitPadding, -vertical); hit.offsetMax = new Vector2(hitPadding, vertical);
            hit.SetAsFirstSibling();
        }
        return button;
    }

    public static void Tab(Button button, bool selected)
    {
        SeaGlassUI.Tab(button.GetComponent<Image>(), button.transform.Find("label").GetComponent<Text>(), selected);
    }

    public static void Gear(Button button)
    {
        string[] pixels = { "...###...", ".#.###.#.", ".#######.", "###...###", "###...###", "###...###", ".#######.", ".#.###.#.", "...###..." };
        for (int y = 0; y < pixels.Length; y++)
            for (int x = 0; x < pixels[y].Length; x++)
                if (pixels[y][x] == '#') PixelUI.Fill("Cog", button.transform, 6 + x, 6 + y, 1, 1, Text);
    }

    public static string PopulationLabel(int count, int capacity)
    {
        return capacity <= 0 || count > capacity ? count + " FISH" : count + " / " + capacity + " FISH";
    }

    public static void FitIcon(Image image, Sprite sprite, float x, float y, float width, float height)
    {
        image.sprite = sprite;
        Vector2 size = sprite != null ? new Vector2(Px.ArtW(sprite), Px.ArtH(sprite)) : new Vector2(16, 16);   // art pixels
        float fit = Mathf.Min(width / size.x, height / size.y);
        float scale = fit >= 1f ? Mathf.Min(3f, Mathf.Floor(fit)) : fit;   // whole art-pixel steps when it fits
        size = new Vector2(Mathf.Round(size.x * scale), Mathf.Round(size.y * scale));
        PixelUI.Place(image.rectTransform, x + Mathf.Round((width - size.x) / 2),
            y + Mathf.Round((height - size.y) / 2), size.x, size.y);
    }

    public static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i).gameObject;
            child.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(child); else UnityEngine.Object.DestroyImmediate(child);
        }
    }
}
