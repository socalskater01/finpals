using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shared shell for the online screens (SHARE TO THE REEF, THE REEF, FRIENDS): its own canvas above
// photo mode (118-121), a dimming scrim, a centred Sea Glass panel with a title and a close button,
// and a status line. Each screen is built fresh when opened and destroyed when closed, along with
// every texture it downloaded.
public abstract class OnlineScreen : MonoBehaviour
{
    public const int ORDER = 125;
    static int openCount;
    public static bool AnyOpen => openCount > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { openCount = 0; }

    protected Canvas canvas;
    protected RectTransform root, panel;
    protected Text status;
    protected float W, H;
    readonly List<Texture2D> owned = new List<Texture2D>();
    bool counted;

    protected static T Create<T>(string name) where T : OnlineScreen
    {
        var go = new GameObject(name);
        var s = go.AddComponent<T>();
        s.counted = true; openCount++;
        PlayerPrefs.SetInt(FriendGifts.K_ON, 1);           // the player has used the online side: start checking for gifts
        return s;
    }

    protected virtual void OnDestroy()
    {
        if (counted) { openCount = Mathf.Max(0, openCount - 1); counted = false; }
        foreach (var t in owned) if (t != null) Destroy(t);
        if (canvas != null) Destroy(canvas.gameObject);
    }

    public void Close() { AudioManager.Instance?.PlayButton(); Destroy(gameObject); }

    protected void BuildShell(string title, float w, float h, bool closeButton = true)
    {
        W = w; H = h;
        canvas = PixelUI.CreateCanvas(name + "Canvas", ORDER);
        FishCardController.EnsureEventSystem();
        root = TankMenuStyle.Stretch("Root", canvas.transform);
        root.gameObject.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        var box = PixelUI.Box("Panel", root, 0, 0, w, h, TankMenuStyle.Navy, TankMenuStyle.Aqua, FinpalsUITheme.BorderRole.Dialog);
        panel = box.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        PixelUI.Label("Title", panel, 10, 8, w - 20, 14, title, TankMenuStyle.Text, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        if (closeButton) PixelUI.Button("Close", panel, w - 26, 6, 20, 16, "X", Close);
        status = PixelUI.Label("Status", panel, 10, h - 14, w - 20, 9, "", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleCenter);
    }

    protected void Status(string s, bool warn = false)
    {
        if (status == null) return;
        status.text = s ?? "";
        status.color = warn ? FinpalsUITheme.Current.Gold : TankMenuStyle.Muted;
    }

    protected Texture2D Own(Texture2D t) { if (t != null) owned.Add(t); return t; }

    protected void Release(Texture2D t) { if (t == null) return; owned.Remove(t); Destroy(t); }

    // a picture box (RawImage) in game pixels, top-left placed
    protected static RawImage Picture(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = PixelUI.Rect(name, parent, x, y, w, h);
        var bg = rt.gameObject.AddComponent<RawImage>();
        bg.color = new Color(0.05f, 0.08f, 0.14f, 1f); bg.raycastTarget = false;
        return bg;
    }

    protected static void Show(RawImage img, Texture tex)
    {
        img.texture = tex;
        img.color = tex != null ? Color.white : new Color(0.05f, 0.08f, 0.14f, 1f);
    }

    // A caption strip like the photo's own NO FRAME caption: white words with a dark outline.
    protected static Text Shadowed(string name, Transform parent, float x, float y, float w, float h, string s, TextAnchor a)
    {
        var t = PixelUI.Label(name, parent, x, y, w, h, s, Color.white, PixelUI.FONT, a);
        var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(1, -1);
        return t;
    }

    protected static void SetLabel(Button b, string s) { var t = b.GetComponentInChildren<Text>(); if (t != null) t.text = s; }

    protected static void Enable(Button b, bool on)
    {
        b.interactable = on;
        var t = b.GetComponentInChildren<Text>();
        if (t != null) t.color = on ? PixelUI.TEXT : PixelUI.MUTED;
    }

    // A button that asks "SURE?" on the first tap and acts on the second (report, block, remove, delete).
    protected static Button Confirm(string name, Transform parent, float x, float y, float w, float h, string label, Action act)
    {
        Button b = null;
        float armedUntil = -1f;
        b = PixelUI.Button(name, parent, x, y, w, h, label, () =>
        {
            if (Time.unscaledTime < armedUntil) { armedUntil = -1f; SetLabel(b, label); act(); return; }
            armedUntil = Time.unscaledTime + 3f;
            SetLabel(b, "SURE?");
            b.StartCoroutine(Disarm());
        });
        System.Collections.IEnumerator Disarm()
        {
            yield return new WaitForSecondsRealtime(3f);
            if (b != null && Time.unscaledTime >= armedUntil) SetLabel(b, label);
        }
        return b;
    }

    // A whole-image box-average shrink by an integer factor (soft, but every thumbnail pixel is a
    // real average, so a 4x smaller tank still reads as the tank).
    public static Texture2D Shrink(Texture2D src, int k)
    {
        int w = src.width / k, h = src.height / k;
        var px = src.GetPixels32();
        var outPx = new Color32[w * h];
        int n = k * k;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int r = 0, g = 0, b = 0;
            for (int j = 0; j < k; j++)
            {
                int row = (y * k + j) * src.width + x * k;
                for (int i = 0; i < k; i++) { var c = px[row + i]; r += c.r; g += c.g; b += c.b; }
            }
            outPx[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
        }
        var t = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(outPx); t.Apply(false);
        return t;
    }

    public static Texture2D FromBase64(string b64)
    {
        if (string.IsNullOrEmpty(b64)) return null;
        try { return FinpalsOnline.Png(Convert.FromBase64String(b64)); } catch { return null; }
    }
}
