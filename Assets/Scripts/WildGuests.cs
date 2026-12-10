using System;
using System.Collections.Generic;
using UnityEngine;

// WILD GUESTS: rare creatures that are never sold. Each one LIKES a few things about a tank (lights,
// plants, toys, how busy it is...). When everything it likes is true, now and then it comes to VISIT:
// it swims in, stays a couple of minutes, and leaves a gift if you tap it. After VISITS_TO_STAY visits
// it MOVES IN and lives in the tank for good - though it hides away while the tank isn't to its liking.
// The TIDE GUESTBOOK (GuestbookUI, in the corner bubble) shows who you've met, their riddle-hints and a
// checklist of what each one likes. Visits wait their turn with the tank's other special events (TankEvents).
//
// ADDING A GUEST: draw it in guests_art.py, add a line to GUESTS below, give it a movement style in
// GuestActor (or reuse one), run the art script, then FINPALS > Import Guests.
// Added by EconomyHub (tank only). Saved in pf_guests_v1.
public class WildGuests : MonoBehaviour
{
    public enum Style { SandShuffle, SquidJet, Glide, Serpent, Starwhale, Phoenix }

    public class Like
    {
        public readonly string text; readonly Func<bool> test;
        public Like(string text, Func<bool> test) { this.text = text; this.test = test; }
        public bool Ok { get { try { return test(); } catch { return false; } } }
    }

    public class Guest
    {
        public string id, name, riddle, blurb, art, portrait;
        public int frames; public float fps; public Style style;
        public bool legendary;                                   // the big show-stoppers: bigger gifts, the whole tank reacts
        public Like[] likes;
        public Sprite Frame(int i) => Resources.Load<Sprite>("Guests/" + art + "_" + i);
        public Sprite Portrait => portrait != null ? Resources.Load<Sprite>("Guests/" + portrait) : Frame(0);
        public int LikesMet { get { int n = 0; foreach (var l in likes) if (l.Ok) n++; return n; } }
        public bool Happy => LikesMet == likes.Length;
    }

    public const int VISITS_TO_STAY = 3;
    public const float FLOOR_Y = -4.06f;

    public static readonly Guest[] GUESTS =
    {
        new Guest {
            id = "dragonet", name = "MANDARIN DRAGONET", art = "dragonet", frames = 4, fps = 7, style = Style.SandShuffle,
            riddle = "SOMETHING SMALL AND VERY COLOURFUL WAS SEEN PEEKING AT YOUR TANK. IT LOOKED SHY...",
            blurb = "A SHY LITTLE RAINBOW. IT SHUFFLES ALONG THE SAND ON ITS FINS LIKE TINY FEET.",
            likes = new[] {
                new Like("3 OR MORE DECORATIONS TO HIDE BEHIND", () => DecorCount() >= 3),
                new Like("A LIVING PLANT FROM OLIVE", () => GrowingPlant.All.Count > 0),
                new Like("DAYTIME, LIGHTS ON", () => !TankAlive.Night),
            } },
        new Guest {
            id = "squid", name = "FIREFLY SQUID", art = "squid", frames = 4, fps = 8, style = Style.SquidJet,
            riddle = "TINY BLUE LIGHTS WERE SEEN BLINKING IN THE DARK NEAR YOUR TANK...",
            blurb = "A POCKET-SIZED SQUID COVERED IN TWINKLING BLUE LIGHTS. IT ONLY COMES OUT IN THE DARK.",
            likes = new[] {
                new Like("NIGHT TIME OR LIGHTS OFF", () => TankAlive.Night),
                new Like("SOMETHING IN THE TANK THAT GLOWS", Glowy),
                new Like("A QUIET TANK: 10 FISH OR FEWER", () => FishCount() <= 10),
            } },
        new Guest {
            id = "manta", name = "BABY MANTA RAY", art = "manta", frames = 6, fps = 5, style = Style.Glide,
            riddle = "A BIG FRIENDLY SHADOW KEEPS SWOOPING PAST. IT SEEMS TO LOVE OPEN WATER AND GAMES.",
            blurb = "A BABY MANTA THAT LOVES TO PLAY. TAP IT AND IT DOES A LOOP-THE-LOOP!",
            likes = new[] {
                new Like("A TOY TO PLAY WITH", () => FishToy.All.Count > 0),
                new Like("ROOM TO GLIDE: 12 FISH OR FEWER", () => FishCount() <= 12),
                new Like("DAYTIME, LIGHTS ON", () => !TankAlive.Night),
            } },

        // ---- LEGENDARY guests: they need residents, treasures and rare decorations, and the whole tank goes wild
        new Guest {
            id = "serpent", name = "PRISM SERPENT", art = "serpent", portrait = "serpent_portrait", frames = 4, fps = 6, style = Style.Serpent, legendary = true,
            riddle = "A RAINBOW WAS SEEN RIPPLING THROUGH THE WAVES... IT ONLY VISITS TRUE FRIENDS OF THE SEA.",
            blurb = "A SEA DRAGON MADE OF RAINBOWS. TAP IT AND IT BURSTS INTO PRISM LIGHT!",
            likes = new[] {
                new Like("SOMETHING FROM OLIVE'S TIDAL TAB", () => HasDecor("mermaid", "whirlpool", "storm_clam")),
                new Like("SOMETHING IN THE TANK THAT GLOWS", Glowy),
                new Like("MEET 3 OTHER WILD GUESTS", () => MetOthers("serpent") >= 3),
            } },
        new Guest {
            id = "starwhale", name = "STARWHALE", art = "starwhale", frames = 4, fps = 2.5f, style = Style.Starwhale, legendary = true,
            riddle = "ON DARK NIGHTS A SONG DRIFTS DOWN FROM THE STARS. SOMETHING VAST IS LISTENING FOR TREASURE...",
            blurb = "A WHALE MADE OF NIGHT SKY. WHEN IT SINGS, SHOOTING STARS FALL INTO YOUR TANK.",
            likes = new[] {
                new Like("NIGHT TIME OR LIGHTS OFF", () => TankAlive.Night),
                new Like("A WILD GUEST WHO LIVES HERE", () => ResidentsOther("starwhale") >= 1),
                new Like("10+ TREASURES IN YOUR SATCHEL", () => Satchel.FoundCount >= 10),
            } },
        new Guest {
            id = "phoenix", name = "SUNFIRE PHOENIX KOI", art = "koi", frames = 4, fps = 8, style = Style.Phoenix, legendary = true,
            riddle = "THE WATER GETS WARM AND EMBERS DANCE... A FIERY LEGEND IS LOOKING FOR A VOLCANO.",
            blurb = "A KOI WREATHED IN SUNFIRE. EVERY SO OFTEN IT RISES IN A BURST OF FIREWORKS!",
            likes = new[] {
                new Like("DAYTIME, LIGHTS ON", () => !TankAlive.Night),
                new Like("A VOLCANO IN YOUR TANK", () => HasDecor("volcano")),
                new Like("2 WILD GUESTS LIVE HERE", () => ResidentsOther("phoenix") >= 2),
            } },
    };

    public static Guest Get(string id) { foreach (var g in GUESTS) if (g.id == id) return g; return null; }

    // ---------------------------------------------------------------- what the tank has
    static readonly string[] GLOWY = { "crystal_kelp", "glow_mushrooms", "lantern_shell", "moonflower", "olive_kelp", "abysslantern", "crystal" };

    static int DecorCount()
    {
        int n = 0;
        foreach (var d in FindObjectsByType<Decoration>(FindObjectsSortMode.None)) if (d.isActiveAndEnabled) n++;
        return n;
    }
    static bool Glowy()
    {
        foreach (var d in FindObjectsByType<Decoration>(FindObjectsSortMode.None))
            if (d.isActiveAndEnabled && Array.IndexOf(GLOWY, d.id) >= 0) return true;
        return false;
    }
    static bool HasDecor(params string[] ids)
    {
        foreach (var d in FindObjectsByType<Decoration>(FindObjectsSortMode.None))
            if (d.isActiveAndEnabled && Array.IndexOf(ids, d.id) >= 0) return true;
        return false;
    }
    static int MetOthers(string self) { int n = 0; foreach (var g in GUESTS) if (g.id != self && Info(g.id).met) n++; return n; }
    static int ResidentsOther(string self) { int n = 0; foreach (var g in GUESTS) if (g.id != self && Info(g.id).resident) n++; return n; }
    static int FishCount()
    {
        int n = 0;
        foreach (var f in FishController.All) if (f != null && f.isActiveAndEnabled) n++;
        return n;
    }

    // ---------------------------------------------------------------- saved state
    [Serializable] public class Entry { public string id; public int visits; public bool met, resident, seen; public long firstMet, next; }
    [Serializable] class Store { public List<Entry> list = new List<Entry>(); }
    const string KEY = "pf_guests_v1";
    static Store store;
    public static event Action Changed;

    static Store S
    {
        get
        {
            if (store != null) return store;
            try { store = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(KEY, "")); } catch { store = null; }
            if (store == null) store = new Store();
            return store;
        }
    }
    static void Save() { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(S)); PlayerPrefs.Save(); Changed?.Invoke(); }

    public static Entry Info(string id)
    {
        foreach (var e in S.list) if (e.id == id) return e;
        var n = new Entry { id = id };
        S.list.Add(n);
        return n;
    }
    public static int MetCount { get { int n = 0; foreach (var g in GUESTS) if (Info(g.id).met) n++; return n; } }
    public static int ResidentCount { get { int n = 0; foreach (var g in GUESTS) if (Info(g.id).resident) n++; return n; } }
    public static bool AnyNew { get { foreach (var g in GUESTS) { var e = Info(g.id); if (e.met && !e.seen) return true; } return false; } }
    public static void MarkSeen(string id) { var e = Info(id); if (e.met && !e.seen) { e.seen = true; Save(); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { store = null; instance = null; Changed = null; }

    // ---------------------------------------------------------------- the visits
    [Header("How often the tank is checked (seconds)")]
    public float checkEvery = 20f;
    [Range(0f, 1f)] public float visitChance = 0.45f;
    public Vector2 stayFor = new Vector2(100f, 160f);       // seconds a visit lasts
    public Vector2 nextVisitMinutes = new Vector2(5f, 9f);  // before the same guest can come again
    public Vector2Int giftShells = new Vector2Int(8, 15);

    static WildGuests instance;
    readonly Dictionary<string, GuestActor> actors = new Dictionary<string, GuestActor>();
    float checkT = 8f;

    public static bool Busy
    {
        get
        {
            if (instance == null) return false;
            foreach (var a in instance.actors.Values) if (a != null && a.visiting) return true;
            return false;
        }
    }

    void Awake() { instance = this; }
    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        if (EconomyHub.TankBusy) return;
        checkT -= Time.deltaTime;
        if (checkT > 0f) return;
        checkT = checkEvery * UnityEngine.Random.Range(0.8f, 1.2f);
        Check();
    }

    void Check()
    {
        // residents come out when the tank suits them and hide away when it doesn't
        foreach (var g in GUESTS)
        {
            var e = Info(g.id);
            if (!e.resident) continue;
            actors.TryGetValue(g.id, out var a);
            bool happy = g.Happy;
            if (happy && a == null) actors[g.id] = Spawn(g, false);
            else if (!happy && a != null && !a.leaving) a.Leave();
        }

        // one visitor at a time, only when the tank is quiet
        if (Busy) return;
        long now = EconomyHub.NowUtc;
        var ready = new List<Guest>();
        foreach (var g in GUESTS)
        {
            var e = Info(g.id);
            if (!e.resident && now >= e.next && g.Happy && !actors.ContainsKey(g.id)) ready.Add(g);
        }
        if (ready.Count == 0) return;
        if (UnityEngine.Random.value > visitChance) return;
        if (!TankEvents.CanStart) { checkT = TankEvents.Retry; return; }
        Visit(ready[UnityEngine.Random.Range(0, ready.Count)]);
    }

    void Visit(Guest g)
    {
        var e = Info(g.id);
        bool first = !e.met;
        e.met = true;
        if (first) { e.firstMet = EconomyHub.NowUtc; e.seen = false; }
        e.visits++;
        e.next = EconomyHub.NowUtc + (long)(UnityEngine.Random.Range(nextVisitMinutes.x, nextVisitMinutes.y) * 60f);
        Save();
        var a = Spawn(g, true);
        a.stay = UnityEngine.Random.Range(stayFor.x, stayFor.y);
        actors[g.id] = a;
        TankEvents.Started();
        TaskToast.Show(g.legendary ? (first ? "A LEGENDARY GUEST: " + g.name + "!" : g.name + " IS HERE!")
                                   : first ? "A WILD GUEST: " + g.name + "!" : g.name + " IS VISITING!", "guestbook");
    }

    GuestActor Spawn(Guest g, bool visiting)
    {
        var go = new GameObject("Guest_" + g.id);
        go.transform.SetParent(transform, false);
        var a = go.AddComponent<GuestActor>();
        a.Init(g, visiting, this);
        return a;
    }

    // called by the actor when its visit time is up: either it leaves, or (enough visits) it moves in
    internal void VisitOver(GuestActor a)
    {
        var e = Info(a.guest.id);
        if (e.visits >= VISITS_TO_STAY && !e.resident)
        {
            e.resident = true;
            Save();
            a.visiting = false;                                  // stays, as a resident now
            AudioManager.Instance?.PlaySparkle();
            for (int i = 0; i < 6; i++)
                Heart.Spawn((Vector2)a.transform.position + UnityEngine.Random.insideUnitCircle * 0.5f, 0.8f);
            int pearls = a.guest.legendary ? 10 : 3;
            Rewards.Pearls(pearls, (Vector2)a.transform.position + Vector2.up * 0.6f);
            EconomyDialog.Show("IT MOVED IN!",
                "YOUR " + a.guest.name + " LOVES YOUR TANK SO MUCH IT'S STAYING FOR GOOD. KEEP THE TANK THE WAY IT LIKES AND IT'LL ALWAYS BE AROUND.",
                new EconomyDialog.Reward(0, pearls), "YAY!", null);
            return;
        }
        a.Leave();
    }

    internal void Gone(GuestActor a)
    {
        if (a != null && actors.TryGetValue(a.guest.id, out var cur) && cur == a) actors.Remove(a.guest.id);
    }

    internal void Gift(GuestActor a)
    {
        Vector2 at = (Vector2)a.transform.position + Vector2.up * 0.6f;
        Rewards.Shells(UnityEngine.Random.Range(giftShells.x, giftShells.y + 1) * (a.guest.legendary ? 2 : 1), at);
        if (a.guest.legendary) Rewards.Pearls(2, at + Vector2.up * 0.35f);
        AudioManager.Instance?.PlaySparkle();
        int left = VISITS_TO_STAY - Info(a.guest.id).visits;
        TaskToast.Show(left > 0 ? "THANKS! " + left + " MORE VISIT" + (left == 1 ? "" : "S") + " AND IT MAY STAY" : "YOUR GUEST LEFT YOU A GIFT!", "guestbook");
    }

    public static bool TryTap(Vector2 world)
    {
        if (instance == null) return false;
        foreach (var a in instance.actors.Values)
            if (a != null && !a.leaving && a.Hit(world)) { a.Tapped(); return true; }
        return false;
    }

    // ---------------------------------------------------------------- testing
    [ContextMenu("Test: send a visitor now (ignores likes)")]
    public void TestVisit() => TestVisit(null);
    public void TestVisit(string id)
    {
        var g = id != null ? Get(id) : GUESTS[UnityEngine.Random.Range(0, GUESTS.Length)];
        if (g == null || actors.ContainsKey(g.id)) return;
        Visit(g);
    }
#if UNITY_EDITOR
    public static void TestReset() { store = new Store(); Save(); }
#endif
}

// One guest swimming in the tank. Pixel-snapped positions; frames step at the guest's fps.
public class GuestActor : MonoBehaviour
{
    public WildGuests.Guest guest;
    public bool visiting, leaving;
    public float stay;

    WildGuests owner;
    internal SpriteRenderer sr;
    SpriteRenderer lights, glow;
    internal Sprite[] frames; Sprite[] lightFrames;
    internal Vector2 pos, target;
    internal float dir = 1f, t, speed;
    internal int frame;
    float frameT, wait, lightT, jet = -1f, loop = -1f;
    EpicGuest driver;
    bool gifted;
    static Material addMat;

    public void Init(WildGuests.Guest g, bool visiting, WildGuests owner)
    {
        guest = g; this.visiting = visiting; this.owner = owner;
        frames = new Sprite[g.frames];
        for (int i = 0; i < g.frames; i++) frames[i] = g.Frame(i);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 4;
        sr.sprite = frames[0];

        if (g.style == WildGuests.Style.SquidJet)
        {
            if (addMat == null)
            {
                var chest = Resources.Load<GameObject>("CareItems/SatchelChest");
                var gl = chest != null ? chest.transform.Find("Glow") : null;
                if (gl != null) addMat = gl.GetComponent<SpriteRenderer>().sharedMaterial;
            }
            glow = Child("Glow", Resources.Load<Sprite>("Guests/squid_glow"), 3);
            lights = Child("Lights", null, 5);
            lightFrames = new[] { Resources.Load<Sprite>("Guests/squid_lights_0"), Resources.Load<Sprite>("Guests/squid_lights_1") };
            if (addMat != null) { glow.sharedMaterial = addMat; lights.sharedMaterial = addMat; }
        }

        switch (g.style)
        {
            case WildGuests.Style.Serpent: driver = gameObject.AddComponent<SerpentGuest>(); break;
            case WildGuests.Style.Starwhale: driver = gameObject.AddComponent<StarwhaleGuest>(); break;
            case WildGuests.Style.Phoenix: driver = gameObject.AddComponent<PhoenixGuest>(); break;
        }
        if (driver != null) driver.Build(this);

        // enter from just outside the side of the view you're looking at
        var view = TankSpace.View;
        dir = UnityEngine.Random.value < 0.5f ? 1f : -1f;
        float w = sr.bounds.extents.x + 0.4f;
        pos = new Vector2(dir > 0 ? view.xMin - w : view.xMax + w, HomeY());
        target = new Vector2(Mathf.Lerp(view.xMin, view.xMax, UnityEngine.Random.Range(0.25f, 0.75f)), HomeY());
        speed = Speed;
        if (driver != null) driver.Entered();
        Place();
    }

    SpriteRenderer Child(string name, Sprite s, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerName = "Default"; r.sortingOrder = order; r.sprite = s;
        return r;
    }

    float Speed => guest.style == WildGuests.Style.SandShuffle ? 0.55f : guest.style == WildGuests.Style.Glide ? 0.9f : 0.5f;

    internal float HomeY()
    {
        if (driver != null) return driver.HomeY();
        switch (guest.style)
        {
            case WildGuests.Style.SandShuffle: return WildGuests.FLOOR_Y + sr.bounds.extents.y - 2f / 32f;
            case WildGuests.Style.SquidJet: return UnityEngine.Random.Range(-0.6f, 2.4f);
            default: return UnityEngine.Random.Range(0.2f, TankSpace.Top - 1.4f);
        }
    }

    internal Vector2 NewTarget()
    {
        float lo = TankSpace.Left + 1.2f, hi = TankSpace.Right - 1.2f;
        float x = Mathf.Clamp(pos.x + UnityEngine.Random.Range(2.5f, 6f) * (UnityEngine.Random.value < 0.5f ? -1 : 1), lo, hi);
        return new Vector2(x, HomeY());
    }

    public void Leave()
    {
        leaving = true; visiting = false;
        var view = TankSpace.View;
        float w = sr.bounds.extents.x + 0.6f + (driver != null ? driver.ExitMargin : 0f);
        bool right = pos.x > view.center.x;
        target = new Vector2(right ? Mathf.Max(view.xMax, TankSpace.Right) + w : Mathf.Min(view.xMin, TankSpace.Left) - w, pos.y);
        if (guest.style == WildGuests.Style.SandShuffle) speed = 1.1f;
    }

    public bool Hit(Vector2 world)
    {
        var b = sr.bounds; b.Expand(0.35f);
        return b.Contains(new Vector3(world.x, world.y, b.center.z));
    }

    public void Tapped()
    {
        Heart.Spawn(pos + Vector2.up * (sr.bounds.extents.y + 0.2f), 0.7f);
        AudioManager.Instance?.PlayButton();
        if (guest.style == WildGuests.Style.Glide && loop < 0f) loop = 0f;                 // loop-the-loop!
        if (guest.style == WildGuests.Style.SquidJet) lightT = -1.2f;                      // a bright flash
        if (guest.style == WildGuests.Style.SandShuffle) { wait = 0f; jet = 0f; }          // a happy hop
        if (driver != null) driver.Tap();
        if (visiting && !gifted) { gifted = true; owner.Gift(this); }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        if (visiting && !leaving)
        {
            stay -= dt;
            if (stay <= 0f) { owner.VisitOver(this); }
        }

        if (driver != null) driver.Tick(dt);
        else switch (guest.style)
        {
            case WildGuests.Style.SandShuffle: Shuffle(dt); break;
            case WildGuests.Style.SquidJet: Squid(dt); break;
            default: Glide(dt); break;
        }
        Place();

        if (leaving && Mathf.Abs(pos.x - target.x) < (driver != null ? 0.4f : 0.1f))
        {
            owner.Gone(this);
            Destroy(gameObject);
        }
    }

    void Face(float dx) { if (Mathf.Abs(dx) > 0.01f) dir = Mathf.Sign(dx); }

    // the dragonet: little shuffles along the sand, pauses to look around, a hop when tapped
    void Shuffle(float dt)
    {
        float hop = 0f;
        if (jet >= 0f) { jet += dt; hop = Mathf.Sin(Mathf.Min(1f, jet / 0.45f) * Mathf.PI) * 0.35f; if (jet > 0.45f) jet = -1f; }
        if (wait > 0f && !leaving) { wait -= dt; frame = 0; pos.y = target.y + hop; return; }
        float dx = target.x - pos.x;
        Face(dx);
        float step = speed * dt;
        if (Mathf.Abs(dx) <= step)
        {
            pos.x = target.x;
            if (!leaving) { wait = UnityEngine.Random.Range(1.2f, 3.5f); target = NewTarget(); }
        }
        else pos.x += Mathf.Sign(dx) * step;
        pos.y = target.y + hop;
        Animate(dt, guest.fps);
    }

    // the squid: hangs in the water, then a quick jet (arms snap shut) and a coast; lights twinkle
    void Squid(float dt)
    {
        float dx = target.x - pos.x;
        if (jet < 0f && (wait -= dt) <= 0f) { jet = 0f; Face(dx); }
        float surge = 0f;
        if (jet >= 0f)
        {
            jet += dt;
            frame = jet < 0.12f ? 2 : jet < 0.24f ? 1 : jet < 0.5f ? 0 : 3;
            surge = Mathf.Max(0f, 1f - jet / 1.2f) * 1.6f;
            if (jet > 1.2f) { jet = -1f; wait = UnityEngine.Random.Range(0.6f, 1.8f); frame = 0; }
        }
        pos.x += dir * surge * dt * (leaving ? 2f : 1f);
        pos.y = Mathf.MoveTowards(pos.y, target.y, 0.25f * dt) + Mathf.Sin(t * 1.3f) * 0.002f;
        if (!leaving && Mathf.Abs(dx) < 0.4f) target = NewTarget();
        if (leaving) Face(target.x - pos.x);

        // twinkle: the two blink patterns swap; a tap makes it flash bright for a moment
        lightT += dt;
        bool flash = lightT < 0f;
        lights.sprite = lightFrames[((int)(Mathf.Max(0f, lightT) / 0.55f)) % 2];
        float pulse = flash ? 1f : 0.8f + Mathf.Sin(t * 2.4f) * 0.2f;
        lights.color = new Color(1, 1, 1, Mathf.Clamp01(pulse + 0.25f));
        glow.color = new Color(1, 1, 1, flash ? 1f : 0.7f + Mathf.Sin(t * 2.4f) * 0.15f);
    }

    // the manta: long easy wingbeats, a gentle rise and fall, a loop-the-loop when tapped
    void Glide(float dt)
    {
        if (loop >= 0f)
        {
            loop += dt;
            float a = loop / 1.6f * Mathf.PI * 2f;                         // forward, up, back over, down: a full loop
            pos += new Vector2(Mathf.Cos(a) * dir, Mathf.Sin(a)) * (Mathf.PI * 2f * 0.55f / 1.6f * dt);
            Animate(dt, guest.fps * 2.2f);
            if (loop > 1.6f) loop = -1f;
            return;
        }
        float dx = target.x - pos.x;
        Face(dx);
        float step = speed * dt;
        if (Mathf.Abs(dx) <= step) { pos.x = target.x; if (!leaving) target = NewTarget(); }
        else pos.x += Mathf.Sign(dx) * step;
        pos.y = Mathf.MoveTowards(pos.y, target.y + Mathf.Sin(t * 0.7f) * 0.35f, 0.4f * dt);
        Animate(dt, guest.fps);
    }

    internal void Animate(float dt, float fps)
    {
        frameT += dt * fps;
        if (frameT >= 1f) { frameT -= 1f; frame = (frame + 1) % frames.Length; }
    }

    void Place()
    {
        if (frames[frame] != null) sr.sprite = frames[frame];
        bool flip = guest.style != WildGuests.Style.Glide && dir < 0;     // the manta faces you: no flip
        if (driver != null) driver.Placed(flip);
        sr.flipX = flip;
        if (lights != null) lights.flipX = flip;
        if (glow != null) glow.flipX = flip;
        transform.position = new Vector3(Px.Snap(pos.x), Px.Snap(pos.y), 0f);
    }
}
