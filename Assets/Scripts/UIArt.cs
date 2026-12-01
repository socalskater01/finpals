using UnityEngine;

// Tiny runtime UI art helpers (no imported assets needed): a 1x1 white sprite and
// chunky pixel triangle "arrows" used to frame menu titles, tank-scheme aqua.
public static class UIArt
{
    public static Color Aqua => FinpalsUITheme.Current.Turquoise;   // aqua-green accent

    public static Font UIFont() => FinpalsTypography.Display;
    public static Font TinyFont() => FinpalsTypography.Body;

    public static Sprite White()
    {
        var t = new Texture2D(1, 1); t.SetPixel(0, 0, Color.white); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    // A filled triangle. pointRight=true -> ► (apex right), false -> ◄ (apex left).
    public static Sprite Triangle(bool pointRight, int size = 16)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < size; y++)
        {
            float half = Mathf.Abs((y + 0.5f) / size - 0.5f) * 2f;   // 0 at centre .. 1 at edges
            for (int x = 0; x < size; x++)
            {
                float xn = (x + 0.5f) / size;
                bool inside = pointRight ? (xn <= 1f - half) : (xn >= half);
                t.SetPixel(x, y, inside ? Color.white : clear);
            }
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
