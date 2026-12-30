Shader "Garden/Handwork"
{
 Properties {
 [MainTexture]_BaseMap("Clay, fibre and glaze",2D)="white"{}
 _Relief("Normal",2D)="bump"{}
 _Finish("Occlusion Roughness Metallic",2D)="white"{}
 _Tone("Tone",Color)=(1,1,1,1)
 _Trans("Thin material",Range(0,1))=0
 _Lumen("Illumination",Range(0,1))=0
 _Cutoff("Cut",Float)=0
 [HideInInspector]_Cull("Culling",Float)=2
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 Pass {
 Name "Handwork"
 Tags { "LightMode"="UniversalForwardOnly" }
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
 TEXTURE2D(_Relief);SAMPLER(sampler_Relief);
 TEXTURE2D(_Finish);SAMPLER(sampler_Finish);
 CBUFFER_START(UnityPerMaterial)
 float4 _Tone;
 float _Trans, _Lumen;
 CBUFFER_END
 struct In {float4 v:POSITION;float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;};
 struct Out {float4 p:SV_POSITION; float3 w:TEXCOORD0;half3 n:TEXCOORD1;half4 t:TEXCOORD2;float2 uv:TEXCOORD3;half fog:TEXCOORD4;};
 Out vert(In a){
 Out o; VertexPositionInputs v=GetVertexPositionInputs(a.v.xyz);
 o.p=v.positionCS;o.w=v.positionWS;o.uv=a.uv;
 o.n=TransformObjectToWorldNormal(a.n); o.t=half4(TransformObjectToWorldDir(a.t.xyz),a.t.w*GetOddNegativeScale());
 o.fog=ComputeFogFactor(o.p.z);return o;
 }
 half4 frag(Out a, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target {
 half3 col=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,a.uv).rgb*_Tone.rgb;
 half3 nrm=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,a.uv).xyz*2-1;
 half3 finish=SAMPLE_TEXTURE2D(_Finish,sampler_Finish,a.uv).rgb;
 half3 N=normalize(a.n),T=normalize(a.t.xyz);
 half3 n=normalize(N*max(.35h,nrm.z)+.78h*(T*nrm.x+cross(N,T)*a.t.w*nrm.y))*IS_FRONT_VFACE(face,1,-1);
 half3 eye=GetWorldSpaceNormalizeViewDir(a.w);
 Light key=GetMainLight(TransformWorldToShadowCoord(a.w));
 half nl=dot(n,key.direction), shade=key.shadowAttenuation;
 half rough=clamp(finish.g,.19h,.97h),metal=saturate(finish.b);
 half ao=lerp(.63h,1.0h,finish.r);
 half3 ambient=max(SampleSH(n),half3(.09,.115,.12))*ao;
 half3 tint=lerp(half3(.038,.038,.038),col,metal);
 half3 scatter=col*_Trans*saturate(.14h-nl)*(.34h+.66h*shade);
 half3 lobe=normalize(key.direction+eye);
 half expo=lerp(86,5,rough*rough);
 half spec=pow(saturate(dot(n,lobe)),expo)*(.14h*expo+.16h)*saturate(nl);
 half3 result=col*(1-.71h*metal)*(ambient+key.color*shade*saturate(nl)*.68h)+key.color*(spec*shade*tint+scatter);
 half3 refl=GlossyEnvironmentReflection(reflect(-eye,n),a.w,rough,ao);
 result+=refl*tint*(1-rough*.61h);
 result+=_Lumen*half3(1.65,.78,.23)*saturate((col.r-.12h)*2.6h);
 return half4(MixFog(result,a.fog),1);
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}