using UnityEngine;

// A single rising bubble: floats up, wobbles, grows a touch, and fades out.
public class Bubble : MonoBehaviour
{
    public float rise = 0.9f;
    public float life = 1.6f;
    public float wobbleAmp = 0.10f;
    public float wobbleFreq = 3f;
    public float grow = 0.4f;

    float t, baseX, startScale, seed;
    SpriteRenderer sr;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        baseX = transform.position.x;
        startScale = transform.localScale.x;
        seed = Random.value * 10f;
    }

    void Update()
    {
        t += Time.deltaTime;
        float u = t / life;
        if (u >= 1f) { Destroy(gameObject); return; }

        var p = transform.position;
        p.y += rise * Time.deltaTime;
        p.x = baseX + Mathf.Sin((t + seed) * wobbleFreq) * wobbleAmp;
        transform.position = p;

        float s = startScale * (1f + grow * u);
        transform.localScale = new Vector3(s, s, 1f);

        if (sr != null) { var c = sr.color; c.a = 1f - Mathf.Clamp01((u - 0.4f) / 0.6f); sr.color = c; }
    }
}
