using UnityEngine;
using UnityEngine.UI;

// Give the player shells / pearls with the little "+N" popup where it happened (works in any
// scene — the tank, the title screen). Used by the golden fish and gift chests.
public static class Rewards
{
    static Canvas canvas;

    public static void Shells(int n, Vector2 world) { if (n <= 0) return; Wallet.AddShells(n); Popup(world, "shell", n); }
    public static void Pearls(int n, Vector2 world) { if (n <= 0) return; Wallet.AddPearls(n); Popup(world, "pearl", n); }

    public static void Popup(Vector2 world, string icon, int amount)
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (canvas == null) canvas = PixelUI.CreateCanvas("RewardPopups", 90);
        var crt = (RectTransform)canvas.transform;
        Vector2 screen = cam.WorldToScreenPoint(world);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, screen, null, out var local);
        var sprite = PixelUI.UISprite(icon);
        string txt = "+" + amount;
        float iw = sprite != null ? sprite.rect.width : 9, ih = sprite != null ? sprite.rect.height : 9;
        float w = iw + 2 + txt.Length * 6;
        var go = new GameObject("Popup", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(crt, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, 12);
        rt.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y + 12f));
        var ic = PixelUI.Icon("icon", rt, 0, Mathf.Round((12 - ih) * 0.5f), sprite, Color.white);
        var lb = PixelUI.Label("amount", rt, iw + 2, 3, txt.Length * 6 + 2, 9, txt, PixelUI.TEXT);
        lb.gameObject.AddComponent<Shadow>().effectColor = FinpalsUITheme.Current.Shadow;
        go.AddComponent<UIPopup>().life = 1.8f;
    }
}
