using UnityEngine;
using UnityEngine.UI;

// SHELDON'S SHELL SHACK â€” the hermit crab merchant's store, opened by tapping him in the tank.
// Same pixel canvas as the other menus (1 UI unit = 1 game pixel), with shared
// Sea Glass panels and warm accents for his wares.
//   header  : Sheldon himself (animated: breathing, blinking, snip-snapping a wave when you buy),
//             his name, your shells / pearls, and a speech bubble he types his lines into
//   middle  : 3 treasure cards â€” icon, name, -N% tag, old price struck through, new price, BUY
//   bottom  : PEARL SWAP (shells for a pearl, a few in stock) and the MYSTERY SHELL (pearls in,
//             a surprise out)
//   footer  : when he's leaving, BYE!
// His stock (MerchantStock) belongs to this visit; it's gone when he crawls away.
public class MerchantUI : MonoBehaviour
{
    public static MerchantUI Instance { get; private set; }
    public bool IsOpen { get; private set; }

    // Shared Sea Glass surfaces, with warm accents for Sheldon.
    static Color BG => FinpalsUITheme.Current.BackgroundPanel;
    static Color DEEP => FinpalsUITheme.Current.BackgroundDeep;
    static Color CARD => FinpalsUITheme.Current.BackgroundCard;
    static Color BTN => FinpalsUITheme.Current.ButtonSecondary;
    static Color GOLD => FinpalsUITheme.Current.Gold;
    static Color GOLD_DIM => FinpalsUITheme.Current.BorderMuted;
    static Color TEXT => FinpalsUITheme.Current.TextPrimary;
    static Color MUTED => FinpalsUITheme.Current.TextMuted;
    static Color PAPER => FinpalsUITheme.Current.BackgroundRaised;
    static Color INK => FinpalsUITheme.Current.TextPrimary;
    static Color SALE => FinpalsUITheme.Current.WarmAccent;

    const int PW = 340, PH = 282;

    static readonly string[] HELLO =
    {
        "AHOY, SHELL SEEKER! FINEST WARES IN ALL SEVEN PUDDLES.",
        "PSST... I DON'T SHOW THESE TO JUST ANY FISH KEEPER.",
        "EVERYTHING MUST GO! THIS SHELL IS GETTING HEAVY.",
        "FRESH FROM THE DEEP. WELL... MOSTLY FRESH.",
        "WELCOME TO SHELDON'S SHELL SHACK! NO REFUNDS. NO PINCHING.",
        "OH! A CUSTOMER! I'VE BEEN CRAWLING FOR DAYS.",
    };
    static readonly string[] THANKS =
    {
        "PLEASURE DOING BUSINESS!", "A FINE CHOICE, FRIEND!", "SNIP SNAP, IT'S YOURS!",
        "YOU HAVE EXCELLENT TASTE. LIKE ME.", "SOLD! DON'T TELL THE OTHER CRABS.",
    };
    static readonly string[] SHORT =
    {
        "HMM... YOU'RE A FEW SHELLS SHORT, FRIEND.", "NO PEARLS, NO DEAL. CRAB RULES.",
        "COME BACK WHEN YOUR POCKETS RATTLE.",
    };

    class Card { public MerchantStock.Deal deal; public Image icon, box; public Button btn; public Text btnLabel, name; public GameObject soldStamp; }

    GameObject root;
    HermitShopWindow window;
    public UpgradesUI Catalog => window != null ? window.Catalog : null;
    Image portrait;
    Text speech, shellText, pearlText, timerText, swapLeft, mysteryLeft, swapBtnLabel, mysteryBtnLabel;
    Button swapBtn, mysteryBtn;
    readonly Card[] cards = new Card[3];
    Sprite[] pIdle, pWave;
    string said = "";
    float typed, portraitT, waveT;
    HermitMerchant crab;
    MerchantStock stock;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    public static void Show(HermitMerchant m)
    {
        if (m == null || !m.IsReady) return;
        if (Instance == null) new GameObject("MerchantUI").AddComponent<MerchantUI>();
        Instance.Open(m);
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Open(HermitMerchant m)
    {
        crab = m; stock = m.Stock;
        if (root == null) Build();
        Fill();
        root.SetActive(false);
        IsOpen = true;
        FishCardController.Instance?.Menu.CloseImmediately();
        window.Open();
        Say(HELLO[Random.Range(0, HELLO.Length)]);
        waveT = 1.2f;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        root.SetActive(false);
        window.Hide();
        if (crab != null) crab.Wave();                 // waves you off
    }

    public void ShowSpecials()
    {
        if (!IsOpen) return;
        window.Hide(); root.SetActive(true);
    }
    public void ShowCatalog()
    {
        if (!IsOpen) return;
        root.SetActive(false); window.Open();
    }
    void Say(string s) { said = s; typed = 0f; }

    void LateUpdate()
    {
        if (root == null || !root.activeSelf) return;
        var canvas = root.GetComponentInParent<Canvas>();
        float pixels = Mathf.Max(1, Mathf.Min(canvas.scaleFactor,
            Mathf.Floor((Screen.safeArea.height - 32) / PH), Mathf.Floor((Screen.safeArea.width - 32) / PW)));
        root.transform.Find("Panel").localScale = Vector3.one * (pixels / canvas.scaleFactor);
    }

    void Update()
    {
        if (!IsOpen) return;
        if (crab == null || crab.IsLeaving) { Close(); return; }
        if (root.activeSelf && Input.GetKeyDown(KeyCode.Escape)) { ShowCatalog(); return; }
        float dt = Time.unscaledDeltaTime;

        // his lines type out
        typed += dt * 45f;
        int n = Mathf.Min(said.Length, (int)typed);
        speech.text = said.Substring(0, n);

        // portrait: breathing and blinking, or snip-snapping a wave
        portraitT += dt;
        if (waveT > 0f) { waveT -= dt; portrait.sprite = pWave[(int)(waveT * 8f) % 4]; }
        else
        {
            int k = (int)(portraitT * 2.5f) % 12;
            portrait.sprite = pIdle[k == 7 ? 2 : k == 3 ? 1 : (k % 2 == 0 ? 0 : 3)];
        }

        shellText.text = Wallet.Shells.ToString();
        pearlText.text = Wallet.Pearls.ToString();
        int secs = Mathf.CeilToInt(crab.StayLeft);
        timerText.text = "LEAVING IN " + (secs / 60) + ":" + (secs % 60).ToString("00");

        foreach (var c in cards)
        {
            if (c == null || c.deal == null) continue;
            bool owned = Owned(c.deal.item);
            bool gone = c.deal.sold || owned;
            c.soldStamp.SetActive(gone);
            c.icon.color = gone ? new Color(1, 1, 1, 0.35f) : Color.white;
            bool can = !gone && Wallet.CanAfford(c.deal.shells, c.deal.pearls);
            c.btnLabel.text = gone ? (owned && !c.deal.sold ? "OWNED" : "SOLD") : "BUY";
            Style(c.btn, can, gone);
        }
        swapLeft.text = stock.swapLeft + " LEFT";
        mysteryLeft.text = stock.mysteryLeft + " LEFT";
        Style(swapBtn, stock.swapLeft > 0 && Wallet.Shells >= stock.swapShells, stock.swapLeft <= 0);
        Style(mysteryBtn, stock.mysteryLeft > 0 && Wallet.Pearls >= stock.mysteryPearls, stock.mysteryLeft <= 0);
        swapBtnLabel.text = stock.swapLeft > 0 ? "TRADE" : "ALL GONE";
        mysteryBtnLabel.text = stock.mysteryLeft > 0 ? "OPEN" : "ALL GONE";
    }

    // filled gold when you can afford it; dim when it's gone
    static void Style(Button b, bool can, bool gone)
    {
        GoldPrimaryButton.Apply(b, can && !gone, FinpalsUITheme.Current.ButtonDisabled,
            FinpalsUITheme.Current.BorderMuted, MUTED);
    }

    static bool Owned(ShopItem it)
    {
        if (it is Decoration d) return DecorationManager.Instance != null && DecorationManager.Instance.Owned(d);
        if (it is WaterEffect w) return WaterEffectManager.Instance != null && WaterEffectManager.Instance.Owned(w);
        return false;                                  // fish can always be bought
    }

    // ---------------- actions ----------------
    void BuyDeal(Card c)
    {
        var d = c.deal;
        if (d == null || d.sold || Owned(d.item)) return;
        if (!Wallet.CanAfford(d.shells, d.pearls)) { Say(SHORT[Random.Range(0, SHORT.Length)]); return; }
        bool ok = false;
        if (d.item is Decoration deco)
        {
            Close();                                   // off to the tank to place it
            ok = DecorationManager.Instance != null && DecorationManager.Instance.Buy(deco, d.shells, d.pearls);
        }
        else if (d.item is WaterEffect w) ok = WaterEffectManager.Instance != null && WaterEffectManager.Instance.Buy(w, d.shells, d.pearls);
        else if (d.item is FishSpecies f) ok = FishShop.Instance != null && FishShop.Instance.Buy(f, d.shells, d.pearls);
        if (!ok) return;
        d.sold = true;
        AudioManager.Instance?.PlayCoins();
        Thanks();
    }

    void Swap()
    {
        if (stock.swapLeft <= 0) return;
        if (!Wallet.TrySpendShells(stock.swapShells)) { Say(SHORT[0]); return; }
        Wallet.AddPearls(1);
        stock.swapLeft--;
        AudioManager.Instance?.PlayCoins();
        Say(stock.swapLeft > 0 ? "ONE SHINY PEARL, FRESH FROM MY POCKET." : "THAT WAS MY LAST PEARL. I'M A CRAB OF MY WORD.");
        waveT = 1.2f;
    }

    void OpenMystery()
    {
        var cfg = MerchantVisits.Instance;
        if (stock.mysteryLeft <= 0 || cfg == null) return;
        if (!Wallet.TrySpendPearls(stock.mysteryPearls)) { Say(SHORT[1]); return; }
        stock.mysteryLeft--;
        waveT = 1.2f;
        var reg = SpeciesRegistry.Get();
        float r = Random.value;
        if (r < cfg.mysteryRareFishChance && reg != null && reg.rare.Count > 0 && GiftManager.Instance != null)
        {
            var sp = reg.rare[Random.Range(0, reg.rare.Count)];
            GiftManager.Instance.SpawnRare(sp, crab.HeadPosition);
            AudioManager.Instance?.PlayGift();
            Say("WHOA! A RARE " + sp.displayName.ToUpperInvariant() + " SWAM OUT! EVEN I'M JEALOUS.");
        }
        else if (r < cfg.mysteryRareFishChance + cfg.mysteryPearlChance)
        {
            int p = Random.Range(cfg.mysteryPearlsMin, cfg.mysteryPearlsMax + 1);
            Wallet.AddPearls(p);
            AudioManager.Instance?.PlaySparkle();
            Say("OOH, " + p + " PEARLS! THE SEA LIKES YOU TODAY.");
        }
        else
        {
            int s = Random.Range(cfg.mysteryShellsMin, cfg.mysteryShellsMax + 1);
            Wallet.AddShells(s);
            AudioManager.Instance?.PlayCoins();
            Say(s + " SHELLS! A HANDSOME HAUL, IF I SAY SO MYSELF.");
        }
    }

    void Thanks() { Say(THANKS[Random.Range(0, THANKS.Length)]); waveT = 1.2f; }

    // ---------------- build ----------------
    void Build()
    {
        var canvas = PixelUI.CreateCanvas("MerchantCanvas", 105);          // over the menus, under toasts
        canvas.transform.SetParent(transform, false);
        var safe = TankMenuStyle.Stretch("SafeArea", canvas.transform);
        canvas.gameObject.AddComponent<MenuSafeArea>().Bind(safe);
        window = TankMenuShell.Layer<HermitShopWindow>(safe,"HermitCatalog");
        window.Build(this); window.gameObject.SetActive(false);
        pIdle = LoadFrames("portrait_idle"); pWave = LoadFrames("portrait_wave");

        root = new GameObject("Shack", typeof(RectTransform));
        root.transform.SetParent(safe, false);
        var rrt = (RectTransform)root.transform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        MenuAquariumLight.Create(root.transform);
        var dimBtn = root.AddComponent<Button>(); dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(ShowCatalog);                                // tap outside: bye

        var panel = PixelUI.Box("Panel", root.transform, 0, 0, PW, PH, BG, GOLD);
        panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        var prt = panel.rectTransform;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;
        var p = panel.transform;

        // --- header: Sheldon, his name, your purse, his speech bubble
        PixelUI.Box("PortraitFrame", p, 8, 8, 96, 76, DEEP, GOLD);
        portrait = PixelUI.Icon("Portrait", p, 10, 10, pIdle[0], Color.white);
        PixelUI.Label("Name", p, 112, 9, 150, 14, HermitMerchant.NAME, GOLD, PixelUI.FONT_BIG);
        PixelUI.Label("Title", p, 112, 26, 150, 9, "TRAVELLING SHELL MERCHANT", MUTED);
        PixelUI.Icon("ShellIcon", p, 8, 257, PixelUI.UISprite("shell"), Color.white);
        shellText = PixelUI.Label("Shells", p, 23, 259, 60, 9, "0", TEXT);
        PixelUI.Icon("PearlIcon", p, 90, 257, PixelUI.UISprite("pearl"), Color.white);
        pearlText = PixelUI.Label("Pearls", p, 104, 259, 60, 9, "0", TEXT);
        PixelUI.Box("Speech", p, 112, 38, 220, 46, PAPER, GOLD);
        PixelUI.Fill("tail0", p, 109, 58, 4, 1, GOLD);                     // the bubble's tail, pointing at him
        PixelUI.Fill("tail1", p, 110, 59, 3, 1, PAPER);
        PixelUI.Fill("tail2", p, 110, 60, 3, 1, GOLD);
        speech = PixelUI.Label("Line", p, 118, 44, 208, 36, "", INK);
        speech.horizontalOverflow = HorizontalWrapMode.Wrap;
        speech.lineSpacing = 1f;

        PixelUI.Label("Treasures", p, 8, 95, 160, 9, "TODAY'S TREASURES", GOLD);
        timerText = PixelUI.Label("Timer", p, 180, 95, 152, 9, "", MUTED, PixelUI.FONT, TextAnchor.UpperRight);

        // --- 3 treasure cards
        for (int i = 0; i < 3; i++) cards[i] = BuildCard(p, 8 + i * 110, 107);

        // --- pearl swap / mystery shell
        PixelUI.Box("SwapBox", p, 8, 205, 159, 32, CARD, GOLD_DIM);
        var pearl = PixelUI.Icon("SwapPearl", p, 14, 210, PixelUI.UISprite("pearl"), Color.white);
        pearl.rectTransform.sizeDelta *= 2f;
        PixelUI.Label("SwapName", p, 36, 209, 80, 9, "PEARL SWAP", TEXT);
        PixelUI.Icon("SwapShell", p, 36, 220, PixelUI.UISprite("shell"), Color.white);
        PixelUI.Label("SwapCost", p, 49, 222, 70, 9, "", MUTED).name = "SwapCostLabel";
        swapBtn = MButton(p, 113, 209, 48, 13, "TRADE", Swap);
        swapBtnLabel = swapBtn.transform.Find("label").GetComponent<Text>();
        swapLeft = PixelUI.Label("SwapLeft", p, 113, 225, 48, 9, "", MUTED, PixelUI.FONT, TextAnchor.UpperCenter);

        PixelUI.Box("MysteryBox", p, 173, 205, 159, 32, CARD, GOLD_DIM);
        PixelUI.Icon("Mystery", p, 178, 212, Resources.Load<Sprite>("Merchant/mystery"), Color.white);
        PixelUI.Label("MysteryName", p, 200, 209, 80, 9, "MYSTERY SHELL", TEXT);
        PixelUI.Icon("MysteryPearl", p, 200, 221, PixelUI.UISprite("pearl"), Color.white);
        PixelUI.Label("MysteryCost", p, 211, 222, 60, 9, "", MUTED).name = "MysteryCostLabel";
        mysteryBtn = MButton(p, 283, 209, 44, 13, "OPEN", OpenMystery);
        mysteryBtnLabel = mysteryBtn.transform.Find("label").GetComponent<Text>();
        mysteryLeft = PixelUI.Label("MysteryLeft", p, 283, 225, 44, 9, "", MUTED, PixelUI.FONT, TextAnchor.UpperCenter);

        // --- footer
        PixelUI.Label("Hint", p, 8, 243, 220, 9, "NEW WARES EVERY VISIT", GOLD_DIM);
        TankMenuStyle.Button("Back", p, PW - 82, 250, 74, 24, "BACK", ShowCatalog);
    }

    Card BuildCard(Transform p, float x, float y)
    {
        var c = new Card();
        c.box = PixelUI.Box("Card", p, x, y, 104, 88, CARD, GOLD_DIM);
        var t = c.box.transform;
        c.icon = PixelUI.Icon("Icon", t, 0, 0, null, Color.white);
        c.name = PixelUI.Label("Name", t, 2, 40, 100, 9, "", TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
        c.btn = MButton(t, 8, 72, 88, 12, "BUY", () => BuyDeal(c));
        c.btnLabel = c.btn.transform.Find("label").GetComponent<Text>();
        // a SOLD stamp over the art
        var stamp = PixelUI.Box("Sold", t, 26, 14, 52, 15, DEEP, SALE);
        PixelUI.Label("label", stamp.transform, 0, 4, 52, 7, "SOLD", SALE, PixelUI.FONT, TextAnchor.UpperCenter);
        c.soldStamp = stamp.gameObject;
        return c;
    }

    // fill the cards and prices from this visit's stock
    void Fill()
    {
        for (int i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            var d = i < stock.deals.Count ? stock.deals[i] : null;
            c.deal = d;
            c.box.gameObject.SetActive(d != null);
            if (d == null) continue;
            var t = c.box.transform;
            // clear last visit's price line and tag
            foreach (Transform ch in t) if (ch.name.StartsWith("$")) Destroy(ch.gameObject);

            var icon = d.item.ShopIcon;
            float iw = icon != null ? icon.rect.width : 24, ih = icon != null ? icon.rect.height : 16;
            float k = iw * 2 <= 64 && ih * 2 <= 34 ? 2f : 1f;                   // 2x when it fits: still pixel-exact
            c.icon.sprite = icon;
            c.icon.rectTransform.sizeDelta = new Vector2(iw * k, ih * k);
            c.icon.rectTransform.anchoredPosition = new Vector2(Mathf.Round((104 - iw * k) * 0.5f), -Mathf.Round(4 + (34 - ih * k) * 0.5f));
            string nm = d.item.displayName.ToUpperInvariant();
            c.name.text = nm.Length > 16 ? nm.Substring(0, 15) + "." : nm;

            // -N% tag
            var tag = PixelUI.Box("$Tag", t, 104 - 31, 3, 28, 11, SALE, SALE);
            PixelUI.Label("label", tag.transform, 0, 2, 28, 7, "-" + d.percentOff + "%", TEXT, PixelUI.FONT, TextAnchor.UpperCenter);
            // old price, struck through
            float w = PriceWidth(d.item.shellCost, d.item.pearlCost);
            float px = Mathf.Round((104 - w) * 0.5f);
            Price(t, px, 51, d.item.shellCost, d.item.pearlCost, MUTED, "$Old");
            PixelUI.Fill("$Strike", t, px - 1, 55, w + 2, 1, SALE);
            // new price
            w = PriceWidth(d.shells, d.pearls);
            Price(t, Mathf.Round((104 - w) * 0.5f), 60, d.shells, d.pearls, TEXT, "$New");
        }
        var cfgSwap = root.transform.Find("Panel/SwapCostLabel");
        if (cfgSwap != null) cfgSwap.GetComponent<Text>().text = stock.swapShells + " FOR 1";
        var cfgMys = root.transform.Find("Panel/MysteryCostLabel");
        if (cfgMys != null) cfgMys.GetComponent<Text>().text = stock.mysteryPearls.ToString();
    }

    static float PriceWidth(int shells, int pearls)
    {
        float w = 0;
        if (shells > 0) w += 13 + shells.ToString().Length * 6 - 1;
        if (shells > 0 && pearls > 0) w += 6;
        if (pearls > 0) w += 11 + pearls.ToString().Length * 6 - 1;
        return w;
    }

    static void Price(Transform t, float x, float y, int shells, int pearls, Color c, string tag)
    {
        if (shells > 0)
        {
            PixelUI.Icon(tag + "S", t, x, y, PixelUI.UISprite("shell"), Color.white);
            PixelUI.Label(tag + "SA", t, x + 13, y + 2, 40, 9, shells.ToString(), c);
            x += 13 + shells.ToString().Length * 6 - 1 + 6;
        }
        if (pearls > 0)
        {
            PixelUI.Icon(tag + "P", t, x, y + 1, PixelUI.UISprite("pearl"), Color.white);
            PixelUI.Label(tag + "PA", t, x + 11, y + 2, 40, 9, pearls.ToString(), c);
        }
    }

    static Button MButton(Transform p, float x, float y, float w, float h, string label, System.Action onClick)
    {
        var b = PixelUI.Button(label, p, x, y, w, h, label, onClick);
        PixelUI.SetBoxColors(b.GetComponent<Image>(), BTN, FinpalsUITheme.Current.BorderBright);
        b.transform.Find("label").GetComponent<Text>().color = TEXT;
        return b;
    }

    static Sprite[] LoadFrames(string n)
    {
        var a = new Sprite[4];
        for (int i = 0; i < 4; i++) a[i] = Resources.Load<Sprite>("Merchant/" + n + "_" + i);
        return a;
    }
}
