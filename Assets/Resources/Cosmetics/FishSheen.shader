// FISH SHEEN (FishCosmeticFX): a quad over one of the fish's sprites, just IN FRONT of it. Every
// _Period seconds a slanted band of light sweeps across the fish's own pixels (nothing outside
// the silhouette is touched). Pixel-exact: works on the sprite's texel grid.
Shader "FishTank/FishSheen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _Rect ("Sprite UV rect (xMin, yMin, xMax, yMax)", Vector) = (0, 0, 1, 1)
        [PerRendererData] _Texel ("Texel size (1/w, 1/h)", Vector) = (0.01, 0.01, 0, 0)
        [PerRendererData] _Color ("Light A", Color) = (1, 1, 1, 1)
        [PerRendererData] _Color2 ("Light B", Color) = (1, 1, 1, 1)
        [PerRendererData] _Period ("Seconds per sweep", Float) = 3
        [PerRendererData] _Rainbow ("Rainbow", Float) = 0
        [PerRendererData] _Seed ("Per-fish seed", Float) = 0
        [PerRendererData] _Strength ("Strength", Float) = 0.75
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Rect; float4 _Texel; float4 _Color; float4 _Color2;
            float _Period, _Rainbow, _Seed, _Strength;

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            float3 Hue(float h)
            {
                float3 k = saturate(abs(frac(h + float3(0, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1);
                return lerp(float3(1, 1, 1), k, 0.45);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 t = _Texel.xy;
                float2 cell = floor(i.uv / t);
                float2 uv = (cell + 0.5) * t;
                if (uv.x < _Rect.x || uv.y < _Rect.y || uv.x > _Rect.z || uv.y > _Rect.w) return 0;
                float a = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a;
                if (a < 0.5) return 0;
                float2 px = cell - floor(_Rect.xy / t);                 // pixel inside the sprite
                float w = (_Rect.z - _Rect.x) / t.x, h = (_Rect.w - _Rect.y) / t.y;
                float phase = frac(_Time.y / _Period + _Seed);
                float sweep = phase * 1.8 - 0.4;                         // most of the time the band is off the fish
                float d = px.x + (px.y - h * 0.5) * 0.9 - sweep * (w + h);
                float on = (abs(d) < 1.6) ? 1.0 : (abs(d - 4.0) < 0.6 ? 0.55 : 0.0);
                if (on <= 0) return 0;
                float3 c = _Rainbow > 0.5 ? Hue(px.x / max(w, 1) + _Time.y * 0.2) : lerp(_Color.rgb, _Color2.rgb, saturate(px.y / max(h, 1)));
                float k = on * _Strength * _Color.a;
                return half4(c * k, k * 0.6);                           // brightens: light over the fish
            }
            ENDHLSL
        }
    }
}
