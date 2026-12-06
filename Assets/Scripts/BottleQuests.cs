using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// MESSAGE IN A BOTTLE: every so often (real time, so it also counts while the app is closed) a
// bottle sinks into the tank. Tap it to read the note: a small timed job ("call your fish over
// twice in 1:30"). Accept it and a little note chip at the top keeps score; finish in time for a
// pearl. Progress comes from DailyTasks.Reported. Keys: pf_bottle_next (UTC seconds).
public class BottleQuests : MonoBehaviour
{
    [Header("Timing")]
    public Vector2 everyMinutes = new Vector2(20f, 35f);
    public float firstMinutes = 6f;
    public float restMinutes = 12f;              // how long it waits on the sand

    [Header("Reward")]
    public int shells = 10;
    public int pearls = 1;

    const string K_NEXT = "pf_bottle_next";

    class Quest { public string id, text; public int target; public float seconds; public Quest(string i, string t, int n, float s) { id = i; text = t; target = n; seconds = s; } }

    static BottleQuests instance;
    SpriteRenderer bottle;
    float sinkY, restT, glintT, checkT;
    bool resting;
    // the drop: it rocks from side to side as it sinks, like a real bottle with a bit of air in it
    float sinkT, swayPhase, angle, landT = -1f, landAngle, bubbleT;
    Vector2 pos;                                     // true position (the sprite is drawn snapped to whole pixels)
    bool splashed;
    Quest offer, active;
    int progress;
    float timeLeft, doneT;

    // the note chip
    Canvas hud;
    RectTransform chip;
    Text chipText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public static bool OnSand => instance != null && instance.bottle != null;

    void Awake() { instance = this; }
    void OnEnable() { DailyTasks.Reported -= OnReported; DailyTasks.Reported += OnReported; }
    void OnDisable() { DailyTasks.Reported -= OnReported; }
    void OnDestroy() { if (instance == this) instance = null; if (hud != null) Destroy(hud.gameObject); }

    void Start()
    {
        if (!PlayerPrefs.HasKey(K_NEXT)) Schedule(firstMinutes * 60f);
        // overdue while the app was closed: arrive shortly after opening, not instantly
        else if (EconomyHub.GetLong(K_NEXT, 0) < EconomyHub.NowUtc + 20) Schedule(20f);
        BuildChip();
    }

    void Schedule(float seconds)
    {
        EconomyHub.SetLong(K_NEXT, EconomyHub.NowUtc + (long)seconds);
        PlayerPrefs.Save();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (bottle == null && active == null)
        {
            checkT -= dt;
            if (checkT <= 0f)
            {
                checkT = 2f;
                if (!EconomyHub.TankBusy && EconomyHub.NowUtc >= EconomyHub.GetLong(K_NEXT, 0) && TankEvents.CanStart) { TankEvents.Started(); Drop(); }
            }
        }
        if (bottle != null) Animate(dt);
        if (active != null)
        {
            if (doneT > 0f)
            {
                doneT -= dt;
                if (doneT <= 0f) { active = null; chip.gameObject.SetActive(false); }
            }
            else
            {
                timeLeft -= dt;
                if (timeLeft <= 0f)
                {
                    TaskToast.Show("THE NOTE WASHED AWAY...");
                    active = null; chip.gameObject.SetActive(false);
                    Schedule(Random.Range(everyMinutes.x, everyMinutes.y) * 60f);
                }
            }
            RefreshChip();
        }
    }

    // ---- the bottle -------------------------------------------------------------------------
    void Drop()
    {
        var v = EconomyHub.View;
        bottle = EconomyHub.MakeSprite("Bottle", transform, "bottle_0", 26);
        float x = Random.Range(v.xMin + 3f, v.xMax - 2f);
        bottle.transform.position = new Vector3(EconomyHub.Snap(x), v.yMax + 0.5f, 0);
        sinkY = EconomyHub.Snap(EconomyHub.FloorY + 0.14f);
        resting = false; restT = 0f;
        sinkT = 0f; swayPhase = Random.Range(0f, 6.28f); splashed = false; landT = -1f; bubbleT = 0.4f;
        angle = 25f; bottle.sprite = Tilted(angle, false); pos = bottle.transform.position;
        offer = null;
        AudioManager.Instance?.PlayBubble();
    }

    void Animate(float dt)
    {
        if (!resting)
        {
            var p = pos;
            sinkT += dt;
            var v = EconomyHub.View;
            float surface = v.yMax - (DepthFX.Instance != null ? DepthFX.Instance.topInset : 16f) / 32f;
            if (!splashed && p.y <= surface)
            {
                // it breaks the surface: rings spread out across the water, a little burst of bubbles
                splashed = true;
                WaterLens.Ripple(new Vector2(p.x, surface), 0.8f);
                WaterLens.Ripple(new Vector2(p.x + 0.4f, surface - 0.1f), WaterLens.Small);
                AudioManager.Instance?.PlayBubble();
                for (int i = 0; i < 4; i++) Bubble(new Vector2(p.x + Random.Range(-0.3f, 0.3f), surface - Random.Range(0.1f, 0.4f)));
            }
            // falls fast through the air, then slows right down in the water and rocks as it sinks:
            // it drifts the way it's leaning (like a falling leaf), cork up
            float s = sinkT * 1.7f + swayPhase;
            float speed = p.y > surface ? 2.2f : Mathf.Lerp(0.5f, 0.85f, 0.5f + 0.5f * Mathf.Cos(s * 2f));
            p.y -= speed * dt;
            if (p.y <= surface) p.x += Mathf.Cos(s) * 0.45f * dt;
            var vv = EconomyHub.View;
            p.x = Mathf.Clamp(p.x, vv.xMin + 1.5f, vv.xMax - 1.5f);
            angle = 14f + 26f * Mathf.Sin(s);                // rocks past level both ways, mostly cork-up
            bubbleT -= dt;
            if (p.y <= surface && bubbleT <= 0f)               // a bubble now and then from the cork
            {
                bubbleT = Random.Range(0.5f, 1.1f);
                float r = angle * Mathf.Deg2Rad;
                Bubble((Vector2)p + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * 0.4f);
            }
            if (p.y <= sinkY)
            {
                // it lands: a puff of sand, a little ring, and it rocks down onto its side
                p.y = sinkY; resting = true; landT = 0f; landAngle = angle;
                WaterLens.Ripple(p, WaterLens.Small);
                AudioManager.Instance?.PlayBubble();
            }
            pos = p;
            bottle.sprite = Tilted(angle, false);
            bottle.transform.position = new Vector3(EconomyHub.Snap(p.x), EconomyHub.Snap(p.y), 0);
            return;
        }
        if (landT >= 0f)
        {
            landT += dt;
            float a = landAngle * Mathf.Exp(-5f * landT) * Mathf.Cos(landT * 11f);   // settles with a little rock
            if (landT > 1f) { landT = -1f; a = 0f; }
            bottle.sprite = Tilted(a, false);
            return;
        }
        restT += dt;
        glintT -= dt;
        if (glintT <= 0f) glintT = 1.6f;
        bottle.sprite = EconomyHub.Art(glintT > 1.45f ? "bottle_1" : "bottle_0");
        if (restT > restMinutes * 60f)
        {
            Destroy(bottle.gameObject); bottle = null;
            Schedule(Random.Range(everyMinutes.x, everyMinutes.y) * 60f);
        }
    }

    // the bottle drawn leaning -40..+40 degrees (cork up = positive), crisp pixels (cosmetics_art.py)
    static Sprite Tilted(float deg, bool glint)
    {
        int i = Mathf.Clamp(Mathf.RoundToInt((deg + 40f) / 10f), 0, 8);
        var s = EconomyHub.Art("bottle_t" + i + "_" + (glint ? 1 : 0));
        return s != null ? s : EconomyHub.Art(glint ? "bottle_1" : "bottle_0");
    }

    static void Bubble(Vector2 at)
    {
        // reuse a decoration's bubble puff when one is handy (like the baby turtle does)
        foreach (var deco in Decoration.All) { if (deco != null) { deco.SpawnBubble(at, 0.4f, 0.7f); return; } }
    }

    Quest Pick()
    {
        var pool = new List<Quest>
        {
            new Quest("call", "CALL YOUR FISH OVER TWICE", 2, 90f),
            new Quest("card", "CHECK ON 3 FISH", 3, 90f),
        };
        int fish = 0, hungry = 0;
        foreach (var f in FishController.All)
        {
            if (f == null || f.State == null) continue;
            fish++;
            if (f.State.hunger >= 5f) hungry++;
        }
        if (fish >= 2) pool.Add(new Quest("soothe_fish", "SOOTHE 2 FISH", 2, 120f));
        if (hungry >= 3) pool.Add(new Quest("feed", "FEED 3 HUNGRY FISH", 3, 150f));
        var up = TankUpkeep.Instance; var cm = CurrencyManager.Instance;
        if (up != null && cm != null && up.algae >= cm.wipeDirtyCoverage) pool.Add(new Quest("wipe", "WIPE THE GLASS CLEAN", 1, 90f));
        if (up != null && up.Overgrown) pool.Add(new Quest("trim", "TRIM THE TALL SEAGRASS", 1, 90f));
        return pool[Random.Range(0, pool.Count)];
    }

    public static bool TryTap(Vector2 world)
    {
        var q = instance;
        if (q == null || q.bottle == null || !EconomyHub.Hit(q.bottle, world, 0.3f)) return false;
        if (q.offer == null) q.offer = q.Pick();
        var o = q.offer;
        AudioManager.Instance?.PlayButton();
        EconomyDialog.Show("A NOTE IN A BOTTLE",
            "\"DEAR FISHKEEPER, PLEASE " + o.text + " WITHIN " + Clock(o.seconds) + ". A PEARL FOR YOUR TROUBLE!\"",
            new EconomyDialog.Reward(q.shells, q.pearls), "ACCEPT", q.Accept, "LATER", null);
        return true;
    }

    void Accept()
    {
        if (offer == null) return;
        active = offer; offer = null; progress = 0; timeLeft = active.seconds; doneT = 0f;
        if (bottle != null) { Destroy(bottle.gameObject); bottle = null; }
        chip.gameObject.SetActive(true);
        RefreshChip();
    }

    void OnReported(string id, int amount)
    {
        if (active == null || doneT > 0f || id != active.id) return;
        progress = Mathf.Min(active.target, progress + amount);
        if (progress < active.target) return;
        Vector2 at = Camera.main != null ? (Vector2)Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.82f, 0)) : Vector2.zero;
        Rewards.Shells(shells, at + Vector2.left * 0.4f);
        Rewards.Pearls(pearls, at + Vector2.right * 0.4f);
        AudioManager.Instance?.PlayGift();
        TaskToast.Show("NOTE DONE! THANK YOU!", "pearl", pearls);
        doneT = 1.6f;
        Schedule(Random.Range(everyMinutes.x, everyMinutes.y) * 60f);
    }

    static string Clock(float seconds)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    // ---- the note chip at the top of the tank -------------------------------------------------
    void BuildChip()
    {
        hud = PixelUI.CreateCanvas("BottleNoteHUD", 22);
        var box = PixelUI.Box("NoteChip", hud.transform, 0, 0, 266, 17, PixelUI.BG, TankMenuStyle.Gold);
        chip = box.rectTransform;
        chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(0.5f, 1f);
        chip.anchoredPosition = new Vector2(0, -24);
        PixelUI.Icon("Note", chip, 6, 5, PixelUI.UISprite("note"), Color.white);
        chipText = PixelUI.Label("Text", chip, 24, 4, 236, 9, "", PixelUI.TEXT);
        foreach (var g in chip.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        chip.gameObject.SetActive(false);
    }

    void RefreshChip()
    {
        if (active == null || chipText == null) return;
        chipText.text = doneT > 0f ? "NOTE DONE!  +" + pearls + " PEARL"
            : active.text + "  " + progress + "/" + active.target + "  " + Clock(timeLeft);
    }
}
