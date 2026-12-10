using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Selection is presentation state; fish data is only read here.
public class RosterUI : MonoBehaviour
{
    const float RowHeight = 42;
    public bool IsOpen { get; private set; }
    public FishState SelectedFish { get; private set; }
    public int RowCount => rows.Count;
    public System.Action<FishState> OnPickFish;
    TankMenuScroll list;
    readonly List<Row> rows = new List<Row>();
    class Row { public FishState fish; public Image box; public Text name, identity, status, parent; }

    public void Open(FishState focus = null)
    {
        if (list == null)
        {
            list = TankMenuScroll.Create(transform, 0, 0, TankMenuStyle.PageWidth, 146);
            BuildRating();
        }
        if (focus != null) SelectedFish = focus;
        gameObject.SetActive(true); IsOpen = true;
        Rebuild();
        if (SelectedFish != null) list.Reveal(rows.FindIndex(r => r.fish == SelectedFish), RowHeight);
    }
    public void Close() { IsOpen = false; gameObject.SetActive(false); }

    void Rebuild()
    {
        TankMenuStyle.ClearChildren(list.Content); rows.Clear();
        foreach (var fish in FishController.All)
        {
            if (fish == null || fish.State == null) continue;
            var state = fish.State;
            int index = rows.Count;
            var button = TankMenuStyle.Button("FishRow" + index, list.Content, 0, index * RowHeight,
                list.Width, RowHeight - 3, "", () => { SelectedFish = state; RefreshRows(); OnPickFish?.Invoke(state); }, hitPadding: 0);
            var row = new Row { fish = state, box = button.GetComponent<Image>() };
            var icon = PixelUI.Icon("Fish", button.transform, 0, 0, null, Color.white);
            TankMenuStyle.FitIcon(icon, PixelUI.FishIcon(state), 4, 3, 46, 32);
            var genes=state.GetComponent<FishGeneticsComponent>()?.Export();
            if(genes!=null&&genes.IsValid&&!FishVisualSelection.IsLegacyFounder(genes))
            {icon.enabled=false;FishCollectionUI.Preview(button.transform,genes,state.stage,4,3,46,32);}
            row.name = PixelUI.Label("Name", button.transform, 58, 4, 230, 16, "", FinpalsUITheme.Current.TextPrimary, PixelUI.FONT_BIG);
            FinpalsTypography.Apply(row.name, FinpalsTypography.Role.FishName, 20);
            row.name.supportRichText = false;
            row.identity = PixelUI.Label("Identity", button.transform, 58, 25, 245, 9, "", TankMenuStyle.Muted);
            row.status = PixelUI.Label("Status", button.transform, 308, 7, 122, 28, "", TankMenuStyle.Text);
            row.parent = PixelUI.Label("Parent", button.transform, 308, 29, 122, 7, "", TankMenuStyle.Muted);
            row.parent.font = UIArt.TinyFont();
            rows.Add(row);
        }
        list.SetHeight(rows.Count * RowHeight);
        if (rows.FindIndex(r => r.fish == SelectedFish) < 0) SelectedFish = null;
        RefreshRows();
    }
    // ---- tank rating strip -------------------------------------------------------------------
    readonly List<Image> stars = new List<Image>();
    Text ratingText, potText;
    float ratingT;

    void BuildRating()
    {
        var strip = PixelUI.Box("Rating", transform, 0, 151, TankMenuStyle.PageWidth, 26, TankMenuStyle.Row, PixelUI.LINE_DIM);
        PixelUI.Label("Label", strip.transform, 8, 9, 80, 9, "TANK RATING", TankMenuStyle.Muted);
        for (int i = 0; i < 5; i++) stars.Add(PixelUI.Icon("Star" + i, strip.transform, 84 + i * 11, 8, PixelUI.UISprite("star_off"), Color.white));
        ratingText = PixelUI.Label("Score", strip.transform, 142, 9, 40, 9, "", TankMenuStyle.Text);
        PixelUI.Icon("Shell", strip.transform, 190, 8, PixelUI.UISprite("shell"), Color.white);
        potText = PixelUI.Label("Pot", strip.transform, 204, 9, 150, 9, "", TankMenuStyle.Muted);
        TankMenuStyle.Button("RatingDetails", strip.transform, 370, 4, 68, PixelUI.BTN_SMALL_H, "DETAILS", TankRating.ShowDetails, hitPadding: 0);
    }

    void RefreshRating()
    {
        if (ratingText == null) return;

        int score = TankRating.Measure().Total;
        int n = TankRating.StarsFor(score);
        for (int i = 0; i < stars.Count; i++) stars[i].sprite = PixelUI.UISprite(i < n ? "star_on" : "star_off");
        ratingText.text = score.ToString();
        var pot = TidePot.Instance;
        potText.text = pot != null ? "TIDE POT +" + Mathf.RoundToInt(pot.RatePerHour) + " AN HOUR" : "";
    }

    void Update()
    {
        if (!IsOpen) return;
        ratingT -= Time.unscaledDeltaTime;
        if (ratingT <= 0f) { ratingT = 1f; RefreshRating(); }
        int count = 0;
        foreach (var fish in FishController.All)
        {
            if (fish == null || fish.State == null) continue;
            if (count >= rows.Count || rows[count].fish != fish.State) { Rebuild(); return; }
            count++;
        }
        if (count != rows.Count) Rebuild(); else RefreshRows();
    }
    void RefreshRows()
    {
        foreach (var row in rows)
        {
            var fish = row.fish;
            if (fish == null) continue;
            row.name.text = FishDetailsUI.DisplayName(fish.fishName);
            row.identity.text = FishSpecies.DisplayName(fish).ToUpperInvariant() + " • " + fish.StageName.ToUpperInvariant()
                + " • LV " + FishLevels.Level(fish);
            row.status.text = "FULLNESS " + (fish.sawEat ? Mathf.RoundToInt(10 - fish.hunger) + "/10" : "?")
                + "\nENERGY " + (fish.sawRest ? Mathf.RoundToInt(fish.energy) + "/10" : "?");
            row.parent.text = fish.isParent ? "PARENT" : "";
            bool selected = fish == SelectedFish;
            PixelUI.SetBoxColors(row.box, selected ? TankMenuStyle.Selected : TankMenuStyle.Row,
                selected ? TankMenuStyle.Aqua : PixelUI.LINE_DIM);
        }
    }
}
