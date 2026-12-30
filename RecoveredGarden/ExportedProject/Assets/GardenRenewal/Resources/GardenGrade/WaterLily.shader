Shader "Garden/Silk pad"{
 Properties {
 _Tint("Sage",Color)=(.28,.5,.26,1)
 [HideInInspector]_Cull("Cull",Float)=0
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass{
 Tags{"LightMode"="UniversalForwardOnly"}
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;
 CBUFFER_END
 struct V{float4 pos:POSITION;float3 norm:NORMAL;};
 struct P{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half f:TEXCOORD2;};
 P vert(V i){P o;o.w=TransformObjectToWorld(i.pos.xyz);o.n=TransformObjectToWorldNormal(i.norm);
 o.p=TransformWorldToHClip(o.w);o.f=ComputeFogFactor(o.p.z);return o;}
 half4 frag(P i):SV_Target{
 float2 uv=i.w.xz;
 half3 eye=GetWorldSpaceNormalizeViewDir(i.w);
 Light key=GetMainLight(TransformWorldToShadowCoord(i.w));
 half patches=sin(uv.x*5.1+uv.y*4.2)+.53*sin(uv.y*22-uv.x*16);
 float grain=sin(dot(uv,float2(53.4,-28.1))+4*patches);
 half3 n=normalize(half3(.13*grain,.95,.1*patches)+i.n*.13);
 half3 base=_Tint.rgb*(.86h+.11h*patches+.057h*grain);
 half3 lit=base*(.56h+key.color*key.shadowAttenuation*(.28h+.69h*saturate(dot(n,key.direction))));
 lit+=half3(.13,.132,.069)*pow(saturate(dot(n,normalize(key.direction+eye))),46);
 lit+=half3(.046,.073,.035)*pow(1-saturate(dot(n,eye)),3.);
 return half4(MixFog(lit,i.f),1);
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}