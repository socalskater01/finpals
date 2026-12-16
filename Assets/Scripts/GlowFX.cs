using UnityEngine;

// Shared glowing particles (2026-12-14): additive, unlit HatchGlow shader (Resources/Hatch), shapes drawn
// in the shader so no textures are needed. Used by the hatch celebration and the gift chest.
public static class GlowFX
{
    public const int DOT = 0, SPARKLE = 1, RING = 2;
    public static readonly Color GOLD = new Color(1f, 0.78f, 0.25f), CREAM = new Color(1f, 0.96f, 0.75f), AQUA = new Color(0.55f, 1f, 0.95f);

    static readonly Material[] mats = new Material[3];
    public static Material Mat(int shape)
    {
        if (mats[shape] == null)
        {
            var sh = Resources.Load<Shader>("Hatch/HatchGlow");
            if (sh == null) return null;
            mats[shape] = new Material(sh) { name = "HatchGlow " + shape, hideFlags = HideFlags.HideAndDontSave };
            mats[shape].SetFloat("_Shape", shape);
        }
        return mats[shape];
    }

    public static AnimationCurve Swell => AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.15f);
    public static AnimationCurve Twinkle => new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
    public static AnimationCurve Grow => new AnimationCurve(new Keyframe(0f, 0.08f, 0f, 3f), new Keyframe(1f, 1f, 0.3f, 0f));

    // A world-space particle system. vel: random drift (x = +-, y = half..full). Emit by rate or by hand (Emit).
    public static ParticleSystem Make(string n, Transform parent, Vector2 pos, int shape, string layer, int order,
                                      float life0, float life1, float size0, float size1, Color a, Color b,
                                      float rate, float radius, Vector2 vel, float drag, float gravity, AnimationCurve sizeCurve)
    {
        var go = new GameObject(n); go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, -0.1f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.useUnscaledTime = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
        main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
        main.startSpeed = 0f; main.maxParticles = 300;
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.gravityModifier = gravity;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, shape == SPARKLE ? 0.6f : 6.28f);
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.enabled = radius > 0f; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = Mathf.Max(radius, 0.01f);
        sh.rotation = Vector3.zero; sh.radiusThickness = 1f;
        if (vel != Vector2.zero)
        {
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-vel.x, vel.x); v.y = new ParticleSystem.MinMaxCurve(vel.y * 0.5f, vel.y);
            v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }
        if (drag > 0f) { var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.drag = drag; lim.multiplyDragByParticleSize = false; lim.multiplyDragByParticleVelocity = true; }
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        if (sizeCurve != null) { var so = ps.sizeOverLifetime; so.enabled = true; so.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve); }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Mat(shape);
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortingLayerName = layer; r.sortingOrder = order;
        ps.Play();
        return ps;
    }

    // Emit n particles round p (within radius), flying outwards at speed s0..s1 (optionally biased by a push)
    public static void Emit(ParticleSystem ps, int n, Vector2 p, float radius, float s0, float s1, Vector2 push = default)
    {
        if (ps == null) return;
        for (int i = 0; i < n; i++)
        {
            var dir = Random.insideUnitCircle.normalized;
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(p.x, p.y, -0.1f) + (Vector3)(dir * Random.Range(0f, radius)),
                velocity = dir * Random.Range(s0, s1) + push,
                applyShapeToPosition = false
            };
            ps.Emit(ep, 1);
        }
    }

    // Stop emitting; what's already flying finishes on its own, then the systems remove themselves
    public static void Release(GameObject owner)
    {
        if (owner == null) return;
        foreach (var ps in owner.GetComponentsInChildren<ParticleSystem>())
        {
            if (ps.GetComponent<ParticleSystemRenderer>()?.sharedMaterial == null || !ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.name.StartsWith("HatchGlow")) continue;
            ps.transform.SetParent(null, true);
            var m = ps.main; m.stopAction = ParticleSystemStopAction.Destroy;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
