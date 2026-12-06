using UnityEngine;

// Mixes the EFFECTS shop's lighting moods and backdrops into the tank's own look: DepthFX (sun
// colour on the fish, water haze, back-glass scenery) and LightShafts (beam colour / strength).
// It remembers the tank's own values the first time something needs them and puts them back
// exactly when the last mood / backdrop is gone. Created on demand (hidden, play mode only).
[DefaultExecutionOrder(-20)]
public class TankLookMixer : MonoBehaviour
{
    static TankLookMixer instance;

    DepthFX depth;
    LightShafts shafts;
    bool captured;
    Color baseSun, baseDeep, baseTop, baseBottom, baseShaft;
    float baseShaftStrength, baseSceneryOpacity;
    Texture2D baseScenery;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public static void Ensure()
    {
        if (instance != null || !Application.isPlaying) return;
        var go = new GameObject("TankLookMixer") { hideFlags = HideFlags.HideAndDontSave };
        instance = go.AddComponent<TankLookMixer>();
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Capture()
    {
        depth = DepthFX.Instance;
        shafts = depth != null ? depth.GetComponent<LightShafts>() : null;
        if (shafts == null) shafts = FindAnyObjectByType<LightShafts>();
        captured = depth != null;
        if (!captured) return;
        baseSun = depth.sunColor; baseDeep = depth.deepColor; baseTop = depth.hazeTop; baseBottom = depth.hazeBottom;
        baseScenery = depth.farScenery; baseSceneryOpacity = depth.farSceneryOpacity;
        if (shafts != null) { baseShaft = shafts.color; baseShaftStrength = shafts.strength; }
    }

    void Restore()
    {
        if (!captured || depth == null) return;
        depth.sunColor = baseSun; depth.deepColor = baseDeep; depth.hazeTop = baseTop; depth.hazeBottom = baseBottom;
        depth.farScenery = baseScenery; depth.farSceneryOpacity = baseSceneryOpacity;
        if (shafts != null) { shafts.color = baseShaft; shafts.strength = baseShaftStrength; }
    }

    void Update()
    {
        if (DepthFX.Instance != depth || !captured) { if (DepthFX.Instance != depth) captured = false; Capture(); }
        if (!captured) return;

        if (LightingMood.All.Count == 0 && Backdrop.All.Count == 0)
        {
            Restore();
            Destroy(gameObject);                                 // nothing left to mix
            return;
        }

        // ---- lighting: each mood leans the tank's own look toward its own, by how far it's faded in
        Color sun = baseSun, deep = baseDeep, top = baseTop, bottom = baseBottom, shaft = baseShaft;
        float k = 1f;
        foreach (var m in LightingMood.All)
        {
            if (m == null) continue;
            var l = m.Current; float t = m.Blend;
            sun = Color.Lerp(sun, l.sun, t); deep = Color.Lerp(deep, l.deep, t);
            top = Color.Lerp(top, l.hazeTop, t); bottom = Color.Lerp(bottom, l.hazeBottom, t);
            shaft = Color.Lerp(shaft, l.shaft, t); k = Mathf.Lerp(k, l.shaftK, t);
        }
        depth.sunColor = sun; depth.deepColor = deep; depth.hazeTop = top; depth.hazeBottom = bottom;
        if (shafts != null) { shafts.color = shaft; shafts.strength = baseShaftStrength * k; }

        // ---- backdrop: the old scenery fades out, then the new one fades in
        Backdrop best = null;
        foreach (var b in Backdrop.All) if (b != null && (best == null || b.Blend > best.Blend)) best = b;
        float s = best != null ? best.Blend : 0f;
        var tex = best != null ? best.CurrentTexture : null;
        if (tex != null && s >= 0.5f)
        {
            depth.farScenery = tex;
            depth.farSceneryOpacity = best.opacity * (2f * s - 1f);
        }
        else
        {
            depth.farScenery = baseScenery;
            depth.farSceneryOpacity = baseSceneryOpacity * Mathf.Clamp01(1f - 2f * s);
        }
    }
}
