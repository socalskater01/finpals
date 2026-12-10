using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// FRIENDS: your friendly name (NEW NAME rerolls it from the preset words) and your 6-letter friend
// code; type a friend's code to ADD them. Each friend row: VISIT (a postcard of their tank and who
// lives there), FEED (once a day: flakes rain into their tank next time they play), EGG (once a
// day: a GIFT EGG that hatches a fish in their tank) and remove.
public class FriendsUI : OnlineScreen
{
    const int ROWS = 5;
    class Friend { public string id, name; public bool fed, egg; }

    readonly List<Friend> friends = new List<Friend>();
    Text nameLabel, codeLabel;
    InputField codeField;
    Button addButton;
    GameObject prev, next;
    Text pageLabel;
    RectTransform list, visit;
    int page;
    bool busy;

    public static void Open() { if (!AnyOpen) Create<FriendsUI>("FriendsUI").Build(); }

    void Build()
    {
        BuildShell("FRIENDS", 400, 252);

        // you
        PixelUI.Label("YouH", panel, 14, 28, 60, 9, "YOUR NAME", TankMenuStyle.Muted);
        nameLabel = PixelUI.Label("You", panel, 14, 39, 180, 9, FinpalsOnline.MyName, TankMenuStyle.Text);
        PixelUI.Button("Rename", panel, 14, 50, 80, PixelUI.BTN_SMALL_H, "NEW NAME", Rename);
        PixelUI.Label("CodeH", panel, 120, 28, 100, 9, "YOUR FRIEND CODE", TankMenuStyle.Muted);
        codeLabel = PixelUI.Label("Code", panel, 120, 39, 100, 14, "......", TankMenuStyle.Gold, PixelUI.FONT_BIG);

        // add a friend
        PixelUI.Label("AddH", panel, 246, 28, 140, 9, "ADD A FRIEND'S CODE", TankMenuStyle.Muted);
        codeField = Field(panel, 246, 38, 84, PixelUI.BTN_SMALL_H);
        addButton = TankMenuStyle.Button("Add", panel, 336, 38, 50, PixelUI.BTN_SMALL_H, "ADD", Add, positive: true);

        PixelUI.Fill("Rule", panel, 14, 72, W - 28, 1, TankMenuStyle.Muted * new Color(1, 1, 1, 0.5f));
        list = PixelUI.Rect("List", panel, 0, 78, W, ROWS * 26);
        pageLabel = PixelUI.Label("Page", panel, W * 0.5f - 30, 212, 60, 15, "", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleCenter);
        prev = PixelUI.Arrow("Prev", panel, W * 0.5f - 41, 219.5f, false, () => { page--; DrawList(); }).gameObject;
        next = PixelUI.Arrow("Next", panel, W * 0.5f + 41, 219.5f, true, () => { page++; DrawList(); }).gameObject;
        prev.SetActive(false); next.SetActive(false);

        Status("SAYING HELLO...");
        Hello(() => Refresh());
    }

    InputField Field(Transform parent, float x, float y, float w, float h)
    {
        var box = PixelUI.Box("CodeField", parent, x, y, w, h, TankMenuStyle.Row, TankMenuStyle.Aqua);
        var text = PixelUI.Label("Text", box.transform, 6, 0, w - 12, h, "", TankMenuStyle.Text, PixelUI.FONT, TextAnchor.MiddleLeft);
        text.raycastTarget = false;
        var ph = PixelUI.Label("Placeholder", box.transform, 6, 0, w - 12, h, "ABC123", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleLeft);
        var f = box.gameObject.AddComponent<InputField>();
        f.textComponent = text; f.placeholder = ph; f.targetGraphic = box;
        f.characterLimit = 6;
        f.contentType = InputField.ContentType.Alphanumeric;
        f.onValidateInput = (s, i, ch) => char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '\0';
        f.onEndEdit.AddListener(_ => { if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Add(); });
        return f;
    }

    void Hello(System.Action then)
    {
        FinpalsOnline.I.Call("hello", new Dictionary<string, object> { { "name", FinpalsOnline.MyName } }, (ok, output, err) =>
        {
            if (this == null) return;
            if (!ok) { Status(FinpalsOnline.ErrorText(err), true); return; }
            codeLabel.text = MiniJson.Str(output, "code", "......");
            then?.Invoke();
        });
    }

    void Rename()
    {
        string n = FinpalsOnline.MyName, r;
        do r = FinpalsOnline.RandomName(); while (r == n);
        FinpalsOnline.MyName = r;
        nameLabel.text = r;
        Hello(null);
    }

    void Refresh()
    {
        Status("LOOKING FOR YOUR FRIENDS...");
        FinpalsOnline.I.Call("friend_list", null, (ok, output, err) =>
        {
            if (this == null) return;
            if (!ok) { Status(FinpalsOnline.ErrorText(err), true); return; }
            friends.Clear();
            foreach (var o in MiniJson.Arr(output, "friends") ?? new List<object>())
                friends.Add(new Friend { id = MiniJson.Str(o, "id"), name = MiniJson.Str(o, "name", "A FRIEND"), fed = MiniJson.Bool(o, "fed"), egg = MiniJson.Bool(o, "egg") });
            Status(friends.Count == 0 ? "SHARE YOUR CODE WITH A FRIEND, OR ADD THEIRS!" : "");
            DrawList();
        });
    }

    void Add()
    {
        string code = (codeField.text ?? "").Trim().ToUpperInvariant();
        if (busy) return;
        if (code.Length != 6) { Status("A FRIEND CODE HAS 6 LETTERS AND NUMBERS.", true); return; }
        busy = true; Enable(addButton, false);
        Status("FINDING " + code + "...");
        FinpalsOnline.I.Call("friend_add", new Dictionary<string, object> { { "code", code } }, (ok, output, err) =>
        {
            if (this == null) return;
            busy = false; Enable(addButton, true);
            if (!ok) { Status(FinpalsOnline.ErrorText(err), true); return; }
            codeField.text = "";
            TaskToast.Show(MiniJson.Str(output, "name", "A FRIEND") + " IS YOUR FRIEND NOW!", "friends_fish");
            Refresh();
        });
    }

    void DrawList()
    {
        TankMenuStyle.ClearChildren(list);
        int pages = Mathf.Max(1, (friends.Count + ROWS - 1) / ROWS);
        page = Mathf.Clamp(page, 0, pages - 1);
        prev.SetActive(page > 0); next.SetActive(page < pages - 1);
        pageLabel.text = pages > 1 ? "PAGE " + (page + 1) : "";
        for (int i = 0; i < ROWS; i++)
        {
            int k = page * ROWS + i;
            if (k >= friends.Count) break;
            var f = friends[k];
            var row = PixelUI.Box("Row", list, 14, i * 26, W - 28, 24, TankMenuStyle.Row, FinpalsUITheme.Current.BorderMuted);
            var rt = row.transform;
            PixelUI.Label("Name", rt, 8, 7, 130, 9, f.name, TankMenuStyle.Text, PixelUI.FONT, TextAnchor.MiddleLeft);
            float x = W - 28 - 4;
            x -= 20; Confirm("Remove", rt, x, 3, 18, PixelUI.BTN_SMALL_H, "X", () => Remove(f));
            x -= 58; var egg = PixelUI.Button("Egg", rt, x, 3, 54, PixelUI.BTN_SMALL_H, f.egg ? "SENT" : "EGG", () => Gift(f, "egg"));
            x -= 58; var feed = PixelUI.Button("Feed", rt, x, 3, 54, PixelUI.BTN_SMALL_H, f.fed ? "FED" : "FEED", () => Gift(f, "feed"));
            x -= 58; PixelUI.Button("Visit", rt, x, 3, 54, PixelUI.BTN_SMALL_H, "VISIT", () => Visit(f));
            Enable(egg, !f.egg); Enable(feed, !f.fed);
        }
    }

    void Remove(Friend f)
    {
        FinpalsOnline.I.Call("friend_remove", new Dictionary<string, object> { { "id", f.id } }, (ok, _, err) =>
        {
            if (this == null) return;
            if (!ok) { Status(FinpalsOnline.ErrorText(err), true); return; }
            friends.Remove(f); DrawList();
            Status(friends.Count == 0 ? "SHARE YOUR CODE WITH A FRIEND, OR ADD THEIRS!" : "");
        });
    }

    void Gift(Friend f, string kind)
    {
        if (kind == "feed" ? f.fed : f.egg) return;
        FinpalsOnline.I.Call("gift_send", new Dictionary<string, object> { { "id", f.id }, { "kind", kind } }, (ok, _, err) =>
        {
            if (this == null) return;
            if (!ok && err != "already") { Status(FinpalsOnline.ErrorText(err), true); return; }
            if (kind == "feed") f.fed = true; else f.egg = true;
            if (ok)
            {
                AudioManager.Instance?.PlayBubble();
                TaskToast.Show(kind == "feed" ? "YOU FED " + f.name + "'S FISH!" : "A GIFT EGG IS ON ITS WAY TO " + f.name + "!", "friends_fish");
            }
            else Status(FinpalsOnline.ErrorText(err), true);
            DrawList();
            if (visit != null) BuildVisitButtons(f);
        });
    }

    // ---- visiting a friend's tank (the postcard they last shared) ---------------------------
    RectTransform visitBar;

    void Visit(Friend f)
    {
        CloseVisit();
        visit = TankMenuStyle.Stretch("Visit", canvas.transform);
        visit.gameObject.AddComponent<Image>().color = Color.black;
        var picRt = TankMenuStyle.Stretch("Picture", visit);
        var pic = picRt.gameObject.AddComponent<RawImage>();
        pic.color = Color.black; pic.raycastTarget = false;
        var safe = TankMenuStyle.Stretch("Safe", visit);
        var sa = canvas.gameObject.GetComponent<MenuSafeArea>();
        if (sa == null) sa = canvas.gameObject.AddComponent<MenuSafeArea>();
        sa.Bind(safe);

        var top = PixelUI.Box("Top", safe, 8, 8, 240, 30, TankMenuStyle.Navy, TankMenuStyle.Aqua);
        PixelUI.Label("Name", top.transform, 8, 5, 224, 9, f.name + "'S TANK", PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleLeft);
        var who = PixelUI.Label("Fish", top.transform, 8, 16, 224, 9, "VISITING...", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleLeft);

        visitBar = PixelUI.Rect("Bar", safe, 0, 0, 1, 1);
        visitBar.anchorMin = visitBar.anchorMax = visitBar.pivot = new Vector2(1, 0);
        visitBar.anchoredPosition = new Vector2(-8, 8);
        BuildVisitButtons(f);

        long since = ReefCache.TankTime(f.id);              // the copy on this phone (the server skips the picture if it's current)
        FinpalsOnline.I.Call("friend_tank", new Dictionary<string, object> { { "id", f.id }, { "since", since } }, (ok, output, err) =>
        {
            if (this == null || visit == null) return;
            if (!ok) { who.text = FinpalsOnline.ErrorText(err); who.horizontalOverflow = HorizontalWrapMode.Wrap; return; }
            Texture2D tex;
            if (MiniJson.Bool(output, "same")) tex = Own(FinpalsOnline.Png(ReefCache.Tank(f.id, since)));
            else
            {
                string b64 = MiniJson.Str(output, "img", null);
                tex = Own(FromBase64(b64));
                if (tex != null) { try { ReefCache.PutTank(f.id, (long)MiniJson.Num(output, "t"), System.Convert.FromBase64String(b64)); } catch { } }
            }
            if (tex != null) { pic.texture = tex; pic.color = Color.white; ShowPostcard(pic, tex, safe); }
            var names = new List<string>();
            foreach (var o in MiniJson.Arr(output, "fish") ?? new List<object>())
            {
                string n = MiniJson.Str(o, "n", "");
                int lv = (int)MiniJson.Num(o, "lv", 1);
                if (n.Length > 0) names.Add(n.ToUpperInvariant() + (lv > 1 ? " LV" + lv : ""));
            }
            who.text = names.Count == 0 ? "NO FISH TO SEE" : string.Join(", ", names.Count > 4 ? names.GetRange(0, 4).ToArray() : names.ToArray()) + (names.Count > 4 ? " +" + (names.Count - 4) : "");
            float tw = Mathf.Max(224, Mathf.Ceil(who.preferredWidth));
            PixelUI.Place((RectTransform)top.transform, 8, 8, tw + 16, 30);
        });
    }

    void BuildVisitButtons(Friend f)
    {
        if (visitBar == null) return;
        TankMenuStyle.ClearChildren(visitBar);
        float bw = 64, bh = 18, gap = 6, x = 0;
        visitBar.sizeDelta = new Vector2(3 * bw + 2 * gap, bh);
        PixelUI.Button("Back", visitBar, x, 0, bw, bh, "BACK", CloseVisit); x += bw + gap;
        var feed = PixelUI.Button("Feed", visitBar, x, 0, bw, bh, f.fed ? "FED" : "FEED", () => Gift(f, "feed")); x += bw + gap;
        var egg = PixelUI.Button("Egg", visitBar, x, 0, bw, bh, f.egg ? "EGG SENT" : "GIFT EGG", () => Gift(f, "egg"));
        Enable(feed, !f.fed); Enable(egg, !f.egg);
    }

    void CloseVisit() { if (visit != null) Destroy(visit.gameObject); visit = null; visitBar = null; }

    // A postcard of a two-screen tank is a panorama (960x270): look at ALL of it (letterboxed), or
    // at the LEFT side or the REEF side on its own, full screen. A one-screen postcard just fills it.
    void ShowPostcard(RawImage pic, Texture2D tex, RectTransform safe)
    {
        bool pano = tex.width >= tex.height * 2.6f;
        var fit = pic.GetComponent<AspectRatioFitter>();
        if (fit == null) fit = pic.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        if (!pano) { pic.uvRect = new Rect(0, 0, 1, 1); fit.aspectRatio = tex.width / (float)tex.height; return; }

        var row = PixelUI.Rect("Views", safe, 0, 0, 1, 1);
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(1, 1);
        row.anchoredPosition = new Vector2(-8, -8);
        float bw = 44, bh = PixelUI.BTN_SMALL_H, gap = 4;
        row.sizeDelta = new Vector2(3 * bw + 2 * gap, bh);
        var buttons = new Button[3];
        string[] names = { "ALL", "LEFT", "REEF" };
        System.Action<int> pick = null;
        pick = v =>
        {
            pic.uvRect = v == 0 ? new Rect(0, 0, 1, 1) : new Rect(v == 1 ? 0f : 0.5f, 0, 0.5f, 1);
            // the whole panorama fits inside the screen (bars above and below); a side fills it
            fit.aspectMode = v == 0 ? AspectRatioFitter.AspectMode.FitInParent : AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (v == 0 ? tex.width : tex.width * 0.5f) / tex.height;
            for (int i = 0; i < 3; i++) Enable(buttons[i], i != v);   // the one showing is greyed
        };
        for (int i = 0; i < 3; i++) { int v = i; buttons[i] = PixelUI.Button(names[i], row, i * (bw + gap), 0, bw, bh, names[i], () => pick(v)); }
        pick(0);
    }
}
