using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// Locked FINPALS header presentation. No wallet writes, listeners or idle effects.
public sealed class CurrencyCounterUI : MonoBehaviour
{
    public const float Width = 78, Height = 24;
    public Text Amount { get; private set; }
    public Image Icon { get; private set; }
    int lastAmount = int.MinValue;

    public static CurrencyCounterUI Create(Transform parent, bool pearl)
    {
        var theme = FinpalsUITheme.Current;
        var box = PixelUI.Box(pearl ? "PearlCounter" : "ShellCounter", parent, 0, 0, Width, Height,
            theme.BackgroundInset, Color.Lerp(theme.BackgroundInset, pearl ? theme.Lilac : theme.Aqua, .48f), FinpalsUITheme.BorderRole.InnerPanel);
        var counter = box.gameObject.AddComponent<CurrencyCounterUI>();
        var panel = box.GetComponent<SeaGlassPanel>();
        panel.SetRadius(6);
        panel.SetButtonDepth(FinpalsUITheme.Alpha(theme.Shadow, .3f), false);
        if (pearl)
        {
            // Three faint concentric UI layers, confined to the icon. Shared UI material.
            SeaGlassUI.Fill("PearlHaloOuter", box.transform, 3, 2, 20, 20, FinpalsUITheme.Alpha(theme.Lilac, .035f), 10);
            SeaGlassUI.Fill("PearlHaloMiddle", box.transform, 5, 4, 16, 16, FinpalsUITheme.Alpha(theme.Seafoam, .055f), 8);
            SeaGlassUI.Fill("PearlHaloCore", box.transform, 7, 6, 12, 12, FinpalsUITheme.Alpha(theme.TextPrimary, .065f), 6);
        }
        counter.Icon = PixelUI.Icon(pearl ? "PearlIcon" : "ShellIcon", box.transform, 6, 6,
            PixelUI.UISprite(pearl ? "pearl" : "shell"), Color.white);
        // Header owns its explicit visual size; inline prices retain the shared 15% boost.
        counter.Icon.GetComponent<CurrencyIconSize>().enabled = false;
        float width = pearl ? 14.5f : 14;
        float height = width * counter.Icon.sprite.rect.height / counter.Icon.sprite.rect.width;
        PixelUI.Place(counter.Icon.rectTransform, 13 - width / 2, (Height - height) / 2, width, height);
        counter.Amount = PixelUI.Label(pearl ? "Pearls" : "Shells", box.transform, 25, 5, 47, 14,
            "", theme.TextPrimary, 11, TextAnchor.MiddleRight);
        FinpalsTypography.Apply(counter.Amount, FinpalsTypography.Role.FishName, 11);
        counter.Amount.resizeTextForBestFit = true;
        counter.Amount.resizeTextMinSize = 8;
        counter.Amount.resizeTextMaxSize = 11;
        counter.Amount.supportRichText = false;
        foreach (var graphic in box.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        return counter;
    }

    public void SetAmount(int value)
    {
        if (lastAmount == value) return;
        lastAmount = value;
        Amount.text = value.ToString("N0", CultureInfo.InvariantCulture);
    }

    public void Place(float x, float y) => PixelUI.Place((RectTransform)transform, x, y, Width, Height);
}
