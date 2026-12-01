using UnityEngine;

// Shared tank knowledge: landmarks, light state, whether someone's around,
// and the sensing helpers used to build each fish's state sentence.
public class TankEnvironment : MonoBehaviour
{
    public static TankEnvironment Instance { get; private set; }

    [Header("Landmarks (drag transforms here)")]
    public Transform reef;
    public Transform bubbles;

    [Header("Light / presence")]
    public bool LightOn = true;
    public float presenceTimeout = 30f;

    float lastInputTime;
    float minX, maxX, minY, maxY;

    // Set by TankUI at night so fish look sleepier (1 = day, <1 = night). Not serialized.
    [System.NonSerialized] public float SwimSpeedMultiplier = 1f;

    public bool PlayerActive => (Time.time - lastInputTime) < presenceTimeout || Application.isFocused;
    public string TimeWord => LightOn ? "day" : "night";
    public float TimeSinceInput => Time.time - lastInputTime;

    void Awake()
    {
        Instance = this;
        var cam = Camera.main;
        Vector2 bl = cam.ViewportToWorldPoint(new Vector3(0, 0, 0));
        Vector2 tr = cam.ViewportToWorldPoint(new Vector3(1, 1, 0));
        minX = bl.x; maxX = tr.x; minY = bl.y; maxY = tr.y;
    }

    public void MarkPlayerActive() { lastInputTime = Time.time; }
    public void ToggleLight() { LightOn = !LightOn; }
    public void SetLight(bool on) { LightOn = on; }

    public int ZoneOf(Vector2 p)
    {
        int col = p.x < (minX + maxX) * 0.5f ? 0 : 1;
        int row = p.y < (minY + maxY) * 0.5f ? 0 : 1;
        return row * 2 + col + 1;   // 1..4
    }

    public float WallDistance(Vector2 p)
    {
        return Mathf.Min(p.x - minX, maxX - p.x, p.y - minY, maxY - p.y);
    }

    public Vector2 NearestWallPoint(Vector2 p)
    {
        var q = new Vector2(Mathf.Clamp(p.x, minX, maxX), Mathf.Clamp(p.y, minY, maxY));
        if (q != p) return q;
        float d = WallDistance(p);
        if (d == p.x - minX) return new Vector2(minX, p.y);
        if (d == maxX - p.x) return new Vector2(maxX, p.y);
        return d == p.y - minY ? new Vector2(p.x, minY) : new Vector2(p.x, maxY);
    }

    public static string Band(float dist)
    {
        if (dist < 1.5f) return "near";
        if (dist < 3.5f) return "mid";
        return "far";
    }
}
