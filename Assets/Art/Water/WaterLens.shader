Shader "FishTank/WaterLens"
{
    // Looking THROUGH the water. Redraws the tank (the 2D renderer's camera sorting layer
    // texture: everything up to the Default layer — background, plants, fish) on a screen quad,
    // bent by:
    //   ripples — rings travelling out from a tap / a fish darting / food landing; pixels are
    //             pushed along the ring by WHOLE pixels so the art stays crisp
    //   surface — just under the waterline the underside of the surface acts like a mirror: a
    //             squashed, wavy, upside-down reflection of the water below it, fading downward
    // Drawn first in the Foreground layer, so the glass, near specks and UI stay sharp on top.
    // Driven by WaterLens.cs.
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
        Blend Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float4 screen : TEXCOORD0; };

            TEXTURE2D(_CameraSortingLayerTexture);
            SAMPLER(sampler_point_clamp);
            float4 _CameraSortingLayerTexture_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END
            float4 _Ripples[8];      // per ripple: x, y centre (px from bottom-left), z radius (px), w strength (px)
            float4 _LensSurface;     // x waterline (px from top), y mirror band height (px), z squash, w reflection strength
            float4 _LensWave;        // x band wobble (px), y wobble speed, z ripple wavelength (px), w ripple ring width (px)

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.screen = ComputeScreenPos(o.positionHCS);
                return o;
            }

            float3 Fetch(float2 px, float2 size)
            {
                px = clamp(px, 0.0, size - 1.0);
                return SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_point_clamp, (px + 0.5) / size).rgb;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = _CameraSortingLayerTexture_TexelSize.zw;
                float2 p = floor(IN.screen.xy / IN.screen.w * size);   // this game pixel (from bottom-left)
                float t = _Time.y;

                // ripples
                float2 off = 0;
                float crest = 0;
                float wl = max(_LensWave.z, 2.0), wd = max(_LensWave.w, 1.0);
                [unroll] for (int i = 0; i < 8; i++)
                {
                    float4 r = _Ripples[i];
                    if (r.w <= 0.0) continue;
                    float2 d = p + 0.5 - r.xy;
                    float dist = length(d);
                    float x = dist - r.z;
                    float env = exp(-(x * x) / (wd * wd));
                    float wave = sin(x * 6.2832 / wl) * env * r.w;
                    off += (dist > 0.001 ? d / dist : 0) * wave;
                    crest += saturate(wave) / max(r.w, 0.001) * env;
                }
                float3 col = Fetch(p + round(off), size);
                col *= 1.0 + 0.06 * saturate(crest);                  // the crests catch a little light

                // the mirror under the surface
                float rowTop = size.y - 1.0 - p.y;                      // rows down from the top
                float k = rowTop - _LensSurface.x;
                float band = max(_LensSurface.y, 1.0);
                if (_LensSurface.w > 0.0 && k >= 0.0 && k < band)
                {
                    float j = band - k;                                 // distance above the mirror line
                    float srcRow = _LensSurface.x + band + j * _LensSurface.z;
                    float wob = round(sin(srcRow * 0.7 + t * _LensWave.y) * _LensWave.x);
                    float3 refl = Fetch(float2(p.x + wob, size.y - 1.0 - srcRow), size);
                    float a = _LensSurface.w * pow(saturate(1.0 - k / band), 1.5);
                    col = lerp(col, refl * 1.08, a);
                }
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
