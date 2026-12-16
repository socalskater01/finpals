using System;
using System.Collections.Generic;
using UnityEngine;

// EXPEDITIONS, part 2 - the things that keep a diver coming back (see Dives, Satchel):
//
//   DiveEvent    THE DEEP EVENT: each week (Monday to Monday, UTC) one of three glowing night places
//                is open to every explorer - GLOWSHROOM GROTTO, SPIRIT POND or CRYSTAL FALLS - with its
//                own satchel page (4 finds), one extra find per dive while it's the event, and an
//                exclusive SOUVENIR for filling its page.
//   DiveChart    THE EXPLORER'S MAP: every expedition charts the place it went. Chart a place fully and
//                the fog lifts; chart the right places and a HIDDEN ENTRANCE shows up - tap it to open
//                that event place for good (Kelp + Twilight -> Grotto, Abyss -> Spirit Pond, Trench -> Falls).
//   Encounters   RARE ENCOUNTERS: now and then a diver meets something special (one per place - the
//                Kelp Wisps, the Jelly Queen, the Lantern Whale...). Always the same reward: +5 pearls,
//                a special postcard, and the fish SPARKLES in the tank for a day. Never more than 15
//                expeditions in a row without one.
//   Postcards    every expedition sends a POSTCARD of where the fish went (album on the EXPEDITIONS screen).
//   Souvenirs    some finds come home as a decoration for the tank too (message bottle, glow coral,
//                abyss crystal, ship's bell, fallen star, angler lure) plus the three event souvenirs.
//   DiveSparkle  the day-long sparkle on a fish that had an encounter.
// Keys: pf_dive_chart_v1, pf_dive_secrets_v1, pf_dive_enc_v1, pf_postcards_v1, pf_souvenir_pending.

// ================================================================================== the weekly event
public static class DiveEvent
{
    public static readonly int[] Zones = { Dives.GROTTO, Dives.SPIRIT, Dives.FALLS };
    // UTC day 0 (1 Jan 1970) was a Thursday: +3 makes each week start on a Monday
    public static long Week => (EconomyHub.NowUtc / 86400 + 3) / 7;
    public static int Current => Zones[(int)(Week % Zones.Length)];
    public static long EndsAt => ((Week + 1) * 7 - 3) * 86400;
    public static string TimeLeft
    {
        get
        {
            long s = Math.Max(0, EndsAt - EconomyHub.NowUtc);
            long d = s / 86400, h = (s % 86400) / 3600, m = (s % 3600) / 60;
            return d > 0 ? d + "D " + h + "H" : h > 0 ? h + "H " + m + "M" : m + "M";
        }
    }
}

// ================================================================================== the explorer's map
public static class DiveChart
{
    // expeditions it takes to chart each place
    public static readonly int[] Need = { 3, 3, 3, 3, 1, 2, 2, 2 };
    // what has to be charted before each event place's hidden entrance shows up
    static readonly int[][] SecretNeeds = { null, null, null, null, null,
        new[] { Dives.KELP, Dives.TWILIGHT }, new[] { Dives.ABYSS }, new[] { Dives.TRENCH } };
    public const int SECRET_PEARLS = 10;
    // THE CHART (ExplorerMapUI): where each place sits on Resources/Dive/treasure_map.png (UI px, 840x480;
    // matches treasure_map_art.SPOTS), home (your tank) and the dotted routes between them (-1 = home).
    // ADDING A PLACE: a new zone in Dives (name/minutes/xp/finds arrays + ZONES), its spot + a route here,
    // its picture in treasure_map_art.py (map_spot_<zone>), and its Need above.
    public static readonly Vector2 Home = new Vector2(78, 70);
    public static readonly Vector2[] Spots = { new Vector2(190, 120), new Vector2(330, 190), new Vector2(430, 330), new Vector2(668, 404),
        new Vector2(540, 110), new Vector2(170, 330), new Vector2(590, 250), new Vector2(750, 196) };
    public static readonly int[,] Routes = { { -1, 0 }, { 0, 1 }, { 0, 5 }, { 1, 4 }, { 1, 2 }, { 2, 6 }, { 6, 7 }, { 2, 3 }, { 4, 7 } };
    public static readonly Color[] Glow = { new Color(0.45f, 1f, 0.8f), new Color(1f, 0.5f, 0.85f), new Color(0.45f, 1f, 0.9f), new Color(1f, 0.6f, 0.35f),
        new Color(1f, 0.85f, 0.4f), new Color(0.55f, 0.7f, 1f), new Color(0.75f, 1f, 0.8f), new Color(0.5f, 0.9f, 1f) };

    const string K = "pf_dive_chart_v1", K_SECRET = "pf_dive_secrets_v1";
    static int[] n;
    static List<int> open;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { n = null; open = null; Changed = null; }

    static int[] N
    {
        get
        {
            if (n != null) return n;
            n = new int[Dives.ZONES];
            string s = PlayerPrefs.GetString(K, "");
            if (s.Length == 0)
            {
                // first time: explorers who already found things somewhere have charted it that much
                for (int z = 0; z < Dives.ZONES; z++) n[z] = Mathf.Min(Need[z], Satchel.FoundIn(z));
                Save();
            }
            else
            {
                var parts = s.Split(',');
                for (int z = 0; z < Dives.ZONES && z < parts.Length; z++) int.TryParse(parts[z], out n[z]);
            }
            return n;
        }
    }
    static List<int> Open
    {
        get
        {
            if (open != null) return open;
            open = new List<int>();
            foreach (var p in PlayerPrefs.GetString(K_SECRET, "").Split(',')) if (int.TryParse(p, out int z)) open.Add(z);
            return open;
        }
    }
    static void Save()
    {
        PlayerPrefs.SetString(K, string.Join(",", Array.ConvertAll(n, x => x.ToString())));
        if (open != null) PlayerPrefs.SetString(K_SECRET, string.Join(",", open.ConvertAll(x => x.ToString())));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static int Count(int zone) => zone >= 0 && zone < Dives.ZONES ? Mathf.Min(N[zone], Need[zone]) : 0;
    public static float Progress(int zone) => Count(zone) / (float)Need[zone];
    public static bool Done(int zone) => Count(zone) >= Need[zone];
    public static int DoneCount { get { int c = 0; for (int z = 0; z < Dives.ZONES; z++) if (Done(z)) c++; return c; } }

    public static void Charted(int zone, bool tooDeep)
    {
        if (zone < 0 || zone >= Dives.ZONES || N[zone] >= Need[zone]) return;
        N[zone]++;
        Save();
    }

    public static bool Unlocked(int zone) => Open.Contains(zone);
    public static int[] NeedsFor(int zone) => zone >= 0 && zone < SecretNeeds.Length ? SecretNeeds[zone] : null;
    public static bool SecretReady(int zone)
    {
        var need = NeedsFor(zone);
        if (need == null || Unlocked(zone)) return false;
        foreach (int z in need) if (!Done(z)) return false;
        return true;
    }
    public static bool AnySecretReady { get { foreach (int z in DiveEvent.Zones) if (SecretReady(z)) return true; return false; } }

    // tap the hidden entrance: the place opens for good (and a few pearls for finding it)
    public static bool Discover(int zone, Vector2 at)
    {
        if (!SecretReady(zone)) return false;
        Open.Add(zone);
        Save();
        Rewards.Pearls(SECRET_PEARLS, at);
        Dives.NotifyChanged();
        return true;
    }
}

// ================================================================================== rare encounters
public static class Encounters
{
    public const int PEARLS = 5, PITY = 15;
    public const long SPARKLE_SECONDS = 24 * 3600;
    public static readonly string[] Names = { "THE KELP WISPS", "THE JELLY QUEEN", "THE LANTERN WHALE", "THE ANCIENT SEA DRAGON",
        "THE GHOST CAPTAIN", "THE MUSHROOM KEEPERS", "THE BELL SPIRITS", "THE STARLIGHT KOI" };
    public static readonly string[] Lines =
    {
        "Little glowing spirits that play hide and seek in the kelp. They let it win!",
        "She wears a crown of light and she bowed to your fish. Very fancy.",
        "A whale as big as a ship, full of lights like a city at night. It sang hello.",
        "Older than the sea itself. It opened one golden eye... and smiled.",
        "A friendly ghost with a lantern, still looking after his ship. He gave a salute.",
        "Tiny spirits who look after the glowing mushrooms. They shared their snacks.",
        "They live under the old mossy bell. Ring it and they all come out to wave.",
        "A koi made of starlight, leaping up the falls. It left a sparkle behind.",
    };
    public static float Chance(int zone) => Dives.IsEvent(zone) ? 0.1f : 0.06f;

    const string K = "pf_dive_enc_v1";
    [Serializable] class Store { public int since; public List<int> seen = new List<int>(); public List<string> ids = new List<string>(); public List<long> until = new List<long>(); }
    static Store s;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s = null; }
    static Store S
    {
        get
        {
            if (s != null) return s;
            try { s = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(K, "")); } catch { s = null; }
            if (s == null) s = new Store();
            return s;
        }
    }
    static void Save() { PlayerPrefs.SetString(K, JsonUtility.ToJson(S)); PlayerPrefs.Save(); }

    public static bool DueAnyway => S.since >= PITY - 1;
    public static bool Seen(int zone) => S.seen.Contains(zone);
    public static int SeenCount => S.seen.Count;

    public static void Record(Dives.Dive d, bool met)
    {
        if (d.tooDeep && !met) { Save(); return; }               // too-deep trips don't count towards the sure one
        S.since = met ? 0 : S.since + 1;
        if (met)
        {
            if (!S.seen.Contains(d.zone)) S.seen.Add(d.zone);
            if (d.Id != null)
            {
                int i = S.ids.IndexOf(d.Id);
                long until = EconomyHub.NowUtc + SPARKLE_SECONDS;
                if (i >= 0) S.until[i] = until; else { S.ids.Add(d.Id); S.until.Add(until); }
            }
        }
        // forget sparkles that ran out
        for (int i = S.ids.Count - 1; i >= 0; i--) if (S.until[i] <= EconomyHub.NowUtc) { S.ids.RemoveAt(i); S.until.RemoveAt(i); }
        Save();
    }

    public static bool Sparkling(string fishId)
    {
        if (fishId == null) return false;
        int i = S.ids.IndexOf(fishId);
        return i >= 0 && i < S.until.Count && S.until[i] > EconomyHub.NowUtc;
    }
}

// ================================================================================== postcards
public static class Postcards
{
    [Serializable]
    public class Card { public int zone; public string fish, species; public long at; public bool enc; public int seed; }
    [Serializable] class Store { public List<Card> cards = new List<Card>(); public int unseen; }
    public const int MAX = 60;
    const string K = "pf_postcards_v1";
    static Store s;
    public static event Action Changed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s = null; Changed = null; }
    static Store S
    {
        get
        {
            if (s != null) return s;
            try { s = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(K, "")); } catch { s = null; }
            if (s == null) s = new Store();
            if (s.cards == null) s.cards = new List<Card>();
            return s;
        }
    }
    static void Save() { PlayerPrefs.SetString(K, JsonUtility.ToJson(S)); PlayerPrefs.Save(); Changed?.Invoke(); }

    public static IReadOnlyList<Card> All => S.cards;            // newest first
    public static int Unseen => Mathf.Min(S.unseen, S.cards.Count);
    public static void MarkSeen() { if (S.unseen != 0) { S.unseen = 0; Save(); } }
    public static bool Visited(int zone) => S.cards.Exists(c => c.zone == zone);
    public static Card Latest => S.cards.Count > 0 ? S.cards[0] : null;

    public static Card Add(Dives.Dive d, bool enc)
    {
        var c = new Card { zone = d.zone, fish = d.Name, species = d.fish != null ? d.fish.species : null, at = EconomyHub.NowUtc, enc = enc, seed = d.seed };
        S.cards.Insert(0, c);
        // full album: let go of the oldest everyday cards (encounter cards are kept)
        for (int i = S.cards.Count - 1; i >= 0 && S.cards.Count > MAX; i--) if (!S.cards[i].enc) S.cards.RemoveAt(i);
        S.unseen++;
        Save();
        return c;
    }

    public static Sprite Art(Card c) => c == null ? null : Resources.Load<Sprite>("Dive/postcard_" + c.zone + (c.enc ? "_enc" : ""));
}

// ================================================================================== souvenirs
public static class Souvenirs
{
    static readonly Dictionary<string, string> byFind = new Dictionary<string, string>
    {
        { "message_bottle", "bottle" }, { "glow_twig", "glow_coral" }, { "abyss_crystal", "crystal" },
        { "ship_bell", "ship_bell" }, { "fallen_star", "fallen_star" }, { "angler_lure", "angler" },
    };
    static readonly Dictionary<int, string> byPage = new Dictionary<int, string>
    {
        { Dives.GROTTO, "glowshrooms" }, { Dives.SPIRIT, "spirit_lantern" }, { Dives.FALLS, "crystal_falls" },
    };
    public static string ForFind(string findId) => findId != null && byFind.TryGetValue(findId, out var s) ? s : null;
    public static string ForPage(int zone) => byPage.TryGetValue(zone, out var s) ? s : null;
    public static string FindFor(string souvenir) { foreach (var kv in byFind) if (kv.Value == souvenir) return kv.Key; return null; }
    public static int PageFor(string souvenir) { foreach (var kv in byPage) if (kv.Value == souvenir) return kv.Key; return -1; }
    public const string PREFIX = "souvenir_";
    const string K_PENDING = "pf_souvenir_pending";

    static Decoration Item(string sv)
    {
        var dm = DecorationManager.Instance;
        return dm != null ? dm.catalog.Find(c => c != null && c.id == PREFIX + sv) : null;
    }

    // Into the tank (set down on clear sand where you're looking). Outside the tank it waits for next time.
    public static bool Give(string sv)
    {
        var dm = DecorationManager.Instance;
        var item = Item(sv);
        if (dm == null || item == null)
        {
            var p = PlayerPrefs.GetString(K_PENDING, "");
            if (!("," + p + ",").Contains("," + sv + ",")) PlayerPrefs.SetString(K_PENDING, p.Length == 0 ? sv : p + "," + sv);
            return true;
        }
        if (dm.Owned(item)) return false;
        dm.Gift(item);
        TaskToast.Show("A SOUVENIR: " + item.displayName.ToUpperInvariant() + "! IT'S IN YOUR TANK.", "satchel");
        return true;
    }

    // When the tank loads: anything waiting, and souvenirs for treasures found before souvenirs existed.
    public static void Sync()
    {
        var dm = DecorationManager.Instance;
        if (dm == null) return;
        var pending = PlayerPrefs.GetString(K_PENDING, "");
        PlayerPrefs.DeleteKey(K_PENDING);
        var all = new List<string>();
        foreach (var p in pending.Split(',')) if (p.Length > 0) all.Add(p);
        foreach (var kv in byFind) if (Satchel.Has(kv.Key)) all.Add(kv.Value);
        foreach (var kv in byPage) if (Satchel.ZoneDone(kv.Key)) all.Add(kv.Value);
        foreach (var sv in all)
        {
            var item = Item(sv);
            if (item != null && !dm.Owned(item)) dm.Gift(item);
        }
    }
}

// ================================================================================== the day-long sparkle
// On a fish that had a RARE ENCOUNTER: soft gold and aqua sparkles drift off it for 24 hours.
public class DiveSparkle : MonoBehaviour
{
    ParticleSystem motes, stars, aura;
    string id;
    float checkT = 1f;

    public static void Refresh()
    {
        foreach (var f in FishController.All)
        {
            if (f == null || !f.gameObject.activeInHierarchy) continue;
            var id = FishIdentity.EnsurePersistent(f)?.Id;
            if (Encounters.Sparkling(id) && f.GetComponent<DiveSparkle>() == null) f.gameObject.AddComponent<DiveSparkle>().id = id;
        }
    }

    void Start()
    {
        Vector2 p = transform.position;
        bool calm = GameSettings.CalmTank;
        motes = GlowFX.Make("SparkleMotes", transform, p, GlowFX.DOT, "Default", 6, 0.9f, 1.6f, 0.08f, 0.16f,
            GlowFX.GOLD, GlowFX.AQUA, calm ? 3f : 8f, 0.4f, new Vector2(0.12f, 0.25f), 0.6f, 0f, null);
        stars = GlowFX.Make("SparkleStars", transform, p, GlowFX.SPARKLE, "Default", 7, 0.5f, 0.9f, 0.16f, 0.3f,
            GlowFX.CREAM, GlowFX.AQUA, calm ? 1f : 2.6f, 0.45f, Vector2.zero, 0f, 0f, GlowFX.Twinkle);
        aura = GlowFX.Make("SparkleAura", transform, p, GlowFX.DOT, "Default", 5, 1.2f, 1.6f, 1.1f, 1.4f,
            new Color(1f, 0.85f, 0.45f, 0.07f), new Color(0.55f, 1f, 0.95f, 0.06f), 2.5f, 0f, Vector2.zero, 0f, 0f, GlowFX.Swell);
    }

    void Update()
    {
        if ((checkT -= Time.unscaledDeltaTime) > 0f) return;
        checkT = 5f;
        if (!Encounters.Sparkling(id)) { GlowFX.Release(gameObject); Destroy(this); }
    }
}

// ================================================================================== a souvenir in the tank
// Its halo breathes softly (brighter with the tank lights off) and now and then a mote of light
// drifts up off it, in its own colour. Built by FINPALS > Build Expeditions.
public class SouvenirGlow : MonoBehaviour
{
    public SpriteRenderer glow;
    public Color mote = new Color(0.6f, 0.9f, 1f);
    public Vector2 moteAt;                      // local point the motes rise from
    ParticleSystem motes;
    float t;

    void Start()
    {
        t = UnityEngine.Random.Range(0f, 10f);
        motes = GlowFX.Make("SouvenirMotes", transform, (Vector2)transform.position + moteAt, GlowFX.DOT, "Default", 4, 1.6f, 2.6f, 0.04f, 0.09f,
            mote, Color.Lerp(mote, Color.white, 0.5f), GameSettings.CalmTank ? 0.3f : 0.9f, 0.25f, new Vector2(0.05f, 0.22f), 0.4f, 0f, null);
    }

    void Update()
    {
        t += Time.deltaTime;
        if (glow == null) return;
        var env = TankEnvironment.Instance;
        bool dark = env != null && !env.LightOn;
        float a = (dark ? 0.7f : 0.38f) + (dark ? 0.2f : 0.12f) * Mathf.Sin(t * 1.6f);
        var c = glow.color; c.a = a; glow.color = c;
    }
}
