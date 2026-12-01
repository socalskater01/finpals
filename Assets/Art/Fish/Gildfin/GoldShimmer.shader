Shader "FishTank/GoldShimmer"
{
    // The Gildfin — a rare golden fish. Draws any fish sprite in solid gold: the art's
    // brightness is mapped onto a rich gold ramp (outline stays dark), a band of light sweeps
    // across it, and single scales twinkle white now and then. Worked out per game pixel in
    // world space so it stays crisp. Keeps the depth haze (_Fog + globals, like HueShiftSprite).
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Shine ("Shine Strength", Range(0,1)) = 0.8
        _ShineSpeed ("Shine Speed (px/s)", Float) = 30
        _ShineGap ("Shine Spacing (px)", Float) = 70
        _Twinkle ("Twinkles", Range(0,1)) = 0.5
        _Fog ("Water Haze", Range(0,1)) = 0
        _HueShift ("(unused)", Range(0,1)) = 0
        _Saturation ("(unused)", Range(0,3)) = 1
        _Brightness ("Brightness", Range(0,3)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Art/Fish/FishWaterLight.hlsl"

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _Color;
                float _Shine; float _ShineSpeed; float _ShineGap; float _Twinkle; float _Fog;
                float _HueShift; float _Saturation; float _Brightness;
            CBUFFER_END
            float4 _FogTop, _FogBottom, _FogRange;

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float3 Gold(float l)
            {
                // dark bronze -> gold -> pale gold -> near white
                float3 c0 = float3(0.23, 0.11, 0.02), c1 = float3(0.53, 0.30, 0.04), c2 = float3(0.81, 0.54, 0.09);
                float3 c3 = float3(0.96, 0.74, 0.19), c4 = float3(1.0, 0.87, 0.41), c5 = float3(1.0, 0.96, 0.75);
                float t = saturate(l * 1.08) * 5.0;
                float3 c = lerp(c0, c1, saturate(t));
                c = lerp(c, c2, saturate(t - 1.0)); c = lerp(c, c3, saturate(t - 2.0));
                c = lerp(c, c4, saturate(t - 3.0)); c = lerp(c, c5, saturate(t - 4.0));
                return c;
            }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                o.color = IN.color * _Color;
                o.world = TransformObjectToWorld(IN.positionOS);
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float l = dot(t.rgb, float3(0.3, 0.55, 0.15));
                float3 rgb = Gold(l) * _Brightness;
                float2 p = floor(IN.world.xy * 32.0);
                float time = _Time.y;
                // shine band sweeping across
                float d = fmod(p.x + p.y * 0.8 - time * _ShineSpeed, _ShineGap);
                d = d < 0 ? d + _ShineGap : d;
                float band = d < 3.0 ? 1.0 : (d < 5.0 ? 0.45 : 0.0);
                rgb = lerp(rgb, float3(1, 0.98, 0.86), band * _Shine * saturate(l * 2.0));
                // single scales twinkling (a different few every quarter second)
                float tw = step(1.0 - 0.02 * _Twinkle, Hash(p + floor(time * 4.0) * 17.0));
                rgb = lerp(rgb, float3(1, 1, 1), tw * saturate(l * 3.0 - 0.4));
                rgb = FishVolume(rgb, t, IN.uv, _MainTex_TexelSize, TEXTURE2D_ARGS(_MainTex, sampler_MainTex));
                half4 up = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv + float2(0, _MainTex_TexelSize.y));
                rgb = FishWaterLight(rgb, t, up, IN.world, _FogRange.xy);
                // depth haze (same as the other fish)
                float h = saturate((IN.world.y - _FogRange.x) / max(_FogRange.y - _FogRange.x, 0.001));
                rgb = lerp(rgb, lerp(_FogBottom.rgb, _FogTop.rgb, h), _Fog);
                return half4(rgb, t.a) * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
