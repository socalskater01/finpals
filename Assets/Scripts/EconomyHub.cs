using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Turns on the extra ways to earn shells and pearls in the TANK scene (nothing to set up by
// hand): the tide pot (shells while you're away), sand treasure, golden bubble streams,
// messages in bottles, fish care levels and the tank rating. Each system is its own component
// on this object; their tuning is in the Inspector while playing.
public class EconomyHub : MonoBehaviour
{
    public static EconomyHub Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; SceneManager.sceneLoaded -= OnSceneLoaded; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; TryInstall(SceneManager.GetActiveScene()); }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => TryInstall(s);

    static void TryInstall(Scene s)
    {
        if (s.name != "Tank" || Instance != null) return;
        var go = new GameObject("Economy");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<EconomyHub>();
    }

    void Awake()
    {
        Instance = this;
        var tankCam = Camera.main;                     // the tank is two screens wide: the camera slides over it
        if (tankCam != null && tankCam.GetComponent<TankPan>() == null) tankCam.gameObject.AddComponent<TankPan>();
        gameObject.AddComponent<FishLevels>();
        gameObject.AddComponent<TidePot>();
        gameObject.AddComponent<SandTreasure>();
        gameObject.AddComponent<GoldenBubbles>();
        gameObject.AddComponent<BottleQuests>();
        gameObject.AddComponent<TankRating>();
        gameObject.AddComponent<SeaTurtleVisits>();
        gameObject.AddComponent<WildGuests>();
        gameObject.AddComponent<FishCosmetics>();
        gameObject.AddComponent<FoodJarUI>();          // pick which food a feeding tap drops
        gameObject.AddComponent<OliveVisits>();        // OLIVE the octopus shopkeeper, the second merchant
        gameObject.AddComponent<MerchantNotifications>();   // phone notifications when a merchant turns up while you are away
        gameObject.AddComponent<FishTricks>();         // fish play with Olive's toys
        gameObject.AddComponent<FishCare>();           // requests, favourite foods, fin-versaries
        gameObject.AddComponent<TankAlive>();          // rain, full-moon jellies, seasonal drift
        gameObject.AddComponent<PhotoMode>();          // photo mode: frames, filters, album, share
        gameObject.AddComponent<FriendGifts>();        // gifts from FRIENDS (feeds, eggs) + the tank postcard they VISIT
        gameObject.AddComponent<DiveManager>();        // DEEP DIVES: fish come home with hauls, deep-sea eggs land
        gameObject.AddComponent<TankBubbleMenu>();     // the corner bubble (food jar + camera) and the food chip
        CareRewards.Sync();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update() { TankEvents.Tick(); }

    // ---- shared helpers ----------------------------------------------------------------------
    public static long NowUtc => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static long GetLong(string key, long fallback)
        => long.TryParse(PlayerPrefs.GetString(key, ""), out var v) ? v : fallback;

    public static void SetLong(string key, long value) => PlayerPrefs.SetString(key, value.ToString());

    // Something should only pop up while the player is looking at the tank itself.
    public static bool TankBusy
    {
        get
        {
            var cards = FishCardController.Instance;
            return (cards != null && cards.MenuOpen) || (MerchantUI.Instance != null && MerchantUI.Instance.IsOpen) || EconomyDialog.IsOpen || OliveShopUI.IsOpenNow || PhotoMode.IsActive || HatchCelebration.Active || OnlineScreen.AnyOpen || DiveScreen.AnyOpen
                   || (DecorationManager.Instance != null && DecorationManager.Instance.Placing);
        }
    }

    public static Rect View
    {
        get
        {
            var cam = Camera.main;
            if (cam == null) return new Rect(-8, -4.5f, 16, 9);
            Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
    }

    public const float FloorY = -4.06f;                 // where props stand on the sand
    public const string Layer = "Plants";              // same sorting layer as the props

    public static float Snap(float v) => Px.Snap(v);      // whole world pixels (128 PPU)

    public static Sprite Art(string name) => Resources.Load<Sprite>("Economy/" + name);

    public static SpriteRenderer MakeSprite(string name, Transform parent, string sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art(sprite);
        sr.sortingLayerName = Layer;
        sr.sortingOrder = order;
        return sr;
    }

    // Is this spot on the sand clear of decorations (and of the tide pot)?
    public static bool FloorFree(float x, float halfWidth)
    {
        foreach (var d in Decoration.All)
        {
            if (d == null || !d.isActiveAndEnabled) continue;
            if (Mathf.Abs(d.transform.position.x - x) < d.halfWidth * d.RowScale + halfWidth) return false;
        }
        var pot = TidePot.Instance;
        if (pot != null && pot.Placed && Mathf.Abs(pot.X - x) < 0.6f + halfWidth) return false;
        return true;
    }

    public static bool Hit(SpriteRenderer sr, Vector2 world, float grace)
    {
        if (sr == null || !sr.enabled || sr.sprite == null) return false;
        var b = sr.bounds;
        return Mathf.Abs(world.x - b.center.x) <= b.extents.x + grace && Mathf.Abs(world.y - b.center.y) <= b.extents.y + grace;
    }
}
