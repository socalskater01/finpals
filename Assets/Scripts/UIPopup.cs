using UnityEngine;

// A little "+N" reward popup on the pixel canvas: floats up a few pixels, holds, fades out.
[RequireComponent(typeof(CanvasGroup))]
public class UIPopup : MonoBehaviour
{
    public float life = 1.3f;
    public float rise = 12f;     // game pixels

    RectTransform rt;
    CanvasGroup cg;
    Vector2 start;
    float t;

    void Start()
    {
        rt = (RectTransform)transform;
        cg = GetComponent<CanvasGroup>();
        cg.blocksRaycasts = false; cg.interactable = false;
        start = rt.anchoredPosition;
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float u = t / life;
        if (u >= 1f) { Destroy(gameObject); return; }
        float lift = Mathf.Round(rise * (1f - (1f - Mathf.Min(1f, u * 2.2f)) * (1f - Mathf.Min(1f, u * 2.2f))));  // ease out, whole pixels
        rt.anchoredPosition = start + new Vector2(0f, lift);
        cg.alpha = u < 0.6f ? 1f : 1f - (u - 0.6f) / 0.4f;
    }
}
