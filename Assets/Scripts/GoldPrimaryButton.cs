using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Presentation only: never changes interactability, callbacks, price checks or navigation.
public sealed class GoldPrimaryButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IPointerExitHandler, IDeselectHandler
{
    Button button;
    SeaGlassPanel panel;
    Text label;
    ColorBlock secondaryStates;
    Color fill, rim, text;
    bool primary, pressed, initialized;
    public bool IsPrimary => primary;
    static readonly Color RimTop = new Color32(230, 150, 52, 255), RimBottom = new Color32(184, 98, 30, 255);
    public static void Apply(Button button, bool primary, Color secondaryFill, Color secondaryRim, Color secondaryText)
    {
        var style = button.GetComponent<GoldPrimaryButton>();
        if (style == null) style = button.gameObject.AddComponent<GoldPrimaryButton>();
        style.Configure(button, primary, secondaryFill, secondaryRim, secondaryText);
    }
    void Configure(Button target, bool gold, Color body, Color border, Color ink)
    {
        if (button == null)
        {
            button = target; panel = GetComponent<SeaGlassPanel>();
            label = transform.Find("label").GetComponent<Text>(); secondaryStates = button.colors;
        }
        if (initialized && primary == gold && fill == body && rim == border && text == ink) return;
        initialized = true; primary = gold; fill = body; rim = border; text = ink;
        if (!gold) pressed = false;
        var colors = secondaryStates;
        if (gold) { colors.pressedColor = Color.white; colors.highlightedColor = new Color(1.04f, 1.04f, 1.02f); }
        button.colors = colors; Paint();
    }
    void Paint()
    {
        if (!initialized) return;
        var t = FinpalsUITheme.Current;
        panel.SetColors(primary ? (pressed ? t.GoldPressed : t.ButtonPrimary) : fill, primary ? t.GoldHighlight : rim);
        if (primary) panel.Background.SetGradient(pressed ? t.ButtonPrimary : t.GoldHighlight, pressed ? t.GoldPressed : t.GoldLower);
        if (primary) panel.Border.SetGradient(RimTop, RimBottom);      // warm amber rim: no washed-out grey/blue edge
        panel.SetButtonDepth(primary ? t.GoldShadow : t.Shadow, pressed);
        label.color = primary ? t.GoldText : text;
    }
    public void OnPointerDown(PointerEventData e)
    {
        if (!primary || !button.IsInteractable() || e.button != PointerEventData.InputButton.Left) return;
        pressed = true; Paint();
    }
    void Release() { if (!pressed) return; pressed = false; Paint(); }
    public void OnPointerUp(PointerEventData e) { Release(); }
    public void OnPointerExit(PointerEventData e) { Release(); }
    public void OnDeselect(BaseEventData e) { Release(); }
    void OnDisable() { Release(); }
}
