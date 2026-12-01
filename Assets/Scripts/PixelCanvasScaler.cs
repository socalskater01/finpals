using UnityEngine;
using UnityEngine.Rendering.Universal;

// Keeps a Screen Space Overlay canvas at exactly the Pixel Perfect Camera's integer upscale,
// so 1 UI unit = 1 game pixel: UI icons, 1px outlines and the pixel font line up with the
// tank art instead of being resampled.
[RequireComponent(typeof(Canvas))]
public class PixelCanvasScaler : MonoBehaviour
{
    Canvas canvas;
    PixelPerfectCamera ppc;

    void Awake() { canvas = GetComponent<Canvas>(); Apply(); }
    void Update() { Apply(); }

    void Apply()
    {
        if (ppc == null && Camera.main != null) ppc = Camera.main.GetComponent<PixelPerfectCamera>();
        int r = ppc != null ? ppc.pixelRatio : 0;
        if (r <= 0) r = Mathf.Max(1, Mathf.Min(Screen.width / 480, Screen.height / 270));
        if (!Mathf.Approximately(canvas.scaleFactor, r)) canvas.scaleFactor = r;
    }
}
