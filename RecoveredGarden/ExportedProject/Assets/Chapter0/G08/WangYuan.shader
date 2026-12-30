Shader "Garden/Chapter0/G08 Study"
{
    Properties
    {
        [MainTexture] _BaseMap ("Print", 2D) = "white" {}
        [HideInInspector] _Cull ("Cull",Float) = 0
        [HideInInspector] _Cutoff ("Cutoff",Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Study"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            // Read-only season supplied by the project's existing ground vegetation rig.
            float _GardenTurfSeason;
            struct In
            {
                float4 p:POSITION;
                float3 n:NORMAL;
                half4 paint:COLOR;
                float2 uv:TEXCOORD0;
            };
            struct Vary
            {
                float4 pos:SV_POSITION;
                float3 w:TEXCOORD0;
                half3 n:TEXCOORD1;
                half4 paint:TEXCOORD5;
                float2 uv:TEXCOORD2;
                half fog:TEXCOORD3;
                float3 metric:TEXCOORD4;
            };
            Vary Vert(In a)
            {
                Vary o;
                VertexPositionInputs p=GetVertexPositionInputs(a.p.xyz);
                o.pos=p.positionCS; o.w=p.positionWS;
                o.metric=a.p.xyz;
                o.n=TransformObjectToWorldNormal(a.n);
                o.fog=ComputeFogFactor(o.pos.z);
                o.paint=half4(a.paint.rgb*a.paint.rgb,round(a.paint.a*255.0h));
                o.uv=a.uv;
                return o;
            }
            float Hash(float2 uv)
            {
                float3 f=frac(uv.xyx*float3(.1091,.1031,.0973));
                f+=dot(f,f.yzx+33.33);
                return frac((f.x+f.y)*f.z);
            }
            float Grain(float2 uv)
            {
                float2 p=floor(uv), t=frac(uv);
                t=t*t*(3.0-2.0*t);
                return lerp(lerp(Hash(p),Hash(p+float2(1,0)),t.x),
                            lerp(Hash(p+float2(0,1)),Hash(p+1),t.x),t.y);
            }
            // Physical units in the hall basis. The diagonal is carried across wall, timber and floor.
            half Window(float2 uv)
            {
                float2 q=abs(frac(uv)-.5);
                float2 rail=smoothstep(.019,.092,q);
                half ring=smoothstep(.009,.062,abs(max(max(q.x,q.y),.7071*(q.x+q.y))-.307));
                return (.13h+.87h*rail.x*rail.y)*(.54h+.46h*ring);
            }
            half SunPatch(float2 pt)
            {
                float2 a=float2(pt.x+.52*pt.y+.69,pt.y-.21*pt.x+.904);
                float2 fall=1-smoothstep(float2(1.12,.44),float2(1.71,.93),abs(a));
                return (.12h+.88h*Window(a*float2(2.46,2.40)))*fall.x*fall.y;
            }
            half WallLight(float2 p)
            {
                float2 a=float2(p.x+.49*(p.y-2.20),p.y-.116*p.x);
                float2 fall=1-smoothstep(float2(.85,.18),float2(1.61,.59),abs(a-float2(-.116,2.206)));
                return fall.x*fall.y*(.14h+.86h*Window(a*float2(2.8,2.9)));
            }
            half Contact(float2 q,float2 radius)
            {
                float2 d=max(abs(q)-radius,0);
                return saturate(1-dot(d,d)*180.0h);
            }
            half GrainLine(float2 t)
            {
                // Directional timber pores and staggered figure. Band-limit fine lines at a distance.
                half f=Grain(t*float2(3,14));
                float sk=t.y*195+f*4.6+t.x*3.7;
                half g=sin(sk)*saturate(1.0-fwidth(sk)*.24);
                return .86h+.28h*f+.06h*sin(sk*.314+t.x*1.653)+.065h*g;
            }
            half3 GardenPaper(half3 paper, float2 uv, int kind)
            {
                // A triptych in the paper of the three inward-facing leaves.
                // Its centre panel travels with the actual sliding door.
                float2 p=float2((.5-uv.x)*1.4,uv.y-.5);
                float x=p.x+1.4*(kind-11);
                float y=p.y;
                half summer=saturate(_GardenTurfSeason);
                half3 ink=lerp(half3(.43,.37,.27),half3(.23,.43,.39),summer);
                half3 col=paper*lerp(half3(1,.93,.79),half3(.83,.99,.92),summer);
                float h1=.08+.12*sin(3.7*x+.5)+.048*sin(12.4*x)+.022*sin(27.6*x);
                float h2=-.025+.12*sin(x*3.8-1.7)+.034*sin(x*13.8+.65);
                col=lerp(col,ink,.31h*(1-smoothstep(h1-.011,h1+.012,y)));
                col=lerp(col,ink,.42h*(1-smoothstep(h2-.009,h2+.009,y)));
                float shore=-.121+.016*sin(x*6.22)+.008*sin(x*31.1);
                float below=1-smoothstep(shore-.005,shore+.005,y);
                float glint=sin(y*284+2*sin(x*3))*sin(7*x+sin(y*167));
                col=lerp(col,paper*(.884+.071*glint),below*.84);
                col=lerp(col,half3(.76,.34,.15),1-smoothstep(.049,.061,length(p-float2(-.378,.205))+(kind==11?0:2)));
                if (kind==11)
                {
                    float r=abs(p.x);
                    float eave=.020+.075*pow(saturate(r/.244),3.0);
                    float ridge=.18-.14*sqrt(saturate(r/.224))+.051*pow(saturate(r/.242),3.0);
                    float tile=smoothstep(eave-.034,eave-.022,y)*(1-smoothstep(ridge,ridge+.008,y))*(1-smoothstep(.222,.251,r));
                    float pillar=1-smoothstep(.006,.013,min(abs(r-.139),abs(r-.069)));
                    pillar*=smoothstep(-.13,-.116,y)*(1-smoothstep(.013,.02,y));
                    float rail=(1-smoothstep(.159,.17,r))*(1-smoothstep(.006,.012,abs(y+.076)));
                    float stone=(1-smoothstep(.166,.21,r))*(1-smoothstep(.015,.021,abs(y+.120)));
                    float finial=(1-smoothstep(.005,.012,r))*(1-smoothstep(.029,.036,abs(y-.168)));
                    col=lerp(col,ink*.47,saturate(tile+pillar+rail+stone+finial)*.92);
                }
                else
                {
                    // Cool double silhouette of reeds at the edge of the water.
                    float ridge=-.17+.073*sin(8*x)+.041*sin(16*x+.85)+.013*sin(59*x);
                    col=lerp(col,ink*.75,.74*(1-smoothstep(ridge-.007,ridge+.013,y)));
                }
                return col;
            }
            half4 Frag(Vary a, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(a.n)*IS_FRONT_VFACE(face,1,-1);
                int kind=(int)round(a.paint.a);
                if(kind==8)
                {
                    half3 photo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,a.uv).rgb;
                    return half4(MixFog(photo*half3(.89,.867,.802)+.006h,a.fog),1);
                }
                half3 eye=GetWorldSpaceNormalizeViewDir(a.w);
                Light key=GetMainLight(TransformWorldToShadowCoord(a.w));
                half3 base=a.paint.rgb;

                float3 p=a.metric;
                half3 sky=max(SampleSH(n),half3(.105h,.115h,.123h));
                half nl=saturate(dot(n,key.direction));
                half3 direct=key.color*(.64h*nl*key.shadowAttenuation);
                half3 bounce=0;
                half gloss=.021h;
                float2 attr=float2(p.x+.64*p.z,p.y+.38*p.z);
                if (kind==0)
                {
                    base*=GrainLine(attr);
                    gloss=.034h;
                }
                else if (kind==1 || (kind>=10 && kind<=14))
                {
                    float2 edge=min(a.uv,1-a.uv);
                    half trans=saturate(min(edge.x,edge.y)*7);
                    base*=.92h+.09h*Grain(attr*116);
                    base*=lerp(half3(.821,.796,.743),half3(.902,.954,.965),saturate(_GardenTurfSeason));
                    bounce=.23h*sky+min(key.color,half3(1.25,1.25,1.25))*(.105h+.103h*trans);
                    if (kind>=10 && kind<=12)
                        base=GardenPaper(base,a.uv,kind);
                    else if (kind==13 || kind==14)
                    {
                        float2 q=(a.uv-.5)*float2(1.4,1);
                        float u=abs(q.x);
                        float ridge=.064*sin(11*q.x+kind)+.042*sin(17*q.x)+.018*sin(34*q.x)-.056;
                        float ridge2=.057*sin(10*q.x-kind)+.019*sin(q.x*25)-.083;
                        half3 wash=lerp(half3(.63,.43,.27),half3(.30,.53,.46),saturate(_GardenTurfSeason));
                        float mask=1-smoothstep(.192,.202,max(max(u,abs(q.y)),.707*(u+abs(q.y))));
                        base=lerp(base,wash,.42*mask*(1-smoothstep(ridge-.005,ridge+.005,q.y)));
                        base=lerp(base,wash,.42*mask*(1-smoothstep(ridge2-.005,ridge2+.005,q.y)));
                        if(kind==13)
                            base=lerp(base,half3(.77,.32,.115),1-smoothstep(.037,.043,length(q-float2(.048,.081))));
                    }
                    gloss=0;
                }
                else if (kind==2)
                {
                    base*=.84h+.16h*n.y;
                    gloss=.092h;
                    bounce=sky*.13h;
                }
                else if (kind==3)
                {
                    bounce=key.color*(.153h*saturate(-dot(n,key.direction)));
                    gloss=.01h;
                }
                else if (kind==5 || kind==6)
                {
                    float2 edge=min(a.uv,1-a.uv);
                    half mottling=.76h+.31h*Grain(p.xz*7.32)+.146h*Grain(p.xz*96);
                    base*=mottling*(.69h+.31h*saturate(28*min(edge.x,edge.y)));
                    if (kind==5)
                    {
                        float2 corner=min(p.xz+float2(2.51,1.92),float2(3.69,1.30)-p.xz);
                        float2 rel=p.xz-float2(.62615,-1.52125);
                        float2 desk=abs(rel);
                        float2 spread=float2(.36015,.16975);
                        float2 delta=desk-spread;
                        float2 side=abs(p.xz-float2(.608,-1.620))-float2(2.492,0);
                        half ao=(.43h+.57h*saturate(min(corner.x,corner.y)*2.84));
                        half penumbra=exp2(-5*(desk.x*desk.x+1.3*desk.y*desk.y));
                        half foot=Contact(delta,float2(.041,.043));
                        half leg=Contact(abs(side)-float2(.30,.092),float2(.0205,.0205));
                        // Shift the signed position before reflecting the four legs.
                        float2 sun=TransformWorldToObjectDir(key.direction,false).xz;
                        half cast=Contact(abs(rel+.087*sun)-spread,float2(.060,.053));
                        half underConsole=1-smoothstep(.10,.36,length(side*float2(.7,1)));
                        ao*=max(.22,1-.54*penumbra-.48*foot-.19*cast-.54*leg-.46*underConsole);
                        base*=ao;
                        half pool=SunPatch(p.xz)*(1-penumbra*.89);
                        bounce=half3(1.06,.831,.47)*pool*lerp(.82,1.17,saturate(_GardenTurfSeason));
                        gloss=.009+.043*pool;
                    }
                }
                else if (kind==19)
                {
                    // Weathered flagstone. The narrow bedding strips share this pass.
                    half season=saturate(_GardenTurfSeason);
                    half cloud=Grain(p.xz*float2(6.6,8.8));
                    half grit=Grain(p.xz*56);
                    half rim=1-smoothstep(.05h,.46h,a.uv.x);
                    half aged=rim*smoothstep(.40h,.75h,cloud*.72h+grit*.28h);
                    half3 damp=lerp(half3(.84,.72,.52),half3(.50,.76,.46),season);
                    half3 flag=lerp(half3(1.04,.99,.92),half3(.88,.97,1.01),season);
                    half3 bed=lerp(half3(.87,.84,.69),half3(.31,.60,.38),season);
                    base*=lerp(lerp(flag,damp,aged*.78),bed,a.uv.y)*(.675h+.38h*cloud+.25h*grit);
                    gloss=.012h;
                }
                else if (kind==9)
                {
                    float2 edge=min(a.uv,1-a.uv);
                    half ao=.68h+.32h*smoothstep(.0,.15,min(edge.x,edge.y));
                    half4 r=abs(p.x-half4(-.453,.263,1.032,1.690))-.149;
                    half4 t=abs(p.y-half4(2.281,2.287,2.322,2.326))-.451;
                    half4 shade=1-smoothstep(.001,.066,max(r,t));
                    half underFrame=max(max(shade.x,shade.y),max(shade.z,shade.w));
                    half underDesk=(1-smoothstep(.51,.88,abs(p.x-.616)))*(1-smoothstep(1.72,2.17,p.y));
                    float spread=Grain(p.xy*6.4);
                    half fibre=Hash(floor(p.xy*170));
                    base*=ao*(.867+.21*spread+.08*fibre)*(1-.42*underFrame-.27*underDesk);
                    half pool=WallLight(p.xy);
                    half season=saturate(_GardenTurfSeason);
                    bounce=lerp(half3(.42,.31,.173),half3(.46,.395,.218),season)*pool;
                    base*=lerp(half3(.91,.84,.76),half3(.90,.98,.95),season);
                    gloss=0;
                }
                else if (kind==15)
                {
                    float2 q=p.xz;
                    half ingrained=GrainLine(q);
                    half underSeal=Contact(q-float2(.824,-1.343),float2(.020,.021));
                    half underFolio=Contact(q-float2(.345,-1.409),float2(.07,.093));
                    half underVase=1-smoothstep(.045,.089,length(q-float2(.299,-1.645)));
                    // Project onto the two axes of the -66.12 degree inkstone base.
                    float2 tray=q-float2(.966,-1.588);
                    tray=float2(.4048*tray.x+.9144*tray.y,-.9144*tray.x+.4048*tray.y);
                    half underTray=Contact(tray*1.53,float2(.117,.196));
                    half underBrush=1-smoothstep(.002,.013,length((q-float2(.583,-1.295))*float2(.047,1)));
                    half wear=saturate(1-length((q-float2(.67,-1.335))*float2(2.67,9)));
                    half light=Window((q+float2(.52*q.y,-.21*q.x))*float2(3.57,4.9));
                    half pool=light*(1-smoothstep(.285,.981,q.x));
                    base*=ingrained*max(.29,1-.55*underFolio-.58*underTray-.52*underVase-.44*underSeal-.32*underBrush);
                    base=lerp(base,base*half3(1.28,1.35,1.36),wear);
                    bounce=half3(.84,.697,.51)*pool;
                    gloss=.028+.044*wear;
                }
                else if (kind==16)
                {
                    base*=GrainLine(p.yx)*(.51+.49*smoothstep(1.370,1.539,p.y));
                    bounce=half3(.46,.326,.185)*WallLight(p.xy);
                    gloss=.038;
                }
                else if (kind==17)
                {
                    half fibre=Hash(floor(p.xy*float2(197,372)));
                    base*=.868h+.20h*fibre;
                    bounce=half3(.21,.17,.09)*WallLight(p.xy);
                    gloss=.004;
                }
                else if (kind==18)
                {
                    // The scholar's stone has no paving seams; small worn edges catch window light.
                    half fleck=Grain(attr*float2(47,29));
                    half calcite=1-smoothstep(.012,.078,abs(fleck-.31h));
                    half wash=saturate((p.y-1.86)*5);
                    base*=lerp(half3(.54,.64,.56),half3(.91,.95,1),wash)*(.82+.32*fleck+.18*calcite);
                    gloss=.026;
                }
                else { gloss=.006h; }
                half3 h=SafeNormalize(eye+key.direction);
                half spec=gloss*pow(saturate(dot(n,h)),32.0h)*nl*key.shadowAttenuation;
                half3 col=base*(sky+direct+bounce)+spec*key.color;
                return half4(MixFog(col,a.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
