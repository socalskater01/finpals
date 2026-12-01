using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One quiet visual treatment for undiscovered content; never reveals hidden art or recipes.
public static class DiscoveryPlaceholder
{
    public static void Create(Transform parent,float x,float y,float width,float height)
    {
        var theme=FinpalsUITheme.Current;
        var box=PixelUI.Box("Undiscovered",parent,x,y,width,height,theme.BackgroundRaised,theme.BorderMuted);
        foreach(var graphic in box.GetComponentsInChildren<Graphic>())graphic.raycastTarget=false;
        var rect=PixelUI.Rect("Unknown mark",box.transform,0,0,width,height);
        var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
        FinpalsTypography.Apply(label,FinpalsTypography.Role.DisplayMedium);
        label.fontSize=Mathf.Min(18,height*.62f);label.text="?";label.color=theme.TextMuted;
        label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;
    }
}
