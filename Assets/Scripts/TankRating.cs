using UnityEngine;

// TANK RATING (0-100, shown as 1-5 stars on the TANK page): happy fish, a variety of fish
// looks, decorations (and an aura), clean glass and tidy seagrass. The first time the tank
// reaches each star it pays a one-time reward. Best stars saved in pf_rating_best.
public class TankRating : MonoBehaviour
{
    public static TankRating Instance { get; private set; }

    public static readonly int[] StarAt = { 20, 40, 60, 75, 90 };
    static readonly int[] StarShells = { 20, 50, 80, 120, 200 };
    static readonly int[] StarPearls = { 0, 0, 1, 2, 4 };
    const string K_BEST = "pf_rating_best";

    public struct Breakdown
    {
        public float happy, variety, decor, glass, garden;        // each 0..1
        public int happyPts, varietyPts, decorPts, glassPts, gardenPts;
        public int Total => happyPts + varietyPts + decorPts + glassPts + gardenPts;
    }

    public Breakdown Current { get; private set; }
    public int Score => Current.Total;
    public int Stars => StarsFor(Score);
    public static int Best => PlayerPrefs.GetInt(K_BEST, 0);
    float evalT = 3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    public static int StarsFor(int score)
    {
        int s = 0;
        foreach (var t in StarAt) if (score >= t) s++;
        return s;
    }

    public static EconomyDialog.Reward RewardFor(int star) => new EconomyDialog.Reward(StarShells[star - 1], StarPearls[star - 1]);

    public static Breakdown Measure()
    {
        var b = new Breakdown();
        int n = 0; float mood = 0f;
        var looks = new System.Collections.Generic.HashSet<string>();
        foreach (var f in FishController.All)
        {
            if (f == null || f.State == null) continue;
            n++;
            mood += Mathf.InverseLerp(0.5f, 1f, TidePot.Mood(f.State));
            var g = f.GetComponent<FishGeneticsComponent>()?.Export();
            looks.Add(g != null && g.IsValid ? FishCollection.VariantKey(g) : FishSpecies.IdOf(f));
        }
        b.happy = n > 0 ? mood / n : 0f;
        b.variety = Mathf.Clamp01(looks.Count / 8f);
        int placed = 0;
        foreach (var d in Decoration.All) if (d != null && d.isActiveAndEnabled && !d.Carried) placed++;
        b.decor = Mathf.Clamp01(placed / 5f) * 0.8f + (WaterLook.Active != null ? 0.2f : 0f);
        var up = TankUpkeep.Instance;
        b.glass = up != null ? 1f - Mathf.Clamp01(up.algae / 0.3f) : 1f;
        b.garden = up != null && up.Overgrown ? 0.3f : 1f;
        b.happyPts = Mathf.RoundToInt(b.happy * 25);
        b.varietyPts = Mathf.RoundToInt(b.variety * 25);
        b.decorPts = Mathf.RoundToInt(b.decor * 25);
        b.glassPts = Mathf.RoundToInt(b.glass * 15);
        b.gardenPts = Mathf.RoundToInt(b.garden * 10);
        return b;
    }

    void Update()
    {
        evalT -= Time.unscaledDeltaTime;
        if (evalT > 0f) return;
        evalT = 5f;
        Current = Measure();
        int stars = Stars, best = Best;
        if (stars <= best) return;
        int shells = 0, pearls = 0;
        for (int s = best + 1; s <= stars; s++) { shells += StarShells[s - 1]; pearls += StarPearls[s - 1]; }
        PlayerPrefs.SetInt(K_BEST, stars);
        Wallet.AddShells(shells);
        Wallet.AddPearls(pearls);
        PlayerPrefs.Save();
        AudioManager.Instance?.PlayGift();
        TaskToast.Show("TANK RATING: " + stars + (stars == 1 ? " STAR!" : " STARS!"), pearls > 0 ? "pearl" : "shell", pearls > 0 ? pearls : shells);
        if (pearls > 0 && shells > 0) TaskToast.Show("RATING BONUS", "shell", shells);
    }

    // The breakdown pop-up (from the TANK page).
    public static void ShowDetails()
    {
        var b = Instance != null ? Instance.Current = Measure() : Measure();
        int stars = StarsFor(b.Total);
        string text = "HAPPY FISH  " + b.happyPts + "/25\n" +
                      "FISH VARIETY  " + b.varietyPts + "/25\n" +
                      "DECOR + AURA  " + b.decorPts + "/25\n" +
                      "CLEAN GLASS  " + b.glassPts + "/15\n" +
                      "TIDY SEAGRASS  " + b.gardenPts + "/10";
        EconomyDialog.Reward? next = null;
        if (stars < 5)
        {
            text += "\n\nNEXT STAR AT " + StarAt[stars] + (stars + 1 > Best ? ". FIRST TIME PAYS:" : ".");
            if (stars + 1 > Best) next = RewardFor(stars + 1);
        }
        else text += "\n\nA FIVE-STAR TANK!";
        EconomyDialog.Show("TANK RATING " + b.Total, text, next, "OK", null, primaryGold: false);
    }
}
