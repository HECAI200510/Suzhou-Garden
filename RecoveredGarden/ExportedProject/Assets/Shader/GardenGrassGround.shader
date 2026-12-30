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
  // Set by the existing level0 botany rig. The atlas is linear, bilinear and clamped.
  TEXTURE2D(_GardenHabitat09); SAMPLER(sampler_GardenHabitat09);
  float _GardenTurfSeason,_GardenHabitatReady09;
  TEXTURE2D(_GardenPatch09); SAMPLER(sampler_GardenPatch09);
  half3 groundNormal(float2 uv,float2 crossUV,half3 baseN,half weight,half strength)
  {
    half2 slope=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv)).xy;
    #if !defined(SHADER_API_MOBILE)
      half2 b=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,crossUV)).xy;
      slope=lerp(slope,half2(.8h*b.x+.6h*b.y,-.6h*b.x+.8h*b.y),weight);
    #endif
    half3 gradient=half3(slope.x,0,slope.y);
    return normalize(baseN+(gradient-baseN*dot(baseN,gradient))*strength);
  }
  half4 frag(V i):SV_Target {
   UNITY_SETUP_INSTANCE_ID(i);
   float3 world=i.positionWS;
   half3 baseN=normalize(i.normalWS);
   float2 p=world.xz;
   half4 site=SAMPLE_TEXTURE2D(_GardenHabitat09,sampler_GardenHabitat09,(p+float2(24,144))/float2(40,160))*_GardenHabitatReady09;
   float2 patchUV=float2(.044*p.x-.033*p.y,.033*p.x+.044*p.y);
   half4 patchNoise=SAMPLE_TEXTURE2D(_GardenPatch09,sampler_GardenPatch09,patchUV);
   patchNoise=lerp(.5h,patchNoise,_GardenHabitatReady09);
   // Two independent height shears keep steep cuts from stretching both layers
   // in the same direction. Only the albedo and normals bend, never the foot map.
   float2 bent=p+.124*(patchNoise.ba-.5h);
   float scale=rcp(max(.01,_TileMeters));
   float2 uv=(bent+world.y*float2(.62,-.79))*scale;
   float2 q=(p-.11*(patchNoise.ab-.5h)+world.y*float2(.79,.62))*scale;
   float2 crossUV=float2(.8*q.x-.6*q.y,.6*q.x+.8*q.y)*.667+float2(1.57,-.31);
   half3 a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
   half3 b=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,crossUV).rgb;
   half fleck=saturate(patchNoise.g+1.55h*(a.g-b.g));
   half bed=saturate(.83h*patchNoise.r+.54h*fleck+.22h*patchNoise.a-.295h);
   float3 face=cross(ddy(world),ddx(world));
   half3 fn=face*rsqrt(max(dot(face,face),1e-18));
   half bank=1-smoothstep(.35h,.83h,min(abs(fn.y),baseN.y));
   half2 coverage=abs(half2(dot(fn,half3(-.62h,1,.79h)),dot(fn,half3(-.79h,1,-.62h))));
   half weight=lerp(.1h+.8h*smoothstep(.18h,.85h,bed),saturate(.5h+.74h*(coverage.y-coverage.x)),bank);
   half3 straw=lerp(a,b,weight);
   half value=dot(straw,half3(.2126h,.7152h,.0722h));
   half fade=saturate(.43h+fleck*.77h+.25h*patchNoise.b);
   half wear=site.r*fade;
   half wall=site.a*fade;
   half shelter=saturate(site.g+.52h*wall);
   half water=site.b*(1-smoothstep(.44,1.9,world.y));
   half damp=saturate(.92h*water+.55h*wall+.28h*site.g+.19h*(1-bed));
   half moss=saturate(damp*.71h+shelter*.57h);
   half contact=saturate((max(site.a,site.g*.76h)-.19h)*1.43h);
   half grit=saturate(.77h-1.2h*fleck+1.34h*(a.r-b.g));
   half soil=saturate(wear*(.77h+.73h*grit)+bank*.96h+grit*(.28h+contact*.48h));
   half lightness=lerp(.15h,.037h+.82h*value,_DetailContrast);
   half3 shoot=lerp(half3(.27h,.76h,.43h),half3(.92h,1.31h,.36h),bed);
   half3 autumn=lerp(half3(.65h,.69h,.40h),half3(1.45h,1.13h,.53h),bed);
   half3 pigment=lerp(autumn,shoot,_GardenTurfSeason);
   pigment=lerp(pigment,half3(.32h,.68h,.36h),moss*(.58h+.36h*fleck));
   pigment=lerp(pigment,half3(1.08h,.79h,.51h),soil);
   half3 base=lightness*lerp(half3(1,1,1),pigment,saturate(_Saturation+.21h));
   half3 albedo=max(.006h,base+.18h*(straw-value.xxx))*_BaseColor.rgb;
   albedo*=1-.062h*damp-.075h*shelter-.36h*contact;
   // Bring back the value of the thatch under the gallery eaves. Keep shadow
   // attenuation entirely in the URP light response, with no emission.
   albedo*=1+.13h*(1-_GardenTurfSeason)+.045h*shelter;
   float3 delta=_WorldSpaceCameraPos.xyz-world;
   half nearView=saturate(1.-dot(delta,delta)*.005);
   half rough=saturate((1-_Smoothness)-.21h*damp-.055h*wear+.08h*(fleck-.5h));
   half strength=(_NormalStrength+.15h*nearView)*(1-.45h*wear-.18h*damp);
   half3 normal=groundNormal(uv,crossUV,baseN,weight,strength);
   InputData data=(InputData)0;data.positionWS=world;data.normalWS=normal;data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(world);
   #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
     data.shadowCoord=ComputeScreenPos(TransformWorldToHClip(world));
   #else
     data.shadowCoord=TransformWorldToShadowCoord(world);
   #endif
   data.fogCoord=i.fog;data.vertexLighting=VertexLighting(world,normal);
   data.bakedGI=SAMPLE_GI(i.lightmapUV,i.vertexSH,normal);data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
   data.shadowMask=SAMPLE_SHADOWMASK(i.lightmapUV);
   SurfaceData surface=(SurfaceData)0;surface.albedo=albedo;surface.normalTS=half3(0,0,1);
   surface.alpha=1;surface.occlusion=1-.22h*wall-.13h*site.g;surface.smoothness=1-rough;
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
