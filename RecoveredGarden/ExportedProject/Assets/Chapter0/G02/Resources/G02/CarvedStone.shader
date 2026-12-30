Shader "Garden/Entrance02/CarvedStone"
{
 Properties {
  _Grain("Stone pores and wood fibres",2D)="gray"{}
  _Phase("Repair",Range(0,1))=1
  _June("Early summer",Range(0,1))=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
  CBUFFER_START(UnityPerMaterial)
  float _Phase;
  float _June;
  CBUFFER_END
  TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
  float3 _LightDirection;
  float3 _LightPosition;
  struct IN {
    float3 pos:POSITION;
    float3 n:NORMAL;
    half4 tint:COLOR;
    float4 type:TEXCOORD0;
    float4 origin:TEXCOORD1;
    float4 shift:TEXCOORD2;
  };
  struct OUT {
    float4 clip:SV_POSITION;
    float3 w:TEXCOORD0;
    half3 n:TEXCOORD1;
    float3 uv:TEXCOORD2;
    half4 tint:COLOR;
    half4 key:TEXCOORD3;
  };
  float2 rot(float2 p,float s,float c){return float2(c*p.x-s*p.y,s*p.x+c*p.y);}
  OUT vert(IN v){
    OUT o=(OUT)0;
    float3 p=v.pos;
    float3 n=v.n;
    float remain=0;
    if(v.origin.w>0.0){
        float f=saturate((_Phase-v.origin.w)*4.45);
        float k=1.0-f*f*(3.-2.*f);
        remain=k;
        float s,c;
        sincos(v.shift.w*k,s,c);
        float3 d=p-v.origin.xyz;
        d.xy=rot(d.xy,s,c);
        n.xy=rot(n.xy,s,c);
        d.yz=rot(d.yz,-s,c);
        n.yz=rot(n.yz,-s,c);
        if(v.type.z>.8 && v.type.w>.23){ sincos(k*(v.shift.w*5+0.29),s,c); d.xz=rot(d.xz,s,c); n.xz=rot(n.xz,s,c); }
        p=v.origin.xyz+d*lerp(1.0,v.type.z,k)+v.shift.xyz*k;
        p.y+=sin(3.14159265*f)*v.type.w*(1.0-f*.72);
    }
    o.w=TransformObjectToWorld(p);
    o.n=TransformObjectToWorldNormal(n);
    o.clip=TransformWorldToHClip(o.w);
    o.key=half4(v.type.xy,ComputeFogFactor(o.clip.z),remain);
    o.uv=v.pos;
    o.tint=v.tint;
    return o;
  }
  OUT castVert(IN v){
    OUT o=vert(v);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 L=normalize(_LightPosition-o.w);
    #else
    float3 L=_LightDirection;
    #endif
    float3 N=o.n*(dot(o.n,L)<0?-1:1);
    o.clip=TransformWorldToHClip(ApplyShadowBias(o.w,N,L));
    #if UNITY_REVERSED_Z
    o.clip.z=min(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w);
    #else
    o.clip.z=max(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w);
    #endif
    return o;
  }
  half4 lit(OUT i):SV_Target{
    half3 V=GetWorldSpaceNormalizeViewDir(i.w);
    half3 N=normalize(i.n); N*=dot(N,V)<0?-1:1;
    half3 a=abs(N);
    float3 P=i.uv;
    float2 st=a.y>max(a.x,a.z)?P.xz:(a.x>a.z?P.zy:P.xy);
    float kind=i.key.x;
    float2 uv=st*.94;
    if(abs(kind-2)<.25)uv*=float2(4.2,.34);
    if(abs(kind-3)<.25)uv*=float2(.32,5.5);
    half4 g=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv);
    half4 h=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*3.73+float2(.231,.71));
    half4 stain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,st*.37+P.zx*.09);
    half3 base=i.tint.rgb;
    half grain=(g.r-.5)*.094+(g.g-.5)*.075+(h.b-.5)*.044+(stain.b-.5)*.077;
    grain+=.048*(h.r-.5)+.019*(h.g-.5);
    half wet=0;
    if(kind>1.5&&kind<3.5){
        grain+=.066*(g.b-.5)+.016*sin(40*g.b+7*g.a);
    }else if(kind<1.5){
        grain*=kind<.5?.84:.66;
        wet=.24*stain.g;
    }else if(kind<4.5){
        grain*=.43;
        grain-=.065*saturate((stain.b-.72)*9);
    }else if(kind<5.5){
        grain*=1.15;
        grain+=.078*smoothstep(.82,.98,g.a+.15*h.g);
        wet=.58;
    }
    base=saturate(base+grain);
    half edge=saturate((.31-P.y)*3.25);
    half moss=saturate((edge*.57+g.g*.49+stain.b*.66+h.r*.17-1.254)*5)*i.key.y;
    base=lerp(base,lerp(half3(.19,.22,.114),half3(.42,.47,.23),g.b)*lerp(half3(1,.94,.9),half3(.84,1.06,.89),_June),moss);
    base*=1-edge*i.key.y*.125;
    #ifndef UNITY_COLORSPACE_GAMMA
        base=SRGBToLinear(base);
    #endif
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 coord=ComputeScreenPos(TransformWorldToHClip(i.w));
    #else
        float4 coord=TransformWorldToShadowCoord(i.w);
    #endif
    Light L=GetMainLight(coord);
    half3 diffuse=SampleSH(N);
    // Contact tone is local to the limewash and modulated by the return of the cap.
    float2 wall=P.xy-float2(2.46,.984);
    half shade=saturate((abs(wall.x)-1.12)*6.0)+saturate((abs(wall.y)-.459)*5.);
    if(kind>3.5&&kind<4.5&&abs(P.z-7.916)<.16)base*=1-.17*saturate(shade);
    if(kind>5.5){
      half bloom=saturate(1-abs(_Phase-.946)*16);
      base*=1+.57*bloom;
    }
    half3 sun=L.color*L.distanceAttenuation*L.shadowAttenuation;
    half3 H=SafeNormalize(V+L.direction);
    half spec=wet*pow(saturate(dot(N,H)),28)*.115;
    half3 color=base*(diffuse+sun*saturate(dot(N,L.direction)))+sun*spec;
    return half4(MixFog(color,i.key.z),1);
  }
  half4 depth(OUT i):SV_Target{return 0;}
  half4 normals(OUT i):SV_Target{
    half3 N=normalize(i.n);
    return half4(N*(dot(N,GetWorldSpaceNormalizeViewDir(i.w))<0?-1:1),0);
  }
  ENDHLSL
  Pass{
    Name "Stone"
    Tags {"LightMode"="UniversalForward"}
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex vert
    #pragma fragment lit
    #pragma multi_compile_fog
    #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
    #pragma multi_compile_fragment _ _SHADOWS_SOFT
    ENDHLSL
  }
  Pass{
    Name "ShadowCaster"
    Tags {"LightMode"="ShadowCaster"}
    ColorMask 0
    HLSLPROGRAM
    #pragma vertex castVert
    #pragma fragment depth
    #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
    ENDHLSL
  }
  Pass{
    Name "DepthOnly"
    Tags {"LightMode"="DepthOnly"}
    ColorMask R
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment depth
    ENDHLSL
  }
  Pass{
    Name "DepthNormals"
    Tags {"LightMode"="DepthNormals"}
    HLSLPROGRAM
    #pragma vertex vert
    #pragma fragment normals
    ENDHLSL
  }
 }
}
