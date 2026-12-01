Shader "FishTank/ReefGlow"
{
    // Reef Glow aura: the tank lit like a reef aquarium under actinic blue lights.
    // Drawn on two screen-sized quads (set up and driven by ReefGlowFX):
    //   _Part 0 = WATER (behind the plants & fish): deep blue grade, slanted light rays from the
    //             surface, caustic shimmer and a glowing sand line along the bottom
    //   _Part 1 = GLASS (in front of everything): neon glow along the tank's edges, a bright
    //             rippling water-surface line, slow pulse and a light that chases round the glass
    // Worked out per game pixel with ordered dithering, so it stays crisp pixel art.
    // Premultiplied blending: rgb*alpha tints, rgb with alpha 0 adds light.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Part ("Part (0 water, 1 glass)", Float) = 0
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend (fade in/out)", Range(0,1)) = 1

        _DeepColor ("Deep Water", Color) = (0.03, 0.09, 0.40, 1)
        _TopColor ("Surface Water", Color) = (0.10, 0.36, 0.90, 1)
        _Tint ("Water Tint Strength", Range(0,1)) = 0.55
        _RayColor ("Ray Color", Color) = (0.40, 0.60, 1.0, 1)
        _Rays ("Ray Strength", Range(0,1)) = 0.22
        _RaySpeed ("Ray Speed", Range(0,3)) = 1
        _Shimmer ("Caustic Shimmer", Range(0,1)) = 0.35
        _SandColor ("Sand Glow Color", Color) = (0.55, 0.78, 1.0, 1)
        _Sand ("Sand Glow", Range(0,1)) = 0.45
        _SandHeight ("Sand Glow Height (px)", Float) = 26

        _EdgeColor ("Glass Glow Color", Color) = (0.22, 0.62, 1.0, 1)
        _Edge ("Glass Glow", Range(0,3)) = 1
        _EdgeWidth ("Glass Glow Width (px)", Float) = 16
        _SurfaceColor ("Surface Line Color", Color) = (0.72, 0.92, 1.0, 1)
        _SurfaceDepth ("Surface Line Depth (px)", Float) = 7
        _Pulse ("Pulse Speed", Range(0,3)) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Part; float4 _Pixels; float _Blend;
                float4 _DeepColor; float4 _TopColor; float _Tint;
                float4 _RayColor; float _Rays; float _RaySpeed; float _Shimmer;
                float4 _SandColor; float _Sand; float _SandHeight;
                float4 _EdgeColor; float _Edge; float _EdgeWidth;
                float4 _SurfaceColor; float _SurfaceDepth; float _Pulse;
            CBUFFER_END

            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer(float2 p) { int2 i = int2(fmod(p, 4.0)); return (BAYER[i.y * 4 + i.x] + 0.5) / 16.0; }
            // posterise 0..1 into n steps with ordered dithering between them
            float Steps(float v, float n, float2 p) { return saturate(floor(v * n + Bayer(p)) / n); }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.uv = IN.uv;
                o.color = IN.color;
                return o;
            }

            half4 Water(float2 p, float2 size, float t)
            {
                float v = p.y / size.y;                                   // 0 bottom .. 1 top
                float3 tint = lerp(_DeepColor.rgb, _TopColor.rgb, Steps(v * v, 6, p));
                float a = _Tint * _Blend;
                float3 rgb = tint * a;

                // light rays slanting down from the surface, drifting slowly
                float tr = t * _RaySpeed;
                float s = p.x + p.y * 0.4;
                float r = sin(s * 0.043 + sin(tr * 0.31) * 1.6) * sin(s * 0.019 - tr * 0.23 + 1.7);
                r = saturate(r * 1.6 - 0.45) * pow(saturate(v), 1.4);
                rgb += _RayColor.rgb * Steps(r, 3, p) * _Rays * _Blend;

                // caustic shimmer near the surface
                float c1 = sin(p.x * 0.09 + 2.0 * sin(p.y * 0.07 + t * 0.9) + t * 0.6);
                float c2 = sin(p.y * 0.11 + 2.0 * sin(p.x * 0.05 - t * 0.7) - t * 0.5);
                float c = saturate((c1 * c2 - 0.5) * 3.0) * v;
                rgb += _RayColor.rgb * Steps(c, 2, p) * _Shimmer * 0.5 * _Blend;

                // the sand glows along the bottom
                float g = saturate(1.0 - p.y / max(1.0, _SandHeight));
                g *= g * (0.85 + 0.15 * sin(p.x * 0.05 + t * 0.6));
                rgb += _SandColor.rgb * Steps(g, 4, p) * _Sand * _Blend;
                return half4(rgb, a);
            }

            half4 Glass(float2 p, float2 size, float t)
            {
                float2 q = size - 1.0 - p;
                float w = max(1.0, _EdgeWidth);
                // glow falling off from each edge (top brightest: that's where the lights are)
                float eT = pow(saturate(1.0 - q.y / w), 2.0) * 1.3;
                float eB = pow(saturate(1.0 - p.y / (w * 0.8)), 2.0) * 1.0;
                float eL = pow(saturate(1.0 - p.x / w), 2.0) * 0.9;
                float eR = pow(saturate(1.0 - q.x / w), 2.0) * 0.9;
                float e = max(max(eT, eB), max(eL, eR));
                // the glass itself: a crisp 1px neon line, softer 2nd line inside
                float d = min(min(p.x, q.x), min(p.y, q.y));
                float rim = d < 1.0 ? 1.0 : (d < 2.0 ? 0.45 : 0.0);

                float pulse = 0.88 + 0.12 * sin(t * _Pulse * 2.0);
                float chase = 0.8 + 0.2 * sin((p.x + p.y) * 0.035 - t * 1.6);   // light running round the glass
                float glow = max(Steps(saturate(e), 4, p), rim) * pulse * chase;
                float3 rgb = _EdgeColor.rgb * glow + _SurfaceColor.rgb * rim * 0.5;

                // rippling water surface line just under the top, with glints running along it
                float ys = size.y - 1.0 - _SurfaceDepth
                         + round(sin(p.x * 0.11 + t * 1.7) * 1.2 + sin(p.x * 0.047 - t * 1.1) * 0.8);
                float surf = abs(p.y - ys) < 0.5 ? 0.75 : 0.0;
                float glint = step(0.93, sin(p.x * 0.31 - t * 2.3) * sin(p.x * 0.07 + t * 0.9));
                surf = max(surf, (abs(p.y - ys) < 0.5 ? glint : 0.0));
                rgb += _SurfaceColor.rgb * surf;
                return half4(rgb * _Edge * _Blend, 0.0);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = max(_Pixels.xy, 1.0);
                float2 p = floor(IN.uv * size);
                float t = _Time.y;
                half4 o = _Part < 0.5 ? Water(p, size, t) : Glass(p, size, t);
                return o * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
