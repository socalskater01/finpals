Shader "FishTank/SunkenSunset"
{
    // SUNKEN SUNSET (ultra-rare aura): the tank at golden hour. Warm orange/pink water at the top
    // falling to dusky purple below, a low sun glowing through the surface, god rays fanning down
    // from it and slowly turning, and golden dust drifting down and twinkling. AuraPost warms the
    // white balance, split-tones (purple shadows, gold highlights) and adds a golden glow.
    // _ColA sun / ray colour, _ColB dust colour, _ColC warm surface glow.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend", Range(0,1)) = 1
        _Deep ("Deep Water", Color) = (0.10, 0.04, 0.14, 1)
        _Top ("Surface Water", Color) = (0.55, 0.22, 0.14, 1)
        _Tint ("Water Tint", Range(0,1)) = 0.55
        _ColA ("Sun / Rays", Color) = (1, 0.80, 0.45, 1)
        _ColB ("Dust", Color) = (1, 0.82, 0.45, 1)
        _ColC ("Surface Glow", Color) = (1, 0.45, 0.30, 1)
        _Amount ("Light", Range(0,2)) = 1
        _Speed ("Speed", Range(0,3)) = 1
        _Density ("Dust", Range(0,0.2)) = 0.012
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
                float4 _MainTex_ST; float4 _Pixels; float _Blend; float4 _Deep; float4 _Top; float _Tint;
                float4 _ColA; float4 _ColB; float4 _ColC; float _Amount; float _Speed; float _Density;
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
                float t = _Time.y * _Speed;
                float v = p.y / size.y;                                   // 0 bottom .. 1 top
                float a = _Tint * _Blend;
                // three-colour sunset water: purple deep -> rose -> warm orange at the surface
                float3 mid = lerp(_Deep.rgb, _Top.rgb, 0.55) + float3(0.08, 0.0, 0.05);
                float k = Steps(v, 5, p);
                float3 water = k < 0.5 ? lerp(_Deep.rgb, mid, k * 2.0) : lerp(mid, _Top.rgb, k * 2.0 - 1.0);
                float3 rgb = water * a;
                float3 light = 0;

                // the sun, low and just under the surface
                float2 sun = float2(size.x * 0.70, size.y + 6.0);
                float2 d = p - sun;
                float r = length(d);
                light += _ColA.rgb * (r < 13.0 ? 1.0 : 0.0) * 0.9;
                light += _ColC.rgb * Steps(saturate(1.0 - r / 110.0) * 0.40, 4, p);

                // god rays fanning down from the sun, slowly turning and breathing
                float ang = atan2(d.y, d.x);
                float rays = sin(ang * 16.0 + sin(t * 0.15) * 1.2) * 0.6 + sin(ang * 7.0 - t * 0.1) * 0.4;
                float rayMask = saturate((rays - 0.55) * 3.0) * saturate(1.0 - r / (size.y * 1.15));
                light += _ColA.rgb * Steps(rayMask * 0.22, 3, p);

                // warm shimmer just under the surface
                float shimmer = v > 0.965 ? saturate(sin(p.x * 0.13 + sin(p.x * 0.05 + t) * 2.0 + t * 1.5) * 0.5 + 0.5) : 0.0;
                light += _ColC.rgb * Steps(shimmer * 0.25, 2, p);

                // golden dust sinking slowly and twinkling
                float2 q = floor(p + float2(sin(t * 0.2 + p.y * 0.03) * 3.0, t * 3.0));
                float h = Hash(q);
                float dust = h > 1.0 - _Density ? saturate(sin(t * (1.0 + frac(h * 77.0) * 2.0) + h * 40.0) * 1.3) : 0.0;
                light += _ColB.rgb * dust * 0.9;

                rgb += light * _Amount * _Blend;
                return half4(rgb, a) * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
