// FISH GLOW OUTLINE (FishCosmeticFX): drawn on a quad a few pixels bigger than one of the fish's
// sprites, just BEHIND it. Lights the empty pixels that touch the fish's silhouette: a crisp
// 1-pixel outline in _Color, and (width 2) a soft dithered halo one pixel further out in _Color2.
// Pixel-exact: samples on the sprite's own texel grid; anything outside the sprite's rect in the
// texture counts as empty, so atlas neighbours never bleed in.
Shader "FishTank/FishGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _Rect ("Sprite UV rect (xMin, yMin, xMax, yMax)", Vector) = (0, 0, 1, 1)
        [PerRendererData] _Texel ("Texel size (1/w, 1/h)", Vector) = (0.01, 0.01, 0, 0)
        [PerRendererData] _Color ("Outline", Color) = (1, 1, 1, 1)
        [PerRendererData] _Color2 ("Halo", Color) = (1, 1, 1, 0.5)
        [PerRendererData] _Width ("Width (1 or 2)", Float) = 1
        [PerRendererData] _Twinkle ("Share of outline pixels twinkling", Float) = 0
        [PerRendererData] _Flow ("Colours flow along the fish", Float) = 0
        [PerRendererData] _Seed ("Per-fish seed", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Rect; float4 _Texel; float4 _Color; float4 _Color2; float _Width, _Twinkle, _Flow, _Seed;

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            // AURORA: the outline colour flows A -> B -> A along the fish over time
            float3 Tint(float3 c, float2 cell, float3 other)
            {
                if (_Flow < 0.5) return c;
                float t = 0.5 + 0.5 * sin(cell.x * 0.35 - cell.y * 0.15 - _Time.y * 2.2 + _Seed);
                t = floor(t * 4.0 + 0.5) / 4.0;                           // a few bands: stays pixel-clean
                return lerp(_Color.rgb, _Color2.rgb, t);
            }

            // STARLIGHT: a few outline pixels flash white, a different few every moment
            float Sparkle(float2 cell)
            {
                if (_Twinkle <= 0) return 0;
                float tick = floor(_Time.y * 5.0 + Hash(cell) * 7.0);
                return Hash(cell + tick * 0.37 + _Seed) < _Twinkle ? 1 : 0;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            float A(float2 uv)
            {
                if (uv.x < _Rect.x || uv.y < _Rect.y || uv.x > _Rect.z || uv.y > _Rect.w) return 0;
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 t = _Texel.xy;
                float2 cell = floor(i.uv / t);
                float2 uv = (cell + 0.5) * t;                       // the centre of this texel
                if (A(uv) > 0.5) return 0;                           // the fish itself draws here
                float n1 = max(max(A(uv + float2(t.x, 0)), A(uv - float2(t.x, 0))),
                               max(A(uv + float2(0, t.y)), A(uv - float2(0, t.y))));
                if (n1 > 0.5)
                {
                    float3 c = Tint(_Color.rgb, cell, _Color2.rgb);
                    float a = _Color.a;
                    if (Sparkle(cell) > 0.5) { c = float3(1, 1, 1); a = max(a, 0.95); }
                    return half4(c * a, a);
                }
                if (_Width > 1.5)
                {
                    float n2 = max(max(A(uv + float2(2 * t.x, 0)), A(uv - float2(2 * t.x, 0))),
                                   max(A(uv + float2(0, 2 * t.y)), A(uv - float2(0, 2 * t.y))));
                    n2 = max(n2, max(max(A(uv + t), A(uv - t)), max(A(uv + float2(t.x, -t.y)), A(uv + float2(-t.x, t.y)))));
                    bool on = fmod(abs(cell.x + cell.y), 2.0) < 1.0;  // checkerboard: soft, pixel-clean
                    if (n2 > 0.5 && on) { float3 c2 = Tint(_Color2.rgb, cell + 3, _Color.rgb); return half4(c2 * _Color2.a, _Color2.a); }
                    if (n2 > 0.5 && _Twinkle > 0 && Sparkle(cell + 11) > 0.5) return half4(1, 1, 1, 1) * _Color.a * 0.8;
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
