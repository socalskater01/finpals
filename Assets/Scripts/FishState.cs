using UnityEngine;

// The complete state of one fish — exactly the fields the brain will read in Stage 3.
// In Stage 2 everything here is plain rules. Nothing is AI.
public class FishState : MonoBehaviour
{
    [Header("Identity")]
    public string fishName = "mira";

    [Header("Drives / needs (0..10)")]
    public float hunger = 3f;     // higher = hungrier
    public float energy = 7f;     // higher = more rested
    public float stress = 1f;     // higher = more stressed
    public float curiosity = 5f;

    [Header("Traits — who they are (0..10, positions not amounts)")]
    public float bold = 5f;       // shy(0) .. bold(10)
    public float social = 5f;     // solo(0) .. social(10)

    [Header("Bond")]
    public float trust = 2f;      // builds slowly, barely decays

    [Header("Life")]
    public int stage = 0;         // 0 fry, 1 juvenile, 2 adult, 3 elder
    public float growth = 0f;     // 0..1 toward next stage

    [Header("Last decision (brain fills 'certainty' in Stage 3)")]
    public string lastAction = "explore";
    public float certainty = 1f;

    [Header("Revealed-by-watching flags (the card stays blank until the fish shows it)")]
    public bool sawDart, sawFollow, sawReefVisit;      // traits: bold/shy, social/solo, curious/cautious
    public bool sawEat, sawRest, sawStress, sawTrust;  // needs: fullness, energy, stress, trust
    public bool isParent;                              // has had a fry (roster discovery)

    [Header("Tuning")]
    public float hungerPerSec = 0.06f;
    public float stressCalmPerSec = 0.15f;
    public float growthPerSec = 0.03f;

    static readonly string[] StageNames = { "fry", "juvenile", "adult", "elder" };
    float boldTarget = 5f, socialTarget = 5f;

    public string StageName => StageNames[Mathf.Clamp(stage, 0, 3)];
    public bool IsElder => stage >= 3;

    void Start()
    {
        // Normal creation paths have already initialized identity. This covers debug fish;
        // explicitly marked Hatchery previews remain nonpersistent.
        FishIdentity.EnsurePersistent(this);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        hunger = Mathf.Clamp(hunger + hungerPerSec * dt, 0f, 10f);
        stress = Mathf.MoveTowards(stress, 0f, stressCalmPerSec * dt);

        bold   = Mathf.MoveTowards(bold,   boldTarget,   0.05f * dt);
        social = Mathf.MoveTowards(social, socialTarget, 0.05f * dt);

        float curiosityTarget = Mathf.Lerp(7f, 2f, stress / 10f);
        curiosity = Mathf.MoveTowards(curiosity, curiosityTarget, 0.2f * dt);

        if (stress >= 3f) sawStress = true;   // it has visibly been upset
        if (trust >= 5f) sawTrust = true;     // it has clearly warmed to you

        var env = TankEnvironment.Instance;
        if (!IsElder && env != null && env.LightOn && env.PlayerActive)
        {
            growth += growthPerSec * dt;
            if (growth >= 1f)
            {
                growth = 0f;
                stage = Mathf.Min(stage + 1, 3);
                CurrencyManager.Instance?.StageReached(this, stage);
                FishGameplayEvents.Emit(FishGameplayEventType.FishStageChanged, this, value: stage);
            }
        }
    }

    // ---- Player-driven events ----
    public void Ate()
    {
        hunger = 0f;
        sawEat = true;
        trust = Mathf.Clamp(trust + 0.6f, 0f, 10f);
        boldTarget = Mathf.Clamp(boldTarget + 0.1f, 0f, 10f);
        socialTarget = Mathf.Clamp(socialTarget + 0.1f, 0f, 10f);
        AudioManager.Instance?.PlayEat();
        FishGameplayEvents.Emit(FishGameplayEventType.FishFed, this);
        DailyTasks.ReportFish("feed_fish", this);
    }

    public void CalmTouch(float dt)
    {
        stress = Mathf.MoveTowards(stress, 0f, 0.8f * dt);
        trust = Mathf.Clamp(trust + 0.2f * dt, 0f, 10f);
        sawTrust = true;                      // it came to your hand
        socialTarget = Mathf.Clamp(socialTarget + 0.05f * dt, 0f, 10f);
    }

    public void Startled()
    {
        stress = Mathf.Clamp(stress + 3f, 0f, 10f);
        trust = Mathf.Clamp(trust - 0.5f, 0f, 10f);
        boldTarget = Mathf.Clamp(boldTarget - 0.1f, 0f, 10f);
        socialTarget = Mathf.Clamp(socialTarget - 0.1f, 0f, 10f);
        sawDart = true;
        sawStress = true;
        lastAction = "flee";
        FishGameplayEvents.Emit(FishGameplayEventType.FishStartled, this);
    }

    public void SpendEnergy(float dt)  { energy = Mathf.MoveTowards(energy, 0f,  0.15f * dt); }
    public void RecoverEnergy(float dt){ energy = Mathf.MoveTowards(energy, 10f, 0.5f  * dt); }

    // Stage 2c: initialise a newly-bred fry. Sets the inherited traits AND their
    // internal targets so inheritance doesn't slowly drift back to the default 5.
    public void ConfigureNewborn(string newName, float boldV, float socialV, float startTrust)
    {
        fishName = newName;
        stage = 0; growth = 0f;
        hunger = 3f; energy = 7f; stress = 0f; curiosity = 5f;
        bold = boldV; social = socialV;
        boldTarget = boldV; socialTarget = socialV;
        trust = Mathf.Clamp(startTrust, 0f, 10f);
        certainty = 1f; lastAction = "explore";
        sawDart = sawFollow = sawReefVisit = false;
        sawEat = sawRest = sawStress = sawTrust = isParent = false;
    }

    // Bring a saved fish back exactly as it was (TankSave).
    public void Restore(FishSave s)
    {
        fishName = s.name;
        hunger = s.hunger; energy = s.energy; stress = s.stress; curiosity = s.curiosity;
        bold = s.bold; social = s.social; boldTarget = s.bold; socialTarget = s.social;
        trust = s.trust; stage = s.stage; growth = s.growth;
        sawDart = s.sawDart; sawFollow = s.sawFollow; sawReefVisit = s.sawReefVisit;
        sawEat = s.sawEat; sawRest = s.sawRest; sawStress = s.sawStress; sawTrust = s.sawTrust; isParent = s.isParent;
    }

    // Stage 2d: seed a starting fish from a FishSpec chosen in the Hatchery.
    // Sets name + trait positions (and their targets) without disturbing the
    // default needs/stage, so the pair still grow up and can breed later.
    public void SetupInitial(string newName, float boldSeed, float socialSeed)
    {
        fishName = newName;
        bold = boldSeed; social = socialSeed;
        boldTarget = boldSeed; socialTarget = socialSeed;
    }
}
