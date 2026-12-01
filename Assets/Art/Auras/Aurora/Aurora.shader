Shader "FishTank/Aurora"
{
    // AURORA aura: the northern lights seen from under the water. Two rippling curtains of light
    // hang down from near the surface — a bright green edge along the top, fading to violet as
    // they fall — slowly waving and shimmering with fine vertical streaks. The water behind turns
    // a deep dusky teal. Worked out per game pixel with ordered dithering (crisp pixel art).
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend (fade in/out)", Range(0,1)) = 1
        _Deep ("Deep Water", Color) = (0.02, 0.05, 0.10, 1)
        _Top ("Surface Water", Color) = (0.03, 0.12, 0.16, 1)
        _Tint ("Water Tint", Range(0,1)) = 0.5
        _Edge ("Curtain Edge Colour", Color) = (0.3, 1, 0.6, 1)
        _Fall ("Curtain Tail Colour", Color) = (0.62, 0.32, 1, 1)
        _Glow ("Brightness", Range(0,2)) = 0.7
        _Speed ("Wave Speed", Range(0,3)) = 1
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
                float4 _Deep; float4 _Top; float _Tint; float4 _Edge; float4 _Fall; float _Glow; float _Speed;
            CBUFFER_END
            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer(float2 p) { int2 i = int2(fmod(p, 4.0)); return (BAYER[i.y * 4 + i.x] + 0.5) / 16.0; }
            float Steps(float v, float n, float2 p) { return saturate(floor(v * n + Bayer(p)) / n); }

            // one curtain: returns (intensity, 0..1 how far down its tail this pixel is)
            float2 Curtain(float2 p, float2 size, float t, float height, float phase, float lenBase)
            {
                float top = size.y * height + sin(p.x * 0.018 + t * 0.25 + phase) * 14.0 + sin(p.x * 0.047 - t * 0.4 + phase * 2.0) * 6.0;
                float below = top - p.y;
                float len = lenBase + 25.0 * sin(p.x * 0.011 + t * 0.2 + phase);
                float fall = below < 0.0 ? saturate(1.0 + below / 3.0) : saturate(1.0 - below / len);
                float streak = 0.55 + 0.45 * sin(p.x * 0.21 + sin(p.x * 0.05 + t * 0.6 + phase) * 2.5 + t * 0.8);
                float wave = 0.55 + 0.45 * sin(p.x * 0.013 - t * 0.35 + phase);
                return float2(fall * fall * streak * wave, saturate(below / len));
            }

            Varyings vert(Attributes IN) { Varyings o; o.positionHCS = TransformObjectToHClip(IN.positionOS); o.uv = IN.uv; o.color = IN.color; return o; }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = max(_Pixels.xy, 1.0);
                float2 p = floor(IN.uv * size);
                float t = _Time.y * _Speed;
                float v = p.y / size.y;
                float a = _Tint * _Blend;
                float3 rgb = lerp(_Deep.rgb, _Top.rgb, Steps(v, 4, p)) * a;
                float2 c1 = Curtain(p, size, t, 0.80, 0.0, 80.0);
                float2 c2 = Curtain(p, size, t * 0.8, 0.66, 2.3, 55.0);
                float3 col1 = lerp(_Edge.rgb, _Fall.rgb, c1.y);
                float3 col2 = lerp(_Fall.rgb, _Edge.rgb * 0.6 + _Fall.rgb * 0.4, c2.y);
                float i1 = Steps(c1.x, 4, p), i2 = Steps(c2.x * 0.7, 4, p);
                rgb += (col1 * i1 + col2 * i2) * _Glow * 0.55 * _Blend;
                // the bright top edge of the front curtain
                rgb += _Edge.rgb * step(0.0, c1.y) * step(c1.y, 0.04) * c1.x * 0.6 * _Glow * _Blend;
                return half4(rgb, a) * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
