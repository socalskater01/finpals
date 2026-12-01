Shader "FishTank/Glowtide"
{
    // GLOWTIDE aura, the water: deep night-blue water full of bioluminescent plankton — tiny
    // specks that drift slowly upward and twinkle on and off — with faint glowing swirls.
    // (The glowing trails behind the fish are particles, from GlowtideFX.)
    // Worked out per game pixel with ordered dithering. Premultiplied: tint + added light.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend (fade in/out)", Range(0,1)) = 1
        _Deep ("Deep Water", Color) = (0.01, 0.03, 0.10, 1)
        _Top ("Surface Water", Color) = (0.02, 0.10, 0.20, 1)
        _Tint ("Darkness", Range(0,1)) = 0.66
        _Glow ("Plankton Colour", Color) = (0.35, 1, 0.85, 1)
        _Plankton ("Plankton", Range(0,1)) = 0.8
        _Density ("Plankton Density", Range(0,0.05)) = 0.006
        _Swirl ("Glowing Currents", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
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
                float4 _MainTex_ST; float4 _Pixels; float _Blend;
                float4 _Deep; float4 _Top; float _Tint; float4 _Glow; float _Plankton; float _Density; float _Swirl;
            CBUFFER_END
            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer(float2 p) { int2 i = int2(fmod(p, 4.0)); return (BAYER[i.y * 4 + i.x] + 0.5) / 16.0; }
            float Steps(float v, float n, float2 p) { return saturate(floor(v * n + Bayer(p)) / n); }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            Varyings vert(Attributes IN) { Varyings o; o.positionHCS = TransformObjectToHClip(IN.positionOS); o.uv = IN.uv; o.color = IN.color; return o; }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = max(_Pixels.xy, 1.0);
                float2 p = floor(IN.uv * size);
                float t = _Time.y;
                float v = p.y / size.y;
                float a = _Tint * _Blend;
                float3 rgb = lerp(_Deep.rgb, _Top.rgb, Steps(v, 4, p)) * a;
                // plankton: specks on a grid that drifts up and sways, each twinkling on its own beat
                float2 q = floor(p + float2(sin(t * 0.15 + p.y * 0.02) * 3.0, -t * 5.0));
                float h = Hash(q);
                float speck = h > 1.0 - _Density ? saturate(sin(t * (1.0 + frac(h * 91.0) * 2.5) + h * 60.0) * 1.4) : 0.0;
                rgb += _Glow.rgb * speck * _Plankton * _Blend;
                // thin wavy threads of glowing current drifting through
                float s = 1.0 - abs(sin(p.x * 0.021 + sin(p.y * 0.033 + t * 0.2) * 2.2 + t * 0.12));
                float thread = saturate((s - 0.965) * 30.0) * (0.5 + 0.5 * sin(p.y * 0.025 - t * 0.35));
                rgb += _Glow.rgb * Steps(thread, 2, p) * _Swirl * 0.8 * _Blend;
                return half4(rgb, a) * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
