using UnityEngine;

// The little charge bar shown above a decoration while you hold it (fills over 3 seconds,
// then the decoration lifts and follows your finger). Pixel-exact, drawn in the world above
// the fish, in the menu's dark / light-blue style.
public class HoldMeter : MonoBehaviour
{
    const int W = 24, H = 5;                     // game pixels

    static HoldMeter inst;
    static Sprite pixel;
    SpriteRenderer fill;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; pixel = null; }

    // progress 0..1 at a world point (the bar is centred on it)
    public static void Show(Vector2 world, float progress)
    {
        if (inst == null) Build();
        inst.gameObject.SetActive(true);
        inst.transform.position = new Vector3(Mathf.Round(world.x * 32f) / 32f, Mathf.Round(world.y * 32f) / 32f, 0f);
        int w = Mathf.Clamp(Mathf.RoundToInt(progress * (W - 2)), 0, W - 2);
        inst.fill.transform.localScale = new Vector3(w, H - 2, 1f);
    }

    public static void Hide() { if (inst != null) inst.gameObject.SetActive(false); }

    static void Build()
    {
        if (pixel == null)
        {
            var t = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            t.SetPixel(0, 0, Color.white); t.Apply();
            pixel = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0f, 0f), 32f);
        }
        var go = new GameObject("HoldMeter");
        inst = go.AddComponent<HoldMeter>();
        Rect(go.transform, "line", -W / 2, -H / 2, W, H, new Color32(126, 200, 242, 255), 90);
        Rect(go.transform, "bg", -W / 2 + 1, -H / 2 + 1, W - 2, H - 2, new Color32(10, 24, 32, 255), 91);
        inst.fill = Rect(go.transform, "fill", -W / 2 + 1, -H / 2 + 1, 0, H - 2, new Color32(214, 236, 248, 255), 92);
    }

    static SpriteRenderer Rect(Transform p, string name, int x, int y, int w, int h, Color c, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(p, false);
        go.transform.localPosition = new Vector3(x / 32f, y / 32f, 0f);
        go.transform.localScale = new Vector3(w, h, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel; sr.color = c;
        sr.sortingLayerName = "Foreground"; sr.sortingOrder = order;
        return sr;
    }
}
