using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The big "a fry hatched!" moment (2026-12-14).
// An orb of light pops up in the middle of the tank: a see-through glowing bubble (HatchGlow shape 3)
// outlined by shimmering particles, with tiny lights swirling inside, in a pool of glow and drifting motes
// (all additive HatchGlow particles). It bobs and wobbles, cracks twice (light spills out, sparks fly) and bursts
// in a flash, shockwave ring, sparkles and bubbles - and the REAL newborn
// (its own genes and colours) is there in its place. Then a congratulations card lets the player
// name it straight away. While it plays the fry is held at the centre with the courtship
// "swim to this point" mode (FishController itself is frozen and never disabled), drawn in front.
// More hatches arriving at once wait their turn.
public class HatchCelebration : MonoBehaviour
{
    public static bool Active => current != null;
    static HatchCelebration current;
    struct Req { public FishState baby; public string mum, dad; public bool first; }
    static readonly System.Collections.Generic.Queue<Req> queue = new System.Collections.Generic.Queue<Req>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { current = null; queue.Clear(); celebrated.Clear(); }

    // fish that got the big celebration: FishHatchReveal skips its small "NEW HATCH" banner for them
    static readonly System.Collections.Generic.HashSet<string> celebrated = new System.Collections.Generic.HashSet<string>();
    public static bool Celebrated(string fishId) => !string.IsNullOrEmpty(fishId) && celebrated.Contains(fishId);

    public static void Play(FishState baby, string mum, string dad, bool first)
    {
        if (baby == null) return;
        var id = baby.GetComponent<FishIdentity>()?.Id;
        if (!string.IsNullOrEmpty(id)) celebrated.Add(id);
        var r = new Req { baby = baby, mum = mum, dad = dad, first = first };
        if (current != null) { queue.Enqueue(r); return; }
        var go = new GameObject("HatchCelebration");
        current = go.AddComponent<HatchCelebration>();
        current.Begin(r);
    }

    const string LAYER = "Foreground";
    const float SHOWCASE = 2.4f;
    const float CARD_Y = 196f;          // the naming card's top, in game pixels        // the newborn is shown this much bigger while it's celebrated
    const float T_POP = 0.45f, T_CRACK1 = 2.0f, T_CRACK2 = 2.5f, T_BURST = 3.0f, T_CARD = 3.45f;

    Req req;
    FishController fc; FishDepth depth; SwimAnimation anim;
    SpriteRenderer scrim, egg;
    Material eggMat;
    int crackStage;
    float shellAcc, yolkAcc;
    const float EGG_SIZE = 1.75f;        // world units across the egg's quad
    ParticleSystem halo, motes, sparkles, flash, ring, burstStars, burstDots, bubbles, shell, yolk;
    Renderer[] fryRenderers; bool[] fryWasOn;
    Vector2 center;
    float t, outT = -1f;
    bool burst, cardShown;
    Canvas canvas; CanvasGroup cardGroup; RectTransform card, title; TMP_InputField nameInput;

    void Begin(Req r)
    {
        req = r;
        fc = r.baby.GetComponent<FishController>();
        depth = r.baby.GetComponent<FishDepth>();
        anim = r.baby.GetComponent<SwimAnimation>();
        var view = EconomyHub.View;
        center = view.center + new Vector2(0f, view.height * 0.06f);

        var white = MakeWhite();
        scrim = Make("Scrim", white, 32000);
        scrim.color = new Color(0.01f, 0.08f, 0.1f, 0f);
        scrim.transform.position = new Vector3(view.center.x, view.center.y, 0f);
        scrim.transform.localScale = new Vector3(view.width + 2f, view.height + 2f, 1f) * 32f;   // white sprite is 1/32 u
        egg = Make("Egg", white, 32010);
        var sh = Resources.Load<Shader>("Hatch/HatchGlow");
        if (sh != null)
        {
            eggMat = new Material(sh) { name = "HatchEgg", hideFlags = HideFlags.HideAndDontSave };
            eggMat.SetFloat("_Shape", 3f); eggMat.SetFloat("_Crack", 0f);
            egg.sharedMaterial = eggMat;
        }
        egg.color = new Color(0.75f, 1f, 0.95f, 0.9f);
        egg.transform.position = center;
        egg.transform.localScale = Vector3.zero;
        BuildParticles();

        // hold the fry at the centre, in front, hidden until the egg bursts
        if (fc != null) { fc.EnterCourtship(); fc.SetCourtTarget(center, 1f); fc.transform.position = center; }
        if (depth != null) { depth.depth = 0f; depth.SetSortOverride(LAYER, 32012); }
        fryRenderers = r.baby.GetComponentsInChildren<Renderer>(true);
        fryWasOn = new bool[fryRenderers.Length];
        for (int i = 0; i < fryRenderers.Length; i++) { fryWasOn[i] = fryRenderers[i].enabled; fryRenderers[i].enabled = false; }

        BuildUI();
        AudioManager.Instance?.PlayWhoosh();
    }

    static Sprite whiteSprite;
    static Sprite MakeWhite()
    {
        if (whiteSprite != null) return whiteSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px); tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 128f);
        return whiteSprite;
    }

    SpriteRenderer Make(string n, Sprite s, int order)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingLayerName = LAYER; sr.sortingOrder = order;
        return sr;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        t += dt;
        if (fc != null) fc.SetCourtTarget(center, 1f);     // keep the newborn at centre stage

        float fadeIn = Mathf.Clamp01(t / 0.5f), fadeOut = outT >= 0f ? 1f - Mathf.Clamp01(outT / 0.45f) : 1f;
        float vis = fadeIn * fadeOut;
        scrim.color = new Color(scrim.color.r, scrim.color.g, scrim.color.b, 0.5f * vis);

        if (!burst)
        {
            // pop in with an overshoot, bob, wobble harder and harder, crack, shake
            float s = t < T_POP ? BackOut(t / T_POP) : 1f;
            egg.transform.localScale = Vector3.one * (s * EGG_SIZE * 32f);     // white sprite is 1/32 u
            float wob = t < T_POP ? 0f : Mathf.Sin((t - T_POP) * 7f) * Mathf.Lerp(3f, 9f, Mathf.Clamp01((t - T_POP) / (T_CRACK1 - T_POP)));
            if (t >= T_CRACK1) wob = Mathf.Sin(t * 42f) * (t >= T_CRACK2 ? 9f : 6f);
            egg.transform.rotation = Quaternion.Euler(0, 0, Mathf.Round(wob));
            egg.transform.position = center + new Vector2(0f, Mathf.Sin(t * 2.4f) * 0.06f);
            // a heartbeat glow that quickens as the hatch nears
            float beat = Mathf.Lerp(2.2f, 7f, Mathf.Clamp01(t / T_BURST));
            float glow = 0.8f + 0.2f * Mathf.Sin(t * beat) + (crackStage * 0.12f);
            egg.color = new Color(0.75f * glow, 1f * glow, 0.95f * glow, 0.9f * Mathf.Clamp01(t / 0.2f));
            int f = t >= T_CRACK2 ? 2 : t >= T_CRACK1 ? 1 : 0;
            if (f != crackStage)
            {
                crackStage = f; AudioManager.Instance?.PlayBubble();
                Emit(sparkles, 10, center + new Vector2(0f, 0.12f), 0.5f, 1.2f, 2.4f);     // sparks fly from the crack
                Emit(motes, 14, center + new Vector2(0f, 0.12f), 0.5f, 0.6f, 1.6f);
            }
            // the crack opens outwards from the middle
            float crackTo = crackStage == 0 ? 0f : crackStage == 1 ? 0.45f : 1f;
            if (eggMat != null) eggMat.SetFloat("_Crack", Mathf.MoveTowards(eggMat.GetFloat("_Crack"), crackTo, dt * 3f));
            EggParticles(dt, s, egg.transform.position, egg.transform.eulerAngles.z);
            if (t >= T_BURST) Burst();
        }


        if (anim != null && burst)
        {
            float pop = BackOut(Mathf.Clamp01((t - T_BURST) / 0.45f));
            anim.showcase = Mathf.Lerp(0.2f, SHOWCASE, pop);
            if (outT >= 0f) anim.showcase = Mathf.Lerp(SHOWCASE, 1f, Mathf.Clamp01(outT / 0.45f));
        }
        if (burst && !cardShown && t >= T_CARD) ShowCard();
        if (cardShown && outT < 0f)
        {
            float u = Mathf.Clamp01((t - T_CARD) / 0.35f);
            cardGroup.alpha = u;
            card.anchoredPosition = new Vector2(card.anchoredPosition.x, -Mathf.Round(Mathf.Lerp(CARD_Y + 12f, CARD_Y, BackOut(u))));
            title.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, BackOut(u));
        }
        if (outT >= 0f)
        {
            outT += dt;
            cardGroup.alpha = fadeOut;
            if (outT >= 0.45f) Finish();
        }
    }

    // the shell's outline shimmers with particles, and little lights swirl up inside it
    void EggParticles(float dt, float scale, Vector2 pos, float rotDeg)
    {
        if (scale <= 0.05f) return;
        float rate = Mathf.Lerp(45f, 90f, Mathf.Clamp01(t / T_BURST));
        shellAcc += dt * rate; yolkAcc += dt * 14f;
        var rot = Quaternion.Euler(0, 0, rotDeg);
        float half = EGG_SIZE * 0.5f * scale;
        while (shellAcc >= 1f)
        {
            shellAcc -= 1f;
            float a = Random.value * Mathf.PI * 2f;
            Vector2 local = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.8f * 0.94f) * half;
            Vector2 wp = pos + (Vector2)(rot * local);
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(wp.x, wp.y, -0.1f),
                velocity = (Vector2)(rot * local.normalized) * Random.Range(0.02f, 0.12f),
                applyShapeToPosition = false
            };
            shell.Emit(ep, 1);
        }
        while (yolkAcc >= 1f)
        {
            yolkAcc -= 1f;
            Vector2 local = Random.insideUnitCircle * 0.55f * half;
            Vector2 wp = pos + (Vector2)(rot * local);
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(wp.x, wp.y, -0.1f),
                velocity = new Vector2(Random.Range(-0.08f, 0.08f), Random.Range(0.1f, 0.3f)),
                applyShapeToPosition = false
            };
            yolk.Emit(ep, 1);
        }
    }

    static float BackOut(float x) { x = Mathf.Clamp01(x); float c1 = 1.9f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3) + c1 * Mathf.Pow(x - 1f, 2); }

    void Burst()
    {
        burst = true;
        egg.enabled = false;
        // the shell flies apart as a ring of light
        for (int i = 0; i < 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f;
            var ep = new ParticleSystem.EmitParams { position = new Vector3(center.x + d.x * EGG_SIZE * 0.5f, center.y + d.y * EGG_SIZE * 0.5f, -0.1f),
                velocity = d * Random.Range(2.2f, 3.6f), applyShapeToPosition = false };
            shell.Emit(ep, 1);
        }
        for (int i = 0; i < fryRenderers.Length; i++) if (fryRenderers[i] != null) fryRenderers[i].enabled = fryWasOn[i];
        Emit(flash, 1, center, 0f, 0f, 0f);
        Emit(ring, 1, center, 0f, 0f, 0f);
        Emit(burstStars, 36, center, 0.2f, 2.5f, 6.5f);
        Emit(burstDots, 40, center, 0.25f, 1.2f, 4.5f);
        Emit(bubbles, 14, center, 0.45f, 0.1f, 0.4f);
        var em = halo.emission; em.rateOverTime = 5f;           // the light pool calms down round the newborn
        AudioManager.Instance?.PlayFryBorn();
        AudioManager.Instance?.PlaySparkle();
    }

    // ---- particles --------------------------------------------------------------------------------

    static readonly Color GOLD = GlowFX.GOLD, CREAM = GlowFX.CREAM, AQUA = GlowFX.AQUA;

    ParticleSystem MakeSystem(string n, int shape, int order, float life0, float life1, float size0, float size1,
                          Color a, Color b, float rate, float radius, Vector2 vel, float drag, float gravity, AnimationCurve sizeCurve)
        => GlowFX.Make(n, transform, center, shape, LAYER, order, life0, life1, size0, size1, a, b, rate, radius, vel, drag, gravity, sizeCurve);

    void BuildParticles()
    {
        var swell = AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.15f);
        var twinkle = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
        var grow = new AnimationCurve(new Keyframe(0f, 0.08f, 0f, 3f), new Keyframe(1f, 1f, 0.3f, 0f));
        // a pool of warm light behind the egg, always breathing
        halo = MakeSystem("Halo", 0, 32002, 1.1f, 1.5f, 3.4f, 4.4f, new Color(GOLD.r, GOLD.g, GOLD.b, 0.16f), new Color(CREAM.r, CREAM.g, CREAM.b, 0.11f), 7f, 0f, Vector2.zero, 0f, 0f, swell);
        // golden motes drifting up around it
        motes = MakeSystem("Motes", 0, 32004, 1.4f, 2.4f, 0.1f, 0.22f, GOLD, CREAM, 22f, 1.6f, new Vector2(0.12f, 0.45f), 0f, 0f, null);
        // little four-point twinkles popping in and out
        sparkles = MakeSystem("Sparkles", 1, 32016, 0.5f, 0.9f, 0.35f, 0.7f, CREAM, Color.white, 7f, 1.3f, Vector2.zero, 0f, 0f, twinkle);
        // burst pieces (emitted by hand)
        flash = MakeSystem("Flash", 0, 32017, 0.45f, 0.45f, 7f, 7f, new Color(1f, 0.95f, 0.8f, 0.9f), new Color(1f, 0.95f, 0.8f, 0.9f), 0f, 0f, Vector2.zero, 0f, 0f, grow);
        ring = MakeSystem("Ring", 2, 32017, 0.6f, 0.6f, 6.5f, 6.5f, new Color(1f, 0.9f, 0.55f, 0.9f), new Color(1f, 0.9f, 0.55f, 0.9f), 0f, 0f, Vector2.zero, 0f, 0f, grow);
        burstStars = MakeSystem("BurstStars", 1, 32016, 0.8f, 1.4f, 0.35f, 0.8f, GOLD, Color.white, 0f, 0f, Vector2.zero, 2.4f, 0.15f, twinkle);
        burstDots = MakeSystem("BurstDots", 0, 32015, 0.7f, 1.3f, 0.1f, 0.26f, GOLD, AQUA, 0f, 0f, Vector2.zero, 2f, -0.1f, null);
        shell = MakeSystem("Shell", 0, 32011, 0.35f, 0.7f, 0.1f, 0.2f, AQUA, CREAM, 0f, 0f, Vector2.zero, 1.5f, 0f, twinkle);
        yolk = MakeSystem("Yolk", 0, 32011, 0.7f, 1.2f, 0.08f, 0.17f, CREAM, GOLD, 0f, 0f, Vector2.zero, 0f, 0f, twinkle);
        bubbles = MakeSystem("Bubbles", 2, 32014, 1.2f, 1.8f, 0.14f, 0.3f, new Color(AQUA.r, AQUA.g, AQUA.b, 0.8f), new Color(1f, 1f, 1f, 0.8f), 0f, 0f, new Vector2(0.2f, 1.4f), 0f, 0f, null);
    }

    static void Emit(ParticleSystem ps, int n, Vector2 p, float radius, float s0, float s1) => GlowFX.Emit(ps, n, p, radius, s0, s1);

    // On the way out: stop emitting and let what's already flying finish on its own
    void ReleaseParticles() => GlowFX.Release(gameObject);

    // ---- the congratulations card ---------------------------------------------------------------

    void BuildUI()
    {
        canvas = PixelUI.CreateCanvas("HatchCanvas", 130);
        canvas.transform.SetParent(transform, false);
        var theme = FinpalsUITheme.Current;
        // an invisible full-screen blocker: no tank taps or other menus while this plays
        var block = PixelUI.Rect("Blocker", canvas.transform, 0, 0, 480, 270);
        block.anchorMin = Vector2.zero; block.anchorMax = Vector2.one; block.offsetMin = block.offsetMax = Vector2.zero;
        block.gameObject.AddComponent<Image>().color = Color.clear;

        var root = PixelUI.Rect("Root", canvas.transform, 0, 0, 480, 270);
        cardGroup = root.gameObject.AddComponent<CanvasGroup>(); cardGroup.alpha = 0f;

        title = PixelUI.Rect("TitleBox", root, 0, 18, 480, 40);
        var big = FishDetailsTypography.Label("Title", title, 0, 0, 480, 26, "CONGRATULATIONS!", new Color32(255, 214, 58, 255), 26, TextAnchor.UpperCenter);
        big.outlineWidth = 0.2f; big.outlineColor = new Color32(60, 26, 6, 255);
        big.enableVertexGradient = true;
        big.colorGradient = new VertexGradient(new Color32(255, 246, 150, 255), new Color32(255, 246, 150, 255), new Color32(255, 186, 30, 255), new Color32(255, 186, 30, 255));
        FishDetailsTypography.Label("Subtitle", title, 0, 26, 480, 14,
            req.first ? "YOUR VERY FIRST FRY HATCHED!" : "A NEW FRY HATCHED!", Color.white, 14, TextAnchor.UpperCenter);
        // what it is, in its rarity colour (this used to be a separate banner afterwards)
        var info = fc != null ? FishHatchReveal.Describe(fc) : null;
        if (info != null)
        {
            var kind = FishDetailsTypography.Label("Kind", title, 0, 42, 480, 12,
                (info.RarityLabel + " \u00b7 " + info.species).ToUpperInvariant(), FishRarityStyle.Accent(info.rarity), 11, TextAnchor.UpperCenter);
            kind.outlineWidth = 0.2f; kind.outlineColor = new Color32(10, 20, 28, 255);
        }
        title.pivot = new Vector2(.5f, .5f); title.anchoredPosition = new Vector2(240f, -38f);

        // one simple row: the name (already picked, ready to retype) and OK
        card = (RectTransform)PixelUI.Box("Panel", root, 150, CARD_Y, 180, 46, theme.BackgroundPanel, theme.BorderBright).transform;
        FishDetailsTypography.Label("Ask", card, 0, 4, 180, 12, "NAME YOUR FRY", theme.TextSecondary, 11, TextAnchor.UpperCenter);
        var box = SeaGlassUI.Fill("NameInput", card, 10, 19, 116, 20, theme.BackgroundInset, 3, true);
        var txt = FishDetailsTypography.Label("FishName", box.transform, 6, 2, 104, 16, "", theme.TextPrimary, 16);
        txt.richText = false;
        nameInput = box.gameObject.AddComponent<TMP_InputField>();
        nameInput.textViewport = box.rectTransform; nameInput.textComponent = txt;
        nameInput.characterLimit = 12; nameInput.caretColor = theme.Mint;
        nameInput.selectionColor = FinpalsUITheme.Alpha(theme.Turquoise, .4f);
        nameInput.text = req.baby.fishName;
        nameInput.onSubmit.AddListener(_ => Confirm());
        var b = TankMenuStyle.Button("Ok", card, 132, 20, 38, 18, "OK", Confirm, positive: true);
        FishDetailsTypography.ButtonLabel(b).alignment = TextAlignmentOptions.Center;
        root.gameObject.SetActive(false);
        rootGO = root.gameObject;
    }
    GameObject rootGO;

    void ShowCard()
    {
        cardShown = true;
        rootGO.SetActive(true);
        nameInput.Select(); nameInput.ActivateInputField();
    }

    void Confirm()
    {
        if (outT >= 0f || req.baby == null) return;
        ReleaseParticles();
        string n = (nameInput.text ?? "").Trim();
        if (n.Length > 0 && n != req.baby.fishName)
        {
            req.baby.fishName = n;
            FishGameplayEvents.Emit(FishGameplayEventType.FishRenamed, req.baby, metadata: n);
        }
        nameInput.DeactivateInputField();
        outT = 0f;
        AudioManager.Instance?.PlayButton();
    }

    void Finish()
    {
        if (anim != null) anim.showcase = 1f;
        if (fc != null) fc.ExitCourtship();
        if (depth != null) depth.ClearSortOverride();
        if (eggMat != null) Destroy(eggMat);
        current = null;
        Destroy(gameObject);
        if (queue.Count > 0) { var nx = queue.Dequeue(); Play(nx.baby, nx.mum, nx.dad, nx.first); }
    }

    void OnDestroy()
    {
        if (current == this)     // torn down early (scene change): let the fry go and show it again
        {
            current = null;
            if (fc != null) fc.ExitCourtship();
            if (depth != null) depth.ClearSortOverride();
            if (anim != null) anim.showcase = 1f;
            if (eggMat != null) Destroy(eggMat);
            if (fryRenderers != null) for (int i = 0; i < fryRenderers.Length; i++) if (fryRenderers[i] != null) fryRenderers[i].enabled = fryWasOn[i];
        }
    }
}
