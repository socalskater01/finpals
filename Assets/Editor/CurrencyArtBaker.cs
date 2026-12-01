using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Import preparation for the generated currency masters. Assets retain their original
// native dimensions and .meta files, so every existing UI and prefab reference stays valid.
public static class CurrencyArtBaker
{
    static readonly Color32[] ShellPalette = {
        new Color32(107,48,37,255), new Color32(164,67,51,255), new Color32(210,93,70,255),
        new Color32(246,131,100,255), new Color32(252,171,130,255), new Color32(255,210,169,255),
        new Color32(255,239,210,255)
    };
    static readonly Color32[] PearlPalette = {
        new Color32(113,94,157,255), new Color32(153,136,190,255), new Color32(194,181,231,255),
        new Color32(212,214,252,255), new Color32(167,233,237,255), new Color32(219,249,247,255),
        new Color32(244,230,239,255), new Color32(255,250,237,255), new Color32(255,255,255,255)
    };

    [MenuItem("Tools/Tiny Tides/Rebuild Currency Art")]
    public static void Bake()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake in Edit mode.");
        var shell = Load("shell-master.png"); var pearl = Load("pearl-master.png");
        try
        {
            Write("UI/shell.png", Small(shell, 11, 10, false));
            Write("UI/pearl.png", Small(pearl, 9, 8, true));
            Write("Gift/shell.png", Small(shell, 7, 5, false));
            Write("Gift/pearl.png", Small(pearl, 5, 5, true));
            // Keep the existing four-frame spin, canvas size and timing. Shell payouts now
            // depict the same collectible instead of a generic gold coin.
            var front = Small(shell, 7, 7, false);
            Write("Gift/coin_0.png", front);
            Write("Gift/coin_1.png", Spin(front, 5, false));
            Write("Gift/coin_2.png", Spin(front, 2, false));
            Write("Gift/coin_3.png", Spin(front, 5, true));
        }
        finally { Object.DestroyImmediate(shell); Object.DestroyImmediate(pearl); }
        AssetDatabase.Refresh();
        Debug.Log("Currency art baked: 8 native-size sprites; existing GUIDs, pivots and import settings preserved.");
    }

    static Texture2D Load(string name)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!texture.LoadImage(File.ReadAllBytes("ArtSource/Currency/" + name)))
            throw new InvalidOperationException("Cannot read currency master: " + name);
        return texture;
    }

    static Color32[,] Small(Texture2D source, int width, int height, bool pearl)
    {
        var pixels = source.GetPixels32(); int sw = source.width, sh = source.height;
        // Ignore isolated alpha specks outside the generated silhouette when finding bounds.
        int minX = sw, minY = sh, maxX = 0, maxY = 0;
        for (int x = 0; x < sw; x++)
        {
            int count = 0; for (int y = 0; y < sh; y++) if (pixels[y * sw + x].a > 128) count++;
            if (count > sh / 12) { minX = Math.Min(minX, x); maxX = x; }
        }
        for (int y = 0; y < sh; y++)
        {
            int count = 0; for (int x = 0; x < sw; x++) if (pixels[y * sw + x].a > 128) count++;
            if (count > sw / 12) { minY = Math.Min(minY, y); maxY = y; }
        }
        if (minX >= maxX || minY >= maxY) throw new InvalidOperationException("Empty currency master.");
        var result = new Color32[width, height];
        // A narrow border retains the pearl's generated aura without enlarging any icon slot.
        float margin = pearl ? .35f : .1f;
        float dx = (maxX - minX + 1f) / (width - margin * 2), dy = (maxY - minY + 1f) / (height - margin * 2);
        var palette = pearl ? PearlPalette : ShellPalette;
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
        {
            int x0 = Mathf.FloorToInt(minX + (x - margin) * dx), x1 = Mathf.CeilToInt(minX + (x + 1 - margin) * dx);
            int y0 = Mathf.FloorToInt(minY + (y - margin) * dy), y1 = Mathf.CeilToInt(minY + (y + 1 - margin) * dy);
            double r = 0, g = 0, b = 0, a = 0;
            for (int sy = Math.Max(0, y0); sy < Math.Min(sh, y1); sy++)
                for (int sx = Math.Max(0, x0); sx < Math.Min(sw, x1); sx++)
                {
                    var c = pixels[sy * sw + sx]; double alpha = c.a / 255.0;
                    r += c.r * alpha; g += c.g * alpha; b += c.b * alpha; a += alpha;
                }
            double coverage = a / ((x1 - x0) * (y1 - y0));
            if (coverage < (pearl ? .12 : .42)) continue;
            var sampled = new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), 255);
            // Point-sample opaque shell ribs so the ivory and coral bands do not blend
            // into one muddy midtone at the 11-pixel UI size. Coverage still defines edges.
            if (!pearl)
            {
                int cx = Mathf.Clamp((x0 + x1) / 2, 0, sw - 1), cy = Mathf.Clamp((y0 + y1) / 2, 0, sh - 1);
                var center = pixels[cy * sw + cx];
                if (center.a >= 192) sampled = center;
            }
            var best = palette[0]; float distance = float.MaxValue;
            foreach (var c in palette)
            {
                float d = (c.r - sampled.r) * (c.r - sampled.r) + (c.g - sampled.g) * (c.g - sampled.g) + (c.b - sampled.b) * (c.b - sampled.b);
                if (d < distance) { distance = d; best = c; }
            }
            if (pearl && coverage < .72) { best = new Color32(187,206,249, (byte)(coverage < .4 ? 36 : 76)); }
            result[x, y] = best;
        }
        return result;
    }

    static Color32[,] Spin(Color32[,] front, int width, bool reverse)
    {
        var result = new Color32[7, 7]; int offset = (7 - width) / 2;
        for (int y = 0; y < 7; y++) for (int x = 0; x < width; x++)
        {
            int sx = Mathf.Clamp(Mathf.FloorToInt((x + .5f) * 7f / width), 0, 6);
            var c = front[reverse ? 6 - sx : sx, y];
            result[offset + x, y] = c;
        }
        return result;
    }

    static void Write(string relative, Color32[,] pixels)
    {
        int w = pixels.GetLength(0), h = pixels.GetLength(1);
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        try
        {
            var flat = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) flat[y * w + x] = pixels[x, y];
            texture.SetPixels32(flat); texture.Apply(); var png = texture.EncodeToPNG();
            string source = "ArtSource/Currency/Exports/" + relative;
            Directory.CreateDirectory(Path.GetDirectoryName(source)); File.WriteAllBytes(source, png);
            string target = relative.StartsWith("UI/") ? "Assets/Resources/" + relative : "Assets/Art/" + relative;
            File.WriteAllBytes(target, png);
        }
        finally { Object.DestroyImmediate(texture); }
    }
}
