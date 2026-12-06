using UnityEngine;

// Small shared bits of feedback for the fish-care and living-tank features: a glint, a puff of
// confetti / leaf bits, and a picture that pops up, floats a little and fades (hearts, bubbles).
public static class CareFX
{
    static Sprite[] glint;
    static Sprite dot;

    public static void Glint(Vector2 at, string layer, int order)
    {
        if (glint == null || glint[0] == null)
        {
            glint = new Sprite[6];
            for (int i = 0; i < 6; i++) glint[i] = Resources.Load<Sprite>("AlgaeFX/sparkle_" + i);
        }
        if (glint[0] == null) return;
        var go = new GameObject("Glint");
        go.transform.position = new Vector3(EconomyHub.Snap(at.x), EconomyHub.Snap(at.y), 0f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerName = layer; r.sortingOrder = order;
        var s = go.AddComponent<Sparkle>(); s.frames = glint; s.fps = 12f;
    }

    // n one-pixel bits in these colours that pop out and drift down
    public static void Bits(Vector2 at, int n, Color[] colours, string layer, int order, float spread = 0.5f)
    {
        if (dot == null) dot = Resources.Load<Sprite>("Care/confetti");
        for (int i = 0; i < n; i++)
        {
            var bit = FallingBit.Spawn(dot, at + Random.insideUnitCircle * 0.15f, order);
            if (bit == null) return;
            var r = bit.GetComponent<SpriteRenderer>();
            r.sortingLayerName = layer;
            r.color = colours[Random.Range(0, colours.Length)];
            bit.life = Random.Range(1.2f, 2f);
            bit.popMin = new Vector2(-spread, 0.2f); bit.popMax = new Vector2(spread, 0.9f);
        }
    }

    // a picture that pops in, rises a little and fades
    public static void Pop(Sprite s, Vector2 at, string layer, int order, float life = 1.4f)
    {
        if (s == null) return;
        var go = new GameObject("Pop");
        go.transform.position = at;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = s; r.sortingLayerName = layer; r.sortingOrder = order;
        go.AddComponent<CarePop>().life = life;
    }
}

public class CarePop : MonoBehaviour
{
    public float life = 1.4f;
    float age; Vector3 start; SpriteRenderer sr;
    void Start() { start = transform.position; sr = GetComponent<SpriteRenderer>(); }
    void Update()
    {
        age += Time.deltaTime;
        float rise = Mathf.Min(age / 0.2f, 1f) * 0.12f + age * 0.25f;
        transform.position = new Vector3(EconomyHub.Snap(start.x), EconomyHub.Snap(start.y + rise), 0f);
        float left = life - age;
        if (left <= 0f) { Destroy(gameObject); return; }
        if (left < 0.4f) { var c = sr.color; c.a = left / 0.4f; sr.color = c; }
    }
}
