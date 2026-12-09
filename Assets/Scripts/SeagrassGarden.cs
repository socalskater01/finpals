using System.Collections.Generic;
using UnityEngine;

// Where the seagrass grows. Every so often a new bed sprouts somewhere free on the sand — in a
// random ROW (back / middle / front, like the decor) — and grows up from nothing; a bed trimmed
// right down to stubs withers away, making room. The layout (each bed's spot, row, size and how
// grown it is) is saved, so the tank keeps the garden it grew; the title screen shows the same
// beds (sprouting / saving off there). With no save yet (or an empty one), the beds placed in the
// scene are kept, and the garden never stays bare: below `minBeds` a new bed sprouts within seconds.
public class SeagrassGarden : MonoBehaviour
{
    public bool sprouting = true;                   // off on the title screen
    public bool saving = true;
    [Tooltip("Random wait between new beds (seconds).")]
    public Vector2 sproutEvery = new Vector2(60f, 180f);
    public int maxBeds = 5;                          // calm pass: a few beds, open water in the middle
    public int minBeds = 2;                          // fewer than this alive: sprout again quickly
    public Vector2 refillEvery = new Vector2(8f, 15f);
    [Tooltip("Chance of a new bed growing in the front / middle / back row.")]
    public float[] rowWeights = { 0.2f, 0.3f, 0.5f };
    public Vector2 widthRange = new Vector2(0.8f, 1.8f);
    public Vector2 tallRange = new Vector2(2.8f, 5f);     // how tall its blades can grow (world units, front-row size)
    public float bladesPerUnit = 10f;
    [Range(0f, 0.3f)] public float sproutHeight = 0.12f;
    public float gap = 0.5f;                         // free sand kept between beds in the same row
    [Tooltip("Middle of the view (fraction of its width) kept as open water: front and middle-row beds grow at the sides.")]
    [Range(0f, 0.7f)] public float openMiddle = 0.42f;

    const string K = "pf_grass_v1";

    [System.Serializable] class Bed { public float x, width, tall, height; public int row, seed, blades; }
    [System.Serializable] class Save { public List<Bed> beds = new List<Bed>(); }

    float sproutT, saveT;

    void Start()
    {
        var json = PlayerPrefs.GetString(K, "");
        if (!string.IsNullOrEmpty(json))
        {
            var data = JsonUtility.FromJson<Save>(json);
            if (data != null && data.beds != null && data.beds.Count > 0)   // the saved garden replaces the scene's starter beds
            {
                foreach (var old in FindObjectsByType<Seagrass>(FindObjectsSortMode.None)) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
                foreach (var b in data.beds) { b.tall = Mathf.Min(b.tall, tallRange.y); Spawn(b); }
            }
        }
        Thin();
        sproutT = Random.Range(sproutEvery.x, sproutEvery.y);
    }

    // Calm pass: at most `maxBeds`, back-row and side beds first, nothing in the front or middle
    // rows across the open water in the middle. Runs once as the tank opens (before anything draws).
    void Thin()
    {
        var beds = new List<Seagrass>();
        foreach (var b in FindObjectsByType<Seagrass>(FindObjectsSortMode.None)) if (b != null && b.gameObject.activeInHierarchy) beds.Add(b);
        beds.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
        int kept = 0;
        foreach (var b in beds)
        {
            if (kept < MaxBeds && !InOpenWater(b.HomeX, b.Width, (int)b.row)) { kept++; continue; }
            b.gameObject.SetActive(false);                // leaves Seagrass.All now, before the next save
            Destroy(b.gameObject);
        }
    }

    // The tank is two screens wide (TankSpace): each half keeps its own open water in the middle,
    // and the garden can hold a few beds per half.
    int MaxBeds => maxBeds * TankSpace.Halves;
    static float MidOf(float x) => TankSpace.HalfCenter(TankSpace.HalfAt(x));

    float Rank(Seagrass b) => (b.row == Decoration.Row.Back ? 0f : 10f) - Mathf.Abs(b.HomeX - MidOf(b.HomeX)) * 0.1f;

    float HalfOpen => TankSpace.ScreenWidth * 0.5f * openMiddle;

    bool InOpenWater(float x, float worldWidth, int row)
    {
        if (row == 2) return false;
        return Mathf.Abs(x - MidOf(x)) < HalfOpen + worldWidth * 0.5f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (sprouting)
        {
            int alive = 0;
            foreach (var b in Seagrass.All) if (b != null && !b.Withering) alive++;
            if (alive < minBeds * TankSpace.Halves) sproutT = Mathf.Min(sproutT, Random.Range(refillEvery.x, refillEvery.y));   // never stays bare
            sproutT -= dt;
            if (sproutT <= 0f) { sproutT = Random.Range(sproutEvery.x, sproutEvery.y); Sprout(); }
        }
        if (saving)
        {
            saveT -= dt;
            if (saveT <= 0f) { saveT = 15f; SaveNow(); }
        }
    }

    void OnApplicationPause(bool p) { if (p && saving) SaveNow(); }
    void OnApplicationQuit() { if (saving) SaveNow(); }
    // (no save in OnDestroy: on a scene change the beds may already be gone, which would save an empty garden)

    // A new bed sprouts on a free patch of sand (false if the tank's full or there's no room).
    public bool Sprout()
    {
        if (Seagrass.All.Count >= MaxBeds) return false;
        // grow in the half with fewer beds (either, when level)
        int[] perHalf = new int[TankSpace.Halves];
        foreach (var b in Seagrass.All) if (b != null) perHalf[TankSpace.HalfAt(b.HomeX)]++;
        int half = Random.Range(0, perHalf.Length);
        for (int i = 0; i < perHalf.Length; i++) if (perHalf[i] < perHalf[half]) half = i;
        var hr = TankSpace.HalfRect(half);
        Vector2 lo = hr.min, hi = hr.max;
        int row = PickRow();
        float scale = row == 0 ? 1f : row == 1 ? 0.85f : 0.7f;
        float w = Random.Range(widthRange.x, widthRange.y);
        for (int tries = 0; tries < 24; tries++)
        {
            float x = Random.Range(lo.x + 1f + w * scale * 0.5f, hi.x - 1f - w * scale * 0.5f);
            if (row < 2)                                      // front / middle rows: one side or the other
            {
                float mid = hr.center.x, inner = HalfOpen + w * scale * 0.5f;
                float a = lo.x + 1f + w * scale * 0.5f, z = mid - inner;
                if (z <= a) { row = 2; scale = 0.7f; continue; }   // no room at the sides: grow it at the back
                x = Random.Range(a, z);
                if (Random.value < 0.5f) x = 2f * mid - x;
            }
            if (!Free(x, w * scale, row) || InOpenWater(x, w * scale, row)) continue;
            Spawn(new Bed
            {
                x = x, row = row, width = w, tall = Random.Range(tallRange.x, tallRange.y),
                seed = Random.Range(1, 100000), blades = Mathf.Max(4, Mathf.RoundToInt(w * bladesPerUnit)), height = sproutHeight,
            });
            return true;
        }
        return false;
    }

    int PickRow()
    {
        float sum = 0f; foreach (var w in rowWeights) sum += Mathf.Max(0f, w);
        float r = Random.value * sum;
        for (int i = 0; i < rowWeights.Length && i < 3; i++) { r -= Mathf.Max(0f, rowWeights[i]); if (r <= 0f) return i; }
        return 0;
    }

    bool Free(float x, float w, int row)
    {
        foreach (var b in Seagrass.All)
        {
            if (b == null || b.Withering || (int)b.row != row) continue;
            if (Mathf.Abs(x - b.HomeX) < (w + b.Width) * 0.5f + gap) return false;
        }
        return true;
    }

    Seagrass Spawn(Bed d)
    {
        var go = new GameObject("Seagrass (" + (Decoration.Row)d.row + ")");
        go.SetActive(false);                                  // set it up before it draws itself
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(d.x, -4.22f, 0f);
        var g = go.AddComponent<Seagrass>();
        g.row = (Decoration.Row)Mathf.Clamp(d.row, 0, 2);
        g.bedWidth = d.width; g.maxWorldHeight = d.tall; g.blades = d.blades; g.seed = d.seed;
        g.startHeight = Mathf.Clamp(d.height, 0.02f, 1f);
        g.sprout = d.height < 0.33f;                          // a fresh sprout (or a young one from the save) grows up fast
        go.SetActive(true);
        return g;
    }

    void SaveNow()
    {
        var data = new Save();
        foreach (var b in Seagrass.All)
        {
            if (b == null || b.Withering) continue;
            data.beds.Add(new Bed { x = b.HomeX, row = (int)b.row, width = b.bedWidth, tall = b.maxWorldHeight, seed = b.seed, blades = b.blades, height = b.HeightFraction });
        }
        PlayerPrefs.SetString(K, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    [ContextMenu("Test: sprout a bed now")]
    void TestSprout() { if (Application.isPlaying) Debug.Log(Sprout() ? "a new seagrass bed sprouted" : "no room for a new bed"); }
}
