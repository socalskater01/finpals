using UnityEngine;

// Presentation tokens only. One Resources asset supplies every player-facing menu.
[CreateAssetMenu(menuName = "Finpals/UI Theme", fileName = "FinpalsUITheme")]
public sealed class FinpalsUITheme : ScriptableObject
{
    public Color BackgroundDeep = Hex(0x022F32), BackgroundPanel = Hex(0x04484B);
    public Color BackgroundCard = Hex(0x0B6966), BackgroundRaised = Hex(0x117873), BackgroundSelected = Hex(0x109989);
    public Color BorderMuted = Hex(0x4AAE9E), BorderBright = Hex(0x8BE6C8);
    public Color Seafoam = Hex(0x8BE6C8), Mint = Hex(0x93F1D3), Turquoise = Hex(0x35C9C2), Aqua = Hex(0x9AECE6);
    public Color TextPrimary = Hex(0xF6F1D5), TextSecondary = Hex(0xC8E8DC), TextMuted = Hex(0xB7E1D2);
    public Color WarmAccent = Hex(0xFF996D), Gold = Hex(0xF4D98C), Lilac = Hex(0xC9BDE8);
    public Color Warning = Hex(0xF7B36A), Positive = Hex(0x69DFA0), Negative = Hex(0xEF7180);
    public Color ButtonPrimary = Hex(0xF5C65B), ButtonSecondary = Hex(0x04484B), ButtonDisabled = Hex(0x326966);
    public Color NeedBarBackground = Hex(0x022F32), PersonalityBarBackground = Hex(0x022F32), BondAccent = Hex(0xFFA6A2);
    public Color BackgroundPanelLight = Hex(0x075B5A);
    public Color BackgroundInset = Hex(0x03474B);
    public Color GoldHighlight = Hex(0xFFE59A);
    public Color GoldLower = Hex(0xE9A842);
    public Color GoldShadow = Hex(0x9B632A);
    public Color GoldPressed = Hex(0xDFA040);
    public Color GoldText = Hex(0x073F40);
    public Color Scrim = new Color32(3, 35, 38, 125), Shadow = new Color32(2, 29, 32, 110);
    public Color PressTint = new Color(.82f, .93f, .90f), HoverTint = new Color(1.08f, 1.08f, 1.04f);
    public Color DisabledTint = new Color(.58f, .70f, .66f, .85f);
    [Header("Sizes in canvas units (normally 3-4 screen pixels each)")]
    public float WindowRadius = 6, CardRadius = 4, ButtonRadius = 4, TooltipRadius = 3;
    public float BorderThickness = .65f, StandardPadding = 10;
    // Reference-canvas units, scaled with the menu (never raw Retina pixels).
    public enum BorderRole { MainWindow, Dialog, Card, Button, Tab, InnerPanel }
    public float MainWindowBorderThickness = 4, DialogBorderThickness = 4;
    public float CardBorderThickness = 3, ButtonBorderThickness = 3, TabBorderThickness = 3;
    public float InnerPanelBorderThickness = 2, StatBarBorderThickness = 2;
    public float BorderWidth(BorderRole role)
    {
        switch (role)
        {
            case BorderRole.MainWindow: return MainWindowBorderThickness;
            case BorderRole.Dialog: return DialogBorderThickness;
            case BorderRole.Button: return ButtonBorderThickness;
            case BorderRole.Tab: return TabBorderThickness;
            case BorderRole.InnerPanel: return InnerPanelBorderThickness;
            default: return CardBorderThickness;
        }
    }
    public float SpaceSmall = 4, SpaceMedium = 8, SpaceLarge = 12, CardSpacing = 8;
    public float ButtonHeight = 24, ButtonHeightLarge = 28, MinimumTouchHeight = 16;

    public Color FishNameAccent = Hex(0xFF9DE0), CuriosityAccent = Hex(0xB570FA);
    static FinpalsUITheme cached, fallback, classicRounded;
    // Opt-in during the Fish Details visual review; Current remains the other menus' theme.
    public static FinpalsUITheme ClassicRounded
    {
        get
        {
            if (classicRounded == null) classicRounded = Resources.Load<FinpalsUITheme>("ClassicRoundedTheme");
            return classicRounded != null ? classicRounded : Current;
        }
    }
    public static FinpalsUITheme Current
    {
        get
        {
            if (cached == null) cached = Resources.Load<FinpalsUITheme>("DeepAquariumTheme");
            if (cached != null) return cached;
            if (fallback == null) { fallback = CreateInstance<FinpalsUITheme>(); fallback.hideFlags = HideFlags.HideAndDontSave; }
            return fallback;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        cached = null;
        classicRounded = null;
        if (fallback != null) DestroyImmediate(fallback);
        fallback = null;
    }
    static Color Hex(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    public static Color Alpha(Color color, float alpha) { color.a = alpha; return color; }
}
