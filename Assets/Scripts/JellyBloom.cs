using UnityEngine;

// Every so often during the day (tank light on) a JELLYFISH BLOOM drifts up through the tank:
// a handful of glowing jellyfish in soft colours rising from the sand. Tap them for shells
// (and a tank task some days). Lives on the TankManager.
public class JellyBloom : MonoBehaviour
{
    public Jellyfish jellyPrefab;
    [Tooltip("Random wait between blooms (minutes).")]
    public float minMinutes = 6f, maxMinutes = 14f;
    public float firstBloomMinutes = 2.5f;
    public int minJellies = 4, maxJellies = 7;
    public Color[] colours =
    {
        new Color32(255, 150, 210, 255), new Color32(190, 150, 255, 255),
        new Color32(140, 230, 255, 255), new Color32(255, 190, 150, 255),
    };

    float t;

    void Start() { t = firstBloomMinutes * 60f * Random.Range(0.7f, 1.3f); }

    void Update()
    {
        var env = TankEnvironment.Instance;
        if (env != null && !env.LightOn) return;                   // a daytime event
        t -= Time.deltaTime;
        if (t <= 0f && !TankEvents.CanStart) t = TankEvents.Retry;           // one special thing at a time
        else if (t <= 0f) { t = Random.Range(minMinutes, maxMinutes) * 60f; TankEvents.Started(); Bloom(); }
    }

    [ContextMenu("Test: jellyfish bloom now")]
    public void Bloom()
    {
        if (jellyPrefab == null) return;
        StartCoroutine(Release(Random.Range(minJellies, maxJellies + 1)));
    }

    System.Collections.IEnumerator Release(int n)
    {
        var cam = Camera.main;
        for (int i = 0; i < n; i++)
        {
            Vector2 lo = cam.ViewportToWorldPoint(Vector3.zero), hi = cam.ViewportToWorldPoint(Vector3.one);
            var j = Instantiate(jellyPrefab, new Vector2(Random.Range(lo.x + 1f, hi.x - 1f), lo.y - 0.8f), Quaternion.identity);
            j.Setup(colours[Random.Range(0, colours.Length)]);
            yield return new WaitForSeconds(Random.Range(0.6f, 1.6f));
        }
    }
}
