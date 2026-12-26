Shader "Garden/Grass Ground"
{
 Properties {
  _BaseMap("Grass albedo",2D)="white"{}
  _BumpMap("Grass normal",2D)="bump"{}
  _BaseColor("Tint",Color)=(1,1,1,1)
  _TileMeters("Tile width in world meters",Float)=1.4
  _Saturation("Saturation",Range(0,1))=.7
  _DetailContrast("Detail contrast",Range(0,1))=.82
  _NormalStrength("Normal strength",Range(0,1))=.18
  _Smoothness("Smoothness",Range(0,1))=.05
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
  TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
  CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST; half4 _BaseColor;
   float _TileMeters,_Saturation,_DetailContrast,_NormalStrength,_Smoothness;
  CBUFFER_END
  float3 _LightDirection,_LightPosition;
  struct A {float4 positionOS:POSITION;half3 normalOS:NORMAL;float2 uvLM:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;DECLARE_LIGHTMAP_OR_SH(lightmapUV,vertexSH,2);half fog:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
  V vert(A v) {
   V o=(V)0; UNITY_SETUP_INSTANCE_ID(v);UNITY_TRANSFER_INSTANCE_ID(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
   o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(v.normalOS);
   OUTPUT_LIGHTMAP_UV(v.uvLM,unity_LightmapST,o.lightmapUV);OUTPUT_SH(o.normalWS,o.vertexSH);o.fog=ComputeFogFactor(o.positionCS.z);return o;
  }
  half4 frag(V i):SV_Target {
   UNITY_SETUP_INSTANCE_ID(i);
   float2 uv=i.positionWS.xz/max(_TileMeters,.01);
   half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
   half luminance=dot(albedo,half3(.2126,.7152,.0722));
   albedo=lerp(luminance.xxx,albedo,_Saturation);
   albedo=lerp(half3(.22,.245,.12),albedo,_DetailContrast)*_BaseColor.rgb;
   float macro=sin(i.positionWS.x*.27+sin(i.positionWS.z*.16))*sin(i.positionWS.z*.31+i.positionWS.x*.08);
   albedo*=1+macro*.065;
   half3 sampled=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
   half3 normal=normalize(i.normalWS+half3(sampled.x,0,sampled.y)*_NormalStrength);
   InputData data=(InputData)0;data.positionWS=i.positionWS;data.normalWS=normal;data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
   data.shadowCoord=TransformWorldToShadowCoord(i.positionWS);data.fogCoord=i.fog;data.vertexLighting=VertexLighting(i.positionWS,normal);
   data.bakedGI=SAMPLE_GI(i.lightmapUV,i.vertexSH,normal);data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);data.shadowMask=half4(1,1,1,1);
   SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.normalTS=half3(0,0,1);surface.alpha=1;surface.occlusion=1;surface.smoothness=_Smoothness;
   half4 color=UniversalFragmentPBR(data,surface);color.rgb=MixFog(color.rgb,i.fog);return color;
  }
  V shadowVert(A v) {
   V o=vert(v);
   #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 direction=normalize(_LightPosition-o.positionWS);
   #else
    float3 direction=_LightDirection;
   #endif
   o.positionCS=TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,direction));
   #if UNITY_REVERSED_Z
    o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
   #else
    o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
   #endif
   return o;
  }
  half4 depthFrag(V i):SV_Target {return 0;}
  half4 normalFrag(V i):SV_Target {return half4(normalize(i.normalWS),0);}
  ENDHLSL
  Pass {
   Name "ForwardLit" Tags{"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _FORWARD_PLUS
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ LIGHTMAP_ON
   #pragma multi_compile _ DIRLIGHTMAP_COMBINED
   #pragma multi_compile_fog
   ENDHLSL
  }
  Pass {
   Name "ShadowCaster" Tags{"LightMode"="ShadowCaster"} ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex shadowVert
   #pragma fragment depthFrag
   #pragma multi_compile_instancing
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   ENDHLSL
  }
  Pass {
   Name "DepthOnly" Tags{"LightMode"="DepthOnly"} ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment depthFrag
   #pragma multi_compile_instancing
   ENDHLSL
  }
  Pass {
   Name "DepthNormals" Tags{"LightMode"="DepthNormals"} ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment normalFrag
   #pragma multi_compile_instancing
   ENDHLSL
  }
 }
}
