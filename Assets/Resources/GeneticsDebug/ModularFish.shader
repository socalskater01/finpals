Shader "FINPALS/Debug/ModularFish"
{
 // Gene-coloured fish layers. Authored layers (OffspringContentBuilder) are grey TONE maps:
 //   ~0.06-0.14 outline, 0.30 deep shadow, 0.45 shadow, 0.60 base, 0.75 light, 0.88 highlight, 1.0 glint
 // and each tone is gradient-mapped through the gene colour: hue-shifted shadows (darker, richer,
 // a little cooler), the true gene colour in the middle, warm light toward the highlights. Eyes and
 // glow effects keep the plain multiply. Then the same sunlight as every other fish (FishWaterLight:
 // caustics, light by height, sun shafts) and the depth haze.
 Properties { [PerRendererData] _MainTex("Sprite",2D)="white" {} }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Assets/Art/Fish/FishWaterLight.hlsl"
   struct A {float3 positionOS:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
   struct V {float4 positionCS:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
   TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);float4 _MainTex_TexelSize;
   float4 _GeneTint,_GeneRect,_FogTop,_FogBottom,_FogRange;
   float _GeneLayer,_GeneVariant,_GeneAuthored,_GeneShimmer,_Fog;
   V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS);o.world=TransformObjectToWorld(a.positionOS);o.color=a.color;o.uv=a.uv;return o;}

   // tone (authored 0..1, gamma) -> colour, through the gene colour T (linear)
   float3 Ramp(float g,float3 T)
   {
    float3 warm=float3(1.0,0.88,0.70),cool=float3(0.05,0.07,0.20);
    float lt=dot(T,float3(0.3,0.55,0.15));
    float3 rich=T*T/max(lt,0.02)*0.5+T*0.5;                 // same brightness, more saturated
    float3 c0=cool*0.18+T*T*0.05;                           // outline: near-black, faintly tinted
    float3 c1=lerp(rich*0.22,cool*1.2,0.30);                // deep shadow, leaning blue
    float3 c2=lerp(rich*0.50,cool*2.0,0.12);                // shadow
    float3 c3=lerp(rich,T,0.5)*0.80;                        // base (a touch under the gene colour)
    float3 c4=T;                                            // light = the gene colour itself
    float3 c5=lerp(T,warm,0.38);                            // highlight
    float3 c6=lerp(warm,float3(1,1,1),0.55);                // glint
    if(g<0.20)return lerp(c0*0.6,c0,saturate((g-0.04)/0.12));
    if(g<0.375)return c1;
    if(g<0.525)return c2;
    if(g<0.675)return c3;
    if(g<0.815)return c4;
    if(g<0.94)return c5;
    return c6;
   }

   half4 frag(V i):SV_Target
   {
    half4 s=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    float2 p=(i.uv-_GeneRect.xy)/max(_GeneRect.zw-_GeneRect.xy,float2(.00001,.00001));
    float shade=lerp(.28,1.0,max(s.r,max(s.g,s.b)));
    float3 rgb=_GeneTint.rgb*shade;float mask=1;
    bool lit=false;
    if(_GeneAuthored>1.5){rgb=s.rgb;lit=true;}
    else if(_GeneAuthored>.5)
    {
     if(_GeneLayer<4.5)
     {
      #ifdef UNITY_COLORSPACE_GAMMA
      float g=s.r;                                          // grey tone as authored
      #else
      float g=pow(saturate(s.r),1.0/2.2);                   // linear sample -> tone as authored
      #endif
      rgb=Ramp(g,_GeneTint.rgb);
     }
     else rgb=s.rgb*_GeneTint.rgb;                          // eyes, glow effects
     lit=_GeneLayer<5.5;
    }
    else
    {
     if(_GeneLayer<.5)rgb*=.65;
     else if(_GeneLayer<1.5)mask=step(.25,p.x)*step(.17,p.y)*step(p.y,.83);
     else if(_GeneLayer<2.5)mask=step(.28,p.x)*step(p.y,.40);
     else if(_GeneLayer<3.5)mask=max(step(p.x,.28),max(step(p.y,.18),step(.82,p.y)));
     else if(_GeneLayer<4.5)
     {
      float pattern=_GeneVariant;
      float bands=step(.60,frac(p.x*(pattern+3)+p.y*(pattern==4?3:0)));
      float spots=step(length(frac(p*float2(pattern+4,pattern+2))-.5),.22);
      mask=(fmod(pattern,2)<.5?spots:bands)*step(.3,p.x)*step(p.x,.8)*step(.25,p.y)*step(p.y,.78);
     }
     else if(_GeneLayer<5.5)
     {
      float2 d=p-float2(.80,.63);float radius=.036+_GeneVariant*.009;
      mask=step(length(d),radius);rgb=lerp(float3(1,1,1),float3(.04,.05,.09),step(length(d),radius*.5));
     }
     else {mask=(.09+.06*_GeneVariant)*(step(.72,p.y)+step(p.y,.20));rgb=lerp(_GeneTint.rgb,float3(1,1,1),.5);}
    }
    // HD SHIMMER (the Sunveil look), only for high-detail art: ModularFishVisual sets _GeneShimmer
    // when the source sprite is 64+ PPU. Worked out in the tile's own pixels, measured from its
    // centre, so it stays put on the fish while the frames swap.
    if(_GeneShimmer>.5&&_GeneAuthored>.5&&_GeneAuthored<1.5&&_GeneLayer<3.5)
    {
     float2 tile=(_GeneRect.zw-_GeneRect.xy)*_MainTex_TexelSize.zw;
     float2 px=floor((p-.5)*tile);
     #ifdef UNITY_COLORSPACE_GAMMA
     float g=s.r;
     #else
     float g=pow(saturate(s.r),1.0/2.2);
     #endif
     float t=_Time.y;
     // glint scales flicker on their own beat, flaring white-gold with a faint rainbow as they fade
     if(_GeneLayer>.5&&_GeneLayer<2.5&&g>=.94)
     {
      float h=frac(sin(dot(px,float2(127.1,311.7)))*43758.5453);
      float flash=pow(saturate(sin(t*1.6*(.7+h*.6)+h*6.2832)),6.0);
      float3 rainbow=lerp(float3(1,.85,.6),float3(.75,.95,1),frac(h+t*.15));
      rgb=lerp(rgb*.82,lerp(rainbow,float3(1,.98,.9),flash)*1.15,saturate(.25+flash));
     }
     // veil light: a ripple of sunlight running out through the see-through fins (alpha < 1)
     if(_GeneLayer>2.5&&s.a<.97&&s.a>.05)
     {
      float r=fmod(-px.x*.9+abs(px.y)*.45+t*26.0,34.0);r=r<0?r+34.0:r;
      float ripple=r<3.0?1.0:(r<6.0?.45:0.0);
      rgb=lerp(rgb,saturate(rgb*1.25+float3(.22,.17,.08)),ripple*.55);
      s.a=lerp(s.a,saturate(s.a+.15),ripple);
     }
    }
    if(lit)
    {
     // sunlight like every other fish; the colour stands in for the texture so outlines stay dark.
     // No 'above' sample: the layers are separate tiles, and the rim light is baked into the tones.
     rgb=FishWaterLight(rgb,float4(rgb,s.a),float4(0,0,0,0),i.world,_FogRange.xy);
    }
    float h=saturate((i.world.y-_FogRange.x)/max(.001,_FogRange.y-_FogRange.x));
    rgb=lerp(rgb,lerp(_FogBottom.rgb,_FogTop.rgb,h),_Fog);
    return half4(rgb,s.a*mask)*i.color;
   }
   ENDHLSL
  }
 }
}
