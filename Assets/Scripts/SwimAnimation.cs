using UnityEngine;

// Rig motion for a sliced fish: the BODY stays still and only the tail + fins
// gently rotate around their joints. Also owns facing (flipX) with a deadzone so
// the fish only turns on a real horizontal move (no left/right twitch). Sway scales
// mildly with the fish's actual movement speed. Never touches position.
public class SwimAnimation : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public Transform tr;
        public SpriteRenderer sr;
        public float amplitudeDeg = 10f;
        public float speed = 3f;
        public float phase = 0f;
        [HideInInspector] public Vector3 baseLocalPos;
    }

    [Header("Swim cycle (frame mode — preferred for native pixel art)")]
    public Sprite[] swimFrames;   // pre-drawn cycle: identical body, only tail/fins bend a pixel or two,
                                  // each frame with its own clean outline (no live rotation = no pixel crawl)
    public float frameFps = 7f;   // at cruise speed; slower when drifting

    [Header("Tilt (pre-drawn tilted copies of the swim cycle, e.g. when nibbling food)")]
    public Sprite[] tiltUpSmall, tiltUpBig, tiltDownSmall, tiltDownBig;   // +/-tiltStep, +/-2*tiltStep
    public float tiltStep = 10f;        // degrees per tilt level
    public float tiltSpeed = 90f;       // degrees/sec easing toward the requested tilt
    public float tiltHysteresis = 2.5f; // degrees past a level boundary before the drawn frame set
                                        // changes — stops 0/10 deg flicker when hovering at 5 deg
    public float minLevelHold = 0.15f;  // never swap tilt sets faster than this

    [Header("Heading tilt (nose follows the swim direction when climbing / diving)")]
    public bool headingTilt = true;     // off for upright swimmers (seahorse, seadragon)
    [Range(0f, 1.5f)] public float headingTiltGain = 0.6f;   // drawn tilt per degree of climb angle
    public float headingMinSpeed = 0.25f;   // drifting slower than this stays level

    [Header("Turnaround: a head-first bend (pre-drawn, fish_turn_frames.py)")]
    public Sprite[] turnFrames;         // turn_in: the head swings round first (old facing), widest first
    public Sprite[] turnOutFrames;      // turn_out: after the flip the tail catches up (played tightest first)
    public Sprite turnFor;              // the swim frame they were made from: when the swim set is
                                        // swapped (a puffed pufferfish) they no longer fit, so turns flip instantly
    public float turnFrameTime = 0.05f;      // 4 frames each way: ~0.4 s for a whole turn

    [System.Serializable]
    public class FrameSet
    {
        public Sprite[] swim, tiltUpSmall, tiltUpBig, tiltDownSmall, tiltDownBig, turn, turnOut;
    }

    [Header("Smaller pre-drawn copies for swimming further back (FishDepth picks the size)")]
    public FrameSet[] depthSizes;       // [0] = a bit smaller, [1] = smaller still (clean outlines, no scaling)
    [HideInInspector] public int sizeLevel;   // 0 = full size, 1.. = depthSizes[sizeLevel - 1]
    // HD art (128 PPU) has no pre-drawn depth copies: the fish is scaled to these steps instead
    // (stepped, and pixel-snapped, so the sampling never crawls while it swims).
    public static readonly float[] DepthScales = { 1f, 0.85f, 0.70f };
    bool RuntimeDepth => depthSizes == null || depthSizes.Length == 0;
    [HideInInspector] public bool noTilt;   // round fish (puffed puffer): no runtime tilt
    bool RuntimeTilt => tiltUpSmall == null || tiltUpSmall.Length == 0;
    float writtenY = float.NaN, baseY = 1f;

    [Header("Moving parts (rig mode — only used if parts are assigned)")]
    public Part tail;
    public Part dorsal;
    public Part pectoral;

    [Header("Facing")]
    public float faceDeadzone = 0.18f;    // min horizontal speed before it turns (velocity fallback)
    public float hintDeadzone = 0.12f;    // min horizontal offset toward the target before it turns
    public float minFlipInterval = 0.3f;  // never flip direction faster than this
    public float turnDuration = 0f;       // >0 = squash-turn (narrow, flip, widen); 0 = clean instant
                                          // flip — squashing native pixel art drops outline columns

    [Header("Speed scaling")]
    public float cruiseSpeed = 1.6f;
    public float minScale = 0.45f;
    public float maxScale = 1.5f;

    // Fluid motion, modelled on real fish:
    //  * tail-beat RATE follows speed (Strouhal scaling: faster = quicker beats, not bigger ones)
    //  * BURST-AND-COAST: speeding up = brisk beats, slowing down = a glide with the tail nearly still
    //  * the nose eases into climbs/dives with a damped spring (no constant-rate tilt)
    //  * quick fish whip round in a turn, slow fish turn lazily
    //  * depth size changes ease over a moment instead of popping between steps
    [Header("Fluid motion")]
    public float burstGain = 0.7f;      // extra beat rate while accelerating
    public float coastRate = 0.6f;      // beat rate while finishing a stroke before a glide
    public float accelRef = 0.35f;      // units/s^2 that counts as a full burst (the brain eases speed gently)
    public float tiltSmoothTime = 0.3f;
    public float depthEaseTime = 0.45f;
    public float turnNear = 0.05f;      // mid-turn swell (the head comes toward the viewer)

    // FLOW: real fish don't snap to full speed. After a stop, a sharp change of course or a
    // turnaround, the swim speed (via FishDepth.SpeedFactor -> FishController) eases back up from
    // flowFloor over flowEaseTime with a smoothstep, so starts and turns read as a push-off and glide.
    [Header("Flow (speed easing)")]
    public float flowFloor = 0.35f;
    public float flowEaseTime = 0.6f;
    public float flowTurnAngle = 55f;   // a change of course sharper than this eases again
    public float Flow { get; private set; } = 1f;
    // drawn bigger for a moment (the hatch celebration); never part of the fish's real size
    [System.NonSerialized] public float showcase = 1f;
    float flowT = 1f, stillT;
    Vector2 lastDir;

    SpriteRenderer body;
    Vector3 lastPos;
    float vel, vxSmoothed, vySmoothed, phaseOffset, faceHoldT, animT;
    float accel, lastVel, beat = 1f, tiltVel, depthShown = 1f, depthVel;
    int frameOffset;
    float facingHint; bool hasHint;
    bool facingRight = true;   // the facing we WANT
    bool shownRight = true;    // the facing currently drawn (swaps mid-turn)
    float turnT = 1f;          // 0..1 progress of a squash-turn; 1 = not turning
    int turnStep = -1;         // frame-turn progress (0..2n-1); -1 = not turning
    float turnClock;

    // FishController calls this with how far its current destination is to the side.
    // Facing follows this stable "intent" instead of noisy per-frame velocity, so a fish
    // easing along diagonally no longer flips left/right when its speed sits near the deadzone.
    public void FaceToward(float worldDx) { facingHint = worldDx; hasHint = true; }

    // Tilt this frame (degrees, + = nose up, relative to the way it faces). Call every frame
    // while it should tilt; when not called the fish eases back to level.
    public void SetTilt(float degrees) { tiltTarget = degrees; hasTilt = true; }
    float tiltTarget, tilt; bool hasTilt;

    // The tilt actually being drawn (snapped to the pre-drawn levels), in degrees.
    public float ShownTilt => shownLevel * tiltStep;
    int shownLevel; float levelHoldT;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        Cap(tail); Cap(dorsal); Cap(pectoral);
        lastPos = transform.position;
        phaseOffset = Random.Range(0f, 6.283f);   // so two fish don't sway in lockstep
        frameOffset = Random.Range(0, 64);
    }

    static void Cap(Part p) { if (p != null && p.tr != null) p.baseLocalPos = p.tr.localPosition; }

    // ---- the fish's TRUE size -------------------------------------------------------------------
    // Depth steps and the mid-turn swell are drawn by scaling the fish, but the frozen TankSave stores
    // transform.localScale as the fish's size. Left alone, each save baked the depth shrink in and each
    // load shrank the fish again (fish lost ~15-30% a session). So every fish's real size is kept
    // here by fish id, and the size the save hands back at spawn is replaced by the remembered one.
    const string K_SIZES = "pf_fish_size_v1";
    static System.Collections.Generic.Dictionary<string, float> sizes;
    static bool repairShrunk;            // first run with this fix: grown fish get their full size back

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSizes() { sizes = null; repairShrunk = false; }   // domain reload is off

    static System.Collections.Generic.Dictionary<string, float> Sizes
    {
        get
        {
            if (sizes != null) return sizes;
            sizes = new System.Collections.Generic.Dictionary<string, float>();
            repairShrunk = !PlayerPrefs.HasKey(K_SIZES);
            string raw = PlayerPrefs.GetString(K_SIZES, "");
            if (!string.IsNullOrEmpty(raw))
                foreach (var e in raw.Split('|'))
                {
                    int i = e.LastIndexOf('=');
                    if (i > 0 && float.TryParse(e.Substring(i + 1), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0f)
                        sizes[e.Substring(0, i)] = v;
                }
            return sizes;
        }
    }

    void Rebase(float y, bool fresh)
    {
        baseY = y;
        var ident = GetComponent<FishIdentity>();
        string id = ident != null && ident.IsPersistent ? ident.Id : null;
        if (id == null) return;
        var known = Sizes;
        if (fresh)
        {
            if (known.TryGetValue(id, out var v)) baseY = v;
            else if (repairShrunk)
            {
                var st = GetComponent<FishState>();
                if (st != null && st.stage >= 2 && y < 1f) baseY = 1f;   // every grown fish was 1.0 before the bug
            }
        }
        if (known.TryGetValue(id, out var had) && Mathf.Abs(had - baseY) < 1e-4f) return;
        known[id] = baseY;
        var sb = new System.Text.StringBuilder();
        int skip = Mathf.Max(0, known.Count - 300), n = 0;      // keep the newest 300
        foreach (var kv in known)
        {
            if (n++ < skip) continue;
            if (sb.Length > 0) sb.Append('|');
            sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
        }
        PlayerPrefs.SetString(K_SIZES, sb.ToString());
    }

    // The fish's real size, without the depth step / turn swell it is being drawn with right now.
    public static float TrueScale(Component fish)
    {
        var sa = fish != null ? fish.GetComponent<SwimAnimation>() : null;
        if (sa != null && !float.IsNaN(sa.writtenY)) return sa.baseY;
        return fish != null ? Mathf.Abs(fish.transform.localScale.y) : 1f;
    }

    void LateUpdate()   // after FishController has moved us
    {
        float dt = Mathf.Max(1e-4f, Time.deltaTime);
        Vector3 pos = transform.position;
        Vector3 d = pos - lastPos; lastPos = pos;
        // frame-rate independent smoothing (same feel at 30, 60 or 120 fps)
        vel = Mathf.Lerp(vel, d.magnitude / dt, Ease(0.06f, dt));
        vxSmoothed = Mathf.Lerp(vxSmoothed, d.x / dt, Ease(0.08f, dt));
        vySmoothed = Mathf.Lerp(vySmoothed, d.y / dt, Ease(0.14f, dt));
        accel = Mathf.Lerp(accel, (vel - lastVel) / dt, Ease(0.12f, dt)); lastVel = vel;
        UpdateFlow(d, dt);

        // Facing with a deadzone AND a minimum hold time: the fish only turns on a real
        // sustained horizontal move, and never more than once per minFlipInterval — so two
        // fish crossing paths can't flip each other back and forth super fast.
        // Prefer the controller's heading hint (stable); fall back to velocity if none set.
        float signal = hasHint ? facingHint : vxSmoothed;
        float dz = hasHint ? hintDeadzone : faceDeadzone;
        hasHint = false;
        faceHoldT += dt;
        if (faceHoldT >= minFlipInterval)
        {
            if (signal > dz && !facingRight) { facingRight = true; faceHoldT = 0f; }
            else if (signal < -dz && facingRight) { facingRight = false; faceHoldT = 0f; }
        }
        // Squash-turn instead of an instant mirror: the fish narrows to a sliver, the
        // sprite flips while it's thinnest, then it widens again — reads as the fish
        // turning around rather than popping to the other side.
        // Pre-drawn turnaround: head swings round (turn_in), flip at the tightest frame, tail catches up (turn_out).
        var turnSet = TurnSet(out var turnOut);
        if (turnSet == null) turnStep = -1;
        else
        {
            if (turnStep < 0 && facingRight != shownRight) { turnStep = 0; turnClock = 0f; flowT = Mathf.Min(flowT, 0.25f); }
            if (turnStep >= 0)
            {
                turnClock += dt;
                // a fish already moving briskly whips round; a slow one turns lazily
                float ft = turnFrameTime / Mathf.Clamp(vel / Mathf.Max(0.01f, cruiseSpeed), 0.75f, 1.35f);
                while (turnClock >= ft) { turnClock -= ft; turnStep++; }
                if (turnStep >= turnSet.Length * 2) turnStep = -1;
                else if (turnStep >= turnSet.Length) shownRight = facingRight;
            }
        }
        if (turnSet != null) turnT = 1f;
        else if (turnDuration <= 0f) { shownRight = facingRight; turnT = 1f; }
        else if (turnT >= 1f && facingRight != shownRight) turnT = 0f;
        float squash = 1f;
        if (turnT < 1f)
        {
            turnT = Mathf.Min(1f, turnT + dt / Mathf.Max(0.01f, turnDuration));
            if (turnT >= 0.5f) shownRight = facingRight;
            squash = Mathf.Max(0.08f, Mathf.Abs(Mathf.Cos(turnT * Mathf.PI)));
        }
        var ls = transform.localScale;       // uniform-scaled fish (fry are 0.6): width follows height
        // runtime depth size: someone else setting the scale (fry growing) sets a new base
        bool fresh = float.IsNaN(writtenY);
        if (fresh || Mathf.Abs(ls.y - writtenY) > 1e-4f) Rebase(ls.y, fresh);
        float target = RuntimeDepth ? DepthScales[Mathf.Clamp(sizeLevel, 0, DepthScales.Length - 1)] : 1f;
        if (float.IsNaN(writtenY)) depthShown = target;   // first frame: start at the right size
        depthShown = Mathf.SmoothDamp(depthShown, target, ref depthVel, depthEaseTime, Mathf.Infinity, dt);
        if (Mathf.Abs(depthShown - target) < 0.002f) { depthShown = target; depthVel = 0f; }   // settle exactly on the step
        // 3D turn: the head swings toward the glass, so the fish swells a touch mid-turn
        float near = 1f;
        if (turnStep >= 0 && turnSet != null)
        {
            float prog = (turnStep + Mathf.Clamp01(turnClock / Mathf.Max(1e-3f, turnFrameTime))) / (turnSet.Length * 2f);
            near = 1f + turnNear * Mathf.Sin(Mathf.Clamp01(prog) * Mathf.PI);
        }
        float y = baseY * depthShown * near * showcase;
        transform.localScale = new Vector3(Mathf.Abs(y) * squash, y, ls.z);
        writtenY = y;

        bool flip = !shownRight;
        if (body != null) body.flipX = flip;

        float sf = Mathf.Clamp(vel / Mathf.Max(0.01f, cruiseSpeed), minScale, maxScale);
        float dir = flip ? -1f : 1f;
        // Accumulate the sway phase (never multiply absolute Time.time by the fluctuating
        // speed factor — that makes the sine argument jump many radians when speed wobbles,
        // which snaps the fins around). animT advances by a speed-scaled dt each frame.
        // burst-and-coast: brisk beats while accelerating, a near-still glide while slowing
        float a01 = Mathf.Clamp(accel / Mathf.Max(0.01f, accelRef), -1f, 1f);
        // (rate floor 0.8: even a resting fish keeps sculling, so the cycle never drops to a
        //  slideshow; at 8 frames a cycle that is ~5.5 frames/s idle, ~8 cruising, ~12 bursting)
        float want = Mathf.Lerp(0.8f, 1.35f, Mathf.InverseLerp(0.2f, 1.3f, sf)) * (a01 >= 0f ? 1f + burstGain * a01 : Mathf.Lerp(1f, coastRate, -a01));
        beat = Mathf.Lerp(beat, want, Ease(0.25f, dt));
        // GLIDE: slowing down while still moving -> finish the stroke, then hold the straight-tail
        // frame (0 or n/2 of the cycle) and coast until it speeds up again
        int nSwim = swimFrames != null ? swimFrames.Length : 0;
        bool glide = a01 < -0.35f && sf > 0.3f && turnStep < 0 && nSwim >= 4 && nSwim % 2 == 0;
        int fNow = ((int)(animT * frameFps) + frameOffset) % Mathf.Max(1, nSwim);
        if (!(glide && fNow % (nSwim / 2) == 0)) animT += dt * beat;
        // No explicit tilt this frame (e.g. nibbling)? Angle the nose along the swim direction:
        // climbing = nose up, diving = nose down, scaled by how fast it's actually moving.
        if (!hasTilt && headingTilt)
        {
            float sp = Mathf.Sqrt(vxSmoothed * vxSmoothed + vySmoothed * vySmoothed);
            if (sp > headingMinSpeed)
            {
                float climb = Mathf.Atan2(vySmoothed, Mathf.Abs(vxSmoothed)) * Mathf.Rad2Deg;
                float w = Mathf.Clamp01((sp - headingMinSpeed) / headingMinSpeed);
                tiltTarget = Mathf.Clamp(climb * headingTiltGain * w, -2f * tiltStep, 2f * tiltStep);
                hasTilt = true;
            }
        }
        // damped spring toward the wanted pitch: eases in and settles, never a constant-rate swing
        tilt = Mathf.SmoothDamp(tilt, hasTilt ? tiltTarget : 0f, ref tiltVel, tiltSmoothTime, tiltSpeed * 1.5f, dt);
        hasTilt = false;
        // HD art has no pre-drawn tilted copies: the whole fish turns its nose instead (smoothly;
        // at 128 PPU a rotated sprite stays clean). Mirrored so nose-up stays nose-up facing left.
        if (RuntimeTilt)
        {
            float shown = turnStep >= 0 || noTilt ? 0f : Mathf.Clamp(tilt, -2f * tiltStep, 2f * tiltStep);
            transform.localRotation = Quaternion.Euler(0f, 0f, shownRight ? shown : -shown);
        }
        // Snap to a pre-drawn level with hysteresis + a minimum hold, so a fish hovering near a
        // boundary doesn't flick between frame sets (reads as twitch).
        levelHoldT += dt;
        float st = Mathf.Max(1f, tiltStep);
        if (levelHoldT >= minLevelHold)
        {
            if (tilt > (shownLevel + 0.5f) * st + tiltHysteresis && shownLevel < 2) { shownLevel++; levelHoldT = 0f; }
            else if (tilt < (shownLevel - 0.5f) * st - tiltHysteresis && shownLevel > -2) { shownLevel--; levelHoldT = 0f; }
        }
        if (turnStep >= 0 && turnSet != null && body != null)
        {
            int n = turnSet.Length;
            var outSet = turnOut != null && turnOut.Length == n ? turnOut : turnSet;
            body.sprite = turnStep < n ? turnSet[turnStep] : outSet[2 * n - 1 - turnStep];
        }
        else if (swimFrames != null && swimFrames.Length > 0 && body != null)
        {
            var set = TiltSet(shownLevel);
            body.sprite = set[((int)(animT * frameFps) + frameOffset) % set.Length];
        }
        Drive(tail, sf, dir, flip);
        Drive(dorsal, sf, dir, flip);
        Drive(pectoral, sf, dir, flip);
    }

    void UpdateFlow(Vector3 d, float dt)
    {
        float sp = d.magnitude / dt;
        if (sp < 0.04f) { stillT += dt; if (stillT > 0.25f) flowT = 0f; }
        else
        {
            var dir = new Vector2(d.x, d.y) / Mathf.Max(1e-5f, d.magnitude);
            if (stillT <= 0.25f && lastDir != Vector2.zero && Vector2.Angle(lastDir, dir) > flowTurnAngle)
                flowT = Mathf.Min(flowT, 0.2f);
            lastDir = Vector2.Lerp(lastDir == Vector2.zero ? dir : lastDir, dir, Ease(0.1f, dt)).normalized;
            stillT = 0f;
        }
        flowT = Mathf.Min(1f, flowT + dt / Mathf.Max(0.05f, flowEaseTime));
        float e = flowT * flowT * (3f - 2f * flowT);
        Flow = Mathf.Lerp(flowFloor, 1f, e);
    }

    // exponential smoothing factor for a time constant tau (seconds)
    static float Ease(float tau, float dt) => 1f - Mathf.Exp(-dt / Mathf.Max(1e-4f, tau));

    // Turnaround frames for the current size, or null (then turns are an instant flip).
    Sprite[] TurnSet(out Sprite[] outFrames)
    {
        outFrames = null;
        if (sizeLevel > 0 && depthSizes != null && sizeLevel <= depthSizes.Length)
        {
            var d = depthSizes[sizeLevel - 1];
            if (d == null || d.turn == null || d.turn.Length == 0) return null;
            outFrames = d.turnOut;
            return d.turn;
        }
        if (turnFrames == null || turnFrames.Length == 0 || swimFrames == null || swimFrames.Length == 0 || swimFrames[0] != turnFor)
            return null;
        outFrames = turnOutFrames;
        return turnFrames;
    }

    // Frames for a tilt level (-2..2). Mirroring with flipX keeps "nose down" nose-down,
    // so the same sets work facing either way. Falls back to straight frames if missing.
    Sprite[] TiltSet(int level)
    {
        FrameSet d = sizeLevel > 0 && depthSizes != null && sizeLevel <= depthSizes.Length ? depthSizes[sizeLevel - 1] : null;
        Sprite[] s = null;
        switch (Mathf.Clamp(level, -2, 2))
        {
            case 2: s = d != null ? d.tiltUpBig : tiltUpBig; break;
            case 1: s = d != null ? d.tiltUpSmall : tiltUpSmall; break;
            case -1: s = d != null ? d.tiltDownSmall : tiltDownSmall; break;
            case -2: s = d != null ? d.tiltDownBig : tiltDownBig; break;
        }
        if (s != null && s.Length > 0) return s;
        return d != null && d.swim != null && d.swim.Length > 0 ? d.swim : swimFrames;
    }

    void Drive(Part p, float sf, float dir, bool flip)
    {
        if (p == null || p.tr == null) return;
        if (p.sr != null) p.sr.flipX = flip;
        var lp = p.baseLocalPos;
        p.tr.localPosition = new Vector3(lp.x * dir, lp.y, lp.z);      // mirror to body's side
        float ang = Mathf.Sin(animT * p.speed + p.phase + phaseOffset) * p.amplitudeDeg * sf;
        p.tr.localRotation = Quaternion.Euler(0f, 0f, ang * dir);
    }
}
