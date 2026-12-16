using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// The two new EXPEDITIONS screens (see DiveExtras), opened from the buttons next to the satchel:
//   PostcardAlbum   every postcard your explorers sent, newest first: the place (a little glowing
//                   night scene, with the fish that went drawn into it), who went and when, and
//                   a row of stamps for every place you've had a postcard from (gold dot = met its
//                   rare encounter). Opens by itself on the encounter card after a RARE ENCOUNTER.
//   ExplorerMapUI   the Explorer's Map: a chart of the sea with fog over the places you haven't
//                   explored enough yet, a badge and progress for each, and the HIDDEN ENTRANCES
//                   (pulsing gold !) once you've charted the right places - tap to open that place.
// Same shell as the other expedition screens (DiveScreen), one canvas above them.

// ================================================================================== the album
public class PostcardAlbum : DiveScreen
{
    RectTransform body;
    int index;
    const float PW = 236, CW = 176, CH = 100, CARD_Y = 40, TEXT_H = 34;   // card clears the back arrow and X (they end at y 28)

    public static void Open() => Open(null);
    public static void Open(Postcards.Card focus)
    {
        if (FindFirstObjectByType<PostcardAlbum>() != null) return;
        var s = Create<PostcardAlbum>("PostcardAlbum");
        s.BuildShell("POSTCARDS", PW, CARD_Y + CH + 8 + TEXT_H + 22 + 18);
        s.canvas.sortingOrder = ORDER + 1;
        s.body = PixelUI.Rect("Body", s.panel, 0, 0, s.W, s.H);
        s.body.SetSiblingIndex(s.status.transform.GetSiblingIndex());
        var all = Postcards.All;
        s.index = 0;
        if (focus != null) for (int i = 0; i < all.Count; i++) if (all[i] == focus) s.index = i;
        Postcards.MarkSeen();
        if (focus != null && focus.enc) AudioManager.Instance?.PlaySparkle();
        s.Rebuild();
    }

    protected override void OnEnable() { base.OnEnable(); Postcards.Changed += Rebuild; }
    protected override void OnDisable() { base.OnDisable(); Postcards.Changed -= Rebuild; }

    static Text Txt(string name, Transform parent, float x, float y, float w, float h, string s, Color c, TextAnchor a = TextAnchor.MiddleCenter)
    {
        var t = PixelUI.Label(name, parent, x, y, w, h, s, c, PixelUI.FONT, a);
        t.raycastTarget = false;
        return t;
    }

    protected override void Rebuild()
    {
        if (body == null) return;
        TankMenuStyle.ClearChildren(body);
        var theme = FinpalsUITheme.Current;
        var all = Postcards.All;
        index = Mathf.Clamp(index, 0, Mathf.Max(0, all.Count - 1));
        float cx = Mathf.Round((W - CW) / 2);

        // the card: a cream postcard border round the picture
        var frame = PixelUI.Fill("Frame", body, cx - 4, CARD_Y - 4, CW + 8, CH + 8, new Color(0.93f, 0.88f, 0.78f));
        frame.raycastTarget = false;
        PixelUI.Fill("FrameInk", body, cx - 1, CARD_Y - 1, CW + 2, CH + 2, new Color(0.11f, 0.05f, 0.14f)).raycastTarget = false;
        if (all.Count == 0)
        {
            PixelUI.Fill("Empty", body, cx, CARD_Y, CW, CH, new Color(0.05f, 0.06f, 0.14f)).raycastTarget = false;
            var t = Txt("EmptyText", body, cx + 10, CARD_Y, CW - 20, CH, "NO POSTCARDS YET. SEND A FISH ON AN EXPEDITION AND IT WILL WRITE HOME!", TankMenuStyle.Muted);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        else
        {
            var c = all[index];
            var pic = PixelUI.Fill("Card", body, cx, CARD_Y, CW, CH, Color.white);
            pic.sprite = Postcards.Art(c);
            pic.raycastTarget = false;
            // the fish that went, drawn into the scene (a spot picked from the dive, so it stays put)
            var fsp = FishIcon(c.species);
            if (fsp != null)
            {
                var rng = new System.Random(c.seed);
                var f = PixelUI.Icon("Fish", pic.transform, 0, 0, fsp, Color.white);
                f.raycastTarget = false;
                var sz = f.rectTransform.sizeDelta;
                float fx = c.enc ? 18 + rng.Next(0, 20) : 20 + rng.Next(0, (int)(CW - 40 - sz.x));
                float fy = 52 + rng.Next(0, 22);
                f.rectTransform.anchoredPosition = new Vector2(Mathf.Round(fx), -Mathf.Round(fy));
                if (rng.NextDouble() < 0.5) f.rectTransform.localScale = new Vector3(-1, 1, 1);
            }
            // a stamp in the corner: the place's badge
            var stamp = PixelUI.Fill("Stamp", pic.transform, CW - 20, 3, 17, 17, new Color(0.93f, 0.88f, 0.78f));
            stamp.raycastTarget = false;
            PixelUI.Icon("Badge", stamp.transform, 2, 2, Zone(c.zone), Color.white).raycastTarget = false;

            string place = Dives.ZoneNames[c.zone];
            float ty = CARD_Y + CH + 8;
            if (c.enc)
            {
                var head = Txt("Head", body, 10, ty, W - 20, 10, c.fish + " MET " + Encounters.Names[c.zone] + "!", theme.Gold);
                head.gameObject.AddComponent<TidalText>();
                var line = Txt("Line", body, 12, ty + 12, W - 24, 20, Encounters.Lines[c.zone].ToUpperInvariant(), TankMenuStyle.Text, TextAnchor.UpperCenter);
                line.horizontalOverflow = HorizontalWrapMode.Wrap; line.verticalOverflow = VerticalWrapMode.Overflow;
            }
            else
            {
                Txt("Head", body, 10, ty, W - 20, 10, c.fish + " AT " + place, TankMenuStyle.Text);
                Txt("When", body, 10, ty + 11, W - 20, 10, Satchel.When(c.at), TankMenuStyle.Muted);
            }

            // arrows either side of the card
            if (all.Count > 1)
            {
                float ay = CARD_Y + CH / 2 - 11;
                PixelUI.Button("Prev", body, 4, ay, 18, 22, "<", () => { index = (index + all.Count - 1) % all.Count; AudioManager.Instance?.PlayButton(); Rebuild(); });
                PixelUI.Button("Next", body, W - 22, ay, 18, 22, ">", () => { index = (index + 1) % all.Count; AudioManager.Instance?.PlayButton(); Rebuild(); });
            }
        }

        // the stamp row: every place, lit once you've had a postcard from it, gold dot = its encounter
        float sy = CARD_Y + CH + 8 + TEXT_H + 4, gap = 4, sw = 17;
        float sx = Mathf.Round((W - (Dives.ZONES * sw + (Dives.ZONES - 1) * gap)) / 2);
        for (int z = 0; z < Dives.ZONES; z++)
        {
            bool been = Postcards.Visited(z);
            var cell = PixelUI.Box("Stamp" + z, body, sx + z * (sw + gap), sy, sw, sw, been ? TankMenuStyle.Row : Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Row, 0.4f),
                Encounters.Seen(z) ? theme.Gold : Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Aqua, been ? 0.4f : 0.15f));
            cell.raycastTarget = false;
            PixelUI.Icon("Badge", cell.transform, 2, 2, Zone(z), been ? Color.white : new Color(0.12f, 0.15f, 0.26f, 1f)).raycastTarget = false;
        }
        Status(all.Count == 0 ? "" : (index + 1) + " / " + all.Count + "   ·   ENCOUNTERS MET " + Encounters.SeenCount + " / " + Dives.ZONES);
    }
}

// ================================================================================== the map
// A big parchment sea chart (840x480) in a window you drag around with a finger (it glides a little
// when you let go). Each place is a little picture with a glow under it, its name and how much of it
// is charted (pips). Tap one: the bar underneath says what it is, whether it's open, and a FINDS
// button for its satchel page. Places you can't reach yet hide under an ink cloud; a hidden entrance
// is a glowing red X. Dotted routes join the places you know about.
public class ExplorerMapUI : DiveScreen
{
    const float PW = 468, PH = 262, VX = 8, VY = 28, VW = 452, VH = 194, BAR_Y = 226, BAR_H = 28;
    const float CW = 840, CH = 480;
    RectTransform chart, bar;
    MapDrag drag;
    int sel = -2;                                     // -2 nothing, -1 home, 0.. a place
    readonly List<(Image img, Color c, float phase, float lo, float hi)> glows = new List<(Image, Color, float, float, float)>();
    readonly List<RectTransform> pulse = new List<RectTransform>();
    static Vector2? lastView;
    static readonly Color INK = new Color(0.29f, 0.2f, 0.16f), ROUTE = new Color(0.55f, 0.2f, 0.16f);

    public static void Open() => Open(-99);
    public static void Open(int focus)
    {
        if (FindFirstObjectByType<ExplorerMapUI>() != null) return;
        var s = Create<ExplorerMapUI>("ExplorerMap");
        s.BuildShell("EXPLORER'S MAP", PW, PH);
        s.status.gameObject.SetActive(false);
        s.Build(focus);
    }

    protected override void OnEnable() { base.OnEnable(); DiveChart.Changed += Rebuild; }
    protected override void OnDisable() { base.OnDisable(); DiveChart.Changed -= Rebuild; if (drag != null) lastView = drag.Offset; }

    static Text Txt(string name, Transform parent, float x, float y, float w, float h, string s, Color c, TextAnchor a = TextAnchor.MiddleCenter)
    {
        var t = PixelUI.Label(name, parent, x, y, w, h, s, c, PixelUI.FONT, a);
        t.raycastTarget = false;
        return t;
    }

    void Build(int focus)
    {
        // the window: a dark sea behind the chart (seen past its torn edges), an ink frame
        PixelUI.Fill("Frame", panel, VX - 1, VY - 1, VW + 2, VH + 2, Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Aqua, 0.35f));
        var view = PixelUI.Fill("View", panel, VX, VY, VW, VH, new Color(0.04f, 0.06f, 0.13f), true);
        view.gameObject.AddComponent<RectMask2D>();
        chart = PixelUI.Rect("Chart", view.transform, 0, 0, CW, CH);
        var bg = PixelUI.Fill("Paper", chart, 0, 0, CW, CH, Color.white);
        bg.sprite = Resources.Load<Sprite>("Dive/treasure_map");
        drag = view.gameObject.AddComponent<MapDrag>();
        drag.Init(chart, new Vector2(VW, VH), new Vector2(CW, CH), canvas);
        bar = PixelUI.Box("Bar", panel, VX, BAR_Y, VW, BAR_H, TankMenuStyle.Row, Color.Lerp(TankMenuStyle.Row, TankMenuStyle.Aqua, 0.3f)).rectTransform;

        // where to look first: a hidden entrance, a place you asked for, last time's view, or home
        Vector2 look = DiveChart.Home;
        foreach (int z in DiveEvent.Zones) if (DiveChart.SecretReady(z)) { focus = z; break; }
        if (focus >= 0 && focus < Dives.ZONES) { look = DiveChart.Spots[focus]; sel = focus; }
        else if (lastView.HasValue) { drag.Offset = lastView.Value; look = new Vector2(float.NaN, 0); }
        if (!float.IsNaN(look.x)) drag.CenterOn(look);
        Rebuild();
    }

    // an event place you can't go to yet and haven't charted at all: under an ink cloud
    static bool Hidden(int z) => Dives.IsEvent(z) && !DiveChart.Unlocked(z) && DiveEvent.Current != z && DiveChart.Count(z) == 0;
    static Vector2 At(int z) => z < 0 ? DiveChart.Home : DiveChart.Spots[z];

    protected override void Rebuild()
    {
        if (chart == null) return;
        for (int i = chart.childCount - 1; i >= 1; i--) Destroy(chart.GetChild(i).gameObject);      // keep the paper
        glows.Clear(); pulse.Clear();
        var theme = FinpalsUITheme.Current;

        // dotted routes (to places you know about)
        for (int r = 0; r < DiveChart.Routes.GetLength(0); r++)
        {
            int a = DiveChart.Routes[r, 0], b = DiveChart.Routes[r, 1];
            bool known = (a < 0 || !Hidden(a)) && !Hidden(b);
            Vector2 p0 = At(a), p1 = At(b);
            float len = Vector2.Distance(p0, p1);
            int n = Mathf.FloorToInt(len / 7f);
            for (int k = 2; k < n - 1; k++)
            {
                if (!known && k > n / 2) break;                       // half a route that fades into the cloud
                var q = Vector2.Lerp(p0, p1, k / (float)n);
                PixelUI.Fill("Dot", chart, Mathf.Round(q.x) - 1, Mathf.Round(q.y) - 1, 2, 2, new Color(ROUTE.r, ROUTE.g, ROUTE.b, known ? 0.9f : 0.45f));
            }
        }

        Place(-1, theme);
        for (int z = 0; z < Dives.ZONES; z++) Place(z, theme);
        ShowBar();
    }

    void Place(int z, FinpalsUITheme theme)
    {
        var p = At(z);
        bool hidden = z >= 0 && Hidden(z), secret = z >= 0 && DiveChart.SecretReady(z);
        bool ev = z >= 0 && DiveEvent.Current == z, picked = sel == z;

        if (secret)
        {
            // a hidden entrance: a glowing red X - tap it to open the place
            var g = PixelUI.Fill("Glow" + z, chart, p.x - 24, p.y - 24, 48, 48, theme.Gold);
            g.sprite = Resources.Load<Sprite>("Dive/map_ring");
            glows.Add((g, theme.Gold, z, 0.5f, 1f));
            var x = PixelUI.Fill("X" + z, chart, p.x - 12, p.y - 12, 24, 24, Color.white, true);
            x.sprite = Resources.Load<Sprite>("Dive/map_x");
            int zz = z;
            x.gameObject.AddComponent<Button>().onClick.AddListener(() => Discover(zz));
            pulse.Add(x.rectTransform);
            Txt("Name" + z, chart, p.x - 60, p.y + 13, 120, 10, "SOMETHING HIDDEN!", new Color(0.65f, 0.12f, 0.1f));
            return;
        }
        if (hidden)
        {
            var c = PixelUI.Fill("Cloud" + z, chart, p.x - 56, p.y - 36, 112, 72, Color.white, true);
            c.sprite = Resources.Load<Sprite>("Dive/map_cloud");
            int zz = z;
            c.gameObject.AddComponent<Button>().onClick.AddListener(() => Pick(zz));
            Txt("Q" + z, c.transform, 0, 22, 112, 24, "?", INK);
            return;
        }

        // the glow under the place, the picture, its name and charted pips
        Color gc = z < 0 ? new Color(0.6f, 0.9f, 1f) : DiveChart.Glow[z];
        var ring = PixelUI.Fill("Glow" + z, chart, p.x - 32, p.y - 30, 64, 64, gc);
        ring.sprite = Resources.Load<Sprite>("Dive/map_ring");
        glows.Add((ring, gc, z * 0.7f, ev || picked ? 0.8f : 0.5f, ev || picked ? 1f : 0.85f));
        var pic = PixelUI.Fill("Spot" + z, chart, p.x - 24, p.y - 22, 48, 44, Color.white, true);
        pic.sprite = Resources.Load<Sprite>("Dive/map_spot_" + (z < 0 ? "home" : z.ToString()));
        int zp = z;
        pic.gameObject.AddComponent<Button>().onClick.AddListener(() => Pick(zp));
        bool open = z < 0 || Dives.ZoneOpen(z);
        if (!open) pic.color = new Color(0.7f, 0.66f, 0.6f, 1f);                      // closed this week: faded ink

        string name = z < 0 ? "HOME" : Dives.ZoneNames[z];
        var nm = Txt("Name" + z, chart, p.x - 60, p.y + 21, 120, 10, name, picked ? new Color(0.62f, 0.1f, 0.12f) : INK);
        if (ev) Txt("Event" + z, chart, p.x - 40, p.y - 34, 80, 9, "THIS WEEK!", new Color(0.45f, 0.25f, 0.75f));
        if (z >= 0)
        {
            int need = DiveChart.Need[z], have = DiveChart.Count(z);
            float px0 = Mathf.Round(p.x - (need * 6 - 2) / 2f);
            for (int k = 0; k < need; k++)
            {
                PixelUI.Fill("Pip" + k, chart, px0 + k * 6, p.y + 31, 4, 4, INK);
                PixelUI.Fill("PipIn" + k, chart, px0 + k * 6 + 1, p.y + 32, 2, 2, k < have ? theme.Gold : new Color(0.85f, 0.78f, 0.62f));
            }
        }
    }

    void Pick(int z)
    {
        AudioManager.Instance?.PlayButton();
        sel = z;
        Rebuild();
    }

    // the bar under the chart: about the picked place
    void ShowBar()
    {
        TankMenuStyle.ClearChildren(bar);
        var theme = FinpalsUITheme.Current;
        float w = VW;
        if (sel == -2)
        {
            Txt("Hint", bar, 8, 0, w - 16, BAR_H, DiveChart.AnySecretReady ? "A HIDDEN ENTRANCE! FIND THE RED X AND TAP IT."
                : "DRAG TO LOOK AROUND. TAP A PLACE.   THIS WEEK: " + Dives.ZoneNames[DiveEvent.Current], TankMenuStyle.Muted);
            return;
        }
        if (sel == -1)
        {
            PixelUI.Icon("Ico", bar, 6, (BAR_H - 13) / 2, PixelUI.UISprite("dive_helmet"), Color.white).raycastTarget = false;
            Txt("Name", bar, 26, 0, 80, BAR_H, "HOME", TankMenuStyle.Text, TextAnchor.MiddleLeft);
            Txt("Info", bar, 80, 0, w - 88, BAR_H, "YOUR TANK. EVERY EXPEDITION STARTS HERE.", TankMenuStyle.Muted, TextAnchor.MiddleLeft);
            return;
        }
        int z = sel;
        if (Hidden(z))
        {
            var need = DiveChart.NeedsFor(z);
            var names = new List<string>();
            if (need != null) foreach (int n in need) names.Add(Dives.ZoneNames[n]);
            Txt("Info", bar, 8, 0, w - 16, BAR_H, "UNCHARTED. CHART " + string.Join(" + ", names) + " TO FIND THE WAY IN.", TankMenuStyle.Muted);
            return;
        }
        PixelUI.Icon("Badge", bar, 6, (BAR_H - 13) / 2, Zone(z), Color.white).raycastTarget = false;
        var nameT = Txt("Name", bar, 24, 2, 160, 12, Dives.ZoneNames[z], TankMenuStyle.Text, TextAnchor.MiddleLeft);
        string state = z == Dives.WRECK && !Dives.MapComplete ? "NEEDS THE TREASURE MAP (" + Dives.MapPieces + "/" + Dives.MAP_PIECES + ")"
                     : !Dives.IsEvent(z) ? "OPEN"
                     : DiveChart.Unlocked(z) ? "OPEN FOR GOOD" : DiveEvent.Current == z ? "OPEN THIS WEEK" : "CLOSED THIS WEEK";
        string charted = DiveChart.Done(z) ? "CHARTED!" : "CHARTED " + DiveChart.Count(z) + "/" + DiveChart.Need[z];
        Txt("Info", bar, 24, 14, w - 100, 10, state + "  ·  " + charted + "  ·  FINDS " + Satchel.FoundIn(z) + "/" + Satchel.TotalIn(z), TankMenuStyle.Muted, TextAnchor.MiddleLeft);
        int zz = z;
        PixelUI.Button("Finds", bar, w - 66, (BAR_H - PixelUI.BTN_SMALL_H) / 2, 60, PixelUI.BTN_SMALL_H, "FINDS",
            () => OpenFrom(this, ReopenThis(() => Open(zz)), () => SatchelUI.Open(zz)));
    }

    void Discover(int z)
    {
        if (!DiveChart.Discover(z, Vector2.zero)) return;
        AudioManager.Instance?.PlaySparkle();
        sel = z;
        TaskToast.Show(Dives.ZoneNames[z] + " IS OPEN FOR GOOD! +" + DiveChart.SECRET_PEARLS + " PEARLS", "chart");
    }

    void Update()
    {
        float t = Time.unscaledTime;
        foreach (var g in glows)
        {
            if (g.img == null) continue;
            float k = 0.5f + 0.5f * Mathf.Sin(t * 2f + g.phase);
            var c = g.c; c.a = Mathf.Lerp(g.lo, g.hi, k); g.img.color = c;
        }
        float s = 1f + 0.15f * Mathf.Sin(t * 5f);
        foreach (var r in pulse) if (r != null) r.localScale = new Vector3(s, s, 1f);
    }
}

// Finger-dragging the chart round its window: follows the finger 1:1, glides on a little when you let
// go, stops at the edges, and lands on whole pixels. Taps still reach the places (a drag that starts on
// one cancels its tap, like any scroll view).
public class MapDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IInitializePotentialDragHandler
{
    RectTransform content;
    Vector2 view, size, vel;
    Vector2 offset;                     // chart px at the window's top-left corner
    Canvas canvas;
    bool dragging;

    public void Init(RectTransform c, Vector2 viewSize, Vector2 contentSize, Canvas cv) { content = c; view = viewSize; size = contentSize; canvas = cv; Apply(); }
    public Vector2 Offset { get => offset; set { offset = value; Apply(); } }
    public void CenterOn(Vector2 p) { Offset = p - view * 0.5f; }

    void Apply()
    {
        offset.x = Mathf.Clamp(offset.x, 0, Mathf.Max(0, size.x - view.x));
        offset.y = Mathf.Clamp(offset.y, 0, Mathf.Max(0, size.y - view.y));
        if (content != null) content.anchoredPosition = new Vector2(-Mathf.Round(offset.x), Mathf.Round(offset.y));
    }

    float Scale => canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
    public void OnInitializePotentialDrag(PointerEventData e) { vel = Vector2.zero; e.useDragThreshold = true; }
    public void OnBeginDrag(PointerEventData e) { dragging = true; }
    public void OnDrag(PointerEventData e)
    {
        var d = e.delta / Scale;
        offset += new Vector2(-d.x, d.y);
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
        vel = Vector2.Lerp(vel, new Vector2(-d.x, d.y) / dt, 0.5f);
        Apply();
    }
    public void OnEndDrag(PointerEventData e) { dragging = false; }

    void LateUpdate()
    {
        if (dragging || vel.sqrMagnitude < 1f) return;
        float dt = Time.unscaledDeltaTime;
        offset += vel * dt;
        vel *= Mathf.Exp(-5f * dt);
        Apply();
    }
}
