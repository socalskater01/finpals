using UnityEngine;
using UnityEngine.UI;

// Keeps the existing Image/"bg" contract, so all menu callbacks and targetGraphics survive.
[ExecuteAlways]
public sealed class SeaGlassPanel : MonoBehaviour
{
    public SeaGlassGraphic Background { get; private set; }
    public SeaGlassGraphic Border { get; private set; }
    SeaGlassGraphic shadow, ink;
    public static readonly Color Ink = new Color32(28, 12, 36, 255);
    float radius;
    FinpalsUITheme palette;
    public FinpalsUITheme.BorderRole BorderRole { get; private set; }
    public float LayoutUnit { get; private set; } = 1;
    public float BorderThickness => (palette != null ? palette : FinpalsUITheme.Current).BorderWidth(BorderRole) * LayoutUnit;
    public void SetLayoutUnit(float unit) { LayoutUnit = unit; SetRadius(radius); }
    public void SetBorderRole(FinpalsUITheme.BorderRole role)
    {
        BorderRole = role;
        ApplyBorder();
    }
    void ApplyBorder()
    {
        if (Background == null) return;
        var rect = ((RectTransform)transform).rect;
        // Keep a positive interior on tiny controls and during responsive reflow.
        float thickness = Mathf.Min(BorderThickness, Mathf.Max(0, (Mathf.Min(rect.width, rect.height) - 1) * .5f));
        Background.rectTransform.offsetMin = Vector2.one * thickness;
        Background.rectTransform.offsetMax = Vector2.one * -thickness;
        Background.Radius = Mathf.Max(0, radius * LayoutUnit - thickness);
    }
    void OnRectTransformDimensionsChange() { ApplyBorder(); }
    public void SetTheme(FinpalsUITheme theme)
    {
        palette = theme;
        ApplyBorder();
        if (shadow != null) shadow.color = gameObject.name == "Panel" ? FinpalsUITheme.Alpha(theme.Shadow, .6f) : theme.Shadow;
        SetColors(Background.color, Border.color);
    }
    public void Build(Color fill, Color line, float cornerRadius, bool depth, FinpalsUITheme.BorderRole role = FinpalsUITheme.BorderRole.Card)
    {
        var theme = palette != null ? palette : FinpalsUITheme.Current;
        radius = cornerRadius;
        BorderRole = role;
        if (depth)
        {
            bool window = gameObject.name == "Panel";
            shadow = Layer("Depth", 0, 0); shadow.rectTransform.anchoredPosition = new Vector2(0, window ? -3f : -2);
            shadow.color = window ? FinpalsUITheme.Alpha(theme.Shadow, .6f) : theme.Shadow;
        }
        ink = Layer("Ink", -1, -1);                         // painter rule: a 1px INK outline around every panel
        ink.color = Ink;
        Border = Layer("Rim", 0, 0);
        Background = Layer("bg", BorderThickness, BorderThickness);
        SetRadius(radius); SetColors(fill, line);
    }
    SeaGlassGraphic Layer(string name, float x, float y)
    {
        var rt = TankMenuStyle.Stretch(name, transform);
        rt.offsetMin = new Vector2(x, y); rt.offsetMax = new Vector2(-x, -y);
        var graphic = rt.gameObject.AddComponent<SeaGlassGraphic>(); graphic.raycastTarget = false;
        return graphic;
    }
    public void SetRadius(float value)
    {
        radius = value;
        if (Border != null) Border.Radius = value * LayoutUnit;
        ApplyBorder();
        if (shadow != null) shadow.Radius = value * LayoutUnit;
        if (ink != null) ink.Radius = value * LayoutUnit + 1;
    }
    public void SetColors(Color fill, Color line)
    {
        if (Background.color != fill) Background.color = fill;
        if (Border.color != line) Border.color = line;
        var theme = palette != null ? palette : FinpalsUITheme.Current;
        Background.SetGradient(fill == theme.BackgroundPanel ? theme.BackgroundPanelLight : fill * new Color(1.06f, 1.06f, 1.06f, 1),
            fill * new Color(.90f, .90f, .90f, 1));
        Border.SetGradient(line, line * new Color(.72f, .72f, .72f, 1));
        if (shadow != null) shadow.gameObject.SetActive(fill.a > .1f);
        if (ink != null) { ink.gameObject.SetActive(fill.a > .1f || line.a > .1f); var c = Ink; c.a = Mathf.Max(fill.a, line.a); ink.color = c; }
    }
    public void SetButtonDepth(Color color, bool pressed)
    {
        if (shadow == null) { shadow = Layer("Depth", 0, 0); shadow.transform.SetAsFirstSibling(); shadow.Radius = radius; }
        shadow.color = color;
        shadow.rectTransform.anchoredPosition = new Vector2(0, Mathf.Round((pressed ? -1f : -2f) * LayoutUnit));
    }
}
