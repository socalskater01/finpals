using UnityEngine;
using UnityEngine.UI;

// Reusable illustrated wordmark. Subtitle remains live styled text in MainMenuView.
public class LogoUI : MonoBehaviour
{
    public int Height { get; private set; }
    public int Width { get; private set; }
    public static LogoUI Create(Transform parent, float y, float presentationScale = 1f, bool calm = false)
    {
        var go = new GameObject("Logo", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var logo = go.AddComponent<LogoUI>();
        logo.Width = Mathf.RoundToInt(240 * presentationScale);
        logo.Height = Mathf.RoundToInt(56 * presentationScale);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
        rect.anchoredPosition = new Vector2(0, -y);
        rect.sizeDelta = new Vector2(logo.Width, logo.Height);
        var image = go.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("UI/Brand/FinpalsLogo");
        image.preserveAspect = true;
        image.raycastTarget = false;
        return logo;
    }
}
