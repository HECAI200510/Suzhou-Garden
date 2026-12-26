Shader "Garden/Weathered Screen Wall"
{
    Properties
    {
        _BaseMap("Recovered garden masonry", 2D) = "white" {}
        _BaseColor("Stone",Color) = (1,1,1,1)
        _Meters("Repeat width and height",Vector) = (1.2,.6,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Masonry"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _Meters;
            CBUFFER_END
            struct App {float4 v:POSITION; half3 n:NORMAL;};
            struct Varying {float4 p:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half fog:TEXCOORD2;};
            Varying Vert(App i)
            {
                Varying o;
                o.w=TransformObjectToWorld(i.v.xyz);
                o.p=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(i.n);
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half4 Frag(Varying i) : SV_Target
            {
                half3 n=normalize(i.n);
                float3 w=i.w-float3(2.366,.112,7.925);
                // The Alembic fragments came without reliable UVs. Choose a plane
                // per surface, preserving a continuous horizontal mortar line.
                half3 a=abs(n);
                float2 uv=a.y>max(a.x,a.z) ? w.xz : (a.x>a.z ? w.zy : w.xy);
                uv=uv/max(_Meters.xy,.05);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,frac(uv)).rgb*_BaseColor.rgb;
                half lower=saturate(1-w.y*2.75);
                half stain=lower*(.70+.16*sin(w.x*26+w.z*13)+.14*sin(w.x*11-w.z*46));
                base*=lerp(half3(1,1,1),half3(.60,.71,.50),stain);
                Light key=GetMainLight(TransformWorldToShadowCoord(i.w));
                half3 lighting=SampleSH(n)+key.color*(saturate(dot(n,key.direction))*key.shadowAttenuation*key.distanceAttenuation);
                return half4(MixFog(base*max(lighting,.05),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
