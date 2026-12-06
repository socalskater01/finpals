using UnityEngine;

// OLIVE the octopus gardener in the tank: she crawls in along the sand, stops, and opens shop with
// a bubble bobbing over her hat and a wave now and then. Tap her for her shop (OliveShopUI). After
// a few minutes she waves goodbye and crawls off - never while you're browsing.
// Art: Resources/Olive/walk_0..3, idle_0..1, wave_0..1 (44x44, facing right, pivot at the feet).
public class OliveMerchant : MonoBehaviour
{
    public static OliveMerchant Active { get; private set; }
    public const string NAME = "OLIVE";

    public float speed = 0.45f;
    public float floorY = -4.1f;
    public float stepLength = 0.1f;

    enum S { Arriving, Open, Leaving }
    S s;
    Sprite[] walk, idle, wave;
    Sprite bubbleSprite;
    SpriteRenderer sr, bubble;
    float x, targetX, exitX, travelled, idleT, waveT, nextWave, stayLeft;
    bool facingRight;

    public OliveStock Stock { get; private set; }
    public float StayLeft => stayLeft;
    public bool IsReady => s == S.Open;
    public bool IsLeaving => s == S.Leaving;
    public Vector2 HeadPosition => new Vector2(x, floorY + 1.3f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = null; }

    public static OliveMerchant Arrive(float staySeconds, OliveStock stock, Material material, string layer, int order)
    {
        var cam = Camera.main;
        if (cam == null || Active != null) return null;
        var go = new GameObject("Olive (gardener)");
        var m = go.AddComponent<OliveMerchant>();
        m.sr = go.AddComponent<SpriteRenderer>();
        if (material != null) m.sr.sharedMaterial = material;
        m.sr.sortingLayerName = layer; m.sr.sortingOrder = order;
        var b = new GameObject("Open bubble");
        b.transform.SetParent(go.transform, false);
        m.bubble = b.AddComponent<SpriteRenderer>();
        m.bubble.sortingLayerName = layer; m.bubble.sortingOrder = order + 1;
        m.bubble.enabled = false;

        Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
        bool fromLeft = Random.value < 0.5f;
        m.x = fromLeft ? lo.x - 1.4f : hi.x + 1.4f;
        m.exitX = fromLeft ? hi.x + 1.8f : lo.x - 1.8f;
        m.targetX = Random.Range(lo.x + 3f, hi.x - 3f);
        m.facingRight = fromLeft;
        m.stayLeft = staySeconds;
        m.Stock = stock;
        m.nextWave = Random.Range(3f, 6f);
        TaskToast.Show(NAME + " THE GARDENER IS VISITING!");
        return m;
    }

    void Awake()
    {
        walk = Load("walk", 4); idle = Load("idle", 2); wave = Load("wave", 2);
        bubbleSprite = Resources.Load<Sprite>("Care/olive_bubble");
        Active = this;
    }
    void OnDestroy() { if (Active == this) Active = null; }

    static Sprite[] Load(string n, int count)
    {
        var a = new Sprite[count];
        for (int i = 0; i < count; i++) a[i] = Resources.Load<Sprite>("Olive/" + n + "_" + i);
        return a;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool browsing = OliveShopUI.IsOpenNow;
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
            if (s == S.Arriving && Mathf.Abs(goal - x) < 0.001f) { s = S.Open; Wave(); AudioManager.Instance?.PlayBubble(); }
            if (s == S.Leaving && Mathf.Abs(goal - x) < 0.001f) { Destroy(gameObject); return; }
        }
        else if (waveT > 0f) { waveT -= dt; frame = wave[(int)(waveT * 5f) % 2]; }
        else
        {
            idleT += dt;
            frame = idle[(int)(idleT * 1.6f) % 2];                  // breathing, tentacles curling
            nextWave -= dt;
            if (nextWave <= 0f) { Wave(); nextWave = Random.Range(6f, 10f); }
        }
        sr.sprite = frame;
        sr.flipX = !facingRight;
        transform.position = new Vector3(EconomyHub.Snap(x), EconomyHub.Snap(floorY), 0f);

        bubble.enabled = s == S.Open && !browsing && bubbleSprite != null;
        if (bubble.enabled)
        {
            bubble.sprite = bubbleSprite;
            float bob = Mathf.Round(Mathf.Sin(Time.time * 2.6f) * 1.5f) / 32f;
            bubble.transform.localPosition = new Vector3((facingRight ? -14f : 14f) / 32f, 50f / 32f + bob, 0f);
        }
    }

    public void Wave() { waveT = 1.2f; }
    public void Leave() { if (s == S.Leaving) return; s = S.Leaving; Wave(); }

    public static bool TryTap(Vector2 world)
    {
        var m = Active;
        if (m == null || m.s != S.Open || m.sr.sprite == null) return false;
        var b = m.sr.bounds;
        b.Expand(0.25f);
        if (!b.Contains(new Vector3(world.x, world.y, b.center.z))) return false;
        m.Wave();
        AudioManager.Instance?.PlayButton();
        OliveShopUI.Show(m);
        return true;
    }
}
