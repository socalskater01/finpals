using System;
using System.Collections.Generic;
using UnityEngine;

// DEEP DIVES. Any GROWN fish (adult or elder) can be sent on a dive from its fish card (GO DIVING).
// It swims down out of the tank and is gone until the dive is over, then comes home with a haul.
//
//   KELP FOREST 30 min · TWILIGHT REEF 2 h · THE ABYSS 6 h · THE TRENCH 12 h
//   SUNKEN WRECK 3 h - the TREASURE DIVE, once you've pieced together all 4 parts of the map
//
// Which fish you send matters:
//   DEPTH        each species has HOME WATERS (small quick fish: the kelp; big sturdy ones: the abyss;
//                the dive-only fish: deeper still). Diving levels let a fish go deeper, and BRAVE fish
//                (bold) one zone deeper again. Deeper than it can reach = TOO DEEP: it comes back in half
//                the time with much less (and never an egg). In its home waters it finds a bit more.
//   PERSONALITY  CURIOUS fish find map pieces and eggs more often (and the odd pearl), SHY fish come
//                back with more shells and sea glass, BRAVE fish reach one zone deeper.
//   DIVE LEVEL   every dive gives dive XP; higher levels find more and reach deeper (Lv 3, 6, 9).
// Hauls: shells, pearls, SEA GLASS (trade 8 for a map piece), food packs, MAP PIECES and DEEP-SEA EGGS
// (the only way to get the dive-only species: Lanternfin, Starbelly and the rare Ghostwing).
// Dive slots: 1 to start; a 2nd at Dive Lv 3 (or 30 pearls), a 3rd at Dive Lv 6 (or 80 pearls).
//
// A diving fish is kept OUT of the tank save: its whole save (TankSave.Capture) rides along in
// pf_dives_v1 and it's spawned back from that when it gets home. Keys: pf_dives_v1, pf_dive_xp_v1,
// pf_dive_slots, pf_sea_glass, pf_map_pieces, pf_dive_eggs, pf_dive_total.
public static class Dives
{
    public const int KELP = 0, TWILIGHT = 1, ABYSS = 2, TRENCH = 3, WRECK = 4;
    // the DEEP EVENT zones (see DiveEvent): one is open to everyone each week, and the Explorer's Map
    // (DiveChart) opens them for good once you find their hidden entrance
    public const int GROTTO = 5, SPIRIT = 6, FALLS = 7, ZONES = 8;
    public static bool IsEvent(int zone) => zone >= GROTTO;
    public static readonly string[] ZoneNames = { "KELP FOREST", "TWILIGHT REEF", "THE ABYSS", "THE TRENCH", "SUNKEN WRECK", "GLOWSHROOM GROTTO", "SPIRIT POND", "CRYSTAL FALLS" };
    public static readonly int[] ZoneMinutes = { 30, 120, 360, 720, 180, 240, 240, 240 };
    static readonly int[] ZoneXp = { 10, 20, 35, 50, 40, 30, 30, 30 };
    public static readonly string[] ZoneFinds =
    {
        "SHELLS, SEA GLASS, FOOD",
        "+ PEARLS, MAP PIECES",
        "+ DEEP-SEA EGGS",
        "+ RARE EGGS, LOTS OF PEARLS",
        "A SURE DEEP-SEA EGG + TREASURE",
        "GLOWING THINGS", "SPIRIT THINGS", "CRYSTAL THINGS",
    };
    // can a fish set off for this zone right now?
    public static bool ZoneOpen(int zone) => zone < WRECK || (zone == WRECK ? MapComplete : DiveEvent.Current == zone || DiveChart.Unlocked(zone));
    public const int MAX_LEVEL = 10, MAP_PIECES = 4, GLASS_PER_PIECE = 8, MAX_SLOTS = 3;
    public static readonly int[] SlotPearls = { 0, 30, 80 };
    public static readonly int[] SlotLevel = { 0, 3, 6 };

    const string K_DIVES = "pf_dives_v1", K_XP = "pf_dive_xp_v1", K_SLOTS = "pf_dive_slots", K_GLASS = "pf_sea_glass",
                 K_MAP = "pf_map_pieces", K_EGGS = "pf_dive_eggs", K_TOTAL = "pf_dive_total";

    public static event Action Changed;
    public static void NotifyChanged() => Changed?.Invoke();

    // ---- one dive -------------------------------------------------------------------------------
    [Serializable]
    public class Dive
    {
        public FishSave fish;
        public int zone;
        public long start, end;
        public bool tooDeep;
        public int seed;
        public string Name => fish != null && !string.IsNullOrEmpty(fish.name) ? fish.name.ToUpperInvariant() : "A FISH";
        public string Id => fish != null ? fish.fishId : null;
    }
    [Serializable] class Store { public List<Dive> dives = new List<Dive>(); }

    static Store store;
    static Store S
    {
        get
        {
            if (store != null) return store;
            try { store = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(K_DIVES, "")); } catch { store = null; }
            if (store == null) store = new Store();
            if (store.dives == null) store.dives = new List<Dive>();
            store.dives.RemoveAll(d => d == null || d.fish == null);
            return store;
        }
    }
    static void SaveStore() { PlayerPrefs.SetString(K_DIVES, JsonUtility.ToJson(S)); PlayerPrefs.Save(); Changed?.Invoke(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { store = null; xp = null; Changed = null; }

    public static IReadOnlyList<Dive> Active => S.dives;
    public static bool IsDiving(string fishId) { foreach (var d in S.dives) if (d.Id == fishId) return true; return false; }

    // ---- species depth + personality ---------------------------------------------------------------
    public static int HomeZone(string species)
    {
        switch (species)
        {
            case "angelfish": case "discus": case "sunveil": case "seadragon": return TWILIGHT;
            case "lionfish": case "pufferfish": case "gildfin": case "lanternfin": case "starbelly": return ABYSS;
            case "ghostwing": return TRENCH;
            default: return KELP;                              // goldfish, clownfish, betta, pygmy, seahorse...
        }
    }
    public static bool Brave(FishState s) => s != null && s.bold >= 6.5f;
    public static bool Shy(FishState s) => s != null && s.bold <= 3.5f;
    public static bool Curious(FishState s) => s != null && s.curiosity >= 6.5f;
    static bool Brave(FishSave s) => s.bold >= 6.5f;
    static bool Shy(FishSave s) => s.bold <= 3.5f;
    static bool Curious(FishSave s) => s.curiosity >= 6.5f;

    public static string Traits(FishState s)
    {
        var l = new List<string>();
        if (Brave(s)) l.Add("BRAVE"); if (Shy(s)) l.Add("SHY"); if (Curious(s)) l.Add("CURIOUS");
        return l.Count == 0 ? "EASYGOING" : string.Join(", ", l);
    }

    public static int Reach(string species, string fishId, bool brave) => HomeZone(species) + (brave ? 1 : 0) + Level(fishId) / 3;

    public enum Fit { Home, Good, TooDeep }
    public static Fit FitFor(string species, string fishId, bool brave, int zone)
    {
        if (zone == WRECK || IsEvent(zone)) return Fit.Good;
        if (zone > Reach(species, fishId, brave)) return Fit.TooDeep;
        return zone == HomeZone(species) ? Fit.Home : Fit.Good;
    }
    public static int Minutes(int zone, Fit fit) => fit == Fit.TooDeep ? ZoneMinutes[zone] / 2 : ZoneMinutes[zone];

    // ---- dive levels ---------------------------------------------------------------------------------
    static Dictionary<string, int> xp;
    static Dictionary<string, int> XpTable
    {
        get
        {
            if (xp != null) return xp;
            xp = new Dictionary<string, int>();
            foreach (var part in PlayerPrefs.GetString(K_XP, "").Split('|'))
            {
                int eq = part.LastIndexOf('=');
                if (eq > 0 && int.TryParse(part.Substring(eq + 1), out int v)) xp[part.Substring(0, eq)] = v;
            }
            return xp;
        }
    }
    public static int Xp(string id) => id != null && XpTable.TryGetValue(id, out int v) ? v : 0;
    public static int XpForNext(int level) => 25 * level;
    public static int Level(string id)
    {
        int lv = 1, left = Xp(id);
        while (lv < MAX_LEVEL && left >= XpForNext(lv)) { left -= XpForNext(lv); lv++; }
        return lv;
    }
    public static float LevelProgress(string id)
    {
        int lv = 1, left = Xp(id);
        while (lv < MAX_LEVEL && left >= XpForNext(lv)) { left -= XpForNext(lv); lv++; }
        return lv >= MAX_LEVEL ? 1f : left / (float)XpForNext(lv);
    }
    static void AddXp(string id, int n)
    {
        if (id == null || n <= 0) return;
        XpTable[id] = Xp(id) + n;
        var parts = new List<string>();
        foreach (var kv in XpTable) parts.Add(kv.Key + "=" + kv.Value);
        PlayerPrefs.SetString(K_XP, string.Join("|", parts));
    }
    public static int BestLevel { get { int best = 1; foreach (var k in XpTable.Keys) best = Mathf.Max(best, Level(k)); return best; } }
    public static int Level(Component fish) => Level(IdOf(fish));
    public static string IdOf(Component fish) => fish != null ? FishIdentity.EnsurePersistent(fish)?.Id : null;

    // ---- slots ---------------------------------------------------------------------------------------
    public static int SlotsBought => Mathf.Clamp(PlayerPrefs.GetInt(K_SLOTS, 0), 0, MAX_SLOTS - 1);
    public static bool SlotOpen(int i) => i == 0 || i <= SlotsBought || BestLevel >= SlotLevel[i];
    public static int Slots { get { int n = 0; for (int i = 0; i < MAX_SLOTS; i++) if (SlotOpen(i)) n++; return n; } }
    public static bool BuySlot(int i)
    {
        if (i <= 0 || i >= MAX_SLOTS || SlotOpen(i) || !SlotOpen(i - 1)) return false;
        if (!Wallet.TrySpendPearls(SlotPearls[i])) return false;
        PlayerPrefs.SetInt(K_SLOTS, Mathf.Max(SlotsBought, i)); PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    // ---- sea glass, map pieces, eggs -------------------------------------------------------------------
    public static int SeaGlass => PlayerPrefs.GetInt(K_GLASS, 0);
    public static int MapPieces => Mathf.Clamp(PlayerPrefs.GetInt(K_MAP, 0), 0, MAP_PIECES);
    public static bool MapComplete => MapPieces >= MAP_PIECES;
    static void AddGlass(int n) { PlayerPrefs.SetInt(K_GLASS, Mathf.Max(0, SeaGlass + n)); }
    static void SetPieces(int n) { PlayerPrefs.SetInt(K_MAP, Mathf.Clamp(n, 0, MAP_PIECES)); }
    public static bool TradeGlass()
    {
        if (MapComplete || SeaGlass < GLASS_PER_PIECE) return false;
        AddGlass(-GLASS_PER_PIECE); SetPieces(MapPieces + 1); PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }
    public static List<string> PendingEggs
    {
        get { var s = PlayerPrefs.GetString(K_EGGS, ""); return s.Length == 0 ? new List<string>() : new List<string>(s.Split('|')); }
    }
    static void SaveEggs(List<string> l) { PlayerPrefs.SetString(K_EGGS, string.Join("|", l)); PlayerPrefs.Save(); Changed?.Invoke(); }
    public static void EggHatched() { var l = PendingEggs; if (l.Count > 0) { l.RemoveAt(0); SaveEggs(l); } }
    public static int TotalDives => PlayerPrefs.GetInt(K_TOTAL, 0);

    // ---- sending ---------------------------------------------------------------------------------------
    public static bool CanDive(FishController f, out string why)
    {
        why = null;
        var st = f != null ? f.State : null;
        int home = 0;
        foreach (var o in FishController.All) if (o != null && o != f && o.GetComponent<FishDiveSwim>() == null && o.GetComponent<FishReleaseSwim>() == null) home++;
        if (f == null || st == null) why = "THIS FISH CAN'T GO EXPLORING.";
        else if (st.stage < 2) why = "TOO YOUNG TO EXPLORE. IT CAN GO WHEN IT'S GROWN UP.";
        else if (f.IsCourting) why = "THIS FISH IS BUSY DANCING. TRY AGAIN SOON.";
        else if (f.GetComponent<FishReleaseSwim>() != null || f.GetComponent<FishDiveSwim>() != null) why = "ALREADY ON ITS WAY.";
        else if (home < 1) why = "KEEP AT LEAST ONE FISH HOME IN THE TANK.";
        else if (S.dives.Count >= Slots) why = "ALL YOUR EXPEDITION SLOTS ARE BUSY. OPEN EXPEDITIONS IN THE CORNER BUBBLE TO SEE WHO'S OUT.";
        return why == null;
    }

    public static bool Send(FishController f, int zone)
    {
        if (!CanDive(f, out _)) return false;
        if (zone < 0 || zone >= ZONES || !ZoneOpen(zone)) return false;
        var save = TankSave.Capture(f);
        if (save == null) return false;
        save.scale = SwimAnimation.TrueScale(f);                   // its real size, not the depth-shrunk look
        var fit = FitFor(save.species, save.fishId, Brave(f.State), zone);
        long now = EconomyHub.NowUtc;
        var d = new Dive
        {
            fish = save, zone = zone, start = now, end = now + Minutes(zone, fit) * 60L,
            tooDeep = fit == Fit.TooDeep, seed = UnityEngine.Random.Range(1, int.MaxValue),
        };
        if (zone == WRECK) SetPieces(0);                            // the map is used up
        S.dives.Add(d);
        PlayerPrefs.SetInt(K_TOTAL, TotalDives + 1);
        SaveStore();
        f.gameObject.AddComponent<FishDiveSwim>();
        return true;
    }

    // ---- coming home -------------------------------------------------------------------------------------
    public class Haul
    {
        public int shells, pearls, glass, pieces, food, foodCount, xp;
        public string egg;
        public List<string> finds = new List<string>();   // EXPLORER'S SATCHEL finds (see Satchel)
        public int newFinds;
        public bool levelUp;
        public int newLevel;
        public bool encounter;                             // a RARE ENCOUNTER (see Encounters)
        public string souvenir;                            // a souvenir that came with a find (see Souvenirs)
        public Postcards.Card card;                        // the postcard it sent
    }

    public static Haul Roll(Dive d)
    {
        var r = new System.Random(d.seed);
        float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
        bool Chance(float p) => r.NextDouble() < p;
        var fs = d.fish;
        int z = d.zone;
        var h = new Haul();
        bool home = !d.tooDeep && z != WRECK && z == HomeZone(fs.species);
        float mult = (1f + 0.08f * (Level(fs.fishId) - 1)) * (home ? 1.25f : 1f) * (d.tooDeep ? 0.4f : 1f);
        bool shy = Shy(fs), curious = Curious(fs);

        float[][] shells = { new[] { 20f, 40f }, new[] { 50f, 90f }, new[] { 100f, 160f }, new[] { 200f, 300f }, new[] { 300f, 400f }, new[] { 120f, 200f }, new[] { 120f, 200f }, new[] { 120f, 200f } };
        h.shells = Mathf.RoundToInt(F(shells[z][0], shells[z][1]) * mult * (shy ? 1.3f : 1f) / 5f) * 5;
        int pearls = z == KELP ? 0 : z == TWILIGHT ? (Chance(0.4f) ? 1 : 0) : z == ABYSS ? r.Next(1, 3) : z == TRENCH ? r.Next(2, 5) : z == WRECK ? r.Next(10, 21) : r.Next(2, 4);
        if (curious && z != KELP && Chance(0.3f)) pearls++;
        h.pearls = d.tooDeep ? pearls / 2 : pearls;
        int[][] glass = { new[] { 1, 2 }, new[] { 2, 3 }, new[] { 3, 4 }, new[] { 4, 6 }, new[] { 6, 6 }, new[] { 3, 5 }, new[] { 3, 5 }, new[] { 3, 5 } };
        h.glass = r.Next(glass[z][0], glass[z][1] + 1) + (shy ? 2 : 0);
        if (d.tooDeep) h.glass = Mathf.Max(1, h.glass / 2);
        // food
        if (z != WRECK && Chance(z <= TWILIGHT ? 0.5f : 0.4f))
        {
            bool golden = z >= ABYSS || (z == TWILIGHT && Chance(0.3f));
            h.food = golden ? (int)FishFood.Kind.Golden : 1 + r.Next(0, 3);        // bloodworms / brine shrimp / wafers
            h.foodCount = golden ? (z >= ABYSS ? 2 : 1) : 2 + r.Next(0, 2);
        }
        else h.food = -1;
        // a map piece
        float[] mapChance = { 0.04f, 0.12f, 0.2f, 0.3f, 0f, 0.15f, 0.15f, 0.15f };
        if (Chance(mapChance[z] * (curious ? 1.8f : 1f) * (d.tooDeep ? 0.5f : 1f))) h.pieces = 1;
        // a deep-sea egg (never from a dive that went too deep)
        float[] eggChance = { 0f, 0.05f, 0.25f, 0.45f, 1f, 0.2f, 0.2f, 0.2f };
        if (!d.tooDeep && Chance(eggChance[z] * (curious && z != WRECK ? 1.3f : 1f)))
        {
            double e = r.NextDouble();
            h.egg = z == TWILIGHT ? "lanternfin"
                  : z == ABYSS ? (e < 0.5 ? "lanternfin" : "starbelly")
                  : z == TRENCH ? (e < 0.4 ? "ghostwing" : e < 0.7 ? "starbelly" : "lanternfin")
                  : IsEvent(z) ? (e < 0.15 ? "ghostwing" : e < 0.6 ? "starbelly" : "lanternfin")
                  : (e < 0.5 ? "ghostwing" : e < 0.75 ? "starbelly" : "lanternfin");
        }
        h.xp = d.tooDeep ? ZoneXp[z] / 2 : ZoneXp[z];
        h.finds = Satchel.Roll(d, r, Level(fs.fishId), curious);
        // a RARE ENCOUNTER (rolled last so the rest of a dive's haul is the same as before)
        h.encounter = !d.tooDeep && Chance(Encounters.Chance(z) * (curious ? 1.5f : 1f));
        return h;
    }

    // Takes the dive off the list and pays out its haul (the fish itself is spawned by DiveManager).
    public static Haul Complete(Dive d, Vector2 at)
    {
        var h = Roll(d);
        if (!h.encounter && !d.tooDeep && Encounters.DueAnyway) h.encounter = true;        // never too long without one
        if (h.encounter) h.pearls += Encounters.PEARLS;
        S.dives.Remove(d);
        int before = Level(d.Id);
        AddXp(d.Id, h.xp);
        h.newLevel = Level(d.Id); h.levelUp = h.newLevel > before;
        if (h.shells > 0) Rewards.Shells(h.shells, at);
        if (h.pearls > 0) Rewards.Pearls(h.pearls, at + Vector2.up * 0.35f);
        AddGlass(h.glass);
        if (h.pieces > 0) { if (MapComplete) AddGlass(3); else SetPieces(MapPieces + h.pieces); }   // a spare piece: trade it in
        if (h.food >= 0 && h.foodCount > 0) FishFood.Add((FishFood.Kind)h.food, h.foodCount);
        foreach (var id in h.finds) if (Satchel.Add(id, d.Name, at + Vector2.up * 0.7f)) h.newFinds++;
        if (h.egg != null) { var l = PendingEggs; l.Add(h.egg); PlayerPrefs.SetString(K_EGGS, string.Join("|", l)); }
        DiveChart.Charted(d.zone, d.tooDeep);
        Encounters.Record(d, h.encounter);
        h.card = Postcards.Add(d, h.encounter);
        foreach (var id in h.finds) { var sv = Souvenirs.ForFind(id); if (sv != null && Souvenirs.Give(sv)) h.souvenir = sv; }
        SaveStore();
        return h;
    }

    public static string Describe(Dive d, Haul h)
    {
        var l = new List<string>();
        if (h.glass > 0) l.Add(h.glass + " SEA GLASS");
        if (h.food >= 0 && h.foodCount > 0) l.Add(h.foodCount + " " + FishFood.Names[h.food]);
        if (h.pieces > 0) l.Add("A TREASURE MAP PIECE");
        if (h.egg != null) l.Add("A DEEP-SEA EGG!");
        foreach (var id in h.finds)
        {
            var f = Satchel.Get(id);
            if (f != null) l.Add((f.rarity >= FishRarity.Rare ? FishRarityStyle.Label(f.rarity).ToUpperInvariant() + " " : "") + f.name);
        }
        string s = d.Name + " CAME HOME FROM " + The(d.zone) + (d.tooDeep ? " EARLY (IT WAS TOO DEEP)" : "") + ".";
        if (h.encounter) s += " IT MET " + Encounters.Names[d.zone] + "!";
        if (l.Count > 0) s += " IT FOUND " + string.Join(", ", l) + ".";
        if (h.newFinds > 0) s += h.newFinds == 1 ? " NEW IN YOUR SATCHEL!" : " " + h.newFinds + " NEW IN YOUR SATCHEL!";
        if (h.levelUp) s += " NOW EXPLORER LV " + h.newLevel + "!";
        if (h.souvenir != null) s += " A SOUVENIR FOR YOUR TANK!";
        if (!h.encounter) s += " A POSTCARD CAME TOO.";
        return s;
    }

    public static string The(int zone) => ZoneNames[zone].StartsWith("THE ") ? ZoneNames[zone] : "THE " + ZoneNames[zone];

    public static string TimeLeft(Dive d)
    {
        long s = Math.Max(0, d.end - EconomyHub.NowUtc);
        if (s <= 0) return "HOME SOON";
        long h = s / 3600, m = (s % 3600) / 60;
        return h > 0 ? h + "H " + m + "M" : m > 0 ? m + "M" : s + "S";
    }
    // HURRY HOME: spend pearls to bring a diver back right now. 1 pearl per 5 minutes still to go
    // (rounded up, at least 3), so a fresh Kelp dive is 6, Twilight 24, Abyss 72, Trench 144; it gets
    // cheaper the closer the diver is to home. The haul is the same.
    public const int HURRY_SECONDS_PER_PEARL = 300, HURRY_MIN = 3;
    public static int HurryCost(Dive d)
    {
        long left = Math.Max(0, d.end - EconomyHub.NowUtc);
        return left <= 0 ? 0 : Mathf.Max(HURRY_MIN, Mathf.CeilToInt(left / (float)HURRY_SECONDS_PER_PEARL));
    }
    public static bool Hurry(Dive d)
    {
        if (d == null || !S.dives.Contains(d)) return false;
        int cost = HurryCost(d);
        if (cost <= 0) return true;
        if (!Wallet.TrySpendPearls(cost)) return false;
        d.end = EconomyHub.NowUtc;
        SaveStore();
        return true;
    }

    public static float Progress(Dive d) => d.end <= d.start ? 1f : Mathf.Clamp01((EconomyHub.NowUtc - d.start) / (float)(d.end - d.start));
}

// The fish swims down through the sand, fading as it goes, then leaves the tank (and the save).
public class FishDiveSwim : MonoBehaviour
{
    FishController fish;
    SpriteRenderer[] renderers;
    float t;
    Vector2 start;

    void Start()
    {
        fish = GetComponent<FishController>();
        renderers = GetComponentsInChildren<SpriteRenderer>();
        start = transform.position;
        var v = EconomyHub.View;
        fish.SwimPath(new[] { new Vector2(start.x + 0.8f, Mathf.Max(v.yMin + 1.2f, start.y - 1.2f)), new Vector2(start.x + 1.8f, v.yMin - 1.5f) }, 1.3f, null);
        Bubbles(5);
    }

    void Update()
    {
        t += Time.deltaTime;
        float a = Mathf.Clamp01((4f - t) / 1.2f);
        if (transform.position.y < EconomyHub.View.yMin + 0.9f) a = Mathf.Min(a, Mathf.Clamp01((transform.position.y - EconomyHub.View.yMin) / 0.9f));
        foreach (var r in renderers) if (r != null) { var c = r.color; c.a = Mathf.Min(c.a, a); r.color = c; }
        if (Mathf.Repeat(t, 0.5f) < Time.deltaTime) Bubbles(1);
        if (a <= 0f)
        {
            gameObject.SetActive(false);          // leaves FishController.All before the save
            TankSave.Save();
            Destroy(gameObject);
        }
    }

    void Bubbles(int n)
    {
        var b = Resources.Load<Sprite>("bubble");
        if (b == null) return;
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Bubble");
            go.transform.position = transform.position + new Vector3(UnityEngine.Random.Range(-0.3f, 0.3f), UnityEngine.Random.Range(0f, 0.3f), 0f);
            var r = go.AddComponent<SpriteRenderer>(); r.sprite = b; r.sortingLayerName = "Plants"; r.sortingOrder = 35;
            go.AddComponent<Bubble>();
        }
    }
}

// A fish home from a dive: fades in low in the water and swims up, trailing bubbles.
public class FishSurfaceSwim : MonoBehaviour
{
    SpriteRenderer[] renderers;
    float t;

    void Start()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();
        Set(0f);
        var f = GetComponent<FishController>();
        Vector2 p = transform.position;
        if (f != null) f.SwimPath(new[] { p + new Vector2(-0.6f, 1.6f), p + new Vector2(-1.2f, 2.6f) }, 1.0f, null);
    }

    void Set(float a) { foreach (var r in renderers) if (r != null) { var c = r.color; c.a = a; r.color = c; } }

    void Update()
    {
        t += Time.deltaTime;
        Set(Mathf.Clamp01(t / 1.2f));
        if (t >= 1.2f) { Set(1f); Destroy(this); }
    }
}
