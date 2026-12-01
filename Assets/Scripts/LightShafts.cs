using UnityEngine;

// Living sun shafts (FishTank/LightShafts on a screen quad in the Background layer, over the
// back glass and behind the fish): slanted beams that slowly slide, split, merge and breathe,
// with specks glittering inside them. The same beams light up fish that swim through them
// (WaterShafts.hlsl, read by every fish shader). They fade right down when the tank light is
// off, and soften under an aura that recolours the water. Lives on the Depth object.
public class LightShafts : MonoBehaviour
{
    public Shader shaftShader;
    public bool shafts = true;
    public Color color = new Color32(255, 244, 210, 255);
    [Range(0f, 2f)] public float strength = 0.5f;
    [Range(20f, 160f)] public float spacing = 160f;         // px between beams
    [Range(-1f, 1f)] public float lean = -0.35f;             // sideways px per px down
    [Range(0f, 4f)] public float driftSpeed = 0.6f;
    [Range(0.2f, 1f)] public float reach = 0.85f;            // how far down the view they reach
    [Range(0.05f, 0.5f)] public float beamWidth = 0.3f;
    [Range(0f, 3f)] public float sparkle = 0f;
    [Range(0f, 1f)] public float fishLight = 0.1f;          // how much a fish in a beam lights up
    [Range(0f, 1f)] public float atNight = 0.12f;            // strength left with the tank light off
    [Range(0f, 1f)] public float underAura = 0.4f;           // ...and under a water-recolouring aura
    public int sortingOrder = 6;                             // Background: over mid specks (5), under Reef Glow tint (8)

    static readonly int S1 = Shader.PropertyToID("_Shafts"), S2 = Shader.PropertyToID("_Shafts2"), COL = Shader.PropertyToID("_ShaftColor");
    SpriteRenderer quad;
    float level = 1f;

    void OnDisable()
    {
        Shader.SetGlobalVector(S1, Vector4.zero);
        if (quad != null) quad.enabled = false;
    }

    void LateUpdate()
    {
        var env = TankEnvironment.Instance;
        float want = (env != null && !env.LightOn ? atNight : 1f) * (WaterLook.Active != null ? underAura : 1f);
        level = Mathf.MoveTowards(level, want, Time.deltaTime * 0.5f);   // ease over a couple of seconds
        float s = shafts ? strength * level : 0f;

        Shader.SetGlobalVector(S1, new Vector4(s, spacing, lean, driftSpeed));
        Shader.SetGlobalVector(S2, new Vector4(reach, beamWidth, sparkle, fishLight));
        Shader.SetGlobalColor(COL, color);

        if (shaftShader == null || Camera.main == null) return;
        if (quad == null)
        {
            var go = new GameObject("Light Shafts") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            quad = go.AddComponent<SpriteRenderer>();
            quad.sprite = WaterLens.WhitePixel();
            quad.sharedMaterial = new Material(shaftShader) { hideFlags = HideFlags.DontSave };
            quad.sortingLayerName = "Background"; quad.sortingOrder = sortingOrder;
        }
        WaterLook.FitToCamera(quad.transform, quad);
        quad.enabled = s > 0.001f;
    }
}
