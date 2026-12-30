using UnityEngine;
using System.Collections.Generic;

// Small Acer palmatum for the entry court.  Local Y up.  Branch controls are
// centimetres; the returned mesh uses metres and Garden/Jade Leaves channels.
public static class Maple02
{
    public static Mesh Make(bool summer)
    {
        var tree = new Tree(summer);
        tree.Grow();
        var mesh = new Mesh { name = summer ? "槭 · 初夏" : "槭 · 霜降" };
        mesh.SetVertices(tree.v);
        mesh.SetNormals(tree.n);
        mesh.SetUVs(0,tree.uv);
        mesh.SetColors(tree.rgb);
        mesh.SetTriangles(tree.ix,0,true);
        var bounds = mesh.bounds;
        bounds.Expand(new Vector3(.04f,.004f,.03f));
        mesh.bounds = bounds;
        return mesh;
    }

    static Vector3 P(float x,float y,float z) => new Vector3(x,y,z)*.01f;
    static Color C(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
    static float Sway(Vector3 p) => .10f*p.y*p.y + .11f*p.x*p.x;

    sealed class Tree
    {
        public readonly List<Vector3> v=new List<Vector3>(),n=new List<Vector3>();
        public readonly List<Vector4> uv=new List<Vector4>();
        public readonly List<Color32> rgb=new List<Color32>();
        public readonly List<int> ix=new List<int>();
        readonly bool summer;
        readonly System.Random rand=new System.Random(51207);
        float R(float a,float b) => Mathf.Lerp(a,b,(float)rand.NextDouble());
        public Tree(bool green)
        {
            summer=green;
            v.Capacity=n.Capacity=uv.Capacity=rgb.Capacity=green?5800:2704;
            ix.Capacity=green?14288:7584;
        }

        int Add(Vector3 p,Vector3 normal,Color c,float u=0,float t=0,int type=0)
        {
            int i=v.Count;
            v.Add(p); n.Add(normal); c.a=1; rgb.Add(c);
            uv.Add(new Vector4(u,t,type,Sway(p)+t*t*.23f));
            return i;
        }
        void Tri(int a,int b,int c) {ix.Add(a);ix.Add(b);ix.Add(c);}

        // Continuous rings parallel transported along each limb.  Varying
        // the profile by azimuth leaves an irregular fluted root collar.
        void Wood(int sides,float start,float end,params Vector3[] line)
        {
            var u=new Vector3(.79f,.13f,.58f);
            for(int j=0;j<line.Length;j++){
                float t=j/(line.Length-1f);
                var p=line[j];
                var axis=(line[Mathf.Min(j+1,line.Length-1)]-line[Mathf.Max(0,j-1)]).normalized;
                var w=Vector3.Cross(axis,u).normalized;
                u=Vector3.Cross(w,axis);
                float r=Mathf.Lerp(end,start,Mathf.Pow(1-t,sides>=7?1.42f:1.08f))*.01f;
                if(sides>=7 && j<2)r*=j==0?1.76f:1.19f;
                Color wood=Color.Lerp(C(0x453832),C(0x91705a),Mathf.Clamp01(p.y*.44f+.07f));
                if(sides==3)wood=Color.Lerp(wood,C(0x9e5035),t*.68f);
                int offset=v.Count;
                for(int k=0;k<sides;k++){
                    float a=k*6.2831853f/sides;
                    var radial=u*Mathf.Cos(a)+w*Mathf.Sin(a);
                    float flute=Mathf.Cos(3*a+t*2.04f);
                    Add(p+radial*r*(1+.087f*flute),radial,wood*(.95f+.13f*flute+.12f*radial.y));
                }
                if(j>0)for(int k=0;k<sides;k++){
                    int a=offset+k,b=offset+(k+1)%sides;
                    Tri(a-sides,b-sides,b);Tri(a-sides,b,a);
                }
            }
            int top=v.Count-sides;
            for(int i=1;i<sides-1;i++)Tri(top,top+i,top+i+1);
        }

        // Five long pointed lobes and two smaller basal teeth. Splitting
        // vertices across the sinuses lets each lobe carry its own midrib.
        void Leaf(Vector3 node,Vector3 axis,float size,float roll,float warmth)
        {
            var across=Vector3.Cross(Vector3.up,axis).normalized;
            var up=Vector3.Cross(axis,across);
            across=across*Mathf.Cos(roll)+up*Mathf.Sin(roll);
            up=Vector3.Cross(axis,across);
            Vector3 o=node+(axis+.26f*up)*(.34f*size);
            var joint=C(0x9e4e3b);
            int stem=Add(node-across*.00115f,up,joint);
            Add(node+across*.00115f,up,joint); Add(o+across*.00078f,up,joint); Add(o-across*.00078f,up,joint);
            Tri(stem,stem+1,stem+2);Tri(stem,stem+2,stem+3);

            var tone=summer ?
                Color.Lerp(Color.Lerp(C(0x204535),C(0x4f793f),warmth),C(0x99ad50),warmth*warmth*warmth)
                : Color.Lerp(Color.Lerp(C(0x752f26),C(0xbf4727),Mathf.Min(1,warmth*1.8f)),
                             C(0xe29a3f),Mathf.SmoothStep(0,1,Mathf.Max(0,(warmth-.52f)*2.08f)));
            int root=Add(o,up,Color.Lerp(tone,C(summer?0xddc980:0xe28b57),.40f),0,0,1);
            for(int k=-3;k<=3;k++)
            {
                int l=Mathf.Abs(k);
                float length=l==0?1:l==1?.89f:l==2?.66f:.36f;
                float angle=.616f*k;
                int split=l==3?1:2;
                for(int j=-split;j<=split;j++){
                    bool tip=j==0;
                    bool cut=Mathf.Abs(j)==split;
                    int level=Mathf.Abs(2*k+(j<0?-1:1));
                    float span=cut?(level==1?.40f:level==3?.32f:level==5?.215f:.13f):tip?length:length*.62f;
                    float a=angle+(cut?j*.308f/split:j*.247f);
                    float x=Mathf.Sin(a)*span;
                    float z=Mathf.Cos(a)*span;
                    Vector3 p=o+size*(axis*z+across*x-up*(.17f*z*z+.09f*x*x+(tip?0:.042f)));
                    var normal=(up+axis*(.35f*z)+across*(.17f*x+j*.085f)).normalized;
                    int id=Add(p,normal,tone*(tip?1.16f:cut?.78f:.98f),tip?0:Mathf.Sign(j),span,1);
                    if(j>-split) Tri(root,id-1,id);
                }
            }
        }

        static readonly int[] AutumnLeaves = {45,16,9,52,0,31,17,6,40,11};
        int shoot;
        void Spray(Vector3 fork,Vector3 tip)
        {
            var side=Vector3.Cross(Vector3.up,(tip-fork)).normalized;
            var elbow=Vector3.Lerp(fork,tip,.39f)+Vector3.up*R(.001f,.019f)+side*R(-.017f,.017f);
            var end=Vector3.Lerp(elbow,tip,.51f)+side*R(-.011f,.011f);
            Wood(3,.36f,.135f,fork,elbow,end,tip);
            float phase=Mathf.Atan2(tip.z-fork.z,tip.x-fork.x);
            float hue=R(.02f,1f);
            int autumnMask=AutumnLeaves[shoot++%AutumnLeaves.Length];
            for(int i=0;i<3;i++){
                var node=i==0?elbow:i==1?end:tip;
                float turn=phase+R(-.39f,.39f);
                for(int j=0;j<2;j++){
                    float a=turn+(j==0?1:-1)*(i==0?1.57f:i==1?.92f:.52f)+R(-.13f,.13f);
                    var dir=new Vector3(Mathf.Cos(a),R(-1.05f,.15f),Mathf.Sin(a)).normalized;
                    float len=R(.062f,.103f)*(i==2?.93f:1);
                    float roll=R(-.98f,.98f);
                    float heat=Mathf.Clamp01(hue+R(-.20f,.17f)+.067f*i);
                    if(summer || (autumnMask&(1<<(2*i+j)))!=0) Leaf(node,dir,len,roll,heat);
                }
            }
        }

        public void Grow()
        {
            for(int i=0;i<5;i++){
                float phi=i*1.25664f+.55f;
                var d=new Vector3(Mathf.Cos(phi),0,Mathf.Sin(phi));
                Wood(5,2.35f,.36f,P(0,5,0),d*.06f+P(0,1.4f,0),d*R(.13f,.21f)-P(0,1.5f,0));
            }
            var trunk=new[]{P(0,-2,0),P(-1,8,1),P(-5,25,2),P(-6,36,1),P(-1,52,-1),P(11,67,-8),P(18,79,-17),
                P(21,93,-28),P(27,102,-33),P(41,114,-39),P(51,120,-43),P(58,129,-47),P(56,142,-49),P(60,156,-49),P(71,165,-49)};
            Wood(8,4.0f,.53f,trunk);
            // Low, horizontal bough drawn toward the gap.
            var a=P(35,90,-32);var b=P(53,99,-39);var c=P(69,102,-36);
            Wood(6,1.56f,.51f,trunk[6],a,b,P(62,100,-35),c);
            Spray(a,P(57,114,-61));Spray(b,P(73,112,-58));Spray(b,P(62,105,-23));
            Spray(c,P(83,100,-24));Spray(c,P(83,112,-48));
            // Two counterweights, with a window below the apex.
            a=P(10,85,-30);b=P(4,99,-45);c=P(5,121,-57);
            Wood(6,1.92f,.42f,trunk[5],a,b,P(4,111,-52),c);
            Spray(a,P(-5,88,-41));Spray(b,P(-8,106,-51));Spray(c,P(-1,136,-66));Spray(c,P(11,133,-53));
            a=P(22,110,-35);b=P(12,115,-32);
            Wood(5,1.12f,.4f,trunk[8],a,b);
            Spray(a,P(26,128,-34));Spray(b,P(-1,120,-30));Spray(b,P(7,132,-38));
            // A longer upper sweep, split into front and back silhouettes.
            a=P(62,125,-38);b=P(75,135,-34);
            Wood(5,.96f,.31f,trunk[10],a,P(71,128,-34),b);
            Spray(a,P(56,135,-26));Spray(b,P(89,131,-31));Spray(b,P(84,148,-38));
            a=P(64,140,-62);b=P(73,144,-65);
            Wood(5,.81f,.38f,trunk[11],a,b);
            Spray(a,P(54,151,-70));Spray(b,P(80,141,-74));Spray(b,P(87,152,-60));
            // Upright leader.
            a=P(43,155,-44);b=P(37,167,-38);
            Wood(5,.79f,.32f,trunk[12],P(48,148,-48),a,b);
            Spray(a,P(28,157,-34));Spray(b,P(25,176,-40));Spray(b,P(43,179,-32));
            Spray(trunk[13],P(52,172,-32));Spray(trunk[14],P(73,183,-53));Spray(trunk[14],P(84,174,-45));
        }
    }
}
