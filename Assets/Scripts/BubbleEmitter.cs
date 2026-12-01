using UnityEngine;

// Puffs the occasional bubble from the fish's mouth as a gentle "breathing" touch.
// Bubbles come more often when the fish is calm (hovering) and rarely while it darts.
// Mouth position tracks the head (facing side, read from the body SpriteRenderer.flipX).
public class BubbleEmitter : MonoBehaviour
{
    public Sprite bubbleSprite;
    public float calmSpeed = 0.7f;   // below this the fish counts as "resting/hovering"
    public float interval = 2.2f;    // avg seconds between breaths when calm
    public float headForward = 0.72f; // mouth distance from centre toward the head
    public float mouthUp = 0.12f;
    public float bubbleScale = 1f;
    public string sortingLayer = "Default";
    public int sortingOrder = 3;

    SpriteRenderer body;
    Vector3 lastPos;
    float vel, timer;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        if (bubbleSprite == null) bubbleSprite = Resources.Load<Sprite>("bubble");
        lastPos = transform.position;
        timer = interval * Random.Range(0.5f, 1.2f);
    }

    void Update()
    {
        float dt = Time.deltaTime; if (dt <= 0f) return;
        Vector3 pos = transform.position;
        vel = Mathf.Lerp(vel, (pos - lastPos).magnitude / dt, 0.2f);
        lastPos = pos;

        // Breathe more when calm; when cruising fast, hold breath (long timer).
        timer -= dt * (vel < calmSpeed ? 1f : 0.15f);
        if (timer <= 0f) { timer = interval * Random.Range(0.7f, 1.4f); Spawn(); }
    }

    void Spawn()
    {
        if (bubbleSprite == null) return;
        float forward = (body != null && body.flipX) ? -1f : 1f;   // art faces right by default
        var go = new GameObject("Bubble");
        go.transform.position = transform.position +
            new Vector3(forward * headForward + Random.Range(-0.05f, 0.05f), mouthUp, 0f);
        float s = bubbleScale * Random.Range(0.7f, 1.1f);
        go.transform.localScale = new Vector3(s, s, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = bubbleSprite; sr.sortingLayerName = sortingLayer; sr.sortingOrder = sortingOrder;
        go.AddComponent<Bubble>();
    }
}
