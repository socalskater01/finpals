using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One card per host; its parent is already inside the menu's safe-area fit.
public sealed class SeaGlassTooltip : MonoBehaviour
{
    public bool IsOpen => gameObject.activeSelf;
    public TMP_Text Title { get; private set; }
    public TMP_Text Value { get; private set; }
    public TMP_Text Personal { get; private set; }
    public TMP_Text Body { get; private set; }
    RectTransform card;
    FinpalsUITheme palette;
    public static SeaGlassTooltip Create(Transform parent, FinpalsUITheme palette = null)
    {
        var theme = palette != null ? palette : FinpalsUITheme.Current;
        var root = TankMenuStyle.Stretch("StatInfoLayer", parent);
        root.gameObject.AddComponent<Image>().color = Color.clear;
        var tip = root.gameObject.AddComponent<SeaGlassTooltip>(); tip.palette = theme;
        var dismiss = root.gameObject.AddComponent<Button>(); dismiss.transition = Selectable.Transition.None; dismiss.onClick.AddListener(tip.Close);
        var box = PixelUI.Box("StatExplanation", root, 0, 0, 228, 144, theme.BackgroundPanel, theme.BorderBright);
        box.GetComponent<SeaGlassPanel>().SetRadius(theme.TooltipRadius);
        SeaGlassCharacter.Frame(box, theme.Seafoam, theme.TooltipRadius, true, theme);
        box.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        tip.card = box.rectTransform;
        tip.Title = FishDetailsTypography.Label("Title", tip.card, 12, 12, 132, 9, "", theme.TextPrimary);
        tip.Value = FishDetailsTypography.Label("Value", tip.card, 152, 12, 64, 9, "", theme.Mint, PixelUI.FONT, TextAnchor.UpperRight);
        tip.Personal = FishDetailsTypography.Label("Personal", tip.card, 12, 32, 204, 32, "", theme.Gold);
        FishDetailsTypography.SupportBold(tip.Personal, 11);
        tip.Personal.richText = false; tip.Personal.textWrappingMode = TextWrappingModes.Normal; tip.Personal.lineSpacing = 0;
        tip.Body = FishDetailsTypography.Label("Explanation", tip.card, 12, 64, 204, 62, "", theme.TextPrimary);
        FishDetailsTypography.SupportBold(tip.Body, 11);
        tip.Body.textWrappingMode = TextWrappingModes.Normal; tip.Body.lineSpacing = 0;
        FishDetailsTypography.Label("DismissHint", tip.card, 12, 130, 204, 9, "TAP OUTSIDE TO CLOSE", theme.TextMuted);
        tip.Close(); return tip;
    }
    public void Open(string title, string body, RectTransform anchor, bool placeLeft)
    {
        gameObject.SetActive(true); transform.SetAsLastSibling();
        Title.text = title; Body.text = body;
        var host = (RectTransform)transform; var local = host.InverseTransformPoint(anchor.position);
        float unit = GetComponentInParent<FishDetailsUI>().LayoutUnit;
        float y = host.rect.yMax - local.y - 13 * unit;
        float width = Mathf.Min(228 * unit, host.rect.width);
        PixelUI.Place(card, placeLeft ? 0 : host.rect.width - width, Mathf.Clamp(y, 0, Mathf.Max(0, host.rect.height - 144 * unit)), width, 144 * unit);
    }
    public void Present(string value, string personal) { if (Value.text != value) Value.text = value; if (Personal.text != personal) Personal.text = personal; }
    public void SetAccent(Color accent)
    {
        Value.color = accent;
        PixelUI.SetBoxColors(card.GetComponent<Image>(), palette.BackgroundDeep, accent);
    }
    public void Close() { gameObject.SetActive(false); }
}
