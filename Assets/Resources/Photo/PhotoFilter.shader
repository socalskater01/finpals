// PHOTO MODE filters: the live tank picture (a RawImage of the camera's render texture) drawn
// through a colour grade - multiply/add tint, saturation, contrast, sepia, faded blacks, grain and a
// vignette. Vignette works on the visible crop (_Crop = the RawImage uvRect) so it stays put when
// you zoom or pan. Loaded with Resources.Load<Shader>("Photo/PhotoFilter").
Shader "FINPALS/PhotoFilter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Mul ("Multiply", Color) = (1,1,1,1)
        _Add ("Add", Color) = (0,0,0,0)
        _Sat ("Saturation", Float) = 1
        _Contrast ("Contrast", Float) = 1
        _Sepia ("Sepia", Float) = 0
        _Fade ("Fade", Float) = 0
        _Grain ("Grain", Float) = 0
        _Vignette ("Vignette", Float) = 0
        _VigColor ("Vignette Colour", Color) = (0,0,0,1)
        _Crop ("Crop", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _Mul, _Add, _VigColor, _Crop;
            float _Sat, _Contrast, _Sepia, _Fade, _Grain, _Vignette;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash (float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 src = tex2D(_MainTex, i.uv);
                float3 c = src.rgb * _Mul.rgb + _Add.rgb;
                float l = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(float3(l, l, l), c, _Sat);
                float3 sep = float3(l * 1.07 + 0.05, l * 0.93 + 0.03, l * 0.72);
                c = lerp(c, sep, _Sepia);
                c = (c - 0.5) * _Contrast + 0.5;
                c = lerp(c, 0.12 + c * 0.88, _Fade);
                // grain: stepped to the texture's own pixels so it stays chunky
                float2 px = floor(i.uv * _ScreenParams.xy / max(_Crop.zw, 0.0001) / 3.0);
                c += (hash(px) - 0.5) * _Grain;
                // vignette on the visible frame
                float2 q = (i.uv - _Crop.xy) / max(_Crop.zw, 0.0001) - 0.5;
                float v = saturate(dot(q, q) * 2.2);
                c = lerp(c, _VigColor.rgb, v * v * _Vignette);
                return fixed4(saturate(c), 1) * i.color;
            }
            ENDCG
        }
    }
}
