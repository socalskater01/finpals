// HATCH CELEBRATION particles (HatchCelebration.cs): additive, unlit, shapes drawn from the quad's UVs
// so no texture is needed. _Shape 0 = soft glowing dot, 1 = four-point sparkle, 2 = soft ring, 3 = see-through orb.
// Colour and fade come from the particle's vertex colour.
Shader "FishTank/HatchGlow"
{
    Properties
    {
        _Shape ("Shape (0 dot, 1 sparkle, 2 ring, 3 orb)", Float) = 0
        _Crack ("Egg crack 0-1", Float) = 0
        _Boost ("Brightness", Float) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            float _Shape, _Boost, _Crack;

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv * 2.0 - 1.0;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p);
                float a = 0;
                if (_Shape < 0.5)                 // soft dot: bright core, long falloff
                {
                    a = saturate(1.0 - r); a = a * a * (0.6 + 0.4 * a);
                }
                if (_Shape > 0.5 && _Shape < 1.5)  // sparkle: thin cross + small core
                {
                    float2 q = abs(p);
                    float cross = saturate(1.0 - q.x * 9.0) * saturate(1.0 - q.y) + saturate(1.0 - q.y * 9.0) * saturate(1.0 - q.x);
                    float core = saturate(1.0 - r * 3.0);
                    a = saturate(cross + core * core);
                }
                if (_Shape > 1.5 && _Shape < 2.5)  // ring
                {
                    float d = abs(r - 0.8);
                    a = saturate(1.0 - d * 7.0); a *= a;
                }
                if (_Shape > 2.5)                  // glowing see-through orb of light (drawn on a sprite quad)
                {
                    float2 q = p / 0.8;                            // a round bubble
                    float e = length(q);
                    float inside = saturate((1.0 - e) * 12.0);
                    float fill = inside * (0.05 + 0.16 * (1.0 - e) * (1.0 - e));
                    float rd = (e - 0.94) / 0.06; float rim = exp(-rd * rd);
                    float hi = exp(-dot(p - float2(-0.24, 0.38), p - float2(-0.24, 0.38)) * 60.0) * 0.7;
                    // the crack: a zigzag across the middle that grows outwards from the centre, light spilling through
                    float zig = abs(frac(p.x * 2.6 + 0.25) * 2.0 - 1.0);
                    float cy = 0.06 + 0.16 * zig;
                    float crack = saturate(1.0 - abs(p.y - cy) * 28.0) * step(abs(q.x), _Crack) * inside;
                    a = saturate(fill + rim + hi + crack * 1.6);
                    // a soft halo just outside the shell
                    float hd = (e - 1.0) / 0.18; a += exp(-hd * hd) * 0.25;
                }
                half4 c = i.color;
                c.rgb *= _Boost;
                c.a *= a;
                return c;
            }
            ENDHLSL
        }
    }
}
