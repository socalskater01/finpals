using UnityEngine;
using UnityEngine.UI;

// Rounded geometry, not a stretched texture. Works with UGUI masks and standard batching.
// Meshes rebuild only when Unity dirties this Graphic (size/color/radius changes).
public sealed class SeaGlassGraphic : Image
{
    [SerializeField] float radius = 4;
    public float Radius { get => radius; set { if (radius == value) return; radius = value; SetVerticesDirty(); } }
    const int Segments = 8;
    Color top, bottom;
    bool gradient;
    // Vertex colors share the standard UI material; no texture or idle animation per panel.
    public void SetGradient(Color upper, Color lower)
    {
        if (gradient && top == upper && bottom == lower) return;
        gradient = true; top = upper; bottom = lower; SetVerticesDirty();
    }
    Color At(float y, Rect rect)
    {
        if (!gradient) return color;
        float t = Mathf.InverseLerp(rect.yMin, rect.yMax, y);
        Color result = Color.Lerp(bottom, top, t);
        result.a = color.a; return result;
    }
    // Pixel style (FINPALS painter): drawn on the UI's 1 unit = 1 art pixel grid. Corners are stepped
    // pixel circles, the gradient is cut into hard bands, no anti-aliased fringe.
    const int Bands = 4;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        if (rect.width <= 0 || rect.height <= 0) return;
        float x0 = Mathf.Round(rect.xMin), x1 = Mathf.Round(rect.xMax), y0 = Mathf.Round(rect.yMin), y1 = Mathf.Round(rect.yMax);
        if (x1 - x0 < 1) x1 = x0 + 1;
        if (y1 - y0 < 1) y1 = y0 + 1;
        int w = Mathf.RoundToInt(x1 - x0), h = Mathf.RoundToInt(y1 - y0);
        int r = Mathf.Clamp(Mathf.RoundToInt(radius), 0, Mathf.Min(w, h) / 2);
        int prevInset = -1, prevBand = -1; float runTop = y1;
        for (int row = 0; row <= h; row++)                 // rows from the top; row == h flushes
        {
            int inset = 0, band = 0;
            if (row < h)
            {
                int k = row < r ? row : (row >= h - r ? h - 1 - row : -1);
                if (k >= 0)
                {
                    float dy = r - k - .5f;
                    inset = r - Mathf.FloorToInt(Mathf.Sqrt(Mathf.Max(0, r * r - dy * dy)) + .5f);
                }
                band = gradient ? Mathf.Clamp(Mathf.FloorToInt((1f - (row + .5f) / h) * Bands), 0, Bands - 1) : 0;
            }
            if (row > 0 && (row == h || inset != prevInset || band != prevBand))
            {
                float top = runTop, bottom = y1 - row;
                Color c = gradient ? Color.Lerp(this.bottom, this.top, prevBand / (float)(Bands - 1)) : color;
                c.a = color.a;
                int v = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x0 + prevInset, bottom), c, Vector2.zero);
                mesh.AddVert(new Vector3(x0 + prevInset, top), c, Vector2.zero);
                mesh.AddVert(new Vector3(x1 - prevInset, top), c, Vector2.zero);
                mesh.AddVert(new Vector3(x1 - prevInset, bottom), c, Vector2.zero);
                mesh.AddTriangle(v, v + 1, v + 2); mesh.AddTriangle(v, v + 2, v + 3);
                runTop = bottom;
            }
            prevInset = inset; prevBand = band;
        }
    }
    static Vector2 Point(Rect rect, float r, int index)
    {
        int corner = index / (Segments + 1), step = index % (Segments + 1);
        float angle = (corner * 90 + step * 90f / Segments) * Mathf.Deg2Rad;
        var center = new Vector2(corner == 0 || corner == 3 ? rect.xMax - r : rect.xMin + r,
            corner < 2 ? rect.yMax - r : rect.yMin + r);
        return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
    }
}
