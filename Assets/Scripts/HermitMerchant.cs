using UnityEngine;

// SHELDON, the travelling hermit crab merchant. Every so often (MerchantVisits) he crawls in
// along the sand from one side of the tank, stops somewhere near the middle and opens shop: a
// little speech bubble with a shell in it bobs over his head and he waves now and then so you
// notice him. Tap him to open his store (MerchantUI). After a few minutes he packs up and crawls
// off the other side — but never while you're browsing. Art from hermit_crab_art.py
// (Resources/Merchant: walk / idle / wave, 4 frames each, facing right, pivot at the feet).
public class HermitMerchant : MonoBehaviour
{
    public static HermitMerchant Active { get; private set; }
    public const string NAME = "SHELDON";

    public float speed = 0.55f;                 // world units / second: an unhurried crab crawl
    public float floorY = -4.08f;               // his feet, on the sand at the front of the tank
    public float stepLength = 0.12f;            // world units per walk frame

    enum S { Arriving, Open, Leaving }
    S s;
    Sprite[] walk, idle, wave;
    Sprite bubbleSprite;
    SpriteRenderer sr, bubble;
    float x, targetX, exitX, travelled, idleT, waveT, nextWave, stayLeft;
    int idleStep = -1, idleFrame;
    bool facingRight;

    public MerchantStock Stock { get; private set; }
    public float StayLeft => stayLeft;
    public bool IsReady => s == S.Open;
    public bool IsLeaving => s == S.Leaving;
    public Vector2 HeadPosition => new Vector2(x, floorY + 1.1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    // He crawls in from a random side and stays open for `staySeconds`.
    public static HermitMerchant Arrive(float staySeconds, MerchantStock stock, Material material, string sortingLayer, int sortingOrder)
    {
        var cam = Camera.main;
        if (cam == null || Active != null) return null;
        var go = new GameObject("Sheldon (merchant)");
        var m = go.AddComponent<HermitMerchant>();
        m.sr = go.AddComponent<SpriteRenderer>();
        if (material != null) m.sr.sharedMaterial = material;
        m.sr.sortingLayerName = sortingLayer; m.sr.sortingOrder = sortingOrder;
        var b = new GameObject("Open bubble");
        b.transform.SetParent(go.transform, false);
        m.bubble = b.AddComponent<SpriteRenderer>();
        m.bubble.sortingLayerName = sortingLayer; m.bubble.sortingOrder = sortingOrder + 1;
        m.bubble.enabled = false;

        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        bool fromLeft = Random.value < 0.5f;
        m.x = fromLeft ? lo.x - 1.2f : hi.x + 1.2f;
        m.exitX = fromLeft ? hi.x + 1.6f : lo.x - 1.6f;
        m.targetX = Random.Range(lo.x + 3f, hi.x - 3f);
        m.facingRight = fromLeft;
        m.stayLeft = staySeconds;
        m.Stock = stock;
        m.nextWave = Random.Range(3f, 6f);
        if (stock != null && stock.tidal != null)           // a TIDAL pet: the rarest thing he ever carries
            TaskToast.Show(NAME + " BROUGHT SOMETHING TIDAL! (CRITTERS)");
        else if (stock != null && stock.mythic != null)     // a mythic only turns up now and then: tell the player
            TaskToast.Show(NAME + " BROUGHT SOMETHING MYTHIC! (EFFECTS)");
        return m;
    }

    void Awake()
    {
        walk = Load("walk"); idle = Load("idle"); wave = Load("wave");
        bubbleSprite = Resources.Load<Sprite>("Merchant/bubble");
        Active = this;
    }

    void OnDestroy() { if (Active == this) Active = null; }

    static Sprite[] Load(string n)
    {
        var a = new Sprite[4];
        for (int i = 0; i < 4; i++) a[i] = Resources.Load<Sprite>("Merchant/" + n + "_" + i);
        return a;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool browsing = MerchantUI.Instance != null && MerchantUI.Instance.IsOpen;
        Sprite frame;

        if (s == S.Open)
        {
            if (!browsing) stayLeft -= dt;
            if (stayLeft <= 0f && !browsing) Leave();
        }

        if (s == S.Arriving || s == S.Leaving)
        {
            float goal = s == S.Arriving ? targetX : exitX;
            float step = Mathf.Min(speed * dt, Mathf.Abs(goal - x));
            facingRight = goal > x;
            x += Mathf.Sign(goal - x) * step;
            travelled += step;
            frame = walk[(int)(travelled / stepLength) % 4];
            if (s == S.Arriving && Mathf.Abs(goal - x) < 0.001f) Open();
            if (s == S.Leaving && Mathf.Abs(goal - x) < 0.001f) { Destroy(gameObject); return; }
        }
        else
        {
            // open for business: breathe and blink, wave now and then
            if (waveT > 0f) { waveT -= dt; frame = wave[(int)(waveT * 8f) % 4]; }
            else
            {
                // idle art: 0 / 3 = breathing in / out, 1 = an eye stalk twitch, 2 = a blink
                idleT += dt;
                int step = (int)(idleT * 2.5f);
                if (step != idleStep)
                {
                    idleStep = step;
                    float r = Random.value;
                    idleFrame = r < 0.08f ? 2 : r < 0.14f ? 1 : (step % 2 == 0 ? 0 : 3);
                }
                frame = idle[idleFrame];
                nextWave -= dt;
                if (nextWave <= 0f) { Wave(); nextWave = Random.Range(6f, 10f); }
            }
        }

        sr.sprite = frame;
        sr.flipX = !facingRight;
        transform.position = new Vector3(Snap(x), Snap(floorY), 0f);

        // the "open" bubble bobs over his head (hidden while he's walking or you're browsing)
        bubble.enabled = s == S.Open && !browsing && bubbleSprite != null;
        if (bubble.enabled)
        {
            bubble.sprite = bubbleSprite;
            float bob = Mathf.Round(Mathf.Sin(Time.time * 3f) * 1.5f) / 32f;
            bubble.transform.localPosition = new Vector3((facingRight ? 9f : -9f) / 32f, 44f / 32f + bob, 0f);
        }
    }

    static float Snap(float v) => Mathf.Round(v * 32f) / 32f;

    void Open()
    {
        s = S.Open;
        Wave();
        AudioManager.Instance?.PlayBubble();
    }

    public void Wave() { waveT = 1.2f; }

    public void Leave()
    {
        if (s == S.Leaving) return;
        s = S.Leaving;
        Wave();
    }

    // Tapped him? Open the store (once he's arrived; not when he's on his way out).
    public static bool TryTap(Vector2 world)
    {
        var m = Active;
        if (m == null || m.s != S.Open || m.sr.sprite == null) return false;
        var b = m.sr.bounds;
        b.Expand(0.25f);
        if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) return false;
        m.Wave();
        AudioManager.Instance?.PlayButton();
        MerchantUI.Show(m);
        return true;
    }
}
