using UnityEngine;
using UnityEngine.UI;

// Compact aquarium peek. The full Details page owns needs, traits, bond and renaming.
public class CardUI : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    public FishState Target => target;
    public bool IsEditingName => false;
    public System.Action OnMore;
    FishState target;
    FishController controller;
    RectTransform panel;
    Image fishIcon;
    Text nameText, identityText, moodText;
    string lastName, lastSpecies;
    int lastStage = -1;
    FishCurrentState lastMood = (FishCurrentState)(-1);
    float nextRefresh;

    public void Show(FishState fish)
    {
        if (fish == null) return;
        if (panel == null) Build();
        if (target != fish) DailyTasks.Report("card");
        target = fish; controller = fish.GetComponent<FishController>();
        fishIcon.sprite = PixelUI.FishIcon(fish);
        TankMenuStyle.FitIcon(fishIcon, fishIcon.sprite, 6, 6, 46, 32);
        nameText.color = FinpalsUITheme.Current.TextPrimary;
        lastName = lastSpecies = null; lastStage = -1; lastMood = (FishCurrentState)(-1);
        panel.gameObject.SetActive(true); IsOpen = true; Refresh();
        DailyTasks.CheckFish(fish);
    }
    public void Hide()
    {
        IsOpen = false; target = null;
        if (panel != null) panel.gameObject.SetActive(false);
    }
    public bool ContainsScreenPoint(Vector2 point) => panel != null && panel.gameObject.activeInHierarchy
        && RectTransformUtility.RectangleContainsScreenPoint(panel, point, null);
    void Build()
    {
        panel = PixelUI.Box("FishCard", transform, 0, 0, 160, 102, PixelUI.BG, PixelUI.LINE).rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0,.5f);
        panel.anchoredPosition = new Vector2(6,0);
        fishIcon = PixelUI.Icon("Fish", panel, 6, 6, null, Color.white);
        nameText = PixelUI.Label("Name", panel, 60, 15, 94, 9, "", TankMenuStyle.Text);
        nameText.supportRichText = false;
        identityText = PixelUI.Label("Identity", panel, 8, 44, 144, 8, "", TankMenuStyle.Muted);
        identityText.font = UIArt.TinyFont();
        moodText = PixelUI.Label("CurrentState", panel, 8, 60, 144, 9, "", TankMenuStyle.Text);
        TankMenuStyle.Button("Details", panel, 6, 78, 148, 20, "DETAILS", () => OnMore?.Invoke());
    }
    void Update()
    {
        if (!IsOpen) return;
        if (target == null) { Hide(); return; }
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .1f; Refresh();
    }
    void Refresh()
    {
        if (lastName != target.fishName) { lastName = target.fishName; nameText.text = (lastName ?? "").ToUpperInvariant(); }
        // This small card refreshes at 10 Hz, rather than recreating text/geometry every frame.
        string species = FishSpecies.DisplayName(target);
        if (species != lastSpecies || target.stage != lastStage)
        {
            lastSpecies = species; lastStage = target.stage;
            identityText.text = (species + " • " + target.StageName).ToUpperInvariant();
        }
        var mood = FishDetailsPresentation.Current(target, controller);
        if (mood != lastMood) { lastMood = mood; moodText.text = FishDetailsPresentation.CurrentLabel(mood); }
    }
}
