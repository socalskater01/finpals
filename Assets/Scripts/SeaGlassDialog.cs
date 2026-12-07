using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Informational presentation, without persistence or gameplay callbacks.
public sealed class SeaGlassDialog : MonoBehaviour
{
    public bool IsOpen => gameObject.activeSelf;
    public TMP_Text Summary { get; private set; }
    public TMP_Text Body { get; private set; }
    public static SeaGlassDialog Create(Transform parent, string name, string title, FinpalsUITheme palette = null)
    {
        var theme = palette != null ? palette : FinpalsUITheme.Current;
        var root = TankMenuStyle.Stretch(name, parent);
        var dialog = root.gameObject.AddComponent<SeaGlassDialog>();
        root.gameObject.AddComponent<Image>().color = theme.Scrim;
        var outside = root.gameObject.AddComponent<Button>(); outside.transition = Selectable.Transition.None; outside.onClick.AddListener(dialog.Close);
        var box = PixelUI.Box("Panel", root, 0, 0, 340, 338, theme.BackgroundPanel, theme.BorderBright);
        PixelUI.SetBoxColors(box, Color.Lerp(theme.BackgroundDeep, theme.Lilac, .08f), theme.Lilac);
        SeaGlassCharacter.Frame(box, theme.Aqua, 10, true, theme, false);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = box.rectTransform.pivot = new Vector2(.5f, .5f);
        box.rectTransform.anchoredPosition = Vector2.zero;
        box.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        var heading = FishDetailsTypography.Label("Title", box.transform, 18, 16, 304, 38, title, theme.TextPrimary, 32, TextAnchor.UpperCenter);
        heading.fontSize = 32;
        FishDetailsTypography.Place(heading.rectTransform, 18, 16, 304, 38);
        SeaGlassUI.Fill("PearlGlow", box.transform, 42, 25, 15, 15, FinpalsUITheme.Alpha(theme.Lilac, .035f), 7.5f);
        PixelUI.Icon("Pearl", box.transform, 45, 28, PixelUI.UISprite("pearl"), Color.white);
        SeaGlassCharacter.Sparkle(box.transform, 291, 27, theme.Lilac);
        SeaGlassUI.Fill("StoryInset", box.transform, 12, 58, 316, 226, Color.Lerp(theme.BackgroundDeep, theme.Lilac, .07f), 6);
        dialog.Summary = FishDetailsTypography.Label("Summary", box.transform, 18, 62, 304, 54, "", theme.TextPrimary, 24, TextAnchor.UpperCenter);
        FishDetailsTypography.SupportBold(dialog.Summary, 24);
        dialog.Summary.richText = false; dialog.Summary.textWrappingMode = TextWrappingModes.Normal;
        dialog.Summary.alignment = TextAlignmentOptions.Center;
        dialog.Body = FishDetailsTypography.Label("MemoryBody", box.transform, 22, 124, 296, 156,
            "Your fish remember important experiences.\n\nDetailed memory stories are coming in a future update.", theme.TextPrimary, 22, TextAnchor.UpperCenter);
        FishDetailsTypography.SupportBold(dialog.Body, 22);
        dialog.Body.richText = false; dialog.Body.textWrappingMode = TextWrappingModes.Normal;
        dialog.Body.alignment = TextAlignmentOptions.Top; dialog.Body.lineSpacing = 3;
        var close = FishDetailsTypography.Button("CloseMemories", box.transform, 106, 292, 128, 34, "CLOSE", dialog.Close);
        var closeText = close.transform.Find("label").GetComponent<TMP_Text>();
        closeText.fontSize = 22; closeText.alignment = TextAlignmentOptions.Midline;
        FishDetailsTypography.Place(closeText.rectTransform, 4, 0, 120, 34);
        close.GetComponent<SeaGlassPanel>().SetTheme(theme);
        close.transform.Find("label").GetComponent<TMP_Text>().color = theme.TextPrimary;
        PixelUI.SetBoxColors(close.GetComponent<Image>(), theme.ButtonSecondary, theme.Seafoam);
        dialog.Close(); return dialog;
    }
    public void Open() { gameObject.SetActive(true); transform.SetAsLastSibling(); }
    public void Close() { gameObject.SetActive(false); }
}
