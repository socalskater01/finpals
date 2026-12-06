using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Owns menu state and the existing preview / starting-pair flow.
// MainMenuView owns presentation; gameplay still begins through the existing GameData/BubbleWipe path.
public class HatcheryManager : MonoBehaviour
{
    [Header("Pick mode")]
    [Range(1, 3)] public int perSpecies = 2;
    public Sprite[] ringSmall, ringMedium, ringLarge;           // golden selection ring (8 frames each)

    [HideInInspector] public float logoY = 46f; // Legacy scene field; layout now belongs to MainMenuView.

    [Header("Tips (one shows at a time, cycling)")]
    public float tipSeconds = 5f;
    [TextArea(1, 2)] public string[] tips =
    {
        "PUFFERFISH PUFF UP WHEN THEY'RE STRESSED",
        "HOLD A PROP FOR 3 SECONDS TO MOVE IT",
        "TAP THE GOLDEN FISH FOR A PEARL!",
        "WIPE ALGAE OFF THE GLASS FOR SHELLS",
        "TRIM THE SEAGRASS TO EARN SHELLS",
        "FISH OF THE SAME KIND CAN HAVE FRY",
        "GOLDEN GIFT CHESTS SINK INTO YOUR TANK",
        "YOUR FISH CAN SWIM THROUGH THE CASTLE GATE",
        "TAP A FISH TO SEE WHO IT REALLY IS",
        "HOLD YOUR FINGER IN THE WATER TO SAY HI",
        "TAP NEAR THE SURFACE TO DROP IN FOOD",
        "A HUNGRY FISH IS A GRUMPY FISH - FEED THEM!",
        "FEEDING A HUNGRY FISH EARNS YOU SHELLS",
        "DIRTY GLASS STRESSES YOUR FISH OUT",
        "TAP THE GLASS 3 TIMES AND YOUR FISH WILL SCATTER",
        "TRUST GROWS SLOWLY - BE GENTLE WITH YOUR FISH",
        "A CARD STARTS BLANK - WATCH YOUR FISH TO LEARN MORE",
        "FRY GROW INTO JUVENILES, ADULTS, THEN ELDERS",
        "RAISE A FISH TO ELDER FOR A PEARL",
        "HAVE 5 FISH IN YOUR TANK FOR A PEARL",
        "FAR-AWAY FISH LOOK HAZY AND SMALL",
        "TILT YOUR PHONE TO PEEK AROUND THE TANK",
        "DECOR CAN SIT BEHIND OR IN FRONT OF THE SEAGRASS",
        "ROTATE DECOR SO IT LOOKS JUST RIGHT",
        "LET GO OF A PROP AND IT FLOATS TO THE BOTTOM",
        "THE GIANT CLAM SNAPS SHUT IF A FISH GETS TOO CLOSE",
        "WATCH THE MINI VOLCANO - IT ERUPTS!",
        "SOMETHING LIVES INSIDE THE DIVER'S HELMET...",
        "AURAS CHANGE THE WHOLE LOOK OF THE WATER",
        "AT NIGHT THE LIGHTS GO DOWN AND FISH GET SLEEPY",
        "A GIFT CAN HOLD A RARE FISH YOU CAN'T BUY",
        "GILDFIN ARE SO RARE THEY ONLY COME IN GIFTS",
    };

    [Header("Night (after dark on your clock)")]
    public int nightFromHour = 20, nightUntilHour = 6;
    public Sprite fishGlow, plankton;
    public Material glowMaterial;

    static readonly string[] GoldPalette = { "#FF8C1A", "#FFD84D", "#4FC3F7", "#EF5DA8", "#7ED957", "#B084F5", "#FF6B6B", "#39D3C3" };

    enum Mode { Home, Welcome, Pick }
    Mode mode;
    readonly List<FishController> fish = new List<FishController>();
    FishController slotA, slotB;
    SpriteRenderer ringA, ringB;
    bool night;
    readonly List<(SpriteRenderer sr, FishController f)> glows = new List<(SpriteRenderer, FishController)>();

    MainMenuView view;
    TankSaveData savedTank;
    int savedFishCount;
    bool HasSavedTank => savedFishCount > 0;
    Text tipText, instruction;
    Button startBtn;
    int tipIndex; float tipT;
    float downT, followT; bool down, downOnFish;

    void Start()
    {
        FishCardController.EnsureEventSystem();
        night = IsNight();
        // One read-only save snapshot drives both the menu binding and preview fish.
        savedTank = TankSave.Load();
        savedFishCount = CountSavedFish(savedTank);
        BuildUI();
        ringA = MakeRing(); ringB = MakeRing();
        if (HasSavedTank) EnterHome(false);
        else { EnterPick(false); EnterWelcome(); }
        if (night) Night();
    }

    bool IsNight()
    {
        int h = System.DateTime.Now.Hour;
        return nightFromHour > nightUntilHour ? (h >= nightFromHour || h < nightUntilHour) : (h >= nightFromHour && h < nightUntilHour);
    }

    // ================================================================ modes
    void EnterHome(bool swimIn)
    {
        mode = Mode.Home;
        ClearSelection();
        if (savedTank != null && savedTank.fish != null)
            foreach (var s in savedTank.fish)
            {
                if (s == null) continue;
                Vector2 inside = new Vector2(s.x, s.y);
                var f = swimIn ? TankSave.Spawn(s, Edge(out inside), preview: true) : TankSave.Spawn(s, preview: true);
                if (f == null) continue;
                if (swimIn) f.SwimPath(new[] { inside }, 1.2f, null);
                fish.Add(f);
            }
        view.ShowLanding(true, savedFishCount);
        RefreshGlows();
    }

    void EnterPick(bool swimIn)
    {
        mode = Mode.Pick;
        ClearSelection();
        var reg = SpeciesRegistry.Get();
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        var gold = new List<string>(GoldPalette);
        if (reg != null)
            foreach (var sp in reg.common)
            {
                if (sp == null) continue;
                for (int k = 0; k < perSpecies; k++)
                {
                    var inside = new Vector2(Random.Range(lo.x + 1.5f, hi.x - 1.5f), Random.Range(lo.y + 1.8f, hi.y - 2.6f));
                    var go = Instantiate(sp.gameObject, swimIn ? Edge(out _) : inside, Quaternion.identity);
                    FishIdentity.GetOrAdd(go.transform).InitializePreview();
                    var st = go.GetComponent<FishState>();
                    string n = Name(sp);
                    go.name = "Fish (" + n + ")";
                    if (st != null) st.SetupInitial(n, Random.Range(1f, 9f), Random.Range(1f, 9f));
                    var rc = go.GetComponent<FishRecolor>();
                    if (rc != null)
                    {
                        if (sp.id == "goldfish" && gold.Count > 0) { int i = Random.Range(0, gold.Count); rc.SetFromColor(Hex(gold[i])); gold.RemoveAt(i); }
                        else FishSpecies.NewLook(go);
                    }
                    var fc = go.GetComponent<FishController>();
                    if (fc == null) continue;
                    if (swimIn) fc.SwimPath(new[] { inside }, 1.2f, null);
                    fish.Add(fc);
                }
            }
        view.ShowPicker();
        Refresh();
        RefreshGlows();
    }

    public static int CountSavedFish(TankSaveData save)
    {
        int count = 0;
        if (save != null && save.fish != null)
            foreach (var entry in save.fish) if (entry != null) count++;
        return count;
    }

    void EnterWelcome()
    {
        mode = Mode.Welcome;
        ClearSelection();
        view.ShowLanding(false, 0);
    }

    void OpenStarterSelection()
    {
        mode = Mode.Pick;
        ClearSelection();
        view.ShowPicker();
        Refresh();
    }

    void BackFromPick()
    {
        if (HasSavedTank) SwapTo(Mode.Home); else EnterWelcome();
    }

    // everyone swims off the nearest edge, then the other mode's fish swim in
    void SwapTo(Mode next)
    {
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        foreach (var f in fish)
        {
            if (f == null) continue;
            Vector2 p = f.transform.position;
            var off = new Vector2(p.x < (lo.x + hi.x) * 0.5f ? lo.x - 2f : hi.x + 2f, p.y);
            f.SwimPath(new[] { off }, 2f, x => Destroy(x.gameObject));
        }
        fish.Clear();
        ClearSelection();
        if (next == Mode.Pick) EnterPick(true); else EnterHome(true);
    }

    Vector2 Edge(out Vector2 inside)
    {
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        bool left = Random.value < 0.5f;
        float y = Random.Range(lo.y + 1.8f, hi.y - 2.6f);
        inside = new Vector2(left ? Random.Range(lo.x + 1.5f, 0f) : Random.Range(0f, hi.x - 1.5f), y);
        return new Vector2(left ? lo.x - 1.5f - Random.value * 2f : hi.x + 1.5f + Random.value * 2f, y);
    }

    string Name(FishSpecies sp)
    {
        var used = new HashSet<string>();
        foreach (var f in fish) if (f != null && f.State != null) used.Add(f.State.fishName);
        var pool = sp.names != null && sp.names.Length > 0 ? sp.names : new[] { "finn" };
        for (int i = 0; i < 20; i++) { var n = pool[Random.Range(0, pool.Length)]; if (!used.Contains(n)) return n; }
        return pool[0] + Random.Range(2, 99);
    }

    // ================================================================ input
    void Update()
    {
        var cam = Camera.main;
        Vector2 w = cam.ScreenToWorldPoint(Input.mousePosition);
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (view.IsModalOpen) down = false;
        if (Input.GetMouseButtonDown(0) && !overUI && !view.IsModalOpen)
        {
            down = true; downT = 0f; followT = 0f;
            downOnFish = false;
            if (GoldenVisitor.TryTap(w)) { down = false; }
            else
            {
                var hit = Pick(w);
                if (hit != null) { downOnFish = true; if (mode == Mode.Pick) Toggle(hit); else Nudge(hit); }
                else
                {
                    AudioManager.Instance?.PlayBubble();
                    foreach (var f in fish) if (f != null && Vector2.Distance(f.transform.position, w) < 2.2f) f.Scatter(w);   // tap the water
                }
            }
        }
        if (down && Input.GetMouseButton(0))
        {
            downT += Time.deltaTime;
            if (downT > 0.3f && !downOnFish)                    // hold a finger in the water: they come to it
            {
                followT -= Time.deltaTime;
                if (followT <= 0f) { followT = 0.35f; foreach (var f in fish) if (f != null) f.ApproachPoint(w); }
            }
        }
        if (Input.GetMouseButtonUp(0)) down = false;

        Follow(ringA, slotA); Follow(ringB, slotB);
        Tips();
    }

    FishController Pick(Vector2 p)
    {
        FishController best = null; float bestD = float.MaxValue;
        foreach (var f in fish)
        {
            if (f == null || f.OnPath) continue;
            var sr = f.GetComponent<SpriteRenderer>();
            float r = sr != null ? Mathf.Max(sr.bounds.extents.x, sr.bounds.extents.y) * 0.8f + 0.15f : 0.5f;
            float d = Vector2.Distance(p, f.transform.position);
            if (d <= r && d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    void Nudge(FishController f)
    {
        AudioManager.Instance?.PlayBubble();
        if (f.Depth != null) f.Depth.ComeForward(3f);          // it swims up to the glass to say hi
    }

    void Toggle(FishController f)
    {
        AudioManager.Instance?.PlayButton();
        if (f == slotA) slotA = null;
        else if (f == slotB) slotB = null;
        else if (slotA == null) slotA = f;
        else if (slotB == null) slotB = f;
        else return;                                           // already two chosen
        if (f.Depth != null) f.Depth.ComeForward(4f);
        Refresh();
    }

    void ClearSelection() { slotA = slotB = null; if (ringA != null) { ringA.gameObject.SetActive(false); ringB.gameObject.SetActive(false); } }

    // ================================================================ golden rings
    SpriteRenderer MakeRing()
    {
        var go = new GameObject("GoldenRing");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 11;
        go.SetActive(false);
        return sr;
    }

    void Follow(SpriteRenderer ring, FishController f)
    {
        if (ring == null) return;
        ring.gameObject.SetActive(f != null);
        if (f == null) return;
        var body = f.GetComponent<SpriteRenderer>();
        var b = body != null ? body.bounds : new Bounds(f.transform.position, Vector3.one);
        float w = b.size.x * 32f, h = b.size.y * 32f;
        var set = (w > 50 || h > 40) ? ringLarge : (w > 38 || h > 28) ? ringMedium : ringSmall;
        if (set != null && set.Length > 0) ring.sprite = set[(int)(Time.time * 10f) % set.Length];
        var c = b.center;
        ring.transform.position = new Vector3(Mathf.Round(c.x * 32f) / 32f, Mathf.Round(c.y * 32f) / 32f, 0f);
    }

    // ================================================================ UI
    void BuildUI()
    {
        view = MainMenuView.Create(new MainMenuView.Actions
        {
            Continue = Dive,
            StartAquarium = OpenStarterSelection,
            ConfirmNewTank = () => SwapTo(Mode.Pick),
            StartPair = StartTank,
            BackFromPick = BackFromPick,
        });
        tipText = view.TipText;
        instruction = view.Instruction;
        startBtn = view.StartPairButton;
    }

    void Refresh()
    {
        bool ready = slotA != null && slotB != null;
        startBtn.gameObject.SetActive(ready);
        bool mixed = ready && FishSpecies.IdOf(slotA) != FishSpecies.IdOf(slotB);
        instruction.text = !ready ? (slotA == null && slotB == null ? "TAP TWO FISH TO CHOOSE YOUR STARTING PAIR" : "NOW TAP ONE MORE FISH")
                         : mixed ? "DIFFERENT KINDS CAN'T HAVE FRY - START ANYWAY?"
                         : FishSpecies.DisplayName(slotA).ToUpperInvariant() + " PAIR CHOSEN - READY?";
        instruction.color = mixed ? FinpalsUITheme.Current.Warning : PixelUI.TEXT;
    }

    void Tips()
    {
        if (tips == null || tips.Length == 0) return;
        tipT += Time.deltaTime;
        if (tipT >= tipSeconds || string.IsNullOrEmpty(tipText.text)) { tipT = 0f; tipIndex = Random.Range(0, tips.Length); tipText.text = MainMenuView.FormatTip(tips[tipIndex]); }
        var c = tipText.color; c.a = Mathf.Clamp01(Mathf.Min(tipT / 0.4f, (tipSeconds - tipT) / 0.4f)); tipText.color = c;
    }

    // ================================================================ go!
    void StartTank()
    {
        if (slotA == null || slotB == null) return;
        GameData.SetPair(Spec(slotA), Spec(slotB));
        Dive();
    }

    void Dive()
    {
        if (mode == Mode.Home) GameData.Clear();                 // CONTINUE: the saved tank loads
        view.ReleaseFishQuietZone();
        BubbleWipe.LoadScene("Tank");
        enabled = false;
    }

    static FishSpec Spec(FishController f)
    {
        var st = f.State;
        var rc = f.GetComponent<FishRecolor>();
        var spec = new FishSpec(st.fishName, PixelUI.FishAccent(st), st.bold, st.social)
        {
            species = FishSpecies.IdOf(f),
            hueShift = rc != null ? rc.hueShift : 0f,
        };
        if (spec.species == "goldfish" && rc != null)
            spec.color = Color.HSVToRGB(Mathf.Repeat(0.055f + rc.hueShift, 1f), Mathf.Clamp01(0.85f * rc.saturation), 1f);
        return spec;
    }

    // ================================================================ night
    void Night()
    {
        var tint = PixelUI.CreateCanvas("NightTint", 5);
        var img = PixelUI.Fill("tint", tint.transform, 0, 0, 10, 10, new Color(0.01f, 0.03f, 0.12f, 0.42f));
        var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.raycastTarget = false;
        // your aura glows at night (the first one you own, if none is switched on)
        var wm = WaterEffectManager.Instance;
        if (wm != null && WaterLook.Active == null)
            foreach (var a in wm.catalog) if (a != null && a.kind == WaterEffect.Kind.Aura && wm.Owned(a)) { Instantiate(a); break; }
        // glowing plankton drifting in the dark
        if (plankton != null)
            for (int i = 0; i < 28; i++)
            {
                var go = new GameObject("Plankton");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = plankton; sr.sharedMaterial = glowMaterial; sr.sortingLayerName = "Foreground"; sr.sortingOrder = 5;
                go.AddComponent<Drift>();
            }
    }

    void RefreshGlows()
    {
        if (!night || fishGlow == null) return;
        foreach (var g in glows) if (g.sr != null) Destroy(g.sr.gameObject);
        glows.Clear();
        foreach (var f in fish)
        {
            var go = new GameObject("FishGlow");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = fishGlow; sr.sharedMaterial = glowMaterial; sr.sortingLayerName = "Default"; sr.sortingOrder = -3;
            sr.color = new Color(1f, 1f, 1f, 0.45f);
            glows.Add((sr, f));
        }
    }

    void LateUpdate()
    {
        foreach (var g in glows)
        {
            if (g.sr == null) continue;
            if (g.f == null) { g.sr.enabled = false; continue; }
            var p = g.f.transform.position;
            g.sr.transform.position = new Vector3(Mathf.Round(p.x * 32f) / 32f, Mathf.Round(p.y * 32f) / 32f, 0f);
        }
    }

    // a speck of glowing plankton: drifts slowly and twinkles
    class Drift : MonoBehaviour
    {
        Vector2 v; float seed; SpriteRenderer sr;
        void Start()
        {
            var cam = Camera.main;
            Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
            transform.position = new Vector2(Random.Range(lo.x, hi.x), Random.Range(lo.y, hi.y));
            v = new Vector2(Random.Range(-0.12f, 0.12f), Random.Range(0.02f, 0.1f));
            seed = Random.value * 10f; sr = GetComponent<SpriteRenderer>();
        }
        void Update()
        {
            var cam = Camera.main;
            Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
            Vector2 p = (Vector2)transform.position + v * Time.deltaTime;
            if (p.y > hi.y) p.y = lo.y; if (p.x < lo.x) p.x = hi.x; if (p.x > hi.x) p.x = lo.x;
            transform.position = p;
            sr.color = new Color(1f, 1f, 1f, 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 1.3f + seed)));
        }
    }

    static Color Hex(string h) { Color c; ColorUtility.TryParseHtmlString(h, out c); return c; }
}
