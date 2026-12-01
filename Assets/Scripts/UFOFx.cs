using UnityEngine;

// The crashed UFO's life: a soft green glow that slowly pulses (additive sprite) and rim
// lights that blink with the odd flicker, like it's still half-powered. The rising green motes
// are a small ParticleSystem on the prefab. All cheap: two sprite alpha changes per frame.
public class UFOFx : MonoBehaviour
{
    public SpriteRenderer glow;
    public SpriteRenderer lights;

    [Header("Glow")]
    [Range(0f, 1f)] public float glowMin = 0.45f;
    [Range(0f, 1f)] public float glowMax = 0.9f;
    public float glowSpeed = 1.3f;

    [Header("Lights")]
    public float blinkSpeed = 2.2f;
    [Range(0f, 1f)] public float flickerChance = 0.04f;   // per frame: a brief power stutter

    float seed, flicker;

    void Start() { seed = Random.Range(0f, 10f); }

    void Update()
    {
        float t = Time.time + seed;
        if (glow != null)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(t * glowSpeed);
            var c = glow.color; c.a = Mathf.Lerp(glowMin, glowMax, p); glow.color = c;
        }
        if (lights != null)
        {
            if (flicker > 0f) flicker -= Time.deltaTime;
            else if (Random.value < flickerChance) flicker = Random.Range(0.05f, 0.2f);
            bool on = flicker <= 0f && Mathf.Sin(t * blinkSpeed * Mathf.PI) > -0.3f;   // mostly on, blinking
            var c = lights.color; c.a = on ? 1f : 0.15f; lights.color = c;
        }
    }
}
