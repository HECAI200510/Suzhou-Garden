// Compatibility reconstruction; original properties and blend/depth state retained.
Shader "Custom/WaterShader"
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
