using UnityEngine;
using UnityEngine.UI;

// Presentation-only host for the unchanged catalog/purchase handlers.
public sealed class HermitShopWindow : MonoBehaviour
{
    public UpgradesUI Catalog { get; private set; }
    public bool IsOpen => gameObject.activeSelf;
    MerchantUI owner;
    Canvas canvas;
    RectTransform panel, catalogRoot;
    CurrencyCounterUI shells, pearls;
    Button specials;
    Text timer;
    public void Build(MerchantUI merchant)
    {
        owner = merchant;
        canvas = GetComponentInParent<Canvas>();
        var shade = gameObject.AddComponent<Image>(); shade.color = FinpalsUITheme.Current.Scrim;
        var dismiss = gameObject.AddComponent<Button>(); dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(Back);
        panel = PixelUI.Box("HermitPanel", transform, 0, 0, 464, 330,
            TankMenuStyle.Navy, TankMenuStyle.Gold).rectTransform;
        panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f,.5f);
        panel.anchoredPosition = Vector2.zero;
        PixelUI.Label("Title", panel, 10, 9, 290, 16, "SHELDON'S SHOP", TankMenuStyle.Gold, PixelUI.FONT_BIG);
        timer = PixelUI.Label("VisitTime", panel, 10, 28, 370, 9, "", TankMenuStyle.Muted);
        var close = TankMenuStyle.Button("Close", panel, 432, 8, PixelUI.CLOSE, PixelUI.CLOSE, "X", owner.Close);
        var rt = (RectTransform)close.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1,1); rt.anchoredPosition = new Vector2(-21,-20);
        catalogRoot = PixelUI.Rect("CatalogHost", panel, 10, 44, 444, 244);
        var modals = TankMenuStyle.Stretch("Modals", transform);
        Catalog = TankMenuShell.Layer<UpgradesUI>(catalogRoot, "Catalog");
        Catalog.Configure(modals);
        Catalog.OnClosed = owner.Close; Catalog.OnReturnToTank = owner.Close;
        Catalog.OnPlace = item => DecorationManager.Instance?.BeginPlacement(item);
        shells = CurrencyCounterUI.Create(panel,false); pearls = CurrencyCounterUI.Create(panel,true);
        specials = TankMenuStyle.Button("VisitSpecials",panel,290,296,164,24,"VISIT SPECIALS",owner.ShowSpecials);
    }
    public void Open() { gameObject.SetActive(true); Layout(); Catalog.Open(); }
    public void Hide() { Catalog.HidePage(); gameObject.SetActive(false); }
    public void Back() { if (Catalog.HasModalOpen) Catalog.HideModals(); else owner.Close(); }
    void Layout()
    {
        float scale = canvas.scaleFactor;
        float pixels = scale >= 4 ? Mathf.Floor(scale*.75f) : scale;
        panel.localScale = Vector3.one * (pixels/scale);
        panel.sizeDelta = new Vector2(Mathf.Min(464,Screen.safeArea.width/pixels-16),Mathf.Min(330,Screen.safeArea.height/pixels-16));
        float w=panel.rect.width,h=panel.rect.height;
        PixelUI.Place(catalogRoot,10,44,w-20,h-84);
        shells.Place(10,h-34); pearls.Place(94,h-34);
        TankMenuStyle.PlaceNavigation(specials,w-174,h-34,164);
    }
    void Update()
    {
        if(Input.GetKeyDown(KeyCode.Escape))Back();
        shells.SetAmount(Wallet.Shells); pearls.SetAmount(Wallet.Pearls);
        var crab=HermitMerchant.Active;
        int seconds=crab!=null?Mathf.Max(0,Mathf.CeilToInt(crab.StayLeft)):0;
        timer.text="VISITING · "+seconds/60+":"+(seconds%60).ToString("00")+" LEFT · PAUSED WHILE BROWSING";
    }
    void LateUpdate() { Layout(); }
}
