Shader "FishTank/CrystalShimmer"
{
    // The crystal layer of the Crystal Cluster: a bright band of light sweeps across the facets
    // every few seconds, and the colour slowly drifts (violet <-> cyan) as if lit from inside.
    // Worked out per game pixel in world space (stays crisp pixel art and lines up at every
    // rotation frame). Settings are on the material; CrystalFx can nudge _Pulse.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShimmerColor ("Shimmer Color", Color) = (1, 0.95, 1, 1)
        _Shimmer ("Shimmer Strength", Range(0,1)) = 0.55
        _BandWidth ("Band Width (px)", Float) = 3
        _BandPeriod ("Band Spacing (px)", Float) = 90
        _BandSpeed ("Band Speed (px/s)", Float) = 24
        _HueRange ("Colour Drift", Range(0,0.5)) = 0.08
        _HueSpeed ("Colour Drift Speed", Range(0,3)) = 0.35
        _Pulse ("Inner Light", Range(0,1)) = 0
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

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _Color;
                float4 _ShimmerColor; float _Shimmer; float _BandWidth; float _BandPeriod; float _BandSpeed;
                float _HueRange; float _HueSpeed; float _Pulse;
            CBUFFER_END

            float3 RGB2HSV(float3 c)
            {
                float4 K = float4(0.0, -1.0/3.0, 2.0/3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y); float e = 1.0e-10;
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            }
            float3 HSV2RGB(float3 c)
            {
                float4 K = float4(1.0, 2.0/3.0, 1.0/3.0, 3.0);
                float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
                return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                o.color = IN.color * _Color;
                o.world = TransformObjectToWorld(IN.positionOS).xy;
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float2 p = floor(IN.world * 32.0);                          // game pixel
                float time = _Time.y;
                float3 hsv = RGB2HSV(t.rgb);
                hsv.x = frac(hsv.x + sin(time * _HueSpeed) * _HueRange);   // slow colour drift
                float3 rgb = HSV2RGB(hsv);
                // a diagonal band sweeping across (one band every _BandPeriod pixels)
                float d = fmod(p.x + p.y * 0.7 - time * _BandSpeed, _BandPeriod);
                d = d < 0 ? d + _BandPeriod : d;
                float band = d < _BandWidth ? 1.0 : (d < _BandWidth + 2.0 ? 0.4 : 0.0);
                float lit = saturate(hsv.z * 1.3 - 0.2);                    // brighter facets catch more
                rgb = lerp(rgb, _ShimmerColor.rgb, band * _Shimmer * lit);
                rgb *= 1.0 + _Pulse * 0.35;
                return half4(rgb, t.a) * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
