using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Opt-in presentation details. No animation, global state, subscriptions or game data.
// Screens choose their own emphasis instead of applying decoration to every panel.
public sealed class SeaGlassCharacter : MonoBehaviour
{
    readonly List<GameObject> layers = new List<GameObject>();
    public static SeaGlassCharacter Frame(Image panel, Color accent, float radius, bool strong = false, FinpalsUITheme palette = null, bool edgeGlow = true)
    {
        var detail = panel.gameObject.AddComponent<SeaGlassCharacter>();
        panel.GetComponent<SeaGlassPanel>().SetRadius(radius);
        var theme = palette != null ? palette : FinpalsUITheme.Current;
        panel.GetComponent<SeaGlassPanel>().SetTheme(theme);
        for (int i = 0; i < (strong ? 3 : 2); i++)
        {
            var shadow = StretchFill("SoftDepth", panel.transform, FinpalsUITheme.Alpha(theme.BackgroundDeep, .15f + i * .12f), radius + 2 - i);
            float spread = strong ? 3 - i : 1;
            shadow.rectTransform.offsetMin = new Vector2(-spread, -spread - 3);
            shadow.rectTransform.offsetMax = new Vector2(spread, spread - 3);
            shadow.transform.SetAsFirstSibling(); detail.layers.Add(shadow.gameObject);
        }
        // A restrained whole-shape glow, never a decorative top stripe.
        if (edgeGlow)
        {
            var glow = StretchFill("EdgeGlow", panel.transform, FinpalsUITheme.Alpha(accent, .08f), radius + 1);
            glow.rectTransform.offsetMin = -Vector2.one; glow.rectTransform.offsetMax = Vector2.one;
            glow.transform.SetAsFirstSibling(); detail.layers.Add(glow.gameObject);
        }
        if (strong)
        {
            var corner = PixelUI.Rect("CornerMark", panel.transform, 0, 0, 9, 9);
            corner.anchorMin = corner.anchorMax = new Vector2(1, 0); corner.pivot = Vector2.one;
            corner.anchoredPosition = new Vector2(-8, 17);
            Sparkle(corner, 0, 0, FinpalsUITheme.Alpha(accent, .5f)); detail.layers.Add(corner.gameObject);
        }
        return detail;
    }
    public void Show(bool visible) { foreach (var layer in layers) layer.SetActive(visible); }
    public static SeaGlassGraphic StretchFill(string name, Transform parent, Color color, float radius)
    {
        var rect = TankMenuStyle.Stretch(name, parent);
        var graphic = rect.gameObject.AddComponent<SeaGlassGraphic>();
        graphic.Radius = radius; graphic.color = color; graphic.raycastTarget = false; return graphic;
    }
    public static void Sparkle(Transform parent, float x, float y, Color color)
    {
        PixelUI.Fill("Sparkle", parent, x + 3, y, 1, 7, color);
        PixelUI.Fill("Sparkle", parent, x, y + 3, 7, 1, color);
        PixelUI.Fill("Sparkle", parent, x + 2, y + 2, 3, 3, color);
    }
    public static void Bubble(Transform parent, float x, float y, float diameter, FinpalsUITheme palette = null)
    {
        var t = palette != null ? palette : FinpalsUITheme.Current;
        SeaGlassUI.Fill("BubbleRim", parent, x, y, diameter, diameter, FinpalsUITheme.Alpha(t.Seafoam, .5f), diameter / 2);
        SeaGlassUI.Fill("BubbleInset", parent, x + 1, y + 1, diameter - 2, diameter - 2, t.BackgroundDeep, diameter / 2);
        PixelUI.Fill("BubbleLight", parent, x + 1, y + 1, 1, 1, t.Aqua);
    }
    public static void Plant(Transform parent, float x, float y, FinpalsUITheme palette = null)
    {
        var color = FinpalsUITheme.Alpha((palette != null ? palette : FinpalsUITheme.Current).Turquoise, .22f);
        SeaGlassUI.Fill("Stem", parent, x + 5, y, 1, 19, color, .5f);
        for (int i = 0; i < 3; i++)
        {
            var leaf = SeaGlassUI.Fill("Leaf", parent, x + (i % 2 == 0 ? 0 : 5), y + i * 5, 6, 3, color, 2);
            leaf.rectTransform.localRotation = Quaternion.Euler(0, 0, i % 2 == 0 ? -30 : 30);
        }
    }
    public static Color StatAccent(FishDetailStat stat, FinpalsUITheme palette = null)
    {
        var t = palette != null ? palette : FinpalsUITheme.Current;
        switch (stat)
        {
            case FishDetailStat.Hunger: return t.WarmAccent;
            case FishDetailStat.Energy: return t.Aqua;
            case FishDetailStat.Stress: return t.Positive;
            case FishDetailStat.Curiosity: return t.CuriosityAccent;
            case FishDetailStat.Boldness: return t.Gold;
            case FishDetailStat.Social: return t.Turquoise;
            default: return t.BondAccent;
        }
    }
}
