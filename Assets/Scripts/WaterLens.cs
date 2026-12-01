using UnityEngine;
using UnityEngine.EventSystems;

// Makes the tank feel like you're looking THROUGH water (FishTank/WaterLens on a screen quad,
// drawn first in the Foreground layer; it redraws everything up to the Default layer from the
// 2D renderer's camera sorting layer texture):
//   1. ripples — a tap sends a slow ring out across the tank that bends everything it passes
//      (fish, plants, background) by whole pixels; dragging leaves a trail of small ones; food
//      landing and fish darting off make small ones too (WaterLens.Ripple from anywhere).
//      Taps still do exactly what they did before — this only watches the input.
//   2. surface mirror — just under the waterline the underside of the surface reflects the
//      water below it, squashed, wavy and upside down, fading downward
//   3. breathing — the background water and the far scenery sway by about a pixel, slowly
//      (global _WaterBreath read by LagoonWater / TankBox; the fish themselves stay still)
// Lives on the Depth object.
public class WaterLens : MonoBehaviour
{
    public static WaterLens Instance { get; private set; }
    public const float Small = 0.45f;            // strength (x tapStrength) for food / fish ripples

    public Shader lensShader;

    [Header("1. Ripples")]
    public bool ripples = true;
    [Range(0f, 6f)] public float tapStrength = 2.5f;       // how far pixels get pushed (px) at the start
    [Range(10f, 160f)] public float rippleSpeed = 55f;     // px per second
    [Range(0.3f, 4f)] public float rippleLife = 1.8f;
    [Range(3f, 24f)] public float wavelength = 9f;         // px between wave crests
    [Range(2f, 20f)] public float ringWidth = 7f;          // how thick the travelling ring is
    public float dragRippleEvery = 0.14f;                  // seconds between trail ripples while dragging
    public bool rippleOnTap = true, rippleOnDrag = true;

    [Header("2. Surface mirror")]
    public bool surfaceMirror = true;
    public float waterline = 9f;                           // px from the top of the view
    [Range(4f, 40f)] public float mirrorBand = 18f;        // how far down the reflection reaches
    [Range(1f, 4f)] public float squash = 2f;              // the reflection is squashed this much
    [Range(0f, 1f)] public float reflection = 0.4f;
    [Range(0f, 3f)] public float mirrorWobble = 1f;        // px
    [Range(0f, 5f)] public float mirrorWobbleSpeed = 1.6f;

    [Header("3. Breathing")]
    public bool breathing = true;
    [Range(0f, 3f)] public float breathPixels = 1f;
    [Range(0f, 2f)] public float breathSpeed = 0.5f;

    const int MAX = 8;
    const float PPU = 32f;
    static readonly int RIPPLES = Shader.PropertyToID("_Ripples"), SURF = Shader.PropertyToID("_LensSurface"),
        WAVE = Shader.PropertyToID("_LensWave"), BREATH = Shader.PropertyToID("_WaterBreath");

    struct Ring { public Vector2 world; public float age, strength; }
    readonly Ring[] live = new Ring[MAX];
    readonly Vector4[] packed = new Vector4[MAX];
    SpriteRenderer quad;
    Material mat;
    Vector3 lastDragScreen;
    float dragT;
    bool dragging;

    void OnEnable() { Instance = this; }
    void OnDisable()
    {
        if (Instance == this) Instance = null;
        Shader.SetGlobalVector(BREATH, Vector4.zero);
        if (quad != null) quad.enabled = false;
    }

    // Start a ripple at a world position. strength: 1 = a tap, Small = food / fish.
    public static void Ripple(Vector2 world, float strength = 1f)
    {
        var l = Instance;
        if (l == null || !l.ripples) return;
        int slot = 0; float oldest = -1f;
        for (int i = 0; i < MAX; i++)
        {
            if (l.live[i].strength <= 0f) { slot = i; oldest = float.MaxValue; break; }
            if (l.live[i].age > oldest) { oldest = l.live[i].age; slot = i; }
        }
        l.live[slot] = new Ring { world = world, age = 0f, strength = strength };
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null) return;
        WatchInput(cam);

        float dt = Time.deltaTime;
        for (int i = 0; i < MAX; i++)
            if (live[i].strength > 0f && (live[i].age += dt) >= rippleLife) live[i].strength = 0f;
    }

    void WatchInput(Camera cam)
    {
        bool blocked = (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            || (FishCardController.Instance != null && FishCardController.Instance.MenuOpen)
            || (DecorationManager.Instance != null && DecorationManager.Instance.Placing);
        if (Input.GetMouseButtonDown(0))
        {
            dragging = !blocked;
            lastDragScreen = Input.mousePosition; dragT = 0f;
            if (!blocked && rippleOnTap) Ripple(cam.ScreenToWorldPoint(Input.mousePosition), 1f);
        }
        else if (dragging && Input.GetMouseButton(0) && rippleOnDrag)
        {
            dragT += Time.deltaTime;
            if (dragT >= dragRippleEvery && Vector3.Distance(Input.mousePosition, lastDragScreen) > 12f)
            {
                dragT = 0f; lastDragScreen = Input.mousePosition;
                Ripple(cam.ScreenToWorldPoint(Input.mousePosition), 0.4f);
            }
        }
        if (!Input.GetMouseButton(0)) dragging = false;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        Shader.SetGlobalVector(BREATH, breathing ? new Vector4(breathPixels, breathSpeed, 0f, 0f) : Vector4.zero);
        if (cam == null || lensShader == null) return;
        EnsureQuad();
        Vector2 px = WaterLook.FitToCamera(quad.transform, quad);

        bool any = false;
        float viewH = cam.orthographicSize * 2f, viewW = viewH * cam.aspect;
        Vector2 bl = (Vector2)cam.transform.position - new Vector2(viewW, viewH) * 0.5f;
        for (int i = 0; i < MAX; i++)
        {
            var r = live[i];
            if (r.strength <= 0f) { packed[i] = Vector4.zero; continue; }
            float u = r.age / rippleLife;
            Vector2 c = (r.world - bl) * PPU;
            packed[i] = new Vector4(c.x, c.y, r.age * rippleSpeed, tapStrength * r.strength * Mathf.Pow(1f - u, 1.5f));
            any = true;
        }
        mat.SetVectorArray(RIPPLES, packed);
        mat.SetVector(SURF, new Vector4(waterline, mirrorBand, squash, surfaceMirror ? reflection : 0f));
        mat.SetVector(WAVE, new Vector4(mirrorWobble, mirrorWobbleSpeed, wavelength, ringWidth));
        // nothing to bend: skip the full-screen redraw
        quad.enabled = any || (surfaceMirror && reflection > 0f);
    }

    void EnsureQuad()
    {
        if (quad != null) return;
        var go = new GameObject("Water Lens") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        quad = go.AddComponent<SpriteRenderer>();
        quad.sprite = WhitePixel();
        mat = new Material(lensShader) { hideFlags = HideFlags.DontSave };
        quad.sharedMaterial = mat;
        quad.sortingLayerName = "Foreground"; quad.sortingOrder = -1000;
    }

    static Sprite white;
    public static Sprite WhitePixel()
    {
        if (white != null) return white;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        tex.SetPixel(0, 0, Color.white); tex.Apply();
        white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return white;
    }
}
