#ifndef WATER_SHAFTS_INCLUDED
#define WATER_SHAFTS_INCLUDED

// Sun shafts slanting down from the surface. Shared by FishTank/LightShafts (draws the beams in
// the water) and FishWaterLight.hlsl (fish swimming through a beam light up), so both agree on
// exactly where the light is. Three layers of beams drift at different speeds and directions,
// so beams slowly slide, split apart and merge; each one breathes brighter and dimmer on its
// own slow beat. Globals set by LightShafts.cs; unset = 0 = no shafts.

float4 _Shafts;       // x strength, y spacing (px), z lean (px sideways per px down), w drift speed
float4 _Shafts2;      // x how far down they reach (0..1 of the view), y beam width (0..0.5), z sparkle, w fish light
float4 _ShaftColor;

float ShaftHash(float n) { return frac(sin(n * 127.1) * 43758.5453); }

// 0..1 light at a world pixel position (world * 32). bottomPx / topPx: the view's bottom / top in world px.
float ShaftLight(float2 wp, float t, float bottomPx, float topPx)
{
    if (_Shafts.x <= 0.0) return 0.0;
    float depthPx = topPx - wp.y;                         // pixels below the top of the view
    float u = wp.x + depthPx * _Shafts.z;                 // slanted coordinate: beams lean sideways
    float total = 0.0;
    [unroll] for (int k = 0; k < 3; k++)
    {
        float sp = _Shafts.y * (0.8 + 0.35 * k);
        float dir = k == 1 ? -0.7 : 1.0;                  // the middle layer drifts the other way
        float drift = t * _Shafts.w * dir * (2.0 + k) + sin(t * 0.11 + k * 2.1) * sp * 0.35;
        float v = (u + drift + k * 37.0) / sp;
        float r = ShaftHash(floor(v) + k * 17.0);         // each beam: its own width / brightness / beat
        float width = _Shafts2.y * (0.5 + r);
        float d = abs(frac(v) - 0.5);
        float beam = saturate(1.0 - d / max(width, 0.01));
        float pulse = 0.8 + 0.2 * sin(t * (0.12 + r * 0.12) + r * 6.2832);   // slow, gentle breathing
        total += beam * beam * pulse * (0.5 + 0.5 * r);
    }
    float h = saturate(depthPx / max((topPx - bottomPx) * _Shafts2.x, 1.0));
    float fade = (1.0 - h) * saturate((depthPx - 6.0) / 10.0);   // start just under the surface, fade with depth
    return saturate(total * 0.6) * fade * _Shafts.x;
}

#endif
