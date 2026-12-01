using UnityEngine;
using UnityEngine.UI;

// Enlarge currency artwork only; preserve existing layout, alignment and hit bounds.
public sealed class CurrencyIconSize : BaseMeshEffect
{
    public const float VisualScale = 1.15f;

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive()) return;
        Vector3 center = graphic.rectTransform.rect.center;
        var vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.position = center + (vertex.position - center) * VisualScale;
            vertices.SetUIVertex(vertex, i);
        }
    }
}
