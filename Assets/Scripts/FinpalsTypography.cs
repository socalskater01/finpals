using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shared roles preserve existing Text/InputField contracts and support TextMeshPro.
public static class FinpalsTypography
{
    public enum Role { DisplayXL, DisplayLarge, DisplayMedium, ButtonText, BodySmall, BodyMedium, MutedSmall, FishName, PrimaryButton, CompactButton }
    static Font display, body;
    static TMP_FontAsset displayTMP, bodyTMP;
    public static Font Display => display != null ? display : (display = Resources.Load<Font>("Fonts/Bungee-Regular"));
    public static Font Body => body != null ? body : (body = Resources.Load<Font>("Fonts/Nunito-SemiBold"));
    public static bool IsDisplay(Role role) => role <= Role.ButtonText || role == Role.PrimaryButton || role == Role.CompactButton;
    static readonly Dictionary<Role, FinpalsTextPreset> presets = new Dictionary<Role, FinpalsTextPreset>();
    public static string PresetName(Role role)
    {
        switch (role)
        {
            case Role.DisplayXL: return "FINPALS_Display_XL";
            case Role.DisplayLarge: return "FINPALS_Display_Large";
            case Role.DisplayMedium: return "FINPALS_Display_Medium";
            case Role.ButtonText: return "FINPALS_Button";
            case Role.PrimaryButton: return "FINPALS_Button_Primary";
            case Role.CompactButton: return "FINPALS_Button_Compact";
            case Role.FishName: return "FINPALS_FishName";
            case Role.MutedSmall: return "FINPALS_Muted";
            default: return "FINPALS_Body";
        }
    }
    public static FinpalsTextPreset Preset(Role role)
    {
        if (!presets.TryGetValue(role, out var preset) || preset == null)
            presets[role] = preset = Resources.Load<FinpalsTextPreset>("Fonts/Presets/" + PresetName(role));
        return preset;
    }
    public static int Size(Role role)
    {
        var preset = Preset(role);
        if (preset != null) return role == Role.BodyMedium ? preset.size + 1 : preset.size;
        switch (role)
        {
            case Role.FishName: return 22;
            case Role.DisplayXL: return 30;
            case Role.DisplayLarge: return 20;
            case Role.DisplayMedium: return 10;
            case Role.PrimaryButton: return 13;
            case Role.CompactButton: return 8;
            case Role.ButtonText: return 10;
            case Role.BodyMedium: return 11;
            default: return 10;
        }
    }
    public static Role LabelRole(string name, int size)
    {
        if (size >= 30) return Role.DisplayXL;
        if (size >= 20) return Role.DisplayLarge;
        switch (name.ToLowerInvariant())
        {
            case "label": return Role.ButtonText;
            case "heading": case "title": case "name": case "subtitle": case "fishname": return Role.DisplayMedium;
            case "description": case "explanation": case "personal": case "bonddescription": case "text": return Role.BodySmall;
            default: return Role.MutedSmall;
        }
    }
    public static void Apply(Text text, Role role, int size = 0)
    {
        var preset = Preset(role);
        text.font = preset != null ? preset.legacyFont : IsDisplay(role) ? Display : Body;
        text.fontSize = size > 0 ? size : Size(role);
        text.fontStyle = (preset != null ? preset.bold : role == Role.FishName) ? FontStyle.Bold : FontStyle.Normal;
        text.lineSpacing = 1;
    }
    public static void Apply(TMP_Text text, Role role)
    {
        if (displayTMP == null) displayTMP = Resources.Load<TMP_FontAsset>("Fonts/FinpalsChunky SDF");
        if (bodyTMP == null) bodyTMP = Resources.Load<TMP_FontAsset>("Fonts/FinpalsBody SDF");
        var preset = Preset(role);
        text.font = preset != null ? preset.tmpFont : IsDisplay(role) ? displayTMP : bodyTMP;
        text.fontSize = Size(role);
        text.fontStyle = (preset != null ? preset.bold : role == Role.FishName) ? FontStyles.Bold : FontStyles.Normal;
        text.raycastTarget = false;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { display = body = null; displayTMP = bodyTMP = null; presets.Clear(); }
}
