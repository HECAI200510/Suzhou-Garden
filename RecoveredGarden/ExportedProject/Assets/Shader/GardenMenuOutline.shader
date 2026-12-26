Shader "Garden/UI White Outline"
{
 Properties {
  [PerRendererData] _MainTex("Sprite Texture",2D)="white"{}
  _Color("Tint",Color)=(1,1,1,1)
  _OutlineColor("Outline",Color)=(1,1,1,1)
  _OutlineWidth("Outline width in source pixels",Range(0,8))=3
  _StencilComp("Stencil Comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil Operation",Float)=0
  _StencilWriteMask("Stencil Write Mask",Float)=255
  _StencilReadMask("Stencil Read Mask",Float)=255
  _ColorMask("Color Mask",Float)=15
  [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Use Alpha Clip",Float)=0
 }
 SubShader {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True"}
  Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct A {float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0;};
   struct V {float4 vertex:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float4 world:TEXCOORD1;};
   sampler2D _MainTex; float4 _MainTex_TexelSize,_Color,_OutlineColor,_ClipRect,_TextureSampleAdd;
   float _OutlineWidth;
   V vert(A v) {V o; o.world=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
   fixed4 frag(V i):SV_Target {
    fixed4 source=(tex2D(_MainTex,i.uv)+_TextureSampleAdd)*i.color;
    float2 d=_MainTex_TexelSize.xy*_OutlineWidth;
    float coverage=source.a;
    [unroll] for(int k=0;k<12;k++) {float angle=k*6.2831853/12;coverage=max(coverage,tex2D(_MainTex,i.uv+d*float2(cos(angle),sin(angle))).a*i.color.a);}
    float edge=saturate(coverage-source.a)*_OutlineColor.a;
    float alpha=source.a+edge*(1-source.a);
    fixed4 c=fixed4((source.rgb*source.a+_OutlineColor.rgb*edge*(1-source.a))/max(alpha,.0001),alpha);
    #ifdef UNITY_UI_CLIP_RECT
     c.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
     clip(c.a-.001);
    #endif
    return c;
   }
   ENDCG
  }
 }
}
