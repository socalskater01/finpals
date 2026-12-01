Shader "FishTank/LavaFlow"
{
    // The lava layer of the Mini Volcano: bright pulses run DOWN the cracks (the lava flowing),
    // hot spots flare yellow-white, and the whole thing brightens when it erupts (_Heat, driven
    // by VolcanoFx). Worked out per game pixel in world space and posterised into a few steps,
    // so it stays crisp pixel art at every rotation frame.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HotColor ("Hot Color", Color) = (1, 0.97, 0.7, 1)
        _FlowSpeed ("Flow Speed", Range(0,6)) = 1.6
        _FlowScale ("Flow Spacing", Range(0.05,1)) = 0.35
        _Contrast ("Flow Contrast", Range(0,1)) = 0.45
        _Heat ("Heat (eruption)", Range(0,1)) = 0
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
                float4 _MainTex_ST; float4 _Color; float4 _HotColor;
                float _FlowSpeed; float _FlowScale; float _Contrast; float _Heat;
            CBUFFER_END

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
                float2 p = floor(IN.world * 32.0);
                float time = _Time.y * _FlowSpeed;
                // waves travelling downward (phase grows with height, so crests move down)
                float f = sin(p.y * _FlowScale + time * 2.0 + sin(p.x * 0.7) * 1.2)
                        * 0.6 + 0.4 * sin(p.y * _FlowScale * 0.5 + time * 1.3 + p.x * 0.3);
                f = floor((f * 0.5 + 0.5) * 4.0) / 3.0;                    // 4 posterised steps
                float bright = lerp(1.0 - _Contrast * 0.6, 1.0 + _Contrast * 0.5, f) + _Heat * 0.5;
                float3 rgb = t.rgb * bright;
                rgb = lerp(rgb, _HotColor.rgb, saturate(f - 0.7) * 1.8 * saturate(t.r) + _Heat * 0.35 * t.g);
                return half4(rgb, t.a) * IN.color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
