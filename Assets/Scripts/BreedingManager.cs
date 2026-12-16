using UnityEngine;
using System.Collections.Generic;

// Breeding is how the tank renews (there is NO death). When the tank is healthy
// and two trusting, well-fed adults are present, a choreographed courtship is
// STAGED and then a fry is born that inherits from the two parents. When it is
// born, its card opens automatically so the player can name it.
public class BreedingManager : MonoBehaviour
{
    [Header("Conditions")]
    public int   adultStage = 2;
    public float trustThreshold = 7f;
    public float hungerMax = 3f;
    public float algaeMax = 0.12f;       // glass coverage allowed (they won't breed in a grubby tank)
    public float bedHideHeight = 0.6f;
    public int   populationCap = 20;     // was 5: a tank of 5+ fish could never breed (2026-12-14)

    [Header("Courtship dance")]
    public float danceRadius = 0.95f;    // wide enough that two ~1.2u fish never overlap while circling
    public float danceSpeedDeg = 60f;    // slow, graceful loop (6 s per circle)
    public float danceDegrees = 360f;    // one full circle
    public float gatherTimeout = 6f;     // don't wait forever for a partner swimming in
    public float kissGap = 0f;           // extra nose gap at the finale (sprite padding already leaves ~4px)
    public float kissGlide = 0.9f;       // seconds to ease in from the ring to nose-to-nose
    public float finaleTime = 2.2f;      // hold nose-to-nose while the heart floats up
    public float heartScale = 1.6f;
    public float spawnDelay = 2f;

    [Header("Fry")]
    public float fryTrust = 1f;
    public float fryScaleMul = 0.6f;

    enum Phase { Idle, Gather, Circle, Finale, WaitingToSpawn }
    Phase phase = Phase.Idle;
    float timer;
    FishController pa, pb;
    Vector2 nestPos;
    float angA;          // pa's angle on the ring (deg); pb sits opposite (+180)
    float circled;       // degrees travelled so far
    bool heartShown;

    static readonly string[] NamePool = { "coral", "pip", "sunny", "nova", "echo", "fen", "koi", "luna", "reef", "sol" };

    void Update()
    {
        var env = TankEnvironment.Instance;
        var up = TankUpkeep.Instance;
        if (env == null || up == null) return;
        float dt = Time.deltaTime;

        switch (phase)
        {
            case Phase.Idle:
                if (ConditionsMet(env, up, out FishController a, out FishController b, out Seagrass bed))
                    BeginCourtship(a, b, bed.Base + new Vector2(0f, bed.WorldHeight * 0.5f));   // dance by the grass
                break;

            // 1) both swim (normal speed) to opposite sides of the nest and face each other
            case Phase.Gather:
                if (Aborted()) break;
                timer += dt;
                Steer(pa, Ring(angA), true);
                Steer(pb, Ring(angA + 180f), true);
                if ((pa.AtCourtTarget && pb.AtCourtTarget) || timer > gatherTimeout)
                {
                    phase = Phase.Circle; circled = 0f;
                }
                break;

            // 2) one slow circle around the nest, each facing its direction of travel
            case Phase.Circle:
                if (Aborted()) break;
                float step = Mathf.Min(danceSpeedDeg * dt, danceDegrees - circled);
                angA += step; circled += step;
                Circle(pa, angA);
                Circle(pb, angA + 180f);
                if (circled >= danceDegrees) { phase = Phase.Finale; timer = 0f; heartShown = false; }
                break;

            // 3) ease in nose-to-nose, a heart pops up and fades, then the fry arrives
            case Phase.Finale:
                if (Aborted()) break;
                timer += dt;
                float kissR = Mathf.Lerp(danceRadius, KissRadius(), Mathf.SmoothStep(0f, 1f, timer / kissGlide));
                Steer(pa, Ring(angA, kissR), true);
                Steer(pb, Ring(angA + 180f, kissR), true);
                if (!heartShown && timer >= kissGlide)
                {
                    heartShown = true;
                    var h = Heart.Spawn(nestPos + Vector2.up * 0.45f, heartScale);
                    if (h != null) { h.life = finaleTime; h.rise = 0.35f; }
                }
                if (timer >= kissGlide + finaleTime)
                {
                    EndCourtship();
                    timer = spawnDelay;
                    phase = Phase.WaitingToSpawn;
                }
                break;

            case Phase.WaitingToSpawn:
                timer -= dt;
                if (timer <= 0f && env.LightOn && env.PlayerActive)
                {
                    if (FishController.All.Count < populationCap && pa != null && pb != null)
                        SpawnFry(pa, pb, nestPos);
                    phase = Phase.Idle;
                }
                break;
        }
    }

    bool ConditionsMet(TankEnvironment env, TankUpkeep up, out FishController a, out FishController b, out Seagrass bed)
    {
        a = b = null; bed = null;
        if (!env.LightOn || !env.PlayerActive) return false;
        if (FishController.All.Count >= populationCap) return false;
        if (up.algae > algaeMax) return false;   // tall grass is shelter, not a reason to stop (only dirty water is)
        bed = up.TallestBed();
        if (bed == null || bed.height < bedHideHeight) return false;

        // the most trusting ready pair OF THE SAME SPECIES
        FishController best1 = null, best2 = null;
        float bestScore = -1f;
        var ready = new List<FishController>();
        foreach (var f in FishController.All)
        {
            var s = f.State;
            if (s.stage >= adultStage && s.trust >= trustThreshold && s.hunger <= hungerMax) ready.Add(f);
        }
        for (int i = 0; i < ready.Count; i++)
            for (int j = i + 1; j < ready.Count; j++)
            {
                if (FishSpecies.IdOf(ready[i]) != FishSpecies.IdOf(ready[j])) continue;
                float score = Mathf.Min(ready[i].State.trust, ready[j].State.trust);
                if (score > bestScore) { bestScore = score; best1 = ready[i]; best2 = ready[j]; }
            }
        if (best1 == null || best2 == null) return false;
        a = best1; b = best2;
        return true;
    }

    // ---- courtship dance -------------------------------------------------------------

    void BeginCourtship(FishController a, FishController b, Vector2 nest)
    {
        pa = a; pb = b;
        nestPos = ClampNest(nest);
        // whoever is further right takes the right-hand slot, so they don't cross paths
        angA = pa.transform.position.x >= pb.transform.position.x ? 0f : 180f;
        pa.EnterCourtship();
        pb.EnterCourtship();
        timer = 0f;
        phase = Phase.Gather;
        Debug.Log($"[Breeding] courtship begins: {pa.State.fishName} + {pb.State.fishName}");
    }

    bool Aborted()
    {
        if (pa != null && pb != null && pa.IsCourting && pb.IsCourting &&
            pa.State.stress <= 5f && pb.State.stress <= 5f) return false;
        EndCourtship();          // startled, removed, or stressed -> call it off
        phase = Phase.Idle;
        return true;
    }

    Vector2 Ring(float deg) => Ring(deg, danceRadius);
    Vector2 Ring(float deg, float r)
    {
        float a = deg * Mathf.Deg2Rad;
        return nestPos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    // Swim to `slot`; face the way you're going while travelling, face the partner once there.
    void Steer(FishController f, Vector2 slot, bool facePartnerOnArrival)
    {
        Vector2 p = f.transform.position;
        float face = (slot - p).magnitude > 0.3f || !facePartnerOnArrival ? slot.x - p.x : nestPos.x - p.x;
        f.SetCourtTarget(slot, face);
    }

    // Follow the ring; face along the circle's direction of travel (counter-clockwise).
    // The tangent's x is -sin(angle): left across the top, right across the bottom, so
    // each fish turns exactly twice per loop, at the sides — never back-and-forth.
    void Circle(FishController f, float deg)
    {
        float tangentX = -Mathf.Sin(deg * Mathf.Deg2Rad) * danceRadius;
        f.SetCourtTarget(Ring(deg), tangentX);
    }

    // ring radius at which the two noses are `kissGap` apart
    float KissRadius()
    {
        float half = Mathf.Max(HalfLength(pa), HalfLength(pb));
        return Mathf.Min(danceRadius, half + kissGap * 0.5f);
    }

    static float HalfLength(FishController f)
    {
        var sr = f != null ? f.GetComponent<SpriteRenderer>() : null;
        if (sr == null || sr.sprite == null) return 0.6f;
        return sr.sprite.bounds.extents.x * Mathf.Abs(f.transform.localScale.y);
    }

    // keep the whole dance (ring + fish + heart) inside the visible tank
    Vector2 ClampNest(Vector2 p)
    {
        var cam = Camera.main;
        if (cam == null) return p;
        Vector2 bl = cam.ViewportToWorldPoint(new Vector3(0f, 0f, 0f));
        Vector2 tr = cam.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
        float padX = danceRadius + 0.7f, padBottom = danceRadius + 0.9f, padTop = danceRadius + 1.1f;
        bl.x = TankSpace.Left; tr.x = TankSpace.Right;           // anywhere along the (two-screen) tank
        return new Vector2(Mathf.Clamp(p.x, bl.x + padX, tr.x - padX),
                           Mathf.Clamp(p.y, bl.y + padBottom, tr.y - padTop));
    }

    // In Play mode: right-click the BreedingManager component -> "Test: start courtship now"
    // to watch the dance without waiting for the breeding conditions.
    [ContextMenu("Test: start courtship now")]
    public void TestCourtship()
    {
        if (phase != Phase.Idle || FishController.All.Count < 2) return;
        var a = FishController.All[0]; var b = FishController.All[1];
        BeginCourtship(a, b, ((Vector2)a.transform.position + (Vector2)b.transform.position) * 0.5f);
    }

    // In Play mode: right-click -> hatch a fry from the first same-species pair right now (skips the dance).
    [ContextMenu("Test: hatch a fry now")]
    public void TestHatch()
    {
        var all = FishController.All;
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                if (FishSpecies.IdOf(all[i]) == FishSpecies.IdOf(all[j])) { SpawnFry(all[i], all[j], all[i].transform.position); return; }
    }

    void EndCourtship()
    {
        if (pa != null) pa.ExitCourtship();
        if (pb != null) pb.ExitCourtship();
    }

    void SpawnFry(FishController mum, FishController dad, Vector2 pos)
    {
        var motherGenes = FishGeneticsComponent.Ensure(mum).Export();
        var fatherGenes = FishGeneticsComponent.Ensure(dad).Export();
        // Validate before rewards/spawning. This adds no draws to the existing gameplay RNG.
        if (!motherGenes.IsValid || !fatherGenes.IsValid || motherGenes.baseSpecies != fatherGenes.baseSpecies) return;
        var newbornGenes = FishBreedingGenetics.Newborn(motherGenes, fatherGenes);
        bool firstBreeding = !mum.State.isParent || !dad.State.isParent;
        mum.State.isParent = dad.State.isParent = true;
        CurrencyManager.Instance?.Bred(pos, firstBreeding);
        var baby = Instantiate(mum.gameObject, pos + (Vector2)(Random.insideUnitCircle * 0.3f), Quaternion.identity);
        var motherIdentity = FishIdentity.EnsurePersistent(mum);
        var fatherIdentity = FishIdentity.EnsurePersistent(dad);
        FishIdentity.GetOrAdd(baby.transform).InitializeNew(FishCreationSource.Newborn,
            motherIdentity != null ? motherIdentity.Id : null, fatherIdentity != null ? fatherIdentity.Id : null);
        baby.name = "Fish (fry)";
        // Instantiate clones the mother's component: always replace with an independent newborn genome.
        FishGeneticsComponent.Ensure(baby.transform).Restore(newbornGenes);

        // Inherit colour: blend the parents' hue shift (+ a little variation).
        var mumRc = mum.GetComponent<FishRecolor>();
        var dadRc = dad.GetComponent<FishRecolor>();
        var babyRc = baby.GetComponent<FishRecolor>();
        if (babyRc != null && mumRc != null && dadRc != null)
        {
            babyRc.hueShift = Mathf.Repeat(Mathf.Lerp(mumRc.hueShift, dadRc.hueShift, 0.5f) + Random.Range(-0.04f, 0.04f), 1f);
            babyRc.saturation = Mathf.Lerp(mumRc.saturation, dadRc.saturation, 0.5f);
            babyRc.brightness = 1f;
            babyRc.Apply();
        }

        float babyScale = SwimAnimation.TrueScale(mum) * fryScaleMul;   // from mum's real size, not her depth-shrunk look
        baby.transform.localScale = new Vector3(babyScale, babyScale, 1f);

        float boldV   = Mathf.Clamp((mum.State.bold   + dad.State.bold)   * 0.5f + Random.Range(-1f, 1f), 0f, 10f);
        float socialV = Mathf.Clamp((mum.State.social + dad.State.social) * 0.5f + Random.Range(-1f, 1f), 0f, 10f);

        var babyState = baby.GetComponent<FishState>();
        babyState.ConfigureNewborn(PickName(), boldV, socialV, fryTrust);
        baby.GetComponent<FishController>().ExitCourtship();
        FishGameplayEvents.Emit(FishGameplayEventType.FishBorn, babyState,
            relatedFishId: motherIdentity != null ? motherIdentity.Id : null,
            secondRelatedFishId: fatherIdentity != null ? fatherIdentity.Id : null);
        FishGameplayEvents.Emit(FishGameplayEventType.FishBreedingCompleted, mum,
            relatedFishId: fatherIdentity != null ? fatherIdentity.Id : null);

        Debug.Log($"[Breeding] fry born: {babyState.fishName} (pop {FishController.All.Count}/{populationCap})");

        AudioManager.Instance?.PlayFryBorn();

        // The big moment: the egg pops up mid-screen, hatches, and the player names the newborn.
        HatchCelebration.Play(babyState, mum.State.fishName, dad.State.fishName, firstBreeding);
    }

    string PickName()
    {
        var used = new HashSet<string>();
        foreach (var f in FishController.All) used.Add(f.State.fishName);
        foreach (var n in NamePool) if (!used.Contains(n)) return n;
        return "fry" + Random.Range(100, 999);
    }
}
