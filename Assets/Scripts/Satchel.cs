using System;
using System.Collections.Generic;
using UnityEngine;

// The EXPLORER'S SATCHEL: the little treasures fish bring home from EXPEDITIONS (see Dives).
// Every expedition brings home 1-3 FINDS from its zone (Kelp 1, Twilight 1, Abyss 1-2, Trench 2,
// Shipwreck 3), rolled by rarity: common 60 · uncommon 26 · rare 10 · ultra rare 3 · mythic 0.8 ·
// tidal 0.2 (only the tiers a zone has). Curious fish and higher explorer levels find rarer things;
// a fish that went TOO DEEP only finds common / uncommon ones. Each zone's page you complete pays
// ZONE_BONUS pearls once.
// The collection is shown in SatchelUI (satchel button on the EXPEDITIONS screen, or tap the
// treasure chest in the tank).
//
// ADDING A FIND: add a line to FINDS below (id, name, zone, rarity, blurb), draw its 16x16 icon in
// satchel_art.py (same id) and run it. Order in FINDS = order on the zone's page.
// Saved in pf_satchel_v1 (JSON): what you've found, how many, who found it first and when.
public static class Satchel
{
    public class Find
    {
        public string id, name, blurb;
        public int zone;
        public FishRarity rarity;
        public Sprite Icon => Resources.Load<Sprite>("Satchel/" + id);
    }

    static Find F(string id, string name, int zone, FishRarity r, string blurb) => new Find { id = id, name = name, zone = zone, rarity = r, blurb = blurb };
    const FishRarity C = FishRarity.Normal, U = FishRarity.Uncommon, R = FishRarity.Rare, UR = FishRarity.UltraRare, M = FishRarity.Special, T = FishRarity.Tidal;

    public static readonly Find[] FINDS =
    {
        // KELP FOREST
        F("swirl_shell",    "SWIRLY SHELL",       Dives.KELP, C,  "A little shell with a swirl that goes round and round and round."),
        F("lucky_pebble",   "LUCKY PEBBLE",       Dives.KELP, C,  "Smooth as butter. Rub it for luck - it can't hurt."),
        F("message_bottle", "MESSAGE IN A BOTTLE",Dives.KELP, U,  "The note inside just says 'HELLO!' Somebody out there is friendly."),
        F("brass_button",   "BRASS BUTTON",       Dives.KELP, U,  "Popped off a sailor's coat long ago. Still shiny."),
        F("mermaid_comb",   "MERMAID'S COMB",     Dives.KELP, R,  "Pink coral with a pearl set in it. Someone's hair is very tangled now."),
        // TWILIGHT REEF
        F("sand_dollar",    "SAND DOLLAR",        Dives.TWILIGHT, C,  "Not real money. The crabs accept it anyway."),
        F("glow_twig",      "GLOW CORAL TWIG",    Dives.TWILIGHT, C,  "Its tips glow softly in the dark, like tiny night lights."),
        F("gold_coin",      "OLD GOLD COIN",      Dives.TWILIGHT, U,  "Stamped with a star. From a kingdom nobody remembers."),
        F("moon_shell",     "MOON SNAIL SHELL",   Dives.TWILIGHT, R,  "Pale and round as the full moon, with a spiral of blue."),
        F("lantern_seed",   "LANTERN SEED",       Dives.TWILIGHT, R,  "A seed that glows from inside. Plant it and... nobody knows!"),
        // THE ABYSS
        F("obsidian",       "OBSIDIAN SHARD",     Dives.ABYSS, C,  "Black glass from an old undersea volcano. Sharp! Careful."),
        F("angler_lure",    "LOST ANGLER LURE",   Dives.ABYSS, U,  "An anglerfish dropped its light. It's probably bumping into things."),
        F("old_compass",    "OLD COMPASS",        Dives.ABYSS, U,  "Points north. Or towards snacks. It's hard to tell."),
        F("abyss_crystal",  "ABYSS CRYSTAL",      Dives.ABYSS, R,  "Grown in the dark for a thousand years. Hums when you hold it."),
        F("serpent_scale",  "SEA SERPENT SCALE",  Dives.ABYSS, UR, "Big as a dinner plate and shimmering. Whatever lost it is BIG."),
        // THE TRENCH
        F("vent_stone",     "VENT STONE",         Dives.TRENCH, C,  "Still warm from the hot springs at the bottom of the sea."),
        F("pocket_watch",   "POCKET WATCH",       Dives.TRENCH, U,  "Stopped at ten past two. Tick... nope."),
        F("ammonite",       "AMMONITE FOSSIL",    Dives.TRENCH, R,  "A sea creature from the time of the dinosaurs, turned to stone."),
        F("gold_seahorse",  "GOLDEN SEAHORSE",    Dives.TRENCH, UR, "A tiny solid gold statue. It looks very proud of itself."),
        F("fallen_star",    "FALLEN STAR",        Dives.TRENCH, M,  "It fell all the way to the bottom of the sea, and it's still sleepy."),
        F("tide_heart",     "HEART OF THE TIDE",  Dives.TRENCH, T,  "The sea's own heart. You can hear the waves inside it."),
        // SUNKEN WRECK
        F("ship_bell",      "SHIP'S BELL",        Dives.WRECK, U,  "DING! The crew of the wreck would be glad it was found."),
        F("spyglass",       "CAPTAIN'S SPYGLASS", Dives.WRECK, R,  "Look through it and everything is very close and a bit blurry."),
        F("chest_key",      "TREASURE KEY",       Dives.WRECK, R,  "A golden key with a ruby on top. What does it open?"),
        F("pirate_crown",   "PIRATE QUEEN'S CROWN",Dives.WRECK, UR, "She ruled the seven seas. Now it's your fish's turn."),
        F("mermaid_locket", "MERMAID'S LOCKET",   Dives.WRECK, M,  "Opens to show a tiny painting of a mermaid. She's waving."),
        // GLOWSHROOM GROTTO (deep event)
        F("glow_spore",     "GLOW SPORE",         Dives.GROTTO, C,  "A puff of mushroom dust that glows blue. Don't sneeze!"),
        F("tiny_cap",       "TINY TOADSTOOL",     Dives.GROTTO, U,  "Small enough for a shrimp's umbrella. It glows when it rains."),
        F("moon_moss",      "MOON MOSS",          Dives.GROTTO, R,  "Soft green moss with little lights in it, like a sky full of stars."),
        F("mushroom_crown", "MUSHROOM CROWN",     Dives.GROTTO, UR, "The Mushroom Keepers made it. They said your fish could borrow it."),
        // SPIRIT POND (deep event)
        F("pond_lily",      "MOONLIT LILY",       Dives.SPIRIT, C,  "It only opens at night, and it smells like warm honey."),
        F("spirit_bell",    "LITTLE SPIRIT BELL", Dives.SPIRIT, U,  "Ring it softly and something friendly rings back."),
        F("wisp_jar",       "WISP IN A JAR",      Dives.SPIRIT, R,  "A tiny spirit that likes the jar. It waves if you wave."),
        F("ghost_lantern",  "SPIRIT LANTERN",     Dives.SPIRIT, UR, "The spirits use these to find their way home. Now yours glows too."),
        // CRYSTAL FALLS (deep event)
        F("falls_pebble",   "FALLS PEBBLE",       Dives.FALLS, C,  "Worn smooth by a waterfall. It still feels a bit wet."),
        F("bellflower",     "GLOW BELLFLOWER",    Dives.FALLS, U,  "It rings like a tiny bell when the water rushes past it."),
        F("starlight_scale","STARLIGHT SCALE",    Dives.FALLS, R,  "A scale from the Starlight Koi. It sparkles like a night sky."),
        F("falls_heart",    "HEART OF THE FALLS", Dives.FALLS, UR, "A crystal heart from behind the waterfall. It hums a little tune."),
    };

    public const int ZONE_BONUS = 25;
    public static readonly int[] ZoneOrder = { Dives.KELP, Dives.TWILIGHT, Dives.ABYSS, Dives.TRENCH, Dives.WRECK, Dives.GROTTO, Dives.SPIRIT, Dives.FALLS };
    static readonly float[] TierWeight = { 60f, 26f, 10f, 3f, 0.8f, 0.2f };     // by FishRarity

    public static Find Get(string id) => Array.Find(FINDS, f => f.id == id);
    public static List<Find> InZone(int zone) => new List<Find>(Array.FindAll(FINDS, f => f.zone == zone));

    // ---- the save ---------------------------------------------------------------------------------
    [Serializable] public class Entry { public string id, by; public int count, zone; public long at; }
    [Serializable] class Store { public List<Entry> found = new List<Entry>(); public List<string> unseen = new List<string>(); public List<int> zonesDone = new List<int>(); }
    const string KEY = "pf_satchel_v1";
    static Store s;
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s = null; Changed = null; }

    static Store S
    {
        get
        {
            if (s != null) return s;
            try { s = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(KEY, "")); } catch { s = null; }
            if (s == null) s = new Store();
            return s;
        }
    }
    static void Save() { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(S)); PlayerPrefs.Save(); Changed?.Invoke(); }

    public static Entry Info(string id) => S.found.Find(e => e.id == id);
    public static int Count(string id) { var e = Info(id); return e != null ? e.count : 0; }
    public static bool Has(string id) => Count(id) > 0;
    public static int FoundCount { get { int n = 0; foreach (var f in FINDS) if (Has(f.id)) n++; return n; } }
    public static int FoundIn(int zone) { int n = 0; foreach (var f in FINDS) if (f.zone == zone && Has(f.id)) n++; return n; }
    public static int TotalIn(int zone) => InZone(zone).Count;
    public static bool IsNew(string id) => S.unseen.Contains(id);
    public static bool AnyNew => S.unseen.Count > 0;
    public static bool AnyNewIn(int zone) => S.unseen.Exists(id => { var f = Get(id); return f != null && f.zone == zone; });
    public static void MarkSeen(string id) { if (S.unseen.Remove(id)) Save(); }
    // how full the treasure chest looks: 0 a few coins, 1 a heap, 2 overflowing
    public static int ChestFill => FoundCount >= FINDS.Length * 2 / 3 ? 2 : FoundCount >= 6 ? 1 : 0;

    // ---- finding things -------------------------------------------------------------------------------
    // What a dive brings home (rolled from the dive's own seeded random, so it's fixed per dive).
    public static List<string> Roll(Dives.Dive d, System.Random r, int level, bool curious)
    {
        var got = new List<string>();
        int z = d.zone;
        int n = z == Dives.KELP || z == Dives.TWILIGHT ? 1 : z == Dives.ABYSS ? (r.NextDouble() < 0.5 ? 2 : 1) : z == Dives.TRENCH ? 2 : z == Dives.WRECK ? 3 : 2;
        if (Dives.IsEvent(z) && DiveEvent.Current == z) n++;                 // the week's deep event: one more find
        if (d.tooDeep) n = 1;
        var pool = InZone(z);
        if (pool.Count == 0) return got;
        float rareBoost = (curious ? 1.5f : 1f) * (1f + 0.06f * (level - 1));
        for (int i = 0; i < n; i++)
        {
            // pick a tier among the tiers this zone has, then a find in it
            var tiers = new List<FishRarity>(); var w = new List<float>(); float sum = 0f;
            foreach (var f in pool)
            {
                if (tiers.Contains(f.rarity)) continue;
                if (d.tooDeep && f.rarity > FishRarity.Uncommon) continue;
                float tw = TierWeight[(int)f.rarity] * (f.rarity >= FishRarity.Rare ? rareBoost : 1f);
                tiers.Add(f.rarity); w.Add(tw); sum += tw;
            }
            if (tiers.Count == 0) break;
            double roll = r.NextDouble() * sum;
            var tier = tiers[tiers.Count - 1];
            for (int k = 0; k < tiers.Count; k++) { roll -= w[k]; if (roll <= 0) { tier = tiers[k]; break; } }
            var inTier = pool.FindAll(f => f.rarity == tier);
            got.Add(inTier[r.Next(0, inTier.Count)].id);
        }
        return got;
    }

    // Into the satchel. Returns true if it's a brand-new find. Completing a zone's page pays out.
    public static bool Add(string id, string finder, Vector2 at)
    {
        var f = Get(id);
        if (f == null) return false;
        var e = Info(id);
        bool fresh = e == null;
        if (fresh)
        {
            e = new Entry { id = id, by = finder, count = 0, zone = f.zone, at = EconomyHub.NowUtc };
            S.found.Add(e);
            if (!S.unseen.Contains(id)) S.unseen.Add(id);
        }
        e.count++;
        if (fresh && FoundIn(f.zone) == TotalIn(f.zone) && !S.zonesDone.Contains(f.zone))
        {
            S.zonesDone.Add(f.zone);
            Rewards.Pearls(ZONE_BONUS, at);
            var sv = Souvenirs.ForPage(f.zone);                        // a deep-event page: its exclusive souvenir
            if (sv != null) Souvenirs.Give(sv);
        }
        Save();
        return fresh;
    }

    public static bool ZoneDone(int zone) => S.zonesDone.Contains(zone);

    // "found by PIP · 3 DAYS AGO"
    public static string When(long at)
    {
        long s = Math.Max(0, EconomyHub.NowUtc - at);
        long d = s / 86400, h = s / 3600, m = s / 60;
        return d > 0 ? d + (d == 1 ? " DAY AGO" : " DAYS AGO") : h > 0 ? h + (h == 1 ? " HOUR AGO" : " HOURS AGO") : m > 0 ? m + " MIN AGO" : "JUST NOW";
    }

#if UNITY_EDITOR
    public static void TestGiveAll() { foreach (var f in FINDS) Add(f.id, "TEST", Vector2.zero); }
#endif
}
