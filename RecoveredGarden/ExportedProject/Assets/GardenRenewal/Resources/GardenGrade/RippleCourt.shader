Shader "Garden/RippleCourt"
{
 Properties
 {
   _Ripple("Wave tangent XY",2D)="gray"{}
   _Mirror("Reflected light",2D)="black"{}
   _Bank("Water distance to bank",2D)="white"{}
   _HasReflection("Use mirror",float)=0
   _JoinY("Shared waterline",float)=.37
   _Summer("Early summer",float)=0
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent"}
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   Cull Back ZWrite On Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Ripple); SAMPLER(sampler_Ripple);
   TEXTURE2D(_Mirror); SAMPLER(sampler_Mirror);
   TEXTURE2D(_Bank); SAMPLER(sampler_Bank);
   CBUFFER_START(UnityPerMaterial)
   float4x4 _PondVP;
   float _JoinY;
   half _HasReflection, _Summer;
   CBUFFER_END
   struct In {float4 vertex:POSITION; float3 normal:NORMAL;};
   struct Out {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float4 mirror:TEXCOORD1;half fog:TEXCOORD2;float4 uv:TEXCOORD3;};
   Out vert(In v)
   {
     Out o;
     float3 p=TransformObjectToWorld(v.vertex.xyz);
     // The two rotated cube ends meet obliquely at z=-42. Match the shared
     // top edge in the vertex stage, leaving both actual lake volumes intact.
     if (abs(p.z+42.04)<.28)
     {
       p.z=-42.04;
       if (abs(p.y-_JoinY)<.16) p.y=_JoinY;
     }
     o.world=p;
     o.pos=TransformWorldToHClip(p);
     o.mirror=mul(_PondVP,float4(p,1));
     o.fog=ComputeFogFactor(o.pos.z);
     float2 q=p.xz;
     o.uv=float4(q*float2(.18,.38), q.x*.28+q.y*.094,q.y*.26-q.x*.13)
          +frac(float4(.008,-.015,-.012,.007)*_Time.y);
     return o;
   }
   half4 frag(Out i):SV_Target
   {
     half bank=SAMPLE_TEXTURE2D(_Bank,sampler_Bank,(i.world.xz+float2(29,108))*float2(1./48.,1./108.)).r;
     half2 a=SAMPLE_TEXTURE2D(_Ripple,sampler_Ripple,i.uv.xy).rg-.502h;
     half2 b=SAMPLE_TEXTURE2D(_Ripple,sampler_Ripple,i.uv.zw).gr-.502h;
     half dist=bank*bank*7.h;
     half edge=1.h-smoothstep(.01h,.52h,dist);
     half2 wave=(a*1.10h+b*.76h)*(1.h-.50h*edge);
     half3 V=GetWorldSpaceNormalizeViewDir(i.world);
     half3 N=normalize(half3(wave.x,1.h,wave.y));
     half rim=1.h-saturate(dot(V,N));
     half f2=rim*rim;
     half fres=f2*f2*rim;
     Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
     half3 H=SafeNormalize(V+sun.direction);
     half lobe=saturate(dot(H,N));
     half peak=lobe*lobe; peak*=peak; peak*=peak; peak*=peak;
     half gloss=peak*peak; gloss*=gloss; gloss*=gloss;
     float2 st=.5+.5*i.mirror.xy/max(i.mirror.w,.0001);
     #if UNITY_UV_STARTS_AT_TOP
       st.y=1-st.y;
     #endif
     // Stable pillar silhouettes, slightly broken horizontally across the ripples.
     st+=wave*float2(.056,.028)*lerp(1.h,.62h,rim);
     // Overscan holds real scene colour beyond all four screen edges.
     half valid=_HasReflection*step(.001,i.mirror.w);
     half3 mirror=SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,clamp(st,.003,.997)).rgb;
     half3 veil=lerp(half3(.095,.132,.105),half3(.065,.18,.17),_Summer);
     half3 sky=lerp(veil,half3(.34,.47,.49),saturate(f2+wave.y*.76h));
     half3 reflected=lerp(sky,mirror,valid);
     half3 pool=lerp(half3(.044,.076,.063),half3(.014,.103,.093),_Summer);
     half3 shallows=lerp(half3(.130,.116,.077),half3(.090,.215,.144),_Summer);
     half3 dye=lerp(shallows,pool,smoothstep(.18h,4.4h,dist+wave.x*.55h));
     dye*=lerp(.67h,1.h,sun.shadowAttenuation)*(1.h+.56h*a.y+.37h*b.x);
     half blend=.21h+.19h*rim+.40h*fres;
     half3 water=lerp(dye,reflected*half3(.78,.92,.87),blend);
     water+=sun.color*sun.shadowAttenuation*(gloss*.54h+peak*.017h);
     // Break up highlights along shaded, quieter shallows.
     water*=1.h-edge*(.41h+.055h*a.x);
     return half4(MixFog(water,i.fog),saturate(.82h+.13h*rim+.048h*bank-.085h*edge));
   }
   ENDHLSL
  }
 }
}
