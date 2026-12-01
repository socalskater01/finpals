using UnityEngine;

// Treasure Chest: every so often the lid creaks open, a burst of bubbles escapes, the gold
// inside glints and throws off sparkles under a warm glow — then it closes again.
// Body + glint layers are the Decoration's rotatable layers 0 and 1 (3 frames each:
// closed / ajar / open), so it animates at every rotation angle.
[RequireComponent(typeof(Decoration))]
public class ChestFx : MonoBehaviour
{
    public SpriteRenderer glints;              // overlay layer: the shiny coin highlights
    public SpriteRenderer glow;                // warm additive glow over the gold
    public ParticleSystem sparkles;            // twinkles popping off the gold (at the gold anchor)
    public Transform lid;                      // where the bubbles escape

    [Header("Timing")]
    public float closedMin = 6f, closedMax = 12f;
    public float openSeconds = 3f;
    public float creakSeconds = 0.14f;         // per frame while the lid moves

    [Header("Effects")]
    public int bubblesOnOpen = 7;
    [Range(0f, 1f)] public float glowOpen = 0.85f;
    public float sparkleEvery = 0.35f;

    enum S { Closed, Opening, Open, Closing }
    S s = S.Closed;
    float t, sparkleT, glintT;
    Decoration deco;

    void Awake() { deco = GetComponent<Decoration>(); t = Random.Range(2f, closedMax); }

    void Update()
    {
        float dt = Time.deltaTime;
        t -= dt;
        switch (s)
        {
            case S.Closed:
                Frame(0);
                if (t <= 0f) { s = S.Opening; t = creakSeconds; Frame(1); }
                break;
            case S.Opening:
                if (t <= 0f)
                {
                    s = S.Open; t = openSeconds; Frame(2);
                    for (int i = 0; i < bubblesOnOpen; i++)
                        deco.SpawnBubble((Vector2)lid.position + new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.15f)),
                                         Random.Range(0.6f, 1.1f), Random.Range(0.8f, 1.3f));
                    if (sparkles != null) sparkles.Emit(5);
                }
                break;
            case S.Open:
                sparkleT -= dt;
                if (sparkleT <= 0f && sparkles != null) { sparkleT = sparkleEvery * Random.Range(0.6f, 1.5f); sparkles.Emit(1); }
                if (t <= 0f) { s = S.Closing; t = creakSeconds; Frame(1); }
                break;
            case S.Closing:
                if (t <= 0f) { s = S.Closed; t = Random.Range(closedMin, closedMax); Frame(0); }
                break;
        }

        // glints twinkle while the gold shows; the glow follows the lid
        bool gold = s == S.Open || s == S.Opening;
        glintT -= dt;
        if (glints != null && glintT <= 0f) { glintT = 0.12f; var c = glints.color; c.a = gold ? Random.Range(0.55f, 1f) : 0.6f; glints.color = c; }
        if (glow != null)
        {
            var c = glow.color;
            c.a = Mathf.MoveTowards(c.a, s == S.Open ? glowOpen : (s == S.Closed ? 0f : glowOpen * 0.4f), dt * 2f);
            glow.color = c;
        }
    }

    void Frame(int f) { deco.SetLayerFrame(0, f); deco.SetLayerFrame(1, f); }
}
