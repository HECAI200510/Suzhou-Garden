// Restored original stencil/depth state.
Shader "Custom/WindowMask"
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
