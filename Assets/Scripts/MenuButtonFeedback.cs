using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// No idle animation. Pointer feedback always resets when a panel closes or a drag exits.
[RequireComponent(typeof(Button))]
public sealed class MenuButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IPointerExitHandler, IDeselectHandler
{
    Button button;
    void Awake() { button = GetComponent<Button>(); }
    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && button.IsInteractable())
            transform.localScale = Vector3.one * 0.97f;
    }
    public void OnPointerUp(PointerEventData data) { ResetScale(); }
    public void OnPointerExit(PointerEventData data) { ResetScale(); }
    public void OnDeselect(BaseEventData data) { ResetScale(); }
    void OnDisable() { ResetScale(); }
    void ResetScale() { transform.localScale = Vector3.one; }
}
