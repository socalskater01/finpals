using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// PHOTO MODE: the CAMERA in the corner bubble's tools (TankBubbleMenu). While it's on:
//  - the tank camera draws into a texture shown full screen, so the HUD is gone and you can
//    ZOOM in whole pixels (1x-4x: + / - buttons, pinch or mouse wheel) and DRAG to frame the shot,
//  - FRAME cycles picture frames, FILTER cycles colour looks (named after the lighting moods),
//    WORDS edits the caption (with or without today's date),
//  - SAY CHEESE calls the trusting fish to the glass, FREEZE stops time for the perfect moment,
//  - SNAP saves the picture (frame, filter and caption included; buttons not) to the in-game ALBUM
//    (Application.persistentDataPath/Photos). From the album you can look, SHARE (the iPhone share
//    sheet: Save Image, Messages, ...) and delete.
// Local only - nothing is uploaded. Added by EconomyHub (tank only). Prefs: pf_photo_*.
public class PhotoMode : MonoBehaviour
{
    public static PhotoMode Instance { get; private set; }
    public byte[] ReefPng { get; private set; }      // the last snap, without typed words, on the 480-wide pixel grid
    public static bool IsActive => Instance != null && Instance.active;
    public static event Action<string> Snapped;            // full path of the new photo

    const string K_FRAME = "pf_photo_frame", K_FILTER = "pf_photo_filter", K_CAPTION = "pf_photo_caption",
                 K_DATE = "pf_photo_date", K_SNAPS = "pf_photo_snaps";
    public const int MAX_PHOTOS = 120;

    public static string Folder => Path.Combine(Application.persistentDataPath, "Photos");
    static string ThumbFolder => Path.Combine(Folder, "thumbs");

    // ---- looks -------------------------------------------------------------------------------
    struct Filter
    {
        public string name; public Color mul, add, vig; public float sat, contrast, sepia, fade, grain, vignette;
    }
    static Color C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
    static Filter F(string n, Color mul, Color add, float sat, float con, float vig, Color vigC, float sepia = 0, float fade = 0, float grain = 0)
        => new Filter { name = n, mul = mul, add = add, sat = sat, contrast = con, vignette = vig, vig = vigC, sepia = sepia, fade = fade, grain = grain };

    static readonly Filter[] Filters =
    {
        F("NO FILTER", Color.white, Color.clear, 1f, 1f, 0f, Color.black),
        F("MORNING", new Color(1.06f, 0.98f, 0.94f), new Color(0.05f, 0.03f, 0.04f), 1.06f, 0.96f, 0.18f, Color.black),
        F("NOON", new Color(1.04f, 1.04f, 1.0f), Color.clear, 1.3f, 1.12f, 0.1f, Color.black),
        F("EVENING", new Color(1.12f, 0.88f, 0.78f), new Color(0.05f, 0f, 0.05f), 1.12f, 1.06f, 0.35f, C(40, 10, 24)),
        F("NIGHT", new Color(0.62f, 0.74f, 1.02f), new Color(0f, 0.02f, 0.06f), 0.7f, 1.1f, 0.45f, C(5, 10, 40)),
        F("DEEP", new Color(0.55f, 0.88f, 0.95f), new Color(0f, 0.03f, 0.05f), 0.85f, 1.12f, 0.55f, Color.black),
        F("OLD PHOTO", Color.white, Color.clear, 1f, 1.05f, 0.4f, C(30, 20, 10), 1f, 0.14f, 0.07f),
        F("BLACK & WHITE", new Color(1.15f, 1.15f, 1.15f), Color.clear, 0f, 1.1f, 0.25f, Color.black, 0f, 0.05f, 0.04f),
        F("DREAMY", Color.white, new Color(0.08f, 0.05f, 0.1f), 1.15f, 0.85f, 0.2f, C(60, 30, 80), 0f, 0.1f),
    };
    static readonly string[] Frames = { "NO FRAME", "SNAPSHOT", "DRIFTWOOD", "CORAL", "GOLDEN", "STARRY" };

    // ---- state -------------------------------------------------------------------------------
    bool active, frozen, busy;
    float savedTimeScale = 1f;
    int zoom = 1;
    Vector2 center = new Vector2(0.5f, 0.5f);
    float pinchStart;
    Camera tankCam, screenCam;
    RenderTexture view;
    Material filterMat;
    AudioClip shutter;

    Canvas viewCanvas, toolCanvas, albumCanvas;
    RectTransform frameRoot, toolSafe, captionBox, albumSafe, polaroid;
    RawImage shot;
    Image tintCopy, stormCopy, flash, tintSrc, stormSrc;
    Text frameBtn, filterBtn, freezeBtn, zoomLabel, hint;
    float hintFor, flashA, polaroidFor;
    const float POLAROID_TIME = 5f;                          // long enough to tap SHARE or REEF
    InputField captionInput;

    int FrameIx { get => Mathf.Clamp(PlayerPrefs.GetInt(K_FRAME, 0), 0, Frames.Length - 1); set => PlayerPrefs.SetInt(K_FRAME, value); }
    int FilterIx { get => Mathf.Clamp(PlayerPrefs.GetInt(K_FILTER, 0), 0, Filters.Length - 1); set => PlayerPrefs.SetInt(K_FILTER, value); }
    static string CaptionText { get => PlayerPrefs.GetString(K_CAPTION, "MY TANK"); set => PlayerPrefs.SetString(K_CAPTION, value); }
    static bool ShowDate { get => PlayerPrefs.GetInt(K_DATE, 1) == 1; set => PlayerPrefs.SetInt(K_DATE, value ? 1 : 0); }
    public static int SnapsTaken => PlayerPrefs.GetInt(K_SNAPS, 0);

    static string Caption
    {
        get
        {
            string t = CaptionText.Trim(), d = DateTime.Now.ToString("MMM d yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (!ShowDate) return t;
            return t.Length == 0 ? d : t + "  -  " + d;
        }
    }

    void Awake() { Instance = this; }

    void OnDestroy()
    {
        if (active) Exit();
        if (Instance == this) Instance = null;
        if (filterMat != null) Destroy(filterMat);
    }

    // opened from the corner bubble's CAMERA (TankBubbleMenu)

    static void Corner(RectTransform rt, float ax, float ay, float x, float y)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, ay);
        rt.anchoredPosition = new Vector2(x, y);
    }

    void Update()
    {
        if (!active) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (albumCanvas != null) CloseAlbum();
            else if (captionBox != null) CloseCaption();
            else Exit();
            return;
        }
        if (albumCanvas == null && captionBox == null)
        {
            // pinch to zoom (whole steps), mouse wheel in the editor
            if (Input.touchCount == 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (Input.GetTouch(1).phase == TouchPhase.Began || pinchStart <= 0f) pinchStart = d;
                else if (d > pinchStart * 1.35f) { Zoom(+1); pinchStart = d; }
                else if (d < pinchStart / 1.35f) { Zoom(-1); pinchStart = d; }
            }
            else pinchStart = 0f;
            float wheel = Input.mouseScrollDelta.y;
            if (wheel > 0.1f) Zoom(+1); else if (wheel < -0.1f) Zoom(-1);
        }
        if (tankCam != null && (view.width != Screen.width || view.height != Screen.height)) MakeView();
    }

    void LateUpdate()
    {
        if (!active) return;
        if (tintSrc != null) { tintCopy.color = tintSrc.color; tintCopy.enabled = tintSrc.isActiveAndEnabled; }
        if (stormSrc != null) { stormCopy.color = stormSrc.color; stormCopy.enabled = stormSrc.isActiveAndEnabled; }
        float dt = Time.unscaledDeltaTime;
        if (flashA > 0f) { flashA = Mathf.Max(0f, flashA - dt * 3f); flash.color = new Color(1, 1, 1, flashA); }
        if (hintFor > 0f) { hintFor -= dt; if (hintFor <= 0f) hint.text = ""; }
        if (polaroid != null)
        {
            polaroidFor -= dt;
            float y = Mathf.Clamp01(Mathf.Min(1f - (polaroidFor - (POLAROID_TIME - 0.3f)) / 0.3f, polaroidFor / 0.3f));
            polaroid.anchoredPosition = new Vector2(0, Mathf.Lerp(-80f, 8f, Mathf.SmoothStep(0, 1, y)));
            if (polaroidFor <= 0f) { DestroyPolaroid(); }
        }
    }

    // ---- enter / exit ------------------------------------------------------------------------
    public void Enter()
    {
        if (active) return;
        tankCam = Camera.main;
        if (tankCam == null) return;
        active = true;
        zoom = 1; center = new Vector2(0.5f, 0.5f);
        FishGreeting.Instance?.Stop();
        TankEnvironment.Instance?.MarkPlayerActive();

        // something has to keep drawing to the screen itself (the tank camera now draws into a texture)
        var sc = new GameObject("PhotoScreenCam");
        sc.transform.SetParent(transform, false);
        sc.transform.position = new Vector3(0, -20000, -10);
        screenCam = sc.AddComponent<Camera>();
        screenCam.cullingMask = 0; screenCam.clearFlags = CameraClearFlags.SolidColor; screenCam.backgroundColor = Color.black;
        screenCam.depth = 50; screenCam.orthographic = true;
        MakeView();

        var sh = Resources.Load<Shader>("Photo/PhotoFilter");
        if (filterMat == null && sh != null) filterMat = new Material(sh);
        BuildView();
        BuildToolbar();
        ApplyFilter(); BuildFrame(); ApplyZoom();
        Hint("DRAG TO MOVE  -  PINCH OR + / - TO ZOOM");
    }

    void MakeView()
    {
        if (view != null) { if (tankCam != null) tankCam.targetTexture = null; view.Release(); Destroy(view); }
        view = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
        { name = "PhotoView", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        view.Create();
        tankCam.targetTexture = view;
        if (shot != null) shot.texture = view;
    }

    public void Exit()
    {
        if (!active) return;
        active = false;
        if (frozen) SetFrozen(false);
        if (tankCam != null) tankCam.targetTexture = null;
        if (view != null) { view.Release(); Destroy(view); view = null; }
        if (screenCam != null) Destroy(screenCam.gameObject);
        CloseAlbum(); CloseCaption(); DestroyPolaroid();
        if (viewCanvas != null) Destroy(viewCanvas.gameObject);
        if (toolCanvas != null) Destroy(toolCanvas.gameObject);
        viewCanvas = toolCanvas = null;
        TankEnvironment.Instance?.MarkPlayerActive();
    }

    void OnApplicationQuit() { if (frozen) Time.timeScale = savedTimeScale; }

    // ---- the picture -------------------------------------------------------------------------
    void BuildView()
    {
        viewCanvas = PixelUI.CreateCanvas("PhotoCanvas", 118);
        viewCanvas.transform.SetParent(transform, false);
        var root = viewCanvas.transform;
        var srt = TankMenuStyle.Stretch("Shot", root);
        shot = srt.gameObject.AddComponent<RawImage>();
        shot.texture = view; shot.material = filterMat; shot.raycastTarget = true;
        srt.gameObject.AddComponent<PhotoDrag>().owner = this;

        tintSrc = FindImage("TintCanvas");
        stormSrc = FindImage("LightningCanvas");
        tintCopy = TankMenuStyle.Stretch("Tint", root).gameObject.AddComponent<Image>(); tintCopy.raycastTarget = false; tintCopy.color = Color.clear;
        stormCopy = TankMenuStyle.Stretch("Storm", root).gameObject.AddComponent<Image>(); stormCopy.raycastTarget = false; stormCopy.color = Color.clear;
        frameRoot = TankMenuStyle.Stretch("Frame", root);
    }

    static Image FindImage(string canvasName)
    {
        var go = GameObject.Find(canvasName);
        return go != null ? go.GetComponentInChildren<Image>(true) : null;
    }

    public void Pan(Vector2 screenDelta)
    {
        if (zoom <= 1) return;
        float w = 1f / zoom;
        center -= new Vector2(screenDelta.x / Screen.width, screenDelta.y / Screen.height) * w;
        ApplyZoom();
    }

    void Zoom(int d)
    {
        int z = Mathf.Clamp(zoom + d, 1, 4);
        if (z == zoom) return;
        zoom = z;
        AudioManager.Instance?.PlayBubble();
        ApplyZoom();
    }

    void ApplyZoom()
    {
        float w = 1f / zoom;
        center.x = Mathf.Clamp(center.x, w * 0.5f, 1f - w * 0.5f);
        center.y = Mathf.Clamp(center.y, w * 0.5f, 1f - w * 0.5f);
        // snap the crop to whole texture pixels so zoomed pixels stay square and crisp
        float x0 = Mathf.Round((center.x - w * 0.5f) * Screen.width) / Screen.width;
        float y0 = Mathf.Round((center.y - w * 0.5f) * Screen.height) / Screen.height;
        var r = new Rect(x0, y0, w, w);
        if (shot != null) shot.uvRect = r;
        if (filterMat != null) filterMat.SetVector("_Crop", new Vector4(r.x, r.y, r.width, r.height));
        if (zoomLabel != null) zoomLabel.text = zoom + "X";
    }

    void ApplyFilter()
    {
        if (filterMat == null) return;
        var f = Filters[FilterIx];
        filterMat.SetColor("_Mul", f.mul); filterMat.SetColor("_Add", f.add); filterMat.SetColor("_VigColor", f.vig);
        filterMat.SetFloat("_Sat", f.sat); filterMat.SetFloat("_Contrast", f.contrast); filterMat.SetFloat("_Sepia", f.sepia);
        filterMat.SetFloat("_Fade", f.fade); filterMat.SetFloat("_Grain", f.grain); filterMat.SetFloat("_Vignette", f.vignette);
        if (filterBtn != null) filterBtn.text = f.name;
    }

    // ---- frames (all anchored to the picture's edges, in game pixels) ------------------------
    void BuildFrame()
    {
        foreach (Transform c in frameRoot) Destroy(c.gameObject);
        string cap = Caption;
        int ix = FrameIx;
        if (frameBtn != null) frameBtn.text = Frames[ix];
        switch (ix)
        {
            case 0:
                if (cap.Length > 0) CaptionLabel(cap, 6, Color.white, TextAnchor.LowerLeft, 8, true);
                break;
            case 1:   // SNAPSHOT: an instant-photo border with a wide bottom
                Band(8, 8, 8, 24, C(246, 242, 232));
                Ring(8, 8, 8, 24, 1, C(196, 190, 176));
                CaptionLabel(cap, 7, C(52, 54, 70), TextAnchor.LowerCenter, 0, false);
                break;
            case 2:   // DRIFTWOOD
                Band(10, 10, 10, 10, C(122, 84, 52));
                Ring(0, 0, 0, 0, 1, C(70, 46, 28)); Ring(10, 10, 10, 10, 1, C(70, 46, 28));
                Ring(3, 3, 3, 3, 1, C(150, 108, 70)); Ring(6, 6, 6, 6, 1, C(104, 70, 42));
                if (cap.Length > 0)
                {
                    var plank = Anchored("Plank", 0.5f, 0f, 0, 2, cap.Length * 6 + 16, 16, C(176, 132, 86));
                    Outline1(plank, C(70, 46, 28));
                    CaptionLabel(cap, 5, C(60, 38, 22), TextAnchor.LowerCenter, 0, false);
                }
                break;
            case 3:   // CORAL
                Band(8, 8, 8, 18, C(238, 124, 122));
                Ring(8, 8, 8, 18, 1, C(255, 196, 176)); Ring(0, 0, 0, 0, 1, C(150, 60, 70));
                foreach (var a in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
                    Sticker(PixelUI.UISprite("shell"), a.x, a.y, a.x < 0.5f ? 9 : -9, a.y < 0.5f ? 9 : -9);
                CaptionLabel(cap, 4, Color.white, TextAnchor.LowerCenter, 0, true);
                break;
            case 4:   // GOLDEN
                Band(10, 10, 10, 20, C(20, 28, 48));
                Ring(1, 1, 1, 1, 2, C(240, 200, 90)); Ring(10, 10, 10, 20, 1, C(240, 200, 90)); Ring(5, 5, 5, 5, 1, C(150, 116, 50));
                foreach (var a in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
                    Sticker(PixelUI.UISprite("pearl"), a.x, a.y, a.x < 0.5f ? 9 : -9, a.y < 0.5f ? 9 : -9);
                CaptionLabel(cap, 6, C(240, 200, 90), TextAnchor.LowerCenter, 0, false);
                break;
            case 5:   // STARRY
                Band(10, 10, 10, 20, C(18, 24, 60));
                Ring(10, 10, 10, 20, 1, C(70, 90, 170));
                var rng = new System.Random(11);
                for (int i = 0; i < 70; i++)
                {
                    int side = rng.Next(4); float t = (float)rng.NextDouble();
                    float off = 2 + rng.Next(side == 1 ? 16 : 6);
                    var col = rng.Next(5) == 0 ? C(255, 226, 140) : C(220, 230, 255);
                    int sz = rng.Next(6) == 0 ? 2 : 1;
                    if (side == 0) Anchored("Star", t, 1, 0, -off, sz, sz, col);
                    else if (side == 1) Anchored("Star", t, 0, 0, off, sz, sz, col);
                    else if (side == 2) Anchored("Star", 0, t, off, 0, sz, sz, col);
                    else Anchored("Star", 1, t, -off, 0, sz, sz, col);
                }
                CaptionLabel(cap, 6, C(200, 214, 255), TextAnchor.LowerCenter, 0, false);
                break;
        }
    }

    Image Strip(float aMinX, float aMinY, float aMaxX, float aMaxY, Vector2 oMin, Vector2 oMax, Color c)
    {
        var go = new GameObject("Edge", typeof(RectTransform));
        var rt = (RectTransform)go.transform; rt.SetParent(frameRoot, false);
        rt.anchorMin = new Vector2(aMinX, aMinY); rt.anchorMax = new Vector2(aMaxX, aMaxY);
        rt.offsetMin = oMin; rt.offsetMax = oMax;
        var im = go.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
        return im;
    }

    // a solid border l/t/r/b thick at the picture's edges
    void Band(float l, float t, float r, float b, Color c)
    {
        Strip(0, 1, 1, 1, new Vector2(0, -t), Vector2.zero, c);
        Strip(0, 0, 1, 0, Vector2.zero, new Vector2(0, b), c);
        Strip(0, 0, 0, 1, new Vector2(0, b), new Vector2(l, -t), c);
        Strip(1, 0, 1, 1, new Vector2(-r, b), new Vector2(0, -t), c);
    }

    // a th-thick outline whose outside sits l/t/r/b in from the edges
    void Ring(float l, float t, float r, float b, float th, Color c)
    {
        Strip(0, 1, 1, 1, new Vector2(l, -t - th), new Vector2(-r, -t), c);
        Strip(0, 0, 1, 0, new Vector2(l, b), new Vector2(-r, b + th), c);
        Strip(0, 0, 0, 1, new Vector2(l, b), new Vector2(l + th, -t), c);
        Strip(1, 0, 1, 1, new Vector2(-r - th, b), new Vector2(-r, -t), c);
    }

    RectTransform Anchored(string name, float ax, float ay, float x, float y, float w, float h, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform; rt.SetParent(frameRoot, false);
        rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
        rt.pivot = new Vector2(ax < 0.01f ? 0 : ax > 0.99f ? 1 : 0.5f, ay < 0.01f ? 0 : ay > 0.99f ? 1 : 0.5f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        var im = go.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
        return rt;
    }

    void Outline1(RectTransform rt, Color c)
    {
        var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(1, -1);
    }

    void Sticker(Sprite s, float ax, float ay, float x, float y)
    {
        if (s == null) return;
        var rt = Anchored("Sticker", ax, ay, x, y, Px.ArtW(s) * 2, Px.ArtH(s) * 2, Color.white);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.GetComponent<Image>().sprite = s;
    }

    void CaptionLabel(string s, float bottom, Color c, TextAnchor anchor, float left, bool shadow)
    {
        if (s.Length == 0) return;
        var t = PixelUI.Label("Caption", frameRoot, 0, 0, 10, 10, s, c, PixelUI.FONT, anchor);
        var rt = t.rectTransform;
        rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0);
        rt.offsetMin = new Vector2(left + 12, bottom); rt.offsetMax = new Vector2(-12, bottom + 14);
        if (shadow) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(1, -1); }
    }

    // ---- toolbar -----------------------------------------------------------------------------
    void BuildToolbar()
    {
        toolCanvas = PixelUI.CreateCanvas("PhotoToolbar", 119);
        toolCanvas.transform.SetParent(transform, false);
        toolSafe = TankMenuStyle.Stretch("SafeArea", toolCanvas.transform);
        toolCanvas.gameObject.AddComponent<MenuSafeArea>().Bind(toolSafe);

        // left: close, frame, filter, words
        PixelUI.Button("Close", toolSafe, PixelUI.CLOSE_INSET, PixelUI.CLOSE_INSET, PixelUI.CLOSE, PixelUI.CLOSE, "X", Exit);
        frameBtn = SideButton("Frame", 6, 46, 92, "FRAME", () => { FrameIx = (FrameIx + 1) % Frames.Length; BuildFrame(); Hint("FRAME: " + Frames[FrameIx]); });
        filterBtn = SideButton("Filter", 6, 82, 92, "FILTER", () => { FilterIx = (FilterIx + 1) % Filters.Length; ApplyFilter(); Hint("FILTER: " + Filters[FilterIx].name); });
        SideButton("Words", 6, 118, 92, "WORDS", OpenCaption);
        Tag("FRAME", 6, 34); Tag("FILTER", 6, 70); Tag("CAPTION", 6, 106);

        // top middle: zoom
        var zr = PixelUI.Rect("Zoom", toolSafe, 0, 0, 74, 22);
        Corner(zr, 0.5f, 1f, 0, -6);
        PixelUI.Button("Out", zr, 0, 0, 22, 22, "-", () => Zoom(-1));
        zoomLabel = PixelUI.Label("Z", zr, 22, 6, 30, 10, "1X", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        Shadow(zoomLabel);
        PixelUI.Button("In", zr, 52, 0, 22, 22, "+", () => Zoom(+1));

        // right: album, snap, cheese, freeze
        var album = PixelUI.Button("Album", toolSafe, 0, 0, 62, 22, "ALBUM", OpenAlbum);
        Corner((RectTransform)album.transform, 1, 1, -6, -6);
        var snap = PixelUI.Button("Snap", toolSafe, 0, 0, 54, 40, "SNAP", Snap);
        Corner((RectTransform)snap.transform, 1, 0.5f, -6, 0);
        GoldPrimaryButton.Apply(snap, true, PixelUI.BG_BTN, PixelUI.LINE, PixelUI.TEXT);   // the main action: the standard gold button
        var cheese = PixelUI.Button("Cheese", toolSafe, 0, 0, 78, 22, "SAY CHEESE", SayCheese);
        Corner((RectTransform)cheese.transform, 1, 0, -6, 34);
        var fz = PixelUI.Button("Freeze", toolSafe, 0, 0, 78, 22, "FREEZE", () => SetFrozen(!frozen));
        Corner((RectTransform)fz.transform, 1, 0, -6, 6);
        freezeBtn = fz.GetComponentInChildren<Text>();

        hint = PixelUI.Label("Hint", toolSafe, 0, 0, 10, 10, "", PixelUI.TEXT, PixelUI.FONT, TextAnchor.LowerCenter);
        var hr = hint.rectTransform; hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(1, 0); hr.pivot = new Vector2(0.5f, 0);
        hr.offsetMin = new Vector2(110, 32); hr.offsetMax = new Vector2(-92, 46);
        Shadow(hint);

        flash = TankMenuStyle.Stretch("Flash", toolCanvas.transform).gameObject.AddComponent<Image>();
        flash.color = Color.clear; flash.raycastTarget = false;
    }

    Text SideButton(string name, float x, float y, float w, string label, Action onClick)
    {
        var b = PixelUI.Button(name, toolSafe, x, y, w, PixelUI.BTN_H, label, onClick);
        return b.GetComponentInChildren<Text>();
    }

    void Tag(string s, float x, float y)
    {
        var t = PixelUI.Label("Tag" + s, toolSafe, x + 2, y - 1, 90, 8, s, PixelUI.MUTED, PixelUI.FONT);
        Shadow(t);
    }

    static void Shadow(Text t) { var s = t.gameObject.AddComponent<Outline>(); s.effectColor = new Color(0, 0, 0, 0.8f); s.effectDistance = new Vector2(1, -1); }

    void Hint(string s) { if (hint == null) return; hint.text = s; hintFor = 2.6f; }

    void SetFrozen(bool on)
    {
        if (on == frozen) return;
        frozen = on;
        if (on) { savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f; Time.timeScale = 0f; }
        else Time.timeScale = savedTimeScale;
        if (freezeBtn != null)
        {
            freezeBtn.text = on ? "UNFREEZE" : "FREEZE";
            freezeBtn.color = on ? FinpalsUITheme.Current.Seafoam : PixelUI.TEXT;
        }
        Hint(on ? "TIME STOPPED - LINE UP YOUR SHOT" : "SWIMMING AGAIN");
    }

    void SayCheese()
    {
        if (frozen) SetFrozen(false);
        var g = FishGreeting.Instance;
        if (g != null) g.Greet();
        if (g != null && g.Active) { Hint("SAY CHEESE!"); return; }
        // nobody came: say why (only fish that trust you pose, and not while hungry or sleepy)
        int trusting = 0, hungry = 0, sleepy = 0;
        foreach (var f in FishController.All)
        {
            if (f == null || f.State == null || g == null || f.State.trust < g.someTrust) continue;
            trusting++;
            if (f.State.hunger >= f.hungerToEat) hungry++; else if (f.IsSleepy) sleepy++;
        }
        Hint(trusting == 0 ? "NO ONE TRUSTS YOU ENOUGH TO POSE YET" : hungry > 0 ? "TOO HUNGRY TO POSE - FEED THEM FIRST"
            : sleepy > 0 ? "TOO SLEEPY TO POSE RIGHT NOW" : "BUSY RIGHT NOW - TRY AGAIN IN A MOMENT");
    }

    // ---- snap --------------------------------------------------------------------------------
    public void Snap()
    {
        if (!active || busy) return;
        if (PhotoFiles().Count >= MAX_PHOTOS) { Hint("ALBUM FULL - DELETE A FEW PHOTOS FIRST"); return; }
        string path = Capture();
        if (path == null) { Hint("COULDN'T SAVE THE PHOTO"); return; }
        PlayerPrefs.SetInt(K_SNAPS, SnapsTaken + 1);
        flashA = 1f; flash.color = Color.white;
        AudioManager.Instance?.PlaySfx(Shutter());
        ShowPolaroid(path);
        Snapped?.Invoke(path);
    }

    // Renders the picture canvas (picture + tint + frame + caption, no buttons) at screen size and saves it.
    string Capture()
    {
        busy = true;
        RenderTexture outRT = null, small = null, prev = RenderTexture.active;
        GameObject camGo = null;
        Texture2D tex = null, thumb = null;
        try
        {
            int w = view.width, h = view.height;
            outRT = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            camGo = new GameObject("PhotoCaptureCam");
            camGo.transform.position = new Vector3(0, -40000, -10);
            var cc = camGo.AddComponent<Camera>();
            cc.enabled = false; cc.orthographic = true; cc.clearFlags = CameraClearFlags.SolidColor; cc.backgroundColor = Color.black;
            cc.cullingMask = 1 << 5; cc.nearClipPlane = 0.1f; cc.farClipPlane = 50f; cc.targetTexture = outRT;
            SetLayer(viewCanvas.transform, 5);
            viewCanvas.renderMode = RenderMode.ScreenSpaceCamera; viewCanvas.worldCamera = cc; viewCanvas.planeDistance = 5f;
            Canvas.ForceUpdateCanvases();
            cc.Render();
            RenderTexture.active = outRT;
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(false);

            // THE REEF only takes preset captions: keep a second copy without the typed words/date,
            // shrunk to the tank's own pixel grid (small to upload, every art pixel one pixel).
            // Rendered in the same camera pass (switching the canvas mode twice in a frame hides the toolbar).
            var words = new List<GameObject>();
            foreach (Transform c in frameRoot) if (c.gameObject.activeSelf && (c.name == "Caption" || c.name == "Plank")) words.Add(c.gameObject);
            if (words.Count > 0)
            {
                foreach (var g in words) g.SetActive(false);
                Canvas.ForceUpdateCanvases();
                cc.Render();
                foreach (var g in words) g.SetActive(true);
                var clean = new Texture2D(w, h, TextureFormat.RGB24, false);
                RenderTexture.active = outRT;
                clean.ReadPixels(new Rect(0, 0, w, h), 0, 0); clean.Apply(false);
                ReefPng = FinpalsOnline.ToPixelGrid(clean);
                Destroy(clean);
            }
            else ReefPng = FinpalsOnline.ToPixelGrid(tex);
            viewCanvas.renderMode = RenderMode.ScreenSpaceOverlay; viewCanvas.worldCamera = null;
            int tw = Mathf.Max(1, w / 4), th = Mathf.Max(1, h / 4);
            small = RenderTexture.GetTemporary(tw, th, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            small.filterMode = FilterMode.Bilinear;
            Graphics.Blit(outRT, small);
            RenderTexture.active = small;
            thumb = new Texture2D(tw, th, TextureFormat.RGB24, false);
            thumb.ReadPixels(new Rect(0, 0, tw, th), 0, 0); thumb.Apply(false);
            RenderTexture.active = prev;

            Directory.CreateDirectory(ThumbFolder);
            string name = "FINPALS_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string file = name + ".png"; int n = 2;
            while (File.Exists(Path.Combine(Folder, file))) file = name + "_" + (n++) + ".png";
            string path = Path.Combine(Folder, file);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(ThumbFolder, file), thumb.EncodeToPNG());
            return path;
        }
        catch (Exception e) { Debug.LogWarning("[PhotoMode] capture failed: " + e.Message); return null; }
        finally
        {
            RenderTexture.active = prev;
            if (viewCanvas != null && viewCanvas.renderMode != RenderMode.ScreenSpaceOverlay) { viewCanvas.renderMode = RenderMode.ScreenSpaceOverlay; viewCanvas.worldCamera = null; }
            // switching the picture canvas to camera mode and back drops the toolbar canvas out of
            // the overlay draw list until it's re-enabled (the buttons vanished after every snap)
            if (toolCanvas != null) { toolCanvas.enabled = false; toolCanvas.enabled = true; }
            if (outRT != null) RenderTexture.ReleaseTemporary(outRT);
            if (small != null) RenderTexture.ReleaseTemporary(small);
            if (camGo != null) Destroy(camGo);
            if (tex != null) Destroy(tex);
            if (thumb != null) Destroy(thumb);
            busy = false;
        }
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayer(c, layer);
    }

    // a quick two-click shutter, made once
    AudioClip Shutter()
    {
        if (shutter != null) return shutter;
        const int SR = 44100; int n = (int)(SR * 0.14f);
        var d = new float[n]; var rng = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float e1 = t < 0.03f ? Mathf.Exp(-t * 260f) : 0f;
            float e2 = t >= 0.065f ? Mathf.Exp(-(t - 0.065f) * 200f) : 0f;
            float noise = (float)(rng.NextDouble() * 2 - 1);
            d[i] = noise * (e1 * 0.55f + e2 * 0.4f) + Mathf.Sin(2 * Mathf.PI * 1700f * t) * e1 * 0.25f;
        }
        shutter = AudioClip.Create("photo_shutter", n, 1, SR, false);
        shutter.SetData(d, 0);
        return shutter;
    }

    // the new photo pops up at the bottom for a moment, with SHARE
    void ShowPolaroid(string path)
    {
        DestroyPolaroid();
        var tex = LoadTexture(ThumbPath(path));
        if (tex == null) return;
        float w = 96, h = Mathf.Round(w * tex.height / Mathf.Max(1, tex.width));
        polaroid = PixelUI.Rect("Polaroid", toolSafe, 0, 0, w + 8, h + 40);
        polaroid.anchorMin = polaroid.anchorMax = polaroid.pivot = new Vector2(0.5f, 0f);
        PixelUI.Box("Back", polaroid, 0, 0, w + 8, h + 40, PixelUI.BG, FinpalsUITheme.Current.Gold);
        var ri = PixelUI.Rect("Pic", polaroid, 4, 4, w, h).gameObject.AddComponent<RawImage>();
        ri.texture = tex; ri.raycastTarget = false;
        PixelUI.Label("Saved", polaroid, 0, h + 7, w + 8, 9, "SAVED TO ALBUM", FinpalsUITheme.Current.Gold, PixelUI.FONT, TextAnchor.UpperCenter);
        PixelUI.Button("Share", polaroid, 4, h + 18, (w - 4) * 0.5f, PixelUI.BTN_SMALL_H, "SHARE", () => Share(path));
        var reefPng = ReefPng;
        var reef = PixelUI.Button("Reef", polaroid, 4 + (w + 4) * 0.5f, h + 18, (w - 4) * 0.5f, PixelUI.BTN_SMALL_H, "REEF", () => { polaroidFor = 0.01f; ReefShare.Open(reefPng); });
        PixelUI.SetBoxColors(reef.GetComponent<Image>(), TankMenuStyle.Gold, TankMenuStyle.Gold);
        reef.transform.Find("label").GetComponent<Text>().color = TankMenuStyle.Navy;
        GoldPrimaryButton.Apply(reef, true, TankMenuStyle.Row, TankMenuStyle.Aqua, TankMenuStyle.Text);
        polaroid.gameObject.AddComponent<OwnedTexture>().tex = tex;
        polaroidFor = POLAROID_TIME;
        if (hint != null) { hint.text = ""; hintFor = 0f; }
    }

    void DestroyPolaroid() { if (polaroid != null) Destroy(polaroid.gameObject); polaroid = null; }

    void Share(string path)
    {
        if (PhotoShare.Share(path)) return;
        Hint(Application.isEditor ? "SHARING OPENS THE SHARE SHEET ON THE PHONE" : "SHARING ISN'T AVAILABLE HERE");
    }

    // ---- caption editor ----------------------------------------------------------------------
    void OpenCaption()
    {
        if (captionBox != null) return;
        captionBox = PixelUI.Rect("CaptionDialog", toolCanvas.transform, 0, 0, 10, 10);
        captionBox.anchorMin = Vector2.zero; captionBox.anchorMax = Vector2.one; captionBox.offsetMin = captionBox.offsetMax = Vector2.zero;
        var dim = captionBox.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, 0.55f); dim.raycastTarget = true;
        const float W = 220, H = 92;
        var panel = PixelUI.Rect("Panel", captionBox, 0, 0, W, H);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f); panel.anchoredPosition = new Vector2(0, 20);
        PixelUI.Box("Panel", panel, 0, 0, W, H, PixelUI.BG, PixelUI.LINE);
        PixelUI.Label("Title", panel, 0, 7, W, 9, "PHOTO CAPTION", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);

        var field = PixelUI.Box("Field", panel, 10, 22, W - 20, 20, FinpalsUITheme.Current.BackgroundRaised, PixelUI.LINE_DIM);
        var txt = PixelUI.Label("Text", field.transform, 5, 6, W - 30, 9, "", PixelUI.TEXT);
        var ph = PixelUI.Label("Placeholder", field.transform, 5, 6, W - 30, 9, "TYPE A CAPTION", PixelUI.MUTED);
        captionInput = field.gameObject.AddComponent<InputField>();
        captionInput.textComponent = txt; captionInput.placeholder = ph;
        captionInput.characterLimit = 24; captionInput.lineType = InputField.LineType.SingleLine;
        captionInput.onValidateInput = (s, i, ch) => char.ToUpperInvariant(ch);
        captionInput.text = CaptionText;
        captionInput.onValueChanged.AddListener(v => { CaptionText = v; BuildFrame(); });

        Text dateLabel = null;
        var date = PixelUI.Button("Date", panel, 10, 50, 100, PixelUI.BTN_H, ShowDate ? "DATE: ON" : "DATE: OFF", () =>
        {
            ShowDate = !ShowDate; dateLabel.text = ShowDate ? "DATE: ON" : "DATE: OFF"; BuildFrame();
        });
        dateLabel = date.GetComponentInChildren<Text>();
        PixelUI.Button("Done", panel, W - 90, 50, 80, PixelUI.BTN_H, "DONE", CloseCaption);
    }

    void CloseCaption()
    {
        if (captionBox == null) return;
        Destroy(captionBox.gameObject); captionBox = null; captionInput = null;
        PlayerPrefs.Save();
    }

    // ---- album -------------------------------------------------------------------------------
    int albumPage;
    readonly List<Texture2D> albumTex = new List<Texture2D>();
    RectTransform albumPanel;

    public static List<string> PhotoFiles()
    {
        var list = new List<string>();
        if (Directory.Exists(Folder)) list.AddRange(Directory.GetFiles(Folder, "*.png"));
        list.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b), Path.GetFileName(a)));     // newest first
        return list;
    }

    static string ThumbPath(string path) => Path.Combine(ThumbFolder, Path.GetFileName(path));

    static Texture2D LoadTexture(string path)
    {
        if (!File.Exists(path)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
        if (!t.LoadImage(File.ReadAllBytes(path), true)) { Destroy(t); return null; }
        t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    public void OpenAlbum()
    {
        if (albumCanvas != null) return;
        if (frozen) SetFrozen(false);
        albumCanvas = PixelUI.CreateCanvas("PhotoAlbumCanvas", 121);
        albumCanvas.transform.SetParent(transform, false);
        var dim = TankMenuStyle.Stretch("Dim", albumCanvas.transform).gameObject.AddComponent<Image>();
        dim.color = new Color(0, 0.02f, 0.06f, 0.78f); dim.raycastTarget = true;
        albumSafe = TankMenuStyle.Stretch("SafeArea", albumCanvas.transform);
        albumCanvas.gameObject.AddComponent<MenuSafeArea>().Bind(albumSafe);
        albumPage = 0;
        Canvas.ForceUpdateCanvases();
        ShowGrid();
    }

    void CloseAlbum()
    {
        ClearAlbumTextures();
        if (albumCanvas != null) Destroy(albumCanvas.gameObject);
        albumCanvas = null; albumPanel = null;
    }

    void ClearAlbumTextures() { foreach (var t in albumTex) if (t != null) Destroy(t); albumTex.Clear(); }

    // a fresh centred panel sized to the screen
    RectTransform NewPanel(out float W, out float H)
    {
        ClearAlbumTextures();
        if (albumPanel != null) Destroy(albumPanel.gameObject);
        var size = albumSafe.rect.size;
        W = Mathf.Floor(Mathf.Clamp(size.x - 16, 240, 400)); H = Mathf.Floor(Mathf.Clamp(size.y - 12, 180, 260));
        albumPanel = PixelUI.Rect("Album", albumSafe, 0, 0, W, H);
        albumPanel.anchorMin = albumPanel.anchorMax = albumPanel.pivot = new Vector2(0.5f, 0.5f);
        albumPanel.anchoredPosition = Vector2.zero;
        PixelUI.Box("Panel", albumPanel, 0, 0, W, H, PixelUI.BG, PixelUI.LINE);
        return albumPanel;
    }

    void ShowGrid()
    {
        float W, H;
        var p = NewPanel(out W, out H);
        var files = PhotoFiles();
        PixelUI.Label("Title", p, 0, 7, W, 9, "PHOTO ALBUM  (" + files.Count + ")", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        PixelUI.CloseButton(p, W, CloseAlbum);

        const int COLS = 3, ROWS = 2;
        int per = COLS * ROWS, pages = Mathf.Max(1, (files.Count + per - 1) / per);
        albumPage = Mathf.Clamp(albumPage, 0, pages - 1);
        float gx = 10, gy = 26, gw = W - 20, gh = H - 26 - 30;
        float cw = Mathf.Floor((gw - (COLS - 1) * 6) / COLS), ch = Mathf.Floor((gh - (ROWS - 1) * 6) / ROWS);

        if (files.Count == 0)
            PixelUI.Label("Empty", p, 0, H * 0.5f - 10, W, 9, "NO PHOTOS YET - TAP SNAP!", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);

        for (int i = 0; i < per; i++)
        {
            int ix = albumPage * per + i;
            if (ix >= files.Count) break;
            string path = files[ix];
            float x = gx + (i % COLS) * (cw + 6), y = gy + (i / COLS) * (ch + 6);
            var cell = PixelUI.Button("Photo" + i, p, x, y, cw, ch, "", () => ShowPhoto(path));
            var tex = LoadTexture(ThumbPath(path)) ?? LoadTexture(path);
            if (tex == null) continue;
            albumTex.Add(tex);
            Fit(cell.transform, tex, 3, 3, cw - 6, ch - 6);
        }

        if (pages > 1)
        {
            PixelUI.Arrow("Prev", p, W * 0.5f - 50, H - 15.5f, false, () => { albumPage = (albumPage + pages - 1) % pages; ShowGrid(); });
            PixelUI.Label("Page", p, 0, H - 20, W, 9, "PAGE " + (albumPage + 1) + " / " + pages, PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
            PixelUI.Arrow("Next", p, W * 0.5f + 50, H - 15.5f, true, () => { albumPage = (albumPage + 1) % pages; ShowGrid(); });
        }
        else if (files.Count > 0)
            PixelUI.Label("Tip", p, 0, H - 20, W, 9, "TAP A PHOTO TO SHARE IT", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
    }

    // a RawImage letterboxed inside the box (keeps the photo's shape)
    RawImage Fit(Transform parent, Texture2D tex, float x, float y, float w, float h)
    {
        float s = Mathf.Min(w / tex.width, h / tex.height);
        float iw = Mathf.Floor(tex.width * s), ih = Mathf.Floor(tex.height * s);
        var ri = PixelUI.Rect("Pic", parent, x + Mathf.Floor((w - iw) / 2), y + Mathf.Floor((h - ih) / 2), iw, ih).gameObject.AddComponent<RawImage>();
        ri.texture = tex; ri.raycastTarget = false;
        return ri;
    }

    void ShowPhoto(string path)
    {
        float W, H;
        var p = NewPanel(out W, out H);
        var tex = LoadTexture(path);
        if (tex != null) { albumTex.Add(tex); Fit(p, tex, 8, 8, W - 16, H - 16 - 30); }
        float by = H - 30;
        PixelUI.Button("Back", p, 8, by, 64, PixelUI.BTN_H, "BACK", ShowGrid);
        var share = PixelUI.Button("Share", p, W * 0.5f - 40, by, 80, PixelUI.BTN_H, "SHARE", () => Share(path));
        GoldPrimaryButton.Apply(share, true, PixelUI.BG_BTN, PixelUI.LINE, PixelUI.TEXT);
        PixelUI.Button("Delete", p, W - 72, by, 64, PixelUI.BTN_H, "DELETE", () => ConfirmDelete(path));
    }

    void ConfirmDelete(string path)
    {
        var box = PixelUI.Rect("Confirm", albumPanel, 0, 0, 10, 10);
        box.anchorMin = Vector2.zero; box.anchorMax = Vector2.one; box.offsetMin = box.offsetMax = Vector2.zero;
        var dim = box.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, 0.6f); dim.raycastTarget = true;
        const float W = 200, H = 70;
        var q = PixelUI.Rect("Q", box, 0, 0, W, H);
        q.anchorMin = q.anchorMax = q.pivot = new Vector2(0.5f, 0.5f); q.anchoredPosition = Vector2.zero;
        PixelUI.Box("Panel", q, 0, 0, W, H, PixelUI.BG, PixelUI.LINE);
        PixelUI.Label("Ask", q, 0, 9, W, 9, "DELETE THIS PHOTO?", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        PixelUI.Label("Warn", q, 0, 22, W, 9, "IT CAN'T BE UNDONE", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        PixelUI.Button("No", q, 12, 40, 80, PixelUI.BTN_H, "KEEP", () => Destroy(box.gameObject));
        PixelUI.Button("Yes", q, W - 92, 40, 80, PixelUI.BTN_H, "DELETE", () => { DeletePhoto(path); ShowGrid(); });
    }

    public static void DeletePhoto(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
            string t = ThumbPath(path);
            if (File.Exists(t)) File.Delete(t);
        }
        catch (Exception e) { Debug.LogWarning("[PhotoMode] delete failed: " + e.Message); }
    }
}

// drags on the picture pan the zoomed view
public class PhotoDrag : MonoBehaviour, IDragHandler
{
    public PhotoMode owner;
    public void OnDrag(PointerEventData e) { if (owner != null && Input.touchCount < 2) owner.Pan(e.delta); }
}

// destroys a runtime texture along with the UI that shows it
public class OwnedTexture : MonoBehaviour
{
    public Texture2D tex;
    void OnDestroy() { if (tex != null) Destroy(tex); }
}
