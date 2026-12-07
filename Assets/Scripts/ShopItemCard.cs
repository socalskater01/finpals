using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Presentation only: ownership, affordability and actions are supplied by UpgradesUI.
public sealed class ShopItemCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    public const float Height = 96, Gap = 8;
    public ShopItem Item { get; private set; }
    public Button Action { get; private set; }
    public bool IsRare { get; private set; }
    Image box, portrait, icon;
    Text state, actionLabel;
    bool hovered, current;
    bool premium; Text rotation; long nextTimerSecond;
    public float CardHeight => ((RectTransform)transform).rect.height;
    Color rim;
    static Color Rare => FinpalsUITheme.Current.Lilac;
    static Color Portrait => FinpalsUITheme.Current.BackgroundRaised;

    public static int ColumnsFor(float width) => width >= 404 ? 2 : 1;

    public static ShopItemCard Create(Transform parent, ShopItem item, int index, float width,
        bool tank, System.Action action)
    {
        if (item is FishShopOffer fry && fry.Stage == 0 && fry.Limited)
            return CreatePremium(parent, fry, index, width, action);
        var panel = PixelUI.Box("Card" + index, parent, 0, 0, width, Height, TankMenuStyle.Row, PixelUI.LINE_DIM);
        var card = panel.gameObject.AddComponent<ShopItemCard>();
        card.Item = item; card.box = panel;
        // Centered pivot gives a restrained press without moving the grid's layout.
        var rt = panel.rectTransform;
        rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = new Vector2(width / 2, -Height / 2);
        string category = Category(item, out bool rare);
        card.IsRare = rare;
        card.rim = item is FishShopOffer tier ? FishRarityStyle.Accent(tier.Rarity)
            : FishRarityStyle.Coloured(item.ShopRarity) ? Accent(item) : PixelUI.LINE_DIM;
        card.portrait = SeaGlassUI.Fill("Portrait", rt, 6, 6, tank ? 78 : width - 12, tank ? 68 : 28,
            rare ? FinpalsUITheme.Current.BackgroundRaised : Portrait);
        var art = item.shopArt != null ? item.shopArt : item.ShopIcon;
        card.icon = PixelUI.Icon("Icon", rt, 0, 0, art, Color.white);
        FitArt(card.icon, art, tank ? 8 : 10, 8, tank ? 74 : width - 20, tank ? 64 : 24);
        if(item is FishShopOffer offer)
        {
            card.icon.enabled=false;
            FishCollectionUI.Preview(rt,offer.Genes,offer.Stage,tank?8:10,8,tank?74:width-20,tank?64:36);
        }
        float textX = tank ? 96 : 9, textWidth = tank ? width - 108 : width - 18;
        PixelUI.Label("Name", rt, textX, tank ? 9 : 38, textWidth, 9,
            item.displayName.ToUpperInvariant(), TankMenuStyle.Text);
        if (tank)
        {
            PixelUI.Label("Category", rt, textX, 23, textWidth, 9, category + " UNLOCK", TankMenuStyle.Muted);
            var description = PixelUI.Label("Description", rt, textX, 37, textWidth, 26,
                item.description, TankMenuStyle.Muted);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        card.state = PixelUI.Label("State", rt, textX, tank ? 66 : 51, textWidth, 9, "", TankMenuStyle.Muted);
        Price(rt, tank ? 96 : 9, 73, item);                    // centred on the action button (66 + 24/2)
        card.Action = TankMenuStyle.Button("Action", rt, width - 89, 66, 80, 24, "", action);
        card.actionLabel = card.Action.transform.Find("label").GetComponent<Text>();
        if (item.ShopRarity == FishRarity.Tidal)              // the rolling-wave rim, foam crest and bubbles
            TidalShimmer.Attach(rt, item.id, c => { card.rim = c; card.PaintBorder(); }, card.state);

        return card;
    }

    static ShopItemCard CreatePremium(Transform parent, FishShopOffer offer, int index, float width, System.Action action)
    {
        const float height = 112;
        var accent = FishRarityStyle.Accent(offer.Rarity);
        var panel = PixelUI.Box("PremiumCard" + index, parent, 0, 0, width, height, TankMenuStyle.Row, accent);
        var card = panel.gameObject.AddComponent<ShopItemCard>();
        card.Item = offer; card.box = panel; card.premium = true; card.IsRare = true; card.rim = accent;
        var rt = panel.rectTransform; rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = new Vector2(width / 2, -height / 2);
        PixelUI.Label("Name", rt, 12, 10, width - 128, 14, offer.displayName.ToUpperInvariant(), TankMenuStyle.Text, PixelUI.FONT_BIG);
        var badge = PixelUI.Box("RarityBadge", rt, width - 112, 8, 100, 18, TankMenuStyle.Navy, accent);
        PixelUI.Label("Rarity", badge.transform, 0, 4, 100, 9, FishRarityStyle.Label(offer.Rarity).ToUpperInvariant(), accent, PixelUI.FONT, TextAnchor.UpperCenter);
        var glow = accent; glow.a = .10f;
        card.portrait = SeaGlassUI.Fill("RarityGlow", rt, 8, 32, width - 16, 32, glow);
        card.portrait.raycastTarget = false;
        float slot = (width - 24) / 3;
        string[] labels = { "FRY · 0–4H", "JUVENILE · 4–24H", "ADULT · 24H+" };
        for (int stage = 0; stage < 3; stage++)
        {
            FishCollectionUI.Preview(rt, offer.Genes, stage, 12 + stage * slot, 30, slot - 4, 25);
            PixelUI.Label("Stage" + stage, rt, 12 + stage * slot, 56, slot - 4, 9,
                labels[stage], TankMenuStyle.Muted, PixelUI.FONT, TextAnchor.UpperCenter);
        }
        card.icon = PixelUI.Icon("UnusedIcon", rt, 0, 0, null, Color.white); card.icon.enabled = false;
        card.state = PixelUI.Label("State", rt, 12, 72, width - 24, 9, "", accent);
        if (offer.Limited) card.rotation = PixelUI.Label("WeeklyLimitTimer", rt, 12, 86, width - 120, 9, "", TankMenuStyle.Muted);
        Price(rt, width - 200, 72, offer);
        card.Action = TankMenuStyle.Button("Action", rt, width - 96, 82, 84, 24, "", action);
        card.actionLabel = card.Action.transform.Find("label").GetComponent<Text>();
        return card;
    }

    public void Place(float x, float y)
    {
        var rt = (RectTransform)transform;
        rt.anchoredPosition = new Vector2(x + rt.rect.width / 2, -y - CardHeight / 2);
    }

    public void Present(string status, string label, bool purchase, bool affordable, bool usable, bool active, bool tank)
    {
        current = active;
        string category = Category(Item, out bool rare);
        state.text = premium || tank ? status : category + " / " + status;
        if (rotation != null)
        {
            long second = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (second != nextTimerSecond)
            {
                nextTimerSecond = second;
                var end = ((long)FishShopCatalog.CurrentWeek + 1) * 7 * 86400 - 3 * 86400;
                var left = System.TimeSpan.FromSeconds(System.Math.Max(0, end - second));
                rotation.text = "LIMIT 1 / WEEK  ·  ROTATES " + left.Days + "d " + left.Hours + "h " + left.Minutes + "m";
            }
        }
        state.color = active ? TankMenuStyle.Aqua : Item is FishShopOffer offer ? FishRarityStyle.Accent(offer.Rarity)
            : FishRarityStyle.Coloured(Item.ShopRarity) ? Accent(Item) : TankMenuStyle.Muted;
        actionLabel.text = label;
        Action.interactable = usable && (!purchase || affordable);
        icon.color = purchase && !affordable ? FinpalsUITheme.Current.DisabledTint : Color.white;
        Color fill = !Action.interactable ? FinpalsUITheme.Current.ButtonDisabled
            : purchase ? TankMenuStyle.Gold : active ? TankMenuStyle.Selected : TankMenuStyle.Row;
        Color border = active ? TankMenuStyle.Aqua : purchase && affordable ? TankMenuStyle.Gold : PixelUI.LINE_DIM;
        GoldPrimaryButton.Apply(Action, purchase && Action.interactable, fill, border,
            !Action.interactable ? TankMenuStyle.Muted : TankMenuStyle.Text);
        PaintBorder();
    }

    void PaintBorder()
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        bool focused = selected != null && selected.transform.IsChildOf(transform);
        PixelUI.SetBoxColors(box, TankMenuStyle.Row, hovered || focused || current ? TankMenuStyle.Aqua : rim);
    }
    public void OnPointerEnter(PointerEventData data) { hovered = true; PaintBorder(); }
    public void OnPointerExit(PointerEventData data) { hovered = false; transform.localScale = Vector3.one; PaintBorder(); }
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left) transform.localScale = Vector3.one * .98f;
    }
    public void OnPointerUp(PointerEventData data) { transform.localScale = Vector3.one; }
    void OnDisable() { hovered = false; transform.localScale = Vector3.one; }

    public static string Category(ShopItem item, out bool rare)
    {
        rare = false;
        if(item is FishShopOffer offer){rare=FishRarityStyle.Coloured(offer.Rarity);return FishRarityStyle.Label(offer.Rarity).ToUpperInvariant();}
        if (item is FishSpecies)
        {
            rare = FishRarityStyle.Coloured(item.ShopRarity);
            return FishRarityStyle.Label(item.ShopRarity).ToUpperInvariant();
        }
        if (item is FishCosmetic cos)
        {
            rare = FishRarityStyle.Coloured(cos.ShopRarity);
            if (cos.Mythic) return "MYTHIC";
            if (cos.source == FishCosmetic.Source.Seasonal) return FishCosmetic.SeasonNames[cos.season] + " " + FishCosmetic.KindName(cos.kind);
            if (cos.source == FishCosmetic.Source.Earned) return "EARNED " + FishCosmetic.KindName(cos.kind);
            return rare ? FishRarityStyle.Label(cos.ShopRarity).ToUpperInvariant() + " " + FishCosmetic.KindName(cos.kind) : FishCosmetic.KindName(cos.kind);
        }
        if (item is WaterEffect && FishRarityStyle.Coloured(item.ShopRarity)) { rare = true; return FishRarityStyle.Label(item.ShopRarity).ToUpperInvariant(); }
        if (item is WaterEffect fx) return fx.kind == WaterEffect.Kind.Lighting ? "LIGHTING" : fx.kind == WaterEffect.Kind.Backdrop ? "BACKDROP" : "AURA";
        if (item is Decoration toy && toy.GetComponent<FishToy>() != null)
        {
            rare = FishRarityStyle.Coloured(item.ShopRarity);
            return rare ? FishRarityStyle.Label(item.ShopRarity).ToUpperInvariant() + " TOY" : "TOY";
        }
        if (item is Critter && FishRarityStyle.Coloured(item.ShopRarity))
        {
            rare = true;
            return FishRarityStyle.Label(item.ShopRarity).ToUpperInvariant() + (UpgradesUI.IsPet(item) ? " PET" : " HELPER");
        }
        return UpgradesUI.IsPet(item) ? "PET" : item is Critter ? "HELPER" : "DECOR";
    }

    // every item's rarity colour (mythic cosmetics / toys report FishRarity.Special = MYTHIC pink)
    public static Color Mythic => FishRarityStyle.Mythic;
    public static Color Accent(ShopItem item) => FishRarityStyle.Accent(item.ShopRarity);

    static void FitArt(Image image, Sprite sprite, float x, float y, float width, float height)
    {
        Vector2 size = sprite != null ? new Vector2(Px.ArtW(sprite), Px.ArtH(sprite)) : new Vector2(16, 16);   // art pixels
        float fit = Mathf.Min(width / size.x, height / size.y);
        float scale = fit >= 1 ? Mathf.Min(2, Mathf.Floor(fit)) : fit;
        size = new Vector2(Mathf.Round(size.x * scale), Mathf.Round(size.y * scale));
        PixelUI.Place(image.rectTransform, x + Mathf.Round((width - size.x) / 2),
            y + Mathf.Round((height - size.y) / 2), size.x, size.y);
    }

    static void Price(Transform parent, float x, float y, ShopItem item)
    {
        if (item.shellCost > 0)
        {
            PixelUI.Icon("Shell", parent, x, y, PixelUI.UISprite("shell"), Color.white);
            PixelUI.Label("ShellCost", parent, x + 13, y + 2, item.shellCost.ToString().Length * 6 + 2, 9,
                item.shellCost.ToString(), TankMenuStyle.Text);
            x += 13 + item.shellCost.ToString().Length * 6 + 8;
        }
        if (item.pearlCost > 0)
        {
            PixelUI.Icon("Pearl", parent, x, y + 1, PixelUI.UISprite("pearl"), Color.white);
            PixelUI.Label("PearlCost", parent, x + 11, y + 2, item.pearlCost.ToString().Length * 6 + 2, 9,
                item.pearlCost.ToString(), TankMenuStyle.Text);
        }
    }
}

