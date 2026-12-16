using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The EXPLORER'S SATCHEL screen (see Satchel): a page per expedition zone (tabs with the zone badges
// and how many you've found), the zone's finds as a grid - found ones in their rarity colour, the rest
// dark silhouettes - and the picked find's details underneath (who found it, when, how many).
// Opened from the satchel button on the EXPEDITIONS screen or by tapping the treasure chest in the tank.
// Sits one canvas above the other expedition screens, so closing it goes back to where you were.
public class SatchelUI : DiveScreen
{
    RectTransform body;
    int zone = Dives.KELP;
    string sel;
    public static bool Open_ { get; private set; }
    public static event System.Action Closed;

    const float PW = 320, TAB_Y = 32, TAB_H = PixelUI.BTN_H, HEAD_Y = 62, GRID_Y = 76, CELL = 40, GAP = 6, INFO_Y = 122, INFO_H = 60;

    // the pages: the five everyday places + every deep-event place that's open or has something in it
    static List<int> Pages()
    {
        var l = new List<int>();
        foreach (int z in Satchel.ZoneOrder)
            if (!Dives.IsEvent(z) || Dives.ZoneOpen(z) || Satchel.FoundIn(z) > 0) l.Add(z);
        return l;
    }
    List<int> pages;

    public static void Open() => Open(-1);
    public static void Open(int page)
    {
        if (FindFirstObjectByType<SatchelUI>() != null) return;
        var s = Create<SatchelUI>("SatchelUI");
        s.pages = Pages();
        float pw = Mathf.Max(PW, 20 + s.pages.Count * 44 + (s.pages.Count - 1) * 4);
        s.BuildShell("EXPLORER'S SATCHEL", pw, INFO_Y + INFO_H + 22);
        s.canvas.sortingOrder = ORDER + 1;
        s.body = PixelUI.Rect("Body", s.panel, 0, 0, s.W, s.H);
        s.body.SetSiblingIndex(s.status.transform.GetSiblingIndex());
        // start on a page with something new on it
        foreach (int z in s.pages) if (Satchel.AnyNewIn(z)) { s.zone = z; break; }
        if (page >= 0) s.zone = page;
        s.PickDefault();
        Open_ = true;
        s.Rebuild();
    }

    protected override void OnEnable() { base.OnEnable(); Satchel.Changed += Rebuild; }
    protected override void OnDisable() { base.OnDisable(); Satchel.Changed -= Rebuild; }
    protected override void OnDestroy() { base.OnDestroy(); Open_ = false; Closed?.Invoke(); }

    void PickDefault()
    {
        var finds = Satchel.InZone(zone);
        sel = null;
        foreach (var f in finds) if (Satchel.IsNew(f.id)) { sel = f.id; break; }
        if (sel == null) foreach (var f in finds) if (Satchel.Has(f.id)) { sel = f.id; break; }
        if (sel == null && finds.Count > 0) sel = finds[0].id;
    }

    static Text Txt(string name, Transform parent, float x, float y, float w, float h, string s, Color c, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = PixelUI.Label(name, parent, x, y, w, h, s, c, PixelUI.FONT, a);
        t.raycastTarget = false;
        return t;
    }
    static Image Pic(string name, Transform parent, float x, float y, float w, float h, Sprite sp, Color c)
    {
        var im = PixelUI.Fill(name, parent, x, y, w, h, c);
        im.sprite = sp;
        return im;
    }
    static Image NewDot(Transform parent, float x, float y)
    {
        // a little 4x4 rounded pink dot: a 2x4 + 4x2 cross
        var d = PixelUI.Fill("New", parent, x + 1, y, 2, 4, new Color(1f, 0.42f, 0.55f));
        PixelUI.Fill("NewW", d.transform.parent, x, y + 1, 4, 2, new Color(1f, 0.42f, 0.55f));
        return d;
    }
    static readonly Color SILHOUETTE = new Color(0.07f, 0.1f, 0.19f, 1f);
    static Color RarityColour(FishRarity r) => FishRarityStyle.Coloured(r) ? FishRarityStyle.Accent(r) : TankMenuStyle.Text;

    protected override void Rebuild()
    {
        if (body == null) return;
        TankMenuStyle.ClearChildren(body);
        var theme = FinpalsUITheme.Current;
        float rw = W - 20;
        Color dimRim = Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Aqua, 0.18f);

        // ---- zone tabs: badge + found/total
        int np = pages.Count;
        const float TG = 4; float TW = Mathf.Floor((W - 20 - (np - 1) * TG) / np);
        for (int i = 0; i < np; i++)
        {
            int z = pages[i];
            bool on = z == zone, done = Satchel.ZoneDone(z);
            var tab = PixelUI.Button("Tab" + z, body, 10 + i * (TW + TG), TAB_Y, TW, TAB_H, "", () => { zone = z; PickDefault(); AudioManager.Instance?.PlayButton(); Rebuild(); });
            PixelUI.SetBoxColors(tab.GetComponent<Image>(), on ? TankMenuStyle.Selected : TankMenuStyle.Row, on ? TankMenuStyle.Aqua : dimRim);
            var badge = PixelUI.Icon("Zone", tab.transform, 6, (TAB_H - 13) * 0.5f, Resources.Load<Sprite>("Dive/zone_" + z), Color.white);
            badge.raycastTarget = false;
            Txt("Count", tab.transform, 21, 0, TW - 24, TAB_H, Satchel.FoundIn(z) + "/" + Satchel.TotalIn(z),
                done ? theme.Gold : on ? TankMenuStyle.Text : TankMenuStyle.Muted, TextAnchor.MiddleCenter);
            if (Satchel.AnyNewIn(z)) NewDot(tab.transform, TW - 6, 2);
        }

        // ---- the zone's name + its page bonus
        Txt("Name", body, 12, HEAD_Y, 150, 10, Dives.ZoneNames[zone] + (DiveEvent.Current == zone ? "  (EVENT!)" : ""), TankMenuStyle.Aqua);
        var pageSv = Souvenirs.ForPage(zone);
        if (Satchel.ZoneDone(zone))
            Txt("Bonus", body, W - 160, HEAD_Y, 148, 10, "PAGE COMPLETE!", theme.Gold, TextAnchor.MiddleRight);
        else
        {
            Txt("Bonus", body, W - 172, HEAD_Y, 146, 10, "FILL THE PAGE: " + (pageSv != null ? "SOUVENIR + " : "+") + Satchel.ZONE_BONUS, TankMenuStyle.Muted, TextAnchor.MiddleRight);
            PixelUI.Icon("Pearl", body, W - 23, HEAD_Y - 0.5f, PixelUI.UISprite("pearl"), Color.white).raycastTarget = false;
        }

        // ---- the grid
        var finds = Satchel.InZone(zone);
        float gx = Mathf.Round((W - (finds.Count * CELL + (finds.Count - 1) * GAP)) * 0.5f);
        for (int i = 0; i < finds.Count; i++)
        {
            var f = finds[i];
            bool have = Satchel.Has(f.id), picked = f.id == sel;
            Color rim = have ? Color.Lerp(TankMenuStyle.Row, RarityColour(f.rarity), FishRarityStyle.Coloured(f.rarity) ? 0.85f : 0.35f) : dimRim;
            if (picked) rim = Color.Lerp(rim, Color.white, 0.45f);
            string id = f.id;
            var cell = PixelUI.Button("Find_" + f.id, body, gx + i * (CELL + GAP), GRID_Y, CELL, CELL, "", () => Pick(id));
            var img = cell.GetComponent<Image>();
            PixelUI.SetBoxColors(img, picked ? TankMenuStyle.Selected : have ? TankMenuStyle.Row : Color.Lerp(TankMenuStyle.Navy, TankMenuStyle.Row, 0.5f), rim);
            Pic("Icon", cell.transform, (CELL - 32) * 0.5f, (CELL - 32) * 0.5f, 32, 32, f.Icon, have ? Color.white : SILHOUETTE).raycastTarget = false;
            int n = Satchel.Count(f.id);
            if (n > 1) Txt("Count", cell.transform, CELL - 22, CELL - 12, 19, 10, "x" + n, TankMenuStyle.Text, TextAnchor.MiddleRight);
            if (Satchel.IsNew(f.id)) NewDot(cell.transform, CELL - 7, 3);
            if (have && f.rarity == FishRarity.Tidal)
                TidalShimmer.Attach(cell.GetComponent<RectTransform>(), "satchel_" + f.id, c => { if (img != null) PixelUI.SetBoxColors(img, picked ? TankMenuStyle.Selected : TankMenuStyle.Row, c); }, null);
        }

        // ---- the picked find
        var info = PixelUI.Box("Info", body, 10, INFO_Y, rw, INFO_H, TankMenuStyle.Row, dimRim);
        info.raycastTarget = false;
        var pf = Satchel.Get(sel);
        if (pf != null)
        {
            bool have = Satchel.Has(pf.id);
            Pic("Big", info.transform, 8, (INFO_H - 32) * 0.5f, 32, 32, pf.Icon, have ? Color.white : SILHOUETTE).raycastTarget = false;
            var rar = Txt("Rarity", info.transform, rw - 90, 5, 82, 10, FishRarityStyle.Label(pf.rarity).ToUpperInvariant(), RarityColour(pf.rarity), TextAnchor.MiddleRight);
            Txt("Name", info.transform, 48, 5, rw - 140, 10, have ? pf.name : "???", have ? TankMenuStyle.Text : TankMenuStyle.Muted);
            var blurb = PixelUI.Label("Description", info.transform, 48, 16, rw - 56, 29,   // 3 lines fit above the FOUND BY line
                have ? pf.blurb + (Souvenirs.ForFind(pf.id) != null ? " (A SOUVENIR FOR YOUR TANK!)" : "") : "NOT FOUND YET. SEND AN EXPLORER TO " + Dives.The(pf.zone) + "!", have ? TankMenuStyle.Text : TankMenuStyle.Muted,
                PixelUI.FONT, TextAnchor.UpperLeft);
            blurb.horizontalOverflow = HorizontalWrapMode.Wrap;
            blurb.raycastTarget = false;
            if (have)
            {
                var e = Satchel.Info(pf.id);
                Txt("By", info.transform, 48, 46, rw - 100, 10, "FOUND BY " + e.by + " · " + Satchel.When(e.at), TankMenuStyle.Muted);
                if (e.count > 1) Txt("Owned", info.transform, rw - 50, 46, 42, 10, "x" + e.count, TankMenuStyle.Text, TextAnchor.MiddleRight);
            }
            if (have && pf.rarity == FishRarity.Tidal) rar.gameObject.AddComponent<TidalText>();
        }

        Status(Satchel.FoundCount + " OF " + Satchel.FINDS.Length + " TREASURES FOUND");
    }

    void Pick(string id)
    {
        sel = id;
        Satchel.MarkSeen(id);          // fires Changed -> Rebuild
        Rebuild();
    }
}

// a label that rolls through the TIDAL wave colours
public class TidalText : MonoBehaviour
{
    Text t;
    void Awake() { t = GetComponent<Text>(); }
    void LateUpdate() { if (t != null) t.color = FishRarityStyle.Tidal(Time.unscaledTime, 0.15f); }
}
