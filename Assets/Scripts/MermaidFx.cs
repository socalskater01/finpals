using UnityEngine;

// MARINA THE MERMAID (the castle slot machine's jackpot prize): sits on her rock, her tail and
// hair swaying, and now and then waves - always when a fish swims up to say hello.
public class MermaidFx : MonoBehaviour
{
    public SpriteRenderer body;
    public Sprite[] frames;                   // 0, 1 = sway, 2 = wave
    float t, waveT, nextWave, fishCheck;

    void Start() { nextWave = Random.Range(5f, 10f); }

    void Update()
    {
        if (body == null || frames == null || frames.Length < 3) return;
        float dt = Time.deltaTime;
        t += dt;
        fishCheck -= dt;
        if (waveT <= 0f && fishCheck <= 0f)
        {
            fishCheck = 0.5f;
            Vector2 me = transform.position;
            foreach (var f in FishController.All)
                if (f != null && ((Vector2)f.transform.position - me).sqrMagnitude < 1.1f) { waveT = 1.4f; nextWave = Random.Range(9f, 16f); break; }
        }
        nextWave -= dt;
        if (nextWave <= 0f && waveT <= 0f) { waveT = 1.4f; nextWave = Random.Range(9f, 16f); }
        if (waveT > 0f) { waveT -= dt; body.sprite = (int)(waveT * 5f) % 2 == 0 ? frames[2] : frames[1]; return; }
        body.sprite = frames[(int)(t / 0.7f) % 2];
    }
}
