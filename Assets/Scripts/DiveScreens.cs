using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The two DIVES screens (see Dives):
//   DivePicker   from a fish's card (GO DIVING): where should it dive? Each spot shows how long it
//                takes, what you can find there and how well this fish fits it (HOME WATERS / GOOD /
//                TOO DEEP). With the whole treasure map, a 5th spot: the SUNKEN WRECK.
//   DivesUI      from the corner bubble (DIVES): who's out diving and how long until they're home,
//                your dive slots (unlock more), sea glass, the treasure map and waiting eggs.
// Same look as the online screens: own canvas, dim scrim, a Sea Glass panel with a title and X.
public abstract class DiveScreen : MonoBehaviour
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
    bool counted;

    protected static T Create<T>(string name) where T : DiveScreen
    {
        var go = new GameObject(name);
        var s = go.AddComponent<T>();
        s.counted = true; openCount++;
        s.back = pendingBack; pendingBack = null;
        return s;
    }

    // ---- one screen at a time: a screen opened from another one replaces it and gets a BACK arrow
    static System.Action pendingBack;
    protected System.Action back;
    // close `from`, open the next screen; its back arrow runs `reopen`
    public static void OpenFrom(DiveScreen from, System.Action reopen, System.Action open)
    {
        if (from != null) { from.counted = false; openCount = Mathf.Max(0, openCount - 1); Destroy(from.gameObject); if (from.canvas != null) Destroy(from.canvas.gameObject); }
        OpenWithBack(reopen, open);
    }
    public static void OpenWithBack(System.Action reopen, System.Action open)
    {
        pendingBack = reopen;
        try { open?.Invoke(); } finally { pendingBack = null; }
    }
    // this screen's own way back, for a screen it opens in turn (so BACK, BACK walks all the way home)
    protected System.Action ReopenThis(System.Action open) { var mine = back; return () => OpenWithBack(mine, open); }

    public void Back()
    {
        var b = back;
        Destroy(gameObject);
        b?.Invoke();
    }

    protected virtual void OnEnable() { Dives.Changed += Rebuild; }
    protected virtual void OnDisable() { Dives.Changed -= Rebuild; }
    protected virtual void Rebuild() { }

    protected virtual void OnDestroy()
    {
        if (counted) { openCount = Mathf.Max(0, openCount - 1); counted = false; }
        if (canvas != null) Destroy(canvas.gameObject);
    }

    public void Close() { AudioManager.Instance?.PlayButton(); Destroy(gameObject); }

    protected void BuildShell(string title, float w, float h)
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
        PixelUI.Label("Title", panel, 24, 8, w - 48, 14, title, TankMenuStyle.Text, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        PixelUI.CloseButton(panel, w, Close);
        if (back != null) PixelUI.BackButton(panel, Back);
        status = PixelUI.Label("Status", panel, 10, h - 14, w - 20, 9, "", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleCenter);
    }

    protected void Status(string s, bool warn = false)
    {
        if (status == null) return;
        status.text = s ?? "";
        status.color = warn ? FinpalsUITheme.Current.Gold : TankMenuStyle.Muted;
    }

    protected static Sprite Zone(int z) => Resources.Load<Sprite>("Dive/zone_" + z);

    protected static void Enable(Button b, bool on)
    {
        b.interactable = on;
        var t = b.GetComponentInChildren<Text>();
        if (t != null) t.color = on ? PixelUI.TEXT : PixelUI.MUTED;
    }

    protected static Image Bar(Transform parent, float x, float y, float w, float h, float t, Color c)
    {
        PixelUI.Fill("BarBack", parent, x, y, w, h, FinpalsUITheme.Current.NeedBarBackground);
        return PixelUI.Fill("Bar", parent, x, y, Mathf.Max(0, Mathf.Round(w * Mathf.Clamp01(t))), h, c);
    }

    protected static Sprite FishIcon(string species)
    {
        var sp = SpeciesRegistry.Get()?.Find(species);
        return sp != null && sp.icon != null ? sp.icon : PixelUI.UISprite("fish_" + (species ?? "goldfish")) ?? PixelUI.UISprite("fish_goldfish");
    }
}

// ============================================================================ where should it dive?
public class DivePicker : DiveScreen
{
    FishController fish;
    RectTransform body;

    public static void Open(FishController fish)
    {
        if (fish == null) return;
        if (!Dives.CanDive(fish, out var why))
        {
            EconomyDialog.Show("GO EXPLORING", why, null, "OK", null, primaryGold: false);
            return;
        }
        FishCardController.Instance?.Menu?.CloseImmediately();        // the card sits on a higher canvas
        var s = Create<DivePicker>("DivePicker");
        s.fish = fish;
        s.Build();
    }

    const float PW = 300, TOP = 48;
    float PITCH = 27, ROW = 24;
    readonly List<int> zones = new List<int>();
    static List<int> OpenZones()
    {
        var l = new List<int> { Dives.KELP, Dives.TWILIGHT, Dives.ABYSS, Dives.TRENCH };
        if (Dives.MapComplete) l.Add(Dives.WRECK);
        foreach (int z in DiveEvent.Zones) if (Dives.ZoneOpen(z)) l.Add(z);
        return l;
    }

    // what each spot can give, as icons (no words): shells, sea glass, pearls, map pieces, eggs
    static readonly string[][] Loot =
    {
        new[] { "UI/shell", "UI/sea_glass" },
        new[] { "UI/shell", "UI/sea_glass", "UI/pearl", "UI/map_piece" },
        new[] { "UI/shell", "UI/pearl", "UI/map_piece", "Dive/egg_icon" },
        new[] { "UI/pearl", "UI/map_piece", "Dive/egg_icon", "Dive/egg_icon" },
        new[] { "Dive/egg_icon", "UI/pearl", "UI/shell" },
        new[] { "UI/shell", "UI/pearl", "Satchel/mushroom_crown", "Dive/egg_icon" },
        new[] { "UI/shell", "UI/pearl", "Satchel/ghost_lantern", "Dive/egg_icon" },
        new[] { "UI/shell", "UI/pearl", "Satchel/falls_heart", "Dive/egg_icon" },
    };

    void Build()
    {
        string name = FishDetailsUI.DisplayName(fish.State.fishName).ToUpperInvariant();
        zones.Clear(); zones.AddRange(OpenZones());
        int rows = zones.Count;
        if (rows > 5) { ROW = rows > 6 ? 21 : 22; PITCH = ROW + 3; }
        BuildShell("NEW EXPEDITION", PW, TOP + rows * PITCH + 16);
        body = PixelUI.Rect("Body", panel, 0, 0, W, H);
        body.SetSiblingIndex(status.transform.GetSiblingIndex());
        Rebuild();
    }

    static Image Ico(string name, Transform parent, float x, float y, Sprite sp, float alpha = 1f)
    {
        var im = PixelUI.Icon(name, parent, x, y, sp, new Color(1, 1, 1, alpha));
        im.raycastTarget = false;
        return im;
    }

    protected override void Rebuild()
    {
        if (body == null || fish == null) { if (fish == null) Destroy(gameObject); return; }
        TankMenuStyle.ClearChildren(body);
        var theme = FinpalsUITheme.Current;
        string species = FishSpecies.IdOf(fish), id = Dives.IdOf(fish);
        bool brave = Dives.Brave(fish.State);
        float rw = W - 20;

        // one line about the diver: level + progress, and its personality
        var lv = PixelUI.Label("Lv", body, 12, 30, 180, 10, FishDetailsUI.DisplayName(fish.State.fishName).ToUpperInvariant() + "  -  EXPLORER LV " + Dives.Level(id), theme.Gold, PixelUI.FONT, TextAnchor.MiddleLeft);
        lv.raycastTarget = false;
        Bar(body, 12, 41, 120, 2, Dives.LevelProgress(id), theme.Gold);
        PixelUI.Label("Traits", body, 196, 30, W - 208, 10, Dives.Traits(fish.State), TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleRight).raycastTarget = false;

        bool compact = ROW < 24;
        for (int i = 0; i < zones.Count; i++)
        {
            int z = zones[i];
            float y = TOP + i * PITCH;
            var fit = Dives.FitFor(species, id, brave, z);
            bool deep = fit == Dives.Fit.TooDeep, home = fit == Dives.Fit.Home, wreck = z == Dives.WRECK, ev = DiveEvent.Current == z;
            Color rim = ev ? Color.Lerp(TankMenuStyle.Row, new Color(0.62f, 0.5f, 1f), 0.6f) : wreck || home ? Color.Lerp(TankMenuStyle.Row, theme.Gold, 0.45f)
                      : deep ? Color.Lerp(TankMenuStyle.Row, new Color(1f, 0.45f, 0.4f), 0.35f)
                      : Color.Lerp(TankMenuStyle.Row, TankMenuStyle.Aqua, 0.25f);
            var row = PixelUI.Box("Zone" + z, body, 10, y, rw, ROW, TankMenuStyle.Row, rim);
            Ico("Icon", row.transform, 4, Mathf.Round((ROW - 13) / 2), Zone(z));
            int mins = Dives.Minutes(z, fit);
            string time = mins >= 60 ? (mins / 60) + "H" + (mins % 60 > 0 ? " " + (mins % 60) + "M" : "") : mins + "M";
            var nameT = PixelUI.Label("Name", row.transform, 22, compact ? 0 : 3, 130, 9, Dives.ZoneNames[z], TankMenuStyle.Text, PixelUI.FONT, TextAnchor.MiddleLeft);
            nameT.raycastTarget = false;
            PixelUI.Label("Time", row.transform, 22, compact ? ROW - 10 : 12, 100, 9, time, TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleLeft).raycastTarget = false;
            // the loot, as icons (faded when it's too deep: it comes back with less)
            float lx = Mathf.Max(112, Mathf.Ceil(22 + nameT.preferredWidth + 6));      // long names push the loot along
            foreach (var path in Loot[z])
            {
                var sp = Resources.Load<Sprite>(path);
                if (sp == null) continue;
                var im = Ico("Loot", row.transform, lx, 0, sp, deep ? 0.35f : 1f);
                if (im.rectTransform.sizeDelta.y > ROW - 4) im.rectTransform.sizeDelta *= (ROW - 4) / im.rectTransform.sizeDelta.y;
                float h = im.rectTransform.sizeDelta.y;
                im.rectTransform.anchoredPosition = new Vector2(lx, -Mathf.Round((ROW - h) / 2));
                lx += im.rectTransform.sizeDelta.x + 3;
            }
            string tag = ev ? "EVENT!" : wreck ? "TREASURE!" : home ? "HOME" : deep ? "TOO DEEP" : "";
            Color tc = deep ? new Color(1f, 0.55f, 0.5f) : ev ? new Color(0.78f, 0.7f, 1f) : theme.Gold;
            if (tag.Length > 0) PixelUI.Label("Fit", row.transform, rw - 46 - 66, 0, 62, ROW, tag, tc, PixelUI.FONT, TextAnchor.MiddleRight).raycastTarget = false;
            PixelUI.Button("Go", row.transform, rw - 42, (ROW - PixelUI.BTN_SMALL_H) / 2, 38, PixelUI.BTN_SMALL_H, "GO", () => Go(z));
        }
        Status("");
    }

    void Go(int zone)
    {
        if (fish == null) { Close(); return; }
        string name = FishDetailsUI.DisplayName(fish.State.fishName).ToUpperInvariant();
        if (!Dives.CanDive(fish, out var why)) { Status(why, true); return; }
        if (!Dives.ZoneOpen(zone)) { Status("THAT PLACE HAS CLOSED FOR NOW.", true); Rebuild(); return; }
        if (!Dives.Send(fish, zone)) { Status("IT CAN'T GO RIGHT NOW.", true); return; }
        AudioManager.Instance?.PlayBubble();
        FishCardController.Instance?.Menu?.CloseImmediately();
        if (name.Length > 12) name = name.Substring(0, 12);
        TaskToast.Show(name + " SET OFF FOR " + Dives.ZoneNames[zone] + "!", "dive_helmet");
        Destroy(gameObject);
    }
}

// ============================================================================ who's out diving?
public class DivesUI : DiveScreen
{
    RectTransform body;
    readonly List<(Image bar, Text time, Dives.Dive dive, float w)> live = new List<(Image, Text, Dives.Dive, float)>();
    readonly List<(Text label, Dives.Dive dive)> costs = new List<(Text, Dives.Dive)>();
    Dives.Dive asking;          // the diver whose pearl button is waiting for a second tap
    float askT, tick;

    const float PW = 300, ROW = 26, PITCH = 29, TOP = 32;

    public static void Open()
    {
        var s = Create<DivesUI>("DivesUI");
        s.BuildShell("EXPEDITIONS", PW, TOP + PITCH * Dives.MAX_SLOTS + 4 + EVENT_H + 4 + 40 + 20);
        s.body = PixelUI.Rect("Body", s.panel, 0, 0, s.W, s.H);
        s.body.SetSiblingIndex(s.status.transform.GetSiblingIndex());
        // the EXPLORER'S SATCHEL: top-left, the twin of the X (same size, same row), with a dot for new finds
        var bag = PixelUI.Button("Satchel", s.panel, PixelUI.CLOSE_INSET, PixelUI.CLOSE_INSET, PixelUI.CLOSE, PixelUI.CLOSE, "", () => OpenFrom(s, Open, SatchelUI.Open));
        var icon = PixelUI.Icon("Bag", bag.transform, 3.5f, 4f, PixelUI.UISprite("satchel"), Color.white);
        icon.raycastTarget = false;
        s.newDot = PixelUI.Fill("New", bag.transform, 17, 1, 4, 4, Color.clear).gameObject;
        PixelUI.Fill("A", s.newDot.transform, 1, 0, 2, 4, new Color(1f, 0.42f, 0.55f));
        PixelUI.Fill("B", s.newDot.transform, 0, 1, 4, 2, new Color(1f, 0.42f, 0.55f));
        s.newDot.SetActive(Satchel.AnyNew);
        // ...the POSTCARDS album beside it, and the EXPLORER'S MAP beside the X
        float bx = PixelUI.CLOSE_INSET + PixelUI.CLOSE + 3;
        s.cardDot = TopButton(s.panel, bx, "Album", "postcard", () => OpenFrom(s, Open, PostcardAlbum.Open));
        s.mapDot = TopButton(s.panel, s.W - PixelUI.CLOSE_INSET - PixelUI.CLOSE * 2 - 3, "Map", "chart", () => OpenFrom(s, Open, ExplorerMapUI.Open));   // beside the X
        s.Rebuild();
    }
    GameObject newDot, cardDot, mapDot;
    const float EVENT_H = 22;

    static GameObject TopButton(RectTransform panel, float x, string name, string icon, System.Action open)
    {
        var b = PixelUI.Button(name, panel, x, PixelUI.CLOSE_INSET, PixelUI.CLOSE, PixelUI.CLOSE, "", open);
        var im = PixelUI.Icon("Icon", b.transform, 3f, 4f, PixelUI.UISprite(icon), Color.white);
        im.raycastTarget = false;
        var dot = PixelUI.Fill("New", b.transform, 17, 1, 4, 4, Color.clear).gameObject;
        PixelUI.Fill("A", dot.transform, 1, 0, 2, 4, new Color(1f, 0.42f, 0.55f));
        PixelUI.Fill("B", dot.transform, 0, 1, 4, 2, new Color(1f, 0.42f, 0.55f));
        dot.SetActive(false);
        return dot;
    }

    static Image Ico(string name, Transform parent, float x, float y, Sprite sp)
    {
        var im = PixelUI.Icon(name, parent, x, y, sp, Color.white);
        im.raycastTarget = false;
        return im;
    }
    static Text Txt(string name, Transform parent, float x, float y, float w, float h, string s, Color c, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = PixelUI.Label(name, parent, x, y, w, h, s, c, PixelUI.FONT, a);
        t.raycastTarget = false;
        return t;
    }
    // a button with a pearl and a number on it
    static Button PearlButton(Transform parent, float x, float y, float w, out Text label, System.Action onClick)
    {
        // same look as the pearl counter: the slot-style button with the big glowing pearl over its left end
        const float IN = 8;
        var b = PixelUI.Button("Pearls", parent, x + IN, y, w - IN, PixelUI.BTN_SMALL_H, "", onClick);
        CurrencyCounterUI.BigIcon(parent, true, x + 6, y + PixelUI.BTN_SMALL_H * 0.5f, .75f);
        label = PixelUI.Label("Cost", b.transform, 8, 1, w - IN - 11, 16, "", PixelUI.TEXT, 10, TextAnchor.MiddleRight);
        CurrencyCounterUI.StyleNumber(label, 10);
        return b;
    }

    protected override void Rebuild()
    {
        if (body == null) return;
        TankMenuStyle.ClearChildren(body);
        live.Clear(); costs.Clear();
        var theme = FinpalsUITheme.Current;
        float rw = W - 20;
        Color rim = Color.Lerp(TankMenuStyle.Row, TankMenuStyle.Aqua, 0.25f);

        // ---- the dive slots
        for (int i = 0; i < Dives.MAX_SLOTS; i++)
        {
            int slot = i;
            float y = TOP + i * PITCH;
            if (i < Dives.Active.Count)
            {
                // a diver: fish, name + where, time left, pearl button to hurry it home
                var d = Dives.Active[i];
                var row = PixelUI.Box("Slot" + i, body, 10, y, rw, ROW, TankMenuStyle.Row, rim);
                Ico("Fish", row.transform, 5, 5, FishIcon(d.fish.species));
                Ico("Zone", row.transform, 35, 7, Zone(d.zone));
                Txt("Name", row.transform, 52, 3, 100, 10, d.Name, TankMenuStyle.Text);
                Txt("Where", row.transform, 52, 14, 100, 10, Dives.ZoneNames[d.zone], TankMenuStyle.Muted);
                float bw = 50, bx = rw - 56 - 12 - bw;
                var time = Txt("Time", row.transform, bx, 4, bw, 10, Dives.TimeLeft(d), theme.Gold, TextAnchor.MiddleRight);
                var bar = Bar(row.transform, bx, 17, bw, 3, Dives.Progress(d), TankMenuStyle.Aqua);
                live.Add((bar, time, d, bw));
                var dive = d;
                PearlButton(row.transform, rw - 56, 4, 52, out var cost, () => TapHurry(dive));
                costs.Add((cost, dive));
            }
            else if (Dives.SlotOpen(i))
            {
                // free: a soft, empty row
                var row = PixelUI.Box("Slot" + i, body, 10, y, rw, ROW, Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Row, 0.5f), Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Aqua, 0.18f));
                Ico("Helmet", row.transform, 8, 5, PixelUI.UISprite("dive_helmet")).color = new Color(1, 1, 1, 0.45f);
                Txt("Empty", row.transform, 28, 0, rw - 36, ROW, "EMPTY SLOT", TankMenuStyle.Muted);
            }
            else
            {
                // locked: padlock, the level that opens it, or pearls now
                var row = PixelUI.Box("Slot" + i, body, 10, y, rw, ROW, Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Row, 0.5f), Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Aqua, 0.18f));
                Ico("Lock", row.transform, 10, 8, Resources.Load<Sprite>("Dive/lock"));
                Txt("Need", row.transform, 28, 0, 150, ROW, "OPENS AT EXPLORER LV " + Dives.SlotLevel[i], TankMenuStyle.Muted);
                var buy = PearlButton(row.transform, rw - 56, 4, 52, out var price, () =>
                {
                    if (Dives.BuySlot(slot)) { AudioManager.Instance?.PlaySparkle(); Status("NEW EXPEDITION SLOT!"); }
                    else Status(Dives.SlotOpen(slot - 1) ? "NOT ENOUGH PEARLS" : "OPEN THE SLOT ABOVE FIRST", true);
                });
                price.text = Dives.SlotPearls[i].ToString();
                Enable(buy, Dives.SlotOpen(i - 1));
                if (!Dives.SlotOpen(i - 1)) price.color = PixelUI.MUTED;
            }
        }

        // ---- this week's DEEP EVENT: its badge, name, time left (tap: the satchel page for it)
        float ey = TOP + PITCH * Dives.MAX_SLOTS + 4;
        int ev = DiveEvent.Current;
        Color evc = new Color(0.78f, 0.7f, 1f);
        var strip = PixelUI.Button("Event", body, 10, ey, rw, EVENT_H, "", () => OpenFrom(this, Open, () => SatchelUI.Open(ev)));
        PixelUI.SetBoxColors(strip.GetComponent<Image>(), Color.Lerp(TankMenuStyle.Navy, new Color(0.3f, 0.2f, 0.55f), 0.55f), Color.Lerp(TankMenuStyle.Row, evc, 0.6f));
        Ico("Badge", strip.transform, 5, Mathf.Round((EVENT_H - 13) / 2), Zone(ev));
        Txt("Head", strip.transform, 22, 0, 90, EVENT_H, "DEEP EVENT", evc);
        Txt("Name", strip.transform, 96, 0, 120, EVENT_H, Dives.ZoneNames[ev], TankMenuStyle.Text);
        Txt("Left", strip.transform, rw - 86, 0, 80, EVENT_H, DiveEvent.TimeLeft + " LEFT", TankMenuStyle.Muted, TextAnchor.MiddleRight);
        GlowShimmer(strip.GetComponent<RectTransform>());

        // ---- treasure: the map (left) and sea glass (right)
        float ty = ey + EVENT_H + 4, tw = (rw - 4) / 2;
        Color goldRim = Color.Lerp(TankMenuStyle.Row, theme.Gold, 0.35f);
        var map = PixelUI.Box("Map", body, 10, ty, tw, 40, TankMenuStyle.Row, goldRim);
        int pieces = Dives.MapPieces;
        for (int q = 0; q < 4; q++)
            Ico("Map" + q, map.transform, 7 + (q % 2) * 14, 10 + (q / 2) * 10, Resources.Load<Sprite>("Dive/map_" + q))
                .color = q < pieces ? Color.white : new Color(0.16f, 0.2f, 0.3f, 0.9f);
        Txt("MapHead", map.transform, 42, 7, tw - 46, 10, "TREASURE MAP", theme.Gold);
        Txt("MapN", map.transform, 42, 21, tw - 46, 10, Dives.MapComplete ? "SHIPWRECK OPEN!" : pieces + " / " + Dives.MAP_PIECES, TankMenuStyle.Text);

        var glass = PixelUI.Box("Glass", body, 10 + tw + 4, ty, tw, 40, TankMenuStyle.Row, Color.Lerp(TankMenuStyle.Row, TankMenuStyle.Aqua, 0.35f));
        Txt("GlassHead", glass.transform, 8, 4, tw - 16, 10, "SEA GLASS", TankMenuStyle.Aqua);
        Ico("GlassIcon", glass.transform, 8, 22, PixelUI.UISprite("sea_glass"));
        Txt("GlassN", glass.transform, 20, 19, 30, 14, Dives.SeaGlass.ToString(), TankMenuStyle.Text);
        // trade 8 glass -> 1 map piece, drawn as icons: [glass 8 > piece]
        var trade = PixelUI.Button("Trade", glass.transform, tw - 64, 18, 58, PixelUI.BTN_SMALL_H, "", () =>
        {
            if (Dives.TradeGlass()) { AudioManager.Instance?.PlaySparkle(); Status("A NEW MAP PIECE!"); }
            else Status(Dives.MapComplete ? "THE MAP IS COMPLETE" : "NEED " + Dives.GLASS_PER_PIECE + " SEA GLASS", true);
        });
        Ico("G", trade.transform, 6, 4, PixelUI.UISprite("sea_glass"));
        Txt("N", trade.transform, 16, 0, 12, 18, Dives.GLASS_PER_PIECE.ToString(), PixelUI.TEXT, TextAnchor.MiddleCenter);
        Txt("To", trade.transform, 27, 0, 10, 18, ">", PixelUI.MUTED, TextAnchor.MiddleCenter);
        Ico("P", trade.transform, 40, 4, PixelUI.UISprite("map_piece"));
        bool canTrade = !Dives.MapComplete && Dives.SeaGlass >= Dives.GLASS_PER_PIECE;
        foreach (var im in trade.GetComponentsInChildren<Image>()) if (im.name == "G" || im.name == "P") im.color = canTrade ? Color.white : new Color(1, 1, 1, 0.4f);
        trade.transform.Find("N").GetComponent<Text>().color = canTrade ? PixelUI.TEXT : PixelUI.MUTED;

        IdleStatus();
        RefreshCosts();
    }

    static void GlowShimmer(RectTransform r) => r.gameObject.AddComponent<EventShimmer>();

    void IdleStatus()
    {
        int eggs = Dives.PendingEggs.Count;
        Status(eggs > 0 ? eggs + " DEEP-SEA EGG" + (eggs > 1 ? "S" : "") + " ON THE WAY!" : "");
    }

    void TapHurry(Dives.Dive d)
    {
        int c = Dives.HurryCost(d);
        if (asking != d) { asking = d; askT = 3f; RefreshCosts(); Status("TAP AGAIN TO BRING " + d.Name + " HOME NOW"); return; }
        asking = null;
        if (!Dives.Hurry(d)) { Status("NOT ENOUGH PEARLS", true); RefreshCosts(); return; }
        AudioManager.Instance?.PlaySparkle();
        Destroy(gameObject);                // close so the homecoming plays right away
    }

    void RefreshCosts()
    {
        foreach (var c in costs)
        {
            if (c.label == null) continue;
            bool ask = asking == c.dive;
            c.label.text = ask ? "SURE?" : Dives.HurryCost(c.dive).ToString();
            c.label.color = ask ? FinpalsUITheme.Current.Gold : FinpalsUITheme.Current.TextPrimary;
        }
    }

    void Update()
    {
        if (asking != null && (askT -= Time.unscaledDeltaTime) <= 0f) { asking = null; RefreshCosts(); IdleStatus(); }
        if (newDot != null && newDot.activeSelf != Satchel.AnyNew) newDot.SetActive(Satchel.AnyNew);
        bool cards = Postcards.Unseen > 0, secret = DiveChart.AnySecretReady;
        if (cardDot != null && cardDot.activeSelf != cards) cardDot.SetActive(cards);
        if (mapDot != null && mapDot.activeSelf != secret) mapDot.SetActive(secret);
        tick -= Time.unscaledDeltaTime;
        if (tick > 0f) return;
        tick = 1f;
        foreach (var l in live)
        {
            if (l.time != null) l.time.text = Dives.TimeLeft(l.dive);
            if (l.bar != null) l.bar.rectTransform.sizeDelta = new Vector2(Mathf.Round(l.w * Dives.Progress(l.dive)), l.bar.rectTransform.sizeDelta.y);
        }
        RefreshCosts();
    }
}

// the DEEP EVENT strip's rim breathes softly in the event's violet glow
public class EventShimmer : MonoBehaviour
{
    Image img;
    void Awake() { img = GetComponent<Image>(); }
    void LateUpdate()
    {
        if (img == null) return;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
        PixelUI.SetBoxColors(img, Color.Lerp(TankMenuStyle.Navy, new Color(0.3f, 0.2f, 0.55f), 0.45f + 0.2f * k), Color.Lerp(new Color(0.5f, 0.42f, 0.9f), new Color(0.75f, 0.95f, 1f), k));
    }
}
