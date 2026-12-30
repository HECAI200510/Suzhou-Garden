using System;
using System.Collections.Generic;
using UnityEngine;
using V = UnityEngine.Vector3;

namespace Chapter0.G03
{
    // One stream for stems, leaves, grit and limestone. All colours are stored in sRGB.
    internal sealed class GroveMesh
    {
        internal enum Form { Jade, Cane, Sapling, Maple, Osmanthus, Azalea, Sasa, Fern, Sedge, Grass, Litter, Stone, Rock }
        const float Tau = 6.283185307f, Phi = 2.39996323f;
        const int Culm=0, Bark=1, Leaf=2, Herb=3, Flag=4, Crag=5, Fallen=6;
        readonly List<V> vertices,normals;
        readonly List<Color32> tint;
        readonly List<Vector4> uv;
        readonly List<int> indices;

        internal GroveMesh(bool reduced=false)
        {
            // Sized against the measured peak maple buffers (18,480 / 32,373 vertices).
            int capacity=reduced?18560:32768;
            vertices=new List<V>(capacity);
            normals=new List<V>(capacity);
            tint=new List<Color32>(capacity);
            uv=new List<Vector4>(capacity);
            indices=new List<int>(reduced?29696:53248);
        }
        System.Random rng;
        bool green;
        int lod;
        Form form;
        readonly float[] nodes=new float[22];
        readonly V[] radialBasis=new V[7];
        readonly float[] culmStreak=new float[7];
        IEnumerator<int> branches;
        static readonly V Y=V.up, O=V.zero;
        static V D(float a) => new V(Mathf.Cos(a),0,Mathf.Sin(a));
        float R(float lo=0,float hi=1) => lo+(hi-lo)*(float)rng.NextDouble();
        static Color C(int code) => new Color(((code>>16)&255)/255f,((code>>8)&255)/255f,(code&255)/255f,1);
        static Color Mix(int a,int b,float t) => Color.Lerp(C(a),C(b),t);
        static float S(float t) => Mathf.Sin(t);
        static float K(float t) => Mathf.Cos(t);
        // One work buffer per court. Each completed mesh is uploaded before the lists are reused.
        internal void Begin(Form type,int variant,int detail,bool live)
        {
            vertices.Clear();normals.Clear();indices.Clear();tint.Clear();uv.Clear();
            branches=null;
            form=type;
            lod=detail;
            green=live;
            rng=new System.Random(9237+variant*503+(int)type*7121);
            switch(type)
            {
                case Form.Jade: case Form.Cane: case Form.Sapling: Bamboo(variant);break;
                case Form.Maple: case Form.Osmanthus: case Form.Azalea: branches=Tree();break;
                case Form.Sasa: Sasa();break;
                case Form.Fern: Fern();break;
                case Form.Sedge: case Form.Grass: Fountain();break;
                case Form.Litter: Litter(variant);break;
                case Form.Stone: Paving(variant);break;
                case Form.Rock: Rock();break;
            }
        }
        internal bool FinishedBranch() => branches==null||!branches.MoveNext();

        internal Mesh Finish(out int faces)
        {
            faces=indices.Count/3;
            var mesh=new Mesh{ name="G03."+form+"."+lod, hideFlags=HideFlags.DontSave };
            if(vertices.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(tint);
            mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,true);
            Bounds b=mesh.bounds;b.Expand(.18f);mesh.bounds=b;
            mesh.UploadMeshData(true);
            return mesh;
        }
        int Point(V pos,V normal,Color color,float u,float v,int channel,float flex)
        {
            int idx=vertices.Count;
            vertices.Add(pos);normals.Add(normal);tint.Add(color);uv.Add(new Vector4(u,v,channel,flex));
            return idx;
        }
        void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
        static V Side(V v) => V.Cross(v,Mathf.Abs(v.y)>.94f ? V.forward:Y).normalized;
        static float Bend(V p) => Mathf.Clamp01(p.y*.139f);
        void Wood(V start,V end,float r,float s,Color color,int n=4)
        {
            V axis=(end-start).normalized;
            start-=axis*(r*.35f);end+=axis*(s*.28f);
            V x=Side(axis),z=V.Cross(axis,x);
            int k=vertices.Count;
            for(int i=0;i<n;i++)
            {
                V normal=x*K(Tau*i/n)+z*S(Tau*i/n);
                Point(start+normal*r,normal,color*.91f,i/(float)n,0,Bark,Bend(start));
                Point(end+normal*s,normal,color,i/(float)n,1,Bark,Bend(end));
                int a=k+i*2,b=k+((i+1)%n)*2;
                Quad(a,b,b+1,a+1);
            }
        }
        void Twig(V start,V end,float width,float taper,Color c,float flex,bool round=false)
        {
            V dir=(end-start).normalized;
            V n=Side(dir),side=V.Cross(dir,n);
            int k=vertices.Count;
            if(round){
                for(int i=0;i<3;i++){
                    V radial=n*K(Tau*i/3)+side*S(Tau*i/3);
                    Point(start+radial*width,radial,c*.92f,i/3f,0,Bark,flex);
                    Point(end+radial*taper,radial,c,i/3f,1,Bark,flex);
                    int a=k+i*2,b=k+((i+1)%3)*2;
                    Quad(a,b,b+1,a+1);
                }
            }else{
                Point(start-side*width,n,c*.91f,0,0,Bark,flex);
                Point(start+side*width,n,c*.95f,1,0,Bark,flex);
                Point(end+side*taper,n,c,1,1,Bark,flex);
                Point(end-side*taper,n,c,0,1,Bark,flex);
                Quad(k,k+1,k+2,k+3);
            }
        }
        // Width is the half span. Bent blades have a pale midrib and a darker base.
        void Blade(V p,V delta,V side,float width,float arch,Color c,float flex,int mode=Leaf,int steps=1)
        {
            var axis=delta.normalized;
            V right=V.ProjectOnPlane(side,axis).normalized;
            if(right.sqrMagnitude<.01f)right=Side(axis);
            V normal=V.Cross(axis,right);
            if(normal.y<0)normal=-normal;
            normal=(normal+Y*.36f).normalized;
            var tip=p+delta;
            if(steps==0){
                // Base straddles its own twig even in the far silhouette.
                int a=Point(p-right*width,normal,c*.71f,-1,0,mode,flex);
                Point(p+right*width,normal,c*.81f,1,0,mode,flex);
                Point(tip,normal,c*1.05f,0,1,mode,flex+.18f);
                Tri(a,a+1,a+2);return;
            }
            int b=Point(p,normal,c*.66f,0,0,mode,flex);
            for(int j=0;j<steps;j++){
                float f=steps==1?.42f:(j==0?.26f:.65f);
                V mid=p+delta*f+Y*(arch*4*f*(1-f));
                var n=(normal+axis*((f-.38f)*.56f)).normalized;
                V offset=right*width*(j==0?1:.8f);
                int a=Point(mid-offset,n-right*.19f,c*(.82f+f*.26f),-1,f,mode,flex+f*.18f);
                Point(mid+offset,n+right*.19f,c*(.88f+f*.26f),1,f,mode,flex+f*.18f);
                if(j==0)Tri(b,a,a+1);else Quad(a-2,a,a+1,a-1);
            }
            int e=Point(tip,normal+axis*.23f,c*1.09f,0,1,mode,flex+.23f);
            Tri(e-2,e,e-1);
        }

        // A bare shoot twists at its elbow. Two joined facets keep a thread
        // of bark visible when a flat shoot would be seen exactly edge-on.
        void Spur(V a,V b,float r,float end,Color c,float flex){
            V axis=(b-a).normalized;
            V n=Side(axis),t=V.Cross(axis,n);
            a-=axis*r*.36f;b+=axis*end*.36f;
            int k=vertices.Count;
            Point(a-t*r,n,c*.83f,-1,0,Bark,flex);
            Point(b-t*end,n,c, -1,1,Bark,flex);
            Point(a+n*(.91f*r),n,c*.97f,0,0,Bark,flex);
            Point(b+n*(.91f*end),n,c*1.07f,0,1,Bark,flex);
            Point(a+t*r,t,c*.90f,1,0,Bark,flex);
            Point(b+t*end,t,c*.96f,1,1,Bark,flex);
            Quad(k,k+1,k+3,k+2);Quad(k+2,k+3,k+5,k+4);
        }
        // Remnant maple leaves have two short lobes beside a folded central tip.
        void MapleTip(V root,V delta,V axis,Color c,float flex){
            V d=delta.normalized;
            V t=V.ProjectOnPlane(axis,d).normalized;
            if(t.sqrMagnitude<.01f)t=Side(d);
            V n=V.Cross(d,t);
            if(n.y<0)n=-n;
            n=(n+Y*.29f).normalized;
            float len=delta.magnitude;
            int a=Point(root,n,c*.64f,0,0,Leaf,flex);
            int Edge(float u,float v,float h,float tint){
                V pos=root+delta*v+(t*u+Y*h)*len;
                return Point(pos,(n+t*(.67f*u)+d*((v-.44f)*.56f)).normalized,
                    c*tint,u*1.97f,v,Leaf,flex+.19f*v);
            }
            Edge(-.53f,.44f,.057f,.85f);
            Edge(-.21f,.38f,.12f,.91f);
            Edge(-.19f,.56f,.13f,.99f);
            Edge(0,1,-.035f,1.09f);
            Edge(.17f,.57f,.09f,1.05f);
            Edge(.20f,.4f,.085f,.96f);
            Edge(.49f,.53f,.022f,.88f);
            for(int j=1;j<7;j++)Tri(a,a+j,a+j+1);
        }

        void Bamboo(int variant)
        {
            bool young=form==Form.Sapling, compact=form==Form.Cane;
            float height=young?2.95f:compact?4.82f:7.2f;
            int count=(young?11:compact?15:19)+variant%3;
            float radius=(young?.024f:compact?.036f:.051f)*R(.87f,1.11f);
            float arc=height*R(.041f,.099f);
            float phi=R(-.65f,.65f);
            float turn=R(-.39f,.39f);
            V curve=D(phi),crossAxis=D(phi+1.57f);
            bool broken=!green && variant==1;
            float stop=broken?(young?.72f:compact?.46f:.645f):1;
            V Axis(float t) => Y*(height*t-.076f)+curve*(arc*(.3f*t+.7f*t*t*t))
                +crossAxis*(.009f*S(15*t)+turn*t*t);
            float Radius(float t) => radius*(1-.21f*t-.73f*t*t*t);
            var baseColor=green?Mix(0x395b36,0x839348,R(.16f,.86f)):Mix(0x615447,0xb39c6c,R(.1f,.88f));
            var twig=green?C(0x53693c):C(0x735a42);
            int sides=lod==0?7:lod==1?5:4;
            // A culm's facets retain a single direction and streak at every node.
            for(int i=0;i<sides;i++){
                float a=i*Tau/sides;
                radialBasis[i]=D(a);
                culmStreak[i]=1+.07f*K(3*a+phi)+.026f*S(8*a);
            }
            int last=-1;
            void Ring(float t,float factor,float value){
                int k=vertices.Count;
                V centre=Axis(t);
                float width=Radius(t),fade=.68f+.39f*Mathf.Sqrt(Mathf.Max(0,t));
                for(int i=0;i<sides;i++)
                {
                    V radial=radialBasis[i];
                    V surface=centre+radial*width*factor;
                    if(broken&&t==stop){
                        float a=i*Tau/sides;
                        surface.y+=radius*(.66f*K(a)+.41f*S(a*2+phi)+(i==1?1.63f:0));
                    }
                    Point(surface,radial,baseColor*(value*culmStreak[i]*fade),i/(float)sides,t,Culm,t);
                    int j=(i+1)%sides;
                    if(last>=0)Quad(last+i,k+i,k+j,last+j);
                }
                last=k;
            }
            nodes[0]=0;
            for(int j=1;j<=count;j++)nodes[j]=nodes[j-1]+R(.84f,1.17f)*(.57f+.57f*S((j-.3f)*3.14f/count));
            for(int j=1;j<=count;j++)nodes[j]/=nodes[count];
            // Darken only the existing sheath where it meets the soil. No change to LOD silhouettes.
            Ring(0,1.18f,(green?.48f:.52f)+.044f*phi);
            for(int j=1;j<=count;j++)
            {
                float t=nodes[j];
                if(t>=stop){Ring(stop,1,broken?1.4f:.86f);break;}
                if(broken&&t>stop-(1.34f*radius+.025f)/height)continue;
                if(lod==2&&j%3!=0)continue;
                float band=.012f/height;
                if(lod==0 && t<.78f){
                    Ring(t-1.7f*band,.98f,.87f);Ring(t-band,1.095f,.68f);
                    Ring(t+.52f*band,1.112f,1.23f);Ring(t+1.7f*band,1f,1.06f);
                }else if(lod==1&&t<.71f){
                    Ring(t-band,1.054f,.74f);Ring(t+.9f*band,1.105f,1.14f);
                }else Ring(t,1.032f,1.01f);
            }
            if(broken){
                // Exposed pale fibres around a narrow recessed cavity. All
                // points use the final node flex so wind cannot open the seam.
                V centre=Axis(stop);
                int lip=vertices.Count;
                float wall=Radius(stop)*.71f;
                for(int i=0;i<sides;i++){
                    V d=radialBasis[i];
                    V edge=vertices[last+i];
                    V rim=centre+d*wall;
                    rim.y=edge.y-.002f;
                    Point(rim,(Y-d*.26f).normalized,C(0xbe9459)*culmStreak[i],i/(float)sides,stop,Culm,stop);
                    Point(centre+d*(wall*.88f)-Y*(1.33f*radius),-d,C(0x44382b),i/(float)sides,stop,Culm,stop);
                    int j=(i+1)%sides;
                    Quad(last+i,lip+2*i,lip+2*j,last+j);
                    Quad(lip+2*i,lip+2*i+1,lip+2*j+1,lip+2*j);
                }
                for(int i=1;i<sides-1;i++)Tri(lip+1,lip+2*i+1,lip+2*i+3);
            }else for(int i=1;i<sides-1;i++)Tri(last,last+i,last+i+1);
            // Alternate paired axillary branches. Leave the bottom internodes legible.
            float start=(young?.29f:compact?.345f:.41f)+R(-.055f,.065f);
            float yaw=R(0,Tau);
            for(int j=2;j<=count;j++){
                float t=nodes[j];if(t<start || t>=stop)continue;
                float a=yaw+j*(3.08f+turn*.7f)+R(-.39f,.39f);
                float span=(young?.68f:compact?1.03f:1.34f)*R(.71f,1.08f)*(1-.56f*Mathf.Pow(t,5));
                // The same joints and branches persist across seasons and distances.
                if(broken&&t>stop-(1.34f*radius+.025f)/height)continue;
                V dir=D(a),side=D(a+1.57f),p=Axis(t);
                if(lod==2&&j%3!=0){
                    // Place the socket on the coarse stem's chord.
                    int k=j-j%3;
                    float a0=nodes[k],a1=Mathf.Min(stop,nodes[Math.Min(k+3,count)]);
                    if(broken&&a1>stop-(1.34f*radius+.025f)/height)a1=stop;
                    p=V.Lerp(Axis(a0),Axis(a1),(t-a0)/(a1-a0));
                }
                V q=p+(dir*.45f+Y*R(.29f,.61f))*span;
                V e=q+(dir*.55f+Y*R(-.21f,.18f))*span;
                float rr=Mathf.Min(.012f,Radius(t)*.55f);
                int sprigs=young?3:4;
                if(!green&&lod<2){
                    Spur(p,q,rr*1.15f,rr*.79f,twig,t);
                    if(lod==0)Spur(q,e,rr*.79f,.0038f,twig,t);
                    else Twig(q,e,rr*.87f,.0045f,twig,t);
                }else{
                    Twig(p,q,rr,rr*.58f,twig,t,lod==0);
                    Twig(q,e,rr*.59f,.002f,twig,t,lod==0);
                }
                for(int u=0;u<sprigs;u++){
                    float f=.32f+.59f*u/(sprigs-1);
                    V root=f<.45f?V.Lerp(p,q,f/.45f):V.Lerp(q,e,(f-.45f)/.55f);
                    V d=(dir*R(.42f,.9f)+side*((u%2==0?-1:1)*R(.48f,1.11f))+Y*R(-.17f,.4f)).normalized;
                    V tip=root+d*R(.19f,.51f)*span;
                    uint spray=(uint)rng.Next()|1u;
                    float J(float l=0,float r=1){
                        spray^=spray<<13;spray^=spray>>17;spray^=spray<<5;
                        return l+(r-l)*((spray>>8)*(1f/16777216));
                    }
                    if(lod==2&&u%2!=0)continue;
                    bool leaves=J()<=(green?1f:.24f);
                    if(!leaves&&(lod>0||u%3!=0))continue;
                    if(!green&&lod!=2)Spur(root,tip,.0072f,.0032f,twig,t);
                    else Twig(root,tip,.0046f,.0014f,twig,t);
                    if(!leaves)continue;
                    float tone=J();
                    var c=green?Mix(0x266447,0xafc96a,tone*.75f+t*.21f):
                        Mix(variant==2?0x51563b:0x6c4d2b,0xc59555,tone);
                    var across=V.Cross(Y,d).normalized;
                    int step=lod==2?3:lod==1?2:1;
                    for(int h=0;h<9;h+=step){
                        if(!green&&h%3==1)continue;
                        float g=.18f+.82f*h/8;
                        V attach=V.Lerp(root,tip,g);
                        float left=((h/step)%2==0?1:-1);
                        var vec=(d*J(.41f,1.01f)+across*left*J(.33f,1.08f)*(1.18f-.55f*g)+Y*J(-1.28f,.19f)).normalized;
                        float len=J(.158f,.32f)*(young?.83f:1f);
                        float width=J(.012f,.025f);
                        float slope=J(-.58f,.57f),shine=J(.8f,1.19f);
                        Blade(attach,vec*len*(1+.25f*lod),V.Cross(Y,vec)+Y*slope,width*(1+.7f*lod),len*.135f,c*shine,t,Leaf,lod==0&&h%4==0?2:lod==2?0:1);
                    }
                }
            }
        }

        IEnumerator<int> Tree()
        {
            bool shrub=form==Form.Azalea;
            bool maple=form==Form.Maple;
            Color bark=maple?C(0x65513c):C(0x504735);
            float scale=shrub?.174f:maple?1f:.83f;
            V Here(float x,float y,float z) => new V(x,y,z)*scale;
            V basePoint=Here(0,-.13f,0),knee=Here(-.18f,.83f,.05f),fork=Here(.075f,1.55f,-.14f);
            if(shrub){knee=Here(-.02f,.25f,0);fork=Here(.03f,.52f,0);}
            float radius=shrub?.112f:.194f;
            int sides=lod==0?9:6;
            // Continuous, fluted trunk across the knee. The previous two open cylinders
            // left a visible wedge of sky between the stem and the crown.
            int rings=shrub?4:10;
            for(int j=0;j<=rings;j++){
                float t=j/(float)rings;
                float u=1-t;
                V centre=basePoint*(u*u)+(2*knee-.5f*(basePoint+fork))*(2*t*u)+fork*(t*t);
                int start=vertices.Count;
                for(int i=0;i<sides;i++){
                    float a=i*Tau/sides+.38f*t;
                    V ray=D(a);
                    float flute=K(4*a-1.2f*t);
                    float r=radius*scale*(.96f-.19f*t+.81f*u*u*u*u+.12f*flute*(1-.65f*t));
                    var col=bark*((.85f+.12f*flute+.08f*K(a*3))*(.58f+.44f*Mathf.Sqrt(t)));
                    Point(centre+ray*r,(ray+Y*(.26f*u)).normalized,col,i/(float)sides,t,Bark,Bend(centre));
                    if(j>0){int k=start+i,l=start+(i+1)%sides;Quad(k-sides,k,l,l-sides);}
                }
            }
            if(!shrub)for(int i=0;i<6;i++){
                V p=D(i*Phi)*scale;
                V foot=p*(.49f+.075f*K(3.7f*i))+Here(0,-.066f,0);
                Wood(knee*(.53f+.12f*K(i*Phi)),foot,.116f*scale,.035f*scale,bark,5);
            }
            // Tiered, off-centre crowns. The longest bough faces the path.
            for(int i=0;i<7;i++){
                float angle=Phi*i+R(-.25f,.25f);
                V radial=D(angle),across=D(angle+1.57f);
                float height=shrub?R(1.6f,2.8f):.88f+.38f*i;
                float reach=(i==0?1.74f:R(.89f,1.87f))*(1-i*.074f)*(shrub?1.56f:1);
                V a=i==0&&shrub?knee:V.Lerp(knee,fork,.67f+.33f*i/6);
                V b=a+(radial*reach*.4f+Y*height*.65f)*scale;
                V tip=a+(radial*reach+Y*height+across*R(-.53f,.5f))*scale;
                Wood(a,b,.117f*scale,.079f*scale,bark,6);
                Wood(b,tip,.082f*scale,.045f*scale,bark,5);
                int arms=shrub?3:5;
                for(int j=0;j<arms;j++){
                    V start=V.Lerp(b,tip,j/(arms-1f));
                    V direction=D(angle+R(-1.25f,1.25f));
                    V pivot=start+(direction*R(.51f,1.09f)+Y*R(.36f,.89f))*scale;
                    V end=pivot+(direction*.56f+Y*R(.1f,.83f)+across*R(-.4f,.4f))*scale;
                    if((!shrub&&lod<2)||lod==0){
                        Wood(start,pivot,.045f*scale,.022f*scale,bark,4);
                        Wood(pivot,end,.023f*scale,.009f*scale,bark,4);
                    }else{
                        Twig(start,pivot,.045f*scale,.022f*scale,bark,Bend(start));
                        Twig(pivot,end,.023f*scale,.009f*scale,bark,Bend(pivot));
                    }
                    int clusters=shrub?3:6;
                    for(int k=0;k<clusters;k++){
                        V stem=V.Lerp(pivot,end,k/(clusters-1f));
                        float az=k*Phi+angle;
                        V outwards=D(az);
                        V cluster=stem+(outwards*R(.34f,.85f)+Y*R(.07f,.56f))*scale;
                        Twig(stem,cluster,.013f*scale,.004f*scale,bark,Bend(stem),!shrub&&lod==0);
                        // Use an independent seed so leaf loss never moves the branch skeleton.
                        uint spray=(uint)rng.Next()|1u;
                        float J(float l=0,float r=1){
                            spray^=spray<<13;spray^=spray>>17;spray^=spray<<5;
                            return l+(r-l)*((spray>>8)*(1f/16777216));
                        }
                        if(!green&&lod<2&&!shrub&&k%3!=1){
                            V elbow=cluster+scale*(outwards*.19f+Y*.22f);
                            float f=Bend(stem);
                            Spur(cluster,elbow,.0085f*scale,.0048f*scale,bark,f);
                            if(lod==0&&k%2==0)Spur(elbow,elbow+scale*(D(az+.59f)*.29f+Y*.15f),.0053f*scale,.0023f*scale,bark,f);
                            Spur(elbow,elbow+scale*(D(az-.51f)*.22f+Y*.39f),.005f*scale,.0019f*scale,bark,f);
                        }
                        if(!green&&J()<(maple?.88f:shrub?.52f:.62f))continue;
                        float t=Mathf.Clamp01(J()*.68f+.24f*k/clusters+.13f*i/7);
                        Color leaf=green?(maple?Mix(0x30674a,0xb2ce66,t):shrub?Mix(0x23593f,0x84a849,t):Mix(0x214e40,0x649045,t))
                            :(maple?Mix(0x8c3822,0xcf7b2c,t):Mix(0x3d4933,0x927438,t));
                        // Sockets along a spray replace the loose cloud of disconnected leaves.
                        int shoots=shrub?(lod==0?3:2):lod==0?6:lod==1?4:3;
                        int pairs=shrub?(lod==0?4:lod==1?3:2):lod==0?5:lod==1?4:3;
                        if(!green){
                            pairs=Math.Max(2,pairs-2);
                            if(!shrub&&lod<2)shoots=lod==0?5:maple?4:3;
                        }
                        float magnify=lod==0?1.16f:lod==1?1.48f:1.92f;
                        for(int h=0;h<shoots;h++){
                            float theta=Phi*h+az;
                            V d=D(theta);
                            V endLeaf=cluster+scale*(d*J(.42f,.68f)+Y*J(-.16f,.35f));
                            float flex=!green&&!shrub?Bend(stem):Bend(cluster);
                            if(!green&&!shrub&&lod<2)Spur(cluster,endLeaf,.0093f*scale,.0045f*scale,bark,flex);
                            else if(lod<2)Twig(cluster,endLeaf,.007f*scale,.002f*scale,bark,flex);
                            for(int m=0;m<pairs;m++){
                                float f=(m+.4f)/pairs;
                                V foot=lod==2?cluster:V.Lerp(cluster,endLeaf,f);
                                V dir=D(theta+J(.28f,1.10f)*(m%2==0?-1:1));
                                V vec=dir+Y*J(-.86f,.55f);
                                float size=scale*J(.22f,.405f)*magnify;
                                if(shrub)size*=1.52f;
                                float pale=J(.79f,1.14f)*(.86f+.16f*f);
                                V side=V.Cross(dir,Y)+Y*J(-.85f,.85f);
                                if(!green&&!shrub&&lod<2){
                                    float dry=size*(maple?.66f:.77f);
                                    if(maple)MapleTip(foot,(vec-Y*.24f)*dry,side,leaf*pale,flex);
                                    else Blade(foot,(vec-Y*.15f)*dry,side,dry*.23f,dry*.12f,leaf*pale,flex,Leaf,m%3==0?2:1);
                                }else Blade(foot,vec*size,side,size*(maple?.31f:.26f),size*.18f,leaf*pale,flex,Leaf,lod==2?0:1);
                            }
                        }
                    }
                    yield return 0;
                }
            }
        }
        void Sasa()
        {
            int n=green?8:6;
            for(int i=0;i<n;i++){
                V d=D(i*Phi),a=d*R(.01f,.17f)-Y*.035f;
                V b=a+d*R(.11f,.37f)+Y*R(.26f,.73f);
                Twig(a,b,.006f,.002f,C(0x797041),.08f,lod==0);
                Color color=green?Mix(0x255f40,0x97b958,R()):Mix(0x544d2d,0xbe974c,R());
                for(int j=0;j<9;j++){
                    var p=V.Lerp(a,b,.38f+j*.077f);
                    V dir=D(Phi*i+(j%2==0?1:-1)*R(.13f,1.73f));
                    var delta=dir*R(.17f,.32f)+Y*R(-.18f,.14f);
                    if(lod>0&&j%2==1||!green&&j%3==0)continue;
                    Blade(p,delta,V.Cross(dir,Y)+Y*(.43f*S(i+j)),.026f+lod*.009f,.049f,color*(.7f+.051f*j),.08f,Herb,lod==0?2:1);
                }
            }
        }
        void Fern()
        {
            for(int i=0;i<(lod==0?8:6);i++){
                V d=D(i*Phi),side=V.Cross(d,Y);
                float h=R(.11f,.37f),l=R(.23f,.52f);
                var c=green?Mix(0x305d32,0x90b94f,R()):Mix(0x565025,0xb4904c,R());
                V P(float f)=>d*l*f+Y*(h*f+.15f*S(f*2.96f)-.025f);
                if(lod!=0){Blade(P(0),P(1)-P(0),side,.067f,.14f,c,.11f,Herb,2);continue;}
                Blade(P(0),P(1)-P(0),side,.005f,.15f,c,.12f,Herb,2);
                for(int j=1;j<10;j++){
                    float f=.1f+j*.085f;
                    V p=P(f);
                    for(int a=-1;a<=1;a+=2){
                        V vec=side*a*.11f*(1-f*f)+d*.057f+Y*(.046f-.082f*f);
                        Blade(p,vec,d+Y*(1-1.55f*f),.0145f*(1-.42f*f),.014f,c*(.65f+.42f*f),.16f,Herb);
                    }
                }
            }
        }
        void Fountain()
        {
            bool fine=form==Form.Grass;
            int count=fine?15:33;
            float size=fine?.48f:1;
            Color c=green?(fine?Mix(0x506b2d,0x9eab51,R()):Mix(0x234c36,0x78a24b,R())):Mix(0x695738,0xc1a466,R());
            for(int j=0;j<count;j++){
                float a=Phi*j;
                V d=D(a);
                float l=R(.048f,.34f),h=R(.21f,.43f)-.51f*l;
                var p=d*R(.002f,.093f)*size-Y*.021f;
                var side=V.Cross(Y,d)+Y*R(-.66f,.66f);
                float width=R(.008f,.019f),light=R(.78f,1.13f);
                if(lod>0&&j%2==1)continue;
                Blade(p,(d*l+Y*h)*size,side,width*size*(1+.6f*lod),l*.44f*size,c*light,.064f,Herb,lod==0?2:1);
            }
        }
        void Litter(int variant)
        {
            // Press a few leaves beneath the toes of the clump. Tips point along
            // the drift, except for the occasional crosswise and curled blade.
            bool loose=variant!=0;
            int n=loose?8:11;
            for(int j=0;j<n;j++){
                float u=(j+R(.18f,.82f))/n-.5f;
                V p=new V(u*.445f,-.00085f,.062f*S(8*u)+R(-.074f,.074f));
                float angle=(j%4==1?R(-2.8f,2.8f):R(-.58f,.54f))+(loose?.92f:.23f);
                V d=D(angle);
                var col=green?(j%4==2?Mix(0x526530,0x899243,R()):Mix(0x745125,0xb79852,R()))
                             :Mix(0x62402a,0xbc8442,R());
                float length=R(.083f,.172f)*(u>.30f?.64f:1);
                V delta=d*length+Y*R(.0018f,.006f);
                Blade(p,delta,V.Cross(Y,d)+Y*R(-.22f,.22f),R(.0082f,.0148f),
                      R(.0038f,.0092f),col,0,Fallen,j%3==0?2:1);
            }
            Color earth=green?Mix(0x364c2c,0x62713b,R()):Mix(0x53442a,0x826b3e,R());
            for(int i=0;i<(loose?2:3);i++){
                var p=new V(.09f*i-.12f,0,R(-.056f,.048f));
                Cushion(p,R(.041f,.083f),R(.029f,.058f),R(.003f,.007f),earth*R(.84f,1.11f));
            }
        }
        // Hand split pavers. Local X spans the path, positive Z leads toward the dial.
        // Shorter inner corners follow the turn and expose a strip of soil between steps.
        static readonly int[][] cuts={
            new[]{-48,-13,-31,-37,  8,-45, 39,-38, 48,-27, 45,11, 29,36, 11,40,-31,35,-46,23},
            new[]{-45,-22,-31,-32,-15,-41, 29,-43, 45,-29, 50,19, 41,37,  5,45,-36,27,-48,5},
            new[]{-50, -9,-42,-22,-27,-28,-20,-39, 27,-43, 47,-28, 44,26, 33,40,-22,38,-47,18},
            new[]{-47,-19,-18,-36, 32,-43, 47,-31, 41, -9, 48,22, 26,43,  7,37, -9,41,-38,26}
        };
        void Paving(int variant)
        {
            int[] outline=cuts[variant%4];
            int n=outline.Length/2,steps=n*3;
            Color stone=Mix(0x727c7c,0x98998f,R(.11f,.86f));
            float crown=R(.016f,.024f);
            var slope=D(R(0,Tau));
            var sunward=D(R(0,Tau));
            var normal=(Y-slope*.019f).normalized;
            float shade=R(0,Tau);
            int centre=Point(new V(R(-.073f,.067f),crown+.003f,R(-.062f,.064f)),normal,stone*1.1f,0,1,Flag,0);
            // The worn crown slopes into a broken shoreline. Every lower ring passes
            // through the soil, even where the upper ledge rises above it.
            for(int i=0;i<steps;i++){
                int j=i/3,l=(j+1)%n;
                V a=new V(.01f*outline[j*2],0,.01f*outline[2*j+1]);
                V b=new V(.01f*outline[l*2],0,.01f*outline[2*l+1]);
                V edge=V.Lerp(a,b,(i%3)*.33333334f);
                V radial=edge.normalized;
                float chip=i%3==0?R(.002f,.018f):R(-.005f,.008f);
                if((i+variant*3)%11==1)chip+=.018f;
                edge-=radial*chip;
                float fall=V.Dot(edge,slope)*.025f;
                float exposure=V.Dot(radial,sunward);
                float wet=Mathf.Clamp01(.15f+.62f*S(i*Tau/steps*2+shade)+.27f*S(i*1.23f));
                float lip=R(-.006f,.0038f)+fall*.30f;
                float top=Mathf.Max(lip+.001f,crown*.64f+fall+R(-.0038f,.002f));
                float inner=crown+fall*.61f+R(-.0018f,.0015f);
                float worn=R(.91f,.978f)-.65f*chip;
                float brightness=R(.97f,1.04f)+.075f*exposure;
                V shoulder=(normal+radial*(.18f+.11f*wet)).normalized;
                Point(edge*1.015f-Y*.024f,shoulder,stone*.72f,0,.67f,Flag,0);
                Point(edge+Y*lip,shoulder,stone*(.86f+.072f*exposure-.12f*wet),0,.92f-.54f*wet,Flag,0);
                Point(edge*worn+Y*top,(normal+radial*.16f).normalized,stone*(brightness-.082f*wet),0,.98f-.45f*wet,Flag,0);
                Point(edge*R(.80f,.88f)+Y*inner,normal,stone*(brightness+.025f),0,1-.11f*wet,Flag,0);
                Point(edge*R(.51f,.68f)+Y*(crown+.43f*fall),normal,stone*(1.03f+.064f*exposure),0,1,Flag,0);
                int s=centre+1+5*i,t=centre+1+5*((i+1)%steps);
                for(int k=0;k<4;k++)Quad(s+k,t+k,t+k+1,s+k+1);
                Tri(centre,t+4,s+4);
            }
        }
        void Cushion(V p,float w,float d,float h,Color c)
        {
            int k=Point(p+Y*h,Y,c,0,.81f,Flag,0);
            for(int j=0;j<6;j++){
                V dir=D(j*Tau/6);
                V edge=V.Scale(dir,new V(w,0,d))*R(.77f,1.29f);
                Point(p+edge-Y*.0016f,(Y+dir*.18f).normalized,c*.92f,0,.72f,Flag,0);
                Tri(k,k+1+j,k+1+(j+1)%6);
            }
        }
        void Rock()
        {
            const int sides=9;
            float offset=R(.08f,.29f);
            V[] rim=new V[sides];
            for(int j=0;j<sides;j++){
                V d=D(Tau*(j+R(-.14f,.14f))/sides+offset);
                rim[j]=d*R(.36f,.58f);
            }
            Color stone=Mix(0x636963,0x87887e,R());
            int last=-1;
            const int levels=5;
            for(int m=0;m<levels;m++){
                float f=m/(levels-1f);
                int k=vertices.Count;
                for(int i=0;i<sides;i++){
                    V radial=rim[i].normalized;
                    float level=-.26f+f*1.12f+R(-.08f,.08f);
                    float size=R(.85f,1.1f)*(.98f+.13f*S(4*f)-.43f*f*f*f);
                    V p=rim[i]*size+Y*level;
                    p+=new V(.17f,0,.15f)*f*f;
                    bool top=m==levels-1;
                    V normal=top?(radial*.5f+Y).normalized:(radial+Y*(.16f+.28f*f)).normalized;
                    Color c=stone*(.61f+.44f*f)*R(.91f,1.06f);
                    Point(p,normal,c,i/(float)sides,f,Crag,0);
                    int j=(i+1)%sides;
                    if(last>=0)Quad(last+i,k+i,k+j,last+j);
                }
                last=k;
            }
            int centre=Point(new V(.17f,.93f,.15f),Y,stone*1.1f,0,1,Crag,0);
            for(int i=0;i<sides;i++)Tri(centre,last+(i+1)%sides,last+i);
        }
    }
}
