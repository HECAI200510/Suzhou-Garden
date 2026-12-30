using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each plant is grown from a reproducible private seed. Leaf shape and backlighting
// are independent of the original meshes. No texture downloads or alpha cards.
internal sealed class GardenFronds
{
    readonly List<Vector3> v;
    readonly List<Vector3> normals;
    readonly List<Vector4> uv;
    readonly List<Color32> colors;
    List<int> ix;
    List<int> nearOnly;
    public int SparseCount { get; private set; }
    System.Random rng;
    readonly bool low;
    // Vertex color alpha is unused by the opaque jade shader. Store the tuft's
    // last visible distance in eighths of a metre. 255 keeps all other beds.
    byte endDistance=255;
    static readonly Vector3 U=Vector3.up;
    const float Tau=6.2831853f;
    const float Golden=2.39996323f;
    public string Name{get;private set;}
    public int Vertices=>v.Count;
    public int Triangles=>(ix.Count+(nearOnly?.Count??0))/3;
    // Keep the small standalone constructor used by G02 and G05.
    public GardenFronds(bool compact,int seed,string label):this(compact,1800,5300)
    {
        Begin(seed,label);
    }
    public GardenFronds(bool compact,bool winter):this(compact,
        winter?(compact?1536:4096):(compact?6144:32768),
        winter?(compact?3072:8192):(compact?18432:98304)) {}
    GardenFronds(bool compact,int capacity,int indices)
    {
        low=compact;
        // One workspace per season build. Capacity is a hint, never a density cap.
        v=new List<Vector3>(capacity);
        normals=new List<Vector3>(capacity);
        uv=new List<Vector4>(capacity);
        colors=new List<Color32>(capacity);
        ix=new List<int>(indices);
    }
    public GardenFronds Begin(int seed,string label)
    {
        // Mesh.Set* copied the last batch before the next bed starts.
        v.Clear();normals.Clear();uv.Clear();colors.Clear();ix.Clear();
        nearOnly?.Clear();
        SparseCount=0;
        rng=new System.Random(seed);Name=label;
        return this;
    }
    internal void CloseRanges()
    {
        if(SparseCount!=0)return;
        SparseCount=ix.Count;
        if(nearOnly==null)return;
        ix.AddRange(nearOnly);
        nearOnly.Clear();
    }
    public Mesh Finish(string name)
    {
        CloseRanges();
        var m=new Mesh{hideFlags=HideFlags.DontSave,name="Garden | "+name};
        if(v.Count>65534)m.indexFormat=IndexFormat.UInt32;
        m.SetVertices(v);m.SetNormals(normals);m.SetUVs(0,uv);m.SetColors(colors);
        m.SetTriangles(ix,0,true);
        var b=m.bounds;b.Expand(.19f);m.bounds=b;
        return m;
    }
    float R(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
    static Color C(int x)=>new Color32((byte)(x>>16),(byte)(x>>8),(byte)x,255);
    static Vector3 Dir(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
    static Vector3 Across(Vector3 d)=>new Vector3(-d.z,0,d.x);
    static Color Tint(Color c,float value)=>new Color(c.r*value,c.g*value,c.b*value,1);
    static Color Mix(int a,int b,float t)=>Color.Lerp(C(a),C(b),t);
    int Add(Vector3 p,Vector3 n,Color c,float u,float t,float kind,float sway)
    {
        int i=v.Count;v.Add(p);normals.Add(n);
        Color32 tint=c;tint.a=endDistance;colors.Add(tint);
        uv.Add(new Vector4(u,t,kind,sway));return i;
    }
    void Tri(int a,int b,int c){ix.Add(a);ix.Add(b);ix.Add(c);}
    void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
    // Closed cross-section reed or stem.
    void Cane(Vector3 a,Vector3 b,float r,float taper,Color c,Color tip,float bend1,float bend2,int sides=3)
    {
        Vector3 dir=(b-a).normalized;
        Vector3 right=Vector3.Cross(dir,Mathf.Abs(dir.y)>.9f ? Vector3.right:U).normalized;
        Vector3 ahead=Vector3.Cross(dir,right);
        int o=v.Count;
        for(int k=0;k<sides;k++)
        {
            float q=Tau*k/sides;
            Vector3 s=right*Mathf.Cos(q)+ahead*Mathf.Sin(q);
            Add(a+s*r,s,c,.5f,0,0,bend1);
            Add(b+s*r*taper,s,tip,.5f,1,0,bend2);
        }
        for(int k=0;k<sides;k++)
        {
            int i=o+k*2,j=o+((k+1)%sides)*2;
            Quad(i,i+1,j+1,j);
        }
    }
    // Flexible blade, independent pitch and droop, optional milled central crease.
    void Leaf(Vector3 root,Vector3 dir,float length,float rise,float droop,float width,
        Color baseColor,Color tip,int steps,float bend,float inherited=0,float kind=1f,bool folded=false)
    {
        Vector3 side=Across(dir);
        float twist=R(-.72f,.72f);
        float bow=R(-.09f,.09f)*length;
        // A shifting broad point and a slightly asymmetric rim separate the
        // silhouettes of neighbouring leaves without changing stems or petals.
        float shoulder=kind==1f?twist*.48f:0;
        bool fold=folded && !low;
        int stride=fold?3:2;
        for(int i=0;i<=steps;i++)
        {
            float t=(float)i/steps;
            float sin=Mathf.Sin(t*3.14159265f);
            float dr=rise-2*t*droop;
            Vector3 center=root+dir*(length*t)+U*(rise*t-droop*t*t)+side*(sin*bow);
            var normal=(U*length-dir*dr).normalized;
            var right=(side+normal*(twist*(t-.16f))).normalized;
            normal=(normal-side*(twist*(t-.16f))).normalized;
            float w=width*(.012f+.988f*Mathf.Max(0,sin))*(1.13f-.36f*t);
            w*=1+shoulder*(2*t-1);
            center+=side*(w*shoulder*sin);
            if(i==0)w=width*.20f;
            Color color=Color.Lerp(baseColor,tip,Mathf.SmoothStep(0,1,t*.90f+.12f));
            int k=v.Count;
            float wind=inherited+bend*t*t;
            Add(center-right*w,(normal-side*.16f).normalized,Tint(color,.96f),-1,t,kind,wind);
            if(fold)Add(center+normal*w*.24f,normal,Tint(color,1.09f),0,t,kind,wind);
            Add(center+right*w,(normal+side*.16f).normalized,color,1,t,kind,wind);
            if(i>0)for(int j=0;j<stride-1;j++,k++)Quad(k-stride,k-stride+1,k+1,k);
        }
    }

    // Axes sampled from the original trunks at the branch collars. One
    // opaque mesh across the pond, no additional shadow or cutout passes.
    public void LakeForks(bool dry)
    {
        void Fork(Vector3 basePt,Vector3 knee,Vector3 end,float radius)
        {
            var wood=C(0x86664C);
            var twig=C(0x776145);
            Vector3 axis=end-knee;
            Cane(basePt,knee+U*.018f,radius,.70f,wood,wood,0,0,5);
            Cane(knee-axis*.035f,end,radius*.68f,.20f,wood,twig,0,.11f,4);
            int count=low?5:7;
            for(int j=0;j<count;j++)
            {
                float t=(float)(j+1)/count;
                Vector3 from=knee+axis*t;
                float angle=Golden*j+R(-.23f,.23f);
                var off=Dir(angle)*R(.21f,.49f)+U*R(-.10f,.37f)+axis*.13f;
                Cane(from,from+off,.024f,.22f,twig,twig,.11f*t,.27f);
                float gain=R(.78f,1.12f);
                var c0=dry?Mix(0x59472C,0x4A4A2B,t):C(0x225339);
                var c1=dry?C(0x918347):Mix(0x378559,0x7CBA65,t);
                int leaves=low?5:8;
                if(dry)leaves-=2;
                for(int h=0;h<leaves;h++)
                {
                    float ratio=1f-h*.66f/leaves;
                    float size=R(.18f,.36f);
                    Leaf(from+off*ratio,Dir(angle+Golden*h),size,R(.04f,.19f),
                        R(.095f,.24f),size*R(.23f,.38f),Tint(c0,gain),Tint(c1,R(.90f,1.10f)*gain),
                        low?2:3,.28f,.11f*t*(1-ratio)+.27f*ratio);
                }
            }
        }
        Fork(new Vector3(9.09f,4.33f,-46.17f),new Vector3(8.66f,4.87f,-46.07f),
            new Vector3(7.32f,5.23f,-45.93f),.112f);
        Fork(new Vector3(9.07f,5.83f,-46.17f),new Vector3(9.53f,6.12f,-45.89f),
            new Vector3(10.02f,6.72f,-45.65f),.075f);
    }

    // A low tuft needs only one triangle per narrow blade. The taller blades
    // get a second, curved segment. All colours are authored in sRGB.
    public void Meadow(Vector3 p,float height,float hue,bool dry,float shadeDepth,bool retain)
    {
        // Emit complete satellites directly into the near range.
        var prefix=ix;
        if(!retain && prefix.Count>0)
        {
            if(nearOnly==null)nearOnly=new List<int>(v.Capacity);
            ix=nearOnly;
        }
        float azimuth=R(0,Tau);
        // Leave 1.5 m for the cull hysteresis. Every vertex of a tuft shares
        // the same bound, independent of the seed order of other gardens.
        float stop=retain || prefix.Count==0 ? (low?14.5f:26.5f) : (low?6f:11.5f);
        endDistance=(byte)(8f*stop*(.87f+.13f*azimuth/Tau));
        Color shade=dry?Mix(0x343725,0x51402b,hue):Mix(0x1d392e,0x41502d,hue);
        Color sun=dry?Mix(0x6c7449,0x9d784b,hue):Mix(0x427950,0x87a44b,hue);
        Color straw=dry?Mix(0x999362,0xc4a272,hue):Mix(0x81aa66,0xc7bf70,hue);
        sun=Tint(sun,1f-.13f*shadeDepth);
        straw=Tint(straw,1f-.16f*shadeDepth);
        int n=dry?rng.Next(3,6):(low ? rng.Next(4,7) : rng.Next(7,12));
        for (int i=0;i<n;i++)
        {
            float spread=R(.15f,1);
            float h=height*R(.62f,1.25f)*(1.16f-.36f*spread);
            Vector3 d=Dir(azimuth+i*Golden+R(-.38f,.38f));
            Vector3 across=Across(d);
            Vector3 start=p+d*(spread*.014f);
            Vector3 front=(U*(.80f+spread*.4f)-d*.48f).normalized;
            Vector3 side=(across+front*R(-.57f,.57f)).normalized;
            float width=R(.0034f,.0081f)*(low?1.32f:1);
            float extent=h*spread*(dry?1.12f:.84f);
            float wave=Mathf.Min(.32f,h*1.61f);
            if(dry)wave*=.54f;
            Vector3 tip=start+U*h*(dry?.78f:1f)+d*(extent+.011f)+across*R(-.012f,.012f);
            Color tint=Color.Lerp(sun,straw,R(.01f,.72f));
            int a=Add(start-side*width,front,shade,-1,0,1,0);
            Add(start+side*width,front,shade,1,0,1,0);
            if(h>.068f && (!low || i==0))
            {
                Vector3 mid=start+U*(h*.62f)+d*(extent*.34f);
                Color blade=Color.Lerp(shade,sun,.89f);
                Add(mid-side*(width*.76f),front,blade,-1,.6f,1,.36f*wave);
                Add(mid+side*(width*.76f),front,blade, 1,.6f,1,.36f*wave);
                Quad(a,a+1,a+3,a+2);
                a+=2;
            }
            Add(tip,(front+U*.4f).normalized,tint,0,1,1,wave);
            Tri(a,a+1,a+2);
        }
        // Small wood sorrel leaves sit amongst the rushes. Only a few
        // well-lit clumps set seed, avoiding evenly spaced flower heads.
        float chance=R(0,1);
        if(!dry && chance<.087f && height>.073f)
        {
            for(int j=0;j<3;j++)
            {
                Vector3 d=Dir(azimuth+j*Tau/3);
                Leaf(p,d,.048f,.102f,.045f,R(.012f,.021f),shade,
                    Mix(0x42844c,0x89ae55,hue),low?2:3,.086f);
            }
        }
        if(!low && chance>.93f && height>.117f)
        {
            Vector3 d=Dir(azimuth);
            Vector3 end=p+(U*1.35f+d*.29f)*height;
            Cane(p,end,.0017f,.6f,shade,sun,0,.26f);
            Leaf(end,d,.032f,.059f,.033f,.0045f,sun,straw,3,.11f,.26f);
        }
        ix=prefix;
        endDistance=255;
    }

    // Dry leaves are creased around a grounded midrib, not coplanar decals.
    // All vertices have zero sway and share the meadow draw and material.
    public void Litter(Vector3 p,float angle,float length,float tint)
    {
        endDistance=(byte)((low?116:212)*(.88f+.12f*tint));
        Vector3 d=Dir(angle)*length,s=Across(d);
        Color lo=Mix(0x684128,0x805f34,tint);
        Color hi=Mix(0x9e492e,0xc59751,tint);
        int a=Add(p,U,lo,0,.1f,1,0);
        Add(p+d*.39f+U*.0035f,U,hi,0,.5f,1,0);
        Add(p+d*.46f+s*.23f+U*.007f,(U-s*2).normalized,hi,1,.49f,1,0);
        Add(p+d*.47f-s*.19f+U*.005f,(U+s*2).normalized,Tint(hi,.79f),-1,.47f,1,0);
        Add(p+d+U*.011f,U,Tint(hi,1.09f),0,1,1,0);
        Tri(a,a+1,a+2);Tri(a,a+3,a+1);Tri(a+1,a+4,a+2);Tri(a+1,a+3,a+4);
        endDistance=255;
    }

    // A fan of short, leathery leaves rooted just outside a stone. The
    // first leaf points over the lip, alternate blades open to the sides.
    public void RockFern(Vector3 p,float heading,float reach,float age,bool dry)
    {
        // Four winter tufts in compact mode approach from the moving boat.
        // Finish the fade by 15.5 m, inside the 16 m CPU visibility boundary.
        endDistance=(byte)((low?(dry?124:116):212)*(.89f+.11f*age));
        int n=dry?(low?3:4):(low?5:7);
        Color root=dry?C(0x4D3B27):C(0x1E392A);
        Color outer=dry?Mix(0x936735,0xAC9851,age):Mix(0x40794C,0x8AAB58,age);
        for(int j=0;j<n;j++)
        {
            float spread=(float)j/n;
            float az=heading+R(-.22f,.22f)+(j%2==0?1:-1)*spread*3.04f;
            float len=reach*(1-.48f*spread)*R(.92f,1.08f);
            float rise=len*R(.78f,1.38f);
            float droop=rise*R(.51f,.75f),width=len*R(.089f,.171f);
            Color tip=Tint(outer,R(.81f,1.12f));
            if(dry)DryBlade(p,Dir(az),len,rise,droop,width,root,tip,low?2:3);
            else Leaf(p,Dir(az),len,rise,droop,width,root,tip,low?2:3,.083f);
        }
        endDistance=255;
    }
    // Dry island foliage only. Collapse the two ends of each blade to
    // points, keeping the curved interior and both random draws. The 32/12
    // existing leaves free 64/24 vertices for the two sides of the landing.
    void DryBlade(Vector3 p,Vector3 d,float length,float rise,float droop,float width,
        Color root,Color tip,int steps)
    {
        Vector3 side=Across(d);
        float twist=R(-.72f,.72f),bow=R(-.09f,.09f)*length;
        int start=Add(p,(U*length-d*rise).normalized,root,0,0,1,0);
        for(int j=1;j<steps;j++)
        {
            float t=(float)j/steps,s=Mathf.Sin(t*Mathf.PI);
            Vector3 n=(U*length-d*(rise-2*t*droop)).normalized;
            Vector3 right=(side+n*(twist*(t-.16f))).normalized;
            n=(n-side*(twist*(t-.16f))).normalized;
            float w=width*(.012f+.988f*s)*(1.13f-.36f*t)*(1+.48f*twist*(2*t-1));
            Vector3 m=p+d*(length*t)+U*((rise-droop*t)*t)+side*(s*(bow+.48f*twist*w));
            Color c=Color.Lerp(root,tip,Mathf.SmoothStep(0,1,t*.90f+.12f));
            int k=Add(m-right*w,(n-side*.16f).normalized,Tint(c,.96f),-1,t,1,.083f*t*t);
            Add(m+right*w,(n+side*.16f).normalized,c,1,t,1,.083f*t*t);
            if(j==1)Tri(start,k+1,k);else Quad(k-2,k-1,k+1,k);
        }
        int end=Add(p+d*length+U*(rise-droop),(U*length-d*(rise-2*droop)).normalized,tip,0,1,1,.083f);
        Tri(end-2,end-1,end);
    }
    public void LandingSedge(Vector3 p,float heading,float height,int blades)
    {
        // Always in E's opaque, retained range. Stagger the fade by tuft.
        // The landing is 5.5 m closer than the rock used for CPU culling.
        endDistance=(byte)((low?62:154)*R(.89f,1));
        for(int j=0;j<blades;j++)
        {
            Vector3 d=Dir(heading+Golden*j+R(-.24f,.24f));
            float spread=(float)j/blades;
            float rise=height*R(1.04f,1.29f)*(1-.23f*spread);
            DryBlade(p+d*(.022f*spread),d,height*(.21f+.7f*spread),rise,
                rise*(.22f+.44f*spread),height*R(.058f,.105f),C(0x423422),
                Mix(0x8B753E,0xC09B50,R(0,1)),2);
        }
        endDistance=255;
    }
    // A short mix of sedge, older ochre tips and occasional flattened leaves.
    // The outer apron is level at -0.091396. Keep the bases below the surface.
    public void Verge(Vector4[] positions)
    {
        int i=0;
        foreach(var m in positions)
        {
            var centre=new Vector3(m.x,-.098f,m.y);
            float start=R(0,Tau);
            float age=R(.09f,.87f);
            Color root=Mix(0x24392C,0x524029,age);
            Color tip=Mix(0x6D944D,0xBC9247,age);
            int n=low?2:3+(i%3==0?1:0);
            for(int j=0;j<n;j++)
            {
                float az=start+Golden*j;
                Vector3 p=centre+Dir(az)*(j==0?0:m.z*R(.47f,.87f));
                float size=m.w*(j==0?1:R(.54f,.84f));
                int blades=low?4:6;
                for(int h=0;h<blades;h++)
                {
                    float radius=(float)h/blades;
                    float length=size*R(.68f,1.15f);
                    Leaf(p,Dir(az+h*Golden),length*(.35f+.54f*radius),length*1.30f,
                        length*(.29f+.72f*radius),length*R(.036f,.114f),root,
                        Tint(tip,R(.77f,1.19f)),2,.11f);
                }
            }
            i++;
        }
    }

    public void Rush(Vector3 p,float size,bool tuft)
    {
        float a=R(0,Tau);
        var light=Mix(0x81a34a,0xb0c569,R(0,1));
        int blades=low?7:12;
        for(int i=0;i<blades;i++)
        {
            Vector3 f=Dir(a+i*Golden+R(-.3f,.3f));
            float u=1-(float)i/blades;
            float z=size*R(.78f,1.16f);
            Leaf(p+f*(u*.081f*z),f,z*(.075f+.242f*u),z*(.53f-.085f*u),z*(.06f+.291f*u),
                z*R(.012f,.024f),C(0x22452f),Tint(light,.96f-.21f*u),low?3:5,.73f);
        }
        if(!tuft)return;
        for(int i=0;i<(low?1:3);i++)
        {
            var d=Dir(a+i*Golden);Vector3 top=p+(U*R(.396f,.599f)+d*.094f)*size;
            Cane(p,top,.004f*size,.65f,C(0x526833),C(0xb7c86a),0,.55f);
            Cane(top,top+(U*.065f+d*.022f)*size,.010f*size,.55f,C(0xbb9c5c),C(0xf9dea3),.55f,.70f);
        }
    }
    public void Fern(Vector3 p,float size)
    {
        float a=R(0,Tau);
        int count=low?3:5;
        for(int i=0;i<count;i++)
        {
            Vector3 d=Dir(a+Golden*i+R(-.19f,.19f)),right=Across(d);
            float z=size*R(.78f,1.26f);
            float extent=z*R(.20f,.37f),h=z*R(.38f,.57f);
            float fall=h*R(.45f,.83f);
            Color tip=Mix(0x5c9649,0x9ab850,R(.0f,1f));
            Vector3 prev=p;
            int pairs=low?4:7;
            for(int j=0;j<pairs;j++)
            {
                float t=.19f+.75f*j/(pairs-1);
                Vector3 at=p+d*(extent*t)+U*(h*t-fall*t*t);
                float s=Mathf.Sin(t*3.14159f);
                float width=z*(.009f+.056f*s);
                float wind=t*t*.42f;
                Color c=Color.Lerp(C(0x234d34),tip,t);
                Cane(prev,at,z*.0034f,.74f,c,Tint(c,1.1f),wind*.71f,wind);
                prev=at;
                for(int k=-1;k<=1;k+=2)
                {
                    Vector3 branch=(d*(.30f+.4f*t)+right*k).normalized;
                    Leaf(at,branch,width*1.32f,width*.54f,width*.33f,width*.24f,
                        c,Color.Lerp(c,tip,.56f),2,.08f,wind);
                }
            }
        }
    }
    public void Plantain(Vector3 p,float size,bool blossom)
    {
        float a=R(0,Tau);
        int blades=low?5:9;
        for(int i=0;i<blades;i++)
        {
            Vector3 d=Dir(a+Golden*i);float z=size*R(.80f,1.13f);
            float u=(float)i/blades;
            float arc=Mathf.Sin(a*2.73f+i*1.83f);
            Leaf(p,d,z*(.246f-.103f*u+.024f*arc),z*(.395f+.12f*u),z*(.30f-.052f*u-.035f*arc),z*R(.039f,.070f),
                C(0x1e4033),Mix(0x417b4e,0x91bb68,.16f+.72f*u+.12f*arc),low?4:6,.33f,0,1,true);
        }
        if (!blossom)return;
        var axis=U*.387f+Dir(a)*.075f;
        Cane(p,p+axis*size,.005f*size,.49f,C(0x395c41),C(0x94a64b),0,.51f);
        for(int j=0;j<(low?2:4);j++)
        {
            var root=p+axis*(size*(1.00f-.080f*j));
            for(int k=0;k<5;k++)
            {
                Vector3 d=Dir(a+Tau*k/5);
                Leaf(root,d,.044f*size,.058f*size,.042f*size,.014f*size,C(0xffcc82),C(0xfff4e5),3,.07f,.51f,2);
            }
        }
    }
    public void Bamboo(Vector3 p,float size)
    {
        // Jointed, asymmetrical stalks. Each side branch has its own silhouette.
        float a=R(0,Tau);
        for(int i=0;i<(low?2:3);i++)
        {
            Vector3 d=Dir(a+Golden*i);
            float z=size*R(.72f,1.12f);
            float height=z*R(1.27f,1.87f);
            Vector3 o=p+d*(.056f*size);
            Vector3 start=o;
            for(int j=1;j<=7;j++)
            {
                float t=(float)j/7;
                Vector3 at=o+U*(t*height)+d*(.272f*z*t*t);
                float radius=(.016f-.009f*t)*z;
                var bark=Mix(0x39562c,0x87a254,t);
                Cane(start,at,radius,1,bark,Tint(bark,1.10f),(t-.14f)*(t-.14f),t*t,low?3:5);
                if(!low)Cane(at-U*(.009f*z),at+U*(.002f*z),radius*1.17f,.94f,Tint(bark,.71f),C(0xb2be68),t*t,t*t,5);
                start=at;
                if(j<3 || low && j==4)continue;
                Vector3 arm=Dir(a+2.42f*j+i*1.23f+R(-.25f,.25f));
                var tip=at+arm*R(.19f,.44f)*z+U*(z*R(.04f,.24f));
                Cane(at,tip,.0058f*z,.22f,bark,C(0x98ad56),t*t,t*t+.16f);
                int pairs=low?4:7;
                for(int k=0;k<pairs;k++)
                {
                    float u=(k+1f)/pairs;
                    Vector3 side=(arm*(.17f+u*.99f)+Across(arm)*(k%2==0?1:-1)*R(.43f,1.3f)).normalized;
                    Leaf(Vector3.Lerp(at,tip,u),side,R(.132f,.235f)*z,R(.04f,.11f)*z,R(.105f,.202f)*z,
                     R(.017f,.032f)*z,C(0x244a30),Mix(0x548c47,0xa0c861,R(.1f,.9f)),low?2:4,.33f,t*t+.16f*u);
                }
            }
        }
    }

    // Radially cupped nelumbo leaf. Fluted edge, offset petiole, 3D notched outline.
    public void Pad(Vector3 p,float scale,int i)
    {
        float radius=R(.144f,.247f)*scale,angle=R(0,Tau);
        float h=(i%4==2?R(.11f,.195f):R(.021f,.040f))*scale;
        Vector3 center=p+U*h;
        float slope=h>.092f?R(-.23f,.24f):R(-.078f,.078f);
        float cup=R(.092f,.28f);
        var color=Mix(0x24634b,0x83ab56,R(0,1));
        int n=low?13:23,steps=low?2:3;
        Cane(p-U*.139f,center,.0044f*scale,.83f,C(0x385533),C(0x80a656),0,.1f);
        int core=Add(center,U,Tint(color,1.13f),0,0,3,.1f);
        for(int j=1;j<=steps;j++)
        {
            float t=(float)j/steps;
            for(int k=0;k<n;k++)
            {
                float phi=Tau*k/n;
                float depth=k==0?.57f:1;
                float lobes=.05f*Mathf.Sin(phi*5f+angle)+.033f*Mathf.Cos(phi*7);
                float r=t*radius*depth*(1+lobes*t);
                Vector3 d=Dir(angle+phi);
                float lift=r*((cup+.052f*Mathf.Sin(phi*6))*t+slope*d.z);
                var pt=center+d*r+U*lift;
                var normal=(U-d*(2f*cup*t)-Vector3.forward*slope).normalized;
                float rim=.82f+.16f*t+.061f*Mathf.Sin(phi*6);
                int idx=Add(pt,normal,Tint(color,rim),Mathf.Cos(phi)*t,Mathf.Sin(phi)*t,3,.10f+.1f*t);
                int next=k==n-1?idx-n+1:idx+1;
                if (j==1)Tri(core,next,idx);
                else Quad(idx-n,next-n,next,idx);
            }
        }
    }
    public void Lotus(Vector3 p,float scale,bool bud)
    {
        float a=R(0,Tau);
        Vector3 stemDir=Dir(a);
        Vector3 top=p+(U*(bud?.408f:.282f)+stemDir*.057f)*scale;
        Cane(p-U*.141f,top,.0063f*scale,.74f,C(0x335634),C(0x9ba451),0,.38f,low?3:5);
        int whorls=bud?1:3;
        for(int ring=0;ring<whorls;ring++)
        {
            int num=(low?7:9)-ring*2;
            float spread=bud?.027f:.152f-.046f*ring;
            float rise=bud?.161f:.156f+.017f*ring;
            float width=bud?.034f:.054f-.011f*ring;
            for(int i=0;i<num;i++)
            {
                Vector3 d=Dir(a+Tau*i/num+1.52f*ring+R(-.065f,.065f));
                var c=Mix(0xffd9c3,0xfff2df,.42f*ring);
                var tip=bud ? C(0xe86686) : Mix(0xef7796,0xffb4bd,R(.04f,.91f));
                Leaf(top+d*((bud?.004f:.008f)*scale),d,spread*scale,rise*scale*R(.91f,1.08f),
                    scale*(bud?.024f:.105f-.032f*ring),width*scale,c,tip,low?4:6,.086f,.38f,2,true);
            }
        }
        if(bud)return;
        Vector3 heart=top+U*(.09f*scale);
        Cane(top,heart,.021f*scale,1.23f,C(0xe87f29),C(0xffcc49),.38f,.42f,8);
        int center=Add(heart+U*.005f,U,C(0xffed81),0,1,0,.42f);
        for(int i=0;i<9;i++)
        {
            var d=Dir(Tau*i/9);
            var v0=Add(heart+d*(.026f*scale),U,C(0xffc137),1,0,0,.42f);
            Tri(center,v0,i==8?center+1:v0+1);
        }
    }
}
