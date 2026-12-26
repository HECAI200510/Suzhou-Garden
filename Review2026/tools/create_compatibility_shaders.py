"""Rebuild four unavailable shader implementations while keeping exported GUIDs and properties.
Window stencil state comes from the original player. Water/foliage shading is a compatibility
implementation, not recovered original shader source; compare rendered appearance before delivery.
"""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[2]
shaders=root/'RecoveredGarden/ExportedProject/Assets/Shader'

window=r'''Shader "Custom/WindowMask"
{
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-1" "RenderType"="Opaque" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   ColorMask 0 ZWrite Off ZTest LEqual Cull Back
   Stencil { Ref 1 Comp Always Pass Replace }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A { float4 positionOS:POSITION; };
   struct V { float4 positionCS:SV_POSITION; };
   V vert(A v) { V o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); return o; }
   half4 frag(V i):SV_Target { return 0; }
   ENDHLSL
  }
 }
}
'''
water=r'''Shader "Custom/WaterShader"
{
 Properties {
  _BaseMap ("Base Map",2D)="white" {}
  _Alpha ("Alpha",Range(0,1))=0.7
  _WaveSpeed ("Wave Speed",Float)=1
  _WaveHeight ("Wave Height",Float)=0.1
  _Specular ("Specular",Float)=0.8
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
  Pass {
   Tags { "LightMode"="UniversalForward" }
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST;
   float _Alpha, _WaveSpeed, _WaveHeight, _Specular;
   CBUFFER_END
   struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
   struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float2 uv:TEXCOORD1; half3 normalWS:TEXCOORD2; half fog:TEXCOORD3; };
   V vert(A v) {
    V o;
    float phase=(v.positionOS.x+v.positionOS.z)*1.4+_Time.y*_WaveSpeed;
    v.positionOS.y+=sin(phase)*_WaveHeight;
    o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.positionWS);
    float slope=cos(phase)*_WaveHeight*1.4;
    o.normalWS=TransformObjectToWorldNormal(normalize(float3(-slope,1,-slope)));
    o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
    o.fog=ComputeFogFactor(o.positionCS.z);
    return o;
   }
   half4 frag(V i):SV_Target {
    half4 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
    half3 normal=normalize(i.normalWS);
    Light light=GetMainLight();
    half3 halfway=normalize(light.direction+GetWorldSpaceNormalizeViewDir(i.positionWS));
    half shine=pow(saturate(dot(normal,halfway)),64)*_Specular;
    half3 color=base.rgb*(0.55+0.45*saturate(dot(normal,light.direction)))+shine*light.color;
    return half4(MixFog(color,i.fog),base.a*_Alpha);
   }
   ENDHLSL
  }
 }
}
'''
(shaders/'Custom_WindowMask.shader').write_text('// Restored original stencil/depth state.\n'+window,encoding='utf-8')
(shaders/'Custom_WaterShader.shader').write_text('// Compatibility reconstruction; original properties and blend/depth state retained.\n'+water,encoding='utf-8')

common=r'''
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_SurfaceAlbedo); SAMPLER(sampler_SurfaceAlbedo);
 TEXTURE2D(_SurfaceNormal); SAMPLER(sampler_SurfaceNormal);
 TEXTURE2D(_CoverageAlbedo); SAMPLER(sampler_CoverageAlbedo);
 TEXTURE2D(_CoverageMask); SAMPLER(sampler_CoverageMask);
 TEXTURE2D(_Texture00); SAMPLER(sampler_Texture00);
 CBUFFER_START(UnityPerMaterial)
 float4 _SurfaceAlbedo_ST, _Texture00_ST;
 half4 _SurfaceColor, _CoverageColor, _Color1, _Color2;
 float _SurfaceSmoothness, _COVERAGE, _CoverageLevel, _CoverageFade, _CoverageOverlayType;
 float _Tiling, _AlphaCutoff, _Smoothness, _Color2Enable, _Color2Level, _Color2Fade, _Color2OverlayType;
 float _WIND, _WindForce, _WindWavesScale, _WindSpeed, _Fixthebaseoffoliage;
 CBUFFER_END
 float3 _LightDirection, _LightPosition;
 struct A { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 tangentOS:TANGENT; float2 uv:TEXCOORD0; float2 uvLM:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct V {
  float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float2 uv:TEXCOORD1;
  half3 normalWS:TEXCOORD2; half4 tangentWS:TEXCOORD3;
  DECLARE_LIGHTMAP_OR_SH(lightmapUV,vertexSH,4);
  half fog:TEXCOORD5; float height:TEXCOORD6;
  UNITY_VERTEX_INPUT_INSTANCE_ID
  UNITY_VERTEX_OUTPUT_STEREO
 };
 V vert(A v) {
  V o=(V)0;
  UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  o.height=v.positionOS.y;
  #if GARDEN_FOLIAGE
   float3 world=TransformObjectToWorld(v.positionOS.xyz);
   float phase=dot(world.xz,float2(0.83,0.57))*max(_WindWavesScale,0.05)*3+_Time.y*_WindSpeed*3;
   float anchor=lerp(1,saturate(v.uv.y),saturate(_Fixthebaseoffoliage));
   v.positionOS.xz+=float2(sin(phase),cos(phase*0.7))*_WindForce*_WIND*0.12*anchor;
  #endif
  o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
  o.positionCS=TransformWorldToHClip(o.positionWS);
  VertexNormalInputs n=GetVertexNormalInputs(v.normalOS,v.tangentOS);
  o.normalWS=n.normalWS; o.tangentWS=half4(n.tangentWS,v.tangentOS.w*GetOddNegativeScale());
  o.uv=v.uv;
  OUTPUT_LIGHTMAP_UV(v.uvLM,unity_LightmapST,o.lightmapUV);
  OUTPUT_SH(o.normalWS,o.vertexSH);
  o.fog=ComputeFogFactor(o.positionCS.z);
  return o;
 }
 half4 baseColor(V i) {
  #if GARDEN_FOLIAGE
   half4 tex=SAMPLE_TEXTURE2D(_Texture00,sampler_Texture00,i.uv*_Tiling*_Texture00_ST.xy+_Texture00_ST.zw);
   clip(tex.a-_AlphaCutoff);
   float coord=lerp(i.height,i.uv.y,saturate(_Color2OverlayType));
   float fade=max(abs(_Color2Fade),0.01);
   float mix=smoothstep(_Color2Level-fade,_Color2Level+fade,coord)*_Color2Enable;
   return half4(tex.rgb*lerp(_Color1.rgb,_Color2.rgb,mix),1);
  #else
   float2 uv=i.uv*_SurfaceAlbedo_ST.xy+_SurfaceAlbedo_ST.zw;
   half3 color=SAMPLE_TEXTURE2D(_SurfaceAlbedo,sampler_SurfaceAlbedo,uv).rgb*_SurfaceColor.rgb;
   half mask=SAMPLE_TEXTURE2D(_CoverageMask,sampler_CoverageMask,uv).r;
   float coord=lerp(normalize(i.normalWS).y,i.height,saturate(_CoverageOverlayType));
   float fade=max(abs(_CoverageFade),0.01);
   float coverage=smoothstep(_CoverageLevel-fade,_CoverageLevel+fade,coord)*mask*_COVERAGE;
   half3 over=SAMPLE_TEXTURE2D(_CoverageAlbedo,sampler_CoverageAlbedo,uv).rgb*_CoverageColor.rgb;
   return half4(lerp(color,over,saturate(coverage)),1);
  #endif
 }
 half4 frag(V i):SV_Target {
  UNITY_SETUP_INSTANCE_ID(i);
  half4 color=baseColor(i);
  half3 normal=normalize(i.normalWS);
  #if !GARDEN_FOLIAGE
   half3 nts=UnpackNormal(SAMPLE_TEXTURE2D(_SurfaceNormal,sampler_SurfaceNormal,i.uv*_SurfaceAlbedo_ST.xy+_SurfaceAlbedo_ST.zw));
   normal=normalize(TransformTangentToWorld(nts,half3x3(normalize(i.tangentWS.xyz),cross(normal,i.tangentWS.xyz)*i.tangentWS.w,normal)));
  #endif
  InputData data=(InputData)0;
  data.positionWS=i.positionWS; data.normalWS=normal; data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
  data.shadowCoord=TransformWorldToShadowCoord(i.positionWS); data.fogCoord=i.fog;
  data.vertexLighting=VertexLighting(i.positionWS,normal);
  data.bakedGI=SAMPLE_GI(i.lightmapUV,i.vertexSH,normal);
  data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS); data.shadowMask=half4(1,1,1,1);
  SurfaceData surface=(SurfaceData)0; surface.albedo=color.rgb; surface.alpha=1; surface.occlusion=1;
  surface.smoothness=GARDEN_FOLIAGE ? _Smoothness : _SurfaceSmoothness;
  surface.normalTS=half3(0,0,1);
  half4 result=UniversalFragmentPBR(data,surface); result.rgb=MixFog(result.rgb,i.fog); return result;
 }
 V shadowVert(A v) {
  V o=vert(v);
  #if _CASTING_PUNCTUAL_LIGHT_SHADOW
   float3 lightDirection=normalize(_LightPosition-o.positionWS);
  #else
   float3 lightDirection=_LightDirection;
  #endif
  o.positionCS=TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,lightDirection));
  #if UNITY_REVERSED_Z
   o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
  #else
   o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
  #endif
  return o;
 }
 half4 depthFrag(V i):SV_Target { baseColor(i); return 0; }
 half4 normalFrag(V i):SV_Target { baseColor(i); return half4(normalize(i.normalWS),0); }
'''
(shaders/'GardenRecoveredFoliage.hlsl').write_text(common,encoding='utf-8')
for filename, foliage in [('Raygeas_AZURE Surface.shader',0),('Raygeas_AZURE Vegetation.shader',1)]:
    original=(root/'Review2026/recovery-backups/render-repair-20260925/Assets/Shader'/filename).read_text(encoding='utf-8-sig')
    prefix=original.split('//DummyShaderTextExporter')[0]
    prefix=re.sub(r'\[(?:ASEBegin|ASEEnd|SingleLineTexture)\]\s*','',prefix)
    tags='"Queue"="AlphaTest" "RenderType"="TransparentCutout"' if foliage else '"Queue"="Geometry" "RenderType"="Opaque"'
    cull='Off' if foliage else 'Back'
    body=f'''SubShader {{
 Tags {{ "RenderPipeline"="UniversalPipeline" {tags} }}
 Cull {cull}
 HLSLINCLUDE
 #define GARDEN_FOLIAGE {foliage}
 #include "GardenRecoveredFoliage.hlsl"
 ENDHLSL
 Pass {{
  Name "ForwardLit" Tags {{ "LightMode"="UniversalForward" }}
  HLSLPROGRAM
  #pragma target 3.0
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_instancing
  #pragma multi_compile _ LIGHTMAP_ON
  #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
  #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
  #pragma multi_compile _ _FORWARD_PLUS
  #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
  #pragma multi_compile_fragment _ _SHADOWS_SOFT
  #pragma multi_compile_fog
  ENDHLSL
 }}
 Pass {{
  Name "ShadowCaster" Tags {{ "LightMode"="ShadowCaster" }} ZWrite On ColorMask 0
  HLSLPROGRAM
  #pragma vertex shadowVert
  #pragma fragment depthFrag
  #pragma multi_compile_instancing
  #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
  ENDHLSL
 }}
 Pass {{
  Name "DepthOnly" Tags {{ "LightMode"="DepthOnly" }} ZWrite On ColorMask 0
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment depthFrag
  #pragma multi_compile_instancing
  ENDHLSL
 }}
 Pass {{
  Name "DepthNormals" Tags {{ "LightMode"="DepthNormals" }} ZWrite On
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment normalFrag
  #pragma multi_compile_instancing
  ENDHLSL
 }}
}}
Fallback "Hidden/Universal Render Pipeline/FallbackError"
}}
'''
    (shaders/filename).write_text('// Compatibility reconstruction preserving the original material properties.\n'+prefix+body,encoding='utf-8')
print('Wrote 4 compatibility shaders and their shared URP include.')
