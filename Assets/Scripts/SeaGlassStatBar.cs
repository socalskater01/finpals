using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// A reusable read-only 0-10 presentation, with a full-row tap target.
public sealed class SeaGlassStatBar : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Button Button { get; private set; }
    public TMP_Text ValueLabel { get; private set; }
    public Image Fill { get; private set; }
    TMP_Text label;
    Image track, marker;
    Color accent;
    FinpalsUITheme palette;
    bool hovering, pressing;
    float target, displayed, fillWidth, labelWidth;
    float fillHeight = 6;
    int lastTenth = -1;
    float BorderThickness => (palette != null ? palette : FinpalsUITheme.Current).StatBarBorderThickness;
    public static SeaGlassStatBar Create(Transform parent, string name, string title, Color accent, Color background, System.Action tapped, float labelWidth = 66, FinpalsUITheme palette = null)
    {
        var theme = palette != null ? palette : FinpalsUITheme.Current;
        var button = FishDetailsTypography.Button(name, parent, 0, 0, 202, 26, "", tapped, hitPadding: 0);
        PixelUI.SetBoxColors(button.GetComponent<Image>(), Color.clear, Color.clear);
        var bar = button.gameObject.AddComponent<SeaGlassStatBar>(); bar.Button = button; bar.palette = theme;
        button.GetComponent<SeaGlassPanel>().SetTheme(theme); bar.labelWidth = labelWidth;
        button.GetComponent<SeaGlassPanel>().SetBorderRole(FinpalsUITheme.BorderRole.InnerPanel);
        bar.accent = accent;
        bar.label = FishDetailsTypography.Label("StatLabel", button.transform, 2, 9, labelWidth, 9, title, theme.TextPrimary);
        bar.track = SeaGlassUI.Fill("Bar", button.transform, 66, 8, 80, 10, background, 3);
        bar.Fill = SeaGlassUI.Fill("Fill", button.transform, 67, 9, 0, 8, accent, 2);
        ((SeaGlassGraphic)bar.Fill).SetGradient(Color.Lerp(accent, Color.white, .12f), accent * new Color(.88f, .88f, .88f, 1));
        bar.marker = SeaGlassUI.Fill("Accent", button.transform, 2, 10, 2, 6, accent, 1);
        bar.marker.gameObject.SetActive(!string.IsNullOrEmpty(title));
        bar.label.gameObject.SetActive(!string.IsNullOrEmpty(title));
        bar.ValueLabel = FishDetailsTypography.Label("Value", button.transform, 152, 9, 46, 9, "", theme.TextPrimary, PixelUI.FONT, TextAnchor.UpperRight);
        return bar;
    }
    public void Place(float x, float y, float width)
    {
        var rt = (RectTransform)transform;
        PixelUI.Place(rt, x, y, width, 26); rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition += new Vector2(width / 2, -13);
        fillWidth = Mathf.Max(0, width - labelWidth - 50);
        PixelUI.Place(label.rectTransform, 9, 9, labelWidth - 9, 9);
        PixelUI.Place(track.rectTransform, labelWidth, 8, fillWidth + 2, 10);
        float border = BorderThickness;
        fillWidth = Mathf.Max(0, fillWidth + 2 - border * 2);
        fillHeight = Mathf.Max(0, 10 - border * 2);
        PixelUI.Place(Fill.rectTransform, labelWidth + border, 8 + border, fillWidth * displayed, fillHeight);
        PixelUI.Place(ValueLabel.rectTransform, width - 44, 9, 42, 9);
        Paint();
    }
    // Opt-in Fish Details presentation; existing compact callers retain Place().
    public void PlaceReadable(float x, float y, float width, float unit = 1)
    {
        // One unit of separation between the Details layout's 30-unit row centers.
        const float height = 29, caption = 136, valueWidth = 90;
        var rt = (RectTransform)transform;
        FishDetailsTypography.Place(rt, x, y, width, height, unit);
        rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition += new Vector2(width / 2, -height / 2) * unit;
        label.fontSize = ValueLabel.fontSize = 22 * unit;
        label.fontStyle = ValueLabel.fontStyle = FontStyles.Bold;
        FishDetailsTypography.Place(label.rectTransform, 9, 3.5f, caption - 14, 22, unit);
        FishDetailsTypography.Place(ValueLabel.rectTransform, width - valueWidth, 3.5f, valueWidth - 4, 22, unit);
        float outerWidth = Mathf.Max(0, width - caption - valueWidth - 6);
        FishDetailsTypography.Place(track.rectTransform, caption, 7, outerWidth, 14, unit);
        float border = BorderThickness;
        fillWidth = Mathf.Max(0, outerWidth - border * 2); fillHeight = Mathf.Max(0, 14 - border * 2);
        FishDetailsTypography.Place(Fill.rectTransform, caption + border, 7 + border, fillWidth * displayed, fillHeight, unit);
        FishDetailsTypography.Place(marker.rectTransform, 2, 10, 3, 8, unit);
        fillWidth *= unit; fillHeight *= unit;
        Paint();
    }
    public void Present(float value, bool snap = false)
    {
        int tenth = FishDetailsPresentation.Tenth(value);
        if (lastTenth != tenth) { lastTenth = tenth; ValueLabel.text = FishDetailsPresentation.Number(value); }
        target = Mathf.Clamp01(value / 10);
        if (snap) { displayed = target; Paint(); }
    }
    void Update()
    {
        if (displayed == target) return;
        displayed = Mathf.MoveTowards(displayed, target, Time.unscaledDeltaTime * 8); Paint();
    }
    void Paint()
    {
        float width = fillWidth * displayed;
        Fill.rectTransform.sizeDelta = new Vector2(width, fillHeight);
    }
    void PaintInteraction()
    {
        var t = palette != null ? palette : FinpalsUITheme.Current;
        PixelUI.SetBoxColors(GetComponent<Image>(), hovering || pressing ? Color.Lerp(t.BackgroundDeep, accent, pressing ? .14f : .07f) : Color.clear,
            hovering || pressing ? FinpalsUITheme.Alpha(accent, pressing ? .8f : .35f) : Color.clear);
    }
    public void OnPointerEnter(PointerEventData data) { hovering = true; PaintInteraction(); }
    public void OnPointerExit(PointerEventData data) { hovering = pressing = false; PaintInteraction(); }
    public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) { pressing = true; PaintInteraction(); } }
    public void OnPointerUp(PointerEventData data) { pressing = false; PaintInteraction(); }
    void OnDisable() { hovering = pressing = false; if (Button != null) PaintInteraction(); }
}
