Shader "Chapter0/G06/LimeTimber"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Pores, fibres, lime", 2D) = "gray" {}
        [HideInInspector] _MountedInk ("Original panel support", Float) = 1
        _Kind ("Structure, plaster, stone or tile", Float) = 0
        [HideInInspector] _BaseMap ("Depth texture", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Depth colour", Color) = (1,1,1,1)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Handwork"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            // Driven by GardenBotanyRig. No global state changes in this pass.
            float _GardenTurfSeason;
            CBUFFER_START(UnityPerMaterial)
                float _Kind;
            CBUFFER_END
            struct Attributes { float4 p:POSITION; half3 n:NORMAL; half4 c:COLOR; float2 ink:TEXCOORD0; };
            struct Varyings
            {
                float4 p:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 col:TEXCOORD2;
                float3 local:TEXCOORD3;
                half fog:TEXCOORD4;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.p.xyz);
                o.p=TransformWorldToHClip(o.world);
                o.local=_Kind>14.5 ? float3(v.ink,0) : v.p.xyz*4.41092;
                o.normal=TransformObjectToWorldNormal(v.n);
                o.col=v.c;
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half3 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv).rgb; }
            half3 FromPaint(half3 paint)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                    return paint;
                #else
                    return SRGBToLinear(paint);
                #endif
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 an=abs(n);
                float3 w=i.world;
                half dry=1.0h-saturate(_GardenTurfSeason);
                half3 paint;
                half ao=1.0h;
                half sheen=.012h;
                half reflected=0;
                half foot=1;
                if (_Kind < .5)
                {
                    float3 v=i.local;
                    half wood=step(.39h,i.col.a)*step(i.col.a,.88h);
                    half roof=step(.1h,i.col.a)*step(i.col.a,.36h);
                    float coord=v.x+v.z*.78;
                    float2 plane=an.y>.72h?v.xz:float2(coord,v.y);
                    // Distance to the nearest octagon face keeps the grain along each mitred board.
                    float board=max(max(abs(v.x),abs(v.z)-.023),dot(abs(v.xz),float2(0.753690,0.657230))-0.078674);
                    float2 fiber=i.col.a>.68h ? float2(v.y*.86,coord*4.28) :
                        float2((v.x-v.z)*.94,(an.y>.72h?board:v.y)*4.92);
                    half wash=Noise(plane*.61+w.xz*.072).b;
                    fiber.y+=(wash-.5h)*.176h;
                    half3 detail=Noise(lerp(plane*1.62,fiber,wood)+w.xz*.039);
                    half age=saturate((wash-.30h)*1.5h+.39h*detail.r);
                    half indent=(detail.r-.5h)*.148h+(wash-.5h)*.144h+wood*(detail.g-.5h)*.196h;
                    paint=i.col.rgb*(1+indent);
                    half lum=dot(paint,half3(.31h,.57h,.12h));
                    half3 worn=lerp(paint,lum.xxx,.31h+.28h*age);
                    worn=lerp(worn,half3(.41h,.30h,.21h),wood*smoothstep(.65h,.98h,age)*.44h);
                    paint=lerp(paint,worn*(.93h-.12h*age),dry);
                    half damp=1-smoothstep(.032h,.242h,v.y+(.49h-wash)*.126h);
                    half moss=smoothstep(.42h,.76h,age)*(damp+.28h*roof)*(.14h+dry*.52h);
                    paint=lerp(paint,half3(.26h,.31h,.18h),saturate(moss));
                    // Darken the plinth edge and the small region tucked behind the beam.
                    ao=lerp(.78h,1.0h,smoothstep(.02h,.2h,v.y))*
                       (1-.19h*wood*smoothstep(1.33h,1.76h,v.y));
                    // A faint return from the pale stone deck reaches downward-facing
                    // timbers; its strength follows the existing sun and sky.
                    reflected=wood*smoothstep(1.42h,1.85h,v.y)*saturate(.18h-n.y);
                    if (v.y < .34)
                    {
                        float2 fold=abs(v.xz);
                        float2 end=fold-float2(.490,.915);
                        float2 side=fold-float2(.892,.454);
                        float d2=min(dot(end,end),dot(side,side));
                        half drum=1-smoothstep(.0087,.034,d2);
                        half floorMask=1-smoothstep(.154,.209,v.y);
                        half underRail=smoothstep(.65,.855,length(fold));
                        foot=1-floorMask*(.31h*drum+.105h*underRail);
                        foot*=.86h+.14h*smoothstep(.015,.11,v.y);
                    }
                    // Soft bounce on the hanging bracket faces. Mask out seats and ceramic tiles.
                    half bracket=wood*step(i.col.a,.68h)*smoothstep(1.36h,1.77h,v.y);
                    // Hold the shadow inside the joint. A narrow pale return catches the exposed
                    // bottom bead of the main lintel, dropping out before it goes sub-pixel.
                    float spanY=max(fwidth(v.y),.0001);
                    half bead=(1-smoothstep(.005,.013+spanY,abs(v.y-1.574)))*
                              (1-smoothstep(.008,.023,spanY));
                    half upright=1-an.y;
                    half rimLight=bracket*upright*bead;
                    reflected+=bracket*(.37h+.12h*dry+.22h*upright)+rimLight*.37h;
                    ao+=bracket*(.052h+.039h*upright);
                    paint*=1+.068h*rimLight;
                    sheen+=.016h*wood+.012h*roof;
                    // Slight reflected sky at the drip edges; keep the dark back plane.
                    half lip=roof*smoothstep(1.98,2.045,v.y)*(1-smoothstep(2.22,2.42,v.y));
                    reflected+=lip*.34h*(1-an.y);
                    paint*=1+lip*.085h;
                }
                else if (_Kind > 14.5)
                {
                    // Preserve the original atlas and UVs, including the backs and the frame.
                    // In the walk-up photo one screen pixel spans about 4.6 x 1.5 texels.
                    // Integrate two half-width footprints along screen X only when oblique.
                    float2 uv=i.local.xy;
                    float2 dx=ddx(uv), dy=ddy(uv);
                    float split=smoothstep(2.25,6.25,dot(dx,dx)/max(dot(dy,dy),1e-12));
                    float2 stepU=.25*split*dx;
                    float2 gradU=(1-.5*split)*dx;
                    half3 a=SAMPLE_TEXTURE2D_GRAD(_Grain,sampler_Grain,uv-stepU,gradU,dy).rgb;
                    half3 b=SAMPLE_TEXTURE2D_GRAD(_Grain,sampler_Grain,uv+stepU,gradU,dy).rgb;
                    paint=.5h*(a+b);
                    #ifndef UNITY_COLORSPACE_GAMMA
                        paint=LinearToSRGB(paint);
                    #endif
                    // A monotone shoulder on the gold, leaving the ink outline, dark timber and highlights alone.
                    half value=dot(paint,half3(.27h,.64h,.09h));
                    half coverage=saturate((value-.25h)*1.72414h);
                    half front=saturate((n.z-.90h)*10);
                    half nearInk=1-smoothstep(.035,.085,max(length(dx),length(dy)));
                    paint+=front*nearInk*.238h*(smoothstep(.12h,.88h,coverage)-coverage);
                    reflected=.40h*front;
                    sheen=.006h;
                }
                else if (_Kind>13.5)
                {
                    // Sun-worn ochre tucked beneath the entrance canopy.
                    float2 uv=float2(an.x>an.z?w.z:w.x,w.y);
                    half3 patina=Noise(uv*float2(1.7,4.2));
                    paint=lerp(half3(.605,.389,.179),half3(.378,.252,.144),dry*.63);
                    paint*=.93h+.22h*patina.b+.20h*(patina.g-.5h);
                    ao=.71h+.18h*saturate(-n.y+.2h);
                    reflected=.36h;
                    sheen=.017h;
                }
                else if (_Kind>12.5)
                {
                    half timber=step(.4h,i.col.a);
                    half3 paper=Noise(w.xz*float2(1.52,2.71));
                    paint=i.col.rgb*(1+.14h*(paper.r-.5h)+timber*.14h*(paper.g-.5h));
                    paint=lerp(paint,half3(.358,.281,.215),dry*timber*.39h);
                    ao=.94h;
                    reflected=timber*.62h;
                    sheen=.019h;
                    if (i.col.a<.08h)
                    {
                        // The flagging runs outwards from the sill. Wear stays close to the three actual doors.
                        float u=w.x-2.767;
                        float d=w.z-12.372+u*.03914;
                        float2 coord=an.y>.72h?float2(u,d):float2(an.x>an.z?d:u,w.y);
                        half3 wash=Noise(coord*float2(.71,1.23)+paper.rb*.07);
                        half3 tooth=Noise(coord*float2(3.2,4.55));
                        half lane=1-smoothstep(.12,.68,min(abs(u-.038),abs(abs(u-.035)-2.168)));
                        half rub=lane*(1-smoothstep(.48,1.56,d))*(.32h+.68h*wash.r);
                        half damp=(1-smoothstep(.02,.16,abs(d-1.367)))+.52h*(1-smoothstep(.21,.43,d));
                        float2 base=float2(abs(u-.152)-1.458,d-.9664);
                        half heel=1-smoothstep(.11,.40,length(base*float2(1,1.32)));
                        half stain=smoothstep(.48,.79,wash.b+.15h*(paper.g-.5h));
                        paint*=1+.23h*(wash.r-.5h)+.16h*(tooth.b-.5h)+.116h*rub-.134h*damp;
                        paint=lerp(paint,half3(.32h,.337h,.231h),saturate(stain*(.09h+.24h*dry+.13h*damp)));
                        foot=1-.28h*heel-.13h*(1-smoothstep(.18,.31,d));
                        sheen=.013h+.013h*rub;
                    }
                }
                else if (_Kind>10.5)
                {
                    // Honed bluish stone. Keep the real raised characters, joints and moulding.
                    float2 uv=float2(an.x>an.z?w.z:w.x,w.y);
                    half3 stone=Noise(uv*1.72);
                    half3 cloud=Noise(uv*float2(.38,.77)+stone.rb*.014);
                    half carved=step(11.5h,_Kind);
                    half field=1-smoothstep(1.06,1.11,abs(w.x-2.923));
                    field*=1-smoothstep(.176,.198,abs(w.y-1.999));
                    field*=1-carved;
                    half footDirt=1-smoothstep(.06,.47,w.y+cloud.b*.062);
                    half patina=.097h*(stone.r-.5h)+.085h*(cloud.r-.5h)+.14h*(cloud.b-.5h);
                    paint=lerp(half3(.497,.504,.48),half3(.415,.442,.435),carved);
                    paint=lerp(paint,half3(.322,.369,.379),field)+patina;
                    float2 zone=abs(float2(w.x-2.921,w.y-1.999));
                    float margin=min(1.109-zone.x,.203-zone.y);
                    half clean=1-saturate(fwidth(margin)*61);
                    half rim=1-smoothstep(.002,.006,abs(margin-.021));
                    half groove=1-smoothstep(.003,.007,abs(margin-.031));
                    paint+=clean*(rim*half3(.187,.151,.084)-.097h*groove)*(1-carved);
                    ao=1-.26h*footDirt-.16h*smoothstep(2.17,2.44,w.y);
                    paint=lerp(paint,half3(.236,.258,.197),footDirt*(.28h+.44h*dry));
                    sheen=.011;
                }
                else if (_Kind>8.5)
                {
                    // The seat and screens share grain and pivot-space board axes.
                    float3 v=i.local;
                    half post=step(9.5h,_Kind);
                    half stone=(1-step(.1h,i.col.a))*(1-post);
                    half vertical=max(post,step(.7h,i.col.a));
                    float2 uv=lerp(float2(v.x,an.y>.66?v.z:v.y),
                                   float2(v.y,v.x+.61*v.z),vertical);
                    float2 coord=uv*float2(.86,3.14)+w.xz*.079;
                    half wave=Noise(uv*float2(.56,1.08)).b;
                    coord.y+=(wave-.5h)*.128h;
                    half3 ink=Noise(coord);
                    half3 cloud=Noise(w.xz*.41+float2(w.y*.66,w.y*.18));
                    half3 tone=lerp(i.col.rgb,half3(.456,.232,.133),post);
                    half relief=.156h*(ink.r-.5h)+.213h*(ink.g-.5h)+.155h*(cloud.b-.5h);
                    paint=tone*(1+relief);
                    paint=lerp(paint,half3(.502,.52,.485)+.105h*(cloud.r-.5h),stone);
                    half weather=saturate(.47h+.69h*(cloud.b-.4h));
                    paint=lerp(paint,half3(.305h,.253h,.20h),dry*weather*.63h);
                    ao=.72h+.28h*smoothstep(1.51,1.70,w.y);
                    reflected=.60h*saturate(-n.y);
                    sheen=.029h-.016h*stone;
                }
                else if (_Kind>7.5)
                {
                    // Measured six-sided court. Continuous perimeter course and staggered slabs.
                    float2 x=w.xz+float2(13.60743,15.90193);
                    float2 uv=float2(dot(x,float2(.96247,-.27138)),dot(x,float2(.27138,.96247)));
                    float y=uv.y/.293;
                    float2 grid=float2(uv.x/.581+.5*floor(y),y);
                    float2 tile=floor(grid);
                    float2 d=abs(frac(grid)-.5);
                    float2 mm=(.5-d)*float2(.581,.293);
                    float edge=min(mm.x,mm.y);
                    float side=2.7833-max(abs(uv.y),dot(abs(uv),float2(.8660254,.5)));
                    float fw=min(.04,.5*max(fwidth(uv.x),fwidth(uv.y)));
                    half border=1-smoothstep(.21-fw,.211+fw,side);
                    float lineDist=min(abs(side-.21),abs(side-.251));
                    edge=min(lerp(edge,.2,border),lineDist);
                    half joint=(1-smoothstep(.001,.004+fw,edge))*(1-saturate(26*fw));
                    half lip=1-smoothstep(.002,.011+fw,abs(edge-.009));
                    half3 grit=Noise(uv*2.95);
                    half3 mineral=Noise(uv*.48+grit.br*.024);
                    half tint=frac(52.982h*frac(dot(tile,float2(.06711056,.00583715))));
                    half damp=saturate((.47h-side)*1.92h+.53h*(mineral.b-.5h));
                    half fine=.131h*(grit.r-.5h)+.10h*(mineral.r-.5h)+.162h*(mineral.b-.5h);
                    paint=lerp(half3(.572,.589,.552)+.126h*(tint-.5h),half3(.418,.451,.433),border)+fine;
                    paint*=1-.34h*joint+.065h*lip;
                    paint=lerp(paint,half3(.245,.301,.201),saturate(damp*(.30h+dry*.49h)));
                    float2 offset=w.xz+float2(15.68,15.31);
                    float2 seat=float2(dot(offset,float2(.40926,.91242)),dot(offset,float2(-.91242,.40926))+.044);
                    float2 footGap=max(abs(float2(abs(seat.x)-.505,seat.y))-float2(.083,.197),0);
                    half contact=1-smoothstep(0,.0058,dot(footGap,footGap));
                    half below=1-smoothstep(.1,.45,max(abs(seat.x)-.46,abs(seat.y)));
                    foot=1-.34h*contact-.135h*below-.18h*damp;
                    sheen=.013h;
                }
                else if (_Kind > 3.5)
                {
                    // The summit posts and lookout use baked world coordinates in the old mesh.
                    float2 uv=an.y>.74h?w.xz:float2(an.x>an.z?w.z:w.x,w.y);
                    half3 stone=Noise(uv*.94);
                    half mottling=Noise(uv*.31).b;
                    if (_Kind > 6.5)
                    {
                        float height=w.y<4?w.y+14.075:w.y;
                        float row=height*3.85;
                        float2 joints=abs(frac(float2(uv.x*1.26+floor(row)*.5,row))-.5);
                        half fade=1-saturate(max(fwidth(uv.x)*3,fwidth(row)*2));
                        half joint=max(smoothstep(.47,.50,joints.x),smoothstep(.451,.50,joints.y))*fade;
                        half weather=(1-smoothstep(14.1,15.68,height+stone.b*.18))*(.52h+.6h*mottling);
                        paint=half3(.49h,.52h,.51h)+.105h*(stone.r-.5h)+.10h*(mottling-.5h);
                        paint*=1-.29h*joint*(1-smoothstep(.3,.75,an.y));
                        paint=lerp(paint,half3(.23h,.262h,.18h),weather*(.29h+.48h*dry));
                        ao=.84h+.16h*smoothstep(14.65,15.55,height);
                    }
                    else
                    {
                        half post=1-step(4.5h,_Kind);
                        half3 wood=Noise(lerp(uv*float2(.54,2.73),uv.yx*float2(.49,2.17),post));
                        paint=lerp(half3(.385h,.207h,.138h),half3(.545h,.27h,.154h),post);
                        paint=lerp(paint,half3(.455h,.261h,.18h),step(5.5h,_Kind));
                        paint*=.995h+.213h*(wood.g-.5h)+.139h*(mottling-.5h)+.079h*(wood.r-.5h);
                        paint=lerp(paint,half3(.335h,.267h,.209h),dry*(.26h+.56h*stone.b));
                        ao=.76h+.24h*smoothstep(15.52,15.95,w.y)-.085h*smoothstep(17.4,18.15,w.y);
                        reflected=.64h*smoothstep(17.1,17.9,w.y)*saturate(.53h-n.y);
                        sheen=.024h;
                    }
                }
                else
                {
                    float2 uv=an.y>.82h?w.xz:float2(an.x>an.z?w.z:w.x,w.y);
                    half3 detail=Noise(uv*.83);
                    half body=Noise(uv*.246).b;
                    half drip=Noise(uv*float2(1.31,.164)).b;
                    half low=1-smoothstep(.07h,.59h,w.y+(.52h-body)*.34h+(.51h-drip)*.23h);
                    half streak=saturate((drip-.35h)*1.61h+.32h*detail.b);
                    half dirt=saturate(low*(.46h+.53h*body)+smoothstep(1.48h,2.08h,w.y)*streak*.36h);
                    half pore=(detail.r-.5h)*.049h+(detail.b-.5h)*.042h+(body-.5h)*.062h;
                    if (_Kind < 1.5)
                    {
                        paint=half3(.906h,.893h,.848h)+pore;
                        paint*=1-(.082h+.205h*dry)*dirt-(.026h+.042h*dry)*streak;
                        paint=lerp(paint,half3(.37h,.41h,.265h),low*streak*(.175h+dry*.39h));
                        ao=.99h-.14h*smoothstep(1.83h,2.12h,w.y)-.11h*low;
                    }
                    else if (_Kind < 2.5)
                    {
                        paint=half3(.397h,.423h,.427h)+pore;
                        // Staggered grey masonry at the waterline.
                        float course=w.y*7.3;
                        float2 joint=abs(frac(float2(uv.x*1.9+floor(course)*.5,course))-.5);
                        half fade=1-saturate(max(fwidth(uv.x)*6.0,fwidth(w.y)*13.0));
                        half mortar=max(smoothstep(.473,.5,joint.x),smoothstep(.449,.5,joint.y));
                        paint*=1-.24h*mortar*fade*low;
                        paint=lerp(paint,half3(.252h,.297h,.193h),low*streak*(.31h+dry*.48h));
                        ao=1-.31h*low;
                    }
                    else
                    {
                        paint=half3(.245h,.291h,.322h)+pore*.78h;
                        paint=lerp(paint,half3(.29h,.327h,.258h),streak*dry*.43h);
                        sheen=.026h;
                        // Read only the inward-facing wood lining; keep the silhouette in grey tile.
                        if (w.y>17.5 && n.y<-.25)
                        {
                            float2 radial=w.xz-float2(3.553,-121.989);
                            float radius=length(radial);
                            float board=radius*5.45;
                            half seam=(1-smoothstep(.012,.045,abs(frac(board)-.5)))*
                                      (1-saturate(fwidth(board)*1.7));
                            half3 timber=Noise(float2(radial.x-radial.y,radius*3.25));
                            paint=half3(.316,.18,.128)*(1+.14h*(timber.g-.5h)+.10h*(timber.r-.5h)-.26h*seam);
                            paint=lerp(paint,half3(.266,.213,.154),dry*.57h);
                            reflected=.53h;
                            ao=.81h+.15h*smoothstep(1.4,2.18,radius);
                        }
                    }
                }
                Light sun=GetMainLight(TransformWorldToShadowCoord(w));
                half nl=saturate(dot(sun.direction,n));
                // Slot zero is the directional sun. Use the light colour and real-time
                // shadow directly; the deferred renderer does not fill per-object light lists.
                half3 key=sun.color*(lerp(.055h,1.0h,sun.shadowAttenuation)*nl);
                half3 sky=SampleSH(normalize(n+half3(0,.23h,0)));
                half3 deckReturn=(.18h*sky+.052h*sun.color)*half3(.96h,.93h,.86h);
                half3 light=(sky*ao+key+deckReturn*reflected)*foot;
                half3 h=SafeNormalize(sun.direction+GetWorldSpaceNormalizeViewDir(w));
                half3 rgb=FromPaint(saturate(paint))*light + key*(sheen*pow(saturate(dot(n,h)),26.0h));
                return half4(MixFog(rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

