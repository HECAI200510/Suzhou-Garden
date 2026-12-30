Shader "Garden/Willow Bark 09"
{
 Properties { [HideInInspector] _Cull("Cull",Float)=2 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  ZWrite On Cull Back
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  float3 _LightDirection,_LightPosition;
  struct BarkIn { float4 vertex:POSITION; half3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
  struct BarkOut {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half fog:TEXCOORD2;};
  BarkOut barkVert(BarkIn v)
  {
    UNITY_SETUP_INSTANCE_ID(v);
    BarkOut o;
    o.world=TransformObjectToWorld(v.vertex.xyz);
    o.n=TransformObjectToWorldNormal(v.normal);
    o.clip=TransformWorldToHClip(o.world);
    o.fog=ComputeFogFactor(o.clip.z);
    return o;
  }
  BarkOut barkShadow(BarkIn v)
  {
    BarkOut o=barkVert(v);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
     float3 dir=normalize(_LightPosition-o.world);
    #else
     float3 dir=_LightDirection;
    #endif
    o.clip=TransformWorldToHClip(ApplyShadowBias(o.world,o.n,dir));
    #if UNITY_REVERSED_Z
     o.clip.z=min(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w);
    #else
     o.clip.z=max(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w);
    #endif
    return o;
  }
  half4 barkFrag(BarkOut i):SV_Target
  {
    float3 p=i.world;
    // Fixed world coordinates keep the repaired and unrestored bark registered.
    // Filter fine fissures first. Long branches read as warm grey rather than stripes.
    float weave=dot(p.xz,float2(52.3,39.7));
    float band=dot(p.xz,float2(-79.2,128.6))+p.y*2.1+sin(weave+3.4*p.y)*1.15;
    half coarse=sin(weave+2.08*p.y);
    half fine=sin(band);
    half fade=1-smoothstep(.45,3.6,fwidth(band));
    half crack=smoothstep(.39h,.93h,fine)*fade;
    half base=1-smoothstep(.83h,1.54h,p.y+.065h*coarse);
    half3 pigment=lerp(half3(.126h,.089h,.061h),half3(.209h,.164h,.119h),.5h+.5h*coarse);
    pigment=lerp(pigment,half3(.061h,.067h,.034h),.66h*base);
    pigment*=1-.38h*crack;
    half3 n=normalize(i.n);
    half3 ripple=half3(-.53h,0,.85h);
    n=normalize(n+(ripple-n*dot(n,ripple))*(.115h*fade*fine));
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
     float4 shadow=ComputeScreenPos(TransformWorldToHClip(p));
    #else
     float4 shadow=TransformWorldToShadowCoord(p);
    #endif
    Light sun=GetMainLight(shadow);
    half3 ambient=max(SampleSH(n),.10h);
    half3 direct=sun.color*sun.shadowAttenuation*sun.distanceAttenuation;
    half diffuse=saturate(dot(n,sun.direction)*.78h+.16h);
    half3 rgb=pigment*(ambient*.83h+direct*diffuse*.54h);
    return half4(MixFog(rgb,i.fog),1);
  }
  half4 barkDepth(BarkOut i):SV_Target{return 0;}
  half4 barkNormals(BarkOut i):SV_Target
  {
    half3 n=normalize(i.n);
    #ifdef _GBUFFER_NORMALS_OCT
      return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
    #else
      return half4(n,0);
    #endif
  }
  ENDHLSL
  Pass
  {
   Name "Bark" Tags {"LightMode"="UniversalForwardOnly"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex barkVert
   #pragma fragment barkFrag
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fog
   ENDHLSL
  }
  Pass
  {
   Name "BarkCast" Tags {"LightMode"="ShadowCaster"} ColorMask 0
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex barkShadow
   #pragma fragment barkDepth
   #pragma multi_compile_instancing
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   ENDHLSL
  }
  Pass
  {
   Name "BarkDepth" Tags {"LightMode"="DepthOnly"} ColorMask 0
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex barkVert
   #pragma fragment barkDepth
   #pragma multi_compile_instancing
   ENDHLSL
  }
  Pass
  {
   Name "BarkNormals" Tags {"LightMode"="DepthNormalsOnly"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex barkVert
   #pragma fragment barkNormals
   #pragma multi_compile_instancing
   #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
   ENDHLSL
  }
 }
}
