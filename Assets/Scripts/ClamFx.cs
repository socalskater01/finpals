using UnityEngine;

// Giant Clam: sits open with a softly glowing pearl — until a fish swims too close, then it
// SNAPS shut (with a puff of bubbles), waits, and slowly yawns open again once the coast is
// clear. Body is the Decoration's rotatable layer 0 (3 frames: closed / half / open).
[RequireComponent(typeof(Decoration))]
public class ClamFx : MonoBehaviour
{
    public SpriteRenderer pearlGlow;           // additive glow over the pearl
    public Transform mouth;                    // bubbles come out here

    [Header("Snapping shut")]
    public float triggerRadius = 1.3f;         // a fish this close (world units) makes it snap
    public float stayClosed = 3.5f;            // seconds shut before it may reopen
    public float snapFrame = 0.05f;            // quick shut
    public float openFrame = 0.45f;            // slow yawn open
    public int bubblesOnSnap = 4;

    [Header("Pearl glow")]
    [Range(0f, 1f)] public float glowMin = 0.45f;
    [Range(0f, 1f)] public float glowMax = 0.95f;
    public float glowSpeed = 1.6f;

    Decoration deco;
    int frame = 2, target = 2;
    float frameT, closedT, seed;

    void Awake() { deco = GetComponent<Decoration>(); seed = Random.Range(0f, 10f); }
    void Start() { deco.SetLayerFrame(0, frame); }             // starts open

    void Update()
    {
        float dt = Time.deltaTime;
        bool fishNear = FishNear();
        if (frame == 2 && fishNear && target == 2)
        {
            target = 0; frameT = 0f;
            Vector2 m = mouth != null ? (Vector2)mouth.position : (Vector2)transform.position;
            for (int i = 0; i < bubblesOnSnap; i++)
                deco.SpawnBubble(m + new Vector2(Random.Range(-0.4f, 0.4f), 0f), Random.Range(0.5f, 0.9f), Random.Range(1f, 1.4f));
        }
        if (frame == 0 && target == 0)
        {
            closedT += dt;
            if (closedT >= stayClosed && !fishNear) { target = 2; closedT = 0f; }
        }

        frameT -= dt;
        if (frame != target && frameT <= 0f)
        {
            frame += target > frame ? 1 : -1;
            frameT = target == 2 ? openFrame : snapFrame;      // snaps shut fast, yawns open slowly
            deco.SetLayerFrame(0, frame);
        }

        if (pearlGlow != null)
        {
            float p = 0.5f + 0.5f * Mathf.Sin((Time.time + seed) * glowSpeed);
            float open = frame == 2 ? 1f : (frame == 1 ? 0.25f : 0f);
            var c = pearlGlow.color; c.a = Mathf.MoveTowards(c.a, Mathf.Lerp(glowMin, glowMax, p) * open, dt * 3f); pearlGlow.color = c;
        }
    }

    bool FishNear()
    {
        Vector2 c = mouth != null ? (Vector2)mouth.position : (Vector2)transform.position;
        foreach (var f in FishController.All)
            if (f != null && Vector2.Distance(f.transform.position, c) < triggerRadius) return true;
        return false;
    }
}
