Shader "Garden/After rain sky"
{
 Properties {
  _Tex("Clouds",Cube)="grey"{}
  _Rotation("East",Float)=0
  _Autumn("Season",Range(0,1))=0
  _ToSun("Direction to sun",Vector)=(-.593,.602,.534,0)
 }
 SubShader {
  Tags{"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURECUBE(_Tex); SAMPLER(sampler_Tex);
   CBUFFER_START(UnityPerMaterial)
   float4 _ToSun;
   float _Autumn, _Rotation;
   CBUFFER_END
   struct V{float4 pos:POSITION;};
   struct P{float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
   P vert(V i){P o;o.pos=TransformObjectToHClip(i.pos.xyz);o.dir=i.pos.xyz;return o;}
   half4 frag(P i):SV_Target{
    float3 d=normalize(i.dir);
    half3 src=SAMPLE_TEXTURECUBE(_Tex,sampler_Tex,d).rgb;
    half late=_Autumn;
    half h=saturate(d.y);
    float mu=saturate(dot(d,normalize(_ToSun.xyz)));
    half haze=pow(1.0h-h,6.0h);
    half3 horizon=lerp(half3(.535,.733,.828),half3(.864,.663,.448),late);
    half3 air=lerp(half3(.188,.469,.733),half3(.274,.371,.510),late);
    half3 zenith=lerp(half3(.049,.189,.351),half3(.110,.164,.254),late);
    half3 color=lerp(lerp(air,zenith,smoothstep(.04h,1.0h,h)),horizon,haze);
    // Existing cubemaps only supply the variable cloud cover. No extra sky texture.
    half cloud=smoothstep(.13h,.91h,src.r)*smoothstep(.0h,.135h,h);
    half3 silver=lerp(half3(1.08,1.055,.968),half3(1.04,.793,.570),late);
    color=lerp(color,silver,cloud*lerp(.75h,.49h,late));
    half3 sun=lerp(half3(1.00,.788,.478),half3(1.0,.564,.239),late);
    float glow=.26*pow(mu,11.0)+.73*pow(mu,93.0);
    color+=sun*(glow+4.3*smoothstep(.99983,.99996,mu));
    return half4(color,1);
   }
   ENDHLSL
  }
 }
}
