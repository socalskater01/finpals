using UnityEngine;

// A small bit that pops off and sinks with a slight wobble, then fades: algae scrubbed off
// the glass, crumbs from a bite of food.
public class FallingBit : MonoBehaviour
{
    public float life = 1.4f;
    public Vector2 popMin = new Vector2(-0.4f, 0.1f), popMax = new Vector2(0.4f, 0.5f);

    SpriteRenderer sr;
    Vector2 vel;
    float age, wobble, wobbleSpeed;

    public static FallingBit Spawn(Sprite sprite, Vector2 pos, int sortingOrder)
    {
        if (sprite == null) return null;
        var go = new GameObject("Bit");
        go.transform.position = pos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = sortingOrder;
        return go.AddComponent<FallingBit>();
    }

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        life *= Random.Range(0.8f, 1.3f);
        vel = new Vector2(Random.Range(popMin.x, popMax.x), Random.Range(popMin.y, popMax.y));   // small pop
        wobble = Random.Range(0f, 6.28f);
        wobbleSpeed = Random.Range(5f, 9f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= life) { Destroy(gameObject); return; }

        vel.y = Mathf.Max(vel.y - 1.6f * dt, -0.7f);         // sink, but water slows it
        vel.x *= 1f - 2.5f * dt;
        wobble += wobbleSpeed * dt;
        transform.position += (Vector3)(vel + new Vector2(Mathf.Sin(wobble) * 0.15f, 0f)) * dt;

        if (sr != null) { var c = sr.color; c.a = 1f - Mathf.Clamp01((age / life - 0.6f) / 0.4f); sr.color = c; }   // solid, then fade
    }
}
