using UnityEngine;

// Sends the rare golden fish (GoldenVisitor) through now and then, at random.
// Tank: every few minutes. Title screen: more often. Only one at a time.
public class GoldenVisitorSpawner : MonoBehaviour
{
    public GoldenVisitor visitorPrefab;
    [Tooltip("Random wait between visits (minutes).")]
    public float minMinutes = 3f, maxMinutes = 8f;
    [Tooltip("Wait before the very first visit (minutes).")]
    public float firstVisitMinutes = 1.5f;

    float t;

    void Start() { t = firstVisitMinutes * 60f * Random.Range(0.6f, 1.2f); }

    void Update()
    {
        if (GoldenVisitor.Active.Count > 0) return;
        t -= Time.deltaTime;
        if (t <= 0f && !TankEvents.CanStart) t = TankEvents.Retry;           // one special thing at a time
        else if (t <= 0f)
        {
            t = Random.Range(minMinutes, maxMinutes) * 60f;
            TankEvents.Started();
            SendNow();
        }
    }

    [ContextMenu("Test: send the golden fish now")]
    public void SendNow() { if (GoldenVisitor.Active.Count == 0) GoldenVisitor.Send(visitorPrefab); }
}
