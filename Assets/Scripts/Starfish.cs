using System.Collections.Generic;
using UnityEngine;

// The STARFISH (a helper you buy, up to 3, each its own colour: orange / purple / coral). It
// clings to the front glass and creeps along very slowly, mostly low down, turning a little as it
// goes. Now and then it creeps down to the sand at the bottom of the glass and SIFTS it; sometimes
// it turns something up (a small glint shows above it) - tap it then for a few shells. Tap it any
// other time and it curls its arms up for a moment. Art: critter_art.py (Resources/Critters/star_*).
[RequireComponent(typeof(SpriteRenderer))]
public class Starfish : MonoBehaviour, ICritter
{
    public static readonly List<Starfish> Active = new List<Starfish>();

    [Header("Creeping")]
    public float speed = 0.07f;                       // world units / second - slower than the snail
    public float turnEvery = 0.18f;                   // world units travelled per turn step

    [Header("Sifting the sand")]
    public Vector2 siftAfter = new Vector2(50f, 110f); // seconds of creeping before it heads down to sift
    public Vector2 siftFor = new Vector2(25f, 45f);
    [Range(0f, 1f)] public float findChance = 0.45f;
    public Vector2Int findShells = new Vector2Int(3, 7);

    const int ROTS = 6, FRAMES = 3;
    SpriteRenderer sr, glint;
    Sprite[] crawl, curl;
    int colour, rot, frame;
    Vector2 pos, target;
    float travelled, turnAcc, curlT, siftT, siftClock, retargetT, dropY, glintT;
    bool dropping, sifting, found;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.sortingLayerName = "Default"; sr.sortingOrder = 55;   // on the glass: over the algae (50), under the snail (56)
    }

    public void Place(bool dropIn, int index)
    {
        colour = ((index % 3) + 3) % 3;
        crawl = new Sprite[ROTS * FRAMES]; curl = new Sprite[ROTS];
        for (int r = 0; r < ROTS; r++)
        {
            for (int f = 0; f < FRAMES; f++) crawl[r * FRAMES + f] = Resources.Load<Sprite>("Critters/star_c" + colour + "_r" + r + "_f" + f);
            curl[r] = Resources.Load<Sprite>("Critters/star_c" + colour + "_r" + r + "_curl");
        }
        Bounds(out var lo, out var hi);
        rot = Random.Range(0, ROTS);
        pos = new Vector2(Random.Range(lo.x + 1f, hi.x - 1f), dropIn ? hi.y + 0.5f : Random.Range(lo.y + 0.6f, Mathf.Lerp(lo.y, hi.y, 0.45f)));
        dropY = Random.Range(lo.y + 0.8f, Mathf.Lerp(lo.y, hi.y, 0.4f));
        dropping = dropIn;
        target = pos;
        siftClock = Random.Range(siftAfter.x, siftAfter.y);
        Draw();
    }

    static void Bounds(out Vector2 lo, out Vector2 hi)
    {
        var cam = Camera.main;
        lo = cam.ViewportToWorldPoint(Vector3.zero); hi = cam.ViewportToWorldPoint(Vector3.one);
    }

    float SandY { get { Bounds(out var lo, out _); return lo.y + 0.42f; } }    // the bottom edge of the glass, on the sand
    static bool InTank => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Tank";

    void Update()
    {
        if (crawl == null) return;
        float dt = Time.deltaTime;
        if (dropping)
        {
            pos.y = Mathf.MoveTowards(pos.y, dropY, 1.6f * dt);
            if (pos.y <= dropY) { dropping = false; AudioManager.Instance?.PlayBubble(); }
            Draw();
            return;
        }
        if (curlT > 0f) { curlT -= dt; Draw(); return; }
        UpdateGlint(dt);
        if (found) { Draw(); return; }                    // waits for you to tap it

        if (sifting)
        {
            // shuffles in place on the sand, kicking up a grain now and then
            siftT -= dt;
            turnAcc += dt;
            if (turnAcc > 0.35f) { turnAcc = 0f; frame = (frame + 1) % FRAMES; }
            if (siftT <= 0f)
            {
                sifting = false;
                siftClock = Random.Range(siftAfter.x, siftAfter.y);
                if (InTank && Random.value < findChance) { found = true; AudioManager.Instance?.PlaySparkle(); }
                target = Wander();
            }
            Draw();
            return;
        }

        siftClock -= dt;
        bool headingDown = siftClock <= 0f;
        if (headingDown) target = new Vector2(target.x, SandY);
        retargetT -= dt;
        if (!headingDown && (retargetT <= 0f || Vector2.Distance(pos, target) < 0.1f)) { retargetT = Random.Range(6f, 12f); target = Wander(); }
        var to = target - pos;
        float step = Mathf.Min(to.magnitude, speed * dt);
        if (step > 0.0001f)
        {
            pos += to.normalized * step;
            travelled += step; turnAcc += step;
            if (turnAcc > turnEvery) { turnAcc = 0f; rot = (rot + (to.x >= 0 ? 1 : ROTS - 1)) % ROTS; }
            frame = (int)(travelled / 0.04f) % FRAMES;
        }
        if (headingDown && Mathf.Abs(pos.y - SandY) < 0.03f) { sifting = true; siftT = Random.Range(siftFor.x, siftFor.y); }
        Draw();
    }

    Vector2 Wander()
    {
        Bounds(out var lo, out var hi);
        // mostly low on the glass, now and then higher up
        float top = Random.value < 0.25f ? hi.y - 1.2f : Mathf.Lerp(lo.y, hi.y, 0.45f);
        return new Vector2(Random.Range(lo.x + 0.8f, hi.x - 0.8f), Random.Range(lo.y + 0.7f, top));
    }

    void UpdateGlint(float dt)
    {
        if (!found)
        {
            if (glint != null) glint.enabled = false;
            return;
        }
        if (glint == null)
        {
            var go = new GameObject("Glint");
            go.transform.SetParent(transform, false);
            glint = go.AddComponent<SpriteRenderer>();
            glint.sortingLayerName = "Default"; glint.sortingOrder = 57;
        }
        glintT += dt;
        float ph = (glintT * 0.9f) % 1f;
        int f = ph < 0.08f ? 0 : ph < 0.16f ? 1 : ph < 0.26f ? 2 : ph < 0.34f ? 1 : 0;
        glint.enabled = true;
        glint.sprite = EconomyHub.Art("glint_" + f);
        glint.transform.localPosition = new Vector3(0.09375f, 0.40625f, 0f);
    }

    void Draw()
    {
        if (crawl == null) return;
        sr.sprite = curlT > 0f ? curl[rot] : crawl[rot * FRAMES + Mathf.Clamp(frame, 0, FRAMES - 1)];
        transform.position = new Vector3(Mathf.Round(pos.x * 32f) / 32f, Mathf.Round(pos.y * 32f) / 32f, 0f);
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var s in Active)
        {
            if (s == null || s.dropping) continue;
            if (Vector2.Distance(world, s.pos) > (s.found ? 0.6f : 0.42f)) continue;
            if (s.found)
            {
                s.found = false;
                int n = Random.Range(s.findShells.x, s.findShells.y + 1);
                Rewards.Shells(n, s.pos + Vector2.up * 0.6f);
                AudioManager.Instance?.PlayCoins();
                TaskToast.Show("YOUR STARFISH FOUND SOME SHELLS!", "shell", n);
                return true;
            }
            if (s.curlT > 0f) continue;
            s.curlT = 1.8f;                                  // curls its arms up
            AudioManager.Instance?.PlayBubble();
            return true;
        }
        return false;
    }
}
