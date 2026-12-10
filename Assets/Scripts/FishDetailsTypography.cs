using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Opt-in SDF text and design-unit sizing for Fish Details only.
public static class FishDetailsTypography
{
    public static void SupportBold(TMP_Text text, float size)
    {
        text.font = Resources.Load<TMP_FontAsset>("Fonts/Details/FinpalsDetailsBold SDF");
        text.fontStyle &= FontStyles.UpperCase; // Actual 700-weight outlines; no synthetic emboldening (all caps stays on)
        text.fontSize = size;
    }
    public static void Apply(TMP_Text text, FinpalsTypography.Role role)
    {
        FinpalsTypography.Apply(text, role);
        text.font = Resources.Load<TMP_FontAsset>(FinpalsTypography.IsDisplay(role)
            ? "Fonts/Details/FinpalsDetailsDisplay SDF" : "Fonts/Details/FinpalsDetailsBody SDF");
    }
    public static TextMeshProUGUI Label(string name, Transform parent, float x, float y,
        float width, float height, string copy, Color color, int size = PixelUI.FONT,
        TextAnchor anchor = TextAnchor.UpperLeft)
    {
        var role = FinpalsTypography.LabelRole(name, size);
        var text = PixelUI.Rect(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        Apply(text, role);
        text.fontSize = role == FinpalsTypography.Role.ButtonText || role == FinpalsTypography.Role.DisplayMedium
            ? FinpalsTypography.Size(role) : size;
        text.text = copy; text.color = color; text.raycastTarget = false;
        if (name != "FishName") text.fontStyle |= FontStyles.UpperCase;      // all caps like the rest of the game (names keep theirs)
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.alignment = anchor == TextAnchor.UpperRight ? TextAlignmentOptions.MidlineRight
            : anchor == TextAnchor.UpperCenter ? TextAlignmentOptions.Midline : TextAlignmentOptions.MidlineLeft;
        Place(text.rectTransform, x, y, width, height);
        return text;
    }

    public static TMP_Text ButtonLabel(Button button)
    {
        var old = button.transform.Find("label").GetComponent<Text>();
        var rect = old.rectTransform;
        var text = Label("TMPLabel", button.transform, 0, 0, rect.rect.width, rect.rect.height,
            old.text, old.color, old.fontSize, old.alignment);
        text.font = Resources.Load<TMP_FontAsset>("Fonts/Details/FinpalsDetailsDisplay SDF");
        text.fontSize = old.fontSize;
        text.rectTransform.anchorMin = rect.anchorMin; text.rectTransform.anchorMax = rect.anchorMax;
        text.rectTransform.pivot = rect.pivot; text.rectTransform.anchoredPosition = rect.anchoredPosition;
        text.rectTransform.sizeDelta = rect.sizeDelta;
        Object.DestroyImmediate(old.gameObject);
        text.name = "label";
        return text;
    }

    public static Button Button(string name, Transform parent, float x, float y, float w, float h,
        string copy, System.Action action, float hitPadding = 2)
    {
        var button = TankMenuStyle.Button(name, parent, x, y, w, h, copy, action, hitPadding: hitPadding);
        ButtonLabel(button);
        return button;
    }

    public static void Place(RectTransform rect, float x, float y, float w, float h, float unit = 1)
    {
        // Keep the approved line boxes and align the SDF glyph body in their center.
        var text = rect.GetComponent<TMP_Text>();
        if (text != null)
        {
            float line = Mathf.Max(h * unit, text.fontSize * 1.4f);
            y -= (line / unit - h) * .5f; h = line / unit;
        }
        PixelUI.Place(rect, x * unit, y * unit, w * unit, h * unit);
        rect.localScale = Vector3.one;
    }

    // Bake changed design-unit dimensions into rectangles, never Transform scale.
    // Used only on Details-owned geometry; dynamic rows are laid out afterwards.
    public static void ResizeGeometry(Transform root, float ratio, bool includeRoot = true)
    {
        if (Mathf.Approximately(ratio, 1)) return;
        foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            if (!includeRoot && rect == root) continue;
            rect.anchoredPosition *= ratio; rect.sizeDelta *= ratio;
        }
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true)) text.fontSize *= ratio;
        foreach (var graphic in root.GetComponentsInChildren<SeaGlassGraphic>(true)) graphic.Radius *= ratio;
        foreach (var panel in root.GetComponentsInChildren<SeaGlassPanel>(true)) panel.SetLayoutUnit(panel.LayoutUnit * ratio);
    }
}
