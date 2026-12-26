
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
