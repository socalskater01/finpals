using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shop presentation. Tank combines the former Upgrades decor/aura catalogs.
// Existing ownership, purchase, placement and aura handlers remain authoritative.
public class UpgradesUI : MonoBehaviour
{
    public enum Category { Decor, Fish, Tank, Auras, Fry, Effects, Critters }
    public Category CurrentCategory { get; private set; } = Category.Fish;
    public int ColumnCount { get; private set; }
    public int CardCount => cards.Count;
    public bool IsOpen { get; private set; }
    public bool HasModalOpen => (confirm != null && confirm.activeSelf) || (earn != null && earn.activeSelf);
    public System.Action OnClosed;
    public System.Action OnReturnToTank;
    public System.Action<Decoration> OnPlace;
    GameObject root, confirm, earn, picker;
    Transform modalHost;
    TankMenuScroll listView;
    RectTransform content;
    Button help, buy, filter;
    int fishRarity = -1, fryRarity = -1, critterType, effectType;
    public int RarityFilter => CurrentCategory == Category.Fry ? fryRarity : fishRarity;
    Text scrollHint;
    Vector2 layoutSize;
    int shownWeek;
    readonly List<ShopItemCard> cards = new List<ShopItemCard>();
    readonly Button[] tabButtons = new Button[5];
    readonly float[] scrollOffsets = new float[7];
    static readonly string[] TAB_NAMES = { "FISH", "FRY", "CRITTERS", "DECOR", "EFFECTS" };
    static readonly string[] CRITTER_TYPES = { "ALL", "SEAHORSES", "HELPERS", "PETS" };
    static readonly string[] EFFECT_TYPES = { "ALL", "AURAS", "LIGHTING", "BACKDROPS", "TRAILS", "GLOWS", "FISH EXTRAS" };
    // FISH EXTRAS = sheens, buddies, toppers and mood bubbles
    public static bool CosmeticInType(FishCosmetic c, int type) =>
        type == 0 || (type == 4 && c.kind == FishCosmetic.Kind.Trail) || (type == 5 && c.kind == FishCosmetic.Kind.Glow)
        || (type == 6 && c.kind != FishCosmetic.Kind.Trail && c.kind != FishCosmetic.Kind.Glow);

    static readonly Category[] TabCategories={Category.Fish,Category.Fry,Category.Critters,Category.Decor,Category.Effects};

    public void Configure(Transform modals) { modalHost = modals; }

    RectTransform confirmPreview;
    Image cIcon; Text cName, cDesc, cShell, cPearl, cBtnLabel; Image cPearlIcon; Button cBtn; ShopItem cItem;
    readonly List<Text> earnLines = new List<Text>();

    public void Open()
    {
        gameObject.SetActive(true);
        if (root == null) Build();
        root.SetActive(true); IsOpen = true;
        HideModals(); Layout(); Rebuild(); RefreshRows();
    }
    public void SelectCategory(Category category)
    {
        RememberScroll();
        // Retain old entry points without retaining duplicate navigation tabs.
        if (category == Category.Tank) category = Category.Decor;
        if (category == Category.Auras) category = Category.Effects;
        CurrentCategory = category;
        Rebuild(); RefreshRows();
    }
    public void CycleFilter()
    {
        if (CurrentCategory == Category.Fish) fishRarity = fishRarity >= 2 ? -1 : fishRarity + 1;
        else if (CurrentCategory == Category.Fry) fryRarity = fryRarity >= 4 ? -1 : fryRarity + 1;
        else if (CurrentCategory == Category.Critters) critterType = (critterType + 1) % CRITTER_TYPES.Length;
        else if (CurrentCategory == Category.Effects) effectType = (effectType + 1) % EFFECT_TYPES.Length;
        scrollOffsets[(int)CurrentCategory] = 0;
        Rebuild(); RefreshRows();
    }
    void RememberScroll()
    {
        if (content != null) scrollOffsets[(int)CurrentCategory] = content.anchoredPosition.y;
    }
    public void HideModals()
    {
        if (confirm != null) confirm.SetActive(false);
        if (earn != null) earn.SetActive(false);
        if (picker != null) picker.SetActive(false);
    }
    public void HidePage() { RememberScroll(); IsOpen = false; HideModals(); gameObject.SetActive(false); }
    public void Close(bool backToRoster = true)
    {
        HidePage();
        if (backToRoster) OnClosed?.Invoke(); else OnReturnToTank?.Invoke();
    }
    void OnDestroy()
    {
        if (confirm != null) { if (Application.isPlaying) Destroy(confirm); else DestroyImmediate(confirm); }
        if (earn != null) { if (Application.isPlaying) Destroy(earn); else DestroyImmediate(earn); }
        if (picker != null) { if (Application.isPlaying) Destroy(picker); else DestroyImmediate(picker); }
    }
    void Update()
    {
        if (!IsOpen) return;
        if(shownWeek!=FishShopCatalog.CurrentWeek){HideModals();Rebuild();}
        RefreshRows();
        if (confirm.activeSelf) RefreshConfirm();
    }
    void LateUpdate()
    {
        if (!IsOpen || root == null) return;
        if (((RectTransform)transform).rect.size != layoutSize)
        {
            RememberScroll(); Layout(); Rebuild(); RefreshRows();
        }
    }
    void RefreshRows()
    {
        var dm = DecorationManager.Instance;
        var wm = WaterEffectManager.Instance;
        foreach (var card in cards)
        {
            var item = card.Item;
            bool owned = Owned(item), current = false, usable = true;
            bool affordable = Wallet.CanAfford(item.shellCost, item.pearlCost);
            bool purchase = !owned || item is FishSpecies || item is FishShopOffer || item is Critter;
            string action = "BUY", state = "AVAILABLE";
            if (item is FishShopOffer offer)
            {
                usable=FishShopCatalog.Available(offer);action=usable?"BUY":"SOLD OUT";
                state=offer.Limited?(usable?"1 THIS WEEK":"SOLD OUT"):"IN TANK "+offer.CountInTank();
            }
            else if (item is FishSpecies fs)
                state = "IN TANK " + (FishShop.Instance != null ? FishShop.Instance.CountInTank(fs) : 0);
            else if (item is Critter cr)
            {
                var cm = CritterManager.Instance;
                int n = cm != null ? cm.Count(cr) : 0;
                usable = cm == null || !cm.Full(cr);
                action = usable ? "BUY" : "FULL";
                state = "IN TANK " + n + "/" + cr.maxCount;
                if (cr.ShopRarity == FishRarity.Tidal) { action = usable ? "BUY" : "OWNED"; state = n > 0 ? "VISITS EVERY 3 MIN" : "THIS VISIT ONLY"; }
            }
            else
            {
                if (item is Decoration d)
                {
                    current = owned && dm.Placed(d);
                    action = !owned ? "BUY" : current ? "EDIT" : "PLACE";
                    state = current ? "PLACED" : owned ? "OWNED" : affordable ? "AVAILABLE" : "LOCKED";
                }
                else if (item is FishCosmetic fcos)
                {
                    var wearer = owned ? FishCosmetics.Instance?.Wearer(fcos) : null;
                    current = wearer != null;
                    action = !owned ? "BUY" : current ? "MOVE" : "PUT ON";
                    string who = current && wearer.State != null ? FishDetailsUI.DisplayName(wearer.State.fishName).ToUpperInvariant() : "";
                    if (who.Length > 10) who = who.Substring(0, 10);
                    state = current ? "ON " + who : owned ? "NOT WORN" : affordable ? "AVAILABLE" : "LOCKED";
                    var fcm = FishCosmetics.Instance;
                    if (!owned && fcos.source == FishCosmetic.Source.Earned && fcm != null)
                    {
                        bool earned = fcm.Earned(fcos);
                        usable = earned; action = earned ? "CLAIM" : "LOCKED";
                        state = earned ? "UNLOCKED!" : fcos.earn == FishCosmetic.Earn.Pets ? fcm.EarnProgress(fcos) + "/" + fcos.earnGoal + " PETS"
                            : fcos.earn == FishCosmetic.Earn.Fry ? fcm.EarnProgress(fcos) + "/" + fcos.earnGoal + " HATCHED" : "LEVEL " + fcm.EarnProgress(fcos) + "/" + fcos.earnGoal;
                    }
                    else if (!owned && fcos.Mythic) state = "THIS VISIT ONLY";
                    else if (!owned && fcos.source == FishCosmetic.Source.Seasonal) state = FishCosmetic.SeasonNames[fcos.season] + " ONLY";
                }
                else if (item is WaterEffect w)
                {
                    current = owned && wm.IsOn(w);
                    action = !owned ? "BUY" : current ? "UNEQUIP" : "EQUIP";
                    state = current ? "EQUIPPED" : owned ? "OWNED" : affordable ? "AVAILABLE" : "LOCKED";
                }
            }
            if (purchase && !affordable && usable) action = Wallet.Shells < item.shellCost ? "NEED SHELLS" : "NEED PEARLS";
            card.Present(state, action, purchase, affordable, usable, current, false);
        }
    }
    void Build()
    {
        root = TankMenuStyle.Stretch("Catalog", transform).gameObject;
        var p = root.transform;
        for (int i = 0; i < tabButtons.Length; i++)
        {
            int index = i;
            tabButtons[i] = TankMenuStyle.Button("Tab" + TAB_NAMES[i], p, 0, 0, 100, 24,
                TAB_NAMES[i], () => SelectCategory(TabCategories[index]));
            var colors = tabButtons[i].colors; colors.fadeDuration = .1f; tabButtons[i].colors = colors;
        }
        listView = TankMenuScroll.Create(p, 0, 32, TankMenuStyle.PageWidth, 146);
        content = listView.Content;
        help = TankMenuStyle.Button("HowToEarn", p, 0, 184, 90, 15, "HOW TO EARN", () => { earn.SetActive(true); RefreshEarn(); });
        buy = TankMenuStyle.Button("BuyPearls", p, 100, 184, 84, 15, "BUY PEARLS", () => CurrencyManager.Instance?.BuyPearls());
        filter = TankMenuStyle.Button("CatalogFilter", p, 0, 0, 148, 24, "RARITY: ALL", CycleFilter);
        scrollHint = PixelUI.Label("ScrollHint", p, 242, 188, 196, 9, "SCROLL FOR MORE", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.UpperRight);
        BuildConfirm(); BuildEarn(); BuildPicker(); HideModals();
    }
    // Width comes from the shell's safe-area fit, not a particular device resolution.
    void Layout()
    {
        layoutSize = ((RectTransform)transform).rect.size;
        float width = layoutSize.x, height = layoutSize.y;
        float tabWidth = (width - 4 * TankMenuStyle.NavigationGap) / 5;
        for (int i = 0; i < tabButtons.Length; i++)
        {
            TankMenuStyle.PlaceNavigation(tabButtons[i], i * (tabWidth + 6), 0, tabWidth);
        }
        float listHeight = Mathf.Max(106, height - 64);
        PixelUI.Place((RectTransform)listView.transform, 0, 32, width, listHeight);
        PixelUI.Place(listView.Scroll.viewport, 0, 0, width - 6, listHeight);
        content.sizeDelta = new Vector2(width - 6, content.sizeDelta.y);
        PixelUI.Place((RectTransform)listView.transform.Find("Track"), width - 3, 0, 2, listHeight);
        PlaceButton(help, 0, height - 24, 90, 24); PlaceButton(buy, 100, height - 24, 84, 24);
        TankMenuStyle.PlaceNavigation(filter, width - 148, height - 24, 148);
        PixelUI.Place(scrollHint.rectTransform, 190, height - 18, width - 194, 9);
    }
    static void PlaceButton(Button button, float x, float y, float w, float h)
    {
        var rt = (RectTransform)button.transform;
        PixelUI.Place(rt, x, y, w, h); rt.pivot = new Vector2(.5f,.5f); rt.anchoredPosition += new Vector2(w / 2, -h / 2);
        PixelUI.Place(button.transform.Find("label").GetComponent<RectTransform>(), 0, (h - 9) / 2, w, 9);
    }
    void Rebuild()
    {
        shownWeek=FishShopCatalog.CurrentWeek;
        TankMenuStyle.ClearChildren(content); cards.Clear();
        for (int i = 0; i < tabButtons.Length; i++)
        {
            bool selected = TabCategories[i] == CurrentCategory;
            TankMenuStyle.Tab(tabButtons[i], selected);
        }
        var list = new List<ShopItem>();
        if (CurrentCategory == Category.Decor)
        {
            var dm = DecorationManager.Instance;
            if (dm != null) foreach (var item in dm.catalog) if (item != null && !IsCreature(item) && ShopGate.Listed(item)) list.Add(item);
        }
        if (CurrentCategory == Category.Effects)
        {
            var wm = WaterEffectManager.Instance;
            // auras, then lighting moods, then backdrops (TYPE filter: one kind)
            if (wm != null)
                for (int kind = 0; kind < 3; kind++)
                    if (effectType == 0 || effectType == kind + 1)
                        foreach (var item in wm.catalog) if (item != null && (int)item.kind == kind) list.Add(item);
            var fc = FishCosmetics.Instance;                 // fish cosmetics, each worn by one fish
            if (fc != null)
            {
                var mythic = FishCosmetics.VisitingMythic;   // Sheldon's mythic (only now and then) goes first
                if (mythic != null && !fc.Owned(mythic) && CosmeticInType(mythic, effectType)) list.Add(mythic);
                foreach (var item in fc.catalog)
                    if (item != null && item != mythic && fc.InShop(item) && CosmeticInType(item, effectType)) list.Add(item);
                    else if (item != null && item == mythic && fc.Owned(item) && CosmeticInType(item, effectType)) list.Add(item);
            }
        }
        if (CurrentCategory == Category.Fish || CurrentCategory == Category.Fry)
        {
            var fs = FishShop.Instance;
            if (fs != null) foreach (var item in fs.Offers) if (item != null && !IsSeahorse(item) && (item.Stage==0)==(CurrentCategory==Category.Fry)) list.Add(item);
        }
        if (CurrentCategory == Category.Critters)
        {
            // seahorses, then helpers (snail, starfish), then pets (baby turtle, octopus den)
            var fs = FishShop.Instance;
            var cm = CritterManager.Instance;
            // Sheldon's TIDAL pet (only now and then) goes right at the top
            if (cm != null) foreach (var item in cm.catalog) if (item != null && item.ShopRarity == FishRarity.Tidal && ShopGate.Listed(item) && (critterType == 0 || critterType == (IsPet(item) ? 3 : 2))) list.Add(item);
            if (fs != null && (critterType == 0 || critterType == 1)) foreach (var item in fs.Offers) if (item != null && IsSeahorse(item)) list.Add(item);
            if (cm != null) foreach (var item in cm.catalog) if (item != null && item.ShopRarity != FishRarity.Tidal && ShopGate.Listed(item) && (critterType == 0 || critterType == (IsPet(item) ? 3 : 2))) list.Add(item);
            var dm = DecorationManager.Instance;
            if (dm != null && (critterType == 0 || critterType == 3)) foreach (var item in dm.catalog) if (item != null && IsCreature(item) && ShopGate.Listed(item)) list.Add(item);
        }
        bool fishCategory = CurrentCategory == Category.Fish || CurrentCategory == Category.Fry;
        if (fishCategory && RarityFilter >= 0) list.RemoveAll(item => !(item is FishShopOffer offer) || (int)offer.Rarity != RarityFilter);
        bool effects = CurrentCategory == Category.Effects;
        filter.gameObject.SetActive(fishCategory || CurrentCategory == Category.Critters || effects);
        buy.gameObject.SetActive(CurrentCategory == Category.Effects);
        string[] rarityNames = { "COMMON", "UNCOMMON", "RARE", "ULTRA RARE", "MYTHIC" };
        filter.transform.Find("label").GetComponent<Text>().text = fishCategory ? "RARITY: " + (RarityFilter < 0 ? "ALL" : rarityNames[RarityFilter]) :
            "TYPE: " + (effects ? EFFECT_TYPES[effectType] : CRITTER_TYPES[critterType]);
        TankMenuStyle.Tab(filter, fishCategory ? RarityFilter >= 0 : effects ? effectType != 0 : critterType != 0);
        if(CurrentCategory==Category.Fry)list.Sort((a,b)=>((FishShopOffer)b).Rarity.CompareTo(((FishShopOffer)a).Rarity));
        bool tank = false;
        ColumnCount = tank ? 1 : ShopItemCard.ColumnsFor(listView.Width);
        float width = Mathf.Floor((listView.Width - (ColumnCount - 1) * ShopItemCard.Gap) / ColumnCount);
        float bottom = 0;
        int regularIndex=0;
        foreach(var item in list)
        {
            if(item is FishShopOffer special && special.Limited)
            {
                var featured=ShopItemCard.Create(content,item,cards.Count,listView.Width,false,()=>OnRowAction(item));
                featured.Place(0,bottom); bottom+=featured.CardHeight+ShopItemCard.Gap; cards.Add(featured);
                continue;
            }
            var card=ShopItemCard.Create(content,item,cards.Count,width,false,()=>OnRowAction(item));
            card.Place(regularIndex%ColumnCount*(width+ShopItemCard.Gap),bottom+regularIndex/ColumnCount*(ShopItemCard.Height+ShopItemCard.Gap));
            cards.Add(card); regularIndex++;
        }
        bottom+=Mathf.CeilToInt((float)regularIndex/ColumnCount)*(ShopItemCard.Height+ShopItemCard.Gap);
        content.anchoredPosition = new Vector2(0, scrollOffsets[(int)CurrentCategory]);
        listView.SetHeight(Mathf.Max(0, bottom - ShopItemCard.Gap));
        scrollHint.gameObject.SetActive(!filter.gameObject.activeSelf && content.sizeDelta.y > listView.ViewHeight);
        if (list.Count == 0) PixelUI.Label("Empty", content, 0, 12, listView.Width, 9, "NO OFFERS IN THIS FILTER", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.UpperCenter);
    }
    // Which tab sells this item.
    public static Category CategoryFor(ShopItem item)
    {
        if (item is FishShopOffer o) return IsSeahorse(o) ? Category.Critters : o.Stage == 0 ? Category.Fry : Category.Fish;
        if (item is Critter || IsCreature(item)) return Category.Critters;
        if (item is Decoration) return Category.Decor;
        return Category.Effects;
    }

    // Creatures sold under CRITTERS even though they're placed like a decoration (the octopus den).
    public static bool IsCreature(ShopItem item) => item is Decoration && item.GetComponent<OctopusDenFx>() != null;
    // Pets (vs helpers) among the critters: the baby turtle, the octopus.
    public static bool IsPet(ShopItem item) => item.GetComponent<BabyTurtle>() != null || item.GetComponent<OrcaVisitor>() != null || IsCreature(item);
    public static bool IsSeahorse(FishShopOffer offer) => offer.Species.id == "seahorse" || offer.Species.id == "pygmy" || offer.Species.id == "seadragon";

    bool Owned(ShopItem item)
    {
        if (item is Decoration d) return DecorationManager.Instance != null && DecorationManager.Instance.Owned(d);
        if (item is WaterEffect w) return WaterEffectManager.Instance != null && WaterEffectManager.Instance.Owned(w);
        if (item is FishCosmetic fc) return FishCosmetics.Instance != null && FishCosmetics.Instance.Owned(fc);
        return item is FishSpecies || item is FishShopOffer || item is Critter; // fish & helpers can always be bought (up to a limit)
    }

    void OnRowAction(ShopItem item)
    {
        if (!Owned(item) || item is FishSpecies || item is FishShopOffer || item is Critter) { ShowConfirm(item); return; }
        if (item is WaterEffect w) { WaterEffectManager.Instance?.Toggle(w); return; }   // TURN ON / OFF
        if (item is FishCosmetic fc) { ShowPicker(fc, false); return; }                // PUT ON / MOVE
        Close(false);
        OnPlace?.Invoke((Decoration)item);         // PLACE / EDIT
    }

    // ---------------- confirm ----------------
    void BuildConfirm()
    {
        confirm = Fullscreen("Confirm", modalHost != null ? modalHost : transform, FinpalsUITheme.Current.Scrim, () => confirm.SetActive(false));
        var p = CenteredBox(confirm.transform, 230, 176);
        cIcon = PixelUI.Icon("art", p, 0, 6, null, Color.white);
        cName = PixelUI.Label("name", p, 0, 56, 230, 14, "", PixelUI.TEXT, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        cDesc = PixelUI.Label("desc", p, 10, 74, 210, 40, "", PixelUI.LINE, PixelUI.FONT, TextAnchor.UpperCenter);
        cDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        PixelUI.Icon("shell", p, 0, 120, PixelUI.UISprite("shell"), Color.white).name = "cShellIcon";
        cShell = PixelUI.Label("shellAmt", p, 0, 122, 40, 9, "", PixelUI.TEXT);
        cPearlIcon = PixelUI.Icon("pearl", p, 0, 121, PixelUI.UISprite("pearl"), Color.white);
        cPearl = PixelUI.Label("pearlAmt", p, 0, 122, 40, 9, "", PixelUI.TEXT);
        cBtn = TankMenuStyle.Button("Unlock", p, (230 - 80) / 2, 146, 80, PixelUI.BTN_H, "UNLOCK", DoUnlock);
        cBtnLabel = cBtn.transform.Find("label").GetComponent<Text>();
        TankMenuStyle.Button("X", p, 230 - PixelUI.CLOSE - PixelUI.CLOSE_INSET, PixelUI.CLOSE_INSET, PixelUI.CLOSE, PixelUI.CLOSE, "X", () => confirm.SetActive(false));
    }

    void ShowConfirm(ShopItem item)
    {
        cItem = item;
        var art = item.shopArt != null ? item.shopArt : item.ShopIcon;
        if(confirmPreview!=null){Destroy(confirmPreview.gameObject);confirmPreview=null;}
        cIcon.enabled=!(item is FishShopOffer);
        if(item is FishShopOffer offer)
        {
            confirmPreview=PixelUI.Rect("Saved appearance",cIcon.transform.parent,35,6,160,46);
            FishCollectionUI.Preview(confirmPreview,offer.Genes,offer.Stage,0,0,160,46);
        }
        cIcon.sprite = art;
        var size = art != null ? new Vector2(Px.ArtW(art), Px.ArtH(art)) : new Vector2(24, 16);   // art pixels
        float fit = Mathf.Min(220f / size.x, 46f / size.y);
        size *= fit >= 1f ? Mathf.Min(2f, Mathf.Floor(fit)) : fit;                            // whole-pixel steps
        cIcon.rectTransform.sizeDelta = new Vector2(Mathf.Round(size.x), Mathf.Round(size.y));
        cIcon.rectTransform.anchoredPosition = new Vector2(Mathf.Round((230 - size.x) * 0.5f), -(6 + Mathf.Round((46 - size.y) * 0.5f)));
        cName.text = item.displayName.ToUpperInvariant();
        cDesc.text = item.description;
        if (item is FishCosmetic dc && dc.source == FishCosmetic.Source.Earned && FishCosmetics.Instance != null && !FishCosmetics.Instance.Owned(dc))
            cDesc.text = item.description + " " + FishCosmetics.Instance.EarnText(dc);

        // cost line, centred
        string s = item.shellCost.ToString(), pe = item.pearlCost.ToString();
        float w = (item.shellCost > 0 ? 13 + s.Length * 6 : 0) + (item.shellCost > 0 && item.pearlCost > 0 ? 8 : 0) + (item.pearlCost > 0 ? 11 + pe.Length * 6 : 0);
        float x = Mathf.Round((230 - w) * 0.5f);
        var sIcon = cShell.transform.parent.Find("cShellIcon");
        sIcon.gameObject.SetActive(item.shellCost > 0); cShell.gameObject.SetActive(item.shellCost > 0);
        cPearlIcon.gameObject.SetActive(item.pearlCost > 0); cPearl.gameObject.SetActive(item.pearlCost > 0);
        if (item.shellCost > 0)
        {
            ((RectTransform)sIcon).anchoredPosition = new Vector2(x, -120);
            cShell.text = s; cShell.rectTransform.anchoredPosition = new Vector2(x + 13, -122);
            x += 13 + s.Length * 6 + 8;
        }
        if (item.pearlCost > 0)
        {
            cPearlIcon.rectTransform.anchoredPosition = new Vector2(x, -121);
            cPearl.text = pe; cPearl.rectTransform.anchoredPosition = new Vector2(x + 11, -122);
        }
        confirm.SetActive(true);
        RefreshConfirm();
    }

    void RefreshConfirm()
    {
        if (cItem == null) return;
        bool shortShells = Wallet.Shells < cItem.shellCost, shortPearls = Wallet.Pearls < cItem.pearlCost;
        bool available=!(cItem is FishShopOffer offer)||FishShopCatalog.Available(offer);
        bool earnedOk = !(cItem is FishCosmetic ec) || FishCosmetics.Instance == null || FishCosmetics.Instance.Earned(ec);
        bool ok = !shortShells && !shortPearls && available && earnedOk;
        cBtn.interactable = ok;
        cBtnLabel.text = !available?"SOLD OUT":!earnedOk?"NOT EARNED YET":ok ? (cItem is FishCosmetic ? "PICK A FISH" : cItem is FishSpecies || cItem is FishShopOffer || cItem is Critter ? "BUY" : "UNLOCK") : shortShells ? "NEED SHELLS" : "NEED PEARLS";
        GoldPrimaryButton.Apply(cBtn, ok, FinpalsUITheme.Current.ButtonDisabled, PixelUI.LINE_DIM, PixelUI.MUTED);
        var sc = FinpalsUITheme.Current.Negative;
        cShell.color = shortShells ? (Color)sc : PixelUI.TEXT;
        cPearl.color = shortPearls ? (Color)sc : PixelUI.TEXT;
    }

    void DoUnlock()
    {
        if (cItem == null || !Wallet.CanAfford(cItem.shellCost, cItem.pearlCost)) return;
        var item = cItem;
        if(item is FishShopOffer offer)
        {
            if(FishShop.Instance?.BuyOffer(offer)==null){RefreshConfirm();return;}
            confirm.SetActive(false);Close(false);return;
        }
        confirm.SetActive(false);
        if (item is FishCosmetic cos) { ShowPicker(cos, true); return; }      // pick the fish first; it pays then
        Close(false);                                  // back to the tank to see it
        if (item is Decoration d) DecorationManager.Instance?.Buy(d);         // pays, then goes straight to placing it
        else if (item is WaterEffect w) WaterEffectManager.Instance?.Buy(w);  // pays, then fades it on
        else if (item is FishSpecies f) FishShop.Instance?.Buy(f);            // pays, then it swims in
        else if (item is Critter c) CritterManager.Instance?.Buy(c);           // pays, then it's dropped in
    }

    // ---------------- how to earn ----------------
    void BuildEarn()
    {
        earn = Fullscreen("HowToEarn", modalHost != null ? modalHost : transform, FinpalsUITheme.Current.Scrim, () => earn.SetActive(false));
        var p = CenteredBox(earn.transform, 270, 196);
        PixelUI.Label("title", p, 0, 6, 270, 14, "HOW TO EARN", PixelUI.LINE, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        float y = 30;
        PixelUI.Icon("sh", p, 10, y - 1, PixelUI.UISprite("shell"), Color.white);
        PixelUI.Label("shHead", p, 24, y + 1, 200, 9, "SHELLS - FOR GOOD CARE", PixelUI.TEXT);
        y += 14;
        for (int i = 0; i < 5; i++) { earnLines.Add(PixelUI.Label("s" + i, p, 16, y, 250, 9, "", PixelUI.MUTED)); y += 11; }
        y += 4;
        PixelUI.Icon("pe", p, 11, y, PixelUI.UISprite("pearl"), Color.white);
        PixelUI.Label("peHead", p, 24, y + 1, 220, 9, "PEARLS - RARE REWARDS", PixelUI.TEXT);
        y += 14;
        for (int i = 0; i < 3; i++) { earnLines.Add(PixelUI.Label("p" + i, p, 16, y, 250, 9, "", PixelUI.MUTED)); y += 11; }
        TankMenuStyle.Button("Back", p, (270 - 56) / 2, 196 - 24, 56, PixelUI.BTN_SMALL_H, "BACK", () => earn.SetActive(false));
    }

    void RefreshEarn()
    {
        var cm = CurrencyManager.Instance;
        if (cm == null) return;
        string[] lines =                                   // live amounts from the Inspector
        {
            "+" + cm.shellsHungryFishEats + "  FEED A HUNGRY FISH",
            "+" + cm.shellsWipeDirtyGlass + "  WIPE ALGAE OFF A DIRTY GLASS",
            "+" + cm.shellsTrimGrass + "  TRIM THE SEAGRASS",
            "+" + cm.shellsNewLifeStage + " A FISH GROWS UP A STAGE",
            "+" + cm.shellsFirstBreeding + " A PAIR'S FIRST FRY",
            "+" + cm.pearlsFirstElder + "  RAISE A FISH TO ELDER (ONCE)",
            "+" + cm.pearlsFiveFish + "  HAVE 5 FISH IN THE TANK (ONCE)",
            "+" + cm.pearlsPerGrassMilestone + "  EVERY BIG PILE OF TRIMMED GRASS",
        };
        for (int i = 0; i < earnLines.Count && i < lines.Length; i++) earnLines[i].text = lines[i];
    }

    // ---------------- fish picker (cosmetics) ----------------
    // A cosmetic goes on ONE fish: pick who wears it. When buying, it only pays once a fish is picked.
    TankMenuScroll pickList; Text pickTitle, pickSub; Button pickOff; FishCosmetic pickItem; bool pickPays;

    void BuildPicker()
    {
        picker = Fullscreen("FishPicker", modalHost != null ? modalHost : transform, FinpalsUITheme.Current.Scrim, () => picker.SetActive(false));
        var p = CenteredBox(picker.transform, 300, 214);
        pickTitle = PixelUI.Label("title", p, 0, 7, 300, 14, "WHO GETS IT?", PixelUI.LINE, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        pickSub = PixelUI.Label("sub", p, 0, 24, 300, 9, "", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        pickList = TankMenuScroll.Create(p, 8, 38, 284, 146);
        pickOff = TankMenuStyle.Button("TakeOff", p, 8, 189, 90, PixelUI.BTN_SMALL_H, "TAKE IT OFF", () =>
        { if (pickItem != null) FishCosmetics.Instance?.TakeOff(pickItem); picker.SetActive(false); RefreshRows(); });
        TankMenuStyle.Button("X", p, 300 - PixelUI.CLOSE - PixelUI.CLOSE_INSET, PixelUI.CLOSE_INSET, PixelUI.CLOSE, PixelUI.CLOSE, "X", () => picker.SetActive(false));
    }

    void ShowPicker(FishCosmetic item, bool pays)
    {
        var fc = FishCosmetics.Instance;
        if (fc == null) return;
        pickItem = item; pickPays = pays;
        pickTitle.text = pays ? "WHO GETS IT?" : "WHO WEARS IT?";
        pickSub.text = item.displayName.ToUpperInvariant() + " GOES ON ONE FISH";
        var wearer = fc.Wearer(item);
        pickOff.gameObject.SetActive(!pays && wearer != null);
        var content = pickList.Content;
        TankMenuStyle.ClearChildren(content);
        const float RowH = 40f;
        int n = 0;
        foreach (var fish in FishController.All)
        {
            if (fish == null || fish.State == null || FishCosmetics.IdOf(fish) == null) continue;
            var f = fish; var state = fish.State;
            var row = TankMenuStyle.Button("Fish" + n, content, 0, n * RowH, pickList.Width, RowH - 3, "", () => PickFish(f), hitPadding: 0);
            var icon = PixelUI.Icon("Fish", row.transform, 0, 0, null, Color.white);
            TankMenuStyle.FitIcon(icon, PixelUI.FishIcon(state), 4, 3, 46, 32);
            var genes = state.GetComponent<FishGeneticsComponent>()?.Export();
            if (genes != null && genes.IsValid && !FishVisualSelection.IsLegacyFounder(genes))
            { icon.enabled = false; FishCollectionUI.Preview(row.transform, genes, state.stage, 4, 3, 46, 32); }
            PixelUI.Label("Name", row.transform, 58, 6, 170, 12, FishDetailsUI.DisplayName(state.fishName).ToUpperInvariant(), PixelUI.TEXT, PixelUI.FONT_BIG);
            var same = fc.On(fish, item.kind);
            string wearing = fish == wearer ? "WEARING IT NOW" : same != null ? "SWAPS: " + same.displayName.ToUpperInvariant() : "";
            PixelUI.Label("Wearing", row.transform, 58, 23, 220, 9, wearing, fish == wearer ? FinpalsUITheme.Current.Positive : TankMenuStyle.Muted);
            if (fish == wearer) PixelUI.SetBoxColors(row.GetComponent<Image>(), TankMenuStyle.Selected, PixelUI.LINE);
            n++;
        }
        pickList.SetHeight(n * RowH);
        if (n == 0) PixelUI.Label("Empty", content, 0, 12, pickList.Width, 9, "NO FISH IN THE TANK YET", TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.UpperCenter);
        picker.SetActive(true);
    }

    void PickFish(FishController fish)
    {
        var fc = FishCosmetics.Instance;
        if (fc == null || pickItem == null) return;
        bool ok = pickPays ? fc.Buy(pickItem, fish) : fc.PutOn(pickItem, fish);
        if (!ok) return;
        picker.SetActive(false);
        Close(false);                                  // back to the tank to see it on the fish
    }

    // ---------------- helpers ----------------
    static GameObject Fullscreen(string name, Transform parent, Color dim, System.Action onTap)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.AddComponent<Image>().color = dim;
        var b = go.AddComponent<Button>(); b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => onTap());
        return go;
    }

    static Transform CenteredBox(Transform parent, float w, float h)
    {
        var box = PixelUI.Box("Panel", parent, 0, 0, w, h, PixelUI.BG, PixelUI.LINE);
        var rt = box.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        return rt;
    }
}

