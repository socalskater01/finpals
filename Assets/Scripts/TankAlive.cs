using UnityEngine;

// THE TANK COMING ALIVE - ambient things that follow the real world:
//  - RAIN: now and then a shower patters on the water's surface (little ripple rings along the top);
//    at night, or with the Moonlight / Deep Sea lighting, a storm now and then lights the tank with
//    a flash of lightning.
//  - FULL MOON: on full-moon nights (real moon phase, evening to early morning) pale MOON JELLIES
//    rise through the tank - worth more shells than the daytime bloom.
//  - SEASONS: snowflakes (winter), blossom petals (spring), sun glints (summer) or leaves (autumn)
//    drift down from the surface.
// The real-clock day/night itself is the CLOCK lights setting (TankUI / Settings).
// Added by EconomyHub (tank only).
public class TankAlive : MonoBehaviour
{
    public static TankAlive Instance { get; private set; }

    [Header("Rain")]
    public Vector2 rainEvery = new Vector2(12f * 60f, 30f * 60f);
    public Vector2 rainLasts = new Vector2(60f, 140f);
    [Range(0f, 1f)] public float stormChance = 0.35f;
    [Header("Full moon")]
    public int moonJellies = 6;
    public int moonJellyShells = 6;
    public float moonEvery = 18f * 60f;
    public Color moonColour = new Color(0.85f, 0.92f, 1f, 1f);
    [Header("Seasons")]
    public float driftEvery = 1.5f;

    float rainT, rainLeft, dropT, flashT, nextFlash, moonT, driftT;
    bool storm;
    UnityEngine.UI.Image flash;
    Sprite[] drift;
    int driftSeason = -1;

    public bool Raining => rainLeft > 0f;
    public bool Storm => Raining && storm;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; if (flash != null) Destroy(flash.canvas.gameObject); }

    void Start()
    {
        rainT = Random.Range(rainEvery.x * 0.3f, rainEvery.y * 0.6f);
        moonT = 60f;
        var c = PixelUI.CreateCanvas("LightningCanvas", 6);         // just above the night tint
        flash = PixelUI.Fill("Flash", c.transform, 0, 0, 10, 10, new Color(0.85f, 0.92f, 1f, 0f));
        var rt = flash.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        flash.raycastTarget = false;
    }

    // ---------------------------------------------------------------- moon
    // 0 = new moon, 0.5 = full (synodic month from a known new moon)
    public static float MoonPhase(System.DateTime utc)
    {
        double days = (utc - new System.DateTime(2000, 1, 6, 18, 14, 0, System.DateTimeKind.Utc)).TotalDays;
        double p = days / 29.530588853 % 1.0;
        return (float)(p < 0 ? p + 1 : p);
    }
    public static bool FullMoon => Mathf.Abs(MoonPhase(System.DateTime.UtcNow) - 0.5f) < 0.034f;   // about a day either side
    public static bool Evening { get { int h = System.DateTime.Now.Hour; return h >= 19 || h < 5; } }
    public static bool Night
    {
        get
        {
            var env = TankEnvironment.Instance;
            if (env != null && !env.LightOn) return true;
            return Evening;
        }
    }

    static bool DarkMood()
    {
        foreach (var m in LightingMood.All)
            if (m != null && m.Blend > 0.5f && (m.mood == LightingMood.Mood.Moonlight || m.mood == LightingMood.Mood.DeepSea)) return true;
        return false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var v = EconomyHub.View;

        // ---- rain
        if (rainLeft > 0f)
        {
            rainLeft -= dt;
            dropT -= dt;
            if (dropT <= 0f)
            {
                dropT = Random.Range(0.06f, 0.2f) / Mathf.Max(0.25f, GameSettings.ExtrasScale);
                WaterLens.Ripple(new Vector2(Random.Range(v.xMin + 0.3f, v.xMax - 0.3f), v.yMax - Random.Range(0.1f, 0.5f)), WaterLens.Small);
            }
            if (storm && (Night || DarkMood()))
            {
                nextFlash -= dt;
                if (nextFlash <= 0f) { nextFlash = Random.Range(8f, 22f); flashT = 0.6f; }
            }
            if (rainLeft <= 0f) rainT = Random.Range(rainEvery.x, rainEvery.y);
        }
        else
        {
            rainT -= dt;
            if (rainT <= 0f) StartRain();
        }
        if (flash != null)
        {
            if (flashT > 0f) flashT -= dt;
            // a double flicker, then fade
            float a = flashT <= 0f ? 0f : flashT > 0.5f ? 0.35f : flashT > 0.42f ? 0.05f : flashT > 0.36f ? 0.28f : flashT / 0.36f * 0.18f;
            var c = flash.color; c.a = GameSettings.CalmTank ? a * 0.4f : a; flash.color = c;
        }

        // ---- full moon jellies
        moonT -= dt;
        if (moonT <= 0f)
        {
            moonT = 45f;
            if (FullMoon && Night && TankEvents.CanStart && !EconomyHub.TankBusy) { moonT = moonEvery; TankEvents.Started(); MoonJellies(); }
        }

        // ---- seasonal drift
        int season = FishCosmetic.CurrentSeason;
        if (season != driftSeason) LoadDrift(season);
        driftT -= dt;
        if (driftT <= 0f && drift != null && drift[0] != null)
        {
            driftT = driftEvery * Random.Range(0.6f, 1.4f) / Mathf.Max(0.25f, GameSettings.ExtrasScale);
            var go = new GameObject("Season drift");
            go.transform.position = new Vector3(Random.Range(v.xMin + 0.2f, v.xMax - 0.2f), v.yMax + 0.1f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = drift[Random.Range(0, drift.Length)];
            sr.sortingLayerName = "Default"; sr.sortingOrder = -5;
            if (season == 2) sr.color = new Color(1f, 0.95f, 0.7f, 0.8f);
            go.AddComponent<SeasonDrift>().summer = season == 2;
        }
    }

    void LoadDrift(int season)
    {
        driftSeason = season;
        string n = season == 0 ? "snow" : season == 1 ? "petal" : season == 2 ? "spark" : "leaf";
        drift = new[] { Resources.Load<Sprite>("Cosmetics/p_" + n + "_0"), Resources.Load<Sprite>("Cosmetics/p_" + n + "_1") };
    }

    [ContextMenu("Test: rain now")]
    public void StartRain() => StartRain(Random.value < stormChance);
    public void StartRain(bool withStorm)
    {
        rainLeft = Random.Range(rainLasts.x, rainLasts.y);
        storm = withStorm;
        nextFlash = Random.Range(3f, 8f);
    }

    [ContextMenu("Test: moon jellies now")]
    public void MoonJellies()
    {
        var bloom = FindAnyObjectByType<JellyBloom>();
        if (bloom == null || bloom.jellyPrefab == null) return;
        TaskToast.Show("FULL MOON! MOON JELLIES ARE RISING");
        StartCoroutine(Release(bloom.jellyPrefab));
    }

    System.Collections.IEnumerator Release(Jellyfish prefab)
    {
        for (int i = 0; i < moonJellies; i++)
        {
            var v = EconomyHub.View;
            var j = Instantiate(prefab, new Vector2(Random.Range(v.xMin + 1f, v.xMax - 1f), v.yMin - 0.8f), Quaternion.identity);
            j.Setup(moonColour);
            j.shells = moonJellyShells;
            yield return new WaitForSeconds(Random.Range(0.8f, 1.8f));
        }
    }
}

// a snowflake / petal / leaf / sun glint drifting down from the surface, swaying, then fading
public class SeasonDrift : MonoBehaviour
{
    public bool summer;
    float age, life, seed, sink;
    Vector3 p;
    SpriteRenderer sr;
    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        p = transform.position;
        life = Random.Range(7f, 12f);
        seed = Random.Range(0f, 6f);
        sink = summer ? 0.08f : Random.Range(0.18f, 0.3f);
        sr.flipX = Random.value < 0.5f;
    }
    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        p.y -= sink * dt;
        p.x += Mathf.Sin(age * 1.3f + seed) * 0.25f * dt;
        transform.position = new Vector3(EconomyHub.Snap(p.x), EconomyHub.Snap(p.y), 0f);
        float a = Mathf.Min(age / 0.6f, 1f) * Mathf.Clamp01((life - age) / 1.5f);
        if (summer) a *= 0.5f + 0.5f * Mathf.Sin(age * 4f + seed);
        var c = sr.color; c.a = a * (summer ? 0.8f : 1f); sr.color = c;
        if (age >= life) Destroy(gameObject);
    }
}
