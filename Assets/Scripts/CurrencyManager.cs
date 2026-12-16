using UnityEngine;
using UnityEngine.UI;

// SHELLS reward good care — only when it actually helps. PEARLS come from rare achievements
// (once each, saved). Every award pops a small "+N" with the shell/pearl where it happened.
// All amounts are tunable here in the Inspector; balances live in Wallet (persisted).
public class CurrencyManager : MonoBehaviour
{
    public static CurrencyManager Instance { get; private set; }

    [Header("Shells: good care (only when it actually helps)")]
    public int shellsHungryFishEats = 2;        // a hungry fish eats (a full fish ignores food: 0)
    public int shellsWipeDirtyGlass = 3;        // per swipe that really cleans a dirty glass
    [Range(0f, 1f)] public float wipeDirtyCoverage = 0.05f;   // the glass counts as dirty from here
    [Range(0f, 1f)] public float wipeMinCleaned = 0.01f;      // that swipe must clean at least this much glass
    public int shellsFirstBreeding = 50;        // either parent's first fry
    public int shellsNewLifeStage = 25;         // a fish grows into its next life stage
    public int shellsTrimGrass = 5;             // per trim swipe that really cuts seagrass
    public float trimMinCut = 1f;               // world units of blade that swipe must cut

    [Header("Pearls: seagrass (repeatable, progress saved)")]
    public int pearlsPerGrassMilestone = 1;
    public float grassCutPerPearl = 60f;        // world units of blade cut in total, per pearl

    [Header("Pearls: rare achievements (once each, saved)")]
    public int pearlsFirstElder = 5;            // raise a fish to elder
    public int pearlsFiveFish = 5;              // reach 5 fish in the tank
    public int pearlsBuyPlaceholder = 10;       // the placeholder BUY button

    Canvas popups;

    void Awake() { Instance = this; }
    void Start() { popups = PixelUI.CreateCanvas("CurrencyPopups", 20); }   // above the tank HUD, under menus

    void Update()
    {
        if (FishController.All.Count >= 5)
            Achieve("five_fish", pearlsFiveFish, new Vector2(0f, 2.5f));
    }

    // ---- events from the game --------------------------------------------------------------
    public void FishAte(Vector2 where, bool wasHungry) { if (wasHungry) { Shells(shellsHungryFishEats, where); DailyTasks.Report("feed"); } }
    public void GlassWiped(Vector2 where) { Shells(shellsWipeDirtyGlass, where); DailyTasks.Report("wipe"); }
    public void GrassTrimmed(Vector2 where) { Shells(shellsTrimGrass, where); DailyTasks.Report("trim"); }

    // Every bit of seagrass cut adds up (saved); each full grassCutPerPearl earns a pearl.
    public void GrassCut(float worldUnits, Vector2 where)
    {
        if (worldUnits <= 0f || grassCutPerPearl <= 0f) return;
        float total = PlayerPrefs.GetFloat(K_GRASS, 0f) + worldUnits;
        int pearls = 0;
        while (total >= grassCutPerPearl) { total -= grassCutPerPearl; pearls += pearlsPerGrassMilestone; }
        PlayerPrefs.SetFloat(K_GRASS, total);
        if (pearls > 0) { Wallet.AddPearls(pearls); Popup(where + Vector2.up * 0.4f, "pearl", pearls); }
        else PlayerPrefs.Save();
    }
    const string K_GRASS = "pf_grass_cut";
    public float GrassProgress01 => grassCutPerPearl > 0f ? PlayerPrefs.GetFloat(K_GRASS, 0f) / grassCutPerPearl : 0f;
    public void Bred(Vector2 where, bool firstTime) { if (firstTime) Shells(shellsFirstBreeding, where); }

    public void StageReached(FishState fish, int stage)
    {
        Vector2 at = fish.transform.position;
        Shells(shellsNewLifeStage, at);
        if (stage >= 3) Achieve("first_elder", pearlsFirstElder, at + Vector2.up * 0.4f);
    }

    // In Play mode: right-click CurrencyManager -> quick funds for testing the shop.
    [ContextMenu("Test: add 500 shells")]
    public void TestAddShells() { Wallet.AddShells(500); }

    public void BuyPearls()
    {
        // TODO: real in-app purchase here (store SDK: purchase flow, receipt validation,
        // then grant). For now it grants the pearls for free so the UI can be tested.
        Wallet.AddPearls(pearlsBuyPlaceholder);
    }

    // ---- helpers ------------------------------------------------------------------------------
    void Shells(int n, Vector2 where)
    {
        if (n <= 0) return;
        Wallet.AddShells(n);
        Popup(where, "shell", n);
    }

    void Achieve(string id, int pearls, Vector2 where)
    {
        if (Wallet.HasAchievement(id)) return;
        Wallet.Unlock(id);
        Wallet.AddPearls(pearls);
        Popup(where, "pearl", pearls);
    }

    void Popup(Vector2 world, string icon, int amount)
    {
        if (popups == null || Camera.main == null || HatchCelebration.Active) return;   // no "+50" over the hatch celebration (the coins still count)
        var crt = (RectTransform)popups.transform;
        Vector2 screen = Camera.main.WorldToScreenPoint(world);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, screen, null, out var local);

        var sprite = PixelUI.UISprite(icon);
        string txt = "+" + amount;
        float w = (sprite != null ? Px.ArtW(sprite) : 9) + 2 + txt.Length * 6;
        var go = new GameObject("Popup", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(crt, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, 12);
        rt.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y + 12f));
        PixelUI.Icon("icon", rt, 0, 1, sprite, Color.white);
        var label = PixelUI.Label("amount", rt, w - txt.Length * 6 + 1, 3, txt.Length * 6, 9, txt, PixelUI.TEXT);
        var sh = label.gameObject.AddComponent<Shadow>();                // 1px dark drop shadow for readability
        sh.effectColor = FinpalsUITheme.Current.Shadow; sh.effectDistance = new Vector2(1, -1);
        go.AddComponent<UIPopup>();
    }
}
