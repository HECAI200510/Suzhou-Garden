Shader "Garden/Jade Leaves"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Cull Off
  ZWrite On
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
  float3 _LightDirection;
  float3 _LightPosition;
  struct Source
  {
    float4 vertex:POSITION;
    float3 normal:NORMAL;
    float4 leaf:TEXCOORD0;
    half4 tint:COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
  };
  struct Varying
  {
    float4 clipPos:SV_POSITION;
    float3 world:TEXCOORD0;
    half3 normal:TEXCOORD1;
    float3 leaf:TEXCOORD2;
    half fog:TEXCOORD3;
    half3 color:COLOR;
  };
  Varying jadeVertex(Source v)
  {
    UNITY_SETUP_INSTANCE_ID(v);
    Varying o;
    float3 p=TransformObjectToWorld(v.vertex.xyz);
    // Meadow only. Ease into soil before the CPU drops the index range.
    // All passes use the same vertex path; no transparent sort or alpha test.
    if(v.tint.a<.995h)
    {
        float stop=v.tint.a*31.875;
        float3 viewDelta=p-GetCameraPositionWS();
        float fade=saturate(1.8*dot(viewDelta,viewDelta)/(stop*stop)-.8);
        p.y-=.54*fade*fade;
    }
    float w=v.leaf.w;
    float phase=dot(p.xz,float2(1.63,.82))+.68*p.y;
    float gust=sin(phase + _Time.y*1.21);
    float ripple=sin(2.14*phase+_Time.y*2.7);
    // Keep the water beds' original motion. Roots use zero weight in all passes.
    float blade=1.-step(1.5,v.leaf.z);
    p.xz+=float2(1,.63)*((.019*gust+.008*ripple)*w);
    p.xz+=float2(-.63,1)*(.006*blade*(ripple-gust)*w);
    if(v.leaf.z>2.5)p.y+=.0045*sin(phase*2.45+_Time.y*1.9);
    o.world=p;
    o.normal=TransformObjectToWorldNormal(v.normal);
    o.normal.xz+=float2(1,.63)*(.068*gust*w*blade);
    o.clipPos=TransformWorldToHClip(p);
    o.leaf=v.leaf.xyz;
    o.fog=ComputeFogFactor(o.clipPos.z);
    #ifdef UNITY_COLORSPACE_GAMMA
      o.color=v.tint.rgb;
    #else
      o.color=SRGBToLinear(v.tint.rgb);
    #endif
    return o;
  }
  Varying jadeShadowVertex(Source v)
  {
    Varying o=jadeVertex(v);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
      float3 lightDir=normalize(_LightPosition-o.world);
    #else
      float3 lightDir=_LightDirection;
    #endif
    half3 n=o.normal*lerp(-1.0,1.0,step(0,dot(o.normal,lightDir)));
    o.clipPos=TransformWorldToHClip(ApplyShadowBias(o.world,n,lightDir));
    #if UNITY_REVERSED_Z
      o.clipPos.z=min(o.clipPos.z,UNITY_NEAR_CLIP_VALUE*o.clipPos.w);
    #else
      o.clipPos.z=max(o.clipPos.z,UNITY_NEAR_CLIP_VALUE*o.clipPos.w);
    #endif
    return o;
  }
  half3 jadeNormal(Varying i,half3 v)
  {
    half3 n=normalize(i.normal);
    return dot(n,v)<0?-n:n;
  }
  half4 jadeForward(Varying i):SV_Target
  {
    half3 v=GetWorldSpaceNormalizeViewDir(i.world);
    half3 n=jadeNormal(i,v);
    float4 sc;
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
      sc=ComputeScreenPos(TransformWorldToHClip(i.world));
    #else
      sc=TransformWorldToShadowCoord(i.world);
    #endif
    Light sun=GetMainLight(sc);
    half3 h=SafeNormalize(v+sun.direction);
    half facing=dot(n,sun.direction);
    half shade=lerp(.18h,1.0h,sun.shadowAttenuation);
    half petal=step(1.5h,i.leaf.z)-step(2.5h,i.leaf.z);
    half leaf=step(.5h,i.leaf.z);
    half floating=step(2.5h,i.leaf.z);
    half3 albedo=i.color;
    half landBlade=step(.5h,i.leaf.z)*(1-step(1.5h,i.leaf.z));
    half tip=smoothstep(.08h,.89h,i.leaf.y);
    albedo*=1-.22h*landBlade*(1-tip);

    // Radiating vascular traces on the radial blade, a lengthwise rib elsewhere.
    float2 uv=i.leaf.xy;
    float rib=1.0-smoothstep(.008,.085+fwidth(uv.x),abs(uv.x));
    float rose=sin(uv.x*19.6+1.85*uv.y);
    if(i.leaf.z>2.5)
    {
      float r=length(uv);
      float theta=atan2(uv.y,uv.x+.000001);
      float fil=abs(sin(theta*8.0+.13*sin(27*r)));
      float t=smoothstep(.08,.25,r)*(1-smoothstep(.88,.99,r));
      float pixel=saturate(1-20.0*max(fwidth(uv.x),fwidth(uv.y)));
      rib=t*pixel*(1-smoothstep(.012,.107,fil));
      n=normalize(n+half3(uv.x,.0,uv.y)*.045*rose);
      albedo*=.92h+.08h*saturate(r)+.03h*rose;
    }
    albedo*=1+leaf*(rib*.149h+.014h*rose);
    half transmission=(.09h+petal*.14h+.07h*leaf)*saturate(-facing+.22h);
    half behind=saturate(dot(v,-sun.direction));
    transmission+=landBlade*tip*.16h*behind*behind*saturate(.25h-facing);
    half3 through=lerp(half3(1.16h,1.0h,.56h),half3(1.0h,.73h,.81h),petal);
    half3 sky=SampleSH(normalize(n+half3(0,.32h,0)));
    half3 fill=max(sky,half3(.17h,.18h,.15h));
    half3 direct=sun.color*(shade*sun.distanceAttenuation);
    half3 rgb=albedo*(.68h*fill+.108h-.048h*landBlade+(.136h*petal)
      +direct*(saturate((facing+.21h)*.80h)*.62h +through*transmission));
    half spec=pow(saturate(dot(n,h)),lerp(20.0h,42.0h,floating));
    rgb+=direct*spec*(.014h+.041h*floating+.009h*petal)*saturate(facing);
    return half4(MixFog(rgb,i.fog),1);
  }
  half4 jadeDepth(Varying i):SV_Target { return 0; }
  half4 jadeNormals(Varying i):SV_Target
  {
    half3 n=jadeNormal(i,GetWorldSpaceNormalizeViewDir(i.world));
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
    Name "JadeForward" Tags {"LightMode"="UniversalForwardOnly"}
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex jadeVertex
    #pragma fragment jadeForward
    #pragma multi_compile_instancing
    #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
    #pragma multi_compile_fragment _ _SHADOWS_SOFT
    #pragma multi_compile_fog
    ENDHLSL
  }
  Pass
  {
    Name "JadeCast" Tags {"LightMode"="ShadowCaster"}
    ColorMask 0
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex jadeShadowVertex
    #pragma fragment jadeDepth
    #pragma multi_compile_instancing
    #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
    ENDHLSL
  }
  Pass
  {
    Name "JadeDepth" Tags {"LightMode"="DepthOnly"}
    ColorMask 0
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex jadeVertex
    #pragma fragment jadeDepth
    #pragma multi_compile_instancing
    ENDHLSL
  }
  Pass
  {
    Name "JadeNormals" Tags {"LightMode"="DepthNormalsOnly"}
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex jadeVertex
    #pragma fragment jadeNormals
    #pragma multi_compile_instancing
    #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
    ENDHLSL
  }
 }
}
