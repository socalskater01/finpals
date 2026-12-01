using UnityEngine;
using UnityEngine.UI;

// Rounded geometry, not a stretched texture. Works with UGUI masks and standard batching.
// Meshes rebuild only when Unity dirties this Graphic (size/color/radius changes).
public sealed class SeaGlassGraphic : Image
{
    [SerializeField] float radius = 4;
    public float Radius { get => radius; set { if (radius == value) return; radius = value; SetVerticesDirty(); } }
    const int Segments = 8, Points = 4 * (Segments + 1);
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
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        if (rect.width <= 0 || rect.height <= 0) return;
        float r = Mathf.Clamp(radius, 0, Mathf.Min(rect.width, rect.height) / 2);
        float aa = .65f / Mathf.Max(1, canvas != null ? canvas.scaleFactor : 1);
        var expanded = Rect.MinMaxRect(rect.xMin - aa, rect.yMin - aa, rect.xMax + aa, rect.yMax + aa);
        mesh.AddVert(rect.center, At(rect.center.y, rect), Vector2.zero);
        Color clear = color; clear.a = 0;
        for (int i = 0; i < Points; i++)
        {
            var point = Point(rect, r, i);
            mesh.AddVert(point, At(point.y, rect), Vector2.zero);
            mesh.AddVert(Point(expanded, r + aa, i), clear, Vector2.zero);
        }
        for (int i = 0; i < Points; i++)
        {
            int a = 1 + i * 2, b = 1 + ((i + 1) % Points) * 2;
            mesh.AddTriangle(0, a, b);
            mesh.AddTriangle(a, a + 1, b); mesh.AddTriangle(b, a + 1, b + 1);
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
