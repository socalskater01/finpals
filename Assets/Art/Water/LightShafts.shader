Shader "FishTank/LightShafts"
{
    // Living sun shafts in the water (WaterShafts.hlsl): slanted beams that slide, split, merge
    // and breathe, drawn as smooth soft light. Specks can glitter
    // inside a beam (sparkle). Additive, on a screen quad in the Background layer (over the back
    // glass, behind the fish). Driven by LightShafts.cs.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend One One

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Art/Water/WaterShafts.hlsl"

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float4 color : COLOR; float3 world : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END
            float4 _FogRange;     // (bottomY, topY) of the view, from DepthFX

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.color = IN.color * _Color;
                o.world = TransformObjectToWorld(IN.positionOS);
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 wp = floor(IN.world.xy * 32.0);                 // one game pixel
                float t = _Time.y;
                float L = ShaftLight(wp, t, _FogRange.x * 32.0, _FogRange.y * 32.0);
                // smooth: dithering the faint edges spread a dot grid over the tank, and hard steps
                // turned each fading beam into a blocky wedge that popped as it pulsed
                float3 rgb = _ShaftColor.rgb * L * 0.5;
                // glittering motes, only inside the beams
                float tw = step(1.0 - 0.012 * _Shafts2.z, Hash2(wp + floor(t * 5.0) * 13.1));
                rgb += _ShaftColor.rgb * tw * saturate(L * 3.0 - 0.3) * 0.8;
                return half4(rgb * IN.color.rgb * IN.color.a, 1.0);
            }
            ENDHLSL
        }
    }
}
