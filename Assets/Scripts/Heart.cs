using UnityEngine;

// A little heart that fades in, floats up, pops slightly, then fades out.
public class Heart : MonoBehaviour
{
    public float life = 1.7f;
    public float rise = 0.5f;
    public float pop = 0.25f;

    float t;
    SpriteRenderer sr;
    float baseScale;

    // Pops a heart at `pos` (sprite from Resources/heart unless given). Tweak life/rise on
    // the returned component before its first frame.
    public static Heart Spawn(Vector2 pos, float scale = 1f, Sprite sprite = null,
                              string sortingLayer = "Default", int sortingOrder = 20)
    {
        if (sprite == null) sprite = Resources.Load<Sprite>("heart");
        if (sprite == null) return null;
        var go = new GameObject("Heart");
        go.transform.position = pos;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite; r.sortingLayerName = sortingLayer; r.sortingOrder = sortingOrder;
        return go.AddComponent<Heart>();
    }

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale.x;
        if (sr != null) { var c = sr.color; c.a = 0f; sr.color = c; }
    }

    void Update()
    {
        t += Time.deltaTime;
        float u = t / life;
        if (u >= 1f) { Destroy(gameObject); return; }

        transform.position += Vector3.up * rise * Time.deltaTime;
        float s = baseScale * (1f + pop * Mathf.Sin(Mathf.Clamp01(u * 2f) * Mathf.PI * 0.5f));
        transform.localScale = new Vector3(s, s, 1f);

        float a = u < 0.25f ? (u / 0.25f) : 1f - Mathf.Clamp01((u - 0.55f) / 0.45f);
        if (sr != null) { var c = sr.color; c.a = a; sr.color = c; }
    }
}
