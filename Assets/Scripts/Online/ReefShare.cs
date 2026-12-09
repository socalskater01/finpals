using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// SHARE TO THE REEF: opened from the polaroid's REEF button after a TANKSHOT. Shows the picture,
// lets the player pick one of the preset captions (< >), says plainly that everyone will see it
// with their friendly name, and POSTs it. Typed captions never go online: the upload is the clean
// copy PhotoMode keeps without the words.
public class ReefShare : OnlineScreen
{
    const string K_CAP = "pf_reef_cap";
    byte[] png, thumb;
    int cap;
    Text capPreview, capLabel;
    Button post, cancel;
    bool sending;

    public static void Open(byte[] png)
    {
        if (png == null || png.Length == 0) { TaskToast.Show("TAKE A NEW TANKSHOT TO SHARE IT!", "reef_coral"); return; }
        var s = Create<ReefShare>("ReefShare");
        s.png = png;
        s.Build();
    }

    void Build()
    {
        BuildShell("SHARE TO THE REEF", 300, 236);
        var tex = Own(FinpalsOnline.Png(png));
        var pic = Picture("Picture", panel, 30, 28, 240, 135);
        Show(pic, tex);
        capPreview = Shadowed("CaptionPreview", pic.transform, 6, 122, 228, 9, "", TextAnchor.LowerLeft);

        cap = Mathf.Clamp(PlayerPrefs.GetInt(K_CAP, 1), 0, FinpalsOnline.Captions.Length - 1);
        PixelUI.Arrow("Prev", panel, 41, 177, false, () => Step(-1));
        capLabel = PixelUI.Label("Caption", panel, 56, 169, 188, 16, "", PixelUI.TEXT, PixelUI.FONT, TextAnchor.MiddleCenter);
        PixelUI.Arrow("Next", panel, 259, 177, true, () => Step(1));

        PixelUI.Label("Notice", panel, 14, 189, W - 28, 9,
            "EVERYONE CAN SEE IT, AS " + FinpalsOnline.MyName, TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.MiddleCenter);

        cancel = TankMenuStyle.Button("Cancel", panel, 30, 204, 112, 18, "CANCEL", Close);
        post = TankMenuStyle.Button("Post", panel, 158, 204, 112, 18, "POST", Post, positive: true);
        Step(0);
    }

    void Step(int d)
    {
        int n = FinpalsOnline.Captions.Length;
        cap = ((cap + d) % n + n) % n;
        string c = FinpalsOnline.Captions[cap];
        capLabel.text = c.Length > 0 ? c : "NO CAPTION";
        capLabel.color = c.Length > 0 ? PixelUI.TEXT : PixelUI.MUTED;
        capPreview.text = c;
    }

    void Post()
    {
        if (sending) return;
        sending = true;
        Enable(post, false); Enable(cancel, false);
        PlayerPrefs.SetInt(K_CAP, cap);
        Status("SHARING...");
        thumb = Thumb();
        var on = FinpalsOnline.I;
        on.Call("hello", new Dictionary<string, object> { { "name", FinpalsOnline.MyName } }, (ok, _, err) =>
        {
            if (this == null) return;
            if (!ok) { Fail(err); return; }
            on.Call("reef_post", new Dictionary<string, object> { { "img", Convert.ToBase64String(png) }, { "th", Convert.ToBase64String(thumb) }, { "cap", cap } }, (ok2, posted, err2) =>
            {
                if (this == null) return;
                if (!ok2) { Fail(err2); return; }
                string id = MiniJson.Str(posted, "id", null);           // our own photo: already on this phone
                if (id != null) { ReefCache.Put("f_" + id, png); ReefCache.Put("t_" + id, thumb); }
                TaskToast.Show("SHARED TO THE REEF!", "reef_coral");
                DailyHooks();
                Destroy(gameObject);
            });
        });
    }

    // the gallery's 120x67 thumbnail (box-averaged), sent with the photo so the REEF list can carry it
    byte[] Thumb()
    {
        var src = FinpalsOnline.Png(png);
        if (src == null) return new byte[0];
        var th = Shrink(src, Mathf.Max(1, src.width / 120));
        var bytes = th.EncodeToPNG();
        Destroy(src); Destroy(th);
        return bytes;
    }

    void Fail(string err)
    {
        sending = false;
        Enable(post, true); Enable(cancel, true);
        Status(FinpalsOnline.ErrorText(err), true);
    }

    static void DailyHooks() { PlayerPrefs.SetInt("pf_reef_posts", PlayerPrefs.GetInt("pf_reef_posts", 0) + 1); PlayerPrefs.Save(); }
}
