using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// THE REEF: everyone's shared TANKSHOTS. NEWEST / TOP / MINE tabs, six photos a page, tap one to
// see it full screen with its name and caption, LIKE it, REPORT it or BLOCK that player (your own:
// DELETE). Blocked players and reported photos are hidden on this device straight away; the server
// hides a photo for everyone once enough people report it.
public class ReefUI : OnlineScreen
{
    const string K_BLOCKED = "pf_reef_blocked", K_HIDDEN = "pf_reef_hidden";
    const int COLS = 3, ROWS = 2, PER = COLS * ROWS, TW = 120, TH = 67;
    static readonly string[] Tabs = { "NEWEST", "TOP", "MINE" };
    static readonly string[] Sorts = { "new", "top", "new" };

    class Post { public string id, p, n; public int c, l; public bool liked, mine; }
    readonly Dictionary<string, List<System.Action<Texture2D>>> waiting = new Dictionary<string, List<System.Action<Texture2D>>>();

    int tab, page;
    bool more, loading;
    int reqId;
    readonly List<Post> posts = new List<Post>();
    readonly Dictionary<string, Texture2D> full = new Dictionary<string, Texture2D>();
    readonly Dictionary<string, Texture2D> thumbs = new Dictionary<string, Texture2D>();
    readonly Button[] tabButtons = new Button[3];
    RectTransform grid, detail;
    GameObject prev, next;
    Text pageLabel;

    public static void Open() { if (!AnyOpen) Create<ReefUI>("ReefUI").Build(); }

    void Build()
    {
        BuildShell("THE REEF", 428, 252);
        float tx = (W - 3 * 72 - 2 * 6) * 0.5f;
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            tabButtons[i] = PixelUI.Button("Tab" + i, panel, tx + i * 78, 27, 72, PixelUI.BTN_SMALL_H, Tabs[i], () => { tab = k; page = 0; Load(); });
        }
        grid = PixelUI.Rect("Grid", panel, 0, 48, W, 180);
        pageLabel = PixelUI.Label("Page", panel, W * 0.5f - 30, 226, 60, 15, "", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleCenter);
        // an arrow either side of "PAGE 2", only there when there's a page that way
        prev = PixelUI.Arrow("Prev", panel, W * 0.5f - 41, 233.5f, false, () => { page--; Load(); }).gameObject;
        next = PixelUI.Arrow("Next", panel, W * 0.5f + 41, 233.5f, true, () => { page++; Load(); }).gameObject;
        prev.SetActive(false); next.SetActive(false);
        status.rectTransform.anchoredPosition = new Vector2(10, -200);
        Load();
    }

    protected override void OnDestroy()
    {
        foreach (var t in full.Values) if (t != null) Destroy(t);
        foreach (var t in thumbs.Values) if (t != null) Destroy(t);
        base.OnDestroy();
    }

    // ---- the list -------------------------------------------------------------------------
    void Load()
    {
        page = Mathf.Max(0, page);
        for (int i = 0; i < 3; i++) SeaGlassUI.Tab(tabButtons[i].GetComponent<Image>(), tabButtons[i].transform.Find("label").GetComponent<Text>(), i == tab);
        TankMenuStyle.ClearChildren(grid);
        posts.Clear();
        prev.SetActive(false); next.SetActive(false);
        pageLabel.text = "";
        Status("DIVING DOWN TO THE REEF...");
        loading = true;
        int my = ++reqId;
        var data = new Dictionary<string, object> { { "sort", Sorts[tab] }, { "page", page }, { "per", PER } };
        if (tab == 2) data["mine"] = true;
        data["have"] = ReefCache.ThumbIds();                 // thumbnails this phone already has
        FinpalsOnline.I.Call("reef_list", data, (ok, output, err) =>
        {
            if (this == null || my != reqId) return;
            loading = false;
            if (!ok) { Status(FinpalsOnline.ErrorText(err), true); return; }
            more = MiniJson.Bool(output, "more");
            var blocked = List(K_BLOCKED); var hidden = List(K_HIDDEN);
            foreach (var o in MiniJson.Arr(output, "posts") ?? new List<object>())
            {
                var p = new Post
                {
                    id = MiniJson.Str(o, "id"), p = MiniJson.Str(o, "p"), n = MiniJson.Str(o, "n", "A FISH FAN"),
                    c = (int)MiniJson.Num(o, "c"), l = (int)MiniJson.Num(o, "l"),
                    liked = MiniJson.Bool(o, "liked"), mine = MiniJson.Bool(o, "mine")
                };
                string th = MiniJson.Str(o, "th", null);           // the small picture, sent with the list
                if (th != null) { try { ReefCache.Put("t_" + p.id, System.Convert.FromBase64String(th)); } catch { } }
                if (!p.mine && (blocked.Contains(p.p) || hidden.Contains(p.id))) continue;
                posts.Add(p);
            }
            Status(posts.Count == 0 ? (tab == 2 ? "SHARE A TANKSHOT AND IT SHOWS UP HERE!" : page > 0 ? "THAT'S EVERY PHOTO!" : "NO PHOTOS YET. BE THE FIRST!") : "");
            prev.SetActive(page > 0); next.SetActive(more);
            pageLabel.text = page > 0 || more ? "PAGE " + (page + 1) : "";
            DrawGrid();
        });
    }

    void DrawGrid()
    {
        TankMenuStyle.ClearChildren(grid);
        float gap = 12, x0 = Mathf.Round((W - COLS * TW - (COLS - 1) * gap) * 0.5f);
        for (int i = 0; i < posts.Count && i < PER; i++)
        {
            var p = posts[i];
            float x = x0 + (i % COLS) * (TW + gap), y = (i / COLS) * (TH + 22);
            var cell = PixelUI.Rect("Post", grid, x, y, TW, TH + 14);
            var pic = Picture("Thumb", cell, 0, 0, TW, TH);
            pic.raycastTarget = true;
            var b = pic.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { AudioManager.Instance?.PlayButton(); OpenDetail(p); });
            if (p.c > 0) Shadowed("Cap", pic.transform, 3, TH - 11, TW - 6, 9, FinpalsOnline.Captions[Mathf.Clamp(p.c, 0, FinpalsOnline.Captions.Length - 1)], TextAnchor.LowerLeft);
            PixelUI.Label("Name", cell, 0, TH + 3, TW - 30, 9, p.n, TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleLeft);
            HeartCount(cell, TW, TH + 3, p);
            Fetch(p, pic);
        }
    }

    static void HeartCount(Transform parent, float right, float y, Post p)
    {
        var t = PixelUI.Label("Likes", parent, right - 30, y, 30, 9, p.l.ToString(), p.liked ? new Color32(255, 140, 170, 255) : (Color)PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleRight);
        float tw = Mathf.Ceil(t.preferredWidth);
        SeaGlassUI.Heart(parent, right - tw - 9, y + 1, p.liked ? new Color32(255, 110, 150, 255) : (Color)PixelUI.MUTED);
    }

    // the thumbnail: memory, then the phone's cache, then (older posts without one) the full picture shrunk
    void Fetch(Post p, RawImage into)
    {
        if (thumbs.TryGetValue(p.id, out var t) && t != null) { Show(into, t); return; }
        var cached = FinpalsOnline.Png(ReefCache.Get("t_" + p.id));
        if (cached != null) { thumbs[p.id] = cached; Show(into, cached); return; }
        FetchFull(p, tex =>
        {
            if (thumbs.TryGetValue(p.id, out var have) && have != null) { if (into != null) Show(into, have); return; }
            var th = Shrink(tex, Mathf.Max(1, tex.width / TW));
            ReefCache.Put("t_" + p.id, th.EncodeToPNG());
            thumbs[p.id] = th;
            if (into != null) Show(into, th);
        });
    }

    // the full picture: memory, the phone's cache, or downloaded once (and cached; a post never changes)
    void FetchFull(Post p, System.Action<Texture2D> done)
    {
        if (full.TryGetValue(p.id, out var t) && t != null) { done(t); return; }
        var cached = FinpalsOnline.Png(ReefCache.Get("f_" + p.id));
        if (cached != null) { full[p.id] = cached; done(cached); return; }
        if (waiting.TryGetValue(p.id, out var q)) { q.Add(done); return; }
        waiting[p.id] = new List<System.Action<Texture2D>> { done };
        FinpalsOnline.I.Call("reef_image", new Dictionary<string, object> { { "id", p.id } }, (ok, output, err) =>
        {
            if (this == null) return;
            var list = waiting[p.id]; waiting.Remove(p.id);
            if (!ok) return;
            string b64 = MiniJson.Str(output, "img", null);
            var tex = FromBase64(b64);
            if (tex == null) return;
            try { ReefCache.Put("f_" + p.id, System.Convert.FromBase64String(b64)); } catch { }
            full[p.id] = tex;
            foreach (var cb in list) cb(tex);
        });
    }

    // ---- one photo, full screen -----------------------------------------------------------
    void OpenDetail(Post p)
    {
        CloseDetail();
        detail = TankMenuStyle.Stretch("Detail", canvas.transform);
        detail.gameObject.AddComponent<Image>().color = Color.black;
        var picRt = TankMenuStyle.Stretch("Picture", detail);
        var pic = picRt.gameObject.AddComponent<RawImage>();
        pic.raycastTarget = false;
        pic.color = Color.black;
        FetchFull(p, tex => { if (pic != null) Show(pic, tex); });

        var safe = TankMenuStyle.Stretch("Safe", detail);
        var sa = canvas.gameObject.GetComponent<MenuSafeArea>();
        if (sa == null) sa = canvas.gameObject.AddComponent<MenuSafeArea>();
        sa.Bind(safe);

        // top: who, and their caption
        var top = PixelUI.Box("Top", safe, 8, 8, 220, 30, TankMenuStyle.Navy, TankMenuStyle.Aqua);
        PixelUI.Label("Name", top.transform, 8, 5, 204, 9, p.n, PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleLeft);
        string cap = FinpalsOnline.Captions[Mathf.Clamp(p.c, 0, FinpalsOnline.Captions.Length - 1)];
        PixelUI.Label("Caption", top.transform, 8, 16, 204, 9, cap.Length > 0 ? cap : " ", TankMenuStyle.Gold, PixelUI.FONT, TextAnchor.MiddleLeft);

        // bottom-right: the actions
        var bar = PixelUI.Rect("Bar", safe, 0, 0, 1, 1);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(1, 0);
        bar.anchoredPosition = new Vector2(-8, 8);
        float bw = 64, bh = 18, gap = 6;
        int n = p.mine ? 3 : 4;
        bar.sizeDelta = new Vector2(n * bw + (n - 1) * gap, bh);
        float x = 0;
        PixelUI.Button("Back", bar, x, 0, bw, bh, "BACK", CloseDetail); x += bw + gap;
        Button like = null;
        like = PixelUI.Button("Like", bar, x, 0, bw, bh, LikeText(p), () => Like(p, like)); x += bw + gap;
        if (p.mine)
            Confirm("Delete", bar, x, 0, bw, bh, "DELETE", () => { ReefCache.Remove("t_" + p.id); ReefCache.Remove("f_" + p.id); Act("reef_delete", p, "PHOTO DELETED."); });
        else
        {
            Confirm("Report", bar, x, 0, bw, bh, "REPORT", () => { Add(K_HIDDEN, p.id); Act("reef_report", p, "THANKS! WE'LL TAKE A LOOK."); }); x += bw + gap;
            Confirm("Block", bar, x, 0, bw, bh, "BLOCK", () => { Add(K_BLOCKED, p.p); CloseDetail(); TaskToast.Show("YOU WON'T SEE " + p.n + " ANY MORE.", "reef_coral"); Load(); });
        }
    }

    void CloseDetail() { if (detail != null) Destroy(detail.gameObject); detail = null; }

    static string LikeText(Post p) => (p.liked ? "LIKED " : "LIKE ") + p.l;

    void Like(Post p, Button b)
    {
        if (p.mine) { TaskToast.Show("THAT'S YOUR OWN PHOTO!", "reef_coral"); return; }
        FinpalsOnline.I.Call("reef_like", new Dictionary<string, object> { { "id", p.id } }, (ok, output, err) =>
        {
            if (this == null) return;
            if (!ok) { TaskToast.Show(FinpalsOnline.ErrorText(err), "reef_coral"); return; }
            p.liked = !p.liked;
            p.l = (int)MiniJson.Num(output, "likes", p.l + (p.liked ? 1 : -1));
            if (b != null) SetLabel(b, LikeText(p));
            if (p.liked) AudioManager.Instance?.PlayBubble();
            DrawGrid();
        });
    }

    void Act(string action, Post p, string done)
    {
        FinpalsOnline.I.Call(action, new Dictionary<string, object> { { "id", p.id } }, (ok, _, err) =>
        {
            if (this == null) return;
            TaskToast.Show(ok ? done : FinpalsOnline.ErrorText(err), "reef_coral");
            if (ok) { CloseDetail(); Load(); }
        });
    }

    // ---- device-only lists ----------------------------------------------------------------
    static HashSet<string> List(string key)
    {
        var s = PlayerPrefs.GetString(key, "");
        return new HashSet<string>(s.Length > 0 ? s.Split(',') : new string[0]);
    }

    static void Add(string key, string v)
    {
        if (string.IsNullOrEmpty(v)) return;
        var l = new List<string>(List(key));
        if (l.Contains(v)) return;
        l.Add(v);
        if (l.Count > 300) l.RemoveRange(0, l.Count - 300);
        PlayerPrefs.SetString(key, string.Join(",", l)); PlayerPrefs.Save();
    }
}
