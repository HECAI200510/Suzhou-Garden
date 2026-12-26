// Compatibility reconstruction preserving the original material properties.
Shader "Raygeas/AZURE Vegetation" {
	Properties {
		[HideInInspector] _EmissionColor ("Emission Color", Vector) = (1,1,1,1)
		[Header(Maps)] [Space(7)] _Texture00 ("Texture", 2D) = "white" {}
		_SmoothnessTexture1 ("Smoothness", 2D) = "white" {}
		_SnowMask ("Snow Mask", 2D) = "white" {}
		_Tiling ("Tiling", Float) = 1
		_SnowTiling ("Snow Tiling", Float) = 1
		[Header(Settings)] [Space(5)] _Color1 ("Main Color", Vector) = (1,1,1,0)
		_AlphaCutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
		_Smoothness ("Smoothness", Range(0, 1)) = 0
		[Header(Second Color Settings)] [Space(5)] [Toggle(_COLOR2ENABLE_ON)] _Color2Enable ("Enable", Float) = 0
		_Color2 ("Second Color", Vector) = (0,0,0,0)
		[KeywordEnum(Vertex_Position_Based,UV_Based)] _Color2OverlayType ("Overlay Method", Float) = 0
		_Color2Level ("Level", Float) = 0
		_Color2Fade ("Fade", Range(-1, 1)) = 0.5
		[Header(Show Settings)] [Space(5)] [Toggle(_SNOW_ON)] _SNOW ("Enable", Float) = 0
		[KeywordEnum(World_Normal_Based,UV_Based)] _SnowOverlayType ("Overlay Method", Float) = 0
		_SnowAmount ("Amount", Range(0, 1)) = 0.5
		_SnowFade ("Fade", Range(0, 1)) = 0.3
		[Header(Wind Settings)] [Space(5)] [Toggle(_WIND_ON)] _WIND ("Enable", Float) = 1
		_WindForce ("Force", Range(0, 1)) = 0.3
		_WindWavesScale ("Waves Scale", Range(0, 1)) = 0.25
		_WindSpeed ("Speed", Range(0, 1)) = 0.5
		[Toggle(_FIXTHEBASEOFFOLIAGE_ON)] _Fixthebaseoffoliage ("Anchor the foliage base", Float) = 0
		[Header(Lighting Settings)] [Space(5)] _DirectLightOffset ("Direct Light Offset", Range(0, 1)) = 0
		_DirectLightInt ("Direct Light Int", Range(1, 10)) = 1
		_IndirectLightInt ("Indirect Light Int", Range(1, 10)) = 1
		_TranslucencyInt ("Translucency Int", Range(0, 100)) = 1
		[HideInInspector] _texcoord ("", 2D) = "white" {}
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
	}
	SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
 Cull Off
 HLSLINCLUDE
 #define GARDEN_FOLIAGE 1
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
