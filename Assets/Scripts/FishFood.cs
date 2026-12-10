using UnityEngine;

// FISH FOOD you own. Everyday FLAKES are free and never run out; the special foods come in PACKS
// from OLIVE the octopus shopkeeper (buy a pack of 10, each tap of feeding uses one):
//   BLOODWORMS  - a favourite treat: extra care XP for the fish that eats one
//   BRINE SHRIMP- a little cloud of tiny bits the fish chase around
//   ALGAE WAFERS- sink fast and lie on the sand for a long time (for the bottom-feeders)
//   GOLDEN FLAKES- each one eaten also gives a few shells
// The food you'll drop is picked in the FOOD JAR tray (FoodJarUI), opened from the corner bubble.
// When a pack runs out the jar goes back to flakes.
// Keys: pf_food_<kind> (count), pf_food_selected.
public static class FishFood
{
    public enum Kind { Flakes = 0, Bloodworm = 1, Brine = 2, Wafer = 3, Golden = 4 }
    public const int KINDS = 5;

    public static readonly string[] Names = { "FLAKES", "BLOODWORMS", "BRINE SHRIMP", "ALGAE WAFERS", "GOLDEN FLAKES" };
    public static readonly string[] Icons = { "food_flakes", "food_worm", "food_brine", "food_wafer", "food_golden" };
    public static readonly string[] Blurbs =
    {
        "EVERYDAY FOOD. FREE, AND IT NEVER RUNS OUT.",
        "A FAVOURITE TREAT: EXTRA CARE XP FOR WHOEVER EATS ONE.",
        "A CLOUD OF TINY BITS THE FISH LOVE TO CHASE.",
        "SINKS FAST AND LASTS A LONG TIME ON THE SAND.",
        "EVERY FLAKE EATEN ALSO DROPS A FEW SHELLS.",
    };

    const string K_SEL = "pf_food_selected";
    public static event System.Action Changed;
    public static event System.Action<UnityEngine.Vector2> Dropped;      // a feeding tap dropped food here 
    public static void NotifyDropped(UnityEngine.Vector2 at) => Dropped?.Invoke(at);

    static string Key(Kind k) => "pf_food_" + k.ToString().ToLowerInvariant();

    public static int Count(Kind k) => k == Kind.Flakes ? int.MaxValue : PlayerPrefs.GetInt(Key(k), 0);

    public static void Add(Kind k, int n)
    {
        if (k == Kind.Flakes || n == 0) return;
        PlayerPrefs.SetInt(Key(k), Mathf.Max(0, Count(k) + n));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static Kind Selected
    {
        get
        {
            var k = (Kind)Mathf.Clamp(PlayerPrefs.GetInt(K_SEL, 0), 0, KINDS - 1);
            return Count(k) > 0 ? k : Kind.Flakes;
        }
        set { PlayerPrefs.SetInt(K_SEL, (int)value); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    // Use one of this food for a feeding. False = none left (feed flakes instead).
    public static bool Use(Kind k)
    {
        if (k == Kind.Flakes) return true;
        int n = Count(k);
        if (n <= 0) return false;
        PlayerPrefs.SetInt(Key(k), n - 1);
        if (n - 1 == 0)
        {
            PlayerPrefs.SetInt(K_SEL, 0);
            TaskToast.Show("OUT OF " + Names[(int)k] + "! BACK TO FLAKES");
        }
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    public static Sprite Icon(Kind k) => PixelUI.UISprite(Icons[(int)k]);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Changed = null; }
}
