using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Pixel-perfect UI kit for the menus. On a PixelCanvasScaler canvas 1 UI unit = 1 game pixel,
// so everything here is laid out in game pixels (top-left origin, y down):
//   - rounded Sea Glass panels, with a crisp mint border and optional layered depth
//   - the 5x7 pixel font at size 10 = 1 font pixel per game pixel (20 = double size)
//   - bordered buttons, divider lines, icons from Resources/UI, fish icons recoloured to
//     each fish's hue (the tank's hue-shift shader can't run on UI images, so it's done on CPU)
public static class PixelUI
{
    public static Color BG => FinpalsUITheme.Current.BackgroundPanel;
    public static Color BG_BTN => FinpalsUITheme.Current.ButtonSecondary;
    public static Color BG_HOVER => FinpalsUITheme.Current.BackgroundRaised;
    public static Color LINE => FinpalsUITheme.Current.BorderBright;
    public static Color LINE_DIM => FinpalsUITheme.Current.BorderMuted;
    public static Color TEXT => FinpalsUITheme.Current.TextPrimary;
    public static Color MUTED => FinpalsUITheme.Current.TextMuted;
    public static Color SEG_OFF => FinpalsUITheme.Current.NeedBarBackground;
    public static Color DIM_ICON => FinpalsUITheme.Current.ButtonDisabled;
    public const int FONT = 10;       // 1 font pixel = 1 game pixel
    public const int FONT_BIG = 20;   // 2x

    // ONE set of button sizes for every menu (game pixels):
    //   BTN_H        24  main buttons: tabs on the big screens, dialog / footer actions (BACK, BYE!, YAY!...)
    //   BTN_SMALL_H  18  compact buttons inside cards and rows (BUY, GO, pearl prices, small tabs)
    //   CLOSE        22  the X (and its twin buttons in a title row: the gear, the satchel): 22x22, 6 in from the corner
    public const int BTN_H = 24, BTN_SMALL_H = 18, CLOSE = 22, CLOSE_INSET = 6;

    // The X in a panel's top-right corner.
    public static Button CloseButton(Transform panel, float panelW, System.Action onClick) =>
        Button("Close", panel, panelW - CLOSE - CLOSE_INSET, CLOSE_INSET, CLOSE, CLOSE, "X", onClick);

    // The twin of the X in the top-left corner: a sea-glass arrow pointing back (for screens opened
    // from another screen - that screen closes, and this takes you back to it).
    public static Button BackButton(Transform panel, System.Action onClick)
    {
        var b = Button("Back", panel, CLOSE_INSET, CLOSE_INSET, CLOSE, CLOSE, "", onClick);
        var art = Fill("Arrow", b.transform, 0, 0, 10, 13, Color.white);
        art.sprite = UISprite("page_arrow");
        var rt = art.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-1, 0);
        rt.localScale = new Vector3(-1, 1, 1);
        return b;
    }

    // All caps for every TMP text under root (the game's text is all caps; fish names keep their own case).
    public static void UpperAll(Transform root, params string[] except)
    {
        foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
            if (System.Array.IndexOf(except, t.name) < 0) t.fontStyle |= TMPro.FontStyles.UpperCase;
    }

    // ---- canvas -------------------------------------------------------------------------

    public static Canvas CreateCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = sortingOrder;
        c.pixelPerfect = true;
        go.AddComponent<PixelCanvasScaler>();
        return c;
    }

    // ---- layout primitives (top-left anchored, game pixels) ----------------------------

    public static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        Place(rt, x, y, w, h);
        return rt;
    }

    public static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        // Reflowed labels retain their visual center with real font line metrics.
        var text = rt.GetComponent<Text>();
        if (text != null)
        {
            float textHeight = Mathf.Max(h, Mathf.Ceil(text.fontSize * 1.4f));
            y -= (textHeight - h) * .5f;
            h = textHeight;
        }
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    public static Image Fill(string name, Transform parent, float x, float y, float w, float h, Color c, bool raycast = false)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var im = rt.gameObject.AddComponent<Image>();
        im.color = c; im.raycastTarget = raycast;
        return im;
    }

    // Shared rounded Sea Glass panel. Returns the existing transparent Image hit target;
    // the visible rounded background remains its "bg" child.
    public static Image Box(string name, Transform parent, float x, float y, float w, float h, Color bg, Color line,
        FinpalsUITheme.BorderRole? borderRole = null)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var bgImg = rt.gameObject.AddComponent<Image>();
        bgImg.color = Color.clear;
        bgImg.raycastTarget = true;
        var theme = FinpalsUITheme.Current;
        rt.gameObject.AddComponent<SeaGlassPanel>().Build(bg, line,
            name == "Panel" ? theme.WindowRadius : theme.CardRadius, h >= 36 && w >= 120,
            borderRole ?? (name == "Panel" ? FinpalsUITheme.BorderRole.Dialog : FinpalsUITheme.BorderRole.Card));
        return bgImg;
    }

    public static void SetBoxColors(Image box, Color bg, Color line)
    {
        box.GetComponent<SeaGlassPanel>().SetColors(bg, line);
    }

    public static Text Label(string name, Transform parent, float x, float y, float w, float h, string s,
                             Color c, int size = FONT, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        var role = FinpalsTypography.LabelRole(name, size);
        int actualSize = role == FinpalsTypography.Role.ButtonText || role == FinpalsTypography.Role.DisplayMedium ? FinpalsTypography.Size(role) : size;
        float lineHeight = Mathf.Ceil(actualSize * 1.4f);
        float height = Mathf.Max(h, lineHeight);
        var rt = Rect(name, parent, x, y - (height - h) * .5f, w, height);
        var t = rt.gameObject.AddComponent<Text>();
        FinpalsTypography.Apply(t, role, actualSize); t.text = s; t.color = c; t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    public static Image Icon(string name, Transform parent, float x, float y, Sprite s, Color tint)
    {
        float w = s != null ? Px.ArtW(s) : 9, h = s != null ? Px.ArtH(s) : 9;
        var im = Fill(name, parent, x, y, w, h, tint);
        im.sprite = s;
        if (s != null && (s == UISprite("shell") || s == UISprite("pearl")))
            im.gameObject.AddComponent<CurrencyIconSize>();
        return im;
    }

    // Rounded themed button with shared feedback and a minimum touch target.
    public static Button Button(string name, Transform parent, float x, float y, float w, float h, string label, System.Action onClick)
    {
        var box = Box(name, parent, x, y, w, h, BG_BTN, LINE);
        var fill = box.transform.Find("bg").GetComponent<Image>();
        Label("label", box.transform, 0, 0, w, h, label, TEXT, FONT, TextAnchor.MiddleCenter);   // every button: light text, centred both ways
        var b = box.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = fill;
        SeaGlassUI.ButtonStates(b);
        if (h < FinpalsUITheme.Current.MinimumTouchHeight)
        {
            var hit = TankMenuStyle.Stretch("TouchArea", box.transform);
            float extra = (FinpalsUITheme.Current.MinimumTouchHeight - h) / 2;
            hit.offsetMin = new Vector2(0, -extra); hit.offsetMax = new Vector2(0, extra);
            hit.gameObject.AddComponent<Image>().color = Color.clear;
            hit.SetAsFirstSibling();
        }
        b.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); onClick?.Invoke(); });
        return b;
    }

    // The game's one arrow: a rounded sea-glass chevron (UI/page_arrow), no box, centred on (cx, cy)
    // with a roomy invisible touch area round it. Dims a little while pressed; greys out when the
    // button isn't interactable. Callers that only show it when there's somewhere to go hide it instead.
    public static Button Arrow(string name, Transform parent, float cx, float cy, bool right, System.Action onClick)
    {
        const float AW = 10, AH = 13, TW = 24, TH = 23;
        var hit = Rect(name, parent, Mathf.Round(cx - TW * 0.5f), Mathf.Round(cy - TH * 0.5f), TW, TH);
        hit.gameObject.AddComponent<Image>().color = Color.clear;
        var art = Fill("Arrow", hit, (TW - AW) * 0.5f, (TH - AH) * 0.5f, AW, AH, Color.white);
        art.sprite = UISprite("page_arrow");
        var rt = art.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition += new Vector2(AW * 0.5f, -AH * 0.5f);
        if (!right) rt.localScale = new Vector3(-1, 1, 1);
        var b = hit.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = art;
        var c = b.colors;
        c.normalColor = c.highlightedColor = c.selectedColor = Color.white;
        c.pressedColor = new Color(0.7f, 0.8f, 0.9f, 1f);
        c.disabledColor = new Color(0.45f, 0.5f, 0.6f, 0.5f);
        b.colors = c;
        b.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); onClick?.Invoke(); });
        return b;
    }

    // ---- sprites ------------------------------------------------------------------------

    // Sprite caches. Domain reload is disabled in this project, so statics outlive a Play session
    // while the sprites they point at get unloaded/destroyed — a stale entry would draw as a
    // white box. Every lookup re-checks the cached object (Unity null), and caches reset on Play.
    static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCaches() { icons.Clear(); fishIcons.Clear(); }

    public static Sprite UISprite(string name)
    {
        if (!icons.TryGetValue(name, out var s) || s == null) { s = Resources.Load<Sprite>("UI/" + name); icons[name] = s; }
        return s;
    }

    const float BASE_HUE = 0.055f;      // the goldfish art's orange (matches FishRecolor)
    static readonly Dictionary<string, Sprite> fishIcons = new Dictionary<string, Sprite>();

    // The fish's colour as shown in the tank (for names, knobs, stage icons).
    public static Color FishAccent(FishState st)
    {
        var rc = st != null ? st.GetComponent<FishRecolor>() : null;
        float hs = rc != null ? rc.hueShift : 0f, sat = rc != null ? rc.saturation : 1f;
        var sp = st != null ? st.GetComponent<FishSpecies>() : null;       // each species' own main colour
        float h = Mathf.Repeat((sp != null ? sp.baseHue : BASE_HUE) + hs, 1f);
        return Color.HSVToRGB(h, Mathf.Clamp01(0.62f * sat), 0.97f);
    }

    // The fish's swim sprite, hue-shifted on the CPU exactly like HueShiftSprite.shader.
    public static Sprite FishIcon(FishState st)
    {
        var sr = st != null ? st.GetComponent<SpriteRenderer>() : null;
        var swim = st != null ? st.GetComponent<SwimAnimation>() : null;
        var sp = st != null ? st.GetComponent<FishSpecies>() : null;
        if (sp != null && sp.cardIcon != null) return Recolor(sp.cardIcon, st);    // sized to fit the card
        Sprite baseSprite = swim != null && swim.swimFrames != null && swim.swimFrames.Length > 0 ? swim.swimFrames[0]
                          : sr != null ? sr.sprite : null;
        return Recolor(baseSprite, st);
    }

    // The little goldfish used as the knob on the card's trait sliders, in this fish's colour.
    public static Sprite FishMini(FishState st)
    {
        var sp = st != null ? st.GetComponent<FishSpecies>() : null;
        return Recolor(sp != null && sp.miniIcon != null ? sp.miniIcon : UISprite("fish_mini"), st);
    }

    // Any fish-palette sprite hue-shifted to this fish's colour (same maths as the tank shader).
    public static Sprite Recolor(Sprite baseSprite, FishState st)
    {
        if (baseSprite == null || st == null || !baseSprite.texture.isReadable) return baseSprite;
        var rc = st.GetComponent<FishRecolor>();
        float hs = rc != null ? rc.hueShift : 0f, sat = rc != null ? rc.saturation : 1f, bri = rc != null ? rc.brightness : 1f;
        string key = baseSprite.name + "|" + hs.ToString("0.000") + "|" + sat.ToString("0.00") + "|" + bri.ToString("0.00");
        if (fishIcons.TryGetValue(key, out var cached) && cached != null) return cached;

        var r = baseSprite.textureRect;
        var src = baseSprite.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
        for (int i = 0; i < src.Length; i++)
        {
            var c = src[i];
            if (c.a <= 0f) continue;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            var o = Color.HSVToRGB(Mathf.Repeat(h + hs, 1f), Mathf.Clamp01(s * sat), v * bri);
            o.a = c.a; src[i] = o;
        }
        var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(src); tex.Apply();
        var spr = Sprite.Create(tex, new UnityEngine.Rect(0, 0, r.width, r.height), new Vector2(0.5f, 0.5f), baseSprite.pixelsPerUnit);
        fishIcons[key] = spr;
        return spr;
    }
}
