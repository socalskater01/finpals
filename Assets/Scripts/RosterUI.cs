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
            list = TankMenuScroll.Create(transform, 0, 0, TankMenuStyle.PageWidth, 148);
            PixelUI.Label("Hint", transform, 2, 154, 440, 9, "TAP A FISH TO INSPECT  /  SCROLL FOR MORE", TankMenuStyle.Muted);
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
    void Update()
    {
        if (!IsOpen) return;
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
            row.identity.text = FishSpecies.DisplayName(fish).ToUpperInvariant() + " • " + fish.StageName.ToUpperInvariant();
            row.status.text = "FULLNESS " + (fish.sawEat ? Mathf.RoundToInt(10 - fish.hunger) + "/10" : "?")
                + "\nENERGY " + (fish.sawRest ? Mathf.RoundToInt(fish.energy) + "/10" : "?");
            row.parent.text = fish.isParent ? "PARENT" : "";
            bool selected = fish == SelectedFish;
            PixelUI.SetBoxColors(row.box, selected ? TankMenuStyle.Selected : TankMenuStyle.Row,
                selected ? TankMenuStyle.Aqua : PixelUI.LINE_DIM);
        }
    }
}
