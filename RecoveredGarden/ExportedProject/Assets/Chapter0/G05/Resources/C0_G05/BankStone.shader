Shader "C0_G05/BankStone"
{
 Properties
 {
   _Rock("Bedrock",2D)="gray"{}
   _Wave("Grain",2D)="gray"{}
   _Levels("C and E water heights, summer",Vector)=(-3,-3,0,0)
   [HideInInspector]_Cull("Cull",Float)=0
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Tags {"LightMode"="UniversalForwardOnly"}
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   TEXTURE2D(_Rock);SAMPLER(sampler_Rock);
   TEXTURE2D(_Wave);SAMPLER(sampler_Wave);
   CBUFFER_START(UnityPerMaterial)
   float4 _Levels;
   CBUFFER_END
   struct V {float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 tint:COLOR;};
   struct F {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half4 color:COLOR;half limestone:TEXCOORD3;};
   F vert(V i)
   {
     F o;
     o.world=TransformObjectToWorld(i.pos.xyz);
     o.n=TransformObjectToWorldNormal(i.n);
     o.pos=TransformWorldToHClip(o.world);
     o.uv=i.uv*.78+float2(.27,.19)*UNITY_MATRIX_M._m03_m23;
     o.limestone=1.h-step(.52h,i.tint.a);
     o.color=half4(SRGBToLinear(i.tint.rgb),ComputeFogFactor(o.pos.z));
     return o;
   }
   half4 frag(F i):SV_Target
   {
     half3 V=GetWorldSpaceNormalizeViewDir(i.world);
     half3 n=normalize(i.n);
     n*=dot(n,V)<0?-1.h:1.h;
     half rock=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,i.uv).g;
     half2 grit=SAMPLE_TEXTURE2D(_Wave,sampler_Wave,i.uv*.56).rg-.502h;
     half stain=grit.x*1.4h+grit.y*.82h;
     // Pitted faces retain cooler streaks above a dark sediment band.
     half2 mineral=SAMPLE_TEXTURE2D(_Wave,sampler_Wave,i.world.xz*float2(.46,.29)+float2(.034,.78)*i.world.y).gr-.502h;
     half strata=saturate((mineral.y+grit.x)*10.h+rock*.48h);
     stain+=i.limestone*(mineral.x*1.46h+.21h*strata-.12h);
     half wetLevel=lerp(_Levels.x,_Levels.y,step(i.world.z,-42.0));
     half relative=i.world.y-wetLevel+stain*.38h;
     half wet=1.h-smoothstep(.005h,.19h,relative);
     // The old high-water mark remains visible on exposed stones in autumn.
     half old=1.h-smoothstep(.015h,.094h,abs(i.world.y-.38h+stain*.64h));
     half moss=(1.h-smoothstep(.17h,.63h,i.world.y+stain))*saturate(.34h+stain*6.h+rock);
     half3 base=i.color.rgb*clamp(.58h+1.65h*rock+stain,.46h,1.28h);
     base*=lerp(half3(1,1,1),half3(.52,.66,.43),moss)*lerp(1.h,.52h,wet);
     base*=1.h-.20h*old;
     base*=1.h-saturate((.18h-i.world.y)*2.3h)*.42h;
     base*=lerp(1.h,.63h+.42h*strata+.28h*rock,i.limestone);
     base*=.76h+.24h*smoothstep(-.094h,.26h,i.world.y);
     n=normalize(n+half3(grit.x,.0h,grit.y)*(.93h+1.6h*i.limestone));
     Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
     half ndl=saturate(dot(n,sun.direction));
     half3 c=base*(.42h+max(0.h,SampleSH(n))*.30h+sun.color*sun.shadowAttenuation*ndl*.81h);
     half h=saturate(dot(n,SafeNormalize(V+sun.direction)));
     h*=h;h*=h;h*=h;h*=h;h*=h;
     c+=h*sun.color*sun.shadowAttenuation*(.007h+.049h*wet);
     return half4(MixFog(c,i.color.a),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}

