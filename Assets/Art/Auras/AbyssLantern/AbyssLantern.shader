Shader "FishTank/AbyssLantern"
{
    // ABYSS LANTERN (ultra-rare aura): the tank sinks into the deep sea. Near-black blue water;
    // glowing lantern orbs (cyan, and now and then violet) drift slowly up, swaying, each with a
    // dithered halo and a pulsing white core; every few seconds a bioluminescent wave rolls up the
    // tank as a wavy line of light. Bloom (AuraPost) makes the lanterns glow.
    // _ColA lantern colour, _ColB rare lantern colour, _ColC wave colour, _Density lanterns per cell.
    // Worked out per game pixel with ordered dithering. Premultiplied: tint + added light.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Blend ("Blend", Range(0,1)) = 1
        _Deep ("Deep Water", Color) = (0.005, 0.01, 0.04, 1)
        _Top ("Surface Water", Color) = (0.02, 0.06, 0.13, 1)
        _Tint ("Darkness", Range(0,1)) = 0.78
        _ColA ("Lantern", Color) = (0.45, 1, 0.95, 1)
        _ColB ("Rare Lantern", Color) = (0.75, 0.55, 1, 1)
        _ColC ("Wave", Color) = (0.35, 0.75, 1, 1)
        _Amount ("Brightness", Range(0,2)) = 1
        _Speed ("Speed", Range(0,3)) = 1
        _Density ("Lantern Chance", Range(0,0.2)) = 0.5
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
                float4 _MainTex_ST; float4 _Pixels; float _Blend; float4 _Deep; float4 _Top; float _Tint;
                float4 _ColA; float4 _ColB; float4 _ColC; float _Amount; float _Speed; float _Density;
            CBUFFER_END
            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer(float2 p) { int2 i = int2(fmod(p, 4.0)); return (BAYER[i.y * 4 + i.x] + 0.5) / 16.0; }
            float Steps(float v, float n, float2 p) { return saturate(floor(v * n + Bayer(p)) / n); }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            Varyings vert(Attributes IN) { Varyings o; o.positionHCS = TransformObjectToHClip(IN.positionOS); o.uv = IN.uv; o.color = IN.color; return o; }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = max(_Pixels.xy, 1.0);
                float2 p = floor(IN.uv * size);
                float t = _Time.y * _Speed;
                float v = p.y / size.y;
                float a = _Tint * _Blend;
                float3 rgb = lerp(_Deep.rgb, _Top.rgb, Steps(v, 4, p)) * a;
                float3 light = 0;

                // lanterns: one possible orb per 44px cell, rising through the tank and wrapping round
                const float CELL = 44.0;
                [unroll] for (int oy = -1; oy <= 1; oy++)
                [unroll] for (int ox = -1; ox <= 1; ox++)
                {
                    float2 q = p + float2(0, -t * 4.0);
                    float2 cell = floor(q / CELL) + float2(ox, oy);
                    float h = Hash(cell);
                    if (h > _Density) continue;
                    float2 c = (cell + 0.5) * CELL + (float2(Hash(cell + 7.1), Hash(cell + 3.3)) - 0.5) * CELL * 0.6;
                    c.x += sin(t * 0.6 + h * 40.0) * 5.0;                       // sway
                    float d = length(q - c);
                    float r = 1.5 + frac(h * 13.0) * 1.5;
                    float beat = 0.65 + 0.35 * sin(t * (1.2 + frac(h * 7.0)) + h * 50.0);
                    float3 col = frac(h * 31.0) < 0.25 ? _ColB.rgb : _ColA.rgb;
                    float core = d < r ? 1.0 : 0.0;
                    float halo = saturate(1.0 - (d - r) / 7.0) * (d >= r ? 1.0 : 0.0);
                    light += col * (core * (0.8 + 0.6 * beat) + Steps(halo * halo * 0.55 * beat, 3, p));
                    if (d < r * 0.5) light += 0.6 * beat;                        // white-hot middle
                }

                // bioluminescent wave rolling up the tank every ~9 s
                float wave = frac(t / 9.0) * 1.3 - 0.15;
                float wy = (wave + sin(p.x * 0.045 + t * 0.8) * 0.012 + sin(p.x * 0.11 - t) * 0.006) * size.y;
                float dist = abs(p.y - wy);
                float band = dist < 1.0 ? 1.0 : Steps(saturate(1.0 - dist / 6.0) * 0.4, 2, p);
                float sparkle = Hash(floor(p / 2.0) + floor(t * 3.0)) > 0.92 ? 1.0 : 0.6;
                light += _ColC.rgb * band * sparkle * saturate(1.0 - abs(wave - 0.5) * 1.4);

                rgb += light * _Amount * _Blend;
                return half4(rgb, a) * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
