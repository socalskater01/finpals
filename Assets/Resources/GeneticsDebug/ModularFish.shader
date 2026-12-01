Shader "FINPALS/Debug/ModularFish"
{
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
   struct A {float3 positionOS:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
   struct V {float4 positionCS:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
   TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
   float4 _GeneTint,_GeneRect,_FogTop,_FogBottom,_FogRange;
   float _GeneLayer,_GeneVariant,_GeneAuthored,_Fog;
   V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS);o.world=TransformObjectToWorld(a.positionOS);o.color=a.color;o.uv=a.uv;return o;}
   half4 frag(V i):SV_Target
   {
    half4 s=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    float2 p=(i.uv-_GeneRect.xy)/max(_GeneRect.zw-_GeneRect.xy,float2(.00001,.00001));
    float shade=lerp(.28,1.0,max(s.r,max(s.g,s.b)));
    float3 rgb=_GeneTint.rgb*shade;float mask=1;
    if(_GeneAuthored>1.5)rgb=s.rgb;
    else if(_GeneAuthored>.5)rgb=s.rgb*_GeneTint.rgb;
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
    float h=saturate((i.world.y-_FogRange.x)/max(.001,_FogRange.y-_FogRange.x));
    rgb=lerp(rgb,lerp(_FogBottom.rgb,_FogTop.rgb,h),_Fog);
    return half4(rgb,s.a*mask)*i.color;
   }
   ENDHLSL
  }
 }
}
