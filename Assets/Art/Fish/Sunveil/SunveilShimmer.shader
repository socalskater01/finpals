Shader "FishTank/SunveilShimmer"
{
    // The SUNVEIL goldfish (sunveil_art.py): everything ScaleShimmer does, plus its own signature:
    //   - VEIL LIGHT: the see-through fins (art alpha < 1) carry a ripple of sunlight that runs
    //     from the body out to the fin tips, like light through silk
    //   - SUN CROWN: pixels in exactly _SunKey (the sunburst on its shoulder) breathe with a warm glow
    // Below: the goldfish's ScaleShimmer notes.
    // HueShiftSprite plus living scales, for the goldfish. Everything HueShiftSprite does is kept
    // (per-fish hue/sat/brightness from FishRecolor, depth haze _Fog from FishDepth), and:
    //   - glint scales: art pixels painted in exactly _GlintKey (see goldfish_hd_art.py) each
    //     flicker on their own beat, flaring toward white with a faint rainbow tint
    //   - sheen: a soft band of light slides along the body every few seconds
    // Worked out per ART pixel (texel coords), so the effect sticks to the scales and stays crisp.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HueShift ("Hue Shift", Range(0,1)) = 0
        _Saturation ("Saturation", Range(0,3)) = 1
        _Brightness ("Brightness", Range(0,3)) = 1
        _Fog ("Water Haze", Range(0,1)) = 0
        _GlintKey ("Glint Key Colour", Color) = (1, 0.847, 0.627, 1)
        _GlintColor ("Glint Flash Colour", Color) = (1, 0.98, 0.9, 1)
        _GlintSpeed ("Glint Flicker Speed", Float) = 1.6
        _GlintSharp ("Glint Flash Sharpness", Range(1,16)) = 6
        _Iridescence ("Glint Rainbow", Range(0,1)) = 0.35
        _Sheen ("Sheen Strength", Range(0,1)) = 0.28
        _SheenSpeed ("Sheen Speed (px/s)", Float) = 14
        _SheenGap ("Sheen Spacing (px)", Float) = 90
        _SunKey ("Sun Crown Key Colour", Color) = (1, 0.957, 0.502, 1)
        _SunGlow ("Sun Crown Glow Colour", Color) = (1, 1, 0.86, 1)
        _SunSpeed ("Sun Crown Breath Speed", Float) = 1.4
        _Veil ("Veil Light Strength", Range(0,1)) = 0.55
        _VeilSpeed ("Veil Ripple Speed (px/s)", Float) = 26
        _VeilGap ("Veil Ripple Spacing (px)", Float) = 34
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
                float4 _GlintKey;
                float4 _GlintColor;
                float _GlintSpeed;
                float _GlintSharp;
                float _Iridescence;
                float _Sheen;
                float _SheenSpeed;
                float _SheenGap;
                float4 _SunKey;
                float4 _SunGlow;
                float _SunSpeed;
                float _Veil;
                float _VeilSpeed;
                float _VeilGap;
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
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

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

                // art pixel coords, measured from the canvas centre so every frame size agrees
                float2 px = floor(IN.uv * _MainTex_TexelSize.zw) - floor(_MainTex_TexelSize.zw * 0.5);
                float time = _Time.y;

                // sheen: a soft diagonal band sliding nose -> tail over the coloured (non-outline) pixels
                float lum = dot(t.rgb, float3(0.3, 0.55, 0.15));
                float body = saturate(lum * 3.0 - 0.6);
                float d = fmod(px.x * 1.0 - px.y * 0.6 + time * _SheenSpeed, _SheenGap);
                d = d < 0 ? d + _SheenGap : d;
                float band = d < 2.0 ? 1.0 : (d < 4.0 ? 0.5 : 0.0);
                rgb = lerp(rgb, saturate(rgb * 1.35 + 0.08), band * _Sheen * body);

                // glint scales: each one flashes on its own beat, with a rainbow tint as it fades
                float isGlint = step(distance(t.rgb, _GlintKey.rgb), 0.012);
                float h = Hash(px);
                float beat = sin(time * _GlintSpeed * (0.7 + h * 0.6) + h * 6.2832);
                float flash = pow(saturate(beat), _GlintSharp);
                float3 rainbow = HSV2RGB(float3(frac(h + time * 0.15), 0.45, 1.0));
                float3 glint = lerp(_GlintColor.rgb, rainbow, _Iridescence * (1.0 - flash));
                rgb = lerp(rgb, glint * max(_Brightness, 0.6), isGlint * saturate(0.25 + flash));

                // SUN CROWN: breathes between its own gold and a soft white-gold glow
                float isSun = step(distance(t.rgb, _SunKey.rgb), 0.02);
                float breath = 0.5 + 0.5 * sin(time * _SunSpeed);
                float twinkle = pow(saturate(sin(time * 3.1 + Hash(px) * 6.2832)), 8.0) * 0.5;
                rgb = lerp(rgb, _SunGlow.rgb * max(_Brightness, 0.7) * (1.0 + 0.25 * breath), isSun * saturate(0.35 + 0.55 * breath + twinkle));

                // VEIL LIGHT: a ripple running out through the see-through fins (outline stays put).
                // The art faces right, so the tail is at -x: ripples travel toward -x (and out along
                // the dorsal/anal fins, which sit around the body, by distance from the centre row).
                float veil = step(t.a, 0.95) * step(0.05, t.a);
                float r = fmod(-px.x * 0.9 + abs(px.y) * 0.45 + time * _VeilSpeed, _VeilGap);
                r = r < 0 ? r + _VeilGap : r;
                float ripple = r < 3.0 ? 1.0 : (r < 6.0 ? 0.45 : 0.0);
                rgb = lerp(rgb, saturate(rgb * 1.25 + float3(0.22, 0.17, 0.08)), ripple * _Veil * veil);
                float veilA = lerp(t.a, saturate(t.a + 0.2), ripple * veil);

                // depth haze (same as the other fish)
                rgb = FishVolume(rgb, t, IN.uv, _MainTex_TexelSize, TEXTURE2D_ARGS(_MainTex, sampler_MainTex));
                half4 up = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv + float2(0, _MainTex_TexelSize.y));
                rgb = FishWaterLight(rgb, t, up, IN.world, _FogRange.xy);
                float fh = saturate((IN.world.y - _FogRange.x) / max(_FogRange.y - _FogRange.x, 0.001));
                rgb = lerp(rgb, lerp(_FogBottom.rgb, _FogTop.rgb, fh), _Fog);
                return half4(rgb, veilA) * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
