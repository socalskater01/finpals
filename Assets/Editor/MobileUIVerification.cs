using UnityEditor;
using UnityEngine;

// Read-only presentation/configuration checks; never enters Play or touches a save.
public static class MobileUIVerification
{
    [MenuItem("FINPALS/Verify Mobile UI Settings")]
    public static void Verify()
    {
        string issue = Inspect();
        if (issue.Length == 0) Debug.Log("Mobile UI border hierarchy and landscape settings verified.");
        else Debug.LogError(issue);
    }

    public static string Inspect()
    {
        var t = FinpalsUITheme.Current;
        var issues = new System.Collections.Generic.List<string>();
        if (!(t.MainWindowBorderThickness >= t.CardBorderThickness &&
              t.DialogBorderThickness >= t.CardBorderThickness &&
              t.CardBorderThickness >= t.InnerPanelBorderThickness &&
              t.InnerPanelBorderThickness > 0 && t.StatBarBorderThickness > 0 &&
              t.StatBarBorderThickness < 5 && t.ButtonBorderThickness > 0 && t.TabBorderThickness > 0))
            issues.Add("Invalid shared border hierarchy or stat-bar inset.");
        if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation ||
            PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown ||
            !PlayerSettings.allowedAutorotateToLandscapeLeft || !PlayerSettings.allowedAutorotateToLandscapeRight)
            issues.Add("Mobile orientation must allow only both landscape directions.");
        if (!PlayerSettings.iOS.hideHomeButton) issues.Add("iOS Home Indicator auto-hide is disabled.");
        return string.Join("\n", issues);
    }
}
