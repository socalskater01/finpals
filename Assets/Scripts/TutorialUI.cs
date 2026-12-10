using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// HOW TO PLAY: a short picture guide on the title screen (the TUTORIAL button; it also opens by
// itself the very first time). One page per idea, with the game's own icons, BACK / NEXT and
// page dots. Edit the pages below.
public class TutorialUI : MonoBehaviour
{
    struct Page { public string title, text; public string[] icons; }

    static readonly Page[] Pages =
    {
        P("WELCOME!", "FINPALS IS YOUR POCKET AQUARIUM. LOOK AFTER YOUR FISH AND WATCH THEIR PERSONALITIES COME OUT.", "fish_goldfish", "fish_clownfish", "fish_betta"),
        P("FEEDING", "TAP NEAR THE SURFACE TO DROP FOOD IN. FEEDING A HUNGRY FISH EARNS YOU SHELLS.", "need_food", "shell"),
        P("MEET YOUR FISH", "TAP A FISH TO OPEN ITS CARD. IT STARTS BLANK, SO WATCH YOUR FISH TO DISCOVER ITS NEEDS AND PERSONALITY.", "fish_goldfish", "trait_curious", "trait_social"),
        P("KEEP IT CLEAN", "ALGAE GROWS ON THE GLASS AND STRESSES YOUR FISH. SWIPE TO WIPE IT OFF. SWIPE THROUGH TALL SEAGRASS TO TRIM IT.", "need_stress", "shell"),
        P("TRUST", "HOLD YOUR FINGER IN THE WATER TO CALL YOUR FISH OVER. BE GENTLE: TAPPING THE GLASS 3 TIMES SCARES THEM.", "need_trust", "disc_trust"),
        P("BABY FISH", "HAPPY, TRUSTING ADULTS OF THE SAME KIND MAY DANCE AND HAVE FRY. TALL SEAGRASS GIVES THEM A SAFE NEST.", "disc_parent", "stage_0", "stage_1"),
        P("SHELDON'S SHOP", "SHELDON VISITS YOUR TANK WITH FISH, FRY, CRITTERS, DECOR AND EFFECTS. TAP THE HERMIT CRAB WHILE HE'S VISITING TO SHOP.", "props_icon", "fish_tab", "fx_sparkle"),
        P("DECOR", "TAP A DECORATION TO CHOOSE ITS ROW (BACK, MIDDLE OR FRONT) AND TURN IT. HOLD IT 3 SECONDS TO CARRY IT ANYWHERE.", "deco_castle", "deco_ufo"),
        P("TANK TASKS", "EVERY DAY BRINGS 3 TANK TASKS. FINISH ALL THREE FOR A PEARL AND KEEP YOUR DAILY STREAK GOING!", "shell", "pearl"),
        P("SURPRISES", "GIFT CHESTS, THE GOLDEN GILDFIN AND JELLYFISH BLOOMS TURN UP AT RANDOM. TAP THEM FOR REWARDS!", "gift_icon", "fish_gildfin"),
    };

    static Page P(string t, string x, params string[] icons) => new Page { title = t, text = x, icons = icons };

    public const string SEEN_KEY = "pf_tutorial_seen";
    const int PW = 300, PH = 176;

    GameObject root;
    Text title, body;
    RectTransform iconRow;
    readonly List<Image> dots = new List<Image>();
    Button back, next;
    Text nextLabel;
    int page;

    public bool IsOpen => root != null && root.activeSelf;

    public static TutorialUI Create(Transform canvas)
    {
        var go = new GameObject("Tutorial", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var t = go.AddComponent<TutorialUI>();
        t.Build();
        return t;
    }

    void Build()
    {
        root = new GameObject("Guide", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var rrt = (RectTransform)root.transform; rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        var box = PixelUI.Box("Panel", root.transform, 0, 0, PW, PH, PixelUI.BG, PixelUI.LINE);
        var prt = box.rectTransform; prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f); prt.anchoredPosition = Vector2.zero;
        var p = box.transform;
        PixelUI.Label("how", p, 8, 6, 120, 9, "HOW TO PLAY", PixelUI.MUTED);
        PixelUI.CloseButton(p, PW, Close);
        title = PixelUI.Label("title", p, 0, 20, PW, 14, "", PixelUI.LINE, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        iconRow = PixelUI.Rect("icons", p, 0, 40, PW, 30);
        body = PixelUI.Label("body", p, 14, 78, PW - 28, 50, "", PixelUI.TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.lineSpacing = 1f;
        float dx0 = Mathf.Round((PW - Pages.Length * 7) * 0.5f);
        for (int i = 0; i < Pages.Length; i++) dots.Add(PixelUI.Fill("dot" + i, p, dx0 + i * 7, PH - 36, 4, 4, PixelUI.LINE_DIM));
        back = PixelUI.Button("Back", p, 12, PH - 26, 56, PixelUI.BTN_SMALL_H, "BACK", () => Go(page - 1));
        next = PixelUI.Button("Next", p, PW - 12 - 56, PH - 26, 56, PixelUI.BTN_SMALL_H, "NEXT", () => { if (page >= Pages.Length - 1) Close(); else Go(page + 1); });
        nextLabel = next.transform.Find("label").GetComponent<Text>();
        root.SetActive(false);
    }

    public void Open() { root.SetActive(true); Go(0); }

    public void Close()
    {
        root.SetActive(false);
        PlayerPrefs.SetInt(SEEN_KEY, 1); PlayerPrefs.Save();
    }

    void Go(int i)
    {
        page = Mathf.Clamp(i, 0, Pages.Length - 1);
        var pg = Pages[page];
        title.text = pg.title;
        body.text = pg.text;
        foreach (Transform c in iconRow) Destroy(c.gameObject);
        // icons, centred in a row, at their own pixel size
        var sprites = new List<Sprite>();
        foreach (var n in pg.icons) { var s = PixelUI.UISprite(n); if (s != null) sprites.Add(s); }
        float w = 0f; foreach (var s in sprites) w += Px.ArtW(s) + 10f;
        float x = Mathf.Round((PW - (w - 10f)) * 0.5f);
        foreach (var s in sprites)
        {
            PixelUI.Icon("i", iconRow, x, Mathf.Round((30 - Px.ArtH(s)) * 0.5f), s, Color.white);
            x += Px.ArtW(s) + 10f;
        }
        for (int d = 0; d < dots.Count; d++) dots[d].color = d == page ? PixelUI.LINE : PixelUI.LINE_DIM;
        back.gameObject.SetActive(page > 0);
        nextLabel.text = page >= Pages.Length - 1 ? "DONE" : "NEXT";
    }
}
