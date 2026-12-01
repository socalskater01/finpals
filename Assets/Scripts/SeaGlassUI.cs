using UnityEngine;
using UnityEngine.UI;

public static class SeaGlassUI
{
    public static Image Fill(string name, Transform parent, float x, float y, float w, float h, Color color, float radius = 3, bool raycast = false)
    {
        var rt = PixelUI.Rect(name, parent, x, y, w, h);
        var graphic = rt.gameObject.AddComponent<SeaGlassGraphic>();
        graphic.color = color; graphic.Radius = radius; graphic.raycastTarget = raycast;
        return graphic;
    }
    public static void ButtonStates(Button button)
    {
        var theme = FinpalsUITheme.Current;
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = Color.white;
        colors.highlightedColor = theme.HoverTint; colors.pressedColor = theme.PressTint;
        colors.disabledColor = theme.DisabledTint; colors.colorMultiplier = 1; colors.fadeDuration = .08f;
        button.colors = colors;
        button.GetComponent<SeaGlassPanel>()?.SetRadius(theme.ButtonRadius);
        button.GetComponent<SeaGlassPanel>()?.SetBorderRole(FinpalsUITheme.BorderRole.Button);
        if (button.GetComponent<MenuButtonFeedback>() == null) button.gameObject.AddComponent<MenuButtonFeedback>();
    }
    public static void Tab(Image box, Text text, bool selected)
    {
        var theme = FinpalsUITheme.Current;
        PixelUI.SetBoxColors(box, selected ? theme.BackgroundSelected : theme.ButtonSecondary, selected ? theme.BorderBright : theme.BorderMuted);
        box.GetComponent<SeaGlassPanel>()?.SetBorderRole(FinpalsUITheme.BorderRole.Tab);
        text.color = theme.TextPrimary;
    }
    public static void Heart(Transform parent, float x, float y, Color color)
    {
        string[] pixels = { ".##.##.", "#######", "#######", ".#####.", "..###..", "...#..." };
        for (int r = 0; r < pixels.Length; r++) for (int c = 0; c < pixels[r].Length; c++)
            if (pixels[r][c] == '#') PixelUI.Fill("Heart", parent, x + c, y + r, 1, 1, color);
    }
}
