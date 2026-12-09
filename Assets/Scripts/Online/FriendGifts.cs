using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The quiet online side of the tank, added by EconomyHub. Only runs once the player has opened
// THE REEF or FRIENDS (pf_online_on), so nobody who never goes online makes a network call.
//  - every five minutes: collects gifts friends left (gift_collect). FEED: "BUBBLY OTTER FED
//    YOUR FISH!" and a sprinkle of flakes rains in. EGG: a GIFT EGG sinks to the sand (one at a
//    time; the rest wait in pf_friend_eggs) and hatches a fish when tapped.
//  - every half hour: shares a postcard of the tank for friends' VISIT (tank_publish): the tank
//    camera on the 480x270 pixel grid (both halves of the two-screen tank: 960x270), plus who lives there.
public class FriendGifts : MonoBehaviour
{
    public const string K_ON = "pf_online_on";
    const string K_EGGS = "pf_friend_eggs", K_PUBLISHED = "pf_tank_published";
    const float CHECK = 300f, RETRY = 600f, PUBLISH = 1800f;   // gifts every 5 min while playing

    public static FriendGifts Instance { get; private set; }

    float nextCheck = 8f, nextPublish = 20f;
    bool calling;
    readonly Queue<(string kind, string from)> show = new Queue<(string, string)>();
    float showGap;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    static bool On => PlayerPrefs.GetInt(K_ON, 0) == 1;

    void Update()
    {
        float t = Time.unscaledTime;
        bool busy = EconomyHub.TankBusy || OnlineScreen.AnyOpen;

        // hand out what arrived, one at a time, while the player is looking at the tank
        showGap -= Time.unscaledDeltaTime;
        if (!busy && showGap <= 0f && show.Count > 0) { var g = show.Dequeue(); Present(g.kind, g.from); showGap = 3f; }
        if (!busy && GiftEgg.Active == null && PendingEggs.Count > 0 && show.Count == 0 && showGap <= 0f) GiftEgg.Drop(PendingEggs[0]);

        if (!On || calling) return;
        if (t >= nextCheck && !busy) Collect();
        else if (t >= nextPublish && !busy) StartCoroutine(Publish());
    }

    void Collect()
    {
        calling = true;
        FinpalsOnline.I.Call("gift_collect", null, (ok, output, err) =>
        {
            calling = false;
            nextCheck = Time.unscaledTime + (ok ? CHECK : RETRY);
            if (!ok) return;
            foreach (var o in MiniJson.Arr(output, "gifts") ?? new List<object>())
            {
                string k = MiniJson.Str(o, "k"), from = MiniJson.Str(o, "from", "A FRIEND");
                if (k == "egg") { var l = PendingEggs; l.Add(from); SaveEggs(l); }
                show.Enqueue((k, from));
            }
        });
    }

    void Present(string kind, string from)
    {
        if (kind == "egg") { TaskToast.Show(from + " SENT YOU A GIFT EGG!", "friends_fish"); return; }
        TaskToast.Show(from + " FED YOUR FISH!", "friends_fish");
        Sprinkle();
    }

    // a friend's flakes rain in across the top of the tank (free: they don't use up the food jar)
    static void Sprinkle()
    {
        var tm = FindFirstObjectByType<TankManager>();
        if (tm == null || tm.foodPrefab == null) return;
        var v = EconomyHub.View;
        for (int i = 0; i < 5; i++)
        {
            var at = new Vector2(Mathf.Lerp(v.xMin + 1.5f, v.xMax - 1.5f, (i + UnityEngine.Random.Range(0.2f, 0.8f)) / 5f), v.yMax - 0.6f);
            var go = Instantiate(tm.foodPrefab, at, Quaternion.identity);
            var pellet = go.GetComponent<FoodPellet>();
            if (pellet != null) { pellet.kind = FishFood.Kind.Flakes; pellet.quiet = i > 0; }
        }
        FishGameplayEvents.Publish(new FishGameplayEvent(FishGameplayEventType.PlayerDroppedFood));
        AudioManager.Instance?.PlayFeed();
    }

    // ---- eggs waiting to sink in --------------------------------------------------------------
    public static List<string> PendingEggs
    {
        get
        {
            var s = PlayerPrefs.GetString(K_EGGS, "");
            return new List<string>(s.Length > 0 ? s.Split('|') : new string[0]);
        }
    }

    static void SaveEggs(List<string> l)
    {
        if (l.Count > 10) l.RemoveRange(0, l.Count - 10);
        PlayerPrefs.SetString(K_EGGS, string.Join("|", l)); PlayerPrefs.Save();
    }

    public static void EggHatched()
    {
        var l = PendingEggs;
        if (l.Count > 0) { l.RemoveAt(0); SaveEggs(l); }
    }

    // ---- the tank postcard ------------------------------------------------------------------------
    IEnumerator Publish()
    {
        nextPublish = Time.unscaledTime + PUBLISH;
        if (EconomyHub.NowUtc - EconomyHub.GetLong(K_PUBLISHED, 0) < PUBLISH * 0.9f) yield break;
        var cam = Camera.main;
        if (cam == null || cam.targetTexture != null) yield break;
        calling = true;
        yield return new WaitForEndOfFrame();
        byte[] png = null;
        var rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        try
        {
            // a panorama: both halves of the two-screen tank side by side (960x270 game pixels);
            // friends can look at all of it, or at either side on its own
            int halves = TankSpace.Halves;
            var tex = new Texture2D(1920 * halves, 1080, TextureFormat.RGB24, false);
            for (int i = 0; i < halves; i++)
            {
                if (halves > 1) TankPan.RenderAt(cam, TankSpace.CamMinX + TankSpace.ScreenWidth * i, rt);
                else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 1920 * i, 0);
            }
            tex.Apply(false);
            png = FinpalsOnline.ToPixelGrid(tex, 480 * halves);
            // too big for the server (busy tanks compress worse): share the side you're looking at instead
            if (halves > 1 && (png.Length + 2) / 3 * 4 > 690000)
            {
                var one = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                one.SetPixels(tex.GetPixels(TankSpace.HalfAt(cam.transform.position.x) * 1920, 0, 1920, 1080)); one.Apply(false);
                png = FinpalsOnline.ToPixelGrid(one);
                Destroy(one);
            }
            Destroy(tex);
        }
        catch (Exception e) { Debug.LogWarning("[FriendGifts] postcard: " + e.Message); }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }
        if (png == null) { calling = false; yield break; }

        var fish = new List<object>();
        foreach (var fc in FishController.All)
        {
            if (fc == null) continue;
            var st = fc.GetComponent<FishState>();
            fish.Add(new Dictionary<string, object> { { "n", st != null ? st.fishName : "" }, { "s", FishSpecies.IdOf(fc) ?? "" }, { "lv", FishLevels.Level(fc) } });
        }
        var data = new Dictionary<string, object> { { "img", Convert.ToBase64String(png) }, { "fish", fish } };
        FinpalsOnline.I.Call("hello", new Dictionary<string, object> { { "name", FinpalsOnline.MyName } }, (ok, _, __) =>
        {
            if (!ok) { calling = false; nextPublish = Time.unscaledTime + RETRY; return; }
            FinpalsOnline.I.Call("tank_publish", data, (ok2, ___, ____) =>
            {
                calling = false;
                if (ok2) { EconomyHub.SetLong(K_PUBLISHED, EconomyHub.NowUtc); PlayerPrefs.Save(); }
                else nextPublish = Time.unscaledTime + RETRY;
            });
        });
    }
}
