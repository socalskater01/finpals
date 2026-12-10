using UnityEngine;
using UnityEngine.UI;

// The TIDE GUESTBOOK (see WildGuests): a tile for every wild guest - a dark silhouette until you've
// met it - and the picked guest's page: its riddle (or, once met, what it's like), how many visits it's
// paid / whether it lives here now, and a live checklist of everything it likes about a tank.
// Opened from GUESTS in the corner bubble menu.
public class GuestbookUI : DiveScreen
{
    RectTransform body;
    string sel;
    float refresh;

    const float PW = 320, TILE_Y = 30, TILE_W = 72, TILE_H = 44, TILE_GAP = 8, ROW_GAP = 6, INFO_Y = 130, INFO_H = 104;
    static readonly Color SILHOUETTE = new Color(0.07f, 0.1f, 0.19f, 1f);
    static readonly Color OK = new Color(0.45f, 0.95f, 0.6f);

    public static void Open()
    {
        if (FindFirstObjectByType<GuestbookUI>() != null) return;
        var s = Create<GuestbookUI>("GuestbookUI");
        s.BuildShell("TIDE GUESTBOOK", PW, INFO_Y + INFO_H + 22);
        s.body = PixelUI.Rect("Body", s.panel, 0, 0, s.W, s.H);
        s.body.SetSiblingIndex(s.status.transform.GetSiblingIndex());
        foreach (var g in WildGuests.GUESTS) { var e = WildGuests.Info(g.id); if (e.met && !e.seen) { s.sel = g.id; break; } }
        if (s.sel == null) s.sel = WildGuests.GUESTS[0].id;
        WildGuests.MarkSeen(s.sel);
        s.Rebuild();
    }

    protected override void OnEnable() { base.OnEnable(); WildGuests.Changed += Rebuild; }
    protected override void OnDisable() { base.OnDisable(); WildGuests.Changed -= Rebuild; }

    // the checklist is live: the tank can change while the book is open (lights, night falling...)
    void Update()
    {
        refresh += Time.unscaledDeltaTime;
        if (refresh > 2f) { refresh = 0f; Rebuild(); }
    }

    static Text Txt(string name, Transform parent, float x, float y, float w, float h, string s, Color c, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = PixelUI.Label(name, parent, x, y, w, h, s, c, PixelUI.FONT, a);
        t.raycastTarget = false;
        return t;
    }

    static Image Portrait(Transform parent, WildGuests.Guest g, float boxW, float boxH, bool met)
    {
        var sp = g.Portrait;
        float w = sp != null ? Px.ArtW(sp) : 16, h = sp != null ? Px.ArtH(sp) : 16;
        if (w > boxW - 6 || h > boxH - 4) { w *= 0.5f; h *= 0.5f; }          // the big ones at half size (still whole pixels)
        var im = PixelUI.Fill("Pic", parent, Mathf.Round((boxW - w) * 0.5f), Mathf.Round((boxH - h) * 0.5f), w, h, met ? Color.white : SILHOUETTE);
        im.sprite = sp; im.raycastTarget = false;
        return im;
    }

    protected override void Rebuild()
    {
        if (body == null) return;
        TankMenuStyle.ClearChildren(body);
        var theme = FinpalsUITheme.Current;
        float rw = W - 20;
        Color dimRim = Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Aqua, 0.18f);
        var guests = WildGuests.GUESTS;

        // ---- a tile per guest: the wild ones on top, the LEGENDARY ones in the row underneath
        int[] rowCount = new int[2], rowAt = new int[2];
        foreach (var g in guests) rowCount[g.legendary ? 1 : 0]++;
        for (int i = 0; i < guests.Length; i++)
        {
            var g = guests[i];
            var e = WildGuests.Info(g.id);
            bool picked = g.id == sel;
            int row = g.legendary ? 1 : 0, col = rowAt[row]++;
            float gx = Mathf.Round((W - (rowCount[row] * TILE_W + (rowCount[row] - 1) * TILE_GAP)) * 0.5f) + col * (TILE_W + TILE_GAP);
            float gy = TILE_Y + row * (TILE_H + ROW_GAP);
            Color rim = e.resident ? theme.Gold : g.legendary ? Color.Lerp(dimRim, theme.Gold, e.met ? 0.75f : 0.4f) : e.met ? TankMenuStyle.Aqua : dimRim;
            if (picked) rim = Color.Lerp(rim, Color.white, 0.45f);
            string id = g.id;
            var tile = PixelUI.Button("Guest_" + g.id, body, gx, gy, TILE_W, TILE_H, "", () => Pick(id));
            PixelUI.SetBoxColors(tile.GetComponent<Image>(), picked ? TankMenuStyle.Selected : e.met ? TankMenuStyle.Row : Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Row, 0.5f), rim);
            Portrait(tile.transform, g, TILE_W, TILE_H - 6, e.met);
            // visit pips along the bottom (gold when it lives here)
            for (int k = 0; k < WildGuests.VISITS_TO_STAY; k++)
            {
                bool on = e.resident || k < e.visits;
                PixelUI.Fill("Pip" + k, tile.transform, TILE_W * 0.5f - 8 + k * 6, TILE_H - 7, 4, 3,
                    e.resident ? theme.Gold : on ? TankMenuStyle.Aqua : dimRim).raycastTarget = false;
            }
            if (e.met && !e.seen)
            {
                var c = new Color(1f, 0.42f, 0.55f);
                PixelUI.Fill("New", tile.transform, TILE_W - 7, 3, 2, 4, c);
                PixelUI.Fill("NewW", tile.transform, TILE_W - 8, 4, 4, 2, c);
            }
        }

        // ---- the picked guest's page
        var pg = WildGuests.Get(sel) ?? guests[0];
        var pe = WildGuests.Info(pg.id);
        var info = PixelUI.Box("Info", body, 10, INFO_Y, rw, INFO_H, TankMenuStyle.Row, dimRim);
        info.raycastTarget = false;
        var t = info.transform;
        Txt("Name", t, 8, 5, rw - 120, 10, pe.met ? pg.name : pg.legendary ? "??? · LEGENDARY" : "???", pe.met ? (pg.legendary ? theme.Gold : TankMenuStyle.Text) : TankMenuStyle.Muted);
        string state; Color sc;
        if (pe.resident && pg.Happy) { state = "LIVES IN YOUR TANK"; sc = theme.Gold; }
        else if (pe.resident) { state = "HIDING AWAY..."; sc = theme.Gold; }
        else if (pe.met) { state = "VISITS: " + pe.visits + " OF " + WildGuests.VISITS_TO_STAY; sc = TankMenuStyle.Aqua; }
        else { state = "NOT MET YET"; sc = TankMenuStyle.Muted; }
        Txt("State", t, rw - 118, 5, 110, 10, state, sc, TextAnchor.MiddleRight);

        string words = pe.met ? pg.blurb : pg.riddle;
        if (pe.resident && !pg.Happy) words = "IT'S HIDING UNTIL THE TANK IS THE WAY IT LIKES AGAIN. CHECK THE LIST BELOW!";
        var blurb = PixelUI.Label("Words", t, 8, 17, rw - 16, 30, words, pe.met ? TankMenuStyle.Text : TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.UpperLeft);
        blurb.horizontalOverflow = HorizontalWrapMode.Wrap; blurb.raycastTarget = false;

        // the checklist
        PixelUI.Fill("Rule", t, 8, 50, rw - 16, 1, dimRim).raycastTarget = false;
        Txt("Likes", t, 8, 54, 120, 10, "IT LIKES:", TankMenuStyle.Aqua);
        int met = pg.LikesMet;
        Txt("Score", t, rw - 98, 54, 90, 10, met + " OF " + pg.likes.Length, met == pg.likes.Length ? OK : TankMenuStyle.Muted, TextAnchor.MiddleRight);
        for (int i = 0; i < pg.likes.Length; i++)
        {
            bool ok = pg.likes[i].Ok;
            float y = 66 + i * 12;
            var tick = PixelUI.Box("Tick" + i, t, 10, y + 1, 8, 8, ok ? OK : TankMenuStyle.Navy, ok ? OK : dimRim);
            tick.raycastTarget = false;
            if (ok) PixelUI.Fill("Mark", tick.transform, 2, 2, 4, 4, TankMenuStyle.Navy).raycastTarget = false;
            Txt("Like" + i, t, 24, y, rw - 32, 10, pg.likes[i].text, ok ? TankMenuStyle.Text : TankMenuStyle.Muted);
        }

        Status("MET " + WildGuests.MetCount + " OF " + guests.Length + " GUESTS  ·  " + WildGuests.ResidentCount + " LIVE HERE");
    }

    void Pick(string id)
    {
        sel = id;
        AudioManager.Instance?.PlayButton();
        WildGuests.MarkSeen(id);
        Rebuild();
    }
}
