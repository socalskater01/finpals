using System.Collections.Generic;
using UnityEngine;

// Finds a patch of sand with nothing on it or in front of it (props, plants, seagrass, chests,
// merchants, other critters...), so whatever goes there is in plain view. Tries spots across the
// whole double-wide tank and picks a random clear one - `viewBias` of the time in the half you're
// looking at, if it has room. If the tank is packed, the least crowded spot.
// Used by Olive (where she lands), the garden eels (where their burrow goes) and the satchel's
// treasure chest (minX: only right of there - the reef side).
public static class ClearSand
{
    public static float Pick(float floorY, float halfWidth, float height, float viewBias = 0.6f, Transform ignore = null, float minX = float.NegativeInfinity)
    {
        var blockers = new List<Rect>();
        foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.sprite == null || !r.gameObject.activeInHierarchy) continue;
            if (r.sortingLayerName == "Background" || r.sortingLayerName == "Default") continue;
            if (r.name == "Bubble" || r.name.StartsWith("Olive") || r.GetComponentInParent<FishController>() != null) continue;
            if (ignore != null && r.transform.IsChildOf(ignore)) continue;
            var b = r.bounds;
            if (b.size.x > 6f || b.min.y > floorY + 2.2f) continue;          // backdrops / things up in the water
            blockers.Add(Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y));
        }
        float lo = Mathf.Max(TankSpace.Left + 0.6f + halfWidth, minX + halfWidth), hi = TankSpace.Right - 0.6f - halfWidth;
        if (lo > hi) lo = hi;
        var clear = new List<float>();
        float best = lo, bestScore = float.MaxValue;
        for (int i = 0; i < 80; i++)
        {
            float x = Random.Range(lo, hi);
            var me = new Rect(x - halfWidth, floorY - 0.2f, halfWidth * 2f, height);
            float score = 0f;
            foreach (var b in blockers)
            {
                float w = Mathf.Min(me.xMax, b.xMax) - Mathf.Max(me.xMin, b.xMin);
                float h = Mathf.Min(me.yMax, b.yMax) - Mathf.Max(me.yMin, b.yMin);
                if (w > 0f && h > 0f) score += w * h;
            }
            if (score <= 0f) clear.Add(x);
            if (score < bestScore) { bestScore = score; best = x; }
        }
        if (clear.Count == 0) return best;
        var cam = Camera.main;
        if (cam != null && Random.value < viewBias)
        {
            int viewHalf = TankSpace.HalfAt(cam.transform.position.x);
            var here = clear.FindAll(x => TankSpace.HalfAt(x) == viewHalf);
            if (here.Count > 0) return here[Random.Range(0, here.Count)];
        }
        return clear[Random.Range(0, clear.Count)];
    }
}
