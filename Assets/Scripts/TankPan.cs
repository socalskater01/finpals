using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

// The camera over the two-screen tank (TankSpace). Swipe with TWO fingers to slide the view: it
// follows the fingers, glides on when you let go and slows to a stop anywhere (free scrolling),
// with a soft bounce at the two ends. One finger keeps doing what it always did (feeding, tapping
// fish, dragging decor). In the editor: mouse wheel / trackpad, or the arrow keys.
//
// It also makes the rest of the tank two screens wide:
//  - every fish's swim area is the WHOLE tank, so fish wander across, swimming off one side of
//    the screen and on into the other half while you watch. (The frozen FishController measures
//    its area from the camera once, as it starts; this widens those numbers from outside.)
//  - the depth specks drift through both halves, and the lagoon backdrop carries on into the
//    right half as its mirror image, meeting the original exactly at the join.
// Two tiny dots at the bottom show which half you're on while you slide, then fade away.
// Added to the tank camera by EconomyHub (tank scene only).
[DefaultExecutionOrder(-50)]
public class TankPan : MonoBehaviour
{
    public static TankPan Instance { get; private set; }
    public Camera Cam { get; private set; }

    // a two-finger swipe started and not every finger has lifted yet: one-finger gestures stand down
    public static bool TwoFinger { get; private set; }
    public static bool Moving => Instance != null && (Instance.dragging || Mathf.Abs(Instance.vel) > 0.05f);

    const string K_VIEW = "pf_tank_view_x";            // where you were looking, kept between sessions
    const float FRICTION = 3.2f, MAX_SPEED = 40f, PPU = 32f;

    float x, vel, prevAvg, dotsAlpha, dotsHold;
    bool dragging;

    void Awake()
    {
        Instance = this;
        Cam = GetComponent<Camera>();
        x = Mathf.Clamp(PlayerPrefs.GetFloat(K_VIEW, TankSpace.HOME_X), TankSpace.CamMinX, TankSpace.CamMaxX);
        Apply();
    }

    void OnDestroy()
    {
        if (Instance == this) { Remember(); Instance = null; }
        if (dotsCanvas != null) Destroy(dotsCanvas.gameObject);
    }

    void OnApplicationPause(bool p) { if (p) Remember(); }
    void OnApplicationQuit() { Remember(); }
    void Remember() { PlayerPrefs.SetFloat(K_VIEW, x); }

    void Start()
    {
        WidenBackdrop();
        WidenSpecks();
    }

    // ---- sliding ----------------------------------------------------------------------------------
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        int touches = Input.touchCount;
        if (touches >= 2) TwoFinger = true;
        else if (touches == 0 && !Input.GetMouseButton(0)) TwoFinger = false;

        bool busy = EconomyHub.TankBusy;
        float lo = TankSpace.CamMinX, hi = TankSpace.CamMaxX;
        float worldPerPixel = TankSpace.ScreenWidth / Mathf.Max(1, Screen.width);

        if (!busy && touches >= 2)
        {
            float avg = (Input.GetTouch(0).position.x + Input.GetTouch(1).position.x) * 0.5f;
            if (dragging)
            {
                float dx = (avg - prevAvg) * worldPerPixel;
                float over = x < lo ? lo - x : x > hi ? x - hi : 0f;
                x -= dx / (1f + over * 2f);                  // past an end it gets heavy (rubber band)
                vel = Mathf.Lerp(vel, -dx / Mathf.Max(dt, 1e-4f), 0.4f);
            }
            dragging = true;
            prevAvg = avg;
            dotsHold = 1f;
        }
        else
        {
            dragging = false;
            if (!busy)
            {
                // editor / desktop: wheel or trackpad, and the arrow keys
                Vector2 wheel = Input.mouseScrollDelta;
                if (Mathf.Abs(wheel.x) + Mathf.Abs(wheel.y) > 0.01f) { x += (wheel.x - wheel.y) * 1.5f; vel = 0f; dotsHold = 1f; }
                float keys = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                if (keys != 0f) { vel = keys * TankSpace.ScreenWidth * 1.3f; dotsHold = 1f; }
            }
            vel = Mathf.Clamp(vel, -MAX_SPEED, MAX_SPEED);
            x += vel * dt;
            vel *= Mathf.Exp(-FRICTION * dt);
            if (Mathf.Abs(vel) < 0.02f) vel = 0f;
            // soft ends: glide back inside
            if (x < lo) { x = Mathf.Lerp(x, lo, 1f - Mathf.Exp(-10f * dt)); if (vel < 0f) vel *= 0.5f; if (lo - x < 0.002f) x = lo; }
            if (x > hi) { x = Mathf.Lerp(x, hi, 1f - Mathf.Exp(-10f * dt)); if (vel > 0f) vel *= 0.5f; if (x - hi < 0.002f) x = hi; }
            if (Moving) dotsHold = 1f;
        }
        Apply();
        Dots(dt);
    }

    void Apply()
    {
        var p = transform.position;
        p.x = Mathf.Round(x * PPU) / PPU;                   // whole game pixels: the art stays crisp
        transform.position = p;
    }

    // Jump straight to a spot (no glide) — e.g. to look at something in the other half.
    public void LookAt(float worldX, bool glide = true)
    {
        float target = Mathf.Clamp(worldX, TankSpace.CamMinX, TankSpace.CamMaxX);
        if (!glide) { x = target; vel = 0f; Apply(); return; }
        vel = (target - x) * FRICTION;                      // a glide that comes to rest right there
    }

    // ---- the whole tank for the fish ---------------------------------------------------------------
    static FieldInfo fMinX, fMaxX, fReady;

    void LateUpdate()
    {
        SyncBackdrop();
        if (fMinX == null)
        {
            var t = typeof(FishController);
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            fMinX = t.GetField("minX", F); fMaxX = t.GetField("maxX", F); fReady = t.GetField("boundsReady", F);
            if (fMinX == null || fMaxX == null || fReady == null) { Debug.LogWarning("[TankPan] FishController bounds not found"); enabled = false; return; }
        }
        const float MARGIN = 0.6f;                          // the same margin FishController keeps from the walls
        float want0 = TankSpace.Left + MARGIN, want1 = TankSpace.Right - MARGIN;
        foreach (var f in FishController.All)
        {
            if (f == null) continue;
            if (!(bool)fReady.GetValue(f)) continue;        // it measures itself as it starts; widen after that
            if (Mathf.Abs((float)fMaxX.GetValue(f) - want1) < 0.001f && Mathf.Abs((float)fMinX.GetValue(f) - want0) < 0.001f) continue;
            fMinX.SetValue(f, want0);
            fMaxX.SetValue(f, want1);
        }
    }

    // ---- the backdrop and specks carry on into the right half --------------------------------------
    SpriteRenderer bgLeft, bgRight;
    MaterialPropertyBlock bgBlock;

    // the water settings (murk, caustics, speed — WaterFX) live in the backdrop's property block: share them
    void SyncBackdrop()
    {
        if (bgLeft == null || bgRight == null) return;
        if (bgBlock == null) bgBlock = new MaterialPropertyBlock();
        bgLeft.GetPropertyBlock(bgBlock);
        bgBlock.SetTexture("_MainTex", bgRight.sprite.texture);
        bgRight.SetPropertyBlock(bgBlock);
        bgRight.color = bgLeft.color;
    }

    void WidenBackdrop()
    {
        var bg = GameObject.Find("TankBackground");
        var src = bg != null ? bg.transform.Find("Static") : null;
        var sr = src != null ? src.GetComponent<SpriteRenderer>() : null;
        if (sr == null || sr.sprite == null || bg.transform.Find("Static (right half)") != null) return;
        // The right half is the lagoon picture mirrored, starting exactly at the join, so the two
        // meet pixel for pixel (a mirror always matches itself along the fold).
        float join = TankSpace.Left + TankSpace.ScreenWidth;                  // world x of the seam
        var s = sr.sprite;
        float ppu = s.pixelsPerUnit;
        float leftEdge = src.position.x - s.pivot.x / ppu;                    // world x of the picture's left edge
        float seamPx = Mathf.Round((join - leftEdge) * ppu);                  // the seam, in picture pixels
        var rect = new Rect(s.rect.x, s.rect.y, Mathf.Clamp(seamPx, 1f, s.rect.width), s.rect.height);
        // the original stops at the seam (it used to run a little past it), so the two never overlap
        var cropped = Sprite.Create(s.texture, rect, new Vector2(s.pivot.x / rect.width, s.pivot.y / s.rect.height), ppu, 0, SpriteMeshType.FullRect);
        cropped.name = s.name + "_left";
        sr.sprite = cropped;
        var mirror = Sprite.Create(s.texture, rect, new Vector2(1f, s.pivot.y / s.rect.height), ppu, 0, SpriteMeshType.FullRect);
        mirror.name = s.name + "_mirror";
        var go = new GameObject("Static (right half)");
        go.transform.SetParent(bg.transform, false);
        go.transform.position = new Vector3(join, src.position.y, src.position.z);
        var m = go.AddComponent<SpriteRenderer>();
        m.sprite = mirror; m.flipX = true;                 // pivot on its right edge, flipped: spans [join, join + width]
        m.sharedMaterial = sr.sharedMaterial;
        m.sortingLayerID = sr.sortingLayerID; m.sortingOrder = sr.sortingOrder;
        m.color = sr.color;
        go.transform.localScale = src.localScale;
        bgLeft = sr; bgRight = m;
    }

    void WidenSpecks()
    {
        float w = TankSpace.Width + 2f;
        var d = DepthFX.Instance;
        if (d != null) { Widen(d.farSpecks, w); Widen(d.nearSpecks, w); }
        var water = GameObject.Find("Water");
        var specks = water != null ? water.transform.Find("Specks") : null;
        if (specks != null) Widen(specks.GetComponent<ParticleSystem>(), w);
    }

    static void Widen(ParticleSystem ps, float width)
    {
        if (ps == null) return;
        var sh = ps.shape;
        var sc = sh.scale;
        if (sc.x >= width - 0.01f) return;
        float k = width / Mathf.Max(0.01f, sc.x);
        sc.x = width; sh.scale = sc;
        var p = sh.position; p.x += TankSpace.CenterX - ps.transform.position.x; sh.position = p;   // centred on the whole tank
        var main = ps.main; main.maxParticles = Mathf.RoundToInt(main.maxParticles * k);
        var em = ps.emission; em.rateOverTimeMultiplier *= k;
    }

    // ---- which-half dots --------------------------------------------------------------------------
    Canvas dotsCanvas;
    Image[] dots;
    CanvasGroup dotsGroup;

    void Dots(float dt)
    {
        if (dotsCanvas == null)
        {
            dotsCanvas = PixelUI.CreateCanvas("TankPanDots", 85);
            var safe = TankMenuStyle.Stretch("SafeArea", dotsCanvas.transform);
            dotsCanvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);
            var row = PixelUI.Rect("Dots", safe, 0, 0, 14, 4);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0f);
            row.anchoredPosition = new Vector2(0f, 5f);
            dotsGroup = row.gameObject.AddComponent<CanvasGroup>();
            dotsGroup.blocksRaycasts = false; dotsGroup.interactable = false;
            dots = new Image[TankSpace.Halves];
            for (int i = 0; i < dots.Length; i++) dots[i] = PixelUI.Fill("Dot" + i, row, i * 10, 0, 4, 4, Color.white);
        }
        dotsHold -= dt;
        dotsAlpha = Mathf.MoveTowards(dotsAlpha, dotsHold > 0f ? 0.9f : 0f, dt * (dotsHold > 0f ? 6f : 1.5f));
        dotsGroup.alpha = EconomyHub.TankBusy ? 0f : dotsAlpha;
        if (dotsAlpha <= 0.001f) return;
        float t = Mathf.InverseLerp(TankSpace.CamMinX, TankSpace.CamMaxX, x) * (dots.Length - 1);
        for (int i = 0; i < dots.Length; i++)
        {
            float on = 1f - Mathf.Clamp01(Mathf.Abs(t - i));
            dots[i].color = Color.Lerp(new Color(1f, 1f, 1f, 0.35f), Color.white, on);
        }
    }

    // ---- pictures of any part of the tank ----------------------------------------------------------
    // Renders the camera centred on camX into rt, without the screen ever showing it (everything that
    // follows the camera is moved there for the shot and straight back).
    public static void RenderAt(Camera cam, float camX, RenderTexture rt)
    {
        var old = cam.transform.position;
        var prevTarget = cam.targetTexture;
        try
        {
            cam.transform.position = new Vector3(Mathf.Round(camX * PPU) / PPU, old.y, old.z);
            CameraFollowers.Refit(cam);
            cam.targetTexture = rt;
            cam.Render();
        }
        finally
        {
            cam.targetTexture = prevTarget;
            cam.transform.position = old;
            CameraFollowers.Refit(cam);
        }
    }
}

// Things drawn over exactly what the camera sees (water tint, lens, light shafts, aura looks) put
// themselves on the camera every frame. For a picture of another part of the tank they need moving
// with the camera at once, so they register here.
public static class CameraFollowers
{
    static readonly List<Transform> roots = new List<Transform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { roots.Clear(); }

    public static void Add(Transform t) { if (t != null && !roots.Contains(t)) roots.Add(t); }

    public static void Refit(Camera cam)
    {
        var c = cam.transform.position;
        for (int i = roots.Count - 1; i >= 0; i--)
        {
            if (roots[i] == null) { roots.RemoveAt(i); continue; }
            var p = roots[i].position; roots[i].position = new Vector3(c.x, c.y, p.z);
        }
    }
}
