using System.Collections.Generic;
using UnityEngine;

// A live plant from OLIVE the octopus shopkeeper (Sea Fern, Coral Bloom, Glow Kelp). It sits on the
// sand like any decoration (on the same object as its Decoration) but GROWS by the real clock:
//   sprout -> small -> bushy -> full grown   (about 1.5 days in all; 4x faster with PLANT FOOD)
// It sways gently (two frames). Once it's full grown a little sparkle shows it's ready to TRIM:
// tap it for shells (Glow Kelp now and then gives a pearl too); it drops back a stage and regrows.
// Growth keeps counting while the app is closed.
// Keys: pf_plant_<id>_grow (hours grown), pf_plant_<id>_last (unix seconds of the last update),
//       pf_plantfood_until (unix seconds when plant food wears off).
[RequireComponent(typeof(Decoration))]
public class GrowingPlant : MonoBehaviour
{
    public static readonly List<GrowingPlant> All = new List<GrowingPlant>();

    public string art = "fern";                         // Resources/Care/plant_<art>_<stage>_<frame>
    public SpriteRenderer body;
    public float[] stageHours = { 0f, 4f, 14f, 36f };   // hours of growth to reach each stage
    public Vector2Int trimShells = new Vector2Int(12, 20);
    [Range(0f, 1f)] public float trimPearlChance = 0f;
    public float swayEvery = 0.7f;
    public Color[] leafColours = { new Color32(90, 190, 110, 255), new Color32(150, 220, 120, 255) };

    public const string K_FOOD = "pf_plantfood_until";
    public const float FOOD_SPEED = 4f;

    Decoration deco;
    Sprite[,] frames;
    float grow, saveT, swayT, sparkleT;
    int stage = -1;
    GameObject sparkle;

    public int Stage => stage;
    public bool Grown => stage >= 3;
    public float Hours => grow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    string Key(string w) => "pf_plant_" + deco.id + "_" + w;

    public static bool PlantFoodActive => EconomyHub.NowUtc < EconomyHub.GetLong(K_FOOD, 0);
    public static void FeedPlants(float hours)
    {
        long now = EconomyHub.NowUtc, until = System.Math.Max(now, EconomyHub.GetLong(K_FOOD, 0));
        // bank what each plant grew so far at the old speed first
        foreach (var p in All) if (p != null) p.Tick(true);
        EconomyHub.SetLong(K_FOOD, until + (long)(hours * 3600f));
        PlayerPrefs.Save();
    }

    void Awake()
    {
        deco = GetComponent<Decoration>();
        frames = new Sprite[4, 2];
        for (int s = 0; s < 4; s++)
            for (int f = 0; f < 2; f++) frames[s, f] = Resources.Load<Sprite>("Care/plant_" + art + "_" + s + "_" + f);
        swayT = Random.Range(0f, swayEvery);
    }

    void Start()
    {
        if (!Application.isPlaying) return;
        grow = PlayerPrefs.GetFloat(Key("grow"), 0f);
        if (!PlayerPrefs.HasKey(Key("last"))) EconomyHub.SetLong(Key("last"), EconomyHub.NowUtc);   // just planted
        Tick(true);
    }

    // growth since the last update, at 1x (and 4x for the part while plant food was working)
    void Tick(bool save)
    {
        if (deco == null) return;
        long now = EconomyHub.NowUtc, last = EconomyHub.GetLong(Key("last"), now);
        if (now > last)
        {
            long food = EconomyHub.GetLong(K_FOOD, 0);
            long fed = System.Math.Max(0, System.Math.Min(now, food) - last);
            grow += ((now - last) - fed) / 3600f + fed * FOOD_SPEED / 3600f;
            EconomyHub.SetLong(Key("last"), now);
        }
        if (save) PlayerPrefs.SetFloat(Key("grow"), grow);
        int s = 0;
        for (int i = 0; i < stageHours.Length; i++) if (grow >= stageHours[i]) s = i;
        if (s != stage)
        {
            if (stage >= 0 && s > stage && s == 3) { AudioManager.Instance?.PlaySparkle(); TaskToast.Show(deco.displayName.ToUpperInvariant() + " IS FULL GROWN! TAP IT TO TRIM"); }
            stage = s;
        }
    }

    void Update()
    {
        if (!Application.isPlaying || deco == null) return;
        saveT -= Time.unscaledDeltaTime;
        if (saveT <= 0f) { saveT = 5f; Tick(true); }
        swayT += Time.deltaTime;
        int f = (int)(swayT / swayEvery) % 2;
        if (body != null && frames[stage < 0 ? 0 : stage, f] != null) body.sprite = frames[stage < 0 ? 0 : stage, f];

        // ready to trim: a little glint now and then near the top
        if (Grown && !deco.Carried && !deco.Sinking)
        {
            sparkleT -= Time.deltaTime;
            if (sparkleT <= 0f && body != null)
            {
                sparkleT = Random.Range(1.2f, 2.4f);
                var b = body.bounds;
                var at = new Vector2(Random.Range(b.min.x + 0.15f, b.max.x - 0.15f), Random.Range(b.center.y, b.max.y - 0.1f));
                CareFX.Glint(at, body.sortingLayerName, body.sortingOrder + 1);
            }
        }
    }

    // Tapped a full-grown plant? Trim it: shells (maybe a pearl), and it drops back to bushy.
    public static bool TryTap(Vector2 world)
    {
        foreach (var p in All)
        {
            if (p == null || !p.Grown || p.body == null || p.deco.Carried) continue;
            var dm = DecorationManager.Instance;
            if (dm == null || !dm.Owned(dm.catalog.Find(c => c != null && c.id == p.deco.id))) continue;
            var b = p.body.bounds;
            if (Mathf.Abs(world.x - b.center.x) > b.extents.x + 0.15f || Mathf.Abs(world.y - b.center.y) > b.extents.y + 0.15f) continue;
            p.Trim();
            return true;
        }
        return false;
    }

    void Trim()
    {
        grow = Mathf.Lerp(stageHours[2], stageHours[3], 0.35f);
        PlayerPrefs.SetFloat(Key("grow"), grow);
        PlayerPrefs.Save();
        stage = 2;
        var top = (Vector2)body.bounds.center + Vector2.up * body.bounds.extents.y;
        Rewards.Shells(Random.Range(trimShells.x, trimShells.y + 1), top);
        if (Random.value < trimPearlChance) Rewards.Pearls(1, top + Vector2.up * 0.3f);
        AudioManager.Instance?.PlaySparkle();
        // a few leaf bits float off
        CareFX.Bits(top, 8, leafColours, body.sortingLayerName, body.sortingOrder + 1);
        DailyTasks.Report("trim");
    }

    [ContextMenu("Test: grow 12 hours")]
    public void TestGrow() { grow += 12f; PlayerPrefs.SetFloat(Key("grow"), grow); Tick(true); }
}
