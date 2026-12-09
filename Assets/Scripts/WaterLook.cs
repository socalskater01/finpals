using UnityEngine;

// An aura that changes the water's colour tells the depth haze about it, so far-back fish fade
// into the same water colour you see (Reef Glow's blue, Glowtide's deep night, Aurora's teal...).
public interface IWaterLook
{
    // the water colour this aura gives at a height (0 bottom .. 1 top), over the normal colour
    Color WaterAt(float h01, Color under);
}

public static class WaterLook
{
    public static IWaterLook Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    // stretch a quad over exactly what the camera sees (whole game pixels); returns the size in pixels
    public static Vector2 FitToCamera(Transform root, SpriteRenderer quad)
    {
        var cam = Camera.main;
        if (cam == null || quad == null) return Vector2.zero;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        var px = new Vector2(Mathf.Round(w * 32f), Mathf.Round(h * 32f));
        var c = cam.transform.position;
        root.position = new Vector3(c.x, c.y, 0f);
        CameraFollowers.Add(root);                     // so a picture of the other half (TankPan.RenderAt) brings it along
        root.rotation = Quaternion.identity;
        root.localScale = Vector3.one;
        if (quad.transform != root) quad.transform.localPosition = Vector3.zero;   // (a quad that is its own root stays on the camera)
        var size = quad.sprite != null ? (Vector2)quad.sprite.bounds.size : Vector2.one;
        quad.transform.localScale = new Vector3(px.x / 32f / size.x, px.y / 32f / size.y, 1f);
        return px;
    }
}
