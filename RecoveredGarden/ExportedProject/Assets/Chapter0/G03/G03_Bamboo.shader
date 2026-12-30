Shader "Chapter0/G03/BambooCourt"
{
    Properties { _Wind("Leaf motion",Range(0,1))=0.72 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Wind;
            float4 _Visitor03;
        CBUFFER_END
        float3 _LightDirection;
        float3 _LightPosition;
        struct Input
        {
            float4 p:POSITION;
            float3 n:NORMAL;
            float4 shape:TEXCOORD0;
            half4 tint:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Data
        {
            float4 h:SV_POSITION;
            float3 world:TEXCOORD0;
            half3 normal:TEXCOORD1;
            half4 shape:TEXCOORD2;
            half3 tint:COLOR;
        };
        Data Vert(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Data o;
            float3 world=TransformObjectToWorld(v.p.xyz);
            float3 root=GetObjectToWorldMatrix()._m03_m13_m23;
            float id=frac(dot(root.xz,float2(.735,.236)));
            float flex=v.shape.z<3.5?v.shape.w:0;
            float phase=dot(world.xz,float2(.82,.49))+.41*world.y;
            float sway=.055*sin(phase+1.34*_Time.y)+.027*sin(phase*.82+2.37*_Time.y);
            world.xz+=float2(.76,.63)*sway*flex*_Wind;
            if(v.shape.z>1.5)world.y+=sin(phase*4.63+_Time.y*3.15)*.017*flex*_Wind;
            o.world=world;
            o.h=TransformWorldToHClip(world);
            o.normal=TransformObjectToWorldNormal(v.n);
            o.shape=half4(v.shape.xyz,ComputeFogFactor(o.h.z));
            half3 c=v.tint.rgb*lerp(half3(.87h,.94h,.97h),half3(1.08h,1.04h,.96h),id);
            #ifdef UNITY_COLORSPACE_GAMMA
                o.tint=c;
            #else
                o.tint=SRGBToLinear(c);
            #endif
            return o;
        }
        Data Cast(Input v)
        {
            Data o=Vert(v);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-o.world);
            #else
                float3 l=_LightDirection;
            #endif
            float3 n=dot(l,o.normal)<0?-o.normal:o.normal;
            o.h=TransformWorldToHClip(ApplyShadowBias(o.world,n,l));
            #if UNITY_REVERSED_Z
                o.h.z=min(o.h.z,UNITY_NEAR_CLIP_VALUE*o.h.w);
            #else
                o.h.z=max(o.h.z,UNITY_NEAR_CLIP_VALUE*o.h.w);
            #endif
            return o;
        }
        // Limit the opening to the view ray in front of the actor. Shadows remain intact.
        void Sight(Data i)
        {
            if(i.shape.z>3.5h && (i.shape.z<4.5h || i.shape.z>5.5h))return;
            float3 rel=i.world-_WorldSpaceCameraPos;
            float3 axis=_Visitor03.xyz-_WorldSpaceCameraPos;
            float t=dot(rel,axis)/max(dot(axis,axis),.01);
            float3 off=rel-axis*t;
            float chance=frac(52.982*frac(dot(floor(i.h.xy),float2(.06711056,.00583715))));
            float radial=length(off*float3(1,.68,1));
            float limit=_Visitor03.w*(.215+.32*saturate(t)+.22*chance);
            if(t>0 && t<1.018)clip(radial-limit);
            clip(dot(rel,rel)-(.095+.13*chance));
        }
        half3 N(Data i,half3 eye)
        {
            half3 n=normalize(i.normal);
            return dot(n,eye)<0?-n:n;
        }
        float Hash(float2 p)
        {
            float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
            a+=dot(a,a.yzx+33.33);
            return frac((a.x+a.y)*a.z);
        }
        half Grain(float2 q)
        {
            float2 a=floor(q),b=frac(q);
            b=b*b*(3.-2.*b);
            return (half)lerp(lerp(Hash(a),Hash(a+float2(1,0)),b.x),
                            lerp(Hash(a+float2(0,1)),Hash(a+1),b.x),b.y);
        }
        half4 Forward(Data i):SV_Target
        {
            Sight(i);
            half3 v=GetWorldSpaceNormalizeViewDir(i.world);
            half3 n=N(i,v);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
              float4 sc=ComputeScreenPos(TransformWorldToHClip(i.world));
            #else
              float4 sc=TransformWorldToShadowCoord(i.world);
            #endif
            Light sun=GetMainLight(sc);
            half3 c=i.tint;
            half channel=i.shape.z;
            half trans=0;
            half spec=.009h;
            if(channel<1.5h){
                float2 tile=float2((i.world.x+i.world.z*.68)*62,i.world.y*3.7);
                half streak=Grain(tile);
                c*=.81h+.36h*streak;
                if(channel<.5h){
                    c*=1.03h;
                    spec=.031h;
                }
            }
            else if(channel<3.5h || channel>5.5h){
                half x=abs(i.shape.x);
                half vein=(1-smoothstep(.018h,.098h+fwidth(x),x))*saturate(1-fwidth(x)*1.5h);
                c*=1+.21h*vein+.027h*sin(x*18-i.shape.y*15);
                trans=channel>5.5h?.02h:.215h;
                spec=.013h;
            }
            else{
                float2 p=i.world.xz+i.world.y*float2(.57,1.13);
                half cloud=Grain(p*4.9);
                half fleck=Grain(p*27);
                half salt=Hash(floor(p*255));
                half stain=cloud*.49h+fleck*.35h+salt*.16h;
                half moss=smoothstep(.54h,.72h,stain+.24h*(1-i.shape.y));
                c*=lerp(half3(.64h,.69h,.71h),half3(1.32h,1.29h,1.18h),stain);
                c*=lerp(half3(1,1,1),half3(.63h,.77h,.45h),moss);
                c*=.88h+.24h*salt;
                spec=.006h;
            }
            half3 direct=sun.color*(sun.shadowAttenuation*sun.distanceAttenuation);
            half ndl=dot(n,sun.direction);
            half3 ambient=max(SampleSH(normalize(n+half3(0,.41h,0))),half3(.156h,.173h,.159h));
            half diffuse=saturate((ndl+.16h)*.86h);
            half back=trans*saturate(.35h-ndl)*(1+.45h*pow(saturate(dot(v,-sun.direction)),4));
            half3 result=c*(.83h*ambient+.109h+direct*(.72h*diffuse+half3(1.28h,1.07h,.58h)*back));
            result+=direct*spec*pow(saturate(dot(n,SafeNormalize(v+sun.direction))),25)*saturate(ndl);
            return half4(MixFog(result,i.shape.w),1);
        }
        half4 Depth(Data i):SV_Target { Sight(i);return 0; }
        half4 Shadow(Data i):SV_Target { return 0; }
        half4 Normals(Data i):SV_Target
        {
            Sight(i);
            half3 n=N(i,GetWorldSpaceNormalizeViewDir(i.world));
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct=PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
            #else
                return half4(n,0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "Bamboo Lit" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Forward
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Name "Bamboo Cast" Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Shadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "Bamboo Depth" Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "Bamboo Normals" Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
}
