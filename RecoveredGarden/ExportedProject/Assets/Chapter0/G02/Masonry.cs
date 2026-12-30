using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Court02
{
    // All dimensions are in metres in level0. One stream per draw, no GameObject per brick.
    internal sealed partial class Masonry
    {
        readonly List<V> points = new List<V>(), normals = new List<V>();
        readonly List<Vector4> finish = new List<Vector4>(), pivot = new List<Vector4>(), drift = new List<Vector4>();
        readonly List<Color32> pigment = new List<Color32>();
        readonly List<int> indices = new List<int>();
        Vector4 cut, slide;
        float compressed, lift;
        int surface;
        float stain;
        System.Random rng = new System.Random(290212);
        // Screen and court are uploaded in order. Reuse the same staging buffers, never the Mesh.
        internal Masonry(int reserve=0){
            if(reserve<=0)return;
            points.Capacity=normals.Capacity=finish.Capacity=pivot.Capacity=drift.Capacity=pigment.Capacity=reserve;
            indices.Capacity=reserve*3/2;
        }
        internal void NextStream(){
            points.Clear();normals.Clear();finish.Clear();pivot.Clear();drift.Clear();pigment.Clear();indices.Clear();
            rng=new System.Random(290212);
            Rest();Finish(Slate);
        }
        const float X = 2.46f, Y = .984f, Z = 7.916f;
        const int Slate=0, Tile=1, Post=2, Beam=3, Lime=4, Flag=5, Metal=6;
        static V P(float x,float y,float z)=>new V(x,y,z);
        static readonly V U=V.up, F=V.forward, R=V.right;
        static Color C(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        float Range(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
        Color Var(int code,float v=.07f)=>C(code)*Range(1-v,1+v);
        void Finish(int type,float weather=0f){surface=type;stain=weather;}
        // Fall and return are evaluated on the original repair clock, including shadows.
        void Rest(){cut=slide=Vector4.zero;compressed=1;lift=0;}
        void From(V p,V start,float delay,float roll,float size,float hop){
            cut=new Vector4(p.x,p.y,p.z,Clamp(delay,.001f,.767f));
            V d=start-p;slide=new Vector4(d.x,d.y,d.z,roll);
            compressed=size;lift=hop;
        }
        int Put(V p,V n,Color32 c){
            int j=points.Count;points.Add(p);normals.Add(n);
            pigment.Add(c);finish.Add(new Vector4(surface,stain,compressed,lift));pivot.Add(cut);drift.Add(slide);return j;
        }
        void Id(int i,int j,int k){indices.Add(i);indices.Add(j);indices.Add(k);}
        void Tri(V a,V b,V c,Color dye){
            V n=V.Cross(b-a,c-a);
            if(n.sqrMagnitude<1e-16f)return;
            n=n/(float)Math.Sqrt(n.sqrMagnitude);
            Color32 tint=dye;
            Id(Put(a,n,tint),Put(b,n,tint),Put(c,n,tint));
        }
        void Face(V a,V b,V c,V d,Color dye,float shade=1){
            var n=V.Cross(b-a,c-a);
            if(n.sqrMagnitude<1e-16f){Tri(a,c,d,dye);return;}
            n=n/(float)Math.Sqrt(n.sqrMagnitude);
            // Quantize once per tint. The two edges share the same colour.
            Color32 lit=dye,edge=shade==1f?lit:(Color32)(dye*shade);
            int j=Put(a,n,edge);Put(b,n,edge);Put(c,n,lit);Put(d,n,lit);
            Id(j,j+1,j+2);Id(j,j+2,j+3);
        }
        // Chamfered bedding face, arris and shallow top bevel. Local axes can follow a path or a sloping eave.
        void Slab(V centre, V size,Color dye,float bevel=.006f,float angle=0){
            V D=P(Cos(angle),0,-Sin(angle));Block(centre,D*size.x,U*size.y,V.Cross(D,U)*size.z,dye,bevel);
        }
        void Block(V o,V a,V b,V c,Color dye,float bevel=.003f){
            var h=b*.5f;
            a*=.5f; c*=.5f;
            bevel=Min(bevel,Min(Min(a.magnitude,c.magnitude),h.magnitude)*.8f);
            V x=a.normalized*bevel,z=c.normalized*bevel, y=b.normalized*bevel;
            V p=o-h,q=o+h;
            V last=a-c, lastT=last-x+z;
            for(int i=0;i<4;i++){
                var cur=(i==0?-a-c:i==1?-a+c:i==2?a+c:a-c);
                var t=cur+(i==0?x+z:i==1?x-z:i==2?-x-z:-x+z);
                Face(p+last,p+cur,q+cur-y,q+last-y,dye,.81f);
                if(bevel>0) Face(q+last-y,q+cur-y,q+t,q+lastT,dye*1.06f);
                last=cur; lastT=t;
            }
            a-=x;c-=z;
            Face(q-a-c,q-a+c,q+a+c,q+a-c,dye*1.025f);
            a+=x;c+=z;
            Face(p-a-c,p+a-c,p+a+c,p-a+c,dye*.77f);
        }
        void Rod(V p,V q,float width,float depth,Color c){
            V d=(q-p).normalized;
            Block((p+q)*.5f,q-p,V.Cross(F,d)*width,F*depth,c,0);
        }
        // Row of ring voussoirs at a real opening. theta is measured from +X.
        static V Rad(float t)=>P(Cos(t),Sin(t),0);
        void Arc(V o,float r0,float r1,float z,float lo,float hi,int n,Color col){
            V f=F*(z*.5f);
            for(int k=0;k<n;k++){
                V a=Rad(Lerp(lo,hi,(float)k/n)),b=Rad(Lerp(lo,hi,(float)(k+1)/n));
                V l=o+a*r0,m=o+a*r1,t=o+b*r0,w=o+b*r1;
                Face(l+f,m+f,w+f,t+f,col);Face(l-f,t-f,w-f,m-f,col);
                Face(l-f,l+f,t+f,t-f,col*.87f);Face(m-f,w-f,w+f,m+f,col*.94f);
                if(k==0)Face(l-f,m-f,m+f,l+f,col*.87f);
                if(k==n-1)Face(t-f,t+f,w+f,w-f,col*.87f);
            }
        }
        // Lock the side returns to the smaller of the two original collider envelopes.
        // Keep the round light truly circular and rescale only the straight runs outside it.
        static float Retreat(float x){
            float d=x-X;
            return 2.354f+Sign(d)*(Min(.5f,Abs(d))+Max(0,Abs(d)-.5f)*.698f);
        }
        void Setback(){
            for(int i=0;i<points.Count;i++){
                var v=points[i];v.x=Retreat(v.x);points[i]=v;
                var o=pivot[i];
                if(o.w==0)continue;
                var move=drift[i];move.x=Retreat(o.x+move.x)-Retreat(o.x);
                o.x=Retreat(o.x);pivot[i]=o;drift[i]=move;
            }
        }
        public Mesh End(string label){
            var m=new Mesh{name=label};
            if(points.Count>=65535)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(points);m.SetNormals(normals);m.SetColors(pigment);m.SetUVs(0,finish);
            m.SetUVs(1,pivot);m.SetUVs(2,drift);m.SetTriangles(indices,0,true);
            m.bounds=new Bounds(m.bounds.center,m.bounds.size+P(.4f,.6f,1.1f));
            m.UploadMeshData(true);return m;
        }
    }
}
