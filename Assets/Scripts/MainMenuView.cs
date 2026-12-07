using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Presentation only: HatcheryManager owns save detection, previews, selection and scene entry.
public sealed class MainMenuView : MonoBehaviour
{
    public sealed class Actions
    {
        public Action Continue, StartAquarium, ConfirmNewTank, StartPair, BackFromPick;
    }

    static Color Pale => FinpalsUITheme.Current.TextPrimary;
    static Color Navy => FinpalsUITheme.Current.ButtonSecondary;
    static Color Aqua => FinpalsUITheme.Current.TextSecondary;
    const float PrimaryWidth = 94, LandingPrimaryWidth = 108, SecondaryWidth = 72;

    public Text TipText { get; private set; }
    public Text Instruction { get; private set; }
    public Button StartPairButton { get; private set; }
    public bool IsModalOpen => confirm.activeSelf || collection.activeSelf || tutorial.IsOpen || settings.IsOpen;

    Actions actions;
    RectTransform safe, content, quiet, brand;
    GameObject landing, secondary, picker, confirm, collection;
    Button primary, newTankButton, collectionButton, tutorialButton, settingsButton;
    float layoutWidth = -1;
    TutorialUI tutorial;
    SettingsUI settings;
    MenuFishPresentation fishPresentation;
    CanvasGroup entrance;
    float entranceTime;
    bool returning;
    readonly List<UnityEngine.Object> generatedArt = new List<UnityEngine.Object>();

    public static MainMenuView Create(Actions bindings)
    {
        var canvas = PixelUI.CreateCanvas("TitleCanvas", 50);
        var view = canvas.gameObject.AddComponent<MainMenuView>();
        view.actions = bindings;
        view.Build();
        return view;
    }

    void Build()
    {
        var atmosphere = Stretch("Atmosphere", transform);
        atmosphere.gameObject.AddComponent<Image>().color = FinpalsUITheme.Alpha(FinpalsUITheme.Current.BackgroundDeep, .10f);
        atmosphere.GetComponent<Image>().raycastTarget = false;
        MenuAquariumLight.Create(atmosphere);
        safe = Stretch("SafeArea", transform);
        gameObject.AddComponent<MenuSafeArea>().Bind(safe);
        content = PixelUI.Rect("Content", safe, 0, 0, 280, 172);
        Anchor(content, new Vector2(.5f, .5f), Vector2.zero, new Vector2(.5f, .5f));
        entrance = content.gameObject.AddComponent<CanvasGroup>();
        entrance.alpha = 0f; // Input remains live during the short fade.
        Gradient("CenterShade", content, 280, 220);

        brand = PixelUI.Rect("Brand", content, 0, 0, 240, 62);
        Top(brand, 0, 0);
        LogoUI.Create(brand, 0, .90f, true);
        var subtitleRect = PixelUI.Rect("Subtitle", brand, 0, 0, 280, 18);
        Top(subtitleRect, 0, 51);
        var subtitle = subtitleRect.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
        FinpalsTypography.Apply(subtitle, FinpalsTypography.Role.DisplayMedium);
        // Local material: the outline must not alter the shared font or other menus.
        var subtitleMaterial = new Material(subtitle.fontSharedMaterial);
        generatedArt.Add(subtitleMaterial);
        subtitleMaterial.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, new Color32(4, 24, 29, 255));
        subtitleMaterial.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, .3f);
        subtitleMaterial.EnableKeyword("OUTLINE_ON");
        subtitle.fontSharedMaterial = subtitleMaterial;
        subtitle.UpdateMeshPadding();
        subtitle.text = "A POCKET AQUARIUM";
        subtitle.characterSpacing = 6;
        subtitle.wordSpacing = 22;                      // the gap between words reads wider than the letter spacing
        subtitle.ForceMeshUpdate();
        var underline = PixelUI.Rect("SubtitleUnderline", brand, 0, 0, subtitle.preferredWidth + 10, 2.5f);
        Top(underline, 0, 68);
        var accent = underline.gameObject.AddComponent<SeaGlassGraphic>();
        accent.color = new Color32(4, 24, 29, 255); accent.Radius = 1.25f; accent.raycastTarget = false;
        subtitle.color = FinpalsUITheme.Current.Turquoise;
        subtitle.alignment = TMPro.TextAlignmentOptions.Center;
        quiet = PixelUI.Rect("QuietZone", content, 0, 0, 196, 164);
        Top(quiet, 0, -4);
        fishPresentation = gameObject.AddComponent<MenuFishPresentation>();

        landing = Stretch("Landing", content).gameObject;
        primary = MenuButton("Primary", landing.transform, 0, 80.5f, LandingPrimaryWidth, 20, "CONTINUE",
            () => { if (returning) actions.Continue?.Invoke(); else actions.StartAquarium?.Invoke(); }, true, 15);
        secondary = Stretch("Secondary", landing.transform).gameObject;
        newTankButton = MenuButton("NewTank", secondary.transform, -114, 113, SecondaryWidth, 16,
            "NEW TANK", () => confirm.SetActive(true), labelSize: 9);
        collectionButton = MenuButton("Collection", secondary.transform, -38, 113, SecondaryWidth, 16,
            "COLLECTION", () => collection.SetActive(true), labelSize: 9);
        tutorialButton = MenuButton("Tutorial", landing.transform, 38, 113, SecondaryWidth, 16, "TUTORIAL", () => tutorial.Open(), labelSize: 9);
        settingsButton = MenuButton("Settings", landing.transform, 114, 113, SecondaryWidth, 16, "SETTINGS", OpenSettings, labelSize: 9);

        BuildPicker();
        BuildTip();
        tutorial = TutorialUI.Create(safe);
        settings = Stretch("SettingsHost", safe).gameObject.AddComponent<SettingsUI>();
        BuildModals();
    }

    void BuildPicker()
    {
        var row = PixelUI.Rect("Picker", safe, 0, 0, 340, 84);
        Anchor(row, new Vector2(.5f, 0), new Vector2(0, 34), new Vector2(.5f, 0));
        picker = row.gameObject;
        Instruction = PixelUI.Label("Instruction", row, 0, 0, 332, 18, "", Pale,
            PixelUI.FONT, TextAnchor.UpperCenter);
        Top(Instruction.rectTransform, 0, 0);
        Instruction.horizontalOverflow = HorizontalWrapMode.Wrap;
        Shadow(Instruction);
        StartPairButton = MenuButton("StartPair", row, 0, 23, PrimaryWidth, 26, "START", () => actions.StartPair?.Invoke(), true);
        Tertiary("Back", row, -54, 59, "BACK", () => actions.BackFromPick?.Invoke());
        Tertiary("Tutorial", row, 54, 59, "TUTORIAL", () => tutorial.Open());
        picker.SetActive(false);
    }

    void BuildTip()
    {
        var footer = PixelUI.Rect("Tip", safe, 0, 0, 300, 28);
        Anchor(footer, new Vector2(.5f, 0), new Vector2(0, 7), new Vector2(.5f, 0));
        TipText = PixelUI.Label("Text", footer, 0, 0, 300, 28, "", FinpalsUITheme.Current.TextSecondary, 9, TextAnchor.MiddleCenter);
        FinpalsTypography.Apply(TipText, FinpalsTypography.Role.BodySmall, 9);
        TipText.horizontalOverflow = HorizontalWrapMode.Wrap;
        var outline = TipText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(4, 24, 29, 255);
        outline.effectDistance = new Vector2(.45f, -.45f);
        outline.useGraphicAlpha = true; // Follow the existing tip fade, including its prefix.
    }

    void BuildModals()
    {
        confirm = Modal("NewTankConfirmation");
        var box = Panel(confirm.transform, 272, 114);
        PixelUI.Label("Title", box, 0, 12, 272, 9, "START A NEW AQUARIUM?", Pale, PixelUI.FONT, TextAnchor.UpperCenter);
        var description = PixelUI.Label("Description", box, 18, 32, 236, 42,
            "YOUR CURRENT AQUARIUM WILL BE REPLACED AFTER YOU CHOOSE A NEW PAIR. DECOR, SHELLS AND PEARLS STAY.",
            Aqua, PixelUI.FONT, TextAnchor.UpperCenter);
        description.horizontalOverflow = HorizontalWrapMode.Wrap;
        MenuButton("Cancel", box, -60, 82, 104, 22, "CANCEL", () => confirm.SetActive(false));
        MenuButton("Confirm", box, 60, 82, 104, 22, "NEW TANK", () =>
        {
            confirm.SetActive(false);
            actions.ConfirmNewTank?.Invoke();
        }, true);
        confirm.SetActive(false);

        collection = Modal("Collection");
        box = Panel(collection.transform, 260, 104);
        PixelUI.Label("Title", box, 0, 12, 260, 14, "COLLECTION", Pale, PixelUI.FONT_BIG, TextAnchor.UpperCenter);
        PixelUI.Label("Description", box, 0, 40, 260, 9, "MORE FINPALS TO DISCOVER", Aqua, PixelUI.FONT, TextAnchor.UpperCenter);
        PixelUI.Label("ComingSoon", box, 0, 55, 260, 9, "COMING SOON", PixelUI.MUTED, PixelUI.FONT, TextAnchor.UpperCenter);
        MenuButton("Back", box, 0, 76, 104, 20, "BACK", () => collection.SetActive(false));
        collection.SetActive(false);
    }

    public void ShowLanding(bool hasSavedTank, int fishCount)
    {
        returning = hasSavedTank;
        landing.SetActive(true); picker.SetActive(false);
        primary.transform.Find("label").GetComponent<Text>().text = returning ? "CONTINUE" : "START AQUARIUM";
        secondary.SetActive(returning);
        FinpalsTypography.Apply(primary.transform.Find("label").GetComponent<Text>(),
            returning ? FinpalsTypography.Role.PrimaryButton : FinpalsTypography.Role.CompactButton,
            returning ? 15 : 10);
        LayoutActions();
        fishPresentation.Focus(quiet);
    }

    public static string FormatTip(string tip) => "<b><color=#F5F0E6>TIP:</color></b> " + tip;

    void LateUpdate()
    {
        if (safe != null && !Mathf.Approximately(layoutWidth, safe.rect.width)) LayoutActions();
    }

    void LayoutActions()
    {
        layoutWidth = safe.rect.width;
        bool narrow = layoutWidth < 332;
        Top((RectTransform)newTankButton.transform, narrow ? -38 : -114, 113);
        Top((RectTransform)collectionButton.transform, narrow ? 38 : -38, 113);
        Top((RectTransform)tutorialButton.transform, !returning || narrow ? -38 : 38, returning && narrow ? 143 : 113);
        Top((RectTransform)settingsButton.transform, !returning || narrow ? 38 : 114, returning && narrow ? 143 : 113);
    }

    public void ShowPicker()
    {
        landing.SetActive(false); picker.SetActive(true);
        fishPresentation.Focus(brand); // Keep the middle of the aquarium available for selection.
    }

    public void ReleaseFishQuietZone() { fishPresentation.enabled = false; }

    void OpenSettings()
    {
        settings.Open();
        // Reuse the existing panel without exposing its Tank-only save-and-return action.
        settings.HideTitleButton();
    }

    void Update()
    {
        if (entrance.alpha >= 1f) return;
        entranceTime += Time.unscaledDeltaTime;
        entrance.alpha = Mathf.Clamp01(entranceTime / .28f);
    }

    Button MenuButton(string name, Transform parent, float x, float y, float w, float h, string label, Action click, bool gold = false, int labelSize = 0)
    {
        var button = PixelUI.Button(name, parent, 0, 0, w, h, label, click);
        Top((RectTransform)button.transform, x, y);
        var labelText = button.transform.Find("label").GetComponent<Text>();
        FinpalsTypography.Apply(labelText, name == "Primary" ? FinpalsTypography.Role.PrimaryButton : labelSize == 9 || h <= 14 ? FinpalsTypography.Role.CompactButton : FinpalsTypography.Role.ButtonText, labelSize);
        PixelUI.Place(labelText.rectTransform, 3, (h - 9) / 2, w - 6, 9);
        labelText.alignment = TextAnchor.MiddleCenter;
        if (h < 24)
        {
            var hit = button.transform.Find("TouchArea") as RectTransform;
            if (hit == null) { hit = TankMenuStyle.Stretch("TouchArea", button.transform); hit.gameObject.AddComponent<Image>().color = Color.clear; }
            hit.offsetMin = new Vector2(-2, -(24 - h) / 2); hit.offsetMax = new Vector2(2, (24 - h) / 2); hit.SetAsFirstSibling();
        }
        SeaGlassUI.ButtonStates(button);
        GoldPrimaryButton.Apply(button, gold, Navy, FinpalsUITheme.Current.Aqua, Pale);
        return button;
    }

    Button Tertiary(string name, Transform parent, float x, float y, string label, Action click)
    {
        var button = MenuButton(name, parent, x, y, 76, 18, label, click);
        PixelUI.SetBoxColors(button.GetComponent<Image>(), FinpalsUITheme.Current.BackgroundPanel, FinpalsUITheme.Current.BorderMuted);
        Shadow(button.transform.Find("label").GetComponent<Text>());
        return button;
    }

    GameObject Modal(string name)
    {
        var root = Stretch(name, safe).gameObject;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;
        return root;
    }

    static Transform Panel(Transform parent, float width, float height)
    {
        var box = PixelUI.Box("Panel", parent, 0, 0, width, height, PixelUI.BG, Aqua);
        Anchor(box.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(.5f, .5f));
        return box.transform;
    }

    // Tiny point-filtered alpha field: no source-art changes and no opaque rectangular panel.
    void Gradient(string name, Transform parent, int width, int height)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f - size * .5f) / (size * .5f);
                float dy = (y + .5f - size * .5f) / (size * .5f);
                float a = Mathf.Clamp01(1f - dx * dx - dy * dy);
                pixels[y * size + x] = (Color32)FinpalsUITheme.Alpha(FinpalsUITheme.Current.BackgroundDeep, a * a * .4f);
            }
        texture.SetPixels32(pixels); texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 1f);
        generatedArt.Add(sprite); generatedArt.Add(texture);
        var image = PixelUI.Fill(name, parent, 0, 0, width, height, Color.white);
        image.sprite = sprite;
        Anchor(image.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(.5f, .5f));
    }

    void OnDestroy()
    {
        foreach (var asset in generatedArt)
            if (asset != null) { if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset); }
        generatedArt.Clear();
    }

    static RectTransform Stretch(string name, Transform parent)
    {
        var rect = PixelUI.Rect(name, parent, 0, 0, 0, 0);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    static void Top(RectTransform rect, float x, float y)
    { Anchor(rect, new Vector2(.5f, 1), new Vector2(x, -y), new Vector2(.5f, 1)); }

    static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 pivot)
    { rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.anchoredPosition = position; }

    static void Shadow(Text text)
    {
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = FinpalsUITheme.Current.Shadow;
        shadow.effectDistance = new Vector2(0, -1);
    }
}
