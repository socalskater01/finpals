Shader "FishTank/PrismTide"
{
    // PRISM TIDE (ultra-rare aura): sunlight split through a prism. A rainbow caustic net ripples
    // across the water, slanted rainbow beams sweep slowly down from the surface, and little prism
    // glints flash white. The hues drift over time. AuraPost adds glow, extra saturation, a slow
    // hue swing and a touch of colour fringing.
    // _ColA glint colour, _Amount light strength, _Density beam width.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend", Range(0,1)) = 1
        _Deep ("Deep Water", Color) = (0.03, 0.12, 0.18, 1)
        _Top ("Surface Water", Color) = (0.10, 0.30, 0.34, 1)
        _Tint ("Water Tint", Range(0,1)) = 0.45
        _ColA ("Glints", Color) = (1, 1, 1, 1)
        _ColB ("unused", Color) = (1, 1, 1, 1)
        _ColC ("unused", Color) = (1, 1, 1, 1)
        _Amount ("Light", Range(0,2)) = 1
        _Speed ("Speed", Range(0,3)) = 1
        _Density ("Beam Width", Range(0,0.2)) = 0.12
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
            float3 Hue(float h) { return saturate(0.5 + 0.5 * cos(6.28318 * (h + float3(0.0, 0.33, 0.67)))); }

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

                // rainbow caustic net (two hard bands, pixel-art light)
                float2 q = p / 26.0;
                float ax = q.x + 0.45 * sin(q.y * 1.7 + t * 0.7);
                float ay = q.y + 0.45 * cos(q.x * 1.5 - t * 0.55);
                float n = abs(sin(ax * 3.1 + t * 0.5) + sin(ay * 2.7 - t * 0.6) + sin((ax - ay) * 2.2 + t * 0.4));
                float c = saturate(1.0 - n / 0.9);
                float net = c > 0.78 ? 1.0 : (c > 0.62 ? 0.35 : 0.0);           // thin lines only
                light += Hue(p.x * 0.003 + p.y * 0.004 + t * 0.04) * net * lerp(0.06, 0.17, v);

                // slanted rainbow beams sliding down from the surface
                float s = (p.x + p.y * 0.55 + t * 9.0) / 70.0;
                float beam = frac(s);
                float inBeam = beam < _Density ? 1.0 : 0.0;
                float fade = saturate(v * 1.3 - 0.15);
                light += Hue(floor(s) * 0.17 + beam * 0.8 + t * 0.03) * inBeam * Steps(fade * 0.32, 3, p);

                // prism glints: a few white flashes that pop and fade
                float2 g = floor(p / 3.0);
                float h = Hash(g + floor(t * 0.7));
                float glint = h > 0.9975 ? saturate(sin(frac(t * 0.7) * 3.14159)) : 0.0;
                light += _ColA.rgb * glint * 1.4;

                rgb += light * _Amount * _Blend;
                return half4(rgb, a) * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
