#ifndef FISH_WATER_LIGHT_INCLUDED
#define FISH_WATER_LIGHT_INCLUDED

#include "Assets/Art/Water/WaterShafts.hlsl"

// Sunlight from above, shared by every fish shader (HueShiftSprite, ScaleShimmer, GoldShimmer).
// All values are globals set by DepthFX ("6. Sunlight on fish"); unset globals are 0, so with
// no DepthFX in the scene the fish draw exactly as before.
//   caustics : the wavy net of light that ripples through water, fixed in the water (world
//              space) so fish swim through it; strongest near the surface
//   height   : brighter and warmer near the surface, dimmer and bluer near the floor
//   rim      : the top edge of the fill (pixel right under the outline) catches the light
//   shafts   : a fish swimming through one of the sun shafts (WaterShafts.hlsl) lights up
// Worked out per game pixel so it stays crisp on the 480x270 pixel-perfect camera.

float4 _SunCaustics;    // x strength, y cell size (px), z speed, w how much caustics fade toward the floor
float4 _SunHeight;      // x brighten at the surface, y dim at the floor, z deep tint amount, w rim light
float4 _SunColor;       // colour of the light (caustics, rim, surface warmth)
float4 _SunDeepColor;   // colour fish take on near the floor
// _FogRange (x bottomY, y topY) comes from DepthFX too, declared by each shader.

float FishCaustic(float2 px, float t)
{
    float2 q = px / max(_SunCaustics.y, 1.0);
    float ax = q.x + 0.45 * sin(q.y * 1.7 + t * 0.9);
    float ay = q.y + 0.45 * cos(q.x * 1.5 - t * 0.7);
    float v = abs(sin(ax * 3.1 + t * 0.6) + sin(ay * 2.7 - t * 0.8) + sin((ax - ay) * 2.2 + t * 0.5));
    float c = saturate(1.0 - v / 0.9);
    return c > 0.65 ? 1.0 : (c > 0.35 ? 0.45 : 0.0);     // two hard bands: pixel-art light, no blur
}

// rgb   : the fish colour so far (before haze)
// src   : the raw texture sample (used to keep the outline / pupil dark)
// above : the raw texture sample one art pixel up (rim light detection)
// world : world position of this fragment
float3 FishWaterLight(float3 rgb, float4 src, float4 above, float3 world, float2 fogRange)
{
    float lum = dot(src.rgb, float3(0.3, 0.55, 0.15));
    float fill = saturate(lum * 4.0 - 0.5);                      // 0 on outline / pupil, 1 on colour
    float h = saturate((world.y - fogRange.x) / max(fogRange.y - fogRange.x, 0.001));   // 0 floor .. 1 surface

    // 2. light by height: warm and bright up top, dim and deep-tinted down low
    float lift = lerp(1.0 - _SunHeight.y, 1.0 + _SunHeight.x, h);
    rgb *= lift;
    // deep tint: multiply by the deep colour's HUE only (normalised), mostly near the floor —
    // multiplying by the raw (linear, dark) colour turned warm fish pink mid-tank
    float3 deepHue = _SunDeepColor.rgb / max(max(_SunDeepColor.r, _SunDeepColor.g), max(_SunDeepColor.b, 0.001));
    rgb = lerp(rgb, rgb * deepHue, _SunHeight.z * (1.0 - h) * (1.0 - h) * fill);

    // 1. caustics drifting through the water
    float2 px = floor(world.xy * 32.0);
    float c = FishCaustic(px, _Time.y * _SunCaustics.z);
    float reach = lerp(1.0 - _SunCaustics.w, 1.0, h);
    rgb += _SunColor.rgb * c * _SunCaustics.x * reach * fill;

    // sun shafts: same beams the water draws
    float sh = ShaftLight(px, _Time.y, fogRange.x * 32.0, fogRange.y * 32.0);
    rgb += _ShaftColor.rgb * sh * _Shafts2.w * fill;

    // rim: a fill pixel with the dark outline right above it is on the fish's top edge
    float aboveLum = dot(above.rgb, float3(0.3, 0.55, 0.15));
    float rim = (above.a > 0.5 && aboveLum < 0.2) ? 1.0 : 0.0;
    rgb = lerp(rgb, rgb + _SunColor.rgb * 0.5, rim * _SunHeight.w * fill * lerp(0.4, 1.0, h));
    return rgb;
}

// ---- Fish volume: makes the flat sprite read as a rounded body. Globals set by DepthFX
// ("7. Fish volume"); unset = 0 = off. Call BEFORE FishWaterLight.
//   pop      : a little extra saturation / contrast on the fish only, so they stand out
//   rounding : a pseudo surface normal from how far each pixel is from the silhouette edge
//              (up / down / left / right, up to FISH_VOL_R px) lit from above — back brighter,
//              belly darker, a small highlight on the upper body — in 4 hard steps (pixel art).
//              Thin parts (fins, tails) stay flat.
//   edge     : a water-coloured bounce light on the lower and back (tail-side) edges, which
//              separates the fish from the water. The art faces right, so "back" is texture -x
//              whichever way the fish faces (flipX mirrors the mesh, not the uvs).
float4 _FishVolume;      // x rounding strength, y highlight, z edge light, w (unused)
float4 _FishPop;         // x saturation (1 = none), y contrast (1 = none)
float4 _FishEdgeColor;

#define FISH_VOL_R 8

float3 FishVolume(float3 rgb, float4 src, float2 uv, float4 texel, TEXTURE2D_PARAM(tex, samp))
{
    if (_FishPop.x <= 0.0 && _FishVolume.x <= 0.0 && _FishVolume.z <= 0.0) return rgb;   // globals unset
    // colour vs outline / pupil: the sample is LINEAR, where mid-tones (an orange ~0.2) are dark,
    // so the threshold sits much lower than it looks (outlines / pupils are ~0.01-0.03)
    float lum = dot(src.rgb, float3(0.3, 0.55, 0.15));
    float fill = saturate(lum * 12.0 - 0.3);

    // pop
    float l2 = dot(rgb, float3(0.3, 0.55, 0.15));
    float3 popped = lerp(l2.xxx, rgb, max(_FishPop.x, 0.0));
    popped = max(0.0, (popped - 0.2) * max(_FishPop.y, 0.0) + 0.2);
    rgb = lerp(rgb, popped, fill);

    // distance to the outside in each direction (0 = this pixel touches the outside)
    float dU = FISH_VOL_R, dD = FISH_VOL_R, dL = FISH_VOL_R, dR = FISH_VOL_R;
    [unroll] for (int i = FISH_VOL_R; i >= 1; i--)
    {
        if (SAMPLE_TEXTURE2D_LOD(tex, samp, uv + float2(0, i * texel.y), 0).a < 0.5) dU = i - 1;
        if (SAMPLE_TEXTURE2D_LOD(tex, samp, uv - float2(0, i * texel.y), 0).a < 0.5) dD = i - 1;
        if (SAMPLE_TEXTURE2D_LOD(tex, samp, uv - float2(i * texel.x, 0), 0).a < 0.5) dL = i - 1;
        if (SAMPLE_TEXTURE2D_LOD(tex, samp, uv + float2(i * texel.x, 0), 0).a < 0.5) dR = i - 1;
    }

    // rounding
    float ny = (dD - dU) / max(dD + dU, 1.0);
    float nx = (dL - dR) / max(dL + dR, 1.0);
    float3 n = normalize(float3(nx * 0.7, ny * 0.9, 1.0));
    float thick = saturate((min(dU + dD, dL + dR) - 2.0) / 4.0);   // fins / tails stay flat
    float3 Ld = normalize(float3(0.0, 0.75, 0.65));
    float shade = dot(n, Ld) - 0.65;                                  // ~0 mid-body, + back, - belly
    shade = floor(shade * 4.0 + 0.5) / 4.0;                           // 4 hard steps
    rgb *= 1.0 + shade * _FishVolume.x * thick * fill;
    float3 H = normalize(Ld + float3(0.3, 0.0, 1.0));                 // highlight leans toward the head
    float spec = step(0.93, dot(n, H));
    rgb += spec * _FishVolume.y * 0.35 * thick * fill;

    // bounce light on the lower and back edges (fill pixel with only the outline between it and the water)
    float edge = max(dD == 1.0 ? 1.0 : 0.0, dL == 1.0 ? 0.7 : 0.0);
    rgb = lerp(rgb, rgb + _FishEdgeColor.rgb * 0.6, edge * _FishVolume.z * fill);
    return rgb;
}

#endif
