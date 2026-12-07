using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Placement mode for a decoration (right after buying it, or tapping it in the tank):
//   "PLACE THE <NAME>"  +  DONE
//   ROW:    [BACK] [MIDDLE] [FRONT] — by the back glass / behind the seagrass / by the front glass
//   ROTATE: [<] angle [>]        — tips it in 10 degree steps (pre-drawn frames, stays crisp)
//   drag anywhere in the tank to carry it around; let go and it floats down to the bottom
// No dim backdrop, so you can see exactly where it will sit.
public class PlacementUI : MonoBehaviour
{
    GameObject root;
    Text title, status, angleText;
    readonly Image[] rowBox = new Image[3], rowIcon = new Image[3];
    readonly Text[] rowLbl = new Text[3];
    static readonly string[] ROW_NAMES = { "FRONT", "MIDDLE", "BACK" };
    bool dragging;
    Vector2 lastWorld;

    public bool IsOpen => root != null && root.activeSelf;

    void Start() { if (root == null) Build(); }

    public void Show(Decoration d)
    {
        if (root == null) Build();
        title.text = "PLACE THE " + d.displayName.ToUpperInvariant();
        for (int i = 0; i < 3; i++)
        {
            var ic = rowIcon[i];
            ic.sprite = d.ShopIcon;
            if (ic.sprite == null) continue;
            var sz = new Vector2(Px.ArtW(ic.sprite), Px.ArtH(ic.sprite));   // art size (1 art px = 1 UI unit): pixel-crisp
            float k = Mathf.Min(1f, 58f / sz.x, 18f / sz.y);
            sz = new Vector2(Mathf.Round(sz.x * k), Mathf.Round(sz.y * k));
            ic.rectTransform.sizeDelta = sz;
            ic.rectTransform.anchoredPosition = new Vector2(Mathf.Round((58 - sz.x) * 0.5f), -Mathf.Round(2 + (18 - sz.y) * 0.5f));
        }
        root.SetActive(true);
        Refresh();
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
        if (dragging) DecorationManager.Instance?.Drop();
        dragging = false;
    }

    void Build()
    {
        root = new GameObject("Placement", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var rrt = (RectTransform)root.transform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;

        // top-centre panel
        var top = PixelUI.Box("Top", root.transform, 0, 0, 200, 98, PixelUI.BG, PixelUI.LINE);
        var trt = top.rectTransform;
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 1f);
        trt.anchoredPosition = new Vector2(0f, -6f);
        var p = trt.transform;
        title = PixelUI.Label("title", p, 0, 6, 200, 9, "", PixelUI.LINE, PixelUI.FONT, TextAnchor.UpperCenter);
        PixelUI.Label("depth", p, 0, 18, 200, 9, "ROW", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        // left to right: back, middle, front (as if looking down into the tank from the front)
        int[] order = { 2, 1, 0 };
        for (int k = 0; k < 3; k++)
        {
            int row = order[k];
            var b = PixelUI.Button("Row" + ROW_NAMES[row], p, 8 + k * 62, 29, 58, 30, "", () => SetRow((Decoration.Row)row));
            rowBox[row] = b.GetComponent<Image>();
            rowIcon[row] = PixelUI.Icon("icon", b.transform, 16, 3, null, Color.white);
            rowLbl[row] = PixelUI.Label("lbl", b.transform, 0, 20, 58, 9, ROW_NAMES[row], PixelUI.LINE, PixelUI.FONT, TextAnchor.UpperCenter);
        }
        // rotate: < angle >
        PixelUI.Label("rot", p, 22, 67, 60, 9, "ROTATE", PixelUI.MUTED);
        ArrowButton(p, "RotLeft", 104, 64, false, () => Rotate(-1));
        angleText = PixelUI.Label("angle", p, 122, 67, 38, 9, "", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        ArrowButton(p, "RotRight", 162, 64, true, () => Rotate(1));
        status = PixelUI.Label("status", p, 0, 84, 200, 9, "", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);

        // DONE: top-right corner
        var done = PixelUI.Button("Done", root.transform, 0, 0, 44, 15, "DONE", () => DecorationManager.Instance?.FinishPlacement());
        var drt = (RectTransform)done.transform;
        drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(1f, 1f);
        drt.anchoredPosition = new Vector2(-6f, -6f);

        // hint in the middle of the tank
        var hint = PixelUI.Label("hint", root.transform, 0, 0, 300, 9, "DRAG IT ANYWHERE - IT SINKS TO THE BOTTOM", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        var hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0.5f);
        hrt.anchoredPosition = new Vector2(0f, -30f);
        hint.gameObject.AddComponent<Shadow>().effectColor = FinpalsUITheme.Current.Shadow;
        root.SetActive(false);
    }

    void SetRow(Decoration.Row row)
    {
        DecorationManager.Instance?.SetPlacingRow(row);
        Refresh();
    }

    void Rotate(int dir)
    {
        DecorationManager.Instance?.RotatePlacing(dir);
        Refresh();
    }

    // small bordered button with a pixel arrow in it
    static void ArrowButton(Transform p, string name, float x, float y, bool right, System.Action onClick)
    {
        var b = PixelUI.Button(name, p, x, y, 16, 13, "", onClick);
        var a = PixelUI.Fill("arrow", b.transform, 5, 3, 7, 7, PixelUI.LINE);
        a.sprite = UIArt.Triangle(right, 7);
    }

    void Refresh()
    {
        var d = DecorationManager.Instance != null ? DecorationManager.Instance.PlacingItem : null;
        int cur = d != null ? (int)d.CurrentRow : 1;
        for (int i = 0; i < 3; i++) Select(rowBox[i], rowLbl[i], i == cur);
        status.text = cur == 0 ? "RIGHT BY THE FRONT GLASS"
                    : cur == 1 ? "BEHIND THE SEAGRASS"
                    : "FAR BACK BY THE BACK GLASS";
        angleText.text = d != null ? Mathf.RoundToInt(-d.RotationDeg).ToString() : "0";   // + = tipped right
    }

    static void Select(Image box, Text lbl, bool on)
    {
        SeaGlassUI.Tab(box, lbl, on);
    }

    // drag anywhere in the tank (not on the buttons): the decoration follows your finger in any
    // direction; let go and it floats down to the bottom
    void Update()
    {
        var dm = DecorationManager.Instance;
        if (!IsOpen || dm == null || !dm.Placing) return;
        var cam = Camera.main;
        Vector2 w = cam.ScreenToWorldPoint(Input.mousePosition);
        if (Input.GetMouseButtonDown(0))
        {
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            dragging = !overUI;
            lastWorld = w;
            if (dragging) dm.PickUp(dm.PlacingItem);
        }
        if (dragging && Input.GetMouseButton(0)) { dm.CarryBy(w - lastWorld); lastWorld = w; }
        if (dragging && Input.GetMouseButtonUp(0)) { dragging = false; dm.Drop(); }
    }
}
