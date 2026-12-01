using System.Linq;
using TMPro;
using UnityEngine;

// Read-only guide to the existing automatic courtship rules.
public sealed class FishBreedingUI : MonoBehaviour
{
    TMP_Text status, pairsText, spaceText;
    float next;
    public void Open(){gameObject.SetActive(true);if(status==null)Build();Refresh();}
    public void Close(){gameObject.SetActive(false);}
    void Build()
    {
        var theme=FinpalsUITheme.Current;
        var pairs=PixelUI.Box("Pairs",transform,0,0,218,56,TankMenuStyle.Row,PixelUI.LINE_DIM);
        var space=PixelUI.Box("Space",transform,226,0,218,56,TankMenuStyle.Row,PixelUI.LINE_DIM);
        FishDetailsTypography.Label("Heading",pairs.transform,10,7,198,12,"READY PAIRS",theme.TextSecondary,12);
        FishDetailsTypography.Label("Heading",space.transform,10,7,198,12,"TANK SPACE",theme.TextSecondary,12);
        pairsText=FishDetailsTypography.Label("PairStatus",pairs.transform,10,27,198,18,"",theme.TextPrimary,16);
        spaceText=FishDetailsTypography.Label("SpaceStatus",space.transform,10,27,198,18,"",theme.TextPrimary,16);
        var care=PixelUI.Box("Care",transform,0,64,444,66,TankMenuStyle.Row,PixelUI.LINE_DIM);
        status=FishDetailsTypography.Label("CareStatus",care.transform,10,8,424,52,"",theme.TextPrimary,12);
        status.textWrappingMode=TextWrappingModes.Normal;
        var note=FishDetailsTypography.Label("BreedingNote",transform,4,138,436,32,
            "Well-fed, trusting adults find their own partners.\nNew hatches appear in your tank and Collection.",theme.TextSecondary,12);
        note.textWrappingMode=TextWrappingModes.Normal;
    }

    void Update(){if(Time.unscaledTime>=next){next=Time.unscaledTime+1;Refresh();}}
    void Refresh()
    {
        if(status==null)return;
        var manager=Object.FindFirstObjectByType<BreedingManager>();
        var env=TankEnvironment.Instance;var upkeep=TankUpkeep.Instance;
        if(manager==null||env==null||upkeep==null){status.text="Breeding is available in your tank.";pairsText.text="—";spaceText.text="—";return;}
        int pairs=FishController.All.Where(f=>f!=null&&f.State.stage>=manager.adultStage&&f.State.trust>=manager.trustThreshold&&f.State.hunger<=manager.hungerMax)
            .GroupBy(f=>FishSpecies.IdOf(f)).Sum(g=>g.Count()/2);
        var bed=upkeep.TallestBed();
        pairsText.text=pairs+" same-species "+(pairs==1?"pair":"pairs");
        int count=FishController.All.Count;
        spaceText.text=manager.populationCap>0&&count>=manager.populationCap?"Full · "+count+" fish":count+" / "+manager.populationCap+" fish";
        status.text="Lights: "+(env.LightOn?"On":"Off")+" · Water: "+(upkeep.algae<=manager.algaeMax&&!upkeep.Overgrown?"Healthy":"Needs care")+"\n"+
            "Seagrass shelter: "+(bed!=null&&bed.height>=manager.bedHideHeight?"Ready":"Let your grass grow");
    }
}
