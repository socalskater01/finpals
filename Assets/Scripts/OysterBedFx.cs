using UnityEngine;

// OYSTER BED (shop decoration): the open oyster slowly grows a pearl, in real time (it keeps
// growing while the app is closed). Small pearl at half way, a big shining one when it's ripe;
// tap it then to harvest (sometimes it's a double). Tapping it before then moves it as usual.
// Body = the Decoration's rotatable layer 0 (3 frames: empty / small pearl / ripe pearl).
// Key: pf_oyster_ready (UTC seconds when the current pearl is ripe).
[RequireComponent(typeof(Decoration))]
public class OysterBedFx : MonoBehaviour
{
    public static readonly System.Collections.Generic.List<OysterBedFx> All = new System.Collections.Generic.List<OysterBedFx>();

    public SpriteRenderer pearlGlow;
    public float growHours = 4f;
    [Range(0f, 1f)] public float doubleChance = 0.12f;
    public float glowSpeed = 2f;

    const string K_READY = "pf_oyster_ready";
    Decoration deco;
    int frame = -1;
    float t;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void Awake() { deco = GetComponent<Decoration>(); }
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    bool Live => DecorationManager.Instance != null && DecorationManager.Instance.Owned(deco) && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Tank";

    long ReadyAt
    {
        get
        {
            if (!PlayerPrefs.HasKey(K_READY)) { EconomyHub.SetLong(K_READY, EconomyHub.NowUtc + (long)(growHours * 3600)); PlayerPrefs.Save(); }
            return EconomyHub.GetLong(K_READY, EconomyHub.NowUtc);
        }
    }

    // 0..1 toward the next ripe pearl
    public float Growth => Mathf.Clamp01(1f - (ReadyAt - EconomyHub.NowUtc) / (growHours * 3600f));
    public bool Ripe => Growth >= 1f;

    void Update()
    {
        t += Time.deltaTime;
        float g = Live ? Growth : 1f;                    // the shop / title preview shows it ripe
        int f = g >= 1f ? 2 : g >= 0.5f ? 1 : 0;
        if (f != frame) { frame = f; deco.SetLayerFrame(0, f); }
        if (pearlGlow != null)
        {
            var c = pearlGlow.color;
            c.a = frame == 2 ? 0.55f + 0.4f * Mathf.Sin(t * glowSpeed) : 0f;
            pearlGlow.color = c;
        }
    }

    public static bool TryTap(Vector2 world)
    {
        foreach (var o in All)
        {
            if (o == null || !o.Live || !o.Ripe || o.deco.Carried || !o.deco.Contains(world)) continue;
            int n = Random.value < o.doubleChance ? 2 : 1;
            EconomyHub.SetLong(K_READY, EconomyHub.NowUtc + (long)(o.growHours * 3600));
            PlayerPrefs.Save();
            Vector2 at = (o.pearlGlow != null ? (Vector2)o.pearlGlow.transform.position : (Vector2)o.transform.position) + Vector2.up * 0.4f;
            Rewards.Pearls(n, at);
            AudioManager.Instance?.PlaySparkle();
            if (n > 1) TaskToast.Show("A DOUBLE PEARL!", "pearl", n);
            o.deco.SpawnBubble(at + Vector2.down * 0.3f, 0.7f, 1.1f);
            return true;
        }
        return false;
    }
}
