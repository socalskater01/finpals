using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Presentation only. Rename retains its existing intentional name/event write.
// Memories reads Count; it never initializes a store, recalls, edits or saves.
public sealed class FishDetailsUI : MonoBehaviour
{
    public FishState Target { get; private set; }
    public bool IsOpen { get; private set; }
    public bool IsEditingName => editingName;
    public bool HasInfoOpen => tooltip != null && tooltip.IsOpen;
    public bool HasMemoriesOpen => memoriesDialog != null && memoriesDialog.IsOpen;
    public FishDetailStat SelectedStat { get; private set; }
    public int MemoryCount => memory != null && memory.Memories != null ? memory.Memories.Count : 0;
    TankMenuScroll list;
    Image identityCard, bondCard, needsCard, personalityCard, fishIcon, moodChip;
    FishDetailsPreview preview;
    TMP_Text nameText, identityText, moodText, bondText, memoryLabel, rarityText;
    readonly Image[] traitChips = new Image[3];
    readonly TMP_Text[] traitLabels = new TMP_Text[3];
    string[] traits = new string[0];
    TMP_InputField nameInput;
    Button renameButton, memoriesButton;
    SeaGlassTooltip tooltip;
    SeaGlassDialog memoriesDialog;
    FishController controller;
    FishSpecies species;
    FishMemoryComponent memory;
    bool editingName;
    float nextRefresh;
    float traitBottom = 48;
    string lastName, lastSpecies, lastInfoName;
    int lastStage = -1, lastPersonality = -1, lastBond = -1, lastCount = -1, lastInfoTenth = -1;
    FishCurrentState lastMood = (FishCurrentState)(-1);
    Vector2 lastSize;
    public float LayoutUnit { get; private set; } = 1;
    public void SetLayoutUnit(float unit)
    {
        if (list == null || Mathf.Approximately(unit, LayoutUnit)) return;
        FishDetailsTypography.ResizeGeometry(transform, unit / LayoutUnit, false);
        LayoutUnit = unit;
        Layout();
    }
    void Place(RectTransform rect, float x, float y, float w, float h)
        => FishDetailsTypography.Place(rect, x, y, w, h, LayoutUnit);
    readonly SeaGlassStatBar[] rows = new SeaGlassStatBar[7];

    public void Open(FishState fish)
    {
        if (fish == null) return;
        if (list == null) Build();
        CancelRename(); CloseInfo(); CloseMemories();
        Target = fish; controller = fish.GetComponent<FishController>(); species = fish.GetComponent<FishSpecies>();
        memory = fish.GetComponent<FishMemoryComponent>();
        gameObject.SetActive(true); IsOpen = true;
        var genes = fish.GetComponent<FishGeneticsComponent>()?.Export();
        rarityText.text = genes != null && genes.IsValid ? FishRarityStyle.Label(genes.rarity).ToUpperInvariant() : "";
        rarityText.color = genes != null && genes.IsValid ? FishRarityStyle.Accent(genes.rarity) : FinpalsUITheme.Current.TextSecondary;
        lastName = lastSpecies = null; lastStage = lastPersonality = lastBond = lastCount = -1; lastMood = (FishCurrentState)(-1);
        preview.Bind(fish);
        list.Content.anchoredPosition = Vector2.zero;
        Layout(); RefreshNow(true);
    }
    public void Close() { CancelRename(); CloseInfo(); CloseMemories(); IsOpen = false; gameObject.SetActive(false); }
    void OnDisable() { CancelRename(); CloseInfo(); CloseMemories(); }

    void Build()
    {
        var theme = FinpalsUITheme.Current;
        list = TankMenuScroll.Create(transform, 0, 0, 548, 278);
        list.transform.Find("Track").GetComponent<Image>().color = theme.BackgroundDeep;
        list.transform.Find("Track/Thumb").GetComponent<Image>().color = theme.BorderBright;
        var p = list.Content;
        identityCard = PixelUI.Box("Identity", p, 0, 0, 380, 128, Color.clear, Color.clear);
        // Outside the scrolling information cards, with no portrait background or gameplay object.
        fishIcon = PixelUI.Icon("FishPortrait", transform, 0, 2, null, Color.white);
        preview = fishIcon.gameObject.AddComponent<FishDetailsPreview>();
        nameText = FishDetailsTypography.Label("FishName", identityCard.transform, 136, 7, 200, 26, "", theme.FishNameAccent, 30);
        FishDetailsTypography.Apply(nameText, FinpalsTypography.Role.FishName);
        nameText.richText = false;
        identityText = FishDetailsTypography.Label("FishIdentity", identityCard.transform, 136, 39, 230, 9, "", theme.TextSecondary);
        FishDetailsTypography.SupportBold(identityText, 22);
        for (int i = 0; i < 3; i++)
        {
            traitChips[i] = SeaGlassUI.Fill("TraitChip" + i, identityCard.transform, 136, 59, 70, 16,
                Color.Lerp(theme.BackgroundDeep, theme.Turquoise, .16f), 8);
            traitLabels[i] = FishDetailsTypography.Label("PersonalityTrait", traitChips[i].transform, 7, 4, 56, 9, "", theme.Seafoam);
        }
        moodChip = SeaGlassUI.Fill("StateChip", identityCard.transform, 136, 106, 180, 16, theme.BackgroundPanel, 4);
        moodText = FishDetailsTypography.Label("CurrentState", moodChip.transform, 7, 4, 166, 9, "", theme.WarmAccent);
        rarityText = FishDetailsTypography.Label("FishRarity", identityCard.transform, 0, 72, 140, 20, "", theme.TextSecondary, 20, TextAnchor.UpperRight);
        moodText.fontSize = 20; moodText.fontStyle = FontStyles.Bold;
        renameButton = FishDetailsTypography.Button("Rename", identityCard.transform, 342, 8, 26, 26, "", BeginRename);
        string[] pencil = { "......##", ".....###", "....###.", "...###..", "..###...", ".###....", ".##.....", "#......." };
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
            if (pencil[y][x] == '#') PixelUI.Fill("Pencil", renameButton.transform, 9 + x, 9 + y, 1, 1, theme.TextPrimary);
        renameButton.GetComponent<SeaGlassPanel>().SetTheme(theme);
        PixelUI.SetBoxColors(renameButton.GetComponent<Image>(), theme.ButtonSecondary, theme.BorderBright);
        BuildNameInput(identityCard.transform);
        bondCard = Section(p, "Bond", "YOUR BOND", theme.BondAccent, false);
        var heart = PixelUI.Rect("BondHeart", bondCard.transform, 8, 8, 12, 10); heart.localScale = Vector3.one;
        SeaGlassUI.Heart(heart, 0, 0, theme.BondAccent);
        rows[6] = SeaGlassStatBar.Create(bondCard.transform, "StatTrust", "TRUST", theme.BondAccent, theme.NeedBarBackground, () => OpenStat(FishDetailStat.Trust), 0, theme);
        bondText = FishDetailsTypography.Label("BondDescription", bondCard.transform, 12, 91, 130, 30, "", theme.TextPrimary);
        bondText.textWrappingMode = TextWrappingModes.Normal; bondText.lineSpacing = 1f;
        FishDetailsTypography.SupportBold(bondText, 20);
        needsCard = Section(p, "Needs", "NEEDS", theme.Aqua);
        personalityCard = Section(p, "Personality", "PERSONALITY", theme.Lilac);
        foreach (var chip in traitChips) chip.transform.SetParent(personalityCard.transform, false);
        for (int i = 0; i < 6; i++)
        {
            var stat = (FishDetailStat)i;
            rows[i] = SeaGlassStatBar.Create(i < 3 ? needsCard.transform : personalityCard.transform,
                "Stat" + stat, FishDetailsPresentation.Label(stat), SeaGlassCharacter.StatAccent(stat, FinpalsUITheme.Current), i < 3 ? theme.NeedBarBackground : theme.PersonalityBarBackground,
                () => OpenStat(stat), palette: theme);
        }
        memoriesButton = FishDetailsTypography.Button("Memories", p, 368, 240, 174, 28, "", OpenMemories);
        PixelUI.SetBoxColors(memoriesButton.GetComponent<Image>(), Color.Lerp(theme.BackgroundDeep, theme.Lilac, .10f), theme.Lilac);

        SeaGlassUI.Fill("PearlGlow", memoriesButton.transform, 8, 8, 15, 15, FinpalsUITheme.Alpha(theme.Lilac, .035f), 7.5f);
        PixelUI.Icon("MemoryPearl", memoriesButton.transform, 11, 11, PixelUI.UISprite("pearl"), Color.white);

        memoryLabel = memoriesButton.transform.Find("label").GetComponent<TMP_Text>();
        memoryLabel.color = theme.TextPrimary;
        memoryLabel.fontSize = 20;
        // Hidden extension slot until player-safe relationship formatting exists.
        PixelUI.Rect("FutureRelationships", p, 0, 280, 548, 0).gameObject.SetActive(false);
        tooltip = SeaGlassTooltip.Create(transform, theme);
        memoriesDialog = SeaGlassDialog.Create(transform, "MemoriesPopup", "MEMORIES", theme);
    }
    static Image Section(Transform parent, string name, string title, Color accent, bool scale = true)
    {
        var theme = FinpalsUITheme.Current;
        var box = PixelUI.Box(name, parent, 0, 0, 200, 104, name == "Personality" ? Color.Lerp(theme.BackgroundRaised, theme.Lilac, .06f) : theme.BackgroundRaised, Color.Lerp(theme.BorderMuted, accent, .25f));
        // One consistent card border; section titles and spacing carry the hierarchy.
        var heading = FishDetailsTypography.Label("Heading", box.transform, scale ? 26 : 31, 11, 130, 9, title, accent);
        heading.fontSize = 21;
        if (scale)
        {
            var inset = SeaGlassCharacter.StretchFill("Inset", box.transform, theme.BackgroundInset, 4);
            inset.rectTransform.offsetMin = new Vector2(6, 5); inset.rectTransform.offsetMax = new Vector2(-6, -26);
            if (name == "Needs")
            {
                SeaGlassUI.Fill("Droplet", box.transform, 12, 11, 6, 8, accent, 3);
                PixelUI.Fill("DropLight", box.transform, 13, 12, 1, 2, theme.TextPrimary);
            }
            else SeaGlassCharacter.Sparkle(box.transform, 12, 12, accent);
        }
        return box;
    }
    void Layout()
    {
        var size = ((RectTransform)transform).rect.size; lastSize = size;
        float w = Mathf.Max(300, size.x / LayoutUnit) - 6;
        float height = size.y / LayoutUnit;
        Place((RectTransform)list.transform, 0, 0, w + 6, height);
        Place(list.Scroll.viewport, 0, 0, w, height);
        list.Content.sizeDelta = new Vector2(w, 468) * LayoutUnit;
        Place((RectTransform)list.transform.Find("Track"), w + 3, 0, 2, height);
        Place(identityCard.rectTransform, 0, 0, w, 92);
        nameText.fontSize = 46 * LayoutUnit;
        Place(nameText.rectTransform, 4, 1, w - 42, 46);
        Place(identityText.rectTransform, 4, 46, w - 8, 22);
        LayoutMood(); FitName();
        PlaceButton(renameButton, w - 30, 4, 26, 26);
        Place(nameInput.GetComponent<RectTransform>(), 4, 0, w - 42, 38);
        Place(nameInput.textComponent.rectTransform, 4, 8, w - 50, 22);
        Place(bondCard.rectTransform, 0, 102, w, 80);
        Place(bondCard.transform.Find("Heading").GetComponent<RectTransform>(), 25, 6, w - 34, 21);
        rows[6].PlaceReadable(8, 28, w - 16, LayoutUnit);
        Place(bondText.rectTransform, 10, 55, w - 20, 20);
        Place(needsCard.rectTransform, 0, 192, w, 130);
        Place(personalityCard.rectTransform, 0, 332, w, 160);
        foreach (var card in new[] { needsCard, personalityCard })
        {
            Place(card.transform.Find("Heading").GetComponent<RectTransform>(), 24, 6, w - 34, 21);
            var inset = (RectTransform)card.transform.Find("Inset"); inset.offsetMax = new Vector2(-6, -26) * LayoutUnit;
        }
        LayoutTraits();
        float personalityRows = traitBottom + 8;
        float personalityHeight = personalityRows + 96;
        Place(personalityCard.rectTransform, 0, 332, w, personalityHeight);
        for (int i = 0; i < 6; i++) rows[i].PlaceReadable(8, (i < 3 ? 30 : personalityRows) + (i % 3) * 32, w - 16, LayoutUnit);
        float memoriesY = 332 + personalityHeight + 10;
        PlaceButton(memoriesButton, 0, memoriesY, w, 32);
        Place(memoryLabel.rectTransform, 8, 6, w - 16, 20);
        memoryLabel.alignment = TextAlignmentOptions.Midline;
        list.SetHeight((memoriesY + 40) * LayoutUnit); CloseInfo();
    }
    public static string DisplayName(string value) => string.IsNullOrEmpty(value) ? "" : char.ToUpperInvariant(value[0]) + value.Substring(1);

    void FitName()
    {
        nameText.fontSize = 46 * LayoutUnit;
        while (nameText.fontSize > 30 * LayoutUnit && nameText.preferredWidth > nameText.rectTransform.rect.width) nameText.fontSize -= LayoutUnit;
    }
    void LayoutMood()
    {
        float width = identityCard.rectTransform.rect.width / LayoutUnit - 8;
        Place(moodChip.rectTransform, 4, 72, width - 148, 20);
        Place(rarityText.rectTransform, width - 136, 72, 140, 20);
        moodChip.color = Color.clear;
        Place(moodText.rectTransform, 0, 0, width - 148, 20);
    }
    void LayoutTraits()
    {
        float available = personalityCard.rectTransform.rect.width / LayoutUnit - 16, x = 0, y = 30;
        for (int i = 0; i < traitChips.Length; i++)
        {
            bool shown = i < traits.Length; traitChips[i].gameObject.SetActive(shown);
            if (!shown) continue;
            traitLabels[i].text = traits[i]; FishDetailsTypography.SupportBold(traitLabels[i], 20 * LayoutUnit);
            var theme = FinpalsUITheme.Current;
            Color accent = traits[i] == "BOLD" ? theme.Gold : traits[i] == "SOCIAL" || traits[i] == "INDEPENDENT" ? theme.Turquoise : theme.Lilac;
            traitLabels[i].color = accent; traitChips[i].color = Color.clear;
            float width = Mathf.Min(available, traitLabels[i].preferredWidth / LayoutUnit + 8);
            if (x > 0 && x + width > available) { x = 0; y += 22; }
            Place(traitChips[i].rectTransform, 8 + x, y, width, 20);
            Place(traitLabels[i].rectTransform, 0, 0, width, 20);
            x += width + 6;
        }
        traitBottom = y + 20;
    }
    public void PlacePreview(RectTransform safeArea)
    {
        if (fishIcon == null) return;
        var rect = safeArea.rect;
        var center = safeArea.TransformPoint(new Vector3(rect.xMin + rect.width * .25f, rect.center.y, 0));
        var rt = fishIcon.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(210, 190) * LayoutUnit;
        rt.position = center;
    }
    void PlaceButton(Button button, float x, float y, float w, float h)
    {
        var rt = (RectTransform)button.transform; Place(rt, x, y, w, h);
        rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition += new Vector2(w / 2, -h / 2) * LayoutUnit;
    }
    public void OpenStat(FishDetailStat stat)
    {
        if (Target == null || !IsOpen) return;
        CancelRename(); CloseMemories(); SelectedStat = stat;
        tooltip.Open(FishDetailsPresentation.Label(stat), FishDetailsPresentation.Explanation(stat),
            (RectTransform)rows[(int)stat].transform, (int)stat >= 3);
        tooltip.SetAccent(SeaGlassCharacter.StatAccent(stat, FinpalsUITheme.Current));
        lastInfoTenth = -1; RefreshInfo();
    }
    void RefreshInfo()
    {
        int tenth = FishDetailsPresentation.Tenth(FishDetailsPresentation.Value(Target, SelectedStat));
        if (tenth == lastInfoTenth && Target.fishName == lastInfoName) return;
        lastInfoTenth = tenth; lastInfoName = Target.fishName;
        tooltip.Present(FishDetailsPresentation.Number(FishDetailsPresentation.Value(Target, SelectedStat)),
            FishDetailsPresentation.PersonalDescription(Target, SelectedStat));
    }
    public void CloseInfo() { if (tooltip != null) tooltip.Close(); }
    public string DisplayedValue(FishDetailStat stat) => rows[(int)stat].ValueLabel.text;
    public void OpenMemories()
    {
        if (Target == null || !IsOpen) return;
        CancelRename(); CloseInfo(); RefreshMemoryCopy(); memoriesDialog.Open();
    }
    public void CloseMemories() { if (memoriesDialog != null) memoriesDialog.Close(); }
    void RefreshMemoryCopy()
    {
        int count = MemoryCount;
        memoriesDialog.Summary.text = DisplayName(Target.fishName ?? "This fish") + " has " + count
            + (count == 1 ? " memory." : " memories.");
    }
    void BuildNameInput(Transform parent)
    {
        var image = SeaGlassUI.Fill("NameInput", parent, 106, 7, 230, 26, FinpalsUITheme.Current.BackgroundInset, 3, true);
        var text = FishDetailsTypography.Label("Text", image.transform, 4, 5, 222, 16, "", FinpalsUITheme.Current.TextPrimary, PixelUI.FONT_BIG); text.richText = false;
        FishDetailsTypography.Apply(text, FinpalsTypography.Role.FishName); text.fontSize = 18;
        nameInput = image.gameObject.AddComponent<TMP_InputField>(); nameInput.textViewport = image.rectTransform; nameInput.textComponent = text;
        nameInput.characterLimit = 12; nameInput.caretColor = FinpalsUITheme.Current.Mint;
        nameInput.selectionColor = FinpalsUITheme.Alpha(FinpalsUITheme.Current.Turquoise, .4f);
        nameInput.onEndEdit.AddListener(EndRename); image.gameObject.SetActive(false);
    }
    public void BeginRename()
    {
        if (Target == null) return;
        CloseInfo(); CloseMemories(); editingName = true; nameText.gameObject.SetActive(false);
        nameInput.gameObject.SetActive(true); nameInput.text = Target.fishName; nameInput.ActivateInputField();
    }
    void EndRename(string value)
    {
        if (!editingName) return;
        editingName = false;
        string name = (value ?? "").Trim();
        if (Target != null && name.Length > 0)
        {
            bool changed = Target.fishName != name; Target.fishName = name;
            if (changed) FishGameplayEvents.Emit(FishGameplayEventType.FishRenamed, Target, metadata: name);
        }
        nameInput.gameObject.SetActive(false); nameText.gameObject.SetActive(true); RefreshNow();
    }
    void CancelRename()
    {
        editingName = false;
        if (nameInput != null) nameInput.gameObject.SetActive(false);
        if (nameText != null) nameText.gameObject.SetActive(true);
    }
    void Update()
    {
        if (!IsOpen) return;
        if (Target == null) { Close(); return; }
        if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + .1f; RefreshNow(); }
    }
    void LateUpdate() { if (IsOpen && list != null && lastSize != ((RectTransform)transform).rect.size) Layout(); }
    public void RefreshNow(bool snap = false)
    {
        if (Target == null || list == null) return;
        string speciesName = species != null ? species.displayName : "Goldfish";
        bool identityChanged = lastName != Target.fishName || lastSpecies != speciesName || lastStage != Target.stage;
        if (identityChanged)
        {
            lastName = Target.fishName; lastSpecies = speciesName; lastStage = Target.stage;
            nameText.text = DisplayName(lastName);
            FitName();
            identityText.text = speciesName + " • " + Target.StageName;
        }
        int key = FishDetailsPresentation.PersonalityKey(Target);
        if (key != lastPersonality)
        {
            lastPersonality = key; traits = FishDetailsPresentation.Personality(Target).Split(new[] { " • " }, System.StringSplitOptions.None);
            Layout();
        }
        var mood = FishDetailsPresentation.Current(Target, controller);
        if (mood != lastMood)
        {
            lastMood = mood; moodText.text = FishDetailsPresentation.CurrentLabel(mood);
            var theme = FinpalsUITheme.Current;
            Color accent = mood == FishCurrentState.Calm ? theme.Positive : mood == FishCurrentState.Stressed ? theme.Negative : mood == FishCurrentState.Tired ? theme.Lilac : theme.WarmAccent;
            moodText.color = theme.TextPrimary;
            string value = FishDetailsPresentation.CurrentLabel(mood).Substring("CURRENTLY: ".Length);
            moodText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(accent) + ">" + DisplayName(value.ToLowerInvariant()) + "</color>";
            LayoutMood();
        }
        int bond = FishDetailsPresentation.Score(Target.trust);
        if (bond != lastBond)
        {
            lastBond = bond; bondText.text = FishDetailsPresentation.Bond(Target.trust);
            var theme = FinpalsUITheme.Current;
            PixelUI.SetBoxColors(bondCard, Color.Lerp(theme.BackgroundPanel, theme.BondAccent, .06f + bond * .006f),
                Color.Lerp(theme.BorderMuted, theme.BondAccent, .35f + bond * .05f));
        }
        for (int i = 0; i < rows.Length; i++) rows[i].Present(FishDetailsPresentation.Value(Target, (FishDetailStat)i), snap);
        if (HasInfoOpen) RefreshInfo();
        int count = MemoryCount;
        if (count != lastCount || identityChanged)
        {
            lastCount = count; memoryLabel.text = "MEMORIES (" + count + ")";
            if (HasMemoriesOpen) RefreshMemoryCopy();
        }
    }
}

