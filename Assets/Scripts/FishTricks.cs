using UnityEngine;

// FISH TRICKS: now and then a fish that trusts you plays with a toy from OLIVE - it lines up on one
// side of the HOOP and swims through it, or nudges the BALL so it pops up. Each trick gives the fish
// a little care XP and you a few shells. Steering only (FishController.ApproachPoint, the same call
// as hold-to-call), so the frozen fish brain is untouched; any touch on the screen cancels it.
// Added by EconomyHub (tank only).
public class FishTricks : MonoBehaviour
{
    public static FishTricks Instance { get; private set; }
    public static event System.Action<FishController> Played;     // a fish just did a trick (requests listen)

    public Vector2 every = new Vector2(45f, 100f);   // seconds between tricks
    public float minTrust = 3.5f;
    public int shells = 3, xp = 2;

    FishController fish;
    FishToy toy;
    int step;
    float wait, refresh, giveUp, side;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; Played = null; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void Start() { wait = Random.Range(20f, 40f); }

    public bool Busy => fish != null;

    static bool Free(FishController f, float trust) =>
        f != null && f.isActiveAndEnabled && f.State != null && f.State.trust >= trust &&
        !f.IsFeeding && !f.IsSleepy && !f.IsCourting && !f.IsScattering && !f.OnPath && f.State.hunger < f.hungerToEat;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Input.GetMouseButton(0) || Input.touchCount > 0) { fish = null; return; }   // your own touch wins
        if (fish == null)
        {
            wait -= dt;
            if (wait > 0f || EconomyHub.TankBusy) return;
            wait = Random.Range(every.x, every.y);
            Begin();
            return;
        }
        if (!Free(fish, 0f) || toy == null || !toy.Ready) { fish = null; return; }
        giveUp -= dt;
        if (giveUp <= 0f) { fish = null; return; }

        Vector2 aim = toy.Aim, p = fish.transform.position;
        refresh -= dt;
        if (toy.kind == FishToy.Kind.Hoop)
        {
            // 0: line up beside the hoop  1: swim through to the other side
            Vector2 spot = step == 0 ? aim + new Vector2(side * 1.2f, 0f) : aim - new Vector2(side * 1.5f, 0f);
            if (refresh <= 0f) { refresh = 0.35f; fish.ApproachPoint(spot); }
            if (step == 0 && (p - spot).sqrMagnitude < 0.5f * 0.5f) { step = 1; refresh = 0f; }
            else if (step == 1 && Mathf.Sign(p.x - aim.x) != side && Mathf.Abs(p.x - aim.x) > 0.1f)
                Done(Mathf.Abs(p.y - aim.y) < 0.6f ? " SWAM THROUGH THE HOOP!" : null);
        }
        else
        {
            Vector2 spot = aim + new Vector2(side * 0.35f, 0.2f);
            if (refresh <= 0f) { refresh = 0.35f; fish.ApproachPoint(spot); }
            if ((p - aim).sqrMagnitude < 0.55f * 0.55f) { toy.Bop(); Done(" BOPPED THE BALL!"); }
        }
    }

    [ContextMenu("Test: trick now")]
    public void Begin()
    {
        FishToy pick = null;
        int seen = 0;
        foreach (var t in FishToy.All) if (t != null && t.Ready && Random.Range(0, ++seen) == 0) pick = t;
        if (pick == null) return;
        FishController best = null;
        foreach (var f in FishController.All)
            if (Free(f, minTrust) && (best == null || Random.value < 0.4f)) best = f;
        if (best == null) return;
        if (FishGreeting.Instance != null && FishGreeting.Instance.Active) return;
        fish = best; toy = pick; step = 0; refresh = 0f; giveUp = 14f;
        side = Mathf.Sign(fish.transform.position.x - toy.Aim.x);
        if (side == 0f) side = 1f;
    }

    void Done(string what)
    {
        var f = fish; fish = null;
        if (what == null) return;                      // missed the ring: no trick this time
        Rewards.Shells(shells, (Vector2)f.transform.position + Vector2.up * 0.5f);
        FishLevels.AddXp(f, xp);
        AudioManager.Instance?.PlaySparkle();
        string name = f.State != null ? FishDetailsUI.DisplayName(f.State.fishName).ToUpperInvariant() : "A FISH";
        string day = System.DateTime.Now.ToString("yyyyMMdd");
        if (PlayerPrefs.GetString("pf_trick_toast", "") != day)     // the first trick of the day gets a toast
        {
            PlayerPrefs.SetString("pf_trick_toast", day);
            TaskToast.Show(name + what);
        }
        DailyTasks.Report("trick");
        Played?.Invoke(f);
    }
}
