Shader "Chapter0/G07/Jiangnan"
{
    Properties {
        [NoScaleOffset] _Crown("Canopy",2D)="white"{}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+15" }
        Cull [_Cull] ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_Crown); SAMPLER(sampler_Crown);
        CBUFFER_START(UnityPerMaterial)
            float _Cull;
        CBUFFER_END
        float _GardenTurfSeason;
        struct A { float4 p:POSITION; half3 n:NORMAL; half4 tint:COLOR; float2 v:TEXCOORD0; };
        struct V { float4 p:SV_POSITION; half3 c:TEXCOORD0; half fog:TEXCOORD1; float2 uv:TEXCOORD2; };
        V Vert(A i)
        {
            V o;
            o.p = TransformObjectToHClip(i.p.xyz);
            half3 n = TransformObjectToWorldNormal(i.n);
            half3 base = i.tint.rgb;
            half distant = step(.78h,i.tint.a);
            half change = i.tint.a < .54h ? i.tint.a * 2 : saturate(i.v.x);
            half3 fall = lerp(half3(.96h,.89h,.94h),half3(1.48h,.80h,.55h),change);
            half3 autumn = lerp(base * fall,base * half3(1.07h,.94h,.96h),distant);
            half3 albedo = lerp(autumn,base,saturate(_GardenTurfSeason));
            #if !defined(UNITY_COLORSPACE_GAMMA)
                albedo = SRGBToLinear(albedo);
            #endif
            Light sun = GetMainLight();
            half wrap = saturate((dot(n,sun.direction)+.28h)*.78125h);
            half3 diffuse = SampleSH(n) + sun.color * wrap * .60h;
            o.c = albedo * diffuse;
            o.fog = ComputeFogFactor(o.p.z);
            o.uv = i.v;
            return o;
        }
        half Leaves(float2 uv)
        {
            #if defined(_G07_LEAVES)
                half detail = SAMPLE_TEXTURE2D(_Crown,sampler_Crown,uv).r;
                clip(detail-.25h);
                return .35h+detail*1.03h;
            #else
                return 1;
            #endif
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _G07_LEAVES
            half4 Frag(V i):SV_Target { return half4(MixFog(i.c*Leaves(i.uv),i.fog),1); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma shader_feature_local_fragment _G07_LEAVES
            half4 DepthFrag(V i):SV_Target { Leaves(i.uv); return 0; }
            ENDHLSL
        }
    }
}
