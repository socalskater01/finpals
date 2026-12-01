using UnityEngine;
using System.Collections.Generic;

// Tank upkeep: algae (blotchy patches on the glass, see AlgaeLayer) and the seagrass
// beds. Neglect is felt by the fish ONLY through the existing stress/trust fields
// (no new state-sentence data) so the Stage 3 brain senses it purely via stress.
public class TankUpkeep : MonoBehaviour
{
    public static TankUpkeep Instance { get; private set; }

    [Header("Algae 0..1 = how much of the glass is covered (read-only, from AlgaeLayer)")]
    [Range(0f, 1f)] public float algae = 0f;

    [Header("Neglect -> fish stress/trust")]
    public float algaeStressThreshold = 0.25f;     // a quarter of the glass blotched -> fish get stressed
    public float overgrownThreshold = 0.85f;
    public float neglectStressPerSec = 0.30f;      // > FishState.stressCalmPerSec so stress rises while dirty
    public float neglectTrustPerSec = 0.02f;       // slow trust erosion under SUSTAINED neglect
    public float sustainedNeglectTime = 6f;

    public List<Seagrass> Beds => Seagrass.All;                    // every bed in the tank (SeagrassGarden adds / removes them)
    public AlgaeLayer Algae { get; private set; }
    float neglectTimer;

    void Awake() { Instance = this; }

    void Start()
    {
        var go = new GameObject("AlgaeGlass");
        go.transform.SetParent(transform, false);
        Algae = go.AddComponent<AlgaeLayer>();
    }

    void Update()
    {
        if (Algae != null) algae = Algae.Coverage;
        ApplyNeglect(Time.deltaTime);
    }

    // In Play mode: right-click TankUpkeep -> fast-forward a neglected tank to see/test cleaning.
    [ContextMenu("Test: add 2 minutes of algae growth")]
    public void TestGrowAlgae() { if (Algae != null) Algae.Simulate(120f); }

    public float MaxBedHeight()
    {
        float m = 0f; foreach (var b in Beds) if (b != null) m = Mathf.Max(m, b.height); return m;
    }
    public bool Overgrown => MaxBedHeight() > overgrownThreshold;

    public Seagrass TallestBed()
    {
        Seagrass best = null; float h = -1f;
        foreach (var b in Beds) if (b != null && b.height > h) { h = b.height; best = b; }
        return best;
    }

    // Dirty tank gently raises stress; sustained neglect slowly lowers trust.
    // Clean tank does nothing here, so FishState relaxes stress as normal.
    void ApplyNeglect(float dt)
    {
        bool dirty = algae > algaeStressThreshold || Overgrown;
        if (dirty)
        {
            neglectTimer += dt;
            foreach (var f in FishController.All)
            {
                var s = f.State;
                s.stress = Mathf.Clamp(s.stress + neglectStressPerSec * dt, 0f, 10f);
                if (neglectTimer >= sustainedNeglectTime)
                    s.trust = Mathf.Clamp(s.trust - neglectTrustPerSec * dt, 0f, 10f);
            }
        }
        else neglectTimer = 0f;
    }

    // ---- gesture entry points (called by TankManager) ----

    // The bed a drag STARTED on, or null => the drag wipes algae instead.
    public Seagrass BedAt(Vector2 world)
    {
        foreach (var b in Beds) if (b != null && b.ContainsColumn(world)) return b;
        return null;
    }

    // A swipe on the glass begins (TankManager): remember how dirty it was.
    public void BeginWipe()
    {
        strokeStartCoverage = Algae != null ? Algae.Coverage : 0f;
        strokeCleaned = 0f;
        strokePaid = false;
    }

    // Clears algae only along the finger's path this frame. A swipe that really cleans a
    // dirty glass earns shells once (CurrencyManager decides the thresholds).
    public void WipeAlgae(Vector2 fromWorld, Vector2 toWorld)
    {
        if (Algae == null) return;
        float before = Algae.Coverage;
        Algae.Wipe(fromWorld, toWorld);
        algae = Algae.Coverage;
        strokeCleaned += Mathf.Max(0f, before - algae);

        var cm = CurrencyManager.Instance;
        if (!strokePaid && cm != null && strokeStartCoverage >= cm.wipeDirtyCoverage && strokeCleaned >= cm.wipeMinCleaned)
        {
            strokePaid = true;
            cm.GlassWiped(toWorld);
        }
    }
    float strokeStartCoverage, strokeCleaned;
    bool strokePaid = true;

    // A trim swipe begins on a seagrass bed.
    public void BeginTrim() { trimCut = 0f; trimPaid = false; }

    // Cut the blades the finger crosses this frame. A swipe that really cuts pays shells once;
    // every bit cut also counts toward the next pearl (CurrencyManager).
    public void TrimBed(Seagrass bed, Vector2 fromWorld, Vector2 toWorld)
    {
        float cut = bed.Cut(fromWorld, toWorld);
        if (cut <= 0f) return;
        trimCut += cut;
        var cm = CurrencyManager.Instance;
        if (cm == null) return;
        cm.GrassCut(cut, toWorld);
        if (!trimPaid && trimCut >= cm.trimMinCut) { trimPaid = true; cm.GrassTrimmed(toWorld); }
    }
    float trimCut;
    bool trimPaid = true;
}
