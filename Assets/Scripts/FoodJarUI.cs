using UnityEngine;
using UnityEngine.UI;

// The FOOD JAR tray: every food you have (everyday flakes + any packs from OLIVE, with how many are
// left); tap one to switch to it. There's no jar button on the tank any more - the tray is opened
// from the corner bubble (TankBubbleMenu -> FOOD). It folds away by itself after a few seconds, when you pick a food, or when
// you tap somewhere else. Hidden while a menu or shop is open. Added by EconomyHub (tank only).
public class FoodJarUI : MonoBehaviour
{
    public static FoodJarUI Instance { get; private set; }

    const float SLOT_W = 34, SLOT_H = 44, GAP = 3;

    Canvas canvas;
    RectTransform safe, tray;
    Text trayName;
    float trayOpenFor;
    int openedFrame;
    Vector2 trayAnchor = new Vector2(1f, 1f), trayPos = new Vector2(-6f, -6f);

    public bool TrayOpen => tray != null && tray.gameObject.activeSelf;

    void Awake() { Instance = this; }

    void Start()
    {
        canvas = PixelUI.CreateCanvas("FoodJarCanvas", 91);          // just over the corner bubble, under the menus (100)
        canvas.transform.SetParent(transform, false);
        safe = TankMenuStyle.Stretch("SafeArea", canvas.transform);
        canvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);

        tray = PixelUI.Rect("Tray", safe, 0, 0, 10, SLOT_H + 14);
        tray.gameObject.SetActive(false);

        FishFood.Changed += Refresh;
    }

    void OnDestroy()
    {
        FishFood.Changed -= Refresh;
        if (Instance == this) Instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Update()
    {
        if (!TrayOpen) return;
        var cards = FishCardController.Instance;
        bool hide = EconomyHub.TankBusy || (cards != null && cards.MenuOpen) || OliveShopUI.IsOpenNow;
        trayOpenFor -= Time.unscaledDeltaTime;
        bool tappedElsewhere = Input.GetMouseButtonDown(0) && Time.frameCount > openedFrame
                               && !RectTransformUtility.RectangleContainsScreenPoint(tray, Input.mousePosition, null);
        if (trayOpenFor <= 0f || hide || tappedElsewhere) CloseTray();
    }

    // anchor/pos: where the tray hangs (same corner convention as RectTransform anchors, game pixels)
    public void OpenTray(Vector2 anchor, Vector2 pos)
    {
        trayAnchor = anchor; trayPos = pos;
        BuildTray();
        tray.gameObject.SetActive(true);
        trayOpenFor = 6f;
        openedFrame = Time.frameCount;
        DailyTasks.Report("jar");
    }

    public void CloseTray() { if (tray != null) tray.gameObject.SetActive(false); }

    void Refresh() { if (TrayOpen) BuildTray(); }

    // one slot per food you have (flakes always first)
    void BuildTray()
    {
        foreach (Transform c in tray) Destroy(c.gameObject);
        var have = new System.Collections.Generic.List<FishFood.Kind>();
        for (int i = 0; i < FishFood.KINDS; i++) { var k = (FishFood.Kind)i; if (FishFood.Count(k) > 0) have.Add(k); }
        float w = have.Count * (SLOT_W + GAP) + GAP, h = SLOT_H + 2 * GAP + 14;
        // the line under the slots names the food in use (or where to get more): the tray is at least as wide as it
        trayName = PixelUI.Label("Hint", tray, 0, SLOT_H + GAP + 3, 10, 9, have.Count == 1 ? "OLIVE SELLS TREATS" : FishFood.Names[(int)FishFood.Selected],
            PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        w = Mathf.Max(w, Mathf.Ceil(trayName.preferredWidth) + 16);
        tray.anchorMin = tray.anchorMax = tray.pivot = trayAnchor;
        tray.sizeDelta = new Vector2(w, h);
        tray.anchoredPosition = trayPos;
        PixelUI.Box("Back", tray, 0, 0, w, h, PixelUI.BG, PixelUI.LINE);
        var sel = FishFood.Selected;
        float x0 = (w - (have.Count * (SLOT_W + GAP) - GAP)) * 0.5f;
        for (int i = 0; i < have.Count; i++)
        {
            var k = have[i];
            bool on = k == sel;
            var slot = PixelUI.Button("Food" + (int)k, tray, x0 + i * (SLOT_W + GAP), GAP, SLOT_W, SLOT_H, "", () => Pick(k));
            PixelUI.SetBoxColors(slot.GetComponent<Image>(), on ? FinpalsUITheme.Current.BackgroundRaised : PixelUI.BG_BTN,
                on ? FinpalsUITheme.Current.Seafoam : PixelUI.LINE_DIM);
            var ic = PixelUI.Icon("Icon", slot.transform, 3, 3, FishFood.Icon(k), Color.white);
            ic.rectTransform.sizeDelta = new Vector2(28, 28); ic.raycastTarget = false;
            if (ic.sprite != null && Px.ArtW(ic.sprite) < 14) { ic.rectTransform.sizeDelta = new Vector2(24, 24); ic.rectTransform.anchoredPosition = new Vector2(5, -5); }
            var n = PixelUI.Label("N", slot.transform, 0, 31, SLOT_W, 9, k == FishFood.Kind.Flakes ? "FREE" : "x" + FishFood.Count(k),
                on ? FinpalsUITheme.Current.Seafoam : PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
            n.raycastTarget = false;
        }
        PixelUI.Place(trayName.rectTransform, 0, SLOT_H + GAP + 3, w, 9);
        trayName.transform.SetAsLastSibling();
    }

    void Pick(FishFood.Kind k)
    {
        FishFood.Selected = k;
        AudioManager.Instance?.PlayButton();
        trayOpenFor = 1.2f;                                    // fold away shortly after picking
    }
}
