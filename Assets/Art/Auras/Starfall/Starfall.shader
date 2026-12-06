Shader "FishTank/Starfall"
{
    // STARFALL (ultra-rare aura): the tank becomes a slice of night sky. Deep indigo water with
    // drifting nebula clouds (magenta and blue, dithered), twinkling stars, and shooting stars that
    // streak across every few seconds with a fading tail. AuraPost adds a lavender glow, a cool
    // grade, a deep vignette and a hint of colour fringing.
    // _ColA nebula 1, _ColB nebula 2, _ColC stars / shooting stars, _Density star amount.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend", Range(0,1)) = 1
        _Deep ("Deep Water", Color) = (0.02, 0.01, 0.07, 1)
        _Top ("Surface Water", Color) = (0.09, 0.05, 0.20, 1)
        _Tint ("Darkness", Range(0,1)) = 0.75
        _ColA ("Nebula 1", Color) = (0.65, 0.20, 0.70, 1)
        _ColB ("Nebula 2", Color) = (0.20, 0.45, 0.95, 1)
        _ColC ("Stars", Color) = (0.95, 0.92, 1, 1)
        _Amount ("Light", Range(0,2)) = 1
        _Speed ("Speed", Range(0,3)) = 1
        _Density ("Stars", Range(0,0.2)) = 0.01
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
                float v = p.y / size.y;
                float a = _Tint * _Blend;
                float3 rgb = lerp(_Deep.rgb, _Top.rgb, Steps(v, 4, p)) * a;
                float3 light = 0;

                // nebula clouds drifting sideways
                float2 q = p + float2(t * 2.0, 0);
                float n1 = sin(q.x * 0.018 + sin(q.y * 0.025 + t * 0.05) * 1.8) + sin(q.y * 0.021 - q.x * 0.007 + t * 0.03);
                float n2 = sin(q.x * 0.013 - 1.7 + sin(q.y * 0.031) * 2.0) + sin(q.y * 0.017 + q.x * 0.011 - t * 0.04);
                light += _ColA.rgb * Steps(saturate((n1 - 0.6) * 0.6), 3, p) * 0.55;
                light += _ColB.rgb * Steps(saturate((n2 - 0.7) * 0.6), 3, p) * 0.55;

                // stars: twinkling, a few brighter ones with a 1px cross
                float h = Hash(p);
                float tw = 0.5 + 0.5 * sin(t * (1.5 + frac(h * 53.0) * 3.0) + h * 70.0);
                light += _ColC.rgb * (h > 1.0 - _Density ? tw : 0.0);
                float2 big = floor(p / 5.0);
                float hb = Hash(big + 17.0);
                float2 bc = big * 5.0 + 2.0;
                float2 dd = abs(p - bc);
                float cross = (dd.x + dd.y < 1.5 && min(dd.x, dd.y) < 0.5) ? (dd.x + dd.y < 0.5 ? 1.0 : 0.55) : 0.0;
                light += _ColC.rgb * (hb > 0.993 ? cross * (0.6 + 0.4 * tw) : 0.0);

                // shooting stars: one every ~4 s, streaking down-left with a fading tail
                float slot = floor(t / 4.0);
                float life = frac(t / 4.0);
                float2 start = float2(Hash(float2(slot, 1.0)) * 0.6 + 0.35, Hash(float2(slot, 2.0)) * 0.3 + 0.65) * size;
                float2 dir = normalize(float2(-1.0, -0.45));
                float2 head = start + dir * life * size.x * 0.55;
                float2 rel = p - head;
                float along = -dot(rel, dir);                                  // distance behind the head
                float across = abs(rel.x * dir.y - rel.y * dir.x);
                float tail = (along >= 0.0 && along < 26.0 && across < 0.8) ? 1.0 - along / 26.0 : 0.0;
                float show = life < 0.45 ? 1.0 : 0.0;
                light += _ColC.rgb * Steps(tail * show, 4, p) * 1.3;

                rgb += light * _Amount * _Blend;
                return half4(rgb, a) * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
