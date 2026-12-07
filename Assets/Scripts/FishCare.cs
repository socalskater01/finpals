using System.Collections.Generic;
using UnityEngine;

// CARING FOR YOUR FISH, on top of feeding and petting:
//  - REQUESTS: EVERY fish, on its own schedule, now and then shows a little picture bubble with what
//    it wants - food, a particular treat, a pet (hold to call + soothe), or playtime with a toy. What
//    it asks for follows how it feels (read-only from FishState): hungry -> food, stressed -> a pet,
//    full of energy -> play. At most MAX_BUBBLES at once (the user keeps the tank uncluttered); a fish
//    whose turn comes while the tank is full waits. Give it that within a couple of minutes for care
//    XP and a few shells; after that the fish waits a while before asking again.
//  - FAVOURITE FOODS: every fish secretly loves one of the special foods. Feed it and you find out
//    (a heart and a toast); after that it gets bonus XP every time it eats it. Shown on its card.
//  - FIN-VERSARIES: once a month, on the day of the month the fish joined your tank, it wears a
//    party hat all day; the first time you see it that day there's confetti and a gift of shells.
// Listens to FishGameplayEvents (FishFed / FishSoothed) and FishTricks - nothing in the frozen
// fish brain changes. Added by EconomyHub (tank only).
// Keys: pf_fav_<id> (1 = discovered), pf_bday_<id> (yyyyMM of the last party), pf_care_stat_requests.
public class FishCare : MonoBehaviour
{
    public static FishCare Instance { get; private set; }

    public enum Want { Food, Treat, Pet, Play }

    [Header("Requests")]
    [Tooltip("Each fish asks for something about this often (seconds, random in range). Doubled with CALM TANK.")]
    public Vector2 askEvery = new Vector2(200f, 400f);
    [Tooltip("After a fish got what it wanted it waits this long before asking again.")]
    public Vector2 askAgainAfterHappy = new Vector2(300f, 480f);
    public float requestLasts = 150f;
    const int MAX_BUBBLES = 2;          // bubbles in the tank at once
    const float MIN_SPACING = 20f;      // seconds between two new bubbles popping up
    public int requestXp = 4, requestShells = 6;
    [Header("Favourite food")]
    public int favouriteXp = 2;
    public int bloodwormXp = 3;
    [Header("Fin-versary")]
    public int birthdayShells = 25;

    class Request { public FishController fish; public Want want; public FishFood.Kind food; public float left; public SpriteRenderer bubble; public float seed; }
    readonly List<Request> requests = new List<Request>();
    readonly Dictionary<FishController, SpriteRenderer> hats = new Dictionary<FishController, SpriteRenderer>();
    float hatCheck, sinceLastAsk = 999f, checkT;
    readonly Dictionary<FishController, float> nextAsk = new Dictionary<FishController, float>();   // per fish countdown
    Sprite heart, hatSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void OnEnable() { FishGameplayEvents.Occurred += OnFishEvent; FishTricks.Played += OnPlayed; }
    void OnDisable() { FishGameplayEvents.Occurred -= OnFishEvent; FishTricks.Played -= OnPlayed; }

    void Start()
    {
        heart = Resources.Load<Sprite>("Care/req_pet");
        hatSprite = Resources.Load<Sprite>("Care/party_hat");
    }

    // ---------------------------------------------------------------- who's who
    public static string IdOf(FishController f) => FishCosmetics.IdOf(f);

    static FishController ById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var f in FishController.All) if (f != null && IdOf(f) == id) return f;
        return null;
    }

    static string NameOf(FishController f) => f != null && f.State != null ? FishDetailsUI.DisplayName(f.State.fishName).ToUpperInvariant() : "YOUR FISH";

    // ---------------------------------------------------------------- favourite foods
    // A stable pick from the fish's id: one of the special foods.
    public static FishFood.Kind Favourite(string id)
    {
        if (string.IsNullOrEmpty(id)) return FishFood.Kind.Bloodworm;
        uint h = 2166136261;
        foreach (char c in id) { h ^= c; h *= 16777619; }
        return (FishFood.Kind)(1 + (int)(h % 4));
    }
    public static FishFood.Kind Favourite(FishController f) => Favourite(IdOf(f));
    public static bool FavouriteKnown(FishController f) { var id = IdOf(f); return id != null && PlayerPrefs.GetInt("pf_fav_" + id, 0) == 1; }

    // ---------------------------------------------------------------- fin-versaries
    public static System.DateTime Joined(FishController f)
    {
        var idn = f != null ? f.GetComponent<FishIdentity>() : null;
        if (idn == null || idn.CreatedAtUnixMs <= 0) return System.DateTime.MinValue;
        return System.DateTimeOffset.FromUnixTimeMilliseconds(idn.CreatedAtUnixMs).LocalDateTime;
    }

    // Today is this fish's monthly fin-versary (and it's been in the tank at least a month)?
    public static bool IsFinversary(FishController f, out int months)
    {
        months = 0;
        var j = Joined(f);
        if (j == System.DateTime.MinValue) return false;
        var now = System.DateTime.Now;
        months = (now.Year - j.Year) * 12 + now.Month - j.Month;
        if (months < 1) return false;
        int day = Mathf.Min(j.Day, System.DateTime.DaysInMonth(now.Year, now.Month));   // 31st -> last day of short months
        return now.Day == day;
    }

    // e.g. "THE 14TH OF EACH MONTH"
    public static string FinversaryText(FishController f)
    {
        var j = Joined(f);
        if (j == System.DateTime.MinValue) return "";
        int d = j.Day;
        string th = (d % 100 >= 11 && d % 100 <= 13) ? "TH" : d % 10 == 1 ? "ST" : d % 10 == 2 ? "ND" : d % 10 == 3 ? "RD" : "TH";
        return "THE " + d + th + " OF EACH MONTH";
    }

    // ---------------------------------------------------------------- events
    void OnFishEvent(FishGameplayEvent e)
    {
        if (e.Type == FishGameplayEventType.FishFed)
        {
            var f = ById(e.SubjectFishId);
            if (f == null) return;
            var kind = FoodPellet.LastEatenFrame == Time.frameCount ? FoodPellet.LastEatenKind : FishFood.Kind.Flakes;
            Ate(f, kind);
            Fulfil(f, r => r.want == Want.Food || (r.want == Want.Treat && r.food == kind));
        }
        else if (e.Type == FishGameplayEventType.FishSoothed)
        {
            var f = ById(e.SubjectFishId);
            if (f != null) Fulfil(f, r => r.want == Want.Pet);
        }
    }

    void OnPlayed(FishController f) => Fulfil(f, r => r.want == Want.Play);

    void Ate(FishController f, FishFood.Kind kind)
    {
        if (kind == FishFood.Kind.Bloodworm) FishLevels.AddXp(f, bloodwormXp);
        if (kind == FishFood.Kind.Flakes || kind != Favourite(f)) return;
        string id = IdOf(f);
        FishLevels.AddXp(f, favouriteXp);
        CareFX.Pop(heart, Head(f) + new Vector2(0f, 0.2f), "Default", 60);
        if (PlayerPrefs.GetInt("pf_fav_" + id, 0) == 0)
        {
            PlayerPrefs.SetInt("pf_fav_" + id, 1); PlayerPrefs.Save();
            AudioManager.Instance?.PlaySparkle();
            TaskToast.Show(NameOf(f) + " LOVES " + FishFood.Names[(int)kind] + "!");
        }
    }

    // ---------------------------------------------------------------- requests
    void Update()
    {
        float dt = Time.deltaTime;
        sinceLastAsk += dt;
        Schedule(dt);
        for (int i = requests.Count - 1; i >= 0; i--)
        {
            var r = requests[i];
            r.left -= dt;
            if (r.fish == null || r.left <= 0f) { Drop(i, false); continue; }
            Place(r.bubble, r.fish, r.seed, r.left);
        }
        hatCheck -= Time.unscaledDeltaTime;
        if (hatCheck <= 0f) { hatCheck = 2f; Parties(); }
        foreach (var kv in hats) if (kv.Key != null && kv.Value != null) Place(kv.Value, kv.Key, 0f, 99f, true);
    }

    float Calm => GameSettings.CalmTank ? 2f : 1f;

    // Every fish has its own countdown. When one runs out the fish asks - unless the tank already has
    // MAX_BUBBLES, a bubble only just popped, or a menu / event is on: then it waits its turn (the most
    // overdue fish goes first).
    void Schedule(float dt)
    {
        foreach (var f in FishController.All)
            if (f != null && IdOf(f) != null && !nextAsk.ContainsKey(f))
                nextAsk[f] = Random.Range(30f, askEvery.y) * Calm;           // newcomers / first launch: spread out
        var keys = new List<FishController>(nextAsk.Keys);
        foreach (var f in keys)
        {
            if (f == null) { nextAsk.Remove(f); continue; }
            if (!requests.Exists(r => r.fish == f)) nextAsk[f] -= dt;      // a fish with a bubble up isn't counting
        }
        checkT -= dt;
        if (checkT > 0f) return;
        checkT = 1f;
        if (requests.Count >= MAX_BUBBLES || sinceLastAsk < MIN_SPACING || EconomyHub.TankBusy) return;
        FishController due = null;
        foreach (var kv in nextAsk)
            if (kv.Key != null && kv.Key.isActiveAndEnabled && kv.Value <= 0f && !requests.Exists(r => r.fish == kv.Key)
                && (due == null || kv.Value < nextAsk[due])) due = kv.Key;
        if (due == null) return;
        if (due.State != null && due.State.energy < 1.5f) { nextAsk[due] = Random.Range(60f, 120f); return; }   // too sleepy to ask
        Ask(due, null);
    }

    // What a fish asks for follows how it feels right now (read-only look at its state).
    Want PickWant(FishController f, bool treats, bool toys)
    {
        var s = f.State;
        float hunger = s != null ? s.hunger : 3f, stress = s != null ? s.stress : 1f, energy = s != null ? s.energy : 7f;
        if (hunger >= 7f) return Want.Food;                                   // really hungry: food first
        if (stress >= 7f) return Want.Pet;                                    // really stressed: comfort first
        float wFood = 1f + Mathf.Max(0f, hunger - 4f) * 1.5f;
        float wPet = 1f + Mathf.Max(0f, stress - 3f) * 1.5f;
        float wPlay = toys ? 0.5f + Mathf.Max(0f, energy - 5f) * 0.6f : 0f;
        float wTreat = treats ? (FishFood.Count(Favourite(f)) > 0 ? 1.6f : 0.8f) : 0f;
        float x = Random.value * (wFood + wPet + wPlay + wTreat);
        if ((x -= wFood) < 0f) return Want.Food;
        if ((x -= wPet) < 0f) return Want.Pet;
        if ((x -= wPlay) < 0f) return Want.Play;
        return Want.Treat;
    }

    [ContextMenu("Test: ask now")]
    public void Ask() => Ask(null, null);

    public void Ask(FishController who, Want? want)
    {
        var cands = new List<FishController>();
        foreach (var f in FishController.All)
            if (f != null && IdOf(f) != null && f.isActiveAndEnabled && !requests.Exists(r => r.fish == f)) cands.Add(f);
        if (cands.Count == 0) return;
        var fish = who != null ? who : cands[Random.Range(0, cands.Count)];
        if (requests.Exists(q => q.fish == fish)) return;
        var treats = new List<FishFood.Kind>();
        for (int k = 1; k < FishFood.KINDS; k++) if (FishFood.Count((FishFood.Kind)k) > 0) treats.Add((FishFood.Kind)k);
        bool toys = false;
        foreach (var t in FishToy.All) if (t != null && t.Ready) toys = true;
        var r = new Request { fish = fish, want = want ?? PickWant(fish, treats.Count > 0, toys), left = requestLasts, seed = Random.Range(0f, 6f) };
        if (r.want == Want.Treat)
        {
            if (treats.Count == 0) r.want = Want.Food;
            else r.food = treats.Contains(Favourite(fish)) ? Favourite(fish) : treats[Random.Range(0, treats.Count)];
        }
        if (r.want == Want.Play && !toys) r.want = Want.Pet;
        string art = r.want == Want.Food ? "req_food" : r.want == Want.Pet ? "req_pet" : r.want == Want.Play ? "req_play"
                   : r.food == FishFood.Kind.Bloodworm ? "req_worm" : r.food == FishFood.Kind.Brine ? "req_brine"
                   : r.food == FishFood.Kind.Wafer ? "req_wafer" : r.food == FishFood.Kind.Golden ? "req_golden" : "req_flakes";
        var go = new GameObject("Request bubble");
        r.bubble = go.AddComponent<SpriteRenderer>();
        r.bubble.sprite = Resources.Load<Sprite>("Care/" + art);
        r.bubble.sortingLayerName = EconomyHub.Layer; r.bubble.sortingOrder = 60;
        go.AddComponent<CrispSprite>();             // full-res overlay: keeps the bubble's fine detail
        requests.Add(r);
        sinceLastAsk = 0f;
        AudioManager.Instance?.PlayBubble();
    }

    public string RequestText(FishController f)
    {
        var r = requests.Find(q => q.fish == f);
        if (r == null) return null;
        switch (r.want)
        {
            case Want.Food: return "HUNGRY: DROP SOME FOOD";
            case Want.Pet: return "WANTS A PET: HOLD TO CALL";
            case Want.Play: return "WANTS TO PLAY WITH A TOY";
            default: return "WANTS " + FishFood.Names[(int)r.food] + " (FOOD JAR)";
        }
    }

    void Fulfil(FishController f, System.Predicate<Request> match)
    {
        int i = requests.FindIndex(r => r.fish == f && match(r));
        if (i < 0) return;
        var at = Head(f);
        Rewards.Shells(requestShells, at + Vector2.up * 0.4f);
        FishLevels.AddXp(f, requestXp);
        CareFX.Pop(heart, at + new Vector2(0f, 0.2f), "Default", 61);
        CareFX.Bits(at, 10, new[] { new Color(1f, 0.55f, 0.7f), new Color(1f, 0.85f, 0.4f), Color.white }, "Default", 61);
        AudioManager.Instance?.PlaySparkle();
        TaskToast.Show(NameOf(f) + " IS SO HAPPY!");
        PlayerPrefs.SetInt("pf_care_stat_requests", PlayerPrefs.GetInt("pf_care_stat_requests", 0) + 1);
        DailyTasks.Report("request");
        Drop(i, true);
    }

    // happy = it got what it wanted (waits longer before asking again); otherwise the bubble timed out
    void Drop(int i, bool happy)
    {
        var r = requests[i];
        if (r.bubble != null) Destroy(r.bubble.gameObject);
        requests.RemoveAt(i);
        if (r.fish != null)
            nextAsk[r.fish] = (happy ? Random.Range(askAgainAfterHappy.x, askAgainAfterHappy.y) : Random.Range(askEvery.x, askEvery.y)) * Calm;
    }

    // ---------------------------------------------------------------- party hats
    void Parties()
    {
        foreach (var f in FishController.All)
        {
            if (f == null || IdOf(f) == null) continue;
            int months;
            bool party = IsFinversary(f, out months);
            SpriteRenderer hat;
            hats.TryGetValue(f, out hat);
            if (party && hat == null)
            {
                var go = new GameObject("Party hat");
                hat = go.AddComponent<SpriteRenderer>();
                hat.sprite = hatSprite; hat.sortingLayerName = EconomyHub.Layer; hat.sortingOrder = 59;
                hats[f] = hat;
            }
            else if (!party && hat != null) { Destroy(hat.gameObject); hats.Remove(f); }
            if (!party) continue;
            string key = "pf_bday_" + IdOf(f), month = System.DateTime.Now.ToString("yyyyMM");
            if (PlayerPrefs.GetString(key, "") == month || EconomyHub.TankBusy) continue;
            PlayerPrefs.SetString(key, month); PlayerPrefs.Save();
            var at = Head(f);
            CareFX.Bits(at + Vector2.up * 0.3f, 24, new[] { new Color(1f, 0.4f, 0.5f), new Color(0.4f, 0.8f, 1f), new Color(1f, 0.9f, 0.3f), new Color(0.6f, 1f, 0.5f) }, "Default", 61, 1f);
            Rewards.Shells(birthdayShells, at + Vector2.up * 0.6f);
            AudioManager.Instance?.PlayGift();
            TaskToast.Show("HAPPY " + months + "-MONTH FIN-VERSARY, " + NameOf(f) + "!");
        }
        var gone = new List<FishController>();
        foreach (var kv in hats) if (kv.Key == null) { if (kv.Value != null) Destroy(kv.Value.gameObject); gone.Add(kv.Key); }
        foreach (var g in gone) hats.Remove(g);
    }

    // ---------------------------------------------------------------- placement over the head
    // the fish's drawn body: its 7 modular layers (inside a sorting group), or its own sprite
    bool Bounds(FishController f, out Bounds b, out int layer, out int order)
    {
        b = new Bounds(f.transform.position, Vector3.zero); layer = 0; order = 0;
        var mod = f.GetComponent<ModularFishVisual>();
        if (mod != null && !mod.UsingOriginalFallback && mod.RendererCount == 7 && mod.Layer(0) != null && mod.Layer(0).gameObject.activeInHierarchy)
        {
            bool any = false;
            for (int i = 0; i < 7; i++)
            {
                var r = mod.Layer(i);
                if (r == null || !r.enabled || r.sprite == null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var g = mod.Group;
            if (g != null) { layer = g.sortingLayerID; order = g.sortingOrder; }
            return any;
        }
        var sr = f.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return false;
        b = sr.bounds; layer = sr.sortingLayerID; order = sr.sortingOrder;
        return true;
    }

    // the top of the fish's visible pixels (its sprites have empty margins), centred over its body
    Vector2 Head(FishController f)
    {
        Bounds b; int l, o;
        if (!Bounds(f, out b, out l, out o)) return (Vector2)f.transform.position + Vector2.up * 0.4f;
        float top = float.MinValue;
        var mod = f.GetComponent<ModularFishVisual>();
        if (mod != null && !mod.UsingOriginalFallback && mod.RendererCount == 7 && mod.Layer(0) != null && mod.Layer(0).gameObject.activeInHierarchy)
        { for (int i = 0; i < 7; i++) top = Mathf.Max(top, TopOf(mod.Layer(i))); }
        else top = TopOf(f.GetComponent<SpriteRenderer>());
        if (top == float.MinValue) top = b.max.y;
        return new Vector2(b.center.x, top);
    }

    static readonly Dictionary<Sprite, float> tops = new Dictionary<Sprite, float>();
    static readonly List<Vector2> pts = new List<Vector2>();
    static float TopOf(SpriteRenderer r)
    {
        if (r == null || !r.enabled || r.sprite == null) return float.MinValue;
        float y;
        if (!tops.TryGetValue(r.sprite, out y))
        {
            y = float.MinValue;
            for (int i = 0; i < r.sprite.GetPhysicsShapeCount(); i++) { pts.Clear(); r.sprite.GetPhysicsShape(i, pts); foreach (var p in pts) y = Mathf.Max(y, p.y); }
            if (y == float.MinValue) y = r.sprite.bounds.max.y;
            tops[r.sprite] = y;
        }
        return r.transform.TransformPoint(new Vector3(0f, y, 0f)).y;
    }

    void Place(SpriteRenderer sr, FishController f, float seed, float left, bool hat = false)
    {
        if (sr == null || f == null) return;
        var h = Head(f);
        float bob = hat ? 0f : Mathf.Round(Mathf.Sin(Time.time * 2.2f + seed) * 1.5f) / 32f;
        float halfH = sr.sprite != null ? sr.sprite.rect.height * 0.5f / sr.sprite.pixelsPerUnit : 0f;   // (the Sunveil is 64 PPU)
        float lift = hat ? (sr.sprite != null ? halfH - 2f / 32f : 0.1f)
                         : (sr.sprite != null ? halfH + 2f / 32f : 0.3f);
        sr.transform.position = new Vector3(EconomyHub.Snap(h.x + (hat ? 0f : 0.15f)), EconomyHub.Snap(h.y + lift + bob), 0f);
        Bounds bb; int lay, ord;
        if (Bounds(f, out bb, out lay, out ord)) { sr.sortingLayerID = lay; sr.sortingOrder = ord + (hat ? 24 : 26); }
        var c = sr.color; c.a = left < 3f ? Mathf.Clamp01(left / 3f) : 1f; sr.color = c;
        // a fish deep in the tank is drawn smaller: so is its bubble
        float s = f.transform.lossyScale.y;
        sr.transform.localScale = Vector3.one * Mathf.Clamp(s, 0.6f, 1f);
    }
}
