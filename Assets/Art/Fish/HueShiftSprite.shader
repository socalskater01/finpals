Shader "FishTank/HueShiftSprite"
{
    // Unlit sprite shader that hue/sat/brightness-shifts the source art so one fish
    // texture can be recolored to any hue while keeping its shading. (The tank's
    // day/night darkening is a UI tint overlay, so unlit is fine here.)
    // _Fog (per fish, set by FishDepth) fades the fish toward the water colour at its height
    // (global _FogTop / _FogBottom / _FogRange, set by DepthFX) - fish further back look hazy.
    // Sunlight (caustics, light by height, rim) comes from FishWaterLight.hlsl (globals, DepthFX).
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HueShift ("Hue Shift", Range(0,1)) = 0
        _Saturation ("Saturation", Range(0,3)) = 1
        _Brightness ("Brightness", Range(0,3)) = 1
        _Fog ("Water Haze", Range(0,1)) = 0
        _VolumeOn ("Fish Volume (rounding / pop / edge light; 0 for props)", Range(0,1)) = 1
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
                float4 _MainTex_ST;
                float4 _Color;
                float _HueShift;
                float _Saturation;
                float _Brightness;
                float _Fog;
                float _VolumeOn;
            CBUFFER_END
            float4 _FogTop, _FogBottom, _FogRange;       // globals (DepthFX): colours, (bottomY, topY)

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
                o.world = TransformObjectToWorld(IN.positionOS);
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float3 hsv = RGB2HSV(t.rgb);
                hsv.x = frac(hsv.x + _HueShift);
                hsv.y = saturate(hsv.y * _Saturation);
                hsv.z = hsv.z * _Brightness;
                float3 rgb = HSV2RGB(hsv);
                if (_VolumeOn > 0.0)
                    rgb = lerp(rgb, FishVolume(rgb, t, IN.uv, _MainTex_TexelSize, TEXTURE2D_ARGS(_MainTex, sampler_MainTex)), _VolumeOn);
                half4 up = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv + float2(0, _MainTex_TexelSize.y));
                rgb = FishWaterLight(rgb, t, up, IN.world, _FogRange.xy);
                float h = saturate((IN.world.y - _FogRange.x) / max(_FogRange.y - _FogRange.x, 0.001));
                rgb = lerp(rgb, lerp(_FogBottom.rgb, _FogTop.rgb, h), _Fog);
                return half4(rgb, t.a) * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
