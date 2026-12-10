using System.Collections.Generic;
using UnityEngine;

// GARDEN EELS from OLIVE: a little colony of three (cream spotted, orange banded, pink spotted)
// living in a sand mound on a clear patch of sand. They stand up out of their burrows swaying in
// the current, blink, and snap at food drifting past. When a fish swims close they whip down into
// the sand and peek back out a moment later; tap them and the whole colony ducks.
// Art: Resources/Care/eel_<a|b|c>_<0..5> (+ _blink_), eel_mound_back / eel_mound_front (slot_eels_art.py).
// The eels are cropped at the burrow mouth (a sprite cut from the bottom of each frame) - no masks.
public class GardenEels : MonoBehaviour, ICritter
{
    public static readonly List<GardenEels> Active = new List<GardenEels>();

    [System.Serializable]
    public class Eel
    {
        public SpriteRenderer sr;
        public string variant = "a";
        [Tooltip("Art pixels from the burrow mouth to the top of the head when it's all the way up.")]
        public int height = 42;
        [System.NonSerialized] public Sprite[] frames, blinks;
        [System.NonSerialized] public float up, target = 1f, downT, phase, blinkT, nextBlink, lunge;
        [System.NonSerialized] public int shownCut = -1, shownFrame = -1;
        [System.NonSerialized] public bool blinking;
    }

    public Eel[] eels;
    public SpriteRenderer moundBack, moundFront;
    public float floorY = -4.2f;
    public float halfWidth = 0.85f;
    [Tooltip("How close (world units) a fish can come before they duck.")]
    public float shyDistance = 0.6f;

    const float GRID = 32f;                         // art pixels per world unit
    static readonly Dictionary<long, Sprite> cuts = new Dictionary<long, Sprite>();
    float popT = -1f;                               // just bought: they pop up one by one

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active.Clear(); cuts.Clear(); }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    void Awake()
    {
        foreach (var e in eels)
        {
            e.frames = new Sprite[6]; e.blinks = new Sprite[6];
            for (int i = 0; i < 6; i++)
            {
                e.frames[i] = Resources.Load<Sprite>("Care/eel_" + e.variant + "_" + i);
                e.blinks[i] = Resources.Load<Sprite>("Care/eel_" + e.variant + "_blink_" + i);
            }
            e.phase = Random.Range(0f, 6f);
            e.nextBlink = Random.Range(2f, 6f);
            e.up = 1f;
        }
    }

    public void Place(bool dropIn, int index)
    {
        string key = "pf_eels_x_" + index;
        float x = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : ClearSand.Pick(floorY, halfWidth + 0.15f, 1.7f, 0.85f, transform);
        PlayerPrefs.SetFloat(key, x);
        transform.position = new Vector3(Px.Snap(x), Px.Snap(floorY), 0f);
        if (dropIn)
        {
            foreach (var e in eels) { e.up = 0f; e.target = 0f; }
            popT = 0f;
            for (int i = 0; i < 6; i++) Puff(new Vector2(x + Random.Range(-halfWidth, halfWidth), floorY + 0.1f));
        }
        foreach (var e in eels) Draw(e);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (popT >= 0f)
        {
            popT += dt;
            for (int i = 0; i < eels.Length; i++)
                if (popT > 0.8f + i * 0.5f && eels[i].target == 0f && eels[i].downT <= 0f) { eels[i].target = 1f; AudioManager.Instance?.PlayBubble(); }
            if (popT > 3f) popT = -1f;
        }

        for (int i = 0; i < eels.Length; i++)
        {
            var e = eels[i];
            if (e.sr == null || e.frames[0] == null) continue;
            Vector2 mouth = e.sr.transform.position;
            float headY = mouth.y + e.height / GRID * Mathf.Max(e.up, 0.4f);

            // a fish swimming close: whip down into the sand, peek back out in a moment
            if (e.target > 0f && popT < 0f)
                foreach (var f in FishController.All)
                {
                    if (f == null) continue;
                    Vector2 p = f.transform.position;
                    if (Mathf.Abs(p.x - mouth.x) < shyDistance && p.y < headY + 0.3f && p.y > mouth.y - 0.2f) { Duck(e, Random.Range(1.2f, 2.6f)); break; }
                }

            if (e.downT > 0f)
            {
                e.downT -= dt;
                if (e.downT <= 0f) e.target = 0.45f;                            // peek...
            }
            else if (e.target > 0f && e.target < 1f && e.up >= e.target - 0.02f)
            {
                e.lunge += dt;                                                    // ...look around, then all the way up
                if (e.lunge > 0.9f) { e.target = 1f; e.lunge = 0f; }
            }

            // snap at food drifting past the head
            if (e.up > 0.9f)
                foreach (var pel in FoodPellet.All)
                {
                    if (pel == null || pel.Landed) continue;
                    Vector2 p = pel.transform.position;
                    if (Mathf.Abs(p.x - mouth.x) < 0.3f && Mathf.Abs(p.y - headY) < 0.25f)
                    {
                        pel.Tidy();
                        AudioManager.Instance?.PlayEat();
                        e.blinkT = 0.25f; e.blinking = true;                         // a happy squint
                        break;
                    }
                }

            float speed = e.target < e.up ? 7f : (e.target < 1f ? 1.6f : 0.8f);   // down fast, up slowly
            e.up = Mathf.MoveTowards(e.up, e.target, speed * dt);

            e.phase += dt * (5f + Mathf.Sin(Time.time * 0.4f + i) * 1.2f) / 6f * 1.1f;
            if (e.blinking) { e.blinkT -= dt; if (e.blinkT <= 0f) e.blinking = false; }
            else { e.nextBlink -= dt; if (e.nextBlink <= 0f) { e.blinking = true; e.blinkT = 0.14f; e.nextBlink = Random.Range(2.5f, 6f); } }
            Draw(e);
        }
    }

    void Duck(Eel e, float time)
    {
        if (e.target > 0f && e.up > 0.3f) AudioManager.Instance?.PlayBubble();
        e.target = 0f; e.downT = time; e.lunge = 0f;
    }

    // the frame, cut off at the burrow mouth so only the part above the sand shows
    void Draw(Eel e)
    {
        if (e.sr == null || e.frames == null || e.frames[0] == null) return;
        int f = ((int)(e.phase * 6f) % 6 + 6) % 6;
        var src = (e.blinking ? e.blinks[f] : e.frames[f]) ?? e.frames[f];
        int hidden = Mathf.RoundToInt((1f - e.up) * e.height);
        int key = f * 2 + (e.blinking ? 1 : 0);
        if (hidden == e.shownCut && key == e.shownFrame) return;
        e.shownCut = hidden; e.shownFrame = key;
        e.sr.enabled = hidden < e.height;
        if (!e.sr.enabled) return;
        e.sr.sprite = Cut(src, hidden);
    }

    static Sprite Cut(Sprite src, int hiddenArtPx)
    {
        if (hiddenArtPx <= 0) return src;
        long k = ((long)src.GetInstanceID() << 8) ^ hiddenArtPx;
        if (cuts.TryGetValue(k, out var s) && s != null) return s;
        var r = src.rect;
        float per = src.pixelsPerUnit / GRID;                                // file px per art px (4)
        float cut = Mathf.Min(r.height - per, hiddenArtPx * per);
        var rect = new Rect(r.x, r.y + cut, r.width, r.height - cut);
        s = Sprite.Create(src.texture, rect, new Vector2(0.5f, 0f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        s.name = src.name + "_cut" + hiddenArtPx;
        cuts[k] = s;
        return s;
    }

    void Puff(Vector2 at)
    {
        var sp = Resources.Load<Sprite>("bubble");
        if (sp == null) return;
        var go = new GameObject("Bubble");
        go.transform.position = at;
        go.transform.localScale = Vector3.one * Random.Range(0.5f, 0.9f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp; sr.sortingLayerName = EconomyHub.Layer; sr.sortingOrder = 30;
        go.AddComponent<Bubble>().rise = 0.9f;
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var g in Active)
        {
            if (g == null) continue;
            Vector2 p = g.transform.position;
            if (Mathf.Abs(world.x - p.x) > g.halfWidth || world.y < p.y - 0.15f || world.y > p.y + 1.6f) continue;
            // the whole colony ducks, then they come back up one at a time
            for (int i = 0; i < g.eels.Length; i++) g.Duck(g.eels[i], 1.4f + i * 0.45f + Random.Range(0f, 0.3f));
            AudioManager.Instance?.PlayBubble();
            return true;
        }
        return false;
    }
}
