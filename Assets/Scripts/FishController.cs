using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(FishState))]
public class FishController : MonoBehaviour
{
    public static readonly List<FishController> All = new List<FishController>();

    [Header("Swimming")]
    public float speed = 1.6f;
    public float restSpeed = 0.4f;
    public float scatterSpeed = 5f;
    public float arriveDistance = 0.2f;

    [Header("Rule thresholds (0..10)")]
    public float hungerToEat = 6f;
    public float energyToRest = 3f;
    public float energyToWake = 7f;   // keep resting until this — without the gap a tired fish
                                      // flip-flopped between reef and explore every few frames

    [Header("Eating")]
    public float mouthOffset = 0.55f;   // nose distance from the fish's centre (the food goes here)
    public float biteReach = 0.3f;      // nose-to-food distance that counts as a bite
    public float tiltRange = 1.2f;      // start angling toward the food this close
    public float maxTilt = 20f;         // degrees
    public float nibbleTilt = 12f;      // minimum nose-down dip right at the bite
    public float gulpTime = 0.35f;      // hold the nibble tilt briefly after eating
    public float approachAbove = 0.15f; // line up slightly above the food so the nose dips to it

    [Header("Courtship (choreographed by BreedingManager)")]
    public float courtSpeed = 1.8f;   // max swim speed while dancing — faster than the ring moves,
                                      // so the fish tracks it exactly, but never a dash

    public FishState State { get; private set; }
    public bool IsCourting => courting;
    public bool IsFeeding => chasing != null;
    public FoodPellet FeedingTarget => chasing;
    public bool IsSleepy => sleepy;
    public bool IsResting => resting;                            // settled at its rest spot
    public bool OnPath => path != null;                          // swimming a set route (e.g. through the castle)
    public bool IsScattering => scatterTimer > 0f;
    public bool HasPlayerApproach => playerApproachActive;
    public bool AtPlayerApproachDestination => playerApproachActive && Vector2.Distance(transform.position,target)<=arriveDistance;
    public bool CanNeuralExplore => CanNeuralInspect(target);
    public float BottomY { get { if (!boundsReady) CalcBounds(); return minY; } }   // lowest swim height at the front
    public FishDepth Depth { get; private set; }
    public bool AtCourtTarget => courting && Vector2.Distance(transform.position, courtTarget) < 0.06f;

    Vector2 target;
    bool playerApproachActive; // Ownership evidence only; never changes movement/RNG.
    float currentSpeed;
    float scatterTimer;
    bool resting;
    bool sleepy;          // in a rest cycle (entered at energyToRest, left at energyToWake)
    Vector2 restSpot;     // this fish's own place by the reef, spaced from the others
    bool courting;
    Vector2 courtTarget;
    float courtFace;
    SpriteRenderer sr;
    SwimAnimation anim;
    Vector2[] path;                                            // a set route to swim (SwimPath)
    int pathIdx;
    float pathSpeed;
    System.Action<FishController> pathDone;
    FoodPellet chasing;   // the piece being eaten this frame (null when not feeding)
    float foodSide = 1f;  // which side of the food we line our mouth up from (+1 = right)
    float gulpT, gulpTilt;
    float minX, maxX, minY, maxY;
    bool boundsReady;

    // State is resolved in Awake (before OnEnable) so a freshly Instantiate'd fry
    // is never present in All with a null State (breeding clones read All immediately).
    void Awake()
    {
        State = GetComponent<FishState>();
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<SwimAnimation>();
        Depth = GetComponent<FishDepth>();
        if (Depth == null) Depth = gameObject.AddComponent<FishDepth>();   // every fish swims at a depth
    }

    void OnEnable()  { All.Add(this); }
    void OnDisable() { All.Remove(this); Finpals.NeuralShadow.NeuralLivePilot.Cancel(this,"Disabled",true); }

    void Start()
    {
        currentSpeed = speed;
        CalcBounds();
        PickNewTarget();
    }

    void CalcBounds()
    {
        Camera cam = Camera.main;
        Vector2 bl = cam.ViewportToWorldPoint(new Vector3(0, 0, 0));
        Vector2 tr = cam.ViewportToWorldPoint(new Vector3(1, 1, 0));
        float margin = 0.6f;
        minX = bl.x + margin; maxX = tr.x - margin;
        minY = bl.y + margin; maxY = tr.y - margin;
        boundsReady = true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Finpals.NeuralShadow.NeuralLivePilot.EnsurePromotedCapabilities(this);
        int neuralAction=Finpals.NeuralShadow.NeuralLivePilot.Prepare(this,out Vector2 neuralPoint);

        if (scatterTimer > 0f)
        {
            if(neuralAction==4)Finpals.NeuralShadow.NeuralLivePilot.Executed(this,4);
            scatterTimer -= dt;
            if (scatterTimer <= 0f) currentSpeed = speed;
            MoveToward(target);
            State.SpendEnergy(dt);
            return; // fleeing overrides everything
        }

        // Following a set route (a decoration leading the fish through it): swim point to point,
        // unhurried, then carry on as normal. Hunger / rest wait until it's through.
        if (path != null)
        {
            currentSpeed = pathSpeed;
            Vector2 wp = path[pathIdx];
            MoveToward(wp);
            State.lastAction = "explore";
            State.SpendEnergy(dt);
            if (Vector2.Distance(transform.position, wp) < 0.06f && ++pathIdx >= path.Length)
            {
                var done = pathDone;
                path = null; pathDone = null;
                currentSpeed = speed;
                PickNewTarget();
                done?.Invoke(this);
            }
            return;
        }

        // Courtship is choreographed by BreedingManager, which hands each partner a target
        // point and a facing every frame (gather -> circle -> nose-to-nose). The fish just
        // swims there at a capped, natural speed — no dashing — and faces as told.
        if (courting)
        {
            if (anim != null) anim.FaceToward(courtFace);
            transform.position = Vector2.MoveTowards(transform.position, courtTarget, courtSpeed * dt);
            State.lastAction = "court";
            State.sawFollow = true;   // circling a partner reads as following -> reveals Social
            return;
        }

        resting = false;

        // Rest cycle with hysteresis: get sleepy at energyToRest, stay until energyToWake.
        Transform reef = TankEnvironment.Instance != null ? TankEnvironment.Instance.reef : null;
        if (reef == null) sleepy = false;
        else if (!sleepy && State.energy <= energyToRest) { sleepy = true; restSpot = PickRestSpot(reef.position); }
        else if (sleepy && State.energy >= energyToWake) { sleepy = false; PickNewTarget(); }

        // Plain rules for now — the brain replaces this whole block in Stage 3.
        FoodPellet food = State.hunger >= hungerToEat ? NearestFood() : null;
        chasing = food;
        if (food != null)
        {
            if(neuralAction==3)Finpals.NeuralShadow.NeuralLivePilot.Executed(this,3);
            playerApproachActive=false;
            // Line the MOUTH up with the food (not the body centre): aim for a spot beside it,
            // on whichever side we're already on (with a dead band so it never flip-flops).
            Vector2 fp = food.transform.position;
            float rel = transform.position.x - fp.x;
            if (rel > 0.25f) foodSide = 1f; else if (rel < -0.25f) foodSide = -1f;
            // a little above the food: the nose dips down to it (and the body stays clear of the floor)
            target = ClampToTank(fp + new Vector2(foodSide * mouthOffset, approachAbove));
            State.lastAction = "seek_food";
            currentSpeed = speed;
            State.SpendEnergy(dt);
        }
        else if (sleepy)
        {
            playerApproachActive=false;
            if(neuralAction==2)Finpals.NeuralShadow.NeuralLivePilot.Executed(this,2);
            target = restSpot;
            State.lastAction = "rest";
            currentSpeed = restSpeed;
            if (Vector2.Distance(transform.position, restSpot) < 0.35f)
            {
                resting = true;
                State.RecoverEnergy(dt);
                State.sawReefVisit = true;
                State.sawRest = true;
            }
        }
        else
        {
            if(neuralAction==1)Finpals.NeuralShadow.NeuralLivePilot.Executed(this,1);
            if(neuralAction==5)Finpals.NeuralShadow.NeuralLivePilot.Executed(this,5);
            State.lastAction = "explore";
            currentSpeed = speed;
            State.SpendEnergy(dt);
        }

        // The opt-in pilot only steers unclaimed exploration. Keep the controller's
        // wander target intact so every fallback resumes its normal path immediately.
        if(neuralAction==6&&!Finpals.NeuralShadow.NeuralLivePilot.RevalidateSocial(this,out neuralPoint))neuralAction=0;
        bool neuralInspect=(neuralAction==6||neuralAction==7||neuralAction==8) && chasing==null && !sleepy;
        if(neuralInspect)Finpals.NeuralShadow.NeuralLivePilot.Executed(this,neuralAction);
        if(neuralInspect&&neuralAction==6)State.lastAction="socialize";
        MoveToward(neuralInspect?neuralPoint:target);

        if (chasing != null) { if (FeedStep(chasing)) PickNewTarget(); }
        else if (!neuralInspect && Vector2.Distance(transform.position, target) <= arriveDistance && !resting)
        {
            if(playerApproachActive)Finpals.NeuralShadow.NeuralLivePilot.PlayerApproachCompleted(this);
            PickNewTarget();
        }

        if (gulpT > 0f) { gulpT -= dt; if (anim != null) anim.SetTilt(gulpTilt); }
    }

    // Closing in on food: keep the nose on it, angle toward it, and bite when the mouth
    // reaches it (a quick nose-down nibble). Returns true when the piece was eaten.
    bool FeedStep(FoodPellet food)
    {
        Vector2 p = transform.position, fp = food.transform.position;
        if (anim != null) anim.FaceToward(fp.x - p.x);
        float facing = sr != null && sr.flipX ? -1f : 1f;
        float shown = (anim != null ? anim.ShownTilt : 0f) * Mathf.Deg2Rad;       // nose follows the drawn tilt
        Vector2 nose = p + new Vector2(facing * mouthOffset * Mathf.Cos(shown), mouthOffset * Mathf.Sin(shown));
        float toFood = Vector2.Distance(nose, fp);

        float tilt = 0f;
        if (Vector2.Distance(p, fp) < tiltRange + mouthOffset)
        {
            tilt = Mathf.Atan2(fp.y - p.y, Mathf.Abs(fp.x - p.x) + 0.001f) * Mathf.Rad2Deg;
            if (toFood < 0.45f && Mathf.Abs(tilt) < nibbleTilt) tilt = -nibbleTilt;   // dip to nibble
            tilt = Mathf.Clamp(tilt, -maxTilt, maxTilt);
            if (anim != null) anim.SetTilt(tilt);
        }

        if (toFood > biteReach || !food.Eat()) return false;
        bool wasHungry = State.hunger >= hungerToEat;
        State.Ate();
        CurrencyManager.Instance?.FishAte(fp, wasHungry);
        Finpals.NeuralShadow.NeuralLivePilot.FoodConsumed(this,food);
        gulpTilt = Mathf.Clamp(tilt - 8f, -maxTilt, maxTilt);   // the bite: dip a little further
        gulpT = gulpTime;
        return true;
    }

    void MoveToward(Vector2 point)
    {
        var env = TankEnvironment.Instance;
        float mul = env != null ? env.SwimSpeedMultiplier : 1f;   // sleepier at night
        if (Depth != null) mul *= Depth.SpeedFactor;              // further back looks slower
        // Face toward the destination (stable heading), not the noisy per-frame velocity.
        if (anim != null) anim.FaceToward(point.x - transform.position.x);
        transform.position = Vector2.MoveTowards(transform.position, point, currentSpeed * mul * Time.deltaTime);
    }

    // An area fish should wander around rather than through (the title screen keeps them out of
    // the logo so it stays readable). Only affects where they choose to swim next.
    public static Rect? KeepOut;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetKeepOut() { KeepOut = null; }

    void PickNewTarget()
    {
        playerApproachActive=false;
        Vector2 from = transform.position;
        for (int i = 0; i < 8; i++)
        {
            target = ClampToTank(new Vector2(Random.Range(minX, maxX), Random.Range(minY, maxY)));
            if (KeepOut == null || !Crosses(KeepOut.Value, from, target)) return;
        }
    }

    // does the straight swim from a to b pass through r?
    static bool Crosses(Rect r, Vector2 a, Vector2 b)
    {
        for (int i = 1; i <= 10; i++) if (r.Contains(Vector2.Lerp(a, b, i / 10f))) return true;
        return false;
    }

    // A resting place tucked into the seagrass (or near the rest area if there's no grass),
    // as far as possible from other resting fish, so tired fish settle side by side.
    Vector2 PickRestSpot(Vector2 reef)
    {
        if (!boundsReady) CalcBounds();
        var beds = TankUpkeep.Instance != null ? TankUpkeep.Instance.Beds : null;
        Vector2 best = reef; float bestGap = -1f;
        for (int i = 0; i < 12; i++)
        {
            Vector2 c;
            Seagrass bed = beds != null && beds.Count > 0 ? beds[Random.Range(0, beds.Count)] : null;
            if (bed != null && bed.WorldHeight > 0.8f)
                c = bed.Base + new Vector2(Random.Range(-0.4f, 0.4f) * bed.Width, Random.Range(0.5f, Mathf.Min(bed.WorldHeight * 0.6f, 2.2f)));
            else
                c = reef + new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(0.1f, 0.7f));
            c = ClampToTank(c);
            float gap = float.MaxValue;
            foreach (var f in All)
                if (f != this && f.sleepy) gap = Mathf.Min(gap, Vector2.Distance(c, f.restSpot));
            if (gap > bestGap) { bestGap = gap; best = c; }
            if (gap > 1.4f) break;
        }
        return best;
    }

    public FoodPellet NearestFood()
    {
        FoodPellet nearest = null; float best = float.MaxValue;
        foreach (FoodPellet f in FoodPellet.All)
        {
            float d = Vector2.Distance(transform.position, f.transform.position);
            if (d < best) { best = d; nearest = f; }
        }
        return nearest;
    }

    public FishController NearestFriend()
    {
        FishController nearest = null; float best = float.MaxValue;
        foreach (FishController f in All)
        {
            if (f == this) continue;
            float d = Vector2.Distance(transform.position, f.transform.position);
            if (d < best) { best = d; nearest = f; }
        }
        return nearest;
    }

    // ---- Courtship control (called by BreedingManager) ----
    // Swim this route point by point (speedMul x normal speed), then call done.
    public void SwimPath(Vector2[] points, float speedMul, System.Action<FishController> done)
    {
        if (points == null || points.Length == 0) return;
        playerApproachActive=false;
        Finpals.NeuralShadow.NeuralLivePilot.Cancel(this,"ScriptedRoute");
        path = points; pathIdx = 0; pathDone = done;
        pathSpeed = speed * speedMul;
    }

    public void CancelPath() { path = null; pathDone = null; currentSpeed = speed; }

    public void EnterCourtship()
    {
        playerApproachActive=false;
        Finpals.NeuralShadow.NeuralLivePilot.Cancel(this,"Courtship");
        CancelPath();
        courting = true;
        courtTarget = transform.position;
        courtFace = 0f;
    }

    // Where to swim this frame, and which way to face (sign of worldDx; ~0 = keep facing).
    public void SetCourtTarget(Vector2 point, float faceDx)
    {
        courtTarget = point;
        courtFace = faceDx;
    }
    public void ExitCourtship() { courting = false; }

    // ---- Gestures ----
    public void Scatter(Vector2 from)
    {
        playerApproachActive=false;
        Finpals.NeuralShadow.NeuralLivePilot.Cancel(this,"ScatterRestart");
        courting = false; // being startled breaks off courtship
        CancelPath();     // ...and any route it was swimming
        if (!boundsReady) CalcBounds();
        Vector2 away = ((Vector2)transform.position - from).normalized;
        if (away == Vector2.zero) away = Random.insideUnitCircle.normalized;
        target = ClampToTank((Vector2)transform.position + away * 3f);
        currentSpeed = scatterSpeed;
        scatterTimer = 1.2f;
        State.Startled();
    }

    public void ApproachPoint(Vector2 point)
    {
        if (scatterTimer > 0f || courting) return;
        Finpals.NeuralShadow.NeuralLivePilot.Cancel(this,"PlayerInteraction");
        playerApproachActive=true;
        if (!boundsReady) CalcBounds();
        target = ClampToTank(point + Random.insideUnitCircle * 0.5f);
        if (Depth != null) Depth.ComeForward(4f);                 // swims up to the front glass
    }

    public bool CanNeuralInspect(Vector2 point)
    {
        if(!float.IsFinite(point.x)||!float.IsFinite(point.y)||Camera.main==null)return false;
        if(!boundsReady)CalcBounds();
        return Vector2.Distance(ClampToTank(point),point)<0.001f &&
            (!KeepOut.HasValue||(!KeepOut.Value.Contains(point)&&!Crosses(KeepOut.Value,transform.position,point)));
    }

    public bool CanNeuralSeekFood(FoodPellet food)
    {
        if(food==null)return false;
        Vector2 fp=food.transform.position;
        float rel=transform.position.x-fp.x;
        float side=rel>.25f?1f:rel<-.25f?-1f:foodSide;
        return CanNeuralInspect(fp+new Vector2(side*mouthOffset,approachAbove));
    }

    Vector2 ClampToTank(Vector2 p)
    {
        float lift = Depth != null ? Depth.FloorLift : 0f;        // the floor rises toward the back
        return new Vector2(Mathf.Clamp(p.x, minX, maxX), Mathf.Clamp(p.y, Mathf.Min(minY + lift, maxY), maxY));
    }
}
