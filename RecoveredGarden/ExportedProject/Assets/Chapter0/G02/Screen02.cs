using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
namespace Court02
{
    internal sealed partial class Masonry
    {
        static readonly V O=P(X,Y,Z);
        // Jagged, bonded fracture. The old collider stays centred on the remaining mass.
        float Roofline(float u){
            if(u<-.82f)return 2.1f;
            if(u<-.7f)return 1.54f;
            if(u<-.45f)return 1.35f;
            if(u<-.27f)return 1.19f;
            if(u<.15f)return .85f;
            if(u<.48f)return .66f;
            if(u<.655f)return .808f;
            if(u<.99f)return .625f;
            return .53f;
        }
        void Fracture(V p, bool keep, float delay=-1, bool loose=false){
            Rest();if(keep)return;
            var goal=P(Clamp(p.x,1.25f,3.65f),.202f,Z);
            float t=delay>0?delay:.012f+.42f*(p.y-.33f)+Range(0,.068f);
            if(loose){
                float theta=Range(-.155f,.155f);
                // All four corners of the rolled, tilted stone meet the top of the bed.
                float cs=Cos(theta),sn=Abs(Sin(theta));
                float lowest=.84f*(.0405f*cs*cs+.14f*sn*cs+.082f*sn);
                goal=P(p.x+Range(-.089f,.075f)-(p.y>1.21f?.705f:0),soil+lowest-.006f,p.y>1.21f?8.307f:8.36f+Range(-.091f,.115f));
                From(p,goal,t,theta,.84f,.26f);
            }else From(p,goal,t,Range(-.88f,.88f),0f,.225f);
        }
        public void Screen(float ground=-.091396f){
            soil=ground;
            Finish(Flag,1);
            // Broad foundation and water table. Short joints alternate with the courses above.
            for(int i=0;i<5;i++){
                Slab(P(X+(i-2)*.603f,.153f,Z),P(.601f,.108f,.348f),Var(0x626864),.009f);
            }
            Slab(P(X,.212f,Z),P(2.94f,.033f,.308f),C(0x8e8c7e));
            Finish(Slate,.86f);
            for(int i=0;i<9;i++)Slab(P(X+(i-4)*.316f,.267f,Z),P(.315f,.087f,.259f),Var(0x555956));
            Slab(P(X,.32f,Z),P(2.86f,.039f,.274f),C(0x7c7e75));
            const float dz=.163f;
            // A double splay around the opening, cut from horizontal brick courses.
            for(int row=0;row<16;row++){
                float y0=Y+(row-8)*.081f,y1=y0+.081f,cy=(y0+y1)*.5f;
                bool edge=row==0||row==15;
                for(int side=-1;side<=1;side+=2){
                    float x0=Opening(y0),x1=Opening(y1),x=Max(x0,x1);
                    float end=1.267f;
                    int i=0;
                    while(x<end-.001f){
                        var next=Min(end,x+((row%2==0&&i==0)?.161f:.304f)+Range(-.028f,.028f));
                        if(end-next<.116f)next=end;
                        float cx=X+side*(x+next)*.5f;
                        V p=P(cx,cy,Z);
                        bool keep=cy<Roofline(cx-X);
                        if(side==1 && row>=3 && cy>=Roofline(next-.009f)+.031f)keep=false;
                        Fracture(p,keep,-1,!keep && (row==8&&i==1 || row==12&&i==0 && side>0 || row==6&&i==2&&side>0));
                        Finish(edge?Slate:Lime,edge?.82f:.37f);
                        var color=edge?Var(0x777b74):Var(0xc3c0b1,.028f);
                        if(keep&&Roofline(cx-X)-cy<.11f)color*=.77f;
                        float deep=dz+Range(-.0015f,.0015f);
                        if(i==0&&x>.001f){
                            V a=P(X+side*x0,y0,Z),b=P(X+side*next,y0,Z);
                            V c=P(X+side*next,y1,Z),d=P(X+side*x1,y1,Z);
                            V z=F*deep*.5f;
                            foreach(int k in new[]{1,-1}){
                                V h=z*k;
                                Face(a+h,b+h,c+h-U*.002f,d+h-U*.002f,color,.97f);
                                Face(c+h-U*.002f,d+h-U*.002f,d+h,c+h,color*.76f);
                            }
                            Face(a-z,b-z,b+z,a+z,color*.68f);Face(d-z,c-z,c+z,d+z,color*.79f);
                            Face(a-z,d-z,d+z,a+z,color*.72f);Face(b-z,c-z,c+z,b+z,color*.82f);
                        }else{
                            Slab(p,P(next-x,.081f,deep),color,.0027f);
                        }
                        x=next;i++;
                    }
                    V post=P(X+side*1.318f,cy,Z);
                    Fracture(post,cy<Roofline(post.x-X));
                    Finish(Slate,.87f);
                    Slab(post,P(.103f,.081f,.204f),Var(0x747973,.06f),.003f);
                    foreach(int k in new[]{1,-1})Slab(post+P(-side*.056f,0,.086f*k),P(.023f,.081f,.024f),C(0x515650),.001f);
                }
            }
            Rest();
            Finish(Slate,.8f);
            for(int i=0;i<12;i++){
                float x=X+(i-5.5f)*.235f;
                V p=P(x,1.667f,Z);
                Fracture(p,x<X-.815f,.57f+.067f*(x-X+1.25f));
                Slab(p,P(.235f,.073f,.222f),Var(0x626865),.005f);
                Slab(p+U*.042f,P(.237f,.029f,.266f),Var(0x9a978a),.004f);
                Slab(p+U*.074f,P(.237f,.04f,.294f),Var(0x515957),.003f);
            }
            Crown();
            Lattice();
            Relics();
            Fault();
            Setback();
            Rest();
        }
        float Opening(float y)=>Sqrt(Max(0,.486f*.486f-(y-Y)*(y-Y)));

        void Fault(){
            // A broken outer skin under the plaster. Its fragments return into the stone below
            // them on the same normalized clock as the intact stretcher courses.
            void Shard(float x,float y,float width,float high,float t,int tone){
                V target=P(X+x,.178f,Z);
                From(target,P(X+x,y,Z),t,0,1,.033f);
                V a=target-R*width*.5f-U*.011f,b=a+R*width;
                V m=target+U*high+R*(width*.134f);
                V n=target+U*(high*.85f)-R*(width*.21f);
                V f=F*.073f;var c=C(tone);
                Face(a+f,b+f,m+f,n+f,c);Face(b-f,a-f,n-f,m-f,c);
                Face(m+f,n+f,n-f,m-f,c*.82f);
                Face(m-f,m+f,b+f,b-f,c*.78f);
                Face(a+f,a-f,n-f,n+f,c*.98f);
            }
            Finish(Slate,.22f);
            Shard(.984f,.498f,.208f,.053f,.089f,0x978d79);
            Shard(.737f,.582f,.15f,.038f,.109f,0x928979);
            Shard(-.639f,1.306f,.166f,.048f,.377f,0xafa187);
            Shard(-.84f,1.465f,.15f,.04f,.42f,0x888578);
            Shard(-.49f,1.224f,.153f,.054f,.34f,0xb0a48c);
            // A chipped run of brick at different depths, resting along the bed.
            for(int i=0;i<12;i++){
                float x=Range(-1.191f,1.22f);
                V target=P(X+x,.156f,Z);
                From(target,P(X+x,soil+.013f,8.235f+Range(-.045f,.208f)),.027f+i*.016f,0,1,.084f);
                Slab(target,P(Range(.042f,.108f),Range(.025f,.051f),.046f),Var(i%3==0?0x93856c:0x5c605c),.006f,Range(-1.4f,1.4f));
            }
        }
        void Relics(){
            // Chipped limewash and spalled tile halves. They settle into the empty joints of the plinth.
            Finish(Slate,.77f);
            for(int j=0;j<27;j++){
                float u=Range(-1.16f,1.16f);
                float z=Range(8.19f,8.49f);
                float w=Range(.013f,.054f);
                V p=P(X+u,.153f,Z);
                V rest=P(X+u,soil+.005f,z);
                From(p,rest,.015f+j*.009f,0,1,.042f);
                Pebble(p,w,w*Range(.42f,1.24f),w*.68f,Var(j%4==0?0xaaa38e:0x63635b,.14f),5);
            }
            // Turning key moulding on the two faces. Joints follow the lost pilaster courses.
            for(int d=-1;d<=1;d+=2)for(int f=-1;f<=1;f+=2){
                V A(float x,float y)=>P(X+d*(1.26f-x),y,Z+f*.088f);
                for(int j=0;j<2;j++){
                    V B(float a,float b)=>A(a,j==0?.408f+b:1.56f-b);
                    Fracture(B(.20f,.075f),d<0,j==0?.185f:.658f);
                    Finish(Slate,.63f);
                    V[] stroke={B(.022f,.255f),B(.022f,.013f),B(.393f,.013f),B(.393f,.062f),B(.208f,.062f),B(.208f,.156f),B(.105f,.156f),B(.105f,.087f),B(.148f,.087f),B(.148f,.12f)};
                    for(int k=1;k<stroke.Length;k++)Rod(stroke[k-1],stroke[k],.016f,.018f,C(0x686e65));
                }
            }
        }
        void Lattice(){
            // Cold stone, a second inner fillet, then staggered frets and a brass heart.
            for(int i=0;i<24;i++){
                float step=PI/12,t=i*step;
                V p=O+Rad(t+step*.5f)*.449f;
                bool keep=p.y<Roofline(p.x-X)-.018f;
                Fracture(p,keep,.286f+.205f*(1+Sin(t)));
                Finish(Slate,.6f);
                Arc(O,.401f,.49f,.178f,t,t+step,5,Var(0x666a62));
                Arc(O,.422f,.476f,.193f,t+.002f,t+step-.002f,5,Var(0x929184,.035f));
                Arc(O,.406f,.419f,.201f,t,t+step,5,C(0x454c49));
                Arc(O,.475f,.485f,.196f,t,t+step,5,C(0x575f59));
                Finish(Metal);
                Arc(O,.387f,.403f,.114f,t,t+step,5,C(0x353e39));
                if(i%2==0){
                    Arc(O,.354f,.363f,.076f,t,t+step*2,8,C(0x484e46));
                }
            }
            // Eight angular scrolls fold around an octagon. The radius never exceeds the clear reveal.
            for(int i=0;i<8;i++){
                float t=i*PI/4;
                V up=Rad(t),right=Rad(t-PI*.5f);
                Fracture(O+up*.25f,false,.52f+.115f*Sin(t));
                V A(float x,float y)=>O+x*right+y*up;
                var c=C(0x3a413b);
                for(int sign=-1;sign<=1;sign+=2){
                    V[] line={A(.0f,.157f),A(.067f*sign,.157f),A(.067f*sign,.226f),A(.023f*sign,.226f),
                        A(.023f*sign,.284f),A(.083f*sign,.284f),A(.083f*sign,.254f),A(.059f*sign,.254f)};
                    for(int j=1;j<line.Length;j++)Rod(line[j-1],line[j],.014f,.057f,c);
                    Rod(A(.108f*sign,.262f),A(.138f*sign,.333f),.012f,.049f,c);
                    Rod(A(.104f*sign,.297f),A(.0f,.297f),.012f,.057f,c);
                    Rod(A(.006f*sign,.297f),A(.006f*sign,.354f),.009f,.056f,c);
                    Rod(A(.051f*sign,.352f),A(.051f*sign,.39f),.013f,.06f,c);
                }
                Arc(O,.225f,.235f,.052f,t-.395f,t+.395f,7,c);
                Arc(O,.147f,.161f,.082f,t-.395f,t+.395f,6,c);
                Arc(O,.127f,.146f,.091f,t-.395f,t+.395f,6,C(0xb69963));
            }
            Fracture(O,false,.742f);
            Arc(O,.118f,.13f,.105f,0,2*PI,40,C(0x36443e));
            Slab(O,P(.16f,.16f,.08f),C(0x35423f),.002f);
            Arc(O,.003f,.119f,.09f,0,2*PI,40,C(0x39443d));
            for(int i=0;i<5;i++){
                float t=PI*(.5f+.4f*i);
                var heart=O+Rad(t)*.064f;
                Arc(heart,.001f,.034f,.105f,0,2*PI,14,C(0xe5d2a8));
                Arc(heart,.032f,.036f,.11f,0,2*PI,14,C(0x947644));
            }
            Arc(O,.0005f,.021f,.137f,0,2*PI,16,C(0xe4b566));
        }
        void Crown(){
            Finish(Tile,.48f);
            const float gap=.095f;
            for(int i=0;i<30;i++){
                float u=(i-14.5f)*gap;
                float camber=.021f*Pow(Abs(u)/1.38f,5);
                V pos=P(X+u,1.785f+camber,Z);
                Fracture(pos,u<-.817f,.57f+.064f*(u+1.43f));
                foreach(int d in new[]{-1,1}){
                    var v=P(0,-.112f,.203f*d);
                    V top=pos+U*.051f;
                    Color tile=Var(0x434d50,.089f);
                    Block(top+v*.5f-U*.014f,R*gap,U*.022f,v,tile*.78f,0);
                    // Half cylinders, flared drip ends and lapped lower edges.
                    for(int a=0;a<6;a++){
                        V l=Rad(a*PI/6)*.032f,r=Rad((a+1)*PI/6)*.032f;
                        Face(top+l,top+r,top+r+v,top+l+v,tile);
                        Face(top+l+v*.65f,top+r+v*.65f,top+r*1.11f+v*.65f,top+l*1.11f+v*.65f,tile*.74f);
                        Face(top+l*1.11f+v*.65f,top+r*1.11f+v*.65f,top+r*1.1f+v,top+l*1.1f+v,tile*1.14f);
                    }
                    V end=top+v;
                    Arc(end,.023f,.035f,.012f,0,2*PI,10,tile*1.32f);
                    Arc(end,.001f,.024f,.009f,0,2*PI,10,tile*.86f);
                    Arc(end,.001f,.009f,.016f,0,2*PI,8,C(0x938c76));
                }
                Slab(pos+U*.077f,P(gap,.076f,.095f),Var(0x495355),.006f);
                Slab(pos+U*.117f,P(gap,.022f,.108f),Var(0x727674),.004f);
                if(i==0||i==29)Slab(pos+U*.121f,P(.054f,.025f,.113f),C(0x495150),.005f);
            }
        }
    }
}
