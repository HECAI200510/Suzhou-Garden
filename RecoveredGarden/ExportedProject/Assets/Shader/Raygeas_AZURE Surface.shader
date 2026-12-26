// Compatibility reconstruction preserving the original material properties.
Shader "Raygeas/AZURE Surface" {
	Properties {
		[HideInInspector] _EmissionColor ("Emission Color", Vector) = (1,1,1,1)
		[HideInInspector] _AlphaCutoff ("Alpha Cutoff ", Range(0, 1)) = 0.5
		[Header(Maps)] [Space(7)] _SurfaceAlbedo ("Albedo", 2D) = "white" {}
		[Normal] _SurfaceNormal ("Normal", 2D) = "bump" {}
		_CoverageAlbedo ("Coverage Albedo", 2D) = "white" {}
		[Normal] _CoverageNormal ("Coverage Normal", 2D) = "bump" {}
		_CoverageMask ("Coverage Mask", 2D) = "white" {}
		[Header(Settings)] [Space(5)] _SurfaceColor ("Color", Vector) = (1,1,1,0)
		_SurfaceSmoothness ("Smoothness", Range(0, 1)) = 0
		[Header(Show)] [Space(5)] [Toggle(_SNOW_ON)] _SNOW ("Enable", Float) = 0
		_SnowAmount ("Amount", Range(0, 1)) = 0.5
		_SnowFade ("Fade", Range(0.1, 1)) = 0.5
		[Header(Coverage)] [Space(5)] [Toggle(_COVERAGE_ON)] _COVERAGE ("Enable", Float) = 0
		_CoverageColor ("Color", Vector) = (0,0,0,0)
		_CoverageSmoothness ("Smoothness", Range(0, 1)) = 0
		[KeywordEnum(World_Normal,Vertex_Position)] _CoverageOverlayType ("Overlay Method", Float) = 0
		_CoverageLevel ("Level", Float) = 0
		_CoverageFade ("Fade", Range(-1, 1)) = 0.5
		_CoverageContrast ("Contrast", Range(0.03, 1)) = 0.3
		_CoverageThicknessLevel ("Thickness", Range(0, 1)) = 1
		[Toggle(_BLENDNORMALS_ON)] _BlendNormals ("Blend Normals", Float) = 0
		[HideInInspector] _texcoord ("", 2D) = "white" {}
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
	}
	SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
 Cull Back
 HLSLINCLUDE
 #define GARDEN_FOLIAGE 0
 #include "GardenRecoveredFoliage.hlsl"
 ENDHLSL
 Pass {
  Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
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
 }
 Pass {
  Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
  HLSLPROGRAM
  #pragma vertex shadowVert
  #pragma fragment depthFrag
  #pragma multi_compile_instancing
  #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
  ENDHLSL
 }
 Pass {
  Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask 0
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment depthFrag
  #pragma multi_compile_instancing
  ENDHLSL
 }
 Pass {
  Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment normalFrag
  #pragma multi_compile_instancing
  ENDHLSL
 }
}
Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
