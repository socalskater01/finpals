using System.Collections.Generic;
using UnityEngine;

// A BACKDROP (EFFECTS shop, TYPE: BACKDROPS): new scenery painted on the tank's back glass,
// in place of the usual hazy rocks & grass (DepthFX.farScenery) — a coral reef wall, a sunken
// shipwreck, a kelp forest, a sea cave. Put it on an effect prefab root with WaterEffect
// (kind = Backdrop). Switching fades the old scenery out and the new one in (TankLookMixer).
// ANIMATED backdrops (the rarer ones) loop `frames` at `fps` (Volcanic Vents, Glow Grotto), and
// can send a big DRIFTER past now and then, far behind the glass (Whale Song's whale).
// Art: effects_art.py (Art/Depth/backdrop_*.png, drawn in far-away haze tones).
[RequireComponent(typeof(WaterEffect))]
public class Backdrop : MonoBehaviour
{
    public static readonly List<Backdrop> All = new List<Backdrop>();

    public Texture2D scenery;
    [Range(0f, 1f)] public float opacity = 1f;

    [Header("Animated (optional)")]
    public Texture2D[] frames;                       // looped in order; empty = still `scenery`
    [Min(0.5f)] public float fps = 6f;

    [Header("Drifter: something big passing far behind the glass (optional)")]
    public Sprite[] drifter;                         // swim frames, facing right
    [Min(0.5f)] public float drifterFps = 4f;
    public Vector2 drifterEvery = new Vector2(30f, 70f);   // seconds between passes
    public Vector2 drifterFirst = new Vector2(4f, 10f);
    public float drifterSpeed = 0.35f;               // world units / second: slow and stately
    public Vector2 drifterHeight = new Vector2(0.45f, 0.75f);  // 0 = floor, 1 = top of the view
    [Range(0f, 1f)] public float drifterAlpha = 0.9f;

    WaterEffect effect;
    SpriteRenderer drift;
    float nextDrift = -1f, driftT, driftDir = 1f, driftY0;
    bool drifting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void Awake() { effect = GetComponent<WaterEffect>(); }
    void OnEnable() { if (!Application.isPlaying) return; All.Add(this); TankLookMixer.Ensure(); }
    void OnDisable() { All.Remove(this); if (drift != null) drift.enabled = false; drifting = false; }

    public float Blend => effect != null ? effect.blend : 1f;

    // The picture to show on the back glass right now.
    public Texture2D CurrentTexture
    {
        get
        {
            if (frames == null || frames.Length == 0) return scenery;
            var t = frames[(int)(Time.time * fps) % frames.Length];
            return t != null ? t : scenery;
        }
    }

    // Test hook: send the drifter across now.
    [ContextMenu("Test: send the drifter now")]
    public void SendDrifter() { nextDrift = 0f; }

    void Update()
    {
        if (!Application.isPlaying || drifter == null || drifter.Length == 0) return;
        var cam = Camera.main;
        if (cam == null) return;
        float dt = Time.deltaTime;
        if (nextDrift < 0f) nextDrift = Random.Range(drifterFirst.x, drifterFirst.y);

        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        lo.x = TankSpace.Left; hi.x = TankSpace.Right;           // the back glass runs the whole tank
        // the back glass, in world units (DepthFX insets are game pixels, 32 per unit)
        var d = DepthFX.Instance;
        float side = d != null ? d.sideInset / 32f : 1.25f;
        float glassL = lo.x + side, glassR = hi.x - side;

        if (!drifting)
        {
            if (drift != null) drift.enabled = false;
            if (Blend < 0.99f) return;                          // only once it's fully faded in
            nextDrift -= dt;
            if (nextDrift > 0f) return;
            if (drift == null)
            {
                var go = new GameObject("Drifter");
                go.transform.SetParent(transform, false);
                drift = go.AddComponent<SpriteRenderer>();
                drift.sortingLayerName = "Background"; drift.sortingOrder = 2;   // just over the back glass
            }
            driftDir = Random.value < 0.5f ? 1f : -1f;
            float halfW = drifter[0].bounds.extents.x;
            float y = Mathf.Lerp(lo.y, hi.y, Random.Range(drifterHeight.x, drifterHeight.y));
            drift.transform.position = new Vector3(driftDir > 0 ? glassL - halfW : glassR + halfW, y, 0f);
            drift.flipX = driftDir < 0;
            drifting = true; driftT = 0f; driftY0 = y;
        }

        driftT += dt;
        drift.sprite = drifter[(int)(driftT * drifterFps) % drifter.Length];
        var p = drift.transform.position;
        p.x += driftDir * drifterSpeed * dt;
        p.y = Px.Snap(driftY0 + Mathf.Sin(driftT * 0.4f) * 0.12f);   // the gentlest rise and fall
        drift.transform.position = p;

        // it only shows through the back glass: fade it out toward (and past) the side panes
        float ext = drift.bounds.extents.x;
        float fadeW = Mathf.Max(0.5f, ext * 0.9f);
        float edge = Mathf.Min(Mathf.InverseLerp(glassL - ext * 0.2f, glassL + fadeW, p.x),
                               Mathf.InverseLerp(glassR + ext * 0.2f, glassR - fadeW, p.x));
        drift.color = new Color(1f, 1f, 1f, drifterAlpha * Mathf.Clamp01(edge) * Blend);
        drift.enabled = true;

        if ((driftDir > 0 && p.x - ext > glassR) || (driftDir < 0 && p.x + ext < glassL))
        {
            drifting = false; drift.enabled = false;
            nextDrift = Random.Range(drifterEvery.x, drifterEvery.y);
        }
    }
}
