using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// WARDROBE (fish card -> WARDROBE): what this fish wears, one row per kind of cosmetic
// (trail, glow, sheen, buddy, topper, mood bubble). Use < and > to flip through the ones you own
// (or NONE). Something another fish is wearing moves over to this one. Get more in the shop:
// EFFECTS -> FISH EXTRAS.
public class FishWardrobeUI : MonoBehaviour
{
    public static FishWardrobeUI Instance { get; private set; }
    public static bool IsOpenNow => Instance != null && Instance.root != null && Instance.root.activeSelf;

    const int PW = 320, PH = 250, ROWS = 6;

    GameObject root;
    RectTransform panel;
    Text title;
    readonly Image[] icons = new Image[ROWS];
    readonly Text[] names = new Text[ROWS], notes = new Text[ROWS];
    readonly float[] rowY = new float[ROWS];
    FishController fish;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    public static void Open(FishController f)
    {
        if (f == null || FishCosmetics.Instance == null) return;
        if (Instance == null) new GameObject("FishWardrobeUI").AddComponent<FishWardrobeUI>();
        Instance.Show(f);
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Show(FishController f)
    {
        fish = f;
        if (root == null) Build();
        root.SetActive(true);
        Refresh();
        AudioManager.Instance?.PlayButton();
    }

    public void Close() { if (root != null) root.SetActive(false); }

    void Update()
    {
        if (!IsOpenNow) return;
        if (fish == null || Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    void LateUpdate()
    {
        if (!IsOpenNow) return;
        var canvas = root.GetComponentInParent<Canvas>();
        float pixels = Mathf.Max(1, Mathf.Min(canvas.scaleFactor,
            Mathf.Floor((Screen.safeArea.height - 32) / PH), Mathf.Floor((Screen.safeArea.width - 32) / PW)));
        panel.localScale = Vector3.one * (pixels / canvas.scaleFactor);
    }

    List<FishCosmetic> Owned(FishCosmetic.Kind kind)
    {
        var fc = FishCosmetics.Instance;
        var list = new List<FishCosmetic>();
        foreach (var c in fc.catalog) if (c != null && c.kind == kind && fc.Owned(c)) list.Add(c);
        return list;
    }

    void Step(int row, int dir)
    {
        var fc = FishCosmetics.Instance;
        if (fc == null || fish == null) return;
        var kind = (FishCosmetic.Kind)row;
        var owned = Owned(kind);
        if (owned.Count == 0) { AudioManager.Instance?.PlayButton(); return; }
        var now = fc.On(fish, kind);
        int i = now != null ? owned.IndexOf(now) : -1;        // -1 = NONE
        i += dir;
        if (i >= owned.Count) i = -1;
        if (i < -1) i = owned.Count - 1;
        if (i < 0) { if (now != null) fc.TakeOff(now); AudioManager.Instance?.PlayButton(); }
        else fc.PutOn(owned[i], fish, true);
        Refresh();
    }

    void Refresh()
    {
        var fc = FishCosmetics.Instance;
        if (fc == null || fish == null) return;
        string nm = fish.State != null ? FishDetailsUI.DisplayName(fish.State.fishName).ToUpperInvariant() : "YOUR FISH";
        title.text = nm + "'S WARDROBE";
        string me = FishCosmetics.IdOf(fish);
        for (int r = 0; r < ROWS; r++)
        {
            var kind = (FishCosmetic.Kind)r;
            var on = fc.On(fish, kind);
            var owned = Owned(kind);
            var icon = on != null ? on.ShopIcon : null;
            icons[r].sprite = icon;
            icons[r].enabled = icon != null;
            if (icon != null)
            {
                float k = Mathf.Min(1f, 20f / Mathf.Max(icon.rect.width, icon.rect.height));
                k = k >= 1f ? 1f : 0.5f;
                icons[r].rectTransform.sizeDelta = new Vector2(icon.rect.width * k, icon.rect.height * k);
            }
            names[r].text = on != null ? on.displayName.ToUpperInvariant() : owned.Count == 0 ? "NONE OWNED" : "NONE";
            names[r].color = on != null ? PixelUI.TEXT : PixelUI.MUTED;
            int others = 0;
            foreach (var c in owned) if (c != on) others++;
            notes[r].text = owned.Count == 0 ? "" : others + " MORE";
            // one line sits in the middle of the row (level with the kind on the left); two lines share it
            bool two = notes[r].text.Length > 0;
            PixelUI.Place(names[r].rectTransform, 104, rowY[r] + (two ? 4 : 9), 130, 9);
            PixelUI.Place(notes[r].rectTransform, 104, rowY[r] + 15, 130, 9);
        }
    }

    void Build()
    {
        var canvas = PixelUI.CreateCanvas("WardrobeCanvas", 112);          // over the fish card
        canvas.transform.SetParent(transform, false);
        var safe = TankMenuStyle.Stretch("SafeArea", canvas.transform);
        canvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);
        root = new GameObject("Wardrobe", typeof(RectTransform));
        root.transform.SetParent(safe, false);
        var rrt = (RectTransform)root.transform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        var dim = root.AddComponent<Button>(); dim.transition = Selectable.Transition.None; dim.onClick.AddListener(Close);

        var box = PixelUI.Box("Panel", root.transform, 0, 0, PW, PH, PixelUI.BG, FinpalsUITheme.Current.Gold);
        box.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        panel = box.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        var p = panel.transform;
        title = PixelUI.Label("Title", p, 0, 10, PW, 16, "", FinpalsUITheme.Current.Gold, PixelUI.FONT, TextAnchor.UpperCenter);
        for (int r = 0; r < ROWS; r++)
        {
            int row = r;
            float y = 28 + r * 29;
            rowY[r] = y;
            PixelUI.Box("Row" + r, p, 8, y, PW - 16, 26, FinpalsUITheme.Current.BackgroundCard, PixelUI.LINE_DIM);
            PixelUI.Label("Kind", p, 16, y + 9, 60, 9, FishCosmetic.KindName((FishCosmetic.Kind)r), PixelUI.MUTED);
            icons[r] = PixelUI.Icon("Icon", p, 80, y + 3, null, Color.white);
            icons[r].raycastTarget = false;
            names[r] = PixelUI.Label("Name", p, 104, y + 5, 130, 9, "", PixelUI.TEXT);
            notes[r] = PixelUI.Label("Note", p, 104, y + 15, 130, 9, "", PixelUI.MUTED);
            PixelUI.Button("Prev", p, PW - 64, y + 3, 24, 20, "<", () => Step(row, -1));
            PixelUI.Button("Next", p, PW - 36, y + 3, 24, 20, ">", () => Step(row, 1));
        }
        PixelUI.Label("Hint", p, 12, PH - 28, 200, 9, "MORE IN SHOP > EFFECTS", PixelUI.MUTED);
        PixelUI.Button("Done", p, PW - 86, PH - 34, 74, 26, "DONE", Close);
        root.SetActive(false);
    }
}
