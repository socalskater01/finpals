using UnityEngine;

// A one-shot glint on freshly cleaned glass: plays its frames once, then removes itself.
public class Sparkle : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 16f;

    SpriteRenderer sr;
    float t;

    void Start() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        t += Time.deltaTime;
        int i = (int)(t * fps);
        if (frames == null || i >= frames.Length) { Destroy(gameObject); return; }
        if (sr != null) sr.sprite = frames[i];
    }
}
