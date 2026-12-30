Shader "Chapter0/G03/FourSeasons"
{
    Properties
    {
        [NoScaleOffset] _Surface("Wear",2D)="gray"{}
        _Ware("Dial, guardians, plinth",Float)=0
        _BronzeCentre("Fitted centre and radius",Vector)=(0,0,0,1)
        _BronzeAxis("Local normal and relief bias",Vector)=(0,1,0,0)
        _BronzeShape("Relief span, radial falloff, worn edge, field",Vector)=(.01,0,.94,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
        CBUFFER_START(UnityPerMaterial)
            float _Ware;
            float4 _BronzeCentre;
            float4 _BronzeAxis;
            float4 _BronzeShape;
        CBUFFER_END
        float3 _LightDirection;
        float3 _LightPosition;
        struct Vertex { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
        struct Varyings {
            float4 pos:SV_POSITION;
            float3 world:TEXCOORD0;
            half3 normal:TEXCOORD1;
            float3 disk:TEXCOORD2;
            half3 light:TEXCOORD3;
            half fog:TEXCOORD4;
        };
        Varyings Vert(Vertex v)
        {
            Varyings o;
            o.world=TransformObjectToWorld(v.p.xyz);
            o.pos=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(v.n);
            o.fog=ComputeFogFactor(o.pos.z);
            o.light=0;
            UNITY_BRANCH if(_Ware>.5){
                o.disk=float3(v.uv,0);
                return o;
            }
            float3 local=v.p.xyz-_BronzeCentre.xyz;
            float h=dot(local,_BronzeAxis.xyz);
            float3 radial=local-h*_BronzeAxis.xyz;
            o.disk.z=h;
            // One of the authored plates has a tilted model-space axis.
            float3 u=normalize(cross(_BronzeAxis.xyz,float3(0,0,1)));
            o.disk.xy=float2(dot(radial,u),dot(radial,cross(u,_BronzeAxis.xyz)))/_BronzeCentre.w;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX) || defined(_ADDITIONAL_LIGHTS)
                // Keep the game's existing puzzle light. Limit its highlight on the raised brass.
                int count=GetAdditionalLightsCount();
                for(int i=0;i<count;i++){
                    Light l=GetAdditionalLight(i,o.world);
                    o.light+=l.color*l.distanceAttenuation*saturate(dot(o.normal,l.direction));
                }
            #endif
            return o;
        }
        Varyings Cast(Vertex v)
        {
            Varyings o=(Varyings)0;
            o.world=TransformObjectToWorld(v.p.xyz);
            o.normal=TransformObjectToWorldNormal(v.n);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight=normalize(_LightPosition-o.world);
            #else
                float3 toLight=_LightDirection;
            #endif
            o.pos=TransformWorldToHClip(ApplyShadowBias(o.world,o.normal,toLight));
            #if UNITY_REVERSED_Z
                o.pos.z=min(o.pos.z,UNITY_NEAR_CLIP_VALUE*o.pos.w);
            #else
                o.pos.z=max(o.pos.z,UNITY_NEAR_CLIP_VALUE*o.pos.w);
            #endif
            return o;
        }
        // Filter a narrow cut instead of clamping its width in screen space.
        float Cut(float d,float halfWidth,float footprint)
        {
            float a=max(footprint*.56,.0004);
            return (1-smoothstep(max(0,halfWidth-a),halfWidth+a,abs(d)))*saturate(halfWidth/a);
        }
        half4 ClockSurface(Varyings i,half3 normal,half3 eye)
        {
            half3 source=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.disk.xy).rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
                source=SRGBToLinear(source);
            #endif
            // Reuse the old UV islands only for a soft variation in oxide density.
            half tone=saturate(dot(source,half3(.45h,.87h,.28h)));
            half oxide=saturate(.46h+1.45h*(source.g-source.b)-.47h*tone);
            half top=saturate(normal.y*.72h+.38h);
            half3 bronze=lerp(half3(.094h,.062h,.032h),half3(.228h,.152h,.071h),.18h+.42h*top+.40h*tone);
            half3 patina=lerp(half3(.036h,.076h,.064h),half3(.073h,.125h,.098h),tone);
            half3 body=lerp(bronze,patina,oxide);
            half wear=.1h;
            // Top, needle and rim are one mesh. Its contour is slightly elliptical.
            UNITY_BRANCH if(_Ware<1.5){
                float2 q=(i.world.xz+float2(2.5124,99.8456))*float2(1.14873,1.02267);
                float r=length(q);
                float px=max(.0005,fwidth(r));
                float phi=atan2(q.y,q.x+1e-7)*1.909859317;
                float w=length(float2(ddx(phi),ddy(phi)));
                w=min(w,24*px+.03);
                float band=smoothstep(.685,.72,r)*(1-smoothstep(.943,.962,r));
                float major=Cut(frac(phi+.5)-.5,.022,w)*smoothstep(.706,.72,r);
                float minor=Cut(frac(phi*4+.5)-.5,.046,w*4)*smoothstep(.836,.86,r);
                float ticks=max(major,minor)*band*(1-smoothstep(.906,.922,r));
                float ring=max(Cut(r-.93,.007,px),Cut(r-.696,.0045,px));
                float tight=max(Cut(r-.644,.005,px),Cut(r-.175,.009,px));
                half etched=saturate(max(ticks,max(ring,tight*.68)));
                half face=smoothstep(1.921,1.939,i.world.y)*smoothstep(.12h,.88h,normal.y);
                half needle=smoothstep(1.952,1.985,i.world.y);
                half bevel=smoothstep(.948,.996,r)*smoothstep(1.881,1.92,i.world.y);
                body=lerp(body,patina*(.86h+.32h*tone),face*(.64h+.31h*band));
                body*=1-.34h*face*max(Cut(r-.674,.013,px),Cut(r-.948,.010,px));
                wear=saturate(etched*face+.44h*bevel+needle*.62h);
                body=lerp(body,half3(.515h,.315h,.118h),wear);
                body*=lerp(.61h,1.h,smoothstep(1.79,1.911,i.world.y));
            }else if(_Ware<2.5){
                // A raking wash follows the original sculpt, leaving recesses dark.
                half plane=saturate(dot(normal,half3(.51h,.71h,.48h)));
                wear=.31h*plane*plane+.08h*top;
                body=lerp(body,half3(.368h,.217h,.089h),wear);
                body*=lerp(.44h,1.h,smoothstep(1.923,2.022,i.world.y));
            }else{
                // The plinth stays in cooler, weathered stone below the bronze lip.
                body=lerp(half3(.072h,.080h,.067h),half3(.189h,.18h,.137h),.50h*tone+.50h*top);
                body*=lerp(.48h,1.h,smoothstep(1.112,1.25,i.world.y));
                wear=.025h;
            }
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc=ComputeScreenPos(TransformWorldToHClip(i.world));
            #else
                float4 sc=TransformWorldToShadowCoord(i.world);
            #endif
            Light sun=GetMainLight(sc);
            half3 rake=half3(.48h,.72h,.50h);
            half3 extra=0;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX) || defined(_ADDITIONAL_LIGHTS)
                int cnt=GetAdditionalLightsCount();
                for(int k=0;k<cnt;k++){
                    Light l=GetAdditionalLight(k,i.world);
                    extra+=l.color*l.distanceAttenuation*saturate(dot(normal,l.direction));
                }
            #endif
            half3 shade=.35h+.41h*saturate(dot(normal,rake))+.35h*max(SampleSH(normal),0);
            shade+=.41h*sun.color*(sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(normal,sun.direction)));
            shade+=.37h*min(extra,3);
            half glint=pow(saturate(dot(normal,SafeNormalize(rake+eye))),14);
            half3 result=body*shade+half3(.117h,.082h,.042h)*glint*wear;
            #ifdef UNITY_COLORSPACE_GAMMA
                result=LinearToSRGB(result);
            #endif
            return half4(MixFog(result,i.fog),1);
        }

        half4 Forward(Varyings i):SV_Target
        {
            half3 normal=normalize(i.normal);
            half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
            UNITY_BRANCH if(_Ware>.5)return ClockSurface(i,normal,eye);
            half3 face=TransformObjectToWorldNormal(_BronzeAxis.xyz);
            half3 tangent=normalize(cross(half3(0,1,0),face));
            half3 rake=normalize(face*.57h-tangent*.68h+half3(0,.62h,0));
            half slope=saturate(dot(normal,face));
            half r=length(i.disk.xy);
            half edge=min(.021h,max(.0016h,fwidth(r)*.55h));
            half band=smoothstep(_BronzeShape.z-edge,_BronzeShape.z+edge,r);
            half ringLine=1-smoothstep(.002h,.0045h+edge,abs(r-(_BronzeShape.z-.034h)));
            // The original bamboo blank is shallowly dished and slopes across its face.
            // Remove that low-frequency shape in object space before reading the carving.
            float x=i.disk.x,y=i.disk.y;
            float plane=max(0.0,-_BronzeShape.w)*(.0018*x-.0012*y)
                 +max(0.0,_BronzeShape.w)*(-.0105*x-.00206*y-.00394*x*y+.0028*(x*x-y*y));
            half height=(i.disk.z-_BronzeAxis.w+r*r*_BronzeShape.y-plane)/_BronzeShape.x;
            half crest=smoothstep(.07h,.73h,height);
            half groove=saturate((1-slope)*2.9h);
            half3 patina=lerp(half3(.041h,.078h,.068h),half3(.103h,.134h,.102h),saturate(.65h+.38h*height));
            half3 metal=lerp(half3(.252h,.138h,.058h),half3(.556h,.342h,.147h),saturate(.41h+.59h*height));
            half rim=max(band,ringLine*.85h);
            half3 c=lerp(patina,metal,max(crest,rim));
            c*=1-.48h*groove*(1-.65h*band);
            c*=1-.54h*(1-smoothstep(.006h,.023h+edge,abs(r-_BronzeShape.z+.016h)));
            float2 q=i.disk.xy*113;
            half grain=frac(52.982h*frac(dot(floor(q),float2(.06711056,.00583715))));
            c*=1+(.103h*grain-.052h)*saturate(1-edge*52);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc=ComputeScreenPos(TransformWorldToHClip(i.world));
            #else
                float4 sc=TransformWorldToShadowCoord(i.world);
            #endif
            Light sun=GetMainLight(sc);
            half3 direct=sun.color*(sun.distanceAttenuation*sun.shadowAttenuation);
            half side=saturate(dot(rake,normal));
            half3 diff=.38h+.66h*side+.27h*max(SampleSH(normal),0)+direct*.31h*saturate(dot(sun.direction,normal));
            diff+=.13h*min(i.light,2);
            half glint=pow(saturate(dot(SafeNormalize(rake+eye),normal)),22);
            half3 result=c*diff+half3(.23h,.18h,.10h)*glint*(.1h+.9h*max(crest,rim));
            #ifdef UNITY_COLORSPACE_GAMMA
                result=LinearToSRGB(result);
            #endif
            return half4(MixFog(result,i.fog),1);
        }
        half4 Depth(Varyings i):SV_Target {return 0;}
        half4 Normals(Varyings i):SV_Target {
            half3 n=normalize(i.normal);
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
            #else
                return half4(n,0);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "Carved bronze" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Forward
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    Fallback Off
}
