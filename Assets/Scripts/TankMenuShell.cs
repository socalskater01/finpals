using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Navigation and presentation only. Pages retain their existing gameplay handlers.
public sealed class TankMenuShell : MonoBehaviour
{
    public enum Page { Fish, Shop, Tasks, Details, Collection, Breeding }
    public bool IsOpen { get; private set; }
    public bool BlocksAquarium => IsOpen;
    public Page CurrentPage { get; private set; }
    public RosterUI Roster { get; private set; }
    public UpgradesUI Shop { get; private set; }
    public SettingsUI Settings { get; private set; }
    public FishDetailsUI Details { get; private set; }
    public System.Action<FishState> OnPickFish;
    TasksUI tasks;
    FishBreedingUI breedingPage;
    public FishCollectionUI Collection {get;private set;}
    static readonly Page[] TabPages={Page.Fish,Page.Breeding,Page.Collection,Page.Tasks};
    CanvasGroup fade, panelGroup;
    Text title, count;
    CurrencyCounterUI shellCounter, pearlCounter;
    Button settingsButton, closeButton, shopBackButton, detailsBackButton;
    RectTransform pages;
    Page detailsReturnPage = Page.Fish;
    readonly Button[] tabs = new Button[4];
    float targetAlpha;
    bool built;
    Canvas canvas;
    RectTransform panel;
    TMP_Text detailsCloseLabel;
    float detailsUnit = 1, headerUnit = 1;
    SeaGlassCharacter detailsFrame;
    BreedingManager breeding;

    public void Open(Page page = Page.Fish, FishState focus = null)
    {
        if (page == Page.Shop) { if (HermitMerchant.Active != null && HermitMerchant.Active.IsReady) MerchantUI.Show(HermitMerchant.Active); return; }
        if (!built) Build();
        gameObject.SetActive(true); IsOpen = true; targetAlpha = 1;
        fade.blocksRaycasts = true;
        SelectPage(page, focus); RefreshHeader();
    }
    public void Close() { if (built) { CloseModals(); targetAlpha = 0; panelGroup.interactable = false; } }
    public void CloseImmediately()
    {
        if (!built) return;
        CloseModals(); HidePages(); targetAlpha = fade.alpha = 0;
        IsOpen = false; gameObject.SetActive(false);
    }
    public void SelectPage(Page page, FishState focus = null)
    {
        if (page == Page.Shop) { Open(Page.Shop); return; }
        if (!built) return;
        CloseModals(); HidePages(); CurrentPage = page;
        LayoutHeader();
        if (page == Page.Fish) Roster.Open(focus);
        else if (page == Page.Shop) Shop.Open();
        else if (page == Page.Tasks) tasks.Open();
        else if (page == Page.Collection) Collection.Open();
        else if (page == Page.Breeding) breedingPage.Open();
        else Details.Open(focus != null ? focus : Details.Target);
        for (int i = 0; i < tabs.Length; i++) TankMenuStyle.Tab(tabs[i], TabPages[i] == page);
        title.gameObject.SetActive(page != Page.Details);
        title.text = page == Page.Fish ? "TANK" : page == Page.Details ? "FISH DETAILS" : page.ToString().ToUpperInvariant();
        count.gameObject.SetActive(false);
        RefreshHeader();
    }
    public void BackFromShop()
    {
        if (CurrentPage != Page.Shop) return;
        SelectPage(Page.Fish);
    }
    public void OpenDetails(FishState fish)
    {
        if(fish==null)return;
        if(!IsOpen)detailsReturnPage=Page.Fish;
        else if(CurrentPage!=Page.Details)detailsReturnPage=CurrentPage;
        Open(Page.Details,fish);
    }
    public void BackFromDetails() { SelectPage(Page.Fish, Details.Target); }
    // One parent rule for buttons, backdrop and Escape. X always returns to the live aquarium.
    public void Back()
    {
        if (Settings.IsOpen) { Settings.Close(); return; }
        if (CurrentPage == Page.Details && Details.HasInfoOpen) { Details.CloseInfo(); return; }
        if (CurrentPage == Page.Details && Details.HasMemoriesOpen) { Details.CloseMemories(); return; }
        if (CurrentPage == Page.Shop && Shop.HasModalOpen) { Shop.HideModals(); return; }
        if (CurrentPage == Page.Details) BackFromDetails();
        else if (CurrentPage != Page.Fish) SelectPage(Page.Fish);
        else Close();
    }
    public void Home() { SelectPage(Page.Fish); }
    void Dismiss() { Back(); }

    void LayoutHeader()
    {
        bool shop = CurrentPage == Page.Shop;
        bool details = CurrentPage == Page.Details;
        var theme = FinpalsUITheme.Current;
        SetDetailsGeometry(details ? detailsUnit : 1);
        detailsFrame.Show(details);
        panel.GetComponent<SeaGlassPanel>().SetTheme(theme);
        panel.GetComponent<SeaGlassPanel>().SetRadius(details ? 9 : theme.WindowRadius);
        PixelUI.SetBoxColors(panel.GetComponent<Image>(), theme.BackgroundPanel,
            details ? theme.BorderBright : TankMenuStyle.Aqua);
        var backdrop = transform.Find("Backdrop");
        backdrop.GetComponent<Image>().color = theme.Scrim;
        backdrop.GetComponentInChildren<RawImage>().color = FinpalsUITheme.Alpha(theme.Aqua, details ? .03f : .06f);
        foreach (var button in new[] { detailsBackButton, closeButton })
        {
            button.GetComponent<SeaGlassPanel>().SetTheme(theme);
            PixelUI.SetBoxColors(button.GetComponent<Image>(), theme.ButtonSecondary, theme.BorderBright);
            var legacy = button.transform.Find("label").GetComponent<Text>();
            if (legacy != null) legacy.color = theme.TextPrimary;
            var sdf = button.transform.Find("label").GetComponent<TMP_Text>();
            if (sdf != null) sdf.color = theme.TextPrimary;
        }
        if (details) { LayoutDetailsHeader(); return; }
        detailsCloseLabel.gameObject.SetActive(false);
        closeButton.transform.Find("label").gameObject.SetActive(true);
        float width = panel.rect.width;
        bool compact = shop && width < 440;
        for(int i=0;i<tabs.Length;i++)
        {
            tabs[i].gameObject.SetActive(true);
            float tabWidth=(width-20-3*TankMenuStyle.NavigationGap)/4;
            TankMenuStyle.PlaceNavigation(tabs[i],10+i*(tabWidth+6),compact?66:38,tabWidth);
        }
        settingsButton.gameObject.SetActive(CurrentPage == Page.Fish);
        closeButton.gameObject.SetActive(true);
        var closeRect = (RectTransform)closeButton.transform;
        closeRect.anchoredPosition = new Vector2(width - 21, -19);
        shopBackButton.gameObject.SetActive(CurrentPage != Page.Fish);
        detailsBackButton.gameObject.SetActive(details);
        closeButton.transform.Find("label").GetComponent<Text>().fontSize = PixelUI.FONT;
        var closeLabel = closeButton.transform.Find("label").GetComponent<Text>();
        PixelUI.Place(closeLabel.rectTransform, 0, (22 - closeLabel.fontSize) / 2f, 22, closeLabel.fontSize);
        shellCounter.gameObject.SetActive(false);
        pearlCounter.gameObject.SetActive(false);
        title.fontSize = details ? PixelUI.FONT : PixelUI.FONT_BIG;
        PixelUI.Place(title.rectTransform, CurrentPage == Page.Fish ? 10 : 90, shop || details ? 12 : 8, shop ? 104 : 200, 16);
        title.color = details ? theme.TextMuted : theme.TextPrimary;
        title.alignment = shop || details ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
        float currencyRight = shop ? width - 42 : 392;
        shellCounter.Place(currencyRight - CurrencyCounterUI.Width * 2 - 6, compact ? 38 : 8);
        pearlCounter.Place(currencyRight - CurrencyCounterUI.Width, compact ? 38 : 8);
        float pageY = shop && compact ? 96 : 68;
        PixelUI.Place(pages, 10, pageY, shop || details ? width - 20 : TankMenuStyle.PageWidth,
            panel.rect.height - pageY - 10);
    }
    void SetDetailsGeometry(float unit)
    {
        if (Mathf.Approximately(headerUnit, unit)) return;
        float ratio = unit / headerUnit;
        // Only the shell's decorative layers and Details controls change units.
        foreach (Transform child in panel)
            if (child.GetComponent<SeaGlassGraphic>() != null || child.name == "CornerMark")
                FishDetailsTypography.ResizeGeometry(child, ratio);
        FishDetailsTypography.ResizeGeometry(detailsBackButton.transform, ratio);
        // the X stays the game's one close button size (22x22) on the fish card too
        panel.GetComponent<SeaGlassPanel>().SetLayoutUnit(unit);
        headerUnit = unit;
    }
    void LayoutDetailsHeader()
    {
        float u = detailsUnit, width = panel.rect.width;
        foreach (var tab in tabs) tab.gameObject.SetActive(false);
        settingsButton.gameObject.SetActive(false); shopBackButton.gameObject.SetActive(false);
        shellCounter.gameObject.SetActive(false); pearlCounter.gameObject.SetActive(false);
        detailsBackButton.gameObject.SetActive(true); closeButton.gameObject.SetActive(true);
        // the standard X: 22x22, 6 in from the card's corner, same label as everywhere else
        detailsCloseLabel.gameObject.SetActive(false);
        var xLabel = closeButton.transform.Find("label").GetComponent<Text>();
        xLabel.gameObject.SetActive(true);
        xLabel.fontSize = PixelUI.FONT;
        PixelUI.Place(xLabel.rectTransform, 0, 0, PixelUI.CLOSE, PixelUI.CLOSE);
        ((RectTransform)closeButton.transform).sizeDelta = new Vector2(PixelUI.CLOSE, PixelUI.CLOSE);
        ((RectTransform)closeButton.transform).anchoredPosition = new Vector2(width - PixelUI.CLOSE_INSET - PixelUI.CLOSE * 0.5f, -PixelUI.CLOSE_INSET - PixelUI.CLOSE * 0.5f);
        var back = detailsBackButton.transform.Find("label").GetComponent<TMP_Text>();
        back.fontSize = 14 * u;
        FishDetailsTypography.Place(back.rectTransform, 3, 5, 62, 14, u);
        PixelUI.Place(pages, 10 * u, 38 * u, width - 20 * u, panel.rect.height - 48 * u);
    }
    public void OpenSettings()
    {
        Settings.Open();
        foreach (var button in Settings.GetComponentsInChildren<Button>(true))
            if (button.GetComponent<MenuButtonFeedback>() == null) button.gameObject.AddComponent<MenuButtonFeedback>();
        panelGroup.interactable = false;
    }
    void Build()
    {
        built = true;
        fade = gameObject.AddComponent<CanvasGroup>(); fade.alpha = 0;
        var backdrop = TankMenuStyle.Stretch("Backdrop", transform);
        backdrop.gameObject.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        MenuAquariumLight.Create(backdrop);
        var dismiss = backdrop.gameObject.AddComponent<Button>(); dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(Dismiss);
        var box = PixelUI.Box("Panel", transform, 0, 0, 464, 250, TankMenuStyle.Navy, TankMenuStyle.Aqua, FinpalsUITheme.BorderRole.MainWindow);
        panel = box.rectTransform;
        canvas = GetComponentInParent<Canvas>();
        breeding = Object.FindFirstObjectByType<BreedingManager>();
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f); panel.anchoredPosition = Vector2.zero;
        detailsFrame = SeaGlassCharacter.Frame(box, FinpalsUITheme.Current.BorderBright, 9, true, FinpalsUITheme.Current);
        detailsFrame.Show(false);
        panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        title = PixelUI.Label("Title", panel, 10, 8, 180, 16, "", TankMenuStyle.Text, PixelUI.FONT_BIG);
        count = PixelUI.Label("Population", panel, 10, 25, 190, 9, "", TankMenuStyle.Muted);
        shellCounter = CurrencyCounterUI.Create(panel, false);
        pearlCounter = CurrencyCounterUI.Create(panel, true);
        settingsButton = TankMenuStyle.Button("Settings", panel, 404, 8, 22, 22, "", OpenSettings);
        TankMenuStyle.Gear(settingsButton);
        closeButton = TankMenuStyle.Button("Close", panel, 432, 8, 22, 22, "X", Close);
        shopBackButton = TankMenuStyle.Button("ShopBack", panel, 10, 8, 68, 24, "BACK", Back);
        detailsBackButton = FishDetailsTypography.Button("DetailsBack", panel, 10, 8, 68, 24, "MORE", BackFromDetails);
        detailsCloseLabel = FishDetailsTypography.Label("DetailsCloseLabel", closeButton.transform, 0, 4, 22, 14,
            "X", FinpalsUITheme.Current.TextPrimary, 14, TextAnchor.UpperCenter);
        detailsCloseLabel.font = Resources.Load<TMP_FontAsset>("Fonts/Details/FinpalsDetailsDisplay SDF");
        detailsCloseLabel.gameObject.SetActive(false);
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i] = TankMenuStyle.Button("Tab" + TabPages[i], panel, 10 + i * 90, 38, 84, 20,
                TabPages[i]==Page.Fish?"TANK":TabPages[i].ToString().ToUpperInvariant(), () => SelectPage(TabPages[index]));
        }
        pages = PixelUI.Rect("Pages", panel, 10, 64, TankMenuStyle.PageWidth, TankMenuStyle.PageHeight);
        var modals = TankMenuStyle.Stretch("Modals", transform);
        Roster = Layer<RosterUI>(pages, "Fish");
        Shop = Layer<UpgradesUI>(pages, "Shop"); Shop.Configure(modals);
        tasks = Layer<TasksUI>(pages, "Tasks"); tasks.Embedded = true;
        breedingPage = Layer<FishBreedingUI>(pages, "Breeding");
        Collection = Layer<FishCollectionUI>(pages, "Collection");
        Settings = Layer<SettingsUI>(modals, "Settings");
        Details = Layer<FishDetailsUI>(pages, "Details");
        Roster.OnPickFish = fish => { OpenDetails(fish); OnPickFish?.Invoke(fish); };
        Shop.OnReturnToTank = CloseImmediately;
        Shop.OnPlace = item => DecorationManager.Instance?.BeginPlacement(item);
        Shop.OnClosed = BackFromShop;
        HidePages();
    }
    void HidePages() { Roster.Close(); Shop.HidePage(); tasks.HidePage(); Details.Close(); Collection.Close(); breedingPage.Close(); }
    void CloseModals() { if (Settings.IsOpen) Settings.Close(); Shop.HideModals(); }
    float badgeT;
    // A gold dot on a tab when it has a reward waiting (collection book claims, weekly chest, care days).
    void RefreshBadges()
    {
        badgeT -= Time.unscaledDeltaTime;
        if (badgeT > 0f) return;
        badgeT = 1f;
        for (int i = 0; i < tabs.Length; i++)
        {
            var page = TabPages[i];
            bool dot = page == Page.Collection ? CollectionRewards.AnyClaimable(FishCollectionService.Instance)
                     : page == Page.Tasks && CareRewards.AnyReady;
            tabs[i].transform.Find("label").GetComponent<Text>().text =
                (page == Page.Fish ? "TANK" : page.ToString().ToUpperInvariant()) + (dot ? " •" : "");
        }
    }
    void RefreshHeader()
    {
        RefreshBadges();
        shellCounter.SetAmount(Wallet.Shells); pearlCounter.SetAmount(Wallet.Pearls);
        count.text = TankMenuStyle.PopulationLabel(FishController.All.Count, breeding != null ? breeding.populationCap : 0);
    }
    void LateUpdate()
    {
        if (!built || canvas == null) return;
        // Leave aquarium breathing room at large resolutions, without fractional art pixels.
        float scale = canvas.scaleFactor;
        if (CurrentPage == Page.Details)
        {
            var safe = (RectTransform)transform;
            // Inset the finished window; larger local text compensates for its smaller fit.
            float detailsPixels = Mathf.Min(2.64f * 500f / 518f, (safe.rect.height * scale - 72) / 518f);
            detailsPixels = Mathf.Max(1, detailsPixels);
            detailsUnit = detailsPixels / scale;
            panel.localScale = Vector3.one;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, .5f);
            panel.anchoredPosition = new Vector2(-20, 0);
            var detailsSize = new Vector2(Mathf.Floor((safe.rect.width * scale * .5f - 6 * scale) * .96f / detailsPixels), 518) * detailsUnit;
            if (panel.sizeDelta != detailsSize) { panel.sizeDelta = detailsSize; LayoutHeader(); }
            Details.SetLayoutUnit(detailsUnit);
            Details.PlacePreview(safe);
            return;
        }
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        float pixels = scale >= 4 ? Mathf.Floor(scale * .75f) : scale;
        panel.localScale = Vector3.one * (pixels / scale);
        var size = CurrentPage == Page.Shop
            ? new Vector2(Mathf.Min(464, Mathf.Floor(Screen.safeArea.width / pixels) - 16),
                Mathf.Min(330, Mathf.Floor(Screen.safeArea.height / pixels) - 16))
            : new Vector2(464, 250);
        if (panel.sizeDelta != size)
        {
            panel.sizeDelta = size;
            LayoutHeader();
        }
    }
    void Update()
    {
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape) && !Details.IsEditingName) Back();
        if (CurrentPage == Page.Details && Details.Target == null) { SelectPage(Page.Fish); }
        fade.alpha = Mathf.MoveTowards(fade.alpha, targetAlpha, Time.unscaledDeltaTime / .15f);
        if (targetAlpha == 0 && fade.alpha == 0) { CloseImmediately(); return; }
        panelGroup.interactable = targetAlpha > 0 && !Settings.IsOpen && !Shop.HasModalOpen;
        RefreshHeader();
    }
    public static T Layer<T>(Transform parent, string name) where T : Component
        => TankMenuStyle.Stretch(name, parent).gameObject.AddComponent<T>();
}
