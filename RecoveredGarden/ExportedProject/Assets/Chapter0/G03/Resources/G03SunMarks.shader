Shader "Chapter0/G03/SunMarks"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
        Pass
        {
            Name "Soft spots"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off ZTest LEqual Cull Back ColorMask RGB
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct App { float3 p:POSITION; float2 uv:TEXCOORD0; };
            struct Vary { float4 pos:SV_POSITION; half2 uv:TEXCOORD0; half fade:TEXCOORD1; };
            Vary Vert(App v)
            {
                Vary o;
                float3 w=TransformObjectToWorld(v.p);
                o.pos=TransformWorldToHClip(w);
                o.uv=v.uv;
                float3 offset=_WorldSpaceCameraPos-w;
                o.fade=1.0-smoothstep(144.,400.,dot(offset,offset));
                return o;
            }
            half4 Frag(Vary i):SV_Target
            {
                half r2=dot(i.uv,i.uv);
                half strength=(1.0h-smoothstep(.015h,.93h,r2))*i.fade;
                #if defined(UNITY_COLORSPACE_GAMMA)
                half3 tint=half3(.137h,.128h,.088h);
                #else
                half3 tint=half3(.079h,.092h,.049h);
                #endif
                return half4(tint*strength,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
