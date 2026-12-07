using UnityEngine;

// The pixel grid. Art is 128 PPU on a 1920x1080 pixel-perfect camera (the 4x HD art upgrade).
// Old code measured sizes/offsets in 32-PPU "art pixels" (x / 32f); those are still valid world
// distances, so only POSITION SNAPS use this: things move one fine pixel at a time.
public static class Px
{
    public const float PPU = 128f;        // world pixels per unit
    public const float ArtPPU = 32f;      // the old art-pixel unit some offsets are written in
    public static float Snap(float v) => Mathf.Round(v * PPU) / PPU;
    public static Vector3 Snap(Vector3 p) => new Vector3(Snap(p.x), Snap(p.y), p.z);
    // A sprite's size in old art pixels (32 PPU units), whatever density it was drawn at: UI and
    // offsets laid out in art pixels keep their size when the sprite is HD (128 PPU = 4 px each).
    public static float ArtW(Sprite s) => s.rect.width * ArtPPU / s.pixelsPerUnit;
    public static float ArtH(Sprite s) => s.rect.height * ArtPPU / s.pixelsPerUnit;
}
