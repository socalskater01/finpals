using UnityEngine;
using UnityEngine.UI;

// One low-opacity quad per menu host, behind its opaque content. No card animations.
public sealed class MenuAquariumLight : MonoBehaviour
{
    static Texture2D sharedTexture;
    RawImage lightImage;
    float phase;
    bool motionEnabled = true;
    public bool MotionEnabled
    {
        get => motionEnabled;
        set { motionEnabled = value; if (lightImage != null) lightImage.enabled = value; }
    }
    public static MenuAquariumLight Create(Transform parent)
    {
        var rect = TankMenuStyle.Stretch("AquariumLight", parent);
        // Isolate the moving four-vertex mesh from the menu's text/layout canvas.
        rect.gameObject.AddComponent<Canvas>();
        var effect = rect.gameObject.AddComponent<MenuAquariumLight>();
        effect.lightImage = rect.gameObject.AddComponent<RawImage>();
        effect.lightImage.raycastTarget = false;
        effect.lightImage.texture = Texture();
        effect.lightImage.color = FinpalsUITheme.Alpha(FinpalsUITheme.Current.Aqua, .06f);
        effect.lightImage.uvRect = new Rect(0, 0, 1.8f, 1);
        return effect;
    }
    void Update()
    {
        if (!motionEnabled) return;
        Advance(Time.unscaledDeltaTime);
    }
    void Advance(float seconds)
    {
        phase = Mathf.Repeat(phase + seconds / 18f, 1);
        lightImage.uvRect = new Rect(phase, phase, 1.8f, 1);
    }
    static Texture2D Texture()
    {
        if (sharedTexture != null) return sharedTexture;
        const int size = 128, cells = 4;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2((float)x / size * cells, (float)y / size * cells);
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
            float first = 99, second = 99;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
            {
                int sx = cx + i, sy = cy + j;
                int hash = ((sx + cells) % cells) * 173 + ((sy + cells) % cells) * 307 + 29;
                var center = new Vector2(sx + .2f + (hash * 37 % 97) / 160f, sy + .2f + (hash * 53 % 89) / 148f);
                float d = (p - center).sqrMagnitude;
                if (d < first) { second = first; first = d; } else if (d < second) second = d;
            }
            float edge = 1 - Mathf.SmoothStep(0, .25f, Mathf.Sqrt(second) - Mathf.Sqrt(first));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(edge * 190));
        }
        sharedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        sharedTexture.name = "Shared Menu Water Light"; sharedTexture.hideFlags = HideFlags.HideAndDontSave;
        sharedTexture.wrapMode = TextureWrapMode.Repeat; sharedTexture.filterMode = FilterMode.Bilinear;
        sharedTexture.SetPixels32(pixels); sharedTexture.Apply(false, true);
        return sharedTexture;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTexture()
    {
        if (sharedTexture != null) DestroyImmediate(sharedTexture);
        sharedTexture = null;
    }
}
