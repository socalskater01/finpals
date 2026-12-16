Shader "FishTank/LagoonWater"
{
    // Background water that moves: slow drifting murk (light/dark swells) plus a faint caustic
    // shimmer that's strongest near the surface. Worked out per texel of the background and
    // posterised into a few steps, so it stays pixel-art. Strengths/speed are driven by WaterFX.
    // _WaterBreath (global, WaterLens.cs): the whole background sways by a whole pixel or so,
    // slowly, like looking through moving water (the fish aren't touched).
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Murk ("Murk", Range(0,1)) = 0.12
        _Caustics ("Caustics", Range(0,1)) = 0.35
        _Speed ("Speed", Range(0,3)) = 1
        _CausticTint ("Caustic Tint", Color) = (0.55, 0.95, 0.85, 1)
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
            struct Varyings   { float4 positionHCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Murk;
                float _Caustics;
                float _Speed;
                float4 _CausticTint;
            CBUFFER_END
            float4 _WaterBreath;     // x sway (px), y speed
            float4 _Sunny;           // global (SunnyLook.cs): x amount, y sun position across the screen

            float Hash01(float2 q) { return frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453); }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                o.color = IN.color * _Color;
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = floor(IN.uv * _MainTex_TexelSize.zw);          // work per texel -> stays pixel-art
                float bt = _Time.y * _WaterBreath.y;
                float2 sway = round(float2(sin(p.y * 0.045 + bt), 0.6 * sin(p.x * 0.031 - bt * 0.8)) * _WaterBreath.x);
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, (p + sway + 0.5) * _MainTex_TexelSize.xy);
                float t = _Time.y * _Speed;

                // murk: two slow swells drifting against each other
                float m = sin(p.x * 0.021 + t * 0.35) * sin(p.y * 0.034 - t * 0.27)
                        + 0.6 * sin((p.x + p.y) * 0.013 + t * 0.21);
                m = floor(m * 2.0 + 0.5) / 2.0;                           // 5 soft steps

                // caustics: thin wandering bright ridges, fading with depth
                float c1 = sin(p.x * 0.09 + 2.0 * sin(p.y * 0.07 + t * 0.9) + t * 0.6);
                float c2 = sin(p.y * 0.11 + 2.0 * sin(p.x * 0.05 - t * 0.7) - t * 0.5);
                float c = saturate((c1 * c2 - 0.55) * 4.0);
                c = floor(c * 3.0) / 3.0;                                 // posterised
                float depth = IN.uv.y * IN.uv.y;                          // brightest near the surface

                // bright daylight (SunnyLook): turquoise under the surface deepening to cobalt, keeping the
                // picture's own light and dark; white-hot surface line; the sun glowing through
                float sunny = _Sunny.x;
                if (sunny > 0.001)
                {
                    float2 size = _MainTex_TexelSize.zw;
                    float down = saturate(1.0 - (p.y + 0.5) / size.y);                     // 0 at the top
                    float3 top = float3(0.25, 0.86, 0.93), mid = float3(0.06, 0.62, 0.86), deep = float3(0.03, 0.30, 0.70);
                    float3 g = down < 0.35 ? lerp(top, mid, down / 0.35) : lerp(mid, deep, (down - 0.35) / 0.65);
                    float l = dot(col.rgb, float3(0.3, 0.59, 0.11));
                    g *= lerp(1.0, clamp(l / 0.2, 0.85, 1.2), 0.12);
                    float2 sd = float2(p.x - _Sunny.y * size.x, (size.y - p.y) * 1.5) / size.y;
                    float d = length(sd);
                    float glow = exp(-(d / 0.09) * (d / 0.09)) * 0.8 + exp(-(d / 0.3) * (d / 0.3)) * 0.1;
                    glow = floor(glow * 24.0 + Hash01(p)) / 24.0;                       // fine steps + dither: no rings
                    float band = exp(-(down / 0.035) * (down / 0.035)) * 0.5;
                    g += glow * float3(1.0, 1.0, 0.9) + band * float3(0.9, 1.0, 1.0);
                    col.rgb = lerp(col.rgb, g, sunny);
                }

                col.rgb *= 1.0 + m * _Murk * 0.5;
                col.rgb += c * depth * _Caustics * (0.18 + 0.3 * sunny) * lerp(_CausticTint.rgb, float3(0.85, 1.0, 1.0), sunny);
                return col * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
