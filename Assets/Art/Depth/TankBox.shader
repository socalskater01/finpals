Shader "FishTank/TankBox"
{
    // The tank drawn as a glass box you look into (one-point perspective). The screen edges are
    // the FRONT glass; a smaller BACK glass rectangle sits inside, and the four corner lines
    // between them are the side glass. Drawn on one screen-sized quad just above the water
    // background (set up and driven by DepthFX):
    //   floor   : sand in perspective, clearer at the front, hazing into the water at the back
    //   back    : a little darker (more water between you and it), faint glass edges
    //   sides   : faint light on the side panes, thin corner lines
    //   surface : the underside of the water surface, softly shimmering
    // _Offset moves the vanishing point (tilting the phone), so the box itself shifts perspective.
    // Worked out per game pixel with ordered dithering, so it stays crisp pixel art.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Pixels ("View size in game pixels", Vector) = (480, 270, 0, 0)
        _Inset ("Back glass inset px (side, top, floor)", Vector) = (40, 16, 22, 0)
        _Offset ("Vanishing point offset px", Vector) = (0, 0, 0, 0)
        _LineColor ("Glass Edge Color", Color) = (0.55, 0.85, 0.82, 1)
        _LineAlpha ("Glass Edge Strength", Range(0,1)) = 0.2
        _SideAlpha ("Side Glass Light", Range(0,1)) = 0.06
        _BackDarken ("Back Glass Darken", Range(0,1)) = 0.12
        _SandFront ("Sand (front)", Color) = (0.36, 0.33, 0.25, 1)
        _SandBack ("Sand (back, hazed)", Color) = (0.07, 0.19, 0.19, 1)
        _SandGrain ("Sand Grain", Range(0,1)) = 0.5
        _SurfaceAlpha ("Surface Shimmer", Range(0,1)) = 0.12
        [NoScaleOffset] _SceneryTex ("Far Scenery (on the back glass)", 2D) = "black" {}
        _SceneryAlpha ("Far Scenery Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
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
            TEXTURE2D(_SceneryTex); float4 _SceneryTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Pixels; float4 _Inset; float4 _Offset;
                float4 _LineColor; float _LineAlpha; float _SideAlpha; float _BackDarken;
                float4 _SandFront; float4 _SandBack; float _SandGrain; float _SurfaceAlpha;
                float _SceneryAlpha;
            CBUFFER_END
            float4 _WaterBreath;     // global (WaterLens.cs): x sway (px), y speed — the far scenery wavers
            float4 _Sunny;           // global (SunnyLook.cs): x amount — pale sunlit sand + caustic net

            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer(float2 p) { int2 i = int2(fmod(p, 4.0)); return (BAYER[i.y * 4 + i.x] + 0.5) / 16.0; }
            float Steps(float v, float n, float2 p) { return saturate(floor(v * n + Bayer(p)) / n); }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // a 1px pixel-art line from a to b (no gaps, like Bresenham)
            bool OnLine(float2 p, float2 a, float2 b)
            {
                float2 d = b - a;
                if (abs(d.x) >= abs(d.y))
                {
                    if (p.x < min(a.x, b.x) || p.x > max(a.x, b.x) || abs(d.x) < 0.5) return false;
                    return abs(p.y - floor(a.y + (p.x - a.x) * d.y / d.x + 0.5)) < 0.5;
                }
                if (p.y < min(a.y, b.y) || p.y > max(a.y, b.y)) return false;
                return abs(p.x - floor(a.x + (p.y - a.y) * d.x / d.y + 0.5)) < 0.5;
            }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS);
                o.uv = IN.uv;
                o.color = IN.color;
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = max(_Pixels.xy, 1.0);
                float2 p = floor(IN.uv * size);
                float W = size.x - 1.0, H = size.y - 1.0;
                // back glass rectangle (whole pixels)
                float L = floor(_Inset.x + _Offset.x + 0.5), R = floor(W - _Inset.x + _Offset.x + 0.5);
                float B = floor(_Inset.z + _Offset.y + 0.5), T = floor(H - _Inset.y + _Offset.y + 0.5);
                float t = _Time.y;

                // left / right boundary of the box's inner faces at this height
                float xl = p.y <= B ? p.y * L / max(B, 1.0) : (p.y >= T ? L + (p.y - T) * (0.0 - L) / max(H - T, 1.0) : L);
                float xr = p.y <= B ? W + p.y * (R - W) / max(B, 1.0) : (p.y >= T ? R + (p.y - T) * (W - R) / max(H - T, 1.0) : R);

                half4 o = half4(0, 0, 0, 0);
                if (p.y < B && p.x >= xl && p.x <= xr)
                {
                    // ---- floor: sand in perspective ----
                    float u = p.y / max(B, 1.0);                               // 0 front .. 1 back
                    float3 c = lerp(_SandFront.rgb, _SandBack.rgb, Steps(pow(saturate(u), 0.8), 6, p));
                    float n = Hash(p);
                    float grain = (n < 0.16 ? -0.18 : (n > 0.9 ? 0.14 : 0.0)) * (1.0 - u);
                    // pebbles: coarser near the front, finer at the back
                    float2 cell = floor(float2(p.x / lerp(5.0, 2.0, u), p.y / 2.0));
                    float h = Hash(cell + 17.0);
                    if (h > 0.9) grain += (frac(p.y / 2.0) > 0.4 ? 0.2 : -0.12) * (1.0 - u);
                    float sunny = _Sunny.x;
                    if (sunny > 0.001)
                    {
                        float3 sf = float3(0.93, 0.84, 0.65), sb = float3(0.47, 0.70, 0.77);
                        float3 sc2 = lerp(sf, sb, Steps(pow(saturate(u), 0.8), 6, p));
                        // caustic net lying flat on the sand (squashed), posterised, moving slowly
                        float2 q = float2(p.x, p.y * 3.0);
                        float c1 = sin(q.x * 0.11 + 2.0 * sin(q.y * 0.07 + t * 0.8) + t * 0.5);
                        float c2 = sin(q.y * 0.09 + 2.0 * sin(q.x * 0.06 - t * 0.6) - t * 0.4);
                        float cn = floor(saturate((c1 * c2 - 0.45) * 3.0) * 3.0) / 3.0;
                        sc2 += cn * 0.32 * (1.0 - 0.6 * u) * float3(1.0, 1.0, 0.92);
                        c = lerp(c, sc2, sunny);
                    }
                    c *= 1.0 + grain * _SandGrain * 1.6;
                    o = half4(c, 1.0);
                    if (OnLine(p, float2(0, 0), float2(L, B)) || OnLine(p, float2(W, 0), float2(R, B)))
                        o.rgb = lerp(o.rgb, _LineColor.rgb, _LineAlpha * 0.8);       // side glass bottom edges
                }
                else if (p.x >= L && p.x <= R && p.y >= B && p.y <= T)
                {
                    // ---- back glass: hazy far scenery standing on the floor's back edge, a little
                    //      darker (more water between you and it), faint glass edges ----
                    float2 ts = _SceneryTex_TexelSize.zw;
                    float sw = round(sin(p.y * 0.06 + _Time.y * _WaterBreath.y * 0.9) * _WaterBreath.x);
                    // the scenery stands once in the middle of each screen-wide half (mirrored in the
                    // right half, like the backdrop, so they meet cleanly)
                    float halves = max(_Pixels.z, 1.0);
                    float hw = floor(size.x / halves);
                    float hi = min(floor(p.x / hw), halves - 1.0);
                    float lx = p.x - hi * hw;
                    int2 st = int2(lx + sw - floor((hw - 1.0) * 0.5 + _Offset.x + 0.5) + floor(ts.x * 0.5), p.y - B);
                    if (fmod(hi, 2.0) > 0.5) st.x = int(ts.x) - 1 - st.x;
                    float4 sc = (st.x >= 0 && st.y >= 0 && st.x < ts.x && st.y < ts.y) ? LOAD_TEXTURE2D(_SceneryTex, st) : 0;
                    float sa = sc.a * _SceneryAlpha;
                    sc.rgb = lerp(sc.rgb, sc.rgb * 0.45 + float3(0.06, 0.38, 0.62), 0.7 * _Sunny.x);   // far rocks hazed blue in daylight
                    float bd = _BackDarken * (1.0 - 0.8 * _Sunny.x);
                    o = half4(sc.rgb * sa * (1.0 - bd), 1.0 - (1.0 - sa) * (1.0 - bd));
                    bool edge = p.x == L || p.x == R || p.y == T;
                    if (p.y == B) o = half4(0, 0, 0, saturate(_BackDarken + 0.25));    // where sand meets the glass
                    else if (edge) o = half4(_LineColor.rgb * _LineAlpha, _LineAlpha);
                }
                else if (p.y > T && p.x >= xl && p.x <= xr)
                {
                    // ---- underside of the surface: soft moving shimmer ----
                    float v = (p.y - T) / max(H - T, 1.0);
                    float s = sin(p.x * 0.08 + t * 1.3) * sin(p.x * 0.031 - t * 0.7 + p.y * 0.2);
                    float a = _SurfaceAlpha * (0.5 + 0.5 * v) * (0.6 + 0.4 * Steps(saturate(s * 0.5 + 0.5), 3, p));
                    a = saturate(a * (1.0 + 2.0 * _Sunny.x));
                    o = half4(lerp(_LineColor.rgb, float3(0.92, 1.0, 1.0), _Sunny.x) * a, a);
                }
                else
                {
                    // ---- side glass panes: faint light, stronger toward the front ----
                    float k = p.x < L ? 1.0 - p.x / max(L, 1.0) : 1.0 - (W - p.x) / max(W - R, 1.0);
                    float a = _SideAlpha * Steps(saturate(1.0 - k), 3, p);
                    o = half4(_LineColor.rgb * a, a);
                }

                // the four corner lines of the side glass
                if (OnLine(p, float2(0, H), float2(L, T)) || OnLine(p, float2(W, H), float2(R, T)) ||
                    (p.y >= B && (OnLine(p, float2(0, 0), float2(L, B)) || OnLine(p, float2(W, 0), float2(R, B)))))
                    o = half4(lerp(o.rgb, _LineColor.rgb * _LineAlpha, 0.5) + _LineColor.rgb * _LineAlpha * 0.5, max(o.a, _LineAlpha));

                return o * IN.color.a;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
