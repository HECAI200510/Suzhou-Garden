Shader "Chapter0/G07/LakeLimestone"
{
    Properties
    {
        _BaseMap("Limestone",2D)="white"{}
        _BaseColor("Tint",Color)=(1,1,1,1)
        _Cull("Faces",Float)=2
        _Cutoff("Cutoff",Float)=.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cull, _Cutoff;
            CBUFFER_END
            float _GardenTurfSeason;
            struct V { float4 clipPos:SV_POSITION; float3 p:TEXCOORD0; half3 n:TEXCOORD1; half fog:TEXCOORD2; };
            V Vert(float3 p:POSITION, half3 n:NORMAL)
            {
                V o;
                o.p=TransformObjectToWorld(p);
                o.clipPos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.fog=ComputeFogFactor(o.clipPos.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half3 n=normalize(i.n);
                half3 w=n*n;
                w*=w;
                w/=max(.001h,w.x+w.y+w.z);
                // Break up tiling on the tall cliff and let the finer grain continue
                // through joints between the old base rock and the new crown.
                float3 p=i.p*.425;
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.zy).rgb*w.x
                           + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz).rgb*w.y
                           + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xy).rgb*w.z;
                half grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz*.34+p.y*float2(.31,.08)).g;
                half tooth=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,
                    float2(p.x*1.26-p.z*1.49,p.y*2.2+p.x*.84+p.z*.77)).r;
                albedo *= clamp(.76h+tooth*1.24h,.77h,1.24h);
                half moss=smoothstep(.135h,.315h,grain+.068h*tooth)*saturate(.39h+n.y*.76h);
                half3 green=lerp(half3(.56h,.60h,.40h),half3(.42h,.75h,.37h),saturate(_GardenTurfSeason));
                albedo*=lerp(half3(.86h,.97h,1.02h),green,moss);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                  float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.p));
                #else
                  float4 shadowCoord=TransformWorldToShadowCoord(i.p);
                #endif
                Light sun=GetMainLight(shadowCoord);
                half3 result=albedo*(SampleSH(n)+sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction))*.55h);
                return half4(MixFog(result,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
