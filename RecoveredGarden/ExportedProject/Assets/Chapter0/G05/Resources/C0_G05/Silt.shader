Shader "C0_G05/Silt"
{
 Properties
 {
   _Bank("Bank distance",2D)="white"{}
   _Tide("Relative bed depth",2D)="gray"{}
   _Clay("Clay relief",2D)="gray"{}
   _Wave("Silt",2D)="gray"{}
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+14" "RenderType"="Opaque"}
  Pass
  {
   Tags {"LightMode"="UniversalForwardOnly"}
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Offset -1,-1 Cull Off
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Bank);SAMPLER(sampler_Bank);
   TEXTURE2D(_Clay);SAMPLER(sampler_Clay);
   TEXTURE2D(_Tide);SAMPLER(sampler_Tide);
   TEXTURE2D(_Wave);SAMPLER(sampler_Wave);
   struct F { float4 pos:SV_POSITION;float3 world:TEXCOORD0;half fog:TEXCOORD1; };
   F vert(float4 p:POSITION)
   {
     F o;
     o.world=TransformObjectToWorld(p.xyz);
     o.pos=TransformWorldToHClip(o.world);
     o.fog=ComputeFogFactor(o.pos.z);
     return o;
   }
   half4 frag(F i):SV_Target
   {
     float2 q=i.world.xz;
     half bank=SAMPLE_TEXTURE2D(_Bank,sampler_Bank,(q+float2(29,108))*float2(1./48.,1./108.)).r;
     half2 s=SAMPLE_TEXTURE2D(_Wave,sampler_Wave,q*float2(.037,.064)).rg-.502h;
     // Keep the old five fetches. Vary the crack scale along the actual drainage contours.
     half run=SAMPLE_TEXTURE2D(_Tide,sampler_Tide,(q+float2(29,96)+s*.82)*float2(1./48.,1./92.)).r;
     half fine=SAMPLE_TEXTURE2D(_Clay,sampler_Clay,q*float2(.297,.347)+s*.36h+run*float2(.23,-.11)).r;
     half dust=SAMPLE_TEXTURE2D(_Wave,sampler_Wave,q*.88).g-.502h;
     half depth=saturate(run+.13h*(1.h-bank)+s.x*.44h+dust*.58h+(fine-.61h)*.21h);
     half damp=smoothstep(.30h,.78h,depth);
     half pool=smoothstep(.739h,.884h,depth);
     half strand=1.h-smoothstep(.004h,.034h,abs(depth-.584h));
     half wash=1.h-smoothstep(.002h,.019h,abs(depth-.730h));
     half clay=saturate(.31h+.45h*bank+.25h*s.y+1.8h*dust);
     half3 soil=lerp(half3(.073,.071,.052),half3(.207,.164,.115),clay);
     soil=lerp(soil,half3(.032,.039,.031),damp*.95h);
     soil+=half3(.040,.034,.021)*(strand*.65h+wash)*saturate(.73h+4.h*s.y);
     soil*=1.h+((fine-.61h)*1.04h+s.x*.64h+dust*1.65h)*(1.h-.86h*damp);
     Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
     half3 lit=soil*(.50h+sun.color*sun.shadowAttenuation*saturate(sun.direction.y)*.87h);
     half glancing=1.h-saturate(GetWorldSpaceNormalizeViewDir(i.world).y);
     half3 sheen=half3(.071,.091,.085)*(.45h+.71h*glancing*glancing+s.y*.64h+dust*.62h);
     lit=lerp(lit,sheen,pool*.62h);
     lit*=.53h+.47h*smoothstep(.04h,.52h,bank);
     return half4(MixFog(lit,i.fog),smoothstep(.004h,.124h,bank+s.x*.36h)*.99h);
   }
   ENDHLSL
  }
 }
}

