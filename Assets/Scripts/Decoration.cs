using UnityEngine;

// A buyable tank decoration (prop). Put this on the ROOT of each decoration prefab and add the
// prefab to DecorationManager's catalog to sell it in the Upgrades menu. Name, description,
// icon and shell/pearl cost are in the "Shop" section of this component in the Inspector.
// It rests on the sand in one of three ROWS:
//   FRONT  : right by the front glass, in front of the seagrass, full size
//   MIDDLE : halfway back, behind the seagrass, a little smaller (pre-drawn 85% frames) and hazier
//   BACK   : by the back glass, smaller still (70%), hazed into the water, behind every fish;
//            shifts with the phone tilt like the back of the tank
// Hold it for 3 seconds (or open placement mode) to pick it up and move it anywhere; let go and
// it floats back down to its row - unless it FLOATS (Olive's toys): then it stays right where you let
// go, anywhere in the water, bobbing gently (its height above the sand is saved as its "lift").
public class Decoration : ShopItem
{
    public enum Row { Front = 0, Middle = 1, Back = 2 }

    [Header("Placement")]
    public float groundY = -3.85f;               // world y of this object when it sits on the bottom
    public Row startRow = Row.Middle;            // row when first placed
    public float halfWidth = 1.0f;               // for keeping it on screen and tapping it
    public float halfHeight = 0.6f;              // for tapping / holding it
    [Tooltip("Seasonal decor: only in the shop during this season (0 winter, 1 spring, 2 summer, 3 autumn); -1 = always.")]
    public int seasonOnly = -1;
    [Tooltip("Stays wherever you let go of it (anywhere in the water) instead of floating down to the sand.")]
    public bool floats;
    [Tooltip("Everyone gets one free: set down on a clear spot on the reef side the first time the tank loads (the satchel's treasure chest).")]
    public bool freeGift;
    [Tooltip("An EXPEDITION SOUVENIR (see Souvenirs): never sold, it comes home with a find. Listed once you have it.")]
    public bool souvenir;

    [Header("Rarity (toys)")]
    public FishRarity rarity = FishRarity.Normal;
    [Tooltip("MYTHIC: hot-pink badge, rarest of all.")]
    public bool mythic;
    public override FishRarity ShopRarity => mythic ? FishRarity.Special : rarity;

    [System.Serializable]
    public class RotatableLayer
    {
        public SpriteRenderer target;
        public Sprite[] frames;                  // pre-drawn sprites: for each rotation step, framesPerAngle animation frames
        public Sprite[] framesMiddle;            // the same frames drawn at 85% (middle row) - prop_rows.py
        public Sprite[] framesBack;              // ...and at 70% (back row)
        [Min(1)] public int framesPerAngle = 1;  // >1 = animated (e.g. a lid opening), picked with SetLayerFrame
    }

    [Header("Rotation")]
    [Tooltip("Pre-drawn angle frames (same count in every layer). Leave empty to rotate the transform instead.")]
    public RotatableLayer[] rotatable;
    public float rotationStepDeg = 10f;
    public int minStep = -6, maxStep = 6;        // steps either side of upright
    public int startStep = 0;                    // e.g. -2 = tilted 20 degrees, like it crashed
    [Tooltip("Effect anchors (bubble spouts, sparkle points...) that swing round with the prop when it's rotated.")]
    public Transform[] rotateWith;
    [Tooltip("Per frame: world distance from the sprite centre down to its lowest pixel. When set, the prop sits on floorY at every angle instead of groundY.")]
    public float[] frameBottoms;
    public float floorY = -4.06f;                // where props stand: a few pixels back on the sand floor
    public float buryDepth = 0.06f;              // how far it digs into the bottom (crashed look)

    [Header("Sinking (after you let go of it)")]
    public float sinkGravity = 2.2f;             // how quickly it picks up speed
    public float sinkMaxSpeed = 1.3f;            // world units / second — slow, like it's floating down
    public float sinkSway = 0.07f;               // side-to-side drift while it sinks

    public int RotationStep { get; private set; }
    public float RotationDeg => RotationStep * rotationStepDeg;
    public Row CurrentRow { get; private set; }
    public bool InFront => CurrentRow == Row.Front;
    public float RowScale => ROW_SCALE[(int)CurrentRow];
    public float RowDepth => ROW_DEPTH[(int)CurrentRow];       // the fish depth that matches this row (0 front .. 1 back)
    public bool Carried { get; private set; }
    public bool Sinking { get; private set; }
    public float HomeX { get; private set; }     // where it will come to rest (saved)
    public float Lift { get; private set; }      // floating props: how far above the sand it stays (saved)

    // front row after the grass; middle row behind the grass (in front of far fish); back row behind everything
    static readonly int[] ROW_ORDER = { 20, -20, -60 };
    static readonly float[] ROW_SCALE = { 1f, 0.85f, 0.7f };
    static readonly float[] ROW_HAZE = { 0f, 0.2f, 0.42f };
    static readonly float[] ROW_TILT = { 0f, 0.4f, 0.8f };    // how much the phone tilt moves it (like the back glass)
    static readonly float[] ROW_DEPTH = { 0.05f, 0.45f, 0.9f };
    public int SortBase => ROW_ORDER[(int)CurrentRow];         // sorting order effects spawned by the prop should build on

    SpriteRenderer[] sprites;
    ParticleSystemRenderer[] particles;
    int[] spriteOffsets, particleOffsets;
    int[] layerFrame;                            // current animation frame of each rotatable layer
    Vector3[] anchorBase;
    Vector2 pos;                                 // unsnapped position (drawn snapped to the pixel grid)
    float sinkSpeed, sinkT, landT = -1f, bubbleT, dip;
    bool[] hazeable;                             // renderers drawn with the haze material (_Fog)
    Color[] baseColors;                          // the others get tinted toward the water instead
    MaterialPropertyBlock mpb;
    static Material hazeMat;
    static readonly int FOG = Shader.PropertyToID("_Fog");

    public static readonly System.Collections.Generic.List<Decoration> All = new System.Collections.Generic.List<Decoration>();

    void Awake() { Capture(); }
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Capture()
    {
        if (sprites != null) return;
        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        particles = GetComponentsInChildren<ParticleSystemRenderer>(true);
        spriteOffsets = new int[sprites.Length];
        particleOffsets = new int[particles.Length];
        for (int i = 0; i < sprites.Length; i++) spriteOffsets[i] = sprites[i].sortingOrder;       // keep parts in their order
        for (int i = 0; i < particles.Length; i++) particleOffsets[i] = particles[i].sortingOrder;
        pos = transform.position; HomeX = pos.x;
        layerFrame = new int[rotatable != null ? rotatable.Length : 0];
        anchorBase = new Vector3[rotateWith != null ? rotateWith.Length : 0];
        for (int i = 0; i < anchorBase.Length; i++) if (rotateWith[i] != null) anchorBase[i] = rotateWith[i].localPosition;
        // plain sprites switch to the haze-capable sprite material in play (same look, plus _Fog)
        hazeable = new bool[sprites.Length];
        baseColors = new Color[sprites.Length];
        if (Application.isPlaying && hazeMat == null) hazeMat = Resources.Load<Material>("PropHaze");
        for (int i = 0; i < sprites.Length; i++)
        {
            baseColors[i] = sprites[i].color;
            var m = sprites[i].sharedMaterial;
            if (Application.isPlaying && hazeMat != null && (m == null || m.name.StartsWith("Sprite-Lit-Default") || m.name.StartsWith("Sprite-Unlit-Default")))
            { sprites[i].sharedMaterial = hazeMat; hazeable[i] = true; }
        }
        CurrentRow = startRow;
        SetRow(startRow);
        SetRotation(startStep);
    }

    // Rotate to a step (clamped). Uses the pre-drawn frames when there are any, so the pixel
    // art stays crisp at every angle; otherwise rotates the object itself.
    public void SetRotation(int step)
    {
        RotationStep = Mathf.Clamp(step, minStep, maxStep);
        bool framed = false;
        if (rotatable != null)
            for (int l = 0; l < rotatable.Length; l++) framed |= ApplyLayer(l);
        transform.localRotation = framed ? Quaternion.identity : Quaternion.Euler(0f, 0f, RotationDeg);
        PlaceAnchors(framed);
        if (!Carried && !Sinking) { pos.y = HomeY(); Draw(); }                   // keep it on the bottom (or at its lift)
        else if (pos.y < RestY()) { pos.y = RestY(); Draw(); }
    }

    public void Rotate(int dir) { Capture(); SetRotation(RotationStep + dir); }

    // Show animation frame `frame` of rotatable layer `layer` (at the current angle).
    public void SetLayerFrame(int layer, int frame)
    {
        Capture();
        if (layer < 0 || layer >= layerFrame.Length || layerFrame[layer] == frame) return;
        layerFrame[layer] = frame;
        ApplyLayer(layer);
    }

    bool ApplyLayer(int l)
    {
        var layer = rotatable[l];
        if (layer == null || layer.target == null || layer.frames == null || layer.frames.Length == 0) return false;
        // the pre-drawn smaller frames for this row (falls back to scaling the full-size ones)
        var set = CurrentRow == Row.Back ? layer.framesBack : CurrentRow == Row.Middle ? layer.framesMiddle : null;
        // (HD: the pre-drawn row copies are only used if they're as detailed as the main frames;
        //  older low-res copies are skipped and the HD frames are scaled instead)
        bool drawn = set != null && set.Length == layer.frames.Length && set[0] != null && layer.frames[0] != null
                     && set[0].pixelsPerUnit >= layer.frames[0].pixelsPerUnit - 0.5f;
        if (!drawn) set = layer.frames;
        float sc = drawn || CurrentRow == Row.Front ? 1f : RowScale;
        layer.target.transform.localScale = new Vector3(sc, sc, 1f);
        int fpa = Mathf.Max(1, layer.framesPerAngle);
        int angles = Mathf.Max(1, set.Length / fpa);
        int a = Mathf.Clamp(RotationStep - minStep, 0, angles - 1);
        int f = layerFrame != null && l < layerFrame.Length ? Mathf.Clamp(layerFrame[l], 0, fpa - 1) : 0;
        layer.target.sprite = set[Mathf.Min(a * fpa + f, set.Length - 1)];
        return true;
    }

    // effect anchors swing round with the prop and shrink with its row
    void PlaceAnchors(bool rotateThem)
    {
        if (anchorBase == null) return;
        var q = rotateThem ? Quaternion.Euler(0f, 0f, RotationDeg) : Quaternion.identity;
        for (int i = 0; i < anchorBase.Length; i++) if (rotateWith[i] != null) rotateWith[i].localPosition = q * (anchorBase[i] * RowScale);
    }

    bool IsLayerTarget(SpriteRenderer r)
    {
        if (rotatable != null) foreach (var l in rotatable) if (l != null && l.target == r) return true;
        return false;
    }

    // Back / middle / front (see the top of the file).
    public void SetRow(Row row)
    {
        Capture();
        CurrentRow = row;
        int b = SortBase;
        float haze = ROW_HAZE[(int)row];
        if (mpb == null) mpb = new MaterialPropertyBlock();
        for (int i = 0; i < sprites.Length; i++)
        {
            var r = sprites[i];
            r.sortingLayerName = "Plants"; r.sortingOrder = b + spriteOffsets[i];
            if (!IsLayerTarget(r)) r.transform.localScale = new Vector3(RowScale, RowScale, 1f);     // glows etc.
            if (hazeable[i]) { r.GetPropertyBlock(mpb); mpb.SetFloat(FOG, haze); r.SetPropertyBlock(mpb); }
            else
            {
                // custom-shader parts (glows, lights, lava...): dim toward the water; keep their own alpha
                var t = Color.Lerp(Color.white, new Color(0.62f, 0.78f, 0.84f), haze * 1.6f);
                var c = r.color; var bc = baseColors[i];
                r.color = new Color(bc.r * t.r, bc.g * t.g, bc.b * t.b, c.a);
            }
        }
        for (int i = 0; i < particles.Length; i++) { particles[i].sortingLayerName = "Plants"; particles[i].sortingOrder = b + particleOffsets[i]; }
        bool framed = false;
        if (rotatable != null) for (int l = 0; l < rotatable.Length; l++) framed |= ApplyLayer(l);
        PlaceAnchors(framed);
        if (!Carried && !Sinking) { pos.y = HomeY(); Draw(); }
        else if (pos.y < RestY()) { pos.y = RestY(); Draw(); }
    }

    // (older callers) in front of / behind the seagrass
    public void SetDepth(bool inFront) => SetRow(inFront ? Row.Front : Row.Middle);

    // Sits it on the bottom at x (kept on screen, drawn snapped to the pixel grid). Returns the
    // clamped, unsnapped x so a slow drag can keep accumulating sub-pixel movement.
    public float SetX(float x)
    {
        Capture();
        Carried = Sinking = false;
        pos = new Vector2(ClampX(x), HomeY());
        HomeX = pos.x;
        Draw();
        return pos.x;
    }

    // ---- pick up / carry / let go ----

    // Follow the finger anywhere in the tank (kept on screen and never below the bottom).
    public Vector2 Carry(Vector2 world)
    {
        Capture();
        Carried = true; Sinking = false; landT = -1f;
        var cam = Camera.main;
        float top = cam != null ? cam.ViewportToWorldPoint(Vector3.one).y - halfHeight * RowScale : 3f;
        pos = new Vector2(ClampX(world.x), Mathf.Clamp(world.y, RestY(), Mathf.Max(RestY(), top)));
        HomeX = pos.x;
        Draw();
        return pos;
    }

    // Let go: it floats down to the bottom from wherever it is (a floating prop just stays there).
    public void Drop()
    {
        Carried = false;
        HomeX = pos.x;
        if (floats)
        {
            Lift = Mathf.Clamp(pos.y - RestY(), 0f, MaxLift());
            pos.y = HomeY(); landT = 0f; Bubbles(2, 0.6f);
            Draw();
            return;
        }
        if (pos.y <= RestY() + 0.01f) { pos.y = RestY(); Draw(); return; }
        Sinking = true; sinkSpeed = 0f; sinkT = 0f; bubbleT = 0.15f;
    }

    void Update()
    {
        if (Sinking)
        {
            float dt = Time.deltaTime, rest = RestY();
            sinkT += dt;
            sinkSpeed = Mathf.Min(sinkMaxSpeed, sinkSpeed + sinkGravity * dt);
            pos.y -= sinkSpeed * dt;
            // gentle side drift that eases out as it nears the bottom, so it lands where you let go
            float ease = Mathf.Clamp01((pos.y - rest) / 1.2f);
            pos.x = ClampX(HomeX + Mathf.Sin(sinkT * 2.4f) * sinkSway * ease);
            bubbleT -= dt;
            if (bubbleT <= 0f) { bubbleT = Random.Range(0.25f, 0.5f); Bubbles(1, 0.3f); }   // a trail of bubbles
            if (pos.y <= rest)
            {
                pos = new Vector2(HomeX, rest);
                Sinking = false; landT = 0f;
                Bubbles(4, 0.9f);                                     // a little puff as it settles
            }
            Draw();
        }
        else if (landT >= 0f)
        {
            // settle: dips a pixel into the bottom and back
            landT += Time.deltaTime;
            dip = landT < 0.18f ? 1f / 32f : 0f;
            if (landT >= 0.18f) { landT = -1f; dip = 0f; }
        }
    }

    // drawn on the pixel grid; back rows drift with the phone tilt like the back of the tank
    void LateUpdate()
    {
        Vector2 off = Vector2.zero;
        var d = DepthFX.Instance;
        if (d != null && CurrentRow != Row.Front)
        {
            var t = d.TiltOffsetPixels * ROW_TILT[(int)CurrentRow];
            off = new Vector2(Mathf.Round(t.x), Mathf.Round(t.y)) / 32f;
        }
        float bob = floats && !Carried && Lift > 0.05f ? Mathf.Round(Mathf.Sin(Time.time * 1.3f + HomeX) * 1.2f) / 32f : 0f;   // drifts a pixel up and down
        transform.position = new Vector3(Snap(pos.x) + off.x, Snap(pos.y - dip) + off.y + bob, 0f);
    }

    void Bubbles(int n, float spread)
    {
        for (int i = 0; i < n; i++)
            SpawnBubble(new Vector2(pos.x + Random.Range(-halfWidth, halfWidth) * spread, pos.y + Random.Range(-0.1f, 0.2f)), Random.Range(0.6f, 1f));
    }

    static Sprite bubbleSprite;

    // One rising bubble from this prop (drawn with it: behind or in front of the seagrass).
    public void SpawnBubble(Vector2 world, float scale = 1f, float rise = 0.9f)
    {
        if (bubbleSprite == null) bubbleSprite = Resources.Load<Sprite>("bubble");
        if (bubbleSprite == null) return;
        var go = new GameObject("Bubble");
        go.transform.position = new Vector3(world.x, world.y, 0f);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = bubbleSprite; sr.sortingLayerName = "Plants"; sr.sortingOrder = SortBase + 5;
        var b = go.AddComponent<Bubble>();
        b.rise = rise;
    }

    float ClampX(float x)
    {
        float l = TankSpace.Left + halfWidth * RowScale * 0.6f;      // anywhere in the whole tank
        float r = TankSpace.Right - halfWidth * RowScale * 0.6f;
        return Mathf.Clamp(x, l, r);
    }

    static float Snap(float v) => Px.Snap(v);
    void Draw() => transform.position = new Vector3(Snap(pos.x), Snap(pos.y), 0f);

    // where this row's patch of sand is: the floor rises toward the back glass (DepthFX)
    float RowFloor()
    {
        if (CurrentRow == Row.Front) return floorY;
        var cam = Camera.main;
        float bottom = cam != null ? cam.transform.position.y - cam.orthographicSize : -4.22f;
        float band = DepthFX.Instance != null ? DepthFX.Instance.floorDepth : 22f;
        return CurrentRow == Row.Middle ? bottom + (band * 0.5f + 1f) / 32f : bottom + (band - 3f) / 32f;
    }

    // where it stays: on the sand, or (floating props) its lift above the sand
    float HomeY() => RestY() + (floats ? Lift : 0f);

    // floating props: put it this far above its patch of sand (kept inside the water)
    public void SetLift(float lift)
    {
        Capture();
        Lift = floats ? Mathf.Clamp(lift, 0f, MaxLift()) : 0f;
        if (!Carried && !Sinking) { pos.y = HomeY(); Draw(); }
    }

    float MaxLift()
    {
        var cam = Camera.main;
        float top = cam != null ? cam.ViewportToWorldPoint(Vector3.one).y - halfHeight * RowScale - 0.25f : 3f;
        return Mathf.Max(0f, top - RestY());
    }

    float RestY()
    {
        int i = RotationStep - minStep;
        if (frameBottoms != null && i >= 0 && i < frameBottoms.Length) return RowFloor() + (frameBottoms[i] - buryDepth) * RowScale;
        return groundY + (RowFloor() - floorY);
    }

    public bool Contains(Vector2 world)
        => Mathf.Abs(world.x - transform.position.x) <= halfWidth * RowScale && Mathf.Abs(world.y - transform.position.y) <= (halfHeight + 0.3f) * RowScale;
}
