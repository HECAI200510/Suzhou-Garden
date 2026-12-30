using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Court02
{
    internal sealed partial class Masonry
    {
        float soil=-.091396f;
        public void Court(float ground=-.091396f){
            soil=ground;
            Rest();
            Finish(Flag,.91f);
            if(soil<.095f)for(int j=0;j<6;j++){
                Slab(P(X+(j-2.5f)*.5025f,(.104f+soil)*.5f-.005f,Z),P(.5f,.118f-soil,.351f),Var(0x626964),.007f);
            }
            // A narrow gravel collar. The sweep is behind the screen, at (2.89, 7.56).
            for(int i=0;i<8;i++)Slab(P(X+(i-3.5f)*.383f,soil-.003f,Z),P(.38f,.054f,.461f),Var(0x6c736d));
            Setback();
            Landing();
            Turn(false);
            Turn(true);
            Walls();
            Gatehouse();
            StreetGate();
            Thresholds();
            GardenEdges();
            InnerCourt();
            Apron();
        }
        // Two bands of small edge-set bricks enclose the tread. The gravel bedding lies below the joints.
        void Landing(){
            Finish(Flag,.28f);
            for(int i=0;i<9;i++){
                float z=9.86f+i*.297f;
                float mid=2.435f+(z-10f)*.081f;
                float w=i==0?2.98f:2.78f;
                Slab(P(mid,soil-.013f,z),P(w+.08f,.034f,.297f),C(0x434744),0);
                int n=i%2==0?4:5;
                float x=mid-w*.5f;
                for(int j=0;j<n;j++){
                    float end=j==n-1?mid+w*.5f:mid-w*.5f+(j+1-(i%2)*.5f)*w/4+Range(-.07f,.07f);
                    float h=Range(.011f,.014f);
                    Slab(P((x+end)*.5f,soil+h-.022f,z),P(end-x-.003f,.044f,.294f),Var(i%3==1?0x858882:0x8d9089,.085f),.005f);
                    x=end;
                }
                for(int d=-1;d<=1;d+=2){
                    Slab(P(mid+d*(w*.5f+.055f),soil-.004f,z),P(.106f,.043f,.295f),Var(0x5d6460),.004f);
                }
            }
            // Two low risers keep the walkable face inside the controller's skin.
            for(int k=0;k<2;k++)for(int i=-1;i<=1;i++){
                float x=2.48f+i*.838f;
                Slab(P(x,soil-.018f+k*.009f,10.063f-(x-2.46f)*.039f+k*.16f),P(.835f,.082f,.158f),Var(0x96978d),.006f,.0391f);
            }
        }
        // Piecewise quadratic turn. The right passage leads to the debris, the short leg ends before the east hall.
        // Share the actual last joint, including the slight skew at the turn.
        V westKerb,westJoint,eastJoint,eastKerb,turnIn,turnOut;
        void Turn(bool shortLeg){
            Finish(Flag,.48f);
            int d=shortLeg?1:-1;
            V Route(float t){
                if(t<.32f)return P(X+d*t*4.21f,soil,9.135f-.048f*t);
                float a=(t-.32f)/.68f;
                if(a<.49f){
                    float b=a/.49f;
                    float r=.81f;
                    return P(X+d*(1.3472f+r*Sin(b*PI*.5f)),soil,9.11964f-r*(1-Cos(b*PI*.5f)));
                }
                float v=(a-.49f)/.51f;
                return P(X+d*(2.1572f+(shortLeg?-.085f:.15f)*v-.085f*Sin(PI*v)),soil,8.30964f-v*(shortLeg?1.79f:3.56f));
            }
            V Edge(float t,float across){
                V p=Route(t);V tangent=(Route(t+.001f)-Route(t-.001f)).normalized;
                V outwards=d*V.Cross(tangent,U);
                float span=Lerp(.602f,shortLeg?.43f:.535f,SmoothStep(0,1,InverseLerp(.27f,.73f,t)));
                return p+outwards*(span*across);
            }
            // Brick edging and staggered pale flags follow the same tangent at every seam.
            int rows=shortLeg?14:19;
            float TimeAt(int j){
                if(j<=4)return .32f*j/4;
                if(j<=9)return .32f+.3332f*(j-4)/5;
                return .6532f+.3468f*(j-9)/(rows-9);
            }
            for(int j=0;j<rows;j++){
                float t=TimeAt(j),s=TimeAt(j+1);
                if(!shortLeg && j==rows-1){
                    westKerb=Edge(s,1);westJoint=Edge(s,.835f);
                    eastJoint=Edge(s,-.835f);eastKerb=Edge(s,-1);
                }
                if(shortLeg && j==rows-1){
                    turnIn=Edge(s,-1);turnOut=Edge(s,1);
                }
                float split=j%2==0?.15f:-.24f;
                V E(float u,float v)=>Edge(u,v);
                void Patch(float a,float b,Color c,float top){
                    V off=U*top;
                    var x=E(t,a)+off;var y=E(s,a)+off;var z=E(s,b)+off;var w=E(t,b)+off;
                    V centre=(x+y+z+w)*.25f;
                    V Inner(V p)=>V.MoveTowards(p,centre,.007f)+U*.004f;
                    var ix=Inner(x);var iy=Inner(y);var iz=Inner(z);var iw=Inner(w);
                    Face(ix,iy,iz,iw,c);
                    Face(x,y,iy,ix,c*.68f);Face(y,z,iz,iy,c*.71f);Face(z,w,iw,iz,c*.69f);Face(w,x,ix,iw,c*.62f);
                    if(b>=1)Face(z-U*.038f,w-U*.038f,w,z,c*.65f);
                    if(a<=-1)Face(y-U*.038f,x-U*.038f,x,y,c*.62f);
                    if(j==rows-1)Face(y-U*.038f,z-U*.038f,z,y,c*.55f);
                }
                Patch(-1,-.835f,Var(0x606966),.01f);
                Patch(-.835f,split,Var(0x898c85,.075f),.01f);
                Patch(split,.835f,Var(0x858b87,.07f),.01f);
                Patch(.835f,1,Var(0x676f6e),.01f);
                if(j<9){
                    // Reuse the same two random samples per stone. The tight bend takes five, not twenty-five.
                    for(int k=0;k<5;k++){
                        int i=5*j+k;
                        float a=Sin(i*2.41f+d),b=Cos(i*3.61f+d);
                        V p;
                        if(j<4){
                            float u=Lerp(t,s,(k+.54f+.11f*a)*.2f);
                            float gap=(i%2==0?.061f:.129f)+.021f*b+(j==1?.043f:0);
                            p=E(u,-1)-F*gap;
                        }else if(j==4){
                            p=E(.32f+.3332f*(k+.46f)*.2f,-1.078f-.023f*b);
                        }else{
                            // The surplus collects below the drip line, with two open breaks for the roots.
                            float v=(j-5)*.401f+k*.066f+.007f*b;
                            p=shortLeg?P(5.319f+.078f*a,soil,4.893f+v):
                                P(1.287f+.835f*v-.063f*a,soil,5.584f+.541f*v+.097f*a);
                        }
                        float w=j==4?.021f:.031f+.009f*a;
                        float depth=j==4?.021f:.028f-.007f*b;
                        float h=.018f+.007f*b;
                        int tone=j>=5?0x696e5b:b>.41f?0x858572:0x5f6559;
                        Pebble(p+U*(h*.22f),w,h,depth,Var(tone,.12f),5);
                    }
                }
            }
        }
        void Pebble(V p,float w,float h,float d,Color col,int n=6){
            float turn=Range(0,PI);
            V a=P(0,0,0),b=a;
            for(int j=0;j<=n;j++){
                float t=j*PI*2/n+turn;
                var f=P(w*Cos(t),0,d*Sin(t));
                V x=p+f-U*(h*.57f),y=p+f*.68f+U*(h*.63f);
                if(j>0){Face(a,x,y,b,col,.69f);Tri(b,y,p+U*h,col*1.05f);}
                a=x;b=y;
            }
        }
        void Walls(){
            void Base(V a,V b,int steps){
                V along=(b-a).normalized,cross=V.Cross(along,U);float length=V.Distance(a,b);
                Finish(Slate,1);
                for(int i=0;i<steps;i++){
                    V p=V.Lerp(a,b,(i+.5f)/steps);
                    Block(p+U*(soil+.055f),along*(length/steps-.001f),U*.135f,cross*.157f,Var(0x545c59),.005f);
                    Block(p+U*(soil+.168f),along*(length/steps-.001f),U*.095f,cross*.114f,Var(0x737973),.004f);
                    Block(p+U*(soil+.226f),along*(length/steps),U*.031f,cross*.132f,Var(0x8d8c7f),.004f);
                }
            }
            Base(P(-.935f,0,8.12f),P(-.176f,0,10.44f),6);
            Base(P(5.676f,0,8.119f),P(4.714f,0,10.053f),5);
            // Return behind the white wing instead of ending in the middle of the sketch view.
            Base(P(5.55433f,0,2.60f),P(5.657f,0,8.252f),5);
            Base(P(-.798f,0,5.055f),P(-.78f,0,6.159f),3);
        }
        void Gatehouse(){
            // Pillar sleeves share the existing gate axis, including its 2.24 degree skew.
            const float angle=.0391f;
            V G(float x,float y,float z)=>P(x,y,z-.03914f*(x-2.46f));
            for(int side=-1;side<=1;side+=2){
                float x=side<0?1.05f:3.8955f;
                Finish(Flag,.86f);
                void Foot(float y,float height,float w,float dep,int tone){
                    Slab(G(x,soil+y,10.139f),P(w,height,dep),C(tone),.006f,angle);
                }
                Foot(.046f,.11f,.4f,.322f,0x626a65);
                Foot(.112f,.037f,.366f,.28f,0x929285);
                Foot(.174f,.103f,.336f,.242f,0x6e746f);
                Foot(.238f,.031f,.353f,.273f,0x888979);
                Finish(Post,.1f);
                Slab(G(x,(soil+.251f+1.938f)*.5f,10.139f),P(.286f,1.696f-soil,.182f),C(0x56382c),.012f,angle);
                Slab(G(x-side*.123f,1.113f,10.037f),P(.019f,1.344f,.028f),C(0x82543d),.002f,angle);
                for(int k=0;k<3;k++){
                    Finish(Beam);
                    Slab(G(x,1.752f+k*.052f,10.135f),P(.335f+k*.075f,.055f,.237f+k*.05f),C(k==1?0x866449:0x55392e),.004f,angle);
                }
                // Capped, reeded brick jambs stop outside the original side door cutout.
                float z=side<0?6.13f:8.265f;
                Finish(Slate,.66f);
                for(int row=0;row<15;row++){
                    Slab(P(-.829f,.172f+row*.13f,z),P(.087f,.13f,.126f),Var(0x727570),.004f);
                }
                Slab(P(-.783f,1.08f,z),P(.027f,1.944f,.027f),C(0x979487),.003f);
            }
            Finish(Beam);
            Slab(G(2.47f,1.902f,10.114f),P(2.846f,.102f,.181f),C(0x593e32),.009f,angle);
            Slab(G(2.47f,1.869f,10.014f),P(2.846f,.019f,.029f),C(0x976d49),.003f,angle);
            Finish(Slate,.22f);
            Slab(P(-.823f,2.146f,7.201f),P(.148f,.155f,2.372f),C(0x646b69),.009f);
            Slab(P(-.806f,2.244f,7.201f),P(.202f,.05f,2.493f),C(0x929184),.007f);
            Finish(Flag,.8f);
            Slab(P(-.738f,soil-.011f,7.201f),P(.336f,.076f,1.986f),C(0x888981),.009f);
        }
        // The back of the street gate is within the 1 m orbit when the visitor turns round.
        // All trim follows the slant of Mesh5217. The door remains sealed by its own original collider.
        void StreetGate(){
            const float r=.03914f;
            V W(float u,float y,float z=0)=>P(2.767f+u,y,12.372f-u*r-z);
            void Panel(float u,float y,float z,float w,float height,float deep,int wood,float bevel=.003f){
                Slab(W(u,y,z),P(w,height,deep),C(wood),bevel,r);
            }
            Finish(Flag,.69f);
            for(int side=-1;side<=1;side+=2){
                Panel(side*1.811f,soil+.113f,.052f,1.674f,.248f,.126f,0x656c69);
                Panel(side*1.811f,soil+.245f,.057f,1.674f,.036f,.143f,0x898c81);
                Panel(side*.94f,soil+.098f,.066f,.238f,.213f,.207f,0x797a73);
            }
            Panel(0,soil+.046f,.036f,1.83f,.113f,.204f,0x87867e);
            Panel(0,soil+.024f,.172f,1.96f,.068f,.191f,0x82867f);
            Finish(Beam);
            Panel(0,2.067f,.088f,2.212f,.143f,.189f,0x47332a,.007f);
            Panel(0,1.996f,.111f,2.125f,.048f,.191f,0x735541);
            Panel(0,1.946f,.071f,2.03f,.067f,.102f,0x46362d);
            Panel(0,1.909f,.096f,1.78f,.019f,.081f,0xa57f51);
            for(int d=-1;d<=1;d+=2){
                float mid=d*.438f;
                Finish(Post);
                Panel(d*.939f,1.029f,.061f,.14f,1.831f,.119f,0x543d30);
                Panel(d*.886f,1.026f,.129f,.021f,1.837f,.029f,0x855f43);
                for(int k=0;k<6;k++){
                    float u=d*(.077f+k*.144f);
                    Slab(W(u,.956f,.021f),P(.144f,1.905f,.084f),Var(0x623d30,.061f),.006f,r);
                }
                Panel(d*.038f,.952f,.075f,.065f,1.878f,.039f,0x52392c);
                Panel(d*.823f,.952f,.075f,.072f,1.878f,.039f,0x52392c);
                Finish(Beam);
                foreach(float y in new[]{.125f,.614f,1.754f})Panel(mid,y,.072f,.849f,.084f,.045f,0x51382c);
                for(int k=0;k<4;k++){
                    float u=d*(.113f+k*.218f);
                    Panel(u,1.807f,.12f,.072f,.117f,.11f,0x80553c);
                }
                Finish(Metal);
                V plate=W(d*.159f,1.064f,.088f);
                Arc(plate,.001f,.068f,.026f,0,2*PI,12,C(0x987348));
                Arc(plate,.059f,.072f,.032f,0,2*PI,12,C(0x594934));
                Arc(plate-U*.067f-F*.026f,.049f,.061f,.018f,0,2*PI,18,C(0xbd925b));
                // Narrow fixed side lights, set into whitewashed wall above a stone apron.
                float centre=d*1.72f;
                Finish(Lime);
                Panel(centre,1.119f,.003f,1.013f,.849f,.059f,0x3f423a);
                Finish(Beam);
                foreach(int a in new[]{-1,1}){
                    Panel(centre,1.119f+a*.413f,.047f,1.125f,.061f,.139f,0x654636);
                    Panel(centre,1.119f+a*.362f,.045f,.954f,.032f,.102f,0xa28b6a);
                    Finish(Post);
                    Panel(centre+a*.491f,1.119f,.051f,.058f,.807f,.086f,0x604236);
                }
                for(int j=-3;j<=3;j++){
                    float u=centre+j*.134f;
                    Panel(u,1.119f,.048f,.018f,.714f,.037f,0x95846b);
                    if(j==3)continue;
                    foreach(int k in new[]{-1,1}){
                        Rod(W(u,1.119f,.062f),W(u+.067f,1.119f+k*.119f,.062f),.015f,.021f,C(0xb2a07f));
                        Rod(W(u+.067f,1.119f+k*.119f,.062f),W(u+.134f,1.119f,.062f),.015f,.021f,C(0xb2a07f));
                        Panel(u+.067f,1.119f+k*.241f,.054f,.134f,.016f,.035f,0xab9573);
                    }
                }
            }
            // Deep fascia and exposed rafter ends darken the soffit from inside the garden.
            Finish(Beam);
            Panel(0,1.938f,2.545f,5.596f,.095f,.095f,0x513a2e);
            Panel(0,2.022f,2.551f,5.642f,.081f,.124f,0x6b5343);
            Panel(0,2.077f,2.568f,5.686f,.028f,.151f,0x373f40);
            Finish(Tile,.12f);
            for(int j=-18;j<=18;j++){
                V end=W(j*.151f,2.105f,2.649f);
                var c=Var(0x3e474a,.08f);
                Arc(end,.004f,.055f,.072f,0,2*PI,10,c);
                Arc(end,.043f,.056f,.082f,0,2*PI,10,c*1.42f);
                Arc(end,.001f,.014f,.09f,0,2*PI,8,c*1.71f);
            }
        }
        void Thresholds(){
            Finish(Flag,.71f);
            // The white section of the round door stops above the soil. Return its stone foot beneath the opening.
            Slab(P(-1.059f,(soil+.107f)*.5f,7.195f),P(.536f,.115f-soil,2.768f),C(0x6b706a),.007f);
            Slab(P(-.746f,(soil+.091f)*.5f,7.195f),P(.226f,.094f-soil,2.305f),C(0x85877c),.005f);
            Slab(P(-.584f,soil+.015f,7.195f),P(.135f,.105f,2.126f),C(0x737873),.007f);
            for(int i=-2;i<=2;i++)
                Slab(P(-.463f,soil+.001f,7.195f+i*.369f),P(.117f,.069f,.365f),Var(0x878b84),.004f);
            // Six old treads are replaced by a continuous passage into the tree court.
            // Keep the unrelated brick and rock variation identical on the other side.
            for(int i=0;i<12;i++)rng.NextDouble();
            // Run the three old flags off the actual oblique joint. Keep a soil strip along the wall.
            V Pt(float x,float z)=>P(x,soil,z);
            V a=Pt(4.147f,6.139f),b=Pt(5.062f,6.205f);
            V c=Pt(4.281f,5.823f),d=Pt(5.107f,5.786f);
            Pave(turnIn,turnOut,b,a,Var(0x888c81),.016f);
            Pave(a,b,d,c,Var(0x808678),.014f);
            Pave(c,d,Pt(5.146f,5.534f),Pt(4.458f,5.423f),Var(0x737b6d),.015f);
            // Heel course under the inward-facing pier. It belongs to the court at the back of the screen.
            Finish(Slate,.72f);
            V ax=P(.8048f,0,.5935f),perp=P(-.5935f,0,.8048f);
            for(int i=0;i<6;i++){
                V p=P(3.54f,soil,6.309f)-ax*(.227f+.457f*i);
                Block(p+U*.131f,ax*.456f,U*.284f,perp*.23f,Var(0x69706e),.006f);
                Block(p+U*.279f,ax*.457f,U*.031f,perp*.248f,Var(0x949388),.006f);
            }
            Finish(Flag,.58f);
            // Recessed side panels in the covered threshold are a dry floor, away from the drain.
            foreach(int side in new[]{-1,1})for(int i=0;i<7;i++){
                float z=10.51f+i*.295f;
                float x=2.63f+(z-11.5f)*.081f+side*2.055f;
                for(int j=-1;j<=1;j+=2)
                    Slab(P(x+j*.265f,soil-.012f,z),P(.526f,.047f,.292f),Var(0x7a817e),.005f);
            }
        }
        void GardenEdges(){
            Finish(Flag,.69f);
            // Bed and sunken lake-stone footings follow the outer perimeter, free of the camera's side route.
            V[] beds={P(4.92f,soil,8.68f),P(-.54f,soil,8.36f),P(1.14f,soil,8.196f),P(3.83f,soil,8.215f),P(5.302f,soil,7.39f),P(2.48f,soil,5.92f),P(1.695f,soil,5.38f)};
            for(int i=0;i<beds.Length;i++){
                V p=beds[i];
                float k=i==0||i==4?1f:.60f;
                for(int j=0;j<13;j++){
                    V q=p+P(Range(-.29f,.29f)*k,-.018f,Range(-.22f,.22f)*k);
                    Pebble(q,Range(.044f,.137f)*k,Range(.062f,.16f)*k,Range(.064f,.175f)*k,Var(0x707568,.15f),7);
                }
            }
        }
        // Low broken flags between two surveyed cross sections. The bevel catches light even in the arcade shade.
        void Pave(V a,V b,V c,V d,Color tint,float top,float edge=.011f){
            V ctr=(a+b+c+d)*.25f;
            V Inset(V p)=>V.MoveTowards(p,ctr,edge)+U*top;
            V s=Inset(a),t=Inset(b),u=Inset(c),v=Inset(d);
            Face(s,t,u,v,tint);
            void Lip(V x,V y,V l,V r){
                float h=top-.008f;
                V p=x+U*h,q=y+U*h;
                Face(p,q,r,l,tint*1.05f,.74f);
                Face(x-U*.012f,y-U*.012f,q,p,tint*.81f,.65f);
            }
            Lip(a,b,s,t);Lip(b,c,t,u);Lip(c,d,u,v);Lip(d,a,v,s);
        }
        // An incomplete curve of old kerbs opens on the garden side. Soil returns to grade under the grasses.
        void RootBed(V centre,float rx,float rz,float angle,int n,float high){
            V Ray(float t){
                float x=Cos(t)*rx,z=Sin(t)*rz;
                return P(x*Cos(angle)+z*Sin(angle),0,z*Cos(angle)-x*Sin(angle))*
                       (1+.064f*Sin(3*t+.7f)+.042f*Cos(5*t));
            }
            Finish(Flag,.89f);
            V prev=Ray(0);
            for(int i=0;i<n;i++){
                float t=(i+1)*2*PI/n;
                V next=Ray(t);
                var a=centre+prev;var b=centre+next;
                V inA=centre+prev*.75f,inB=centre+next*.75f;
                if(n==9)Tri(centre+U*(high*.59f),inA+U*.018f,inB+U*.018f,Var(0x594d39,.075f));
                else Face(centre+prev*.49f-U*.004f,centre+next*.49f-U*.004f,inB+U*.018f,inA+U*.018f,Var(0x5b563e),.85f);
                Face(a-U*.006f,b-U*.006f,inB+U*.018f,inA+U*.018f,Var(0x555137),.77f);
                if(i<n-2 && i!=1){
                    Pave(V.Lerp(a,b,.009f),V.Lerp(a,b,.988f),V.Lerp(inB,inA,.009f),V.Lerp(inA,inB,.011f),
                        Var(i%4==1?0x666f62:0x787d71,.09f),high*Range(.78f,1.08f));
                }else{
                    Pebble((a+b)*.5f,.108f,high*.64f,.089f,Var(0x616757),6);
                }
                prev=next;
            }
        }
        void InnerCourt(){
            Finish(Flag,.38f);
            V Pt(float x,float z)=>P(x,soil,z);
            // Paired verges from the narrow throat to a broad resting stone, then bend past the lattice pieces.
            V[] west={westJoint,Pt(-.32f,4.39f),Pt(-.293f,3.99f),Pt(-.327f,3.63f),Pt(-.414f,3.14f),
                Pt(-.56f,2.77f),Pt(-.734f,2.43f),Pt(-1.052f,2.09f),Pt(-1.274f,1.71f),Pt(-1.407f,1.305f),
                Pt(-1.436f,.853f),Pt(-1.358f,.393f),Pt(-1.226f,.126f)};
            V[] east={eastJoint,Pt(.651f,4.39f),Pt(.678f,3.98f),Pt(.724f,3.571f),Pt(.655f,3.025f),
                Pt(.465f,2.652f),Pt(.021f,2.259f),Pt(-.482f,1.892f),Pt(-.651f,1.537f),Pt(-.69f,1.21f),
                Pt(-.578f,.894f),Pt(-.426f,.539f),Pt(-.351f,.219f)};
            for(int i=0;i<west.Length-1;i++){
                V a=west[i],b=west[i+1],c=east[i+1],d=east[i];

                var tone=Var(i%3==0?0x96978d:0x848981,.064f);
                float level=Range(.013f,.017f);
                if(i==0)level=.014f;
                if(i==1||i==4||i==5||i==8||i==10){
                    float k=i==5?.48f:i==10?.33f:.61f;
                    V m=V.Lerp(a,d,k),n=V.Lerp(b,c,k+.07f);
                    Pave(a,b,n,m,tone,level);
                    Pave(m,n,c,d,Var(0x949788),level+.002f);
                }else Pave(a,b,c,d,tone,level);
                if(i<2){
                    V l=i==0?westKerb:V.LerpUnclamped(a,d,-.083f),r=V.LerpUnclamped(b,c,-.083f);
                    Pave(l,r,b,a,C(i==0?0x656d69:0x606964),.014f,.005f);
                }else{
                    V l=V.LerpUnclamped(a,d,-.083f),r=V.LerpUnclamped(b,c,-.083f);
                    Pave(l,r,b,a,Var(0x5d6863),.018f,.005f);
                    if(i==4||i==5||i==9||i==10){
                        for(int j=0;j<5;j++){
                            float t=(j+.48f+.12f*Sin(i+j*3.9f))*.2f;
                            V q=V.Lerp(l,r,t)-R*Range(.014f,.053f);
                            float w=.036f+.009f*Sin(j*4.6f+i);
                            Pebble(q,w,Range(.014f,.032f),.068f-w,Var(j%3==1?0x717b71:0x92917c,.16f),5);
                        }
                    }
                }
            }
            // A narrow dark border widens where the path sweeps around the fragments.
            // Keep a separate seed so the existing beds, stones and steps stay identical.
            var original=rng;rng=new System.Random(52137);
            Finish(Flag,.82f);
            V Outer(int i){
                if(i==0)return eastKerb;
                float width=i==5?.112f:i==6?.146f:i==7?.131f:i==8?.105f:i<5?.072f:.059f;
                return V.LerpUnclamped(west[i],east[i],1+width);
            }
            for(int i=0;i<east.Length-1;i++){
                V a=east[i],b=east[i+1],c=Outer(i+1),d=Outer(i);
                Pave(a,b,c,d,Var(i==6||i==7?0x535e5b:0x646d67,.075f),.014f,.005f);
                // Short runs of split river stones set below the walking surface.
                if(i<4||i>8)continue;
                int n=i==4?5:i==5?7:i==6?8:i==7?6:4;
                for(int j=0;j<n;j++){
                    float t=(j+.44f+Range(-.06f,.06f))/n;
                    float k=j%2==0?.35f:.65f;
                    V p=V.Lerp(V.Lerp(a,b,t),V.Lerp(d,c,t),k);
                    Pebble(p,Range(.022f,.032f),Range(.023f,.031f),Range(.023f,.034f),
                        Var(j%3==1?0x737c74:0x9e9b86,.095f),5);
                }
            }
            rng=original;
            RootBed(Pt(.470f,-.550f),.702f,.609f,.22f,13,.069f);
            RootBed(Pt(4.085f,8.115f),.383f,.316f,-.38f,9,.049f);
            // Two low returns below the inclined arcade. Keep the sweep and shears on the original soil.
            Finish(Slate,.79f);
            V along=P(.8048f,0,.5935f),across=P(-.5935f,0,.8048f);
            for(int i=0;i<8;i++){
                V p=Pt(3.54f,6.309f)-along*(.172f+.343f*i)+across*.178f;
                Block(p+U*.018f,along*.34f,U*.072f,across*.126f,Var(0x74786b),.006f);
            }
            // Flat stones lead out under the eaves, leaving the pickup axis free.
            Pave(turnIn,Pt(4.147f,6.139f),Pt(3.525f,6.41f),Pt(3.721f,6.683f),Var(0x84887b),.017f);
            Pave(Pt(3.704f,6.685f),Pt(3.521f,6.428f),Pt(3.185f,6.546f),Pt(3.26f,6.824f),Var(0x797f77),.016f);
        }
        // Mesh4721, static batch 54. Its plaster starts 167 mm above the bed.
        // The lower face is wider than the cap, including the short return below the side post.
        void SillCourse(V a,V b,int count,float width){
            V d=(b-a).normalized,n=V.Cross(d,U);float pitch=(b-a).magnitude/count;
            Finish(Slate,.94f);
            for(int i=0;i<count;i++){
                V s=V.Lerp(a,b,(i+.5f)/count);
                Block(s+U*.058f,d*(pitch-.002f),U*.161f,n*width,Var(0x515c5c),.005f);
                Block(s+U*.172f,d*(pitch-.0015f),U*.074f,n*(width-.042f),Var(0x737970),.004f);
                Block(s+U*.211f,d*pitch,U*.024f,n*(width-.009f),Var(0x83867b),.005f);
            }
        }
        void Apron(){
            V P0(float x,float z)=>P(x,soil,z);
            V corner=P0(.9853f,4.410f);
            SillCourse(corner,P0(2.656f,1.7556f),7,.202f);
            SillCourse(P0(.916f,4.383f),P0(1.345f,4.7f),1,.226f);
            SillCourse(P0(-.835f,3.386f),P0(-.798f,5.055f),4,.174f);
            SillCourse(P0(-1.417f,3.29f),P0(-.765f,3.4f),2,.163f);
            // Courtyard end of the main path. A split fan opens to the round stepping stones.
            V a=P0(-1.226f,.126f),b=P0(-.351f,.219f);
            V c=P0(-.389f,-.13f),d=P0(-1.32f,-.188f);
            Finish(Flag,.59f);
            V cut=V.Lerp(a,b,.47f),gap=V.Lerp(d,c,.32f);
            Pave(a,d,gap,cut,Var(0x777d73),.018f);
            Pave(c,b,cut,gap,Var(0x909283),.014f);
            // A staggered seam in the shaded drain. Leave the bright sill under the hexagonal window free.
            Finish(Flag,.91f);
            V edge=(P0(2.656f,1.7556f)-corner).normalized;
            V cross=V.Cross(edge,U);
            for(int j=0;j<9;j++){
                V p=corner+edge*(.21f+.302f*j)-cross*.162f;
                Block(p+U*.003f,edge*.295f,U*.052f,cross*.124f,Var(0x6a7467,.12f),.006f);
                if(j==2||j==6)continue;
                for(int k=-2;k<=2;k++){
                    V q=p+edge*(k*.059f)-cross*Range(.097f,.137f);
                    Pebble(q,Range(.024f,.043f),Range(.018f,.039f),Range(.029f,.057f),Var(0x818570,.21f),5);
                }
            }
            // Break the bare rectangles beside the two entrance posts into shallow washed stone beds.
            for(int j=0;j<2;j++){
                V toe=j==0?P0(.583f,9.856f):P0(4.312f,9.754f);
                for(int i=0;i<9;i++){
                    V p=toe+P(Range(-.208f,.208f),-.012f,Range(-.134f,.109f));
                    Pebble(p,Range(.052f,.155f),Range(.056f,.109f),Range(.07f,.111f),Var(0x6c7165,.16f),6);
                }
            }
            // Close the plaster return under the angled gallery. Leave a gap beside the old treads.
            SillCourse(P0(3.64f,6.303f),P0(5.283f,3.693f),3,.172f);
            // Feather damp grit below the surface at each rim. The centre beneath the broom stays clear.
            Finish(Flag,.97f);
            void Wash(V centre,V along,V across,float high,int count=14){
                V Rim(int i){
                    float a=(i%count)*(2*PI/count);
                    float ripple=Sin(a)*(.135f*Cos(3*a+centre.z)+.16f*Sin(5*a+centre.x));
                    return centre+(along*Cos(a)+across*Sin(a))*(1+ripple)-U*(.005f-.009f*ripple);
                }
                V p=Rim(0);
                for(int i=1;i<=count;i++){
                    V q=Rim(i);
                    Tri(q,p,centre+U*high,C(0x3e5836));
                    pigment[pigment.Count-1]=C(0x595038);
                    p=q;
                }
            }
            Wash(P0(1.98f,5.778f),P(.96f,0,.652f),P(-.314f,0,.437f),.012f,24);
            Wash(P0(5.365f,5.792f),F*1.275f,-R*.167f,.012f);
            Wash(P0(3.572f,8.368f),R*.596f,F*.216f,.011f);
            Wash(P0(1.363f,8.384f),R*.562f,F*.19f,.01f);
        }
    }
}
