using UnityEngine;

// THE TIDE POT: happy fish slowly fill a clay pot on the sand with shells, even while the app is
// closed. Each fish adds shells per hour (more for rarer fish, more when it's fed, calm and
// trusting, and a bit more per care level). The pot holds up to `capHours` of shells, so come
// back now and then and tap it to collect. Saved: pf_pot_shells, pf_pot_utc, pf_pot_rate.
public class TidePot : MonoBehaviour
{
    public static TidePot Instance { get; private set; }

    [Header("Income")]
    public float shellsPerFishHour = 4f;
    public float capHours = 8f;
    public float minCap = 40f;

    [Header("Where it sits")]
    public float edgeInset = 1.25f;                 // world units in from a side of the view (picks a corner free of props)
    public bool Placed { get; private set; }
    public float X { get; private set; }

    const string K_SHELLS = "pf_pot_shells", K_UTC = "pf_pot_utc", K_RATE = "pf_pot_rate";
    public float Stored { get; private set; }
    public float RatePerHour { get; private set; }
    public float Cap => Mathf.Max(minCap, RatePerHour * capHours);

    SpriteRenderer pot, glow;
    float saveT, rateT, bob;
    int shown = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake() { Instance = this; }
    // `loaded` guards the save: on iOS Unity sends OnApplicationPause(false) BEFORE Start. Catching up
    // then (pot not read yet) used the time away on an empty pot and reset the clock, so the real save
    // lost all the hours the app was closed - the pot only filled while the game was open.
    bool loaded;
    void OnDestroy() { if (loaded) Persist(); if (Instance == this) Instance = null; }
    void OnApplicationPause(bool paused) { if (!loaded) return; if (paused) Persist(); else CatchUp(); }
    void OnApplicationQuit() { if (loaded) Persist(); }

    void Start()
    {
        var root = new GameObject("TidePot").transform;
        root.SetParent(transform, false);
        glow = EconomyHub.MakeSprite("Glow", root, "pot_glow", 21);
        pot = EconomyHub.MakeSprite("Pot", root, "pot_0", 22);
        glow.transform.localPosition = new Vector3(0, 0.5f, 0);
        potRoot = root;
        root.gameObject.SetActive(false);              // placed once the props have settled in (see Place)
        Stored = PlayerPrefs.GetFloat(K_SHELLS, 0f);
        RatePerHour = PlayerPrefs.GetFloat(K_RATE, 0f);
        if (!PlayerPrefs.HasKey(K_UTC)) EconomyHub.SetLong(K_UTC, EconomyHub.NowUtc);
        CatchUp();
        RatePerHour = CurrentRate();
        loaded = true;
        Refresh();
    }

    Transform potRoot;

    // Pick a corner of the sand that no decoration is standing on.
    void Place()
    {
        var v = TankSpace.HalfRect(0);                    // a corner of the home (left) half, wherever you're looking
        X = v.xMin + edgeInset;
        foreach (var x in new[] { v.xMin + edgeInset, v.xMax - edgeInset, v.xMin + edgeInset + 1.4f, v.xMax - edgeInset - 1.4f, v.xMin + edgeInset + 2.8f, v.xMax - edgeInset - 2.8f })
            if (EconomyHub.FloorFree(x, 0.55f)) { X = x; break; }
        X = EconomyHub.Snap(X); Placed = true;
        potRoot.position = new Vector3(X, EconomyHub.Snap(EconomyHub.FloorY - 0.06f), 0);
        potRoot.gameObject.SetActive(true);
    }

    // Shells earned while away, at the rate the tank had when you left.
    void CatchUp()
    {
        long last = EconomyHub.GetLong(K_UTC, EconomyHub.NowUtc);
        float hours = Mathf.Clamp((EconomyHub.NowUtc - last) / 3600f, 0f, 24f * 14f);
        Stored = Mathf.Min(Cap, Stored + PlayerPrefs.GetFloat(K_RATE, RatePerHour) * hours);
        EconomyHub.SetLong(K_UTC, EconomyHub.NowUtc);
    }

    void Persist()
    {
        PlayerPrefs.SetFloat(K_SHELLS, Stored);
        PlayerPrefs.SetFloat(K_RATE, RatePerHour);
        EconomyHub.SetLong(K_UTC, EconomyHub.NowUtc);
        PlayerPrefs.Save();
    }

    public static float RarityBonus(FishRarity r)
        => r == FishRarity.Uncommon ? 1.25f : r == FishRarity.Rare ? 1.6f : r == FishRarity.UltraRare ? 2.2f : r == FishRarity.Special ? 3f : 1f;

    // 0.5 (hungry, stressed, wary) .. 1 (fed, calm, trusting)
    public static float Mood(FishState s)
    {
        if (s == null) return 0.5f;
        float m = (10f - s.hunger) / 10f * 0.4f + (10f - s.stress) / 10f * 0.4f + s.trust / 10f * 0.2f;
        return 0.5f + 0.5f * Mathf.Clamp01(m);
    }

    public float RateFor(FishController f)
    {
        if (f == null || f.State == null) return 0f;
        var identity = f.GetComponent<FishIdentity>();
        if (identity == null || !identity.IsPersistent) return 0f;
        var genes = f.GetComponent<FishGeneticsComponent>()?.Export();
        float rarity = genes != null && genes.IsValid ? RarityBonus(genes.rarity) : 1f;
        return shellsPerFishHour * rarity * Mood(f.State) * (1f + 0.05f * (FishLevels.Level(f) - 1));
    }

    public float CurrentRate()
    {
        float r = 0f;
        foreach (var f in FishController.All) r += RateFor(f);
        return r;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (!loaded) return;
        if (!Placed && potRoot != null && Time.timeSinceLevelLoad > 0.4f) Place();
        rateT -= dt;
        if (rateT <= 0f) { rateT = 2f; RatePerHour = CurrentRate(); }
        Stored = Mathf.Min(Cap, Stored + RatePerHour * dt / 3600f);
        saveT -= dt;
        if (saveT <= 0f) { saveT = 15f; Persist(); }
        Refresh();
        // a soft glow and a little hop when there's a good handful waiting
        bool ready = Stored >= 10f;
        bob += dt;
        var c = glow.color; c.a = ready ? 0.55f + 0.35f * Mathf.Sin(bob * 2.4f) : 0f; glow.color = c;
    }

    void Refresh()
    {
        int lvl = Stored < 1f ? 0 : Stored < Cap * 0.5f ? 1 : 2;
        if (lvl == shown) return;
        shown = lvl;
        pot.sprite = EconomyHub.Art("pot_" + lvl);
    }

    public static bool TryTap(Vector2 world)
    {
        var p = Instance;
        if (p == null || !p.Placed || !EconomyHub.Hit(p.pot, world, 0.2f)) return false;
        int n = Mathf.FloorToInt(p.Stored);
        if (n <= 0)
        {
            AudioManager.Instance?.PlayBubble();
            TaskToast.Show("THE TIDE POT IS FILLING UP...");
            return true;
        }
        p.Stored -= n;
        p.shown = -1;
        p.Refresh();
        p.Persist();
        Rewards.Shells(n, (Vector2)p.pot.transform.position + Vector2.up * 1.1f);
        AudioManager.Instance?.PlayCoins();
        return true;
    }
}
