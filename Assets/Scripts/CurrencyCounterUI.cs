using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// FINPALS header currency counter: a big outlined shell/pearl sitting over the left end of a bar
// drawn like the Expeditions slot-price button, cream number with a black
// outline. Pearls are the special currency, so theirs glows and sparkles. No wallet writes, listeners
// or idle effects.
public sealed class CurrencyCounterUI : MonoBehaviour
{
    public const float Width = 78, Height = 24;
    const float BarX = 11, BarY = 3, BarH = 18, IconCX = 12, IconCY = 12;
    static readonly Color Ink = new Color32(3, 7, 27, 255);
    public Text Amount { get; private set; }
    public Image Icon { get; private set; }
    int lastAmount = int.MinValue;
    static Font numberFont;

    public static CurrencyCounterUI Create(Transform parent, bool pearl)
    {
        var theme = FinpalsUITheme.Current;
        var root = PixelUI.Rect(pearl ? "PearlCounter" : "ShellCounter", parent, 0, 0, Width, Height);
        var counter = root.gameObject.AddComponent<CurrencyCounterUI>();

        // the bar is the Expeditions slot-price button (same SeaGlass card box, bevel and stepped
        // corners): lilac rim for pearls, a sea-blue rim for shells. Display only, not tappable.
        Color rim = pearl ? PixelUI.LINE : (Color)new Color32(112, 192, 250, 255);
        PixelUI.Box("Bar", root, BarX, BarY, Width - BarX, BarH, PixelUI.BG_BTN, rim);

        counter.Icon = BigIcon(root, pearl, IconCX, IconCY);
        counter.Amount = PixelUI.Label(pearl ? "Pearls" : "Shells", root, 25, BarY + 1, Width - 30, BarH - 2,
            "", theme.TextPrimary, 11, TextAnchor.MiddleRight);
        StyleNumber(counter.Amount, 11);

        foreach (var graphic in root.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        return counter;
    }

    // The big outlined shell/pearl (pearl: glow + two sparkles), centred on (cx, cy). Shared with the
    // pearl price buttons (Expeditions) so every currency display looks the same.
    public static Image BigIcon(Transform parent, bool pearl, float cx, float cy, float scale = 1)
    {
        var theme = FinpalsUITheme.Current;
        if (pearl)
        {
            // soft glow behind the pearl: three stacked pixel-round layers
            Color glow = Color.Lerp(theme.Lilac, Color.white, .3f);
            Halo("PearlGlowOuter", parent, cx, cy, 30 * scale, FinpalsUITheme.Alpha(glow, .16f));
            Halo("PearlGlowMiddle", parent, cx, cy, 24 * scale, FinpalsUITheme.Alpha(glow, .26f));
            Halo("PearlGlowCore", parent, cx, cy, 18 * scale, FinpalsUITheme.Alpha(glow, .42f));
        }
        // pre-outlined in black; 2 screen px per art texel keeps it crisp
        var sprite = PixelUI.UISprite(pearl ? "pearl_hud" : "shell_hud");
        if (sprite == null) sprite = PixelUI.UISprite(pearl ? "pearl" : "shell");
        var icon = PixelUI.Icon(pearl ? "PearlIcon" : "ShellIcon", parent, 0, 0, sprite, Color.white);
        var size = icon.GetComponent<CurrencyIconSize>();
        if (size != null) size.enabled = false;
        float k = .5f * scale;               // scale .75 = 3 px per painted pearl pixel: still crisp
        float w = sprite.rect.width * k, h = sprite.rect.height * k;
        PixelUI.Place(icon.rectTransform, cx - w / 2, cy - h / 2, w, h);
        icon.raycastTarget = false;
        if (pearl)
        {
            Sparkle(parent, cx + Mathf.Round(11 * scale), cy - Mathf.Round(9 * scale));
            Sparkle(parent, cx - Mathf.Round(11 * scale), cy + Mathf.Round(8 * scale));
        }
        return icon;
    }

    // up to 99,999 in full; then 123K / 1.2M so it stays clear of the big icon
    public static string Short(long v)
    {
        var c = CultureInfo.InvariantCulture;
        if (v < 100000) return v.ToString("N0", c);
        if (v < 1000000) return (v / 1000).ToString(c) + "K";
        if (v < 10000000) return (Mathf.Floor(v / 100000f) / 10f).ToString("0.#", c) + "M";
        return (v / 1000000).ToString(c) + "M";
    }

    // cream Nunito Bold with a black pixel outline
    public static void StyleNumber(Text t, int size)
    {
        FinpalsTypography.Apply(t, FinpalsTypography.Role.FishName, size);
        if (numberFont == null) numberFont = Resources.Load<Font>("Fonts/Details/Nunito-Bold");
        if (numberFont != null) { t.font = numberFont; t.fontStyle = FontStyle.Normal; }
        t.color = FinpalsUITheme.Current.TextPrimary;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 7;
        t.resizeTextMaxSize = size;
        t.supportRichText = false;
        t.raycastTarget = false;
        var line = t.gameObject.AddComponent<Outline>();
        line.effectColor = Ink; line.effectDistance = new Vector2(1, -1);
    }

    static void Halo(string name, Transform parent, float cx, float cy, float d, Color c) =>
        SeaGlassUI.Fill(name, parent, cx - d / 2, cy - d / 2, d, d, c, d / 2).raycastTarget = false;

    static void Sparkle(Transform parent, float x, float y)
    {
        var c = new Color(1, 1, 1, .92f);
        PixelUI.Fill("Sparkle", parent, x - 1, y, 3, 1, c).raycastTarget = false;
        PixelUI.Fill("Sparkle", parent, x, y - 1, 1, 3, c).raycastTarget = false;
    }

    public void SetAmount(int value)
    {
        if (lastAmount == value) return;
        lastAmount = value;
        Amount.text = Short(value);
    }

    public void Place(float x, float y) => PixelUI.Place((RectTransform)transform, x, y, Width, Height);
}
