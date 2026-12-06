using System.Collections.Generic;
using UnityEngine;

// FISH TRICKS: now and then fish that trust you play with a toy from OLIVE (see FishToy for what each
// toy does). Most toys are one fish at a time; the CLAM DRUMS, CORAL RACETRACK and TIDE HARP invite
// up to `players` fish at once. Each trick gives the fish a little care XP and you a few shells (the
// toy's own amount: rarer toys pay more). Steering only (FishController.ApproachPoint, the same call
// as hold-to-call), so the frozen fish brain is untouched; any touch on the screen cancels it.
// Added by EconomyHub (tank only).
public class FishTricks : MonoBehaviour
{
    public static FishTricks Instance { get; private set; }
    public static event System.Action<FishController> Played;     // a fish just did a trick (requests listen)

    public Vector2 every = new Vector2(40f, 90f);    // seconds between tricks
    public float minTrust = 3.5f;

    const string K_GEYSER = "pf_toy_geyser_day";       // the day the pearl geyser last gave a pearl

    // one fish playing one toy
    class Play
    {
        public FishController fish; public FishToy toy;
        public int step, index, taps; public float side, refresh, giveUp, wait;
        public Transform ring; public Race race;
    }
    // two fish racing through the coral arches
    class Race { public bool started; public FishController winner; public float startBy; }

    readonly List<Play> plays = new List<Play>();
    float wait;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; Played = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void Start() { wait = Random.Range(20f, 40f); }

    public bool Busy => plays.Count > 0;

    static bool Free(FishController f, float trust) =>
        f != null && f.isActiveAndEnabled && f.State != null && f.State.trust >= trust &&
        !f.IsFeeding && !f.IsSleepy && !f.IsCourting && !f.IsScattering && !f.OnPath && f.State.hunger < f.hungerToEat;

    bool Playing(FishController f) => plays.Exists(p => p.fish == f);

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Input.GetMouseButton(0) || Input.touchCount > 0) { EndAll(); return; }   // your own touch wins
        if (plays.Count == 0)
        {
            wait -= dt;
            if (wait > 0f || EconomyHub.TankBusy || OrcaVisitor.Passing) return;   // everyone's watching the orca
            wait = Random.Range(every.x, every.y);
            Begin();
            return;
        }
        for (int i = plays.Count - 1; i >= 0; i--)
        {
            var p = plays[i];
            if (!Free(p.fish, 0f) || p.toy == null || !p.toy.Ready) { End(i); continue; }
            p.giveUp -= dt;
            if (p.giveUp <= 0f) { End(i); continue; }
            p.refresh -= dt;
            Step(p, dt);
        }
    }

    // ------------------------------------------------------------------ each toy's trick
    void Step(Play p, float dt)
    {
        var toy = p.toy; var fish = p.fish;
        Vector2 pos = fish.transform.position;
        switch (toy.kind)
        {
            case FishToy.Kind.Hoop:
            case FishToy.Kind.MoonHoop:
                if (SwimThrough(p, toy.Aim, 1.2f, 1.5f, pos))
                {
                    if (toy.kind == FishToy.Kind.MoonHoop) FishToy.StarTrail(fish.transform, 1.6f, toy.Deco.SortBase + 9);
                    Done(p, Mathf.Abs(pos.y - toy.Aim.y) < 0.6f ? " SWAM THROUGH THE " + toy.Name + "!" : null);
                }
                break;

            case FishToy.Kind.Ball:
            case FishToy.Kind.Comet:
            case FishToy.Kind.Disco:
            case FishToy.Kind.Pinwheel:
            case FishToy.Kind.Geyser:
            {
                Vector2 aim = toy.Aim;
                Vector2 spot = aim + new Vector2(p.side * 0.35f, 0.2f);
                Steer(p, spot);
                if ((pos - aim).sqrMagnitude < 0.55f * 0.55f)
                {
                    string what;
                    if (toy.kind == FishToy.Kind.Pinwheel) { toy.Spin(); what = " SPUN THE PINWHEEL!"; }
                    else if (toy.kind == FishToy.Kind.Disco) { toy.Disco(); what = " STARTED A DISCO!"; }
                    else if (toy.kind == FishToy.Kind.Geyser) { toy.Erupt(); what = " SET OFF THE GEYSER!"; GeyserPearl(toy); }
                    else { toy.Bop(); what = " BOPPED THE " + toy.Name + "!"; }
                    Done(p, what);
                }
                break;
            }

            case FishToy.Kind.Rings:
                // the conch puffs a ring as the fish arrives; then the fish swims through it while it rises
                if (p.ring == null && p.step > 0) { End(plays.IndexOf(p)); return; }
                if (p.step == 0)
                {
                    FacingIn(p, toy.Aim + new Vector2(0f, 0.5f), 1.1f);
                    Vector2 near = toy.Aim + new Vector2(p.side * 1.1f, 0.5f);
                    Steer(p, near);
                    if ((pos - near).sqrMagnitude < 0.6f * 0.6f) { p.ring = toy.Puff(); p.step = 1; p.refresh = 0f; p.giveUp = Mathf.Max(p.giveUp, 6f); }
                }
                else
                {
                    Vector2 r = p.ring.position;
                    Vector2 spot = p.step == 1 ? r + new Vector2(p.side * 1.0f, 0f) : r - new Vector2(p.side * 1.4f, 0f);
                    Steer(p, spot);
                    if (p.step == 1 && (pos - spot).sqrMagnitude < 0.45f * 0.45f) { p.step = 2; p.refresh = 0f; }
                    else if (p.step == 2 && Mathf.Sign(pos.x - r.x) != p.side && Mathf.Abs(pos.x - r.x) > 0.1f)
                        Done(p, Mathf.Abs(pos.y - r.y) < 0.45f ? " SWAM THROUGH A BUBBLE RING!" : null);
                }
                break;

            case FishToy.Kind.Slide:
            {
                // 0: to the top opening  1: down the tube and out of the bottom
                Vector2 top = toy.Point(0), bottom = toy.Point(1);
                Vector2 spot = p.step == 0 ? top + new Vector2(-0.5f, 0.35f) : bottom + (bottom - top).normalized * 0.9f;
                Steer(p, spot);
                if (p.step == 0 && (pos - spot).sqrMagnitude < 0.5f * 0.5f) { p.step = 1; p.refresh = 0f; AudioManager.Instance?.PlayWhoosh(); }
                else if (p.step == 1 && (pos - bottom).sqrMagnitude < 0.5f * 0.5f)
                {
                    toy.Deco.SpawnBubble(bottom, 1f); toy.Deco.SpawnBubble(bottom + Vector2.up * 0.1f, 0.7f);
                    Done(p, " WHOOSHED DOWN THE WAVE SLIDE!");
                }
                break;
            }

            case FishToy.Kind.Drums:
            {
                // hover over a clam, dip onto it (it opens and plays a note), back up, then another
                Vector2 clam = toy.Point(p.index);
                Vector2 spot = p.step == 0 ? clam + new Vector2(0f, 0.7f) : clam + new Vector2(0f, 0.1f);
                Steer(p, spot);
                if (p.step == 0 && (pos - spot).sqrMagnitude < 0.35f * 0.35f) { p.step = 1; p.refresh = 0f; }
                else if (p.step == 1 && (pos - spot).sqrMagnitude < 0.35f * 0.35f)
                {
                    toy.Hit(p.index);
                    p.taps++;
                    if (p.taps >= 3) { Done(p, " PLAYED THE CLAM DRUMS!"); break; }
                    p.index = FreeClam(toy, p);
                    p.step = 0; p.refresh = 0f;
                }
                break;
            }

            case FishToy.Kind.Race:
            {
                // 0: line up before the first arch  1: race through both arches (waits for the other racer)
                Vector2 a = toy.Point(0), b = toy.Point(1);
                float dir = Mathf.Sign(b.x - a.x);
                Vector2 start = a - new Vector2(dir * 1.0f, 0f) + new Vector2(0f, p.index * 0.25f);
                if (p.step == 0)
                {
                    Steer(p, start);
                    if ((pos - start).sqrMagnitude < 0.45f * 0.45f) p.step = 1;
                }
                else if (p.step == 1)
                {
                    Steer(p, start);
                    var r = p.race;
                    bool all = plays.TrueForAll(q => q.race != r || q.step >= 1);
                    if (all || Time.time > r.startBy) { r.started = true; foreach (var q in plays) if (q.race == r) { q.step = 2; q.refresh = 0f; } AudioManager.Instance?.PlayButton(); }
                }
                else
                {
                    Vector2 finish = b + new Vector2(dir * 1.2f, 0f);
                    Steer(p, p.step == 2 ? a + new Vector2(dir * 0.2f, 0f) : finish);
                    if (p.step == 2 && (pos.x - a.x) * dir > 0f) { p.step = 3; p.refresh = 0f; }
                    else if (p.step == 3 && (pos.x - b.x) * dir > 0f)
                    {
                        var r = p.race;
                        bool won = r.winner == null;
                        if (won) r.winner = fish;
                        bool raced = plays.FindAll(q => q.race == r).Count > 1 || !won;
                        if (won && raced)
                        {
                            CareFX.Pop(FishToy.Fx("fx_crown"), (Vector2)fish.transform.position + new Vector2(0f, 0.45f), "Plants", toy.Deco.SortBase + 9, 1.8f);
                            Rewards.Shells(4, (Vector2)fish.transform.position + new Vector2(0.3f, 0.7f));
                        }
                        Done(p, won ? (raced ? " WON THE CORAL RACE!" : " RAN THE CORAL RACETRACK!") : null, !won);
                    }
                }
                break;
            }

            case FishToy.Kind.Harp:
            {
                // glide across the strings from one side to the other; each string chimes as it's crossed
                Vector2 aim = toy.Aim;
                if (p.step == 1)
                    for (int k = 0; k < toy.PointCount; k++)
                    {
                        if ((p.taps & (1 << k)) != 0) continue;
                        if ((pos.x - toy.Point(k).x) * -p.side > 0f) { p.taps |= 1 << k; toy.Chime(k); }   // just crossed string k
                    }
                if (SwimThrough(p, aim, 1.3f, 1.6f, pos)) HarpDone(p);
                break;
            }
        }
    }

    // swim to one side of `centre`, then straight through it. True once through (the caller decides if it counts).
    bool SwimThrough(Play p, Vector2 centre, float lineUp, float past, Vector2 pos)
    {
        if (p.step == 0) FacingIn(p, centre, lineUp);
        Vector2 spot = p.step == 0 ? centre + new Vector2(p.side * lineUp, 0f) : centre - new Vector2(p.side * past, 0f);
        Steer(p, spot);
        if (p.step == 0 && (pos - spot).sqrMagnitude < 0.5f * 0.5f) { p.step = 1; p.refresh = 0f; }
        else if (p.step == 1 && Mathf.Sign(pos.x - centre.x) != p.side && Mathf.Abs(pos.x - centre.x) > 0.1f) return true;
        return false;
    }

    // a toy near a wall: line up on the side the fish can actually reach
    static void FacingIn(Play p, Vector2 centre, float off)
    {
        var cam = Camera.main; if (cam == null) return;
        float minX = cam.ViewportToWorldPoint(Vector3.zero).x + 0.6f, maxX = cam.ViewportToWorldPoint(Vector3.one).x - 0.6f;   // fish swim bounds
        float x = centre.x + p.side * off, back = centre.x - p.side * off;
        if ((x < minX || x > maxX) && back >= minX && back <= maxX) p.side = -p.side;
    }

    void Steer(Play p, Vector2 spot)
    {
        if (p.refresh > 0f) return;
        p.refresh = 0.35f;
        p.fish.ApproachPoint(spot);
    }

    void HarpDone(Play p)
    {
        var toy = p.toy; var fish = p.fish;
        if (Mathf.Abs(fish.transform.position.y - toy.Aim.y) > 0.8f) { Done(p, null); return; }
        if (toy.HarpCrossed())
        {
            Rewards.Shells(10, toy.Aim + Vector2.up * 0.9f);
            AudioManager.Instance?.PlaySparkle();
            CareFX.Bits(toy.Aim, 14, new[] { new Color(0.8f, 0.95f, 1f), new Color(1f, 0.9f, 0.6f), Color.white }, "Plants", toy.Deco.SortBase + 9, 0.9f);
            TaskToast.Show("A TIDE HARP CHORD!");
        }
        Done(p, " PLAYED THE TIDE HARP!");
    }

    void GeyserPearl(FishToy toy)
    {
        string day = System.DateTime.Now.ToString("yyyyMMdd");
        if (PlayerPrefs.GetString(K_GEYSER, "") == day) return;
        PlayerPrefs.SetString(K_GEYSER, day); PlayerPrefs.Save();
        Rewards.Pearls(1, toy.Aim + Vector2.up * 1.2f);
        TaskToast.Show("THE PEARL GEYSER GAVE A PEARL!");
    }

    int FreeClam(FishToy toy, Play self)
    {
        int n = Mathf.Max(1, toy.PointCount);
        for (int tries = 0; tries < 6; tries++)
        {
            int k = Random.Range(0, n);
            if (!plays.Exists(q => q != self && q.toy == toy && q.index == k)) return k;
        }
        return Random.Range(0, n);
    }

    // ------------------------------------------------------------------ start / finish
    [ContextMenu("Test: trick now")]
    public void Begin() => Begin(null);

    public void Begin(FishToy only)
    {
        if (plays.Count > 0) return;
        FishToy pick = only;
        if (pick == null)
        {
            int seen = 0;
            foreach (var t in FishToy.All) if (t != null && t.Ready && Random.Range(0, ++seen) == 0) pick = t;
        }
        if (pick == null || !pick.Ready) return;
        if (FishGreeting.Instance != null && FishGreeting.Instance.Active) return;
        var free = new List<FishController>();
        foreach (var f in FishController.All) if (Free(f, minTrust)) free.Add(f);
        if (free.Count == 0) return;
        for (int i = free.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var x = free[i]; free[i] = free[j]; free[j] = x; }
        int n = Mathf.Min(free.Count, pick.kind == FishToy.Kind.Race ? 2 : Random.Range(1, pick.players + 1));
        var race = pick.kind == FishToy.Kind.Race ? new Race { startBy = Time.time + 7f } : null;
        for (int i = 0; i < n; i++)
        {
            var f = free[i];
            var p = new Play { fish = f, toy = pick, refresh = 0f, giveUp = pick.players > 1 ? 26f : 14f, index = i, race = race };
            p.side = Mathf.Sign(f.transform.position.x - pick.Aim.x);
            if (p.side == 0f) p.side = 1f;
            if (pick.kind == FishToy.Kind.Harp && i > 0) p.side = -plays[i - 1].side;     // harp players come from both sides
            if (pick.kind == FishToy.Kind.Drums) p.index = i % Mathf.Max(1, pick.PointCount);
            plays.Add(p);
        }
    }

    void End(int i)
    {
        if (i < 0 || i >= plays.Count) return;
        plays.RemoveAt(i);                                   // (a bubble ring just drifts off and fades by itself)
    }

    void EndAll() { for (int i = plays.Count - 1; i >= 0; i--) End(i); }

    // what == null: the trick didn't count (missed the ring...). quiet: no reward line (lost the race still pays)
    void Done(Play p, string what, bool lostRace = false)
    {
        var f = p.fish; var toy = p.toy;
        plays.Remove(p);
        if (what == null && !lostRace) return;
        Rewards.Shells(toy.shells, (Vector2)f.transform.position + Vector2.up * 0.5f);
        FishLevels.AddXp(f, toy.xp);
        AudioManager.Instance?.PlaySparkle();
        string name = f.State != null ? FishDetailsUI.DisplayName(f.State.fishName).ToUpperInvariant() : "A FISH";
        string key = "pf_trick_toast_" + toy.kind;
        string day = System.DateTime.Now.ToString("yyyyMMdd");
        if (what != null && PlayerPrefs.GetString(key, "") != day)     // the first time each toy is played each day gets a toast
        {
            PlayerPrefs.SetString(key, day);
            TaskToast.Show(name + what);
        }
        DailyTasks.Report("trick");
        Played?.Invoke(f);
    }
}
