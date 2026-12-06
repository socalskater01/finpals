using UnityEngine;

// A FISH COSMETIC (EFFECTS shop, TYPE: TRAILS / GLOWS / FISH EXTRAS). One fish wears it: you get
// each one once and put it on ONE fish (you can move it to another fish later). A fish can wear
// one of each KIND at a time (a trail, a glow, a sheen, a buddy, a topper and a mood bubble).
// Prefabs live in Resources/Cosmetics (FishCosmetics loads them). Art + catalogue: cosmetics_art.py.
//
// Where it comes from (source):
//   Shop     - always in Sheldon's shop
//   Seasonal - only in the shop during its season (owned ones stay yours all year)
//   Earned   - free, unlocked by doing something (pet fish 100 times, raise a fish to level 10...)
//   Mythic   - only turns up now and then: Sheldon brings one on some visits
public class FishCosmetic : ShopItem
{
    public enum Kind { Trail, Glow, Sheen, Buddy, Topper, Mood }
    public enum Source { Shop, Seasonal, Earned, Mythic }
    public enum Earn { None, Pets, Level, Fry }

    [Header("Cosmetic")]
    public Kind kind = Kind.Trail;
    public FishRarity rarity = FishRarity.Normal;
    public Source source = Source.Shop;
    [Tooltip("Seasonal: 0 winter (Dec-Feb), 1 spring, 2 summer, 3 autumn.")]
    [Range(0, 3)] public int season;
    public Earn earn = Earn.None;
    public int earnGoal = 10;
    [Tooltip("Items with the same set name worn together on one fish give a bonus look (\"royal\").")]
    public string set = "";
    public Color colorA = Color.white;                 // trail: random between A and B; glow: inner / outer ring
    public Color colorB = Color.white;
    public bool rainbow;                               // colours cycle through the rainbow

    [Header("Trail")]
    public string[] particles = { "spark_2", "spark_1", "spark_0" };   // Resources/Cosmetics/p_*, played over each particle's life
    public bool randomFrame;                           // ...or each particle picks one at random
    [Min(1)] public int cycles = 1;                    // times the frames loop over a life (spinning coins)
    [Min(0f)] public float perUnit = 7f;               // particles per world unit swum
    [Min(0f)] public float idleRate = 1.5f;            // ...and per second while still
    [Min(0.1f)] public float lifetime = 0.9f;
    public float rise = 0.05f;                         // world units / second upward (negative sinks)
    public bool blink;                                 // particles blink on and off (fireflies, sparks)
    public bool streak;                                // a dense glowing streak behind the sparkles (comet)
    public bool ghost;                                 // faded copies of the fish trail behind it
    public bool constellation;                         // stars dropped behind, joined by dotted lines
    public string[] extra = new string[0];             // a second, lighter particle stream (sparkles, embers)
    [Min(0f)] public float extraPerUnit = 3f;
    [Min(0.1f)] public float extraLife = 0.8f;
    public float extraRise;

    [Header("Glow")]
    [Range(1, 2)] public int width = 1;                // 1 = a crisp outline, 2 = plus a soft dithered halo
    [Range(0f, 1f)] public float pulse = 0.25f;        // how much it breathes
    [Min(0.2f)] public float pulseSeconds = 2.4f;
    public bool flicker;                               // flickers like embers instead of breathing
    public bool heartbeat;                             // ba-dum ... ba-dum
    [Range(0f, 0.5f)] public float twinkle;            // share of outline pixels twinkling white (starlight)
    public bool flow;                                  // A -> B colours flow along the fish (aurora)
    [Range(0f, 1f)] public float alphaA = 1f, alphaB = 0.75f;

    [Header("Sheen")]
    [Min(0.5f)] public float sheenSeconds = 3f;        // one sweep of light across the fish every ...

    [Header("Buddy / topper / mood")]
    public string[] frames = new string[0];            // Resources/Cosmetics/c_* (mood: picked at random)
    [Min(0.1f)] public float fps = 3f;
    [Tooltip("Topper: a little glint sparkles on it now and then.")]
    public bool glint;

    public bool Mythic => source == Source.Mythic;
    public override FishRarity ShopRarity => Mythic ? FishRarity.Special : rarity;

    public static string KindName(Kind k)
    {
        switch (k)
        {
            case Kind.Trail: return "TRAIL";
            case Kind.Glow: return "GLOW";
            case Kind.Sheen: return "SHEEN";
            case Kind.Buddy: return "BUDDY";
            case Kind.Topper: return "TOPPER";
            default: return "MOOD";
        }
    }

    public static readonly string[] SeasonNames = { "WINTER", "SPRING", "SUMMER", "AUTUMN" };
    public static int CurrentSeason
    {
        get { int m = System.DateTime.Now.Month; return m == 12 || m <= 2 ? 0 : m <= 5 ? 1 : m <= 8 ? 2 : 3; }
    }
}
