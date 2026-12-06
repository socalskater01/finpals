using System.Collections.Generic;
using UnityEngine;

// OCTOPUS DEN (shop decoration): an old clay jar on its side, and an octopus lives in it.
//   inside -> its eyes peek out of the jar's mouth (blinking) -> it leans out, arms over the rim
//   -> now and then it jets out for a little swim around the tank, then slips back home.
// Its colour shifts to suit where it is: sandy at home, coral red out swimming, violet when
// startled. Tap it and it squirts a puff of ink and darts back inside for a while.
// CALM TANK: no ink and no swims (it just peeks). Works in whatever row the den sits in
// (pre-drawn 100 / 85 / 70% frames + the row's haze). Art: critter_art.py (octo_*, ink_*).
[RequireComponent(typeof(Decoration))]
public class OctopusDenFx : MonoBehaviour
{
    public static readonly List<OctopusDenFx> All = new List<OctopusDenFx>();

    public Transform mouth;                        // the jar's opening (rotates with the prop)
    public Vector2 insideTime = new Vector2(8f, 20f);
    public Vector2 eyesTime = new Vector2(4f, 8f);
    public Vector2 peekTime = new Vector2(6f, 12f);
    [Range(0f, 1f)] public float swimChance = 0.35f;
    public float swimSpeed = 1.6f;                  // during a jet
    public float hideAfterTap = 25f;

    enum State { Inside, Eyes, Peek, Out, Home }
    State state = State.Inside;
    Decoration deco;
    SpriteRenderer sr, ink;
    MaterialPropertyBlock mpb;
    static readonly int FOG = Shader.PropertyToID("_Fog");
    static readonly float[] ROW_HAZE = { 0f, 0.2f, 0.42f };
    static readonly string[] SIZE = { "100", "85", "70" };
    readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    float stateT, animT, inkT = -1f, jetT;
    int colour = 1, swimLegs;
    Vector2 offset, swimTarget;                     // from the mouth (world units)
    Vector2 inkAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void Awake() { deco = GetComponent<Decoration>(); }
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); if (sr != null) sr.enabled = false; if (ink != null) ink.enabled = false; }
    void OnDestroy() { if (sr != null) Destroy(sr.gameObject); if (ink != null) Destroy(ink.gameObject); }

    void Start()
    {
        sr = MakeRenderer("Octopus");
        ink = MakeRenderer("Ink");
        Enter(State.Inside, Random.Range(1.5f, 5f));
    }

    SpriteRenderer MakeRenderer(string n)
    {
        var go = new GameObject(n);                 // NOT a child: the Decoration would rescale / re-sort it
        go.transform.SetParent(transform.parent, false);
        var r = go.AddComponent<SpriteRenderer>();
        var hazeMat = Resources.Load<Material>("PropHaze");
        if (hazeMat != null) r.sharedMaterial = hazeMat;
        r.enabled = false;
        return r;
    }

    bool InTank => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Tank";
    bool Live => InTank && DecorationManager.Instance != null && DecorationManager.Instance.Owned(deco);
    float Scale => deco.RowScale;

    Sprite Art(string state)
    {
        string key = "octo_" + SIZE[(int)deco.CurrentRow] + "_c" + colour + "_" + state;
        if (!cache.TryGetValue(key, out var s)) { s = Resources.Load<Sprite>("Critters/" + key); cache[key] = s; }
        return s;
    }

    void Enter(State s, float time)
    {
        state = s; stateT = time; animT = 0f;
        if (s == State.Inside || s == State.Eyes || s == State.Peek) { offset = Vector2.zero; if (colour != 2 || s != State.Inside) colour = 1; }
        if (s == State.Out) { colour = 0; swimLegs = Random.Range(2, 4); NextSwimTarget(); jetT = 0f; }
    }

    void NextSwimTarget()
    {
        var cam = Camera.main;
        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        Vector2 m = mouth != null ? (Vector2)mouth.position : (Vector2)transform.position;
        float s = Scale;
        var p = m + new Vector2(Random.Range(-3.2f, 3.2f), Random.Range(1.2f, 3.2f)) * s;
        p.x = Mathf.Clamp(p.x, lo.x + 0.8f, hi.x - 0.8f);
        p.y = Mathf.Clamp(p.y, m.y + 0.6f, hi.y - 1.2f);
        swimTarget = p - m;
    }

    void Update()
    {
        if (sr == null) return;
        float dt = Time.deltaTime;
        animT += dt;
        UpdateInk(dt);

        bool hidden = deco.Carried || deco.Sinking || !deco.isActiveAndEnabled;
        if (hidden) { sr.enabled = false; if (state == State.Out || state == State.Home) Enter(State.Inside, 3f); return; }
        if (!InTank)                                   // title screen / previews: it just peeks out
        {
            Show("peek" + ((int)(animT / 1.1f) % 2), Vector2.zero);
            return;
        }

        stateT -= dt;
        switch (state)
        {
            case State.Inside:
                sr.enabled = false;
                if (stateT <= 0f) Enter(State.Eyes, Random.Range(eyesTime.x, eyesTime.y));
                break;
            case State.Eyes:
                Show(Blink() ? "eyes1" : "eyes0", Vector2.zero);
                if (stateT <= 0f) Enter(Random.value < 0.75f ? State.Peek : State.Inside, Random.Range(peekTime.x, peekTime.y));
                break;
            case State.Peek:
                Show("peek" + ((int)(animT / 1.1f) % 2), Vector2.zero);
                if (stateT <= 0f)
                {
                    if (!GameSettings.CalmTank && Random.value < swimChance && !EconomyHub.TankBusy) Enter(State.Out, 0f);
                    else Enter(State.Inside, Random.Range(insideTime.x, insideTime.y));
                }
                break;
            case State.Out:
            case State.Home:
                Swim(dt);
                break;
        }
    }

    bool Blink() => (animT % 2.6f) > 2.45f;

    // jet, glide, jet... toward each spot, then back to the mouth
    void Swim(float dt)
    {
        var goal = state == State.Home ? Vector2.zero : swimTarget;
        var to = goal - offset;
        jetT += dt;
        float cycle = jetT % 0.9f;                      // 0.9 s per pulse: a quick squeeze, then a drift
        int frame = cycle < 0.12f ? 1 : cycle < 0.3f ? 2 : cycle < 0.45f ? 3 : 0;
        float push = cycle < 0.3f ? swimSpeed : swimSpeed * 0.25f;
        float step = Mathf.Min(to.magnitude, push * Scale * dt);
        if (to.sqrMagnitude > 0.0001f) offset += to.normalized * step;
        Show("swim" + frame, offset);
        if (to.magnitude < 0.05f)
        {
            if (state == State.Home) Enter(State.Inside, Random.Range(insideTime.x, insideTime.y));
            else if (--swimLegs > 0) NextSwimTarget();
            else state = State.Home;
        }
    }

    void Show(string art, Vector2 off)
    {
        var s = Art(art);
        sr.enabled = s != null;
        if (s == null) return;
        sr.sprite = s;
        sr.sortingLayerName = "Plants";
        sr.sortingOrder = deco.SortBase + 3;          // in front of its own jar
        if (mpb == null) mpb = new MaterialPropertyBlock();
        sr.GetPropertyBlock(mpb); mpb.SetFloat(FOG, ROW_HAZE[(int)deco.CurrentRow]); sr.SetPropertyBlock(mpb);
        Vector2 m = mouth != null ? (Vector2)mouth.position : (Vector2)transform.position;
        // the art's head sits in the upper part of the canvas: nudge so the head comes out of the mouth
        float s01 = Scale;
        Vector2 lift = art.StartsWith("eyes") ? new Vector2(0.03f, 0.15f) : art.StartsWith("peek") ? new Vector2(0.06f, -0.1f) : Vector2.zero;
        Vector2 p = m + off + lift * s01;
        sr.transform.position = new Vector3(Mathf.Round(p.x * 32f) / 32f, Mathf.Round(p.y * 32f) / 32f, 0f);
    }

    void UpdateInk(float dt)
    {
        if (ink == null) return;
        if (inkT < 0f) { ink.enabled = false; return; }
        inkT += dt;
        int f = (int)(inkT / 0.22f);
        if (f > 3) { inkT = -1f; ink.enabled = false; return; }
        ink.enabled = true;
        ink.sprite = Resources.Load<Sprite>("Critters/ink_" + f);
        ink.sortingLayerName = "Plants"; ink.sortingOrder = deco.SortBase + 4;
        ink.transform.position = new Vector3(Mathf.Round(inkAt.x * 32f) / 32f, Mathf.Round((inkAt.y + inkT * 0.15f) * 32f) / 32f, 0f);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var o in All)
        {
            if (o == null || o.sr == null || !o.sr.enabled || !o.Live) continue;
            var b = o.sr.bounds; b.Expand(0.2f);
            if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) continue;
            if (!GameSettings.CalmTank && (o.state == State.Peek || o.state == State.Out || o.state == State.Home))
            {
                o.inkAt = o.sr.bounds.center; o.inkT = 0f;
                AudioManager.Instance?.PlayBubble();
            }
            else AudioManager.Instance?.PlayButton();
            o.colour = 2;                                   // startled: violet
            o.Enter(State.Inside, o.hideAfterTap);
            o.sr.enabled = false;
            return true;
        }
        return false;
    }
}
