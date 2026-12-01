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

                col.rgb *= 1.0 + m * _Murk * 0.5;
                col.rgb += c * depth * _Caustics * 0.18 * _CausticTint.rgb;
                return col * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
