using UnityEngine;

// Diver's Helmet: a lazy stream of bubbles from the valve on top, with the odd big burble —
// and every now and then a pair of glowing eyes appears in the dark porthole, blinks, and
// fades away again. (Something lives in there.)
public class HelmetFx : MonoBehaviour
{
    public SpriteRenderer eyes;                // overlay layer: the eyes (hidden most of the time)
    public SpriteRenderer eyeGlow;             // faint additive glow around them
    public Transform valve;                    // bubble spout

    [Header("Bubbles")]
    public float bubbleEveryMin = 0.35f, bubbleEveryMax = 0.9f;
    public float burbleEveryMin = 6f, burbleEveryMax = 11f;
    public int burbleBubbles = 6;

    [Header("Eyes")]
    public float eyesEveryMin = 10f, eyesEveryMax = 22f;
    public float eyesStay = 3.5f;

    Decoration deco;
    float bubbleT, burbleT, eyeT, eyeA, eyeTarget, blinkT, stayT;

    void Awake()
    {
        deco = GetComponent<Decoration>();
        burbleT = Random.Range(burbleEveryMin, burbleEveryMax);
        eyeT = Random.Range(4f, eyesEveryMax);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector2 v = valve != null ? (Vector2)valve.position : (Vector2)transform.position;
        bubbleT -= dt;
        if (bubbleT <= 0f) { bubbleT = Random.Range(bubbleEveryMin, bubbleEveryMax); Bubble(v, Random.Range(0.45f, 0.75f)); }
        burbleT -= dt;
        if (burbleT <= 0f)
        {
            burbleT = Random.Range(burbleEveryMin, burbleEveryMax);
            for (int i = 0; i < burbleBubbles; i++) Bubble(v + new Vector2(Random.Range(-0.08f, 0.08f), i * 0.06f), Random.Range(0.6f, 1.1f));
        }

        // eyes: appear, blink once or twice, fade away
        eyeT -= dt;
        if (eyeT <= 0f && eyeTarget == 0f) { eyeTarget = 1f; stayT = eyesStay; blinkT = Random.Range(0.8f, 1.6f); }
        if (eyeTarget > 0f)
        {
            stayT -= dt;
            blinkT -= dt;
            if (stayT <= 0f) { eyeTarget = 0f; eyeT = Random.Range(eyesEveryMin, eyesEveryMax); }
        }
        eyeA = Mathf.MoveTowards(eyeA, eyeTarget, dt / (eyeTarget > 0f ? 0.6f : 0.9f));
        bool blinking = eyeTarget > 0f && blinkT < 0f && blinkT > -0.12f;
        if (blinkT < -0.12f) blinkT = Random.Range(0.9f, 1.8f);
        float shown = blinking ? 0f : eyeA;
        if (eyes != null) { var c = eyes.color; c.a = shown; eyes.color = c; }
        if (eyeGlow != null) { var c = eyeGlow.color; c.a = shown * 0.7f; eyeGlow.color = c; }
    }

    void Bubble(Vector2 at, float scale)
    {
        if (deco != null) deco.SpawnBubble(at, scale, Random.Range(0.7f, 1.1f));
    }
}
