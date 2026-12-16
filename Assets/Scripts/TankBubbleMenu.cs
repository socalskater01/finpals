using UnityEngine;
using UnityEngine.UI;

// The one button on the tank: a little BUBBLE in the top-right corner that bobs and drifts. Leave the
// tank alone for a few seconds and it fades almost away (any tap brings it back). Tap it and it
// pops - out spill the tools in one column: FOOD (the food jar: pick which food you drop), TANKSHOT
// (photo mode), FRIENDS, REEF (everyone's shared photos) and DIVES (who's out diving).
// Hidden while a menu, shop or photo mode is open. Added by EconomyHub (tank only).
public class TankBubbleMenu : MonoBehaviour
{
    const float HIT = 34, ART = 28;
    const float IDLE = 5f, FADE = 1.2f, MIN_ALPHA = 0.14f;     // fades to almost invisible after 5 s untouched
    const float TRAY_TIME = 6f;
    // the tool column: 25px buttons (21px icons = the 28px art at 3/4, whole pixels on phones), 4px apart
    const float TOOL = 25, TOOL_ART = 21, TOOL_GAP = 4, PITCH = TOOL + TOOL_GAP, LABEL_W = 84;   // fits EXPEDITIONS
    static readonly Vector2 HOME = new Vector2(-8f, -8f);       // from the safe area's top-right corner

    public static TankBubbleMenu Instance { get; private set; }

    Canvas canvas;
    RectTransform safe, bubble, art, tray;
    CanvasGroup bubbleGroup;
    RectTransform[] bits = new RectTransform[6];
    Vector2[] bitVel = new Vector2[6];
    float idle, trayFor, popT = -1f, reformT = -1f, trayT;
    int openedFrame;
    bool foodWasOpen;

    public bool TrayOpen => tray != null && tray.gameObject.activeSelf;

    void Awake() { Instance = this; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Start()
    {
        canvas = PixelUI.CreateCanvas("BubbleMenuCanvas", 90);          // under the menus (100) and shops
        canvas.transform.SetParent(transform, false);
        safe = TankMenuStyle.Stretch("SafeArea", canvas.transform);
        canvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);

        // the bubble: a clear touch target with the bobbing art inside
        bubble = PixelUI.Rect("Bubble", safe, 0, 0, HIT, HIT);
        Corner(bubble, 1, 1, HOME);
        var hit = bubble.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
        var b = bubble.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
        b.onClick.AddListener(Open);
        var img = PixelUI.Icon("Art", bubble, 3, 3, PixelUI.UISprite("hud_bubble"), Color.white);
        img.rectTransform.sizeDelta = new Vector2(ART, ART); img.raycastTarget = false;
        art = img.rectTransform;
        art.pivot = new Vector2(0.5f, 0.5f);
        bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();

        // pop droplets
        for (int i = 0; i < bits.Length; i++)
        {
            var f = PixelUI.Fill("PopBit", safe, 0, 0, 2, 2, new Color(0.85f, 0.96f, 1f, 1f));
            bits[i] = f.rectTransform;
            bits[i].anchorMin = bits[i].anchorMax = new Vector2(1, 1); bits[i].pivot = new Vector2(0.5f, 0.5f);
            f.gameObject.SetActive(false);
        }

        // the tools that spill out: one even column down from the corner, each name to its left
        tray = PixelUI.Rect("Tools", safe, 0, 0, LABEL_W + TOOL, PITCH * 6 - TOOL_GAP);
        Corner(tray, 1, 1, HOME);
        Tool(0, "FOOD", "food_jar", OpenFood);                  // by the corner: its tray opens there
        Tool(1, "TANKSHOT", "photo_camera", OpenCamera);
        Tool(2, "FRIENDS", "friends_fish", OpenFriends);
        Tool(3, "REEF", "reef_coral", OpenReef);
        Tool(4, "EXPEDITIONS", "dive_helmet", OpenDives);            // who's out diving, slots, sea glass, the treasure map
        Tool(5, "GUESTS", "guestbook", OpenGuests);                  // the TIDE GUESTBOOK: wild guests you've met + what they like
        tray.gameObject.SetActive(false);

    }

    static void Corner(RectTransform rt, float ax, float ay, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, ay);
        rt.anchoredPosition = pos;
    }

    void Tool(int row, string label, string icon, System.Action onClick)
    {
        float x = LABEL_W, y = row * PITCH;
        var t = PixelUI.Button("Tool_" + label, tray, x, y, TOOL, TOOL, "", onClick);
        float pad = (TOOL - TOOL_ART) * 0.5f;
        var ic = PixelUI.Icon("Icon", t.transform, pad, pad, PixelUI.UISprite(icon), Color.white);
        ic.rectTransform.sizeDelta = new Vector2(TOOL_ART, TOOL_ART); ic.raycastTarget = false;
        var l = PixelUI.Label("Label", tray, 0, y, LABEL_W - 4, TOOL, label, PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleRight);
        l.raycastTarget = false;
        var o = l.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(1, -1);
    }

    bool Hidden()
    {
        var cards = FishCardController.Instance;
        return EconomyHub.TankBusy || (cards != null && cards.MenuOpen) || OliveShopUI.IsOpenNow;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        bool hide = Hidden();
        if (safe.gameObject.activeSelf == hide) safe.gameObject.SetActive(!hide);
        if (hide) { if (TrayOpen) CloseTray(false); return; }

        bool touched = Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);
        idle = touched ? 0f : idle + dt;

        if (TrayOpen)
        {
            trayFor -= dt;
            bool outside = touched && Time.frameCount > openedFrame
                           && !RectTransformUtility.RectangleContainsScreenPoint(tray, Input.mousePosition, null);
            if (trayFor <= 0f || outside) CloseTray(true);
            else
            {
                trayT = Mathf.Min(1f, trayT + dt / 0.14f);
                float s = Mathf.Lerp(0.6f, 1f, 1f - (1f - trayT) * (1f - trayT));
                tray.localScale = new Vector3(s, s, 1f);
            }
        }

        // the food tray covers the bubble's corner: the bubble steps aside and re-forms after
        var jar = FoodJarUI.Instance;
        bool foodOpen = jar != null && jar.TrayOpen;
        if (foodWasOpen && !foodOpen && !TrayOpen) reformT = 0f;
        foodWasOpen = foodOpen;

        // bob and drift, in whole pixels so the art stays crisp
        float dy = Mathf.Round(Mathf.Sin(now * 1.3f) * 1.6f);
        float dx = Mathf.Round(Mathf.Sin(now * 0.47f + 1f) * 1.2f);
        art.anchoredPosition = new Vector2(3f + ART * 0.5f + dx, -3f - ART * 0.5f + dy);

        float a = idle < IDLE ? 1f : Mathf.Lerp(1f, MIN_ALPHA, (idle - IDLE) / FADE);
        float scale = 1f;
        if (popT >= 0f)
        {
            popT += dt;
            float k = Mathf.Clamp01(popT / 0.16f);
            scale = Mathf.Lerp(1f, 1.4f, k); a *= 1f - k;
            for (int i = 0; i < bits.Length; i++)
            {
                bits[i].gameObject.SetActive(popT < 0.32f);
                bits[i].anchoredPosition += bitVel[i] * dt;
                bitVel[i] *= 1f - 4f * dt;
            }
            if (popT >= 0.32f) popT = -1f;
        }
        else if (TrayOpen || foodOpen) a = 0f;
        else if (reformT >= 0f)
        {
            reformT += dt;
            float k = Mathf.Clamp01(reformT / 0.25f);
            scale = Mathf.Lerp(0.3f, 1f, k); a *= k;
            if (k >= 1f) reformT = -1f;
        }
        art.localScale = new Vector3(scale, scale, 1f);
        bubbleGroup.alpha = a;
        bubbleGroup.blocksRaycasts = !TrayOpen && !foodOpen;
    }

    public void Open()
    {
        if (TrayOpen) return;
        FoodJarUI.Instance?.CloseTray();
        AudioManager.Instance?.PlayBubble();
        popT = 0f; reformT = -1f; idle = 0f;
        Vector2 c = HOME + new Vector2(-HIT * 0.5f, -HIT * 0.5f);
        for (int i = 0; i < bits.Length; i++)
        {
            float ang = (i / (float)bits.Length) * Mathf.PI * 2f + 0.3f;
            bits[i].anchoredPosition = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 9f;
            bitVel[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 70f;
        }
        tray.gameObject.SetActive(true);
        tray.localScale = new Vector3(0.6f, 0.6f, 1f); trayT = 0f;
        trayFor = TRAY_TIME;
        openedFrame = Time.frameCount;
    }

    void CloseTray(bool reform)
    {
        tray.gameObject.SetActive(false);
        if (reform) reformT = 0f;
    }

    void OpenFood()
    {
        CloseTray(false);
        FoodJarUI.Instance?.OpenTray(new Vector2(1f, 1f), HOME);
    }

    void OpenReef() { CloseTray(true); ReefUI.Open(); }

    void OpenFriends() { CloseTray(true); FriendsUI.Open(); }

    void OpenDives() { CloseTray(true); DivesUI.Open(); }

    void OpenGuests() { CloseTray(true); GuestbookUI.Open(); }

    void OpenCamera()
    {
        CloseTray(true);
        PhotoMode.Instance?.Enter();
    }
}
