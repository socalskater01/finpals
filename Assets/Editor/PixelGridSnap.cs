using UnityEngine;

// Pixel grid snap (style B uses the 2x grid: k = PPU/64): every k x k block of a frame-sized texture becomes one
// solid art pixel. Blocks are counted from the TOP-LEFT of the frame, the same as pixelize.py, so
// generated layers (gene tones, patterns, eyes, sparkles) line up with the pixelized source art.
public static class PixelGridSnap
{
    public static void Snap(Texture2D t, int k)
    {
        if (t == null || k <= 1) return;
        int w = t.width, h = t.height;
        var src = t.GetPixels32();
        var dst = new Color32[src.Length];
        for (int by = 0; by < h; by += k)          // by counts rows from the top
        for (int bx = 0; bx < w; bx += k)
        {
            int n = 0, total = 0, pick = -1, centre = -1;
            for (int dy = 0; dy < k && by + dy < h; dy++)
            for (int dx = 0; dx < k && bx + dx < w; dx++)
            {
                int j = (h - 1 - (by + dy)) * w + bx + dx;
                total++;
                if (src[j].a >= 128)
                {
                    n++;
                    if (pick < 0) pick = j;
                    if (dx == k / 2 - 1 + (k > 2 ? 0 : 0) && dy == k / 2 - 1) centre = j;
                }
            }
            if (n * 2 < total) continue;            // mostly empty: transparent block
            var c = src[centre >= 0 ? centre : pick];
            for (int dy = 0; dy < k && by + dy < h; dy++)
            for (int dx = 0; dx < k && bx + dx < w; dx++)
                dst[(h - 1 - (by + dy)) * w + bx + dx] = c;
        }
        t.SetPixels32(dst);
        t.Apply();
    }
}
