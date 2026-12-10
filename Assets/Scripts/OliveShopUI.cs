using UnityEngine;
using UnityEngine.UI;

// OLIVE'S GARDEN CART - the octopus shopkeeper's shop, opened by tapping her in the tank.
// Same pixel canvas and Sea Glass panels as Sheldon's shack, with leafy green accents.
//   header : Olive (breathing / waving portrait), her name, a speech bubble she types into
//   tabs   : FOOD (fish food packs) / GARDEN (plants + plant food) / FRIENDS (toys + cleaner shrimp)
//   cards  : picture, name, what you have, price (this visit's special is 25% off), BUY
//            tap a card's picture and she tells you about it
//   footer : your shells / pearls, when she's leaving, BYE
// Plants and toys go straight to placement in the tank (like any decoration) when bought.
public class OliveShopUI : MonoBehaviour
{
    public static OliveShopUI Instance { get; private set; }
    public static bool IsOpenNow => Instance != null && Instance.IsOpen;
    public bool IsOpen { get; private set; }

    static Color BG => FinpalsUITheme.Current.BackgroundPanel;
    static Color DEEP => FinpalsUITheme.Current.BackgroundDeep;
    static Color CARD => FinpalsUITheme.Current.BackgroundCard;
    static Color BTN => FinpalsUITheme.Current.ButtonSecondary;
    static Color TEXT => FinpalsUITheme.Current.TextPrimary;
    static Color MUTED => FinpalsUITheme.Current.TextMuted;
    static Color PAPER => FinpalsUITheme.Current.BackgroundRaised;
    static Color DIM => FinpalsUITheme.Current.BorderMuted;
    static readonly Color LEAF = new Color32(120, 220, 140, 255);
    static readonly Color SALE = new Color32(255, 150, 120, 255);

    const int PW = 412, PH = 282, CW = 95, CH = 118;     // cards wide enough for the full names in the game font

    static readonly string[] HELLO =
    {
        "OH HELLO, DEAR! MIND THE TENTACLES, THEY'RE FRIENDLY.",
        "FRESH FROM MY KELP GARDEN! EIGHT ARMS, ALL FULL OF GOODIES.",
        "YOUR TANK LOOKS LOVELY. IT COULD USE A LITTLE GREEN, THOUGH...",
        "I GREW EVERY ONE OF THESE MYSELF. WELL, THE PLANTS ANYWAY.",
        "A HAPPY FISH IS A WELL-FED FISH. AND A WELL-PLAYED FISH!",
    };
    static readonly string[] THANKS =
    {
        "WONDERFUL CHOICE! WATER IT WITH LOVE. WELL... IT'S ALREADY WET.",
        "THANK YOU, DEAR! COME BACK SOON.",
        "OH, YOUR FISH WILL ADORE THAT!",
        "ONE MORE FOR THE GARDEN!",
    };
    static readonly string[] SHORT = { "OH DEAR, NOT QUITE ENOUGH SHELLS.", "A PEARL SHORT, I'M AFRAID. NEXT TIME!" };
    static readonly string[] TABS = { "FOOD", "GARDEN", "FRIENDS", "TOYS", "TIDAL" };

    class Card { public OliveStock.Ware ware; public Image box, icon; public Text name, sub, btnLabel; public Button btn; public Transform t; }

    GameObject root;
    RectTransform panel;
    Image portrait;
    CurrencyCounterUI shellCounter, pearlCounter;
    Text speech, timerText;
    readonly Button[] tabs = new Button[5];
    Button pagePrev, pageNext;
    Text pageLabel;
    int page;
    readonly Card[] cards = new Card[4];
    Sprite[] pIdle, pWave;
    string said = "";
    float typed, portraitT, waveT;
    int tab;
    OliveMerchant olive;
    OliveStock stock;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    public static void Show(OliveMerchant m)
    {
        if (m == null || !m.IsReady) return;
        if (Instance == null) new GameObject("OliveShopUI").AddComponent<OliveShopUI>();
        Instance.Open(m);
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Open(OliveMerchant m)
    {
        olive = m; stock = m.Stock;
        if (root == null) Build();
        IsOpen = true;
        FishCardController.Instance?.Menu.CloseImmediately();
        root.SetActive(true);
        // open on the tab with this visit's special
        SelectTab(stock.special != null ? (int)stock.special.tab : 0);
        Say(HELLO[Random.Range(0, HELLO.Length)] + (stock.special != null ? " TODAY: " + stock.special.name + " 25% OFF!" : ""));
        waveT = 1.2f;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        root.SetActive(false);
        if (olive != null) olive.Wave();
    }

    void Say(string s) { said = s; typed = 0f; }

    void LateUpdate()
    {
        if (root == null || !root.activeSelf) return;
        var canvas = root.GetComponentInParent<Canvas>();
        float pixels = Mathf.Max(1, Mathf.Min(canvas.scaleFactor,
            Mathf.Floor((Screen.safeArea.height - 32) / PH), Mathf.Floor((Screen.safeArea.width - 32) / PW)));
        panel.localScale = Vector3.one * (pixels / canvas.scaleFactor);
    }

    void Update()
    {
        if (!IsOpen) return;
        if (olive == null || olive.IsLeaving) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        float dt = Time.unscaledDeltaTime;
        typed += dt * 45f;
        speech.text = said.Substring(0, Mathf.Min(said.Length, (int)typed));
        portraitT += dt;
        if (waveT > 0f) { waveT -= dt; portrait.sprite = pWave[(int)(waveT * 5f) % 2]; }
        else portrait.sprite = pIdle[(int)(portraitT * 1.6f) % 2];
        shellCounter.SetAmount(Wallet.Shells); pearlCounter.SetAmount(Wallet.Pearls);
        int secs = Mathf.CeilToInt(olive.StayLeft);
        timerText.text = "LEAVING IN " + (secs / 60) + ":" + (secs % 60).ToString("00");
        foreach (var c in cards) if (c != null && c.ware != null) Refresh(c);
    }

    // ---------------- what a card says right now
    static string Have(OliveStock.Ware w)
    {
        switch (w.what)
        {
            case OliveStock.What.FoodPack: return "HAVE " + FishFood.Count(w.food);
            case OliveStock.What.PlantFood:
                if (!GrowingPlant.PlantFoodActive) return "LASTS A DAY";
                long left = EconomyHub.GetLong(GrowingPlant.K_FOOD, 0) - EconomyHub.NowUtc;
                return (left / 3600) + "H " + (left % 3600 / 60) + "M LEFT";
            case OliveStock.What.Critter:
                var cm = CritterManager.Instance; var cr = (Critter)w.item;
                return cm == null ? "" : "HAVE " + cm.Count(cr) + "/" + cr.maxCount;
            default:
                if (ShopGate.Owns(w.item)) return "IN YOUR TANK";
                if (w.tab == OliveStock.Tab.Garden) return "GROWS SLOWLY";
                return FishRarityStyle.Coloured(w.item.ShopRarity) ? RarityWord(w.item) : "A FISH TOY";
        }
    }

    static string RarityWord(ShopItem it) => FishRarityStyle.Label(it.ShopRarity).ToUpperInvariant();

    static bool SoldOut(OliveStock.Ware w)
    {
        if (w.what == OliveStock.What.Decor) return ShopGate.Owns(w.item);
        if (w.what == OliveStock.What.Critter) { var cm = CritterManager.Instance; return cm == null || cm.Full((Critter)w.item); }
        return false;
    }

    void Refresh(Card c)
    {
        var w = c.ware;
        bool gone = SoldOut(w);
        bool can = !gone && Wallet.CanAfford(w.shells, w.pearls);
        c.sub.text = Have(w);
        c.sub.color = w.item != null && FishRarityStyle.Coloured(w.item.ShopRarity) && !gone ? ShopItemCard.Accent(w.item) : MUTED;   // rarity line in its colour
        c.btnLabel.text = gone ? (w.what == OliveStock.What.Critter ? "FULL" : "OWNED") : "BUY";
        GoldPrimaryButton.Apply(c.btn, can, FinpalsUITheme.Current.ButtonDisabled, DIM, MUTED);
        c.icon.color = gone ? new Color(1, 1, 1, 0.4f) : Color.white;
    }

    void Buy(Card c)
    {
        var w = c.ware;
        if (w == null || SoldOut(w)) return;
        if (!Wallet.CanAfford(w.shells, w.pearls)) { Say(SHORT[w.pearls > Wallet.Pearls ? 1 : 0]); return; }
        switch (w.what)
        {
            case OliveStock.What.FoodPack:
                if (!Wallet.TrySpend(w.shells, w.pearls)) return;
                FishFood.Add(w.food, w.amount);
                FishFood.Selected = w.food;                       // ready to use: the jar switches to it
                AudioManager.Instance?.PlayCoins();
                Say(THANKS[Random.Range(0, THANKS.Length)] + " IT'S IN YOUR FOOD JAR.");
                break;
            case OliveStock.What.PlantFood:
                if (!Wallet.TrySpend(w.shells, w.pearls)) return;
                GrowingPlant.FeedPlants(OliveStock.PLANT_FOOD_HOURS);
                AudioManager.Instance?.PlayCoins();
                Say(GrowingPlant.All.Count > 0 ? "SPRINKLED! WATCH THEM SHOOT UP." : "SAVED FOR YOUR PLANTS - WELL, THEY'D GROW FASTER IF YOU HAD SOME!");
                break;
            case OliveStock.What.Critter:
                if (CritterManager.Instance == null || !CritterManager.Instance.Buy((Critter)w.item, w.shells, w.pearls)) return;
                AudioManager.Instance?.PlayCoins();
                Say(w.item.id == "cleaner_shrimp" ? "SAY HELLO TO YOUR NEW LITTLE CLEANER!" : "SAY HELLO TO YOUR NEW FRIEND! BE GENTLE WITH THEM.");
                break;
            default:
                var d = w.item as Decoration;
                if (d == null || DecorationManager.Instance == null) return;
                Close();                                           // off to the tank to place it
                if (!DecorationManager.Instance.Buy(d, w.shells, w.pearls)) return;
                AudioManager.Instance?.PlayCoins();
                break;
        }
        waveT = 1.2f;
        DailyTasks.Report("olive");
    }

    // ---------------- build
    void SelectTab(int i)
    {
        tab = i;
        for (int k = 0; k < tabs.Length; k++) SeaGlassUI.Tab(tabs[k].GetComponent<Image>(), tabs[k].transform.Find("label").GetComponent<Text>(), k == i);
        page = 0;
        ShowPage();
    }

    // four cards a page; < 1/3 > under the cards when a tab has more
    void ShowPage()
    {
        var list = stock.wares.FindAll(w => (int)w.tab == tab);
        int pages = Mathf.Max(1, (list.Count + cards.Length - 1) / cards.Length);
        page = Mathf.Clamp(page, 0, pages - 1);
        for (int k = 0; k < cards.Length; k++)
        {
            int i = page * cards.Length + k;
            Fill(cards[k], i < list.Count ? list[i] : null);
        }
        bool many = pages > 1;
        pagePrev.gameObject.SetActive(many); pageNext.gameObject.SetActive(many); pageLabel.gameObject.SetActive(many);
        pageLabel.text = (page + 1) + "/" + pages;
        pagePrev.interactable = page > 0; pageNext.interactable = page < pages - 1;
    }

    void Turn(int d)
    {
        AudioManager.Instance?.PlayButton();
        page += d;
        ShowPage();
    }

    void Build()
    {
        var canvas = PixelUI.CreateCanvas("OliveCanvas", 105);
        canvas.transform.SetParent(transform, false);
        var safe = TankMenuStyle.Stretch("SafeArea", canvas.transform);
        canvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);
        pIdle = Frames("portrait_idle"); pWave = Frames("portrait_wave");

        root = new GameObject("Garden cart", typeof(RectTransform));
        root.transform.SetParent(safe, false);
        var rrt = (RectTransform)root.transform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        var dim = root.AddComponent<Button>(); dim.transition = Selectable.Transition.None;
        dim.onClick.AddListener(Close);

        var box = PixelUI.Box("Panel", root.transform, 0, 0, PW, PH, BG, LEAF);
        box.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        panel = box.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        var p = panel.transform;

        PixelUI.Box("PortraitFrame", p, 8, 8, 92, 92, DEEP, LEAF);
        portrait = PixelUI.Icon("Portrait", p, 10, 10, pIdle[0], Color.white);
        portrait.rectTransform.sizeDelta = new Vector2(88, 88);
        PixelUI.Label("Name", p, 108, 9, 150, 14, OliveMerchant.NAME, LEAF, PixelUI.FONT_BIG);
        PixelUI.Label("Title", p, 108, 26, 200, 9, "THE SHOPKEEPER", MUTED);
        PixelUI.Box("Speech", p, 108, 38, PW - 116, 62, PAPER, LEAF);
        speech = PixelUI.Label("Line", p, 114, 44, PW - 128, 52, "", TEXT);
        speech.horizontalOverflow = HorizontalWrapMode.Wrap;

        for (int i = 0; i < TABS.Length; i++)
        {
            int k = i;
            tabs[i] = PixelUI.Button("Tab" + i, p, 8 + i * 56, 105, 53, PixelUI.BTN_SMALL_H, TABS[i], () => { AudioManager.Instance?.PlayButton(); SelectTab(k); });
        }
        // the TIDAL tab's label rolls like a wave
        tabs[4].transform.Find("label").gameObject.AddComponent<TidalLabel>();
        timerText = PixelUI.Label("Timer", p, PW - 122, 110, 114, 9, "", MUTED, PixelUI.FONT, TextAnchor.UpperRight);
        for (int i = 0; i < 4; i++) cards[i] = BuildCard(p, 8 + i * (CW + 4), 128);

        shellCounter = CurrencyCounterUI.Create(p, false); shellCounter.Place(8, 250);
        pearlCounter = CurrencyCounterUI.Create(p, true); pearlCounter.Place(8 + CurrencyCounterUI.Width + 6, 250);
        TankMenuStyle.Button("Bye", p, PW - 82, 250, 74, 24, "BYE!", Close);
        pagePrev = PixelUI.Arrow("PagePrev", p, 196, 262, false, () => Turn(-1));      // the game's one arrow
        pageLabel = PixelUI.Label("Page", p, 210, 258, 80, 9, "1/1", MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        pageNext = PixelUI.Arrow("PageNext", p, 304, 262, true, () => Turn(1));
        root.SetActive(false);
    }

    Card BuildCard(Transform p, float x, float y)
    {
        var c = new Card();
        c.box = PixelUI.Box("Card", p, x, y, CW, CH, CARD, DIM);
        c.t = c.box.transform;
        var ask = PixelUI.Button("Ask", c.t, 2, 2, CW - 4, 37, "", () => { if (c.ware != null) { Say(c.ware.blurb); waveT = 0.6f; } });
        PixelUI.SetBoxColors(ask.GetComponent<Image>(), Color.clear, Color.clear);   // an invisible tap area over the picture
        c.icon = PixelUI.Icon("Icon", c.t, 0, 0, null, Color.white);
        c.icon.raycastTarget = false;
        var q = PixelUI.Label("Ask?", c.t, 5, 4, 10, 9, "?", MUTED, PixelUI.FONT, TextAnchor.UpperLeft);   // tap the picture to ask Olive
        q.raycastTarget = false;
        c.name = PixelUI.Label("Name", c.t, 2, 41, CW - 4, 9, "", TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        c.sub = PixelUI.Label("Sub", c.t, 2, 53, CW - 4, 9, "", MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        c.btn = PixelUI.Button("Buy", c.t, 6, CH - 6 - PixelUI.BTN_SMALL_H, CW - 12, PixelUI.BTN_SMALL_H, "BUY", () => Buy(c));
        PixelUI.SetBoxColors(c.btn.GetComponent<Image>(), BTN, FinpalsUITheme.Current.BorderBright);
        c.btnLabel = c.btn.transform.Find("label").GetComponent<Text>();
        return c;
    }

    void Fill(Card c, OliveStock.Ware w)
    {
        c.ware = w;
        c.box.gameObject.SetActive(w != null);
        if (w == null) return;
        foreach (Transform ch in c.t) if (ch.name.StartsWith("$")) Destroy(ch.gameObject);
        var icon = w.icon != null ? PixelUI.UISprite(w.icon) : w.item != null ? w.item.ShopIcon : null;
        float iw = icon != null ? Px.ArtW(icon) : 16, ih = icon != null ? Px.ArtH(icon) : 16;
        float k = iw * 2 <= CW - 8 && ih * 2 <= 36 ? 2f : 1f;
        c.icon.sprite = icon;
        c.icon.rectTransform.sizeDelta = new Vector2(iw * k, ih * k);
        c.icon.rectTransform.anchoredPosition = new Vector2(Mathf.Round((CW - iw * k) * 0.5f), -Mathf.Round(3 + (36 - ih * k) * 0.5f));
        // full name, never cut off: too wide for one line -> two lines (split at the space nearest the middle)
        string nm = w.what == OliveStock.What.FoodPack ? w.name + " x" + w.amount : w.name;
        c.name.text = nm;
        int lines = 1;
        if (c.name.preferredWidth > CW - 6 && nm.IndexOf(' ') > 0)
        {
            int best = -1;
            for (int i = 0; i < nm.Length; i++)
                if (nm[i] == ' ' && (best < 0 || Mathf.Abs(i - nm.Length / 2) < Mathf.Abs(best - nm.Length / 2))) best = i;
            c.name.text = nm.Substring(0, best) + "\n" + nm.Substring(best + 1);
            lines = 2;
        }
        PixelUI.Place(c.name.rectTransform, 2, 41, CW - 4, lines == 1 ? 9 : 22);
        PixelUI.Place(c.sub.rectTransform, 2, lines == 1 ? 55 : 67, CW - 4, 9);
        c.name.color = w == stock.special ? SALE : TEXT;
        // rare and up: the card rim and the rarity line in the rarity colour
        bool rare = w.item != null && FishRarityStyle.Coloured(w.item.ShopRarity);
        var boxImg = c.box.GetComponent<Image>();
        PixelUI.SetBoxColors(boxImg, CARD, rare ? ShopItemCard.Accent(w.item) : DIM);
        // TIDAL: the rolling-wave rim, the foam crest and the rising bubbles (cards are reused: clear the last one's)
        var oldShimmer = c.box.GetComponent<TidalShimmer>();
        if (oldShimmer != null) Destroy(oldShimmer);
        foreach (Transform ch in c.t) if (ch.name == "TidalCrest" || ch.name == "TidalBubble") Destroy(ch.gameObject);
        if (w.item != null && w.item.ShopRarity == FishRarity.Tidal)
            TidalShimmer.Attach(c.box.rectTransform, w.item.id, col => PixelUI.SetBoxColors(boxImg, CARD, col), c.sub);
        if (w == stock.special)
        {
            var tag = PixelUI.Box("$Tag", c.t, CW - 38, 4, 34, 13, SALE, SALE);       // fits "-25%" with room on both sides
            PixelUI.Label("label", tag.transform, 0, 0, 34, 13, "-" + w.percentOff + "%", DEEP, PixelUI.FONT, TextAnchor.MiddleCenter);
        }
        // price
        float pw = 0;
        if (w.shells > 0) pw += 13 + w.shells.ToString().Length * 6 - 1;
        if (w.shells > 0 && w.pearls > 0) pw += 6;
        if (w.pearls > 0) pw += 11 + w.pearls.ToString().Length * 6 - 1;
        float px = Mathf.Round((CW - pw) * 0.5f), py = 80;
        if (w.shells > 0)
        {
            PixelUI.Icon("$S", c.t, px, py, PixelUI.UISprite("shell"), Color.white);
            PixelUI.Label("$SA", c.t, px + 13, py + 2, 40, 9, w.shells.ToString(), TEXT);
            px += 13 + w.shells.ToString().Length * 6 - 1 + 6;
        }
        if (w.pearls > 0)
        {
            PixelUI.Icon("$P", c.t, px, py + 1, PixelUI.UISprite("pearl"), Color.white);
            PixelUI.Label("$PA", c.t, px + 11, py + 2, 40, 9, w.pearls.ToString(), TEXT);
        }
        Refresh(c);
    }

    static Sprite[] Frames(string n)
    {
        var a = new Sprite[2];
        for (int i = 0; i < 2; i++) a[i] = Resources.Load<Sprite>("Olive/" + n + "_" + i);
        return a;
    }
}

// a label whose colour rolls between deep blue and aqua like a wave (Olive's TIDAL tab)
public class TidalLabel : MonoBehaviour
{
    Text t;
    void Awake() { t = GetComponent<Text>(); }
    void LateUpdate() { if (t != null) t.color = FishRarityStyle.Tidal(Time.unscaledTime, 0.2f); }
}
