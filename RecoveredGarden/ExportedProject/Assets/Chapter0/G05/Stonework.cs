using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace C0_G05
{
    // Local metres. Stone surfaces, cutwaters and the dry seed heads share one atlas-free material.
    internal sealed class Stonework
    {
        readonly List<Vector3> v;
        readonly List<Vector2> uv;
        readonly List<Color32> colors;
        readonly List<int> tri;
        // Reuse the rings for each boulder instead of allocating three arrays per stone.
        readonly Vector3[] low=new Vector3[7],mid=new Vector3[7],top=new Vector3[7];
        readonly System.Random rng;
        static readonly Vector3 up=Vector3.up;
        const float TAU=6.2831853f;
        internal Stonework(int seed)
        {
            rng=new System.Random(seed);
            int size=seed==507 ? 27000 : seed==513 ? 11200 : seed==56 ? 808 : seed==502 ? 4800 : seed==503 ? 120 : 3400;
            v=new List<Vector3>(size);
            uv=new List<Vector2>(size);
            colors=new List<Color32>(size);
            tri=new List<int>(size*3/2);
        }
        float R(float a,float b)=>a+(float)rng.NextDouble()*(b-a);
        static Color Tint(int rgb,float value=1)
        {
            Color c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            return new Color(c.r*value,c.g*value,c.b*value,1);
        }
        static Vector3 Dir(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,bool triangle=false)
        {
            int k=v.Count;
            Vector3 n=Vector3.Cross(b-a,c-a);
            bool top=Mathf.Abs(n.y)>Mathf.Max(Mathf.Abs(n.x),Mathf.Abs(n.z));
            bool side=Mathf.Abs(n.x)>Mathf.Abs(n.z);
            void Put(Vector3 p)
            {
                v.Add(p);
                colors.Add(tint);
                uv.Add(new Vector2(top||!side?p.x:p.z,top?p.z:p.y));
            }
            Put(a);Put(b);Put(c);if(!triangle)Put(d);
            tri.Add(k);tri.Add(k+1);tri.Add(k+2);
            if(triangle)return;
            tri.Add(k);tri.Add(k+2);tri.Add(k+3);
        }
        // A narrow coping covers exactly the original walk surface.
        void Slab(float y,float z0,float z1,float w,float thick,float bevel,Color tint)
        {
            Vector3 At(int j,float h,float inset) =>
                new Vector3((j==0||j==3?-1:1)*(w-inset),h,j<2?z0+inset:z1-inset);
            Vector3 Top(int j)=>At(j,y,bevel);
            Vector3 Shoulder(int j)=>At(j,y-bevel,0);
            Vector3 Foot(int j)=>At(j,y-thick,.003f);
            Quad(Top(0),Top(3),Top(2),Top(1),tint);
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                Quad(Top(i),Top(j),Shoulder(j),Shoulder(i),tint*1.10f);
                Quad(Shoulder(i),Shoulder(j),Foot(j),Foot(i),tint*.88f);
            }
            Quad(Foot(0),Foot(1),Foot(2),Foot(3),tint*.68f);
        }


        // Surveyed corners (rim XZ, foot XZ). The quay is deliberately open.
        internal void Terraces()
        {
            StoneRim(0.978f, new Vector4[]{
                new Vector4(3.55f,-27.84f,3.80f,-27.93f),
                new Vector4(3.71f,-27.19f,3.91f,-27.19f),
                new Vector4(3.76f,-26.17f,3.95f,-26.16f),
                new Vector4(3.87f,-25.05f,4.06f,-25.10f),
                new Vector4(4.06f,-23.95f,4.23f,-24.06f),
                new Vector4(4.22f,-23.22f,4.41f,-23.21f),
                new Vector4(4.24f,-22.80f,4.43f,-22.70f),
                new Vector4(4.18f,-22.42f,4.36f,-22.17f),
                new Vector4(3.94f,-21.83f,4.10f,-21.53f),
                new Vector4(3.61f,-20.88f,3.77f,-20.61f),
                new Vector4(3.32f,-19.86f,3.49f,-19.62f),
                new Vector4(3.22f,-19.48f,3.37f,-19.17f),
                new Vector4(3.16f,-19.44f,3.23f,-19.03f),
                new Vector4(3.09f,-19.46f,3.01f,-19.11f)
            });
            StoneRim(0.978f, new Vector4[]{
                new Vector4(1.13f,-21.36f,1.07f,-20.99f),
                new Vector4(0.63f,-21.76f,0.56f,-21.40f),
                new Vector4(0.13f,-22.14f,0.10f,-21.75f),
                new Vector4(-0.37f,-22.48f,-0.41f,-22.10f),
                new Vector4(-0.87f,-22.80f,-0.92f,-22.42f),
                new Vector4(-1.42f,-23.13f,-1.46f,-22.74f),
                new Vector4(-1.71f,-23.41f,-1.81f,-23.08f),
                new Vector4(-1.86f,-23.82f,-2.08f,-23.84f),
                new Vector4(-1.90f,-24.29f,-2.10f,-24.37f),
                new Vector4(-1.80f,-24.92f,-1.98f,-25.15f),
                new Vector4(-1.56f,-25.60f,-1.71f,-25.92f),
                new Vector4(-1.23f,-26.08f,-1.34f,-26.46f),
                new Vector4(-0.83f,-26.32f,-0.89f,-26.73f),
                new Vector4(-0.32f,-26.32f,-0.31f,-26.73f),
                new Vector4(0.26f,-26.31f,0.22f,-26.72f),
                new Vector4(0.86f,-26.43f,0.77f,-26.83f),
                new Vector4(1.44f,-26.70f,1.33f,-27.08f),
                new Vector4(2.00f,-27.11f,1.87f,-27.47f),
                new Vector4(2.50f,-27.63f,2.36f,-27.97f),
                new Vector4(2.87f,-28.07f,2.75f,-28.43f),
                new Vector4(3.24f,-28.20f,3.19f,-28.65f),
                new Vector4(3.55f,-27.84f,3.80f,-27.93f)
            });
            StoneRim(1.223f, new Vector4[]{
                new Vector4(-13.77f,-22.98f,-13.91f,-22.32f),
                new Vector4(-13.26f,-22.78f,-13.51f,-22.15f),
                new Vector4(-12.75f,-22.55f,-12.98f,-21.92f),
                new Vector4(-12.26f,-22.31f,-12.45f,-21.67f),
                new Vector4(-11.76f,-22.05f,-12.05f,-21.46f),
                new Vector4(-11.27f,-21.78f,-11.54f,-21.18f),
                new Vector4(-10.77f,-21.48f,-11.04f,-20.88f),
                new Vector4(-10.70f,-21.47f,-10.53f,-20.80f),
                new Vector4(-10.64f,-21.50f,-10.24f,-20.98f),
                new Vector4(-10.52f,-21.74f,-10.03f,-21.36f),
                new Vector4(-10.16f,-22.37f,-9.71f,-21.94f),
                new Vector4(-9.77f,-22.96f,-9.34f,-22.48f),
                new Vector4(-9.49f,-23.34f,-9.01f,-22.94f),
                new Vector4(-9.41f,-23.57f,-8.85f,-23.42f),
                new Vector4(-9.42f,-23.82f,-8.86f,-23.95f),
                new Vector4(-9.55f,-24.26f,-9.02f,-24.47f),
                new Vector4(-9.70f,-24.93f,-9.14f,-25.03f),
                new Vector4(-9.77f,-25.60f,-9.20f,-25.61f),
                new Vector4(-9.76f,-26.22f,-9.19f,-26.16f),
                new Vector4(-9.91f,-26.61f,-9.15f,-26.78f),
                new Vector4(-10.22f,-26.81f,-10.31f,-27.57f),
                new Vector4(-10.61f,-26.71f,-10.93f,-27.31f),
                new Vector4(-11.03f,-26.43f,-11.40f,-26.99f),
                new Vector4(-11.58f,-26.09f,-11.91f,-26.68f),
                new Vector4(-12.18f,-25.82f,-12.46f,-26.45f)
            },.145f);
            StoneRim(1.972f, new Vector4[]{
                new Vector4(13.03f,-48.40f,12.82f,-50.52f),
                new Vector4(11.89f,-48.44f,11.90f,-50.53f),
                new Vector4(10.87f,-48.46f,10.59f,-50.57f),
                new Vector4(10.09f,-47.96f,9.57f,-49.92f),
                new Vector4(9.44f,-46.96f,8.72f,-48.60f),
                new Vector4(8.98f,-45.52f,8.13f,-46.72f),
                new Vector4(8.79f,-44.20f,7.84f,-44.60f),
                new Vector4(8.87f,-43.20f,7.84f,-43.33f),
                new Vector4(9.17f,-42.34f,8.74f,-40.65f),
                new Vector4(9.75f,-41.73f,9.60f,-39.74f),
                new Vector4(10.84f,-41.03f,10.60f,-39.09f),
                new Vector4(11.84f,-40.35f,11.64f,-38.39f)
            },crest:new[] {
                // Set the upper courses beyond the two seasonal trunk profiles.
                // The bed, high-water line and inner edge of the cap stay put.
                Vector2.zero, new Vector2(0,-.535f), new Vector2(-.12f,-.425f),
                new Vector2(-.17f,-.23f), new Vector2(-.36f,-.18f),
                new Vector2(-.38f,-.11f), new Vector2(-.09f,0)
            });
        }
        void StoneRim(float level,Vector4[] samples,float projection=1,Vector2[] crest=null)
        {
            // Coping, ledge and battered face set into the grass-bank cut.
            // The extra footing width below water hides the old vertical UV stretch.
            for(int j=0;j<samples.Length-1;j++)
            {
                Vector3 P(int i,float h,float outwards)
                {
                    var q=samples[i];
                    var toe=new Vector3(q.z,-.14f,q.w);
                    var rim=new Vector3(q.x,level,q.y);
                    var n=toe-rim;n.y=0;
                    // On the sunken pickup bend the natural bank meets the walkable
                    // bed. Pull the veneer back into the turf instead of over the path.
                    toe-=n*(1-projection)*.045f;
                    var a=Vector3.LerpUnclamped(toe,rim,(h+.14f)/(level+.14f));
                    if(crest!=null && i<crest.Length && outwards>=0)
                    {
                        float t=Mathf.Clamp01((h-level*.44f)/(level*.56f));
                        a.x+=crest[i].x*t;
                        a.z+=crest[i].y*t;
                    }
                    return a+n.normalized*(outwards*projection);
                }
                void Band(float lo,float hi,float left,float right,int rgb)
                {
                    Color c=Tint(rgb,R(.86f,1.09f));
                    Vector3 a=P(j,lo,left),b=P(j+1,lo,left);
                    Vector3 d=P(j,hi,right),e=P(j+1,hi,right);
                    Quad(a,b,e,d,c);
                    var A=Vector3.Lerp(a,b,.008f);var B=Vector3.Lerp(a,b,.992f);
                    var D=Vector3.Lerp(d,e,.008f);var E=Vector3.Lerp(d,e,.992f);
                    var normal=Vector3.Cross(d-a,b-a).normalized;
                    if(Vector3.Dot(normal,a-P(j,lo,0))<0)normal=-normal;
                    var lip=normal*(R(.015f,.042f)*projection);
                    Quad(A+lip,B+lip,E+lip,D+lip,c*1.20f);
                    Quad(A,A+lip,D+lip,D,c*.91f);
                    Quad(B,E,E+lip,B+lip,c*.91f);
                    Quad(D,D+lip,E+lip,E,c*1.09f);
                    if(crest!=null && lo>0)
                        Quad(A,B,B+lip,A+lip,c*.76f);
                }
                Band(-.14f,level*.44f,.22f,.17f,0x585c56);
                Band(level*.44f,level-.169f,.17f,.129f,0x707164);
                Band(level-.169f,level+.007f,.153f,.141f,0x838477);
                if(crest!=null)
                {
                    // Close the underside at the offset between the face and coping.
                    float y=level-.169f;
                    Quad(P(j,y,.129f),P(j+1,y,.129f),P(j+1,y,.153f),P(j,y,.153f),Tint(0x52554d));
                }
                float edge=crest==null ? .142f : .141f;
                var a=P(j,level+.007f,edge);
                var b=P(j+1,level+.007f,edge);
                var c=P(j+1,level+.019f,.111f);
                var d=P(j,level+.019f,.111f);
                Quad(a,b,c,d,Tint(0x999688));
                Quad(d,c,P(j+1,level+.013f,-.18f),P(j,level+.013f,-.18f),Tint(0x89897b,R(.95f,1.07f)));
            }
        }
        // Survey of the three static treads, not the movable stepping stones.
        // The exported stair has shear in all three axes. Work in its own
        // basis so the stone skin follows each existing tread to within 12 mm.
        internal void TeaStair()
        {
            var origin=new Vector3(-11.657175f,.79505f,-17.78174f);
            var right=new Vector3(.899925f,.02897f,.90604f);
            var run=new Vector3(.315841f,.03986f,-.553179f);
            var rise=new Vector3(-.009783f,.147078f,.005012f);
            Vector3 P(float x,float d,float h)=>origin+right*x+run*d+rise*h;

            // Long nosing, a dark setback and shallow rounded wear on each lip.
            for(int j=0;j<3;j++)
            {
                float h=3-j,d=(j+1)/3f;
                Color slab=Tint(j==0?0x999787:j==1?0x939284:0x8c8d80);
                void Strip(float d0,float h0,float d1,float h1,float light)=>
                    Quad(P(-1,d0,h0),P(1,d0,h0),P(1,d1,h1),P(-1,d1,h1),slab*light);
                Strip(d-.34f,h+.066f,d+.008f,h+.066f,1);
                Strip(d+.008f,h+.066f,d+.032f,h-.035f,1.05f);
                Strip(d+.032f,h-.035f,d+.032f,h-.29f,.94f);
                Strip(d+.032f,h-.29f,d+.015f,h-.34f,.74f);
                Strip(d+.015f,h-.34f,d+.015f,h-1.08f,.81f);
            }
            // The landing used to end in midair. Run two offset courses down
            // into the silt, including the outside faces of the two cheeks.
            void Course(float x0,float x1,float depth,float h0,float h1,int rgb)
            {
                Vector3 A(float x,float h)=>P(x,depth,h);
                var a=A(x0,h0);var b=A(x1,h0);var c=A(x1,h1);var d=A(x0,h1);
                var tone=Tint(rgb);
                Quad(a,b,c,d,tone);
                Quad(d,c,P(x1,depth-.24f,h1),P(x0,depth-.24f,h1),tone*1.09f);
                Quad(a,d,P(x0,0,h1),P(x0,0,h0),tone*.9f);
                Quad(b,c,P(x1,0,h1),P(x1,0,h0),tone*.9f);
            }
            Course(-1.04f,1.04f,1.005f,-2.05f,.02f,0x686b63);
            Course(-1.02f,-.24f,1.08f,-4.02f,-1.99f,0x606459);
            Course(-.24f,1.02f,1.11f,-4.02f,-1.99f,0x575d57);
            Course(-1.04f,1.04f,1.19f,-7.25f,-4,0x4b514c);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float inner=.94f*sign,outer=1.34f*sign;
                Course(.981f*sign,1.288f*sign,1.245f,-1.55f,.52f,0x77796e);
                Course(.955f*sign,1.316f*sign,1.31f,-2.12f,-1.51f,0x8b8a79);
                Course(.976f*sign,1.303f*sign,1.27f,-4.25f,-2.08f,0x61665f);
                Course(.951f*sign,1.332f*sign,1.36f,-7.24f,-4.2f,0x51574f);
                void Cheek(float d0,float h0,float d1,float h1)
                {
                    var a=P(inner,d0,h0);var b=P(outer,d0,h0);
                    var c=P(outer,d1,h1);var e=P(inner,d1,h1);
                    var edge=rise*.66f;
                    Quad(a,b,c,e,Tint(0x9b9b8b));
                    Quad(a,e,e-edge,a-edge,Tint(0x77796f));
                    Quad(b,c,c-edge,b-edge,Tint(0x7f8075));
                    Quad(b-edge,c-edge,e-edge,a-edge,Tint(0x60615a));
                }
                Cheek(-.06f,3.54f,.278f,3.54f);
                Quad(P(inner,-.06f,3.54f),P(outer,-.06f,3.54f),
                     P(outer,-.06f,2.88f),P(inner,-.06f,2.88f),Tint(0x797b72));
                Cheek(.278f,3.54f,1.293f,.865f);
                Cheek(1.293f,.865f,1.311f,.78f);
                Quad(P(inner,1.311f,.78f),P(outer,1.311f,.78f),
                     P(outer,1.311f,.12f),P(inner,1.311f,.12f),Tint(0x797b72));
                foreach(float x in new[]{.988f*sign,1.286f*sign})
                    Quad(P(x,-.015f,3.15f),P(x,1.245f,.53f),P(x,1.245f,-1.55f),P(x,-.015f,-1.55f),Tint(0x72776b));
            }
            // The turf corner rolls from the stair towards the old willow.
            // Keep the water-facing stones below the 0.66 m grass shelf.
            Rock(new Vector3(-10.10f,-.1f,-17.31f),.41f,.58f,.77f);
            Rock(new Vector3(-9.87f,-.1f,-17.30f),.355f,.71f,.90f);
            Rock(new Vector3(-9.46f,-.1f,-17.395f),.36f,.68f,.91f);
            Rock(new Vector3(-9.24f,-.1f,-17.56f),.21f,.36f,.87f);
            Rock(new Vector3(-9.10f,-.1f,-17.43f),.34f,.69f,.81f);
            Rock(new Vector3(-8.94f,-.1f,-17.14f),.29f,.68f,.96f);
            Rock(new Vector3(-8.77f,-.1f,-16.83f),.30f,.46f,.8f);
            Rock(new Vector3(-8.72f,-.1f,-16.57f),.30f,.62f,.76f);
            Rock(new Vector3(-8.99f,-.1f,-17.46f),.17f,.30f,.82f);
        }
        // Follow the dogleg at wall 22. No changes to the long straight
        // courses or their RNG sequence. At high water the ledge still reads.
        internal void WallTurn()
        {
            StoneRim(.79f,new[]{
                new Vector4(6.22f,-41.84f,6.11f,-42.09f),
                new Vector4(6.86f,-41.86f,6.71f,-42.17f),
                new Vector4(7.30f,-42.08f,7.09f,-42.31f),
                new Vector4(7.93f,-42.79f,7.72f,-43.02f),
                new Vector4(8.55f,-43.49f,8.31f,-43.71f),
                new Vector4(9.06f,-44.04f,8.84f,-44.24f)
            });
            Rock(new Vector3(6.68f,-.1f,-42.39f),.47f,.53f,.78f);
            Rock(new Vector3(7.52f,-.1f,-43.04f),.56f,.68f,.84f);
            Rock(new Vector3(7.91f,-.1f,-43.68f),.48f,.61f,.82f);

            // The ends of walls 11 and 22 are offset in plan and their eaves
            // differ by 0.10 m. A narrow dressed return joins the two reveals.
            void Corner(float lo,float hi,float spread,int rgb)
            {
                var a=new Vector3(7.135f-spread,lo,-41.162f+spread);
                var b=new Vector3(6.776f-spread,lo,-41.474f);
                var c=new Vector3(7.018f,lo,-41.720f-spread);
                var d=new Vector3(7.380f+spread,lo,-41.350f+spread);
                var h=up*(hi-lo);
                var col=Tint(rgb);
                Quad(a,b,b+h,a+h,col*.91f);
                Quad(b,c,c+h,b+h,col);
                Quad(c,d,d+h,c+h,col*.89f);
                Quad(d,a,a+h,d+h,col*.83f);
                Quad(a+h,b+h,c+h,d+h,col*1.08f);
                Quad(d,c,b,a,col*.70f);
            }
            // Sink the projecting end 30 mm into the 0.615 m apron.
            Corner(.585f,.942f,.047f,0x565952);
            Corner(.931f,1.791f,0,0x81817a);
            Corner(1.782f,1.957f,.032f,0x454b4b);

            // Surveyed sections of the short exposed willow slope, from
            // the tea steps to the turn. The foot tapers into the bed.
            Vector3 toe=default,foot=default,fold=default,rim=default;
            bool first=true;
            void Face(Vector3 a,Vector3 heel,Vector3 b,Vector3 c,int rgb)
            {
                if(!first)
                {
                    var tone=Tint(rgb);tone.a=.42f;
                    Quad(toe,a,heel,foot,tone*.84f);
                    Quad(foot,heel,b,fold,tone*.91f);
                    Quad(fold,b,c,rim,tone);
                    var tuck=new Vector3(-.045f,-.012f,.056f);
                    Quad(rim,c,c+tuck,rim+tuck,tone);
                }
                first=false;toe=a;foot=heel;fold=b;rim=c;
            }
            Face(new Vector3(-10.1805f,-0.122f,-17.5794f),new Vector3(-10.1303f,0.033f,-17.4925f),new Vector3(-10.1045f,0.14f,-17.4477f),new Vector3(-10.011f,0.548f,-17.2858f),0x62605a);
            Face(new Vector3(-10.0877f,-0.122f,-17.6446f),new Vector3(-10.0449f,0.033f,-17.5529f),new Vector3(-10.0228f,0.14f,-17.5054f),new Vector3(-9.9411f,0.6f,-17.3302f),0x62605a);
            Face(new Vector3(-9.9919f,-0.122f,-17.7117f),new Vector3(-9.9568f,0.033f,-17.6151f),new Vector3(-9.9385f,0.14f,-17.5649f),new Vector3(-9.8584f,0.63f,-17.3448f),0x686963);
            Face(new Vector3(-9.8897f,-0.122f,-17.7753f),new Vector3(-9.8628f,0.033f,-17.6746f),new Vector3(-9.8487f,0.14f,-17.6221f),new Vector3(-9.7911f,0.588f,-17.4069f),0x5b5d58);
            Face(new Vector3(-9.7812f,-0.122f,-17.8377f),new Vector3(-9.7628f,0.033f,-17.7338f),new Vector3(-9.7532f,0.14f,-17.6793f),new Vector3(-9.716f,0.586f,-17.4682f),0x5f625c);
            Face(new Vector3(-9.665f,-0.122f,-17.8983f),new Vector3(-9.6556f,0.033f,-17.791f),new Vector3(-9.6506f,0.14f,-17.7341f),new Vector3(-9.6302f,0.619f,-17.5016f),0x68655c);
            Face(new Vector3(-9.54f,-0.122f,-17.9465f),new Vector3(-9.54f,0.033f,-17.8362f),new Vector3(-9.54f,0.14f,-17.7774f),new Vector3(-9.54f,0.636f,-17.5287f),0x656055);
            Face(new Vector3(-9.4079f,-0.122f,-17.9802f),new Vector3(-9.4178f,0.033f,-17.8667f),new Vector3(-9.4232f,0.14f,-17.8053f),new Vector3(-9.4434f,0.597f,-17.5742f),0x64645a);
            Face(new Vector3(-9.2705f,-0.122f,-17.9983f),new Vector3(-9.2911f,0.033f,-17.8814f),new Vector3(-9.3025f,0.14f,-17.817f),new Vector3(-9.3419f,0.614f,-17.5935f),0x62605a);
            Face(new Vector3(-9.13f,-0.122f,-18.0003f),new Vector3(-9.1624f,0.033f,-17.8792f),new Vector3(-9.1804f,0.14f,-17.812f),new Vector3(-9.2385f,0.548f,-17.5951f),0x62605a);
            Face(new Vector3(-8.9891f,-0.122f,-17.9836f),new Vector3(-9.034f,0.033f,-17.8602f),new Vector3(-9.0595f,0.14f,-17.7901f),new Vector3(-9.1547f,0.6f,-17.5287f),0x686963);
            Face(new Vector3(-8.8542f,-0.122f,-17.9406f),new Vector3(-8.9081f,0.033f,-17.8251f),new Vector3(-8.9424f,0.14f,-17.7516f),new Vector3(-9.0713f,0.63f,-17.4751f),0x5b5d58);
            Face(new Vector3(-8.7793f,-0.122f,-17.9008f),new Vector3(-8.8459f,0.033f,-17.7754f),new Vector3(-8.8842f,0.14f,-17.7035f),new Vector3(-9.0105f,0.588f,-17.4658f),0x5f625c);
            Face(new Vector3(-8.743f,-0.122f,-17.8504f),new Vector3(-8.806f,0.033f,-17.7414f),new Vector3(-8.8406f,0.14f,-17.6813f),new Vector3(-8.9843f,0.586f,-17.4326f),0x68655c);
            Face(new Vector3(-8.6572f,-0.122f,-17.7308f),new Vector3(-8.7273f,0.033f,-17.6306f),new Vector3(-8.7657f,0.14f,-17.5759f),new Vector3(-8.9243f,0.603f,-17.3493f),0x64645a);
            Face(new Vector3(-8.6244f,-0.122f,-17.6851f),new Vector3(-8.6973f,0.033f,-17.5883f),new Vector3(-8.737f,0.14f,-17.5356f),new Vector3(-8.9053f,0.605f,-17.3123f),0x64645a);
            Face(new Vector3(-8.5766f,-0.122f,-17.6182f),new Vector3(-8.6535f,0.033f,-17.5265f),new Vector3(-8.6953f,0.14f,-17.4767f),new Vector3(-8.8747f,0.608f,-17.2629f),0x64645a);
            Face(new Vector3(-8.5454f,-0.122f,-17.5746f),new Vector3(-8.6229f,0.033f,-17.4885f),new Vector3(-8.6681f,0.14f,-17.4384f),new Vector3(-8.86f,0.61f,-17.2252f),0x64645a);
            Face(new Vector3(-8.5224f,-0.122f,-17.5423f),new Vector3(-8.6002f,0.033f,-17.4603f),new Vector3(-8.6697f,0.14f,-17.3871f),new Vector3(-8.8484f,0.6115f,-17.1988f),0x64645a);
            Face(new Vector3(-8.4996f,-0.122f,-17.5104f),new Vector3(-8.6072f,0.033f,-17.4028f),new Vector3(-8.65f,0.14f,-17.36f),new Vector3(-8.837f,0.613f,-17.173f),0x64645a);
            Face(new Vector3(-8.508f,-0.122f,-17.4324f),new Vector3(-8.5799f,0.033f,-17.3653f),new Vector3(-8.6247f,0.14f,-17.3235f),new Vector3(-8.8261f,0.615f,-17.1357f),0x64645a);
            Face(new Vector3(-8.4786f,-0.122f,-17.3607f),new Vector3(-8.5766f,0.033f,-17.2784f),new Vector3(-8.6177f,0.14f,-17.2439f),new Vector3(-8.8108f,0.618f,-17.0819f),0x64645a);
            Face(new Vector3(-8.4688f,-0.122f,-17.22f),new Vector3(-8.5576f,0.033f,-17.1579f),new Vector3(-8.6044f,0.14f,-17.1251f),new Vector3(-8.7634f,0.586f,-17.0138f),0x656055);
            Face(new Vector3(-8.4686f,-0.122f,-17.0886f),new Vector3(-8.5419f,0.033f,-17.0463f),new Vector3(-8.5873f,0.14f,-17.02f),new Vector3(-8.783f,0.619f,-16.907f),0x64645a);
            Face(new Vector3(-8.4614f,-0.122f,-16.973f),new Vector3(-8.5334f,0.033f,-16.9394f),new Vector3(-8.5776f,0.14f,-16.9188f),new Vector3(-8.7931f,0.636f,-16.8183f),0x62605a);
            Face(new Vector3(-8.4624f,-0.122f,-16.8622f),new Vector3(-8.5354f,0.033f,-16.8357f),new Vector3(-8.5766f,0.14f,-16.8206f),new Vector3(-8.7674f,0.597f,-16.7512f),0x62605a);
            Face(new Vector3(-8.4646f,-0.122f,-16.7581f),new Vector3(-8.539f,0.033f,-16.7382f),new Vector3(-8.5804f,0.14f,-16.7271f),new Vector3(-8.7725f,0.614f,-16.6757f),0x686963);
            Face(new Vector3(-8.4688f,-0.122f,-16.6589f),new Vector3(-8.543f,0.033f,-16.6458f),new Vector3(-8.5842f,0.14f,-16.6385f),new Vector3(-8.7551f,0.548f,-16.6084f),0x5b5d58);
            Face(new Vector3(-8.4698f,-0.122f,-16.5636f),new Vector3(-8.5432f,0.033f,-16.5572f),new Vector3(-8.5836f,0.14f,-16.5537f),new Vector3(-8.7787f,0.6f,-16.5366f),0x5f625c);
            Face(new Vector3(-8.4688f,-0.122f,-16.47f),new Vector3(-8.5422f,0.033f,-16.47f),new Vector3(-8.5827f,0.14f,-16.47f),new Vector3(-8.7684f,0.63f,-16.47f),0x68655c);
            Face(new Vector3(-8.468f,-0.122f,-16.3762f),new Vector3(-8.5414f,0.033f,-16.3826f),new Vector3(-8.582f,0.14f,-16.3862f),new Vector3(-8.7714f,0.588f,-16.4028f),0x656055);
            Face(new Vector3(-8.4664f,-0.122f,-16.2807f),new Vector3(-8.5405f,0.033f,-16.2938f),new Vector3(-8.5815f,0.14f,-16.301f),new Vector3(-8.7761f,0.586f,-16.3353f),0x64645a);
            Face(new Vector3(-8.4602f,-0.122f,-16.1807f),new Vector3(-8.5346f,0.033f,-16.2006f),new Vector3(-8.5761f,0.14f,-16.2117f),new Vector3(-8.7753f,0.619f,-16.2651f),0x62605a);
            Face(new Vector3(-8.4539f,-0.122f,-16.0747f),new Vector3(-8.5285f,0.033f,-16.1018f),new Vector3(-8.5704f,0.14f,-16.1171f),new Vector3(-8.7737f,0.636f,-16.1911f),0x62605a);
            Face(new Vector3(-8.4459f,-0.122f,-15.9598f),new Vector3(-8.522f,0.033f,-15.9953f),new Vector3(-8.5644f,0.14f,-16.0151f),new Vector3(-8.7618f,0.597f,-16.1071f),0x686963);
        }

        // Stay on the flank of the original landing, away from the bow.
        internal void Landing()
        {
            Rock(new Vector3(-6.18f,.01f,-64.06f),.39f,.60f,.82f);
            Rock(new Vector3(-6.59f,.01f,-64.08f),.55f,.75f,.86f);
            Rock(new Vector3(-6.93f,.01f,-63.91f),.31f,.51f,.93f);
            Rock(new Vector3(-7.54f,.01f,-64.10f),.58f,.63f,.87f);
            Rock(new Vector3(-7.97f,.01f,-64.09f),.49f,.72f,.76f);
        }

        internal void BoatRest()
        {
            // Both bunks slide under the waterline as the boat lifts free.
            var center=new Vector3(.04f,0,-27.70f);
            var along=Dir(-2.093f);
            var across=Dir(-.522f);
            void Beam(float offset,float lateral,float w,float bottom,float top,float depth,int tint)
            {
                var mid=center+along*offset+across*lateral;
                Vector3 P(int x,int z,float y)=>mid+across*(w*x)+along*(depth*z)+up*y;
                var a=P(-1,-1,bottom);var b=P(-1,1,bottom);var c=P(1,1,bottom);var d=P(1,-1,bottom);
                var h=up*(top-bottom);var color=Tint(tint);
                Quad(a,b,b+h,a+h,color);Quad(b,c,c+h,b+h,color*.88f);
                Quad(c,d,d+h,c+h,color);Quad(d,a,a+h,d+h,color*.88f);
                Quad(a+h,b+h,c+h,d+h,color*1.18f);
            }
            foreach(float mark in new[]{-.48f,.51f})
            {
                Beam(mark,0,.65f,.45f,.639f,.091f,0x755135);
                Beam(mark,-.39f,.094f,-.16f,.49f,.085f,0x58402c);
                Beam(mark,.39f,.094f,-.16f,.49f,.085f,0x58402c);
            }
        }
        internal void EastWall()
        {
            // The first lake ends at X 6.14 to 6.41, the plaster runs farther
            // east. Step the skirt out under the plaster and bury it in the mud.
            float Wall(float z)=>z>-18.81f?7.03f+(-z-10.43f)*.05131f:
                z>-34.12f?7.46f+(-z-18.81f)*.04638f:8.17f+(-z-34.12f)*.08812f;
            void Course(float a,float b,float bottom,float top,float inset,float front,Color tint)
            {
                // At the far end the plaster turns west. Keep the raised
                // course in front of wall 11 instead of receding behind it.
                float X(float z)=>inset>0 && z< -27f
                    ? Mathf.Min(front,8.178f+.07970f*(z+26.712f)) : front;
                Vector3 A(float z,float y,float delta)=>new Vector3(X(z)+delta,y,z);
                Vector3 B(float z,float y)=>new Vector3(Wall(z)+inset,y,z);
                var l=A(a,bottom,.012f);var r=A(b,bottom,.012f);
                var m=A(a,top-.024f,0);var n=A(b,top-.024f,0);
                var u=A(a,top,.026f);var v=A(b,top,.026f);
                Quad(l,r,n,m,tint);
                Quad(m,n,v,u,tint*1.14f);
                Quad(u,v,B(b,top),B(a,top),tint*.92f);
                Quad(l,m,B(a,top),B(a,bottom),tint*.84f);
                Quad(r,n,B(b,top),B(b,bottom),tint*.84f);
            }
            float start=-10.42f;
            for(int j=0;j<27;j++)
            {
                float end=Mathf.Lerp(-10.42f,-41.99f,(j+1)/27f);
                float x=5.97f+Mathf.Sin(.53f*j)*.057f;
                Course(start,end,-.23f,.467f,0,x,Tint(0x53564f,R(.90f,1.10f)));
                Course(start,end,.461f,.615f,0,x-.049f,Tint(0x6d706a,R(.91f,1.10f)));
                // A narrow higher course meets the plaster behind the coping.
                Course(start,end,.595f,.844f,.03f,Wall(start)-.56f,Tint(0x494e49,R(.89f,1.10f)));
                start=end;
            }
            Shelf(5.75f,-13.42f,4.1f,1.61f,-.09f,1.16f);
            Shelf(5.68f,-19.62f,5.5f,1.54f,-.09f,1.19f);
            Shelf(5.59f,-25.31f,3.2f,1.49f,-.09f,.99f);
        }
        internal void Quay()
        {
            Vector3 At(float x,float z,float y)=>new Vector3(2.402f-.7239003f*x+.6899049f*z,y,
                                                           -20.715f-.6899049f*x-.7239003f*z);
            foreach(float side in new[]{-1f,1f})
            {
                for(int j=0;j<7;j++)
                {
                    float z=-3.01f+.38f*j;
                    if(j==0 && side>0)z+=.20f;
                    float next=j==6?-.23f:-3.01f+.38f*(j+1);
                    float top=-.085f+(1.07f/7f)*(j+1)-.018f;
                    float inner=side*.944f,outer=side*(1.13f+.018f*Mathf.Sin(j));
                    if(side>0 && j<2){ inner=.868f; outer=.944f; }
                    var a=At(inner,z,top);var b=At(outer,z,top-.017f);
                    var c=At(outer,next,top-.017f);var d=At(inner,next,top);
                    var tone=Tint(0x83847a,R(.93f,1.08f));
                    Quad(a,b,c,d,tone);
                    Quad(At(inner,z,-.18f),At(outer,z,-.18f),b,a,tone*.87f);
                    Quad(At(outer,z,-.18f),At(outer,next,-.18f),c,b,tone*.86f);
                }
            }
            // The western end abuts a stepping stone. Keep every rock below its deck.
            for(int j=0;j<7;j++)
            {
                float z=-2.52f+j*.37f;
                Rock(At(-1.59f,z,-.105f),R(.31f,.49f),.42f+j*.090f,R(.63f,1f));
                Rock(At(1.49f,z,-.105f),R(.24f,.39f),j==0?.12f:.36f+j*.074f,.84f);
            }
            Shelf(3.82f,-20.46f,2.53f,1.14f,-.08f,1.35f);
            Shelf(-.58f,-21.88f,1.76f,.85f,-.08f,1.13f);
        }

        internal Mesh Crossing()
        {
            // The original 0.653 x 2.8647 tread stays at local Y=1. The
            // aperture runs under this stone, never between two walkable treads.
            const float end=1.43235f, halfSpan=.94f;
            Slab(1,-end,end,.3265f,.128f,.017f,Tint(0xb1aaa0));
            Slab(.881f,-end+.028f,end-.028f,.300f,.071f,.008f,Tint(0x756f63));
            foreach(float sign in new[]{-1f,1f})
            {
                float z=sign*1.162f;
                // Bury the pier's bevel inside the apron. The old exposed bevel caught a dotted highlight.
                Slab(.848f,z-.231f,z+.231f,.271f,1.848f,.008f,Tint(0x75766a));
                Slab(.465f,z-.264f,z+.264f,.295f,.13f,.012f,Tint(0x858371));
                Slab(.193f,z-.259f,z+.259f,.287f,.19f,.016f,Tint(0x686b61));
            }
            // Long, low segmental arch, deep reveal and individually jointed voussoirs.
            Vector3 Arch(float u,float x,float t)
            {
                float f=1-u*u;
                float underside=.450f+.241f*f;
                return new Vector3(x,Mathf.Lerp(underside,.834f,t),u*halfSpan);
            }
            const int count=11;
            for(int k=0;k<count;k++)
            {
                float a=-1f+2f*k/count, b=-1f+2f*(k+1)/count;
                var body=Tint(0x8b897e,R(.91f,1.05f));
                Quad(Arch(a,-.257f,0),Arch(a,.257f,0),Arch(b,.257f,0),Arch(b,-.257f,0),body*.56f);
                foreach(float sign in new[]{-1f,1f})
                {
                    float x=.257f*sign, lip=(k==count/2?.285f:.274f)*sign;
                    float l=a+.003f,r=b-.003f;
                    Quad(Arch(a,x,0),Arch(b,x,0),Arch(b,x,1),Arch(a,x,1),body*.55f);
                    Quad(Arch(l,lip,0),Arch(r,lip,0),Arch(r,lip,1),Arch(l,lip,1),body);
                    Quad(Arch(l,x,0),Arch(r,x,0),Arch(r,lip,0),Arch(l,lip,0),body*.69f);
                    Quad(Arch(l,x,0),Arch(l,lip,0),Arch(l,lip,1),Arch(l,x,1),body*.78f);
                    Quad(Arch(r,x,0),Arch(r,lip,0),Arch(r,lip,1),Arch(r,x,1),body*.78f);
                }
            }
            return Finish("Pier and arch");
        }
        void Rock(Vector3 p,float r,float h,float aspect)
        {
            float a=R(0,TAU);
            var ax=Dir(a);var az=Dir(a+1.570796f);
            var tone=Tint(rng.Next(3)==0?0x797568:0x6e706d,R(.85f,1.07f));
            tone.a=.42f;
            const int n=7;

            for(int k=0;k<n;k++)
            {
                float t=(k+R(-.2f,.2f))*TAU/n;
                var v=(ax*Mathf.Cos(t)+az*(aspect*Mathf.Sin(t)))*r*R(.82f,1.18f);
                low[k]=p+v*.80f-up*.16f;
                mid[k]=p+v+up*h*R(.39f,.84f);
                top[k]=p+v*R(.38f,.74f)+up*h*R(.82f,1.14f)+ax*(r*.12f);
            }
            Vector3 center=p+up*h*1.01f+ax*(r*.12f);
            for(int k=0;k<n;k++)
            {
                int j=(k+1)%n;
                Quad(low[k],mid[k],mid[j],low[j],tone*.80f);
                Quad(mid[k],top[k],top[j],mid[j],tone*R(.89f,1.04f));
                Quad(top[k],center,top[j],default,tone*R(.99f,1.11f),true);
            }
        }
        internal void Shelf(float x,float z,float length,float angle,float baseY,float scale)
        {
            var axis=Dir(angle);var side=Dir(angle+1.570796f);
            var p=new Vector3(x,baseY,z);
            int count=Mathf.CeilToInt(length/(.48f*scale));
            for(int i=0;i<count;i++)
            {
                var at=p+axis*((i+.5f+R(-.28f,.28f))*length/count-length*.5f)+side*R(-.18f,.18f);
                float r=R(.31f,.62f)*scale;
                Rock(at,r,R(.46f,.82f)*scale,R(.56f,.96f));
                if(i%2==0) Rock(at+side*(r*.61f)+axis*.28f,r*.54f,.33f*scale,.84f);
            }
        }
        // Survey of the exposed undersides of two long east-bank limestones
        // (4524 / 4520). Close the dry gap under the ledge all the way back
        // to the outside of the bed. A second, shorter tier breaks the toe.
        internal void EastFoot()
        {
            Vector3[] profile={
                new Vector3(16.50f,.78f,-51.65f),new Vector3(14.14f,1.43f,-52.62f),
                new Vector3(12.47f,1.34f,-53.46f),new Vector3(11.81f,1.28f,-54.38f),
                new Vector3(11.84f,1.28f,-55.17f),new Vector3(12.06f,1.19f,-56.16f),
                new Vector3(12.60f,1.37f,-57.23f),new Vector3(12.14f,1.22f,-58.01f),
                new Vector3(11.65f,.92f,-59.11f),new Vector3(11.87f,.93f,-60.04f),
                new Vector3(11.86f,1.08f,-60.98f),new Vector3(11.10f,1.13f,-61.96f),
                new Vector3(11.35f,1.35f,-63.20f),new Vector3(11.50f,1.53f,-64.19f),
                new Vector3(11.87f,1.59f,-65.40f),new Vector3(12.2f,1.89f,-66.34f),
                new Vector3(12.58f,2.04f,-67.47f),new Vector3(12.91f,2.18f,-68.53f),
                new Vector3(13.72f,1.85f,-69.45f),new Vector3(16.82f,1.32f,-70.11f)
            };
            Vector3 a=default,b=default,c=default,d=default,e=default;
            for(int i=0;i<profile.Length;i++)
            {
                var p=profile[i];
                var A=new Vector3(p.x-R(.45f,.96f),-.30f,p.z);
                var B=new Vector3(p.x-R(.38f,.69f),R(.35f,.64f),p.z+R(-.17f,.15f));
                var C=new Vector3(p.x-.13f,p.y*.74f,p.z+.03f);
                var D=p+new Vector3(.30f,.09f,0);
                var E=new Vector3(18.4f,p.y+.20f,p.z);
                var stone=Tint(0x7f827e,R(.86f,1.12f));stone.a=.41f;
                if(i>0)
                {
                    Quad(a,b,B,A,stone*.86f);Quad(b,c,C,B,stone*.91f);
                    Quad(c,d,D,C,stone);Quad(d,e,E,D,stone*.81f);
                }
                if(i==0||i==profile.Length-1)
                {
                    var foot=new Vector3(E.x,A.y,E.z);
                    Quad(A,B,C,foot,stone*.75f);Quad(C,D,E,foot,stone*.84f);
                }
                a=A;b=B;c=C;d=D;e=E;
            }
            Shelf(12.72f,-53.61f,3.28f,2.34f,-.11f,1.53f);
            Shelf(11.54f,-55.45f,2.25f,1.26f,-.12f,1.33f);
            Shelf(11.66f,-57.21f,2.10f,1.90f,-.12f,1.26f);
            Shelf(10.82f,-61.02f,3.51f,1.46f,-.10f,1.47f);
            Shelf(11.18f,-64.32f,2.92f,1.28f,-.12f,1.74f);
            Shelf(11.45f,-66.78f,2.53f,1.22f,-.12f,1.46f);
        }
        internal void NorthFoot()
        {
            // Across the wall facing the crossing. Its far end sits behind rocks.
            var rim=new Vector4[12];
            for(int j=0;j<rim.Length;j++)
            {
                float x=-4.29f+.97f*j;
                float z=-9.924f-.101f*x;
                rim[j]=new Vector4(x,z,x,Mathf.Min(z-.23f,-10.16f));
            }
            StoneRim(.708f,rim);
            Shelf(-2.85f,-10.45f,2.84f,-.19f,-.128f,1.34f);
            Shelf(3.86f,-10.84f,3.18f,.07f,-.112f,1.22f);
        }
        internal void WestFoot()
        {
            // Terrace 40, as seen through the gap between the original boulders.
            // Base of each stone sticks into the dry substrate.
            Rock(new Vector3(-18.82f,-.13f,-59.18f),1.44f,2.07f,.94f);
            Rock(new Vector3(-18.32f,-.14f,-57.75f),1.12f,2.29f,.89f);
            Rock(new Vector3(-18.52f,-.13f,-56.34f),1.57f,2.06f,.81f);
            Rock(new Vector3(-18.66f,-.13f,-55.02f),1.49f,2.46f,.87f);
            Rock(new Vector3(-19.16f,-.12f,-53.64f),1.35f,2.10f,.86f);
            Rock(new Vector3(-19.38f,-.12f,-52.36f),1.04f,1.70f,.84f);
            Shelf(-17.75f,-58.32f,2.76f,1.23f,-.118f,1.49f);
            Shelf(-17.48f,-55.04f,3.10f,1.88f,-.106f,1.57f);
            Shelf(-18.59f,-53.41f,2.10f,1.96f,-.114f,1.27f);
        }
        internal void Remnants(float x,float z,int count)
        {
            // Bent petioles, corrugated hanging leaves and tilted seed cups.
            for(int i=0;i<count;i++)
            {
                float a=i*2.4f+R(-.3f,.3f);
                var p=new Vector3(x,-.128f,z)+Dir(a)*(Mathf.Sqrt(i)*.28f);
                var dx=Dir(a);var dz=Dir(a+1.570796f);
                var elbow=p+dx*R(.025f,.065f)+up*R(.23f,.46f);
                var end=elbow+dx*R(-.18f,.19f)+up*R(.07f,.40f);
                var tone=Tint(0x95784b,R(.75f,1.16f));
                foreach(var k in new[]{dx*.008f,dz*.008f})
                {
                    Quad(p-k,p+k,elbow+k,elbow-k,tone);
                    Quad(elbow-k,elbow+k,end+k,end-k,tone);
                }
                if(i%3==0)
                {
                    var c=end+up*.065f+dx*.043f;
                    for(int j=0;j<7;j++)
                    {
                        Vector3 Rim(int k)
                        {
                            float t=k*TAU/7;
                            return c+((dx-up*.55f)*Mathf.Cos(t)+dz*Mathf.Sin(t))*.052f;
                        }
                        Quad(end+(Rim(j)-c)*.28f,Rim(j),Rim(j+1),end+(Rim(j+1)-c)*.28f,tone*.7f);
                        Quad(Rim(j),c,Rim(j+1),default,tone*.47f,true);
                    }
                }
                else
                {
                    var leaf=Tint(i%2==0?0x937341:0x755535,R(.77f,1.18f));
                    for(int k=0;k<11;k++)
                    {
                        if(k==5 && i%2==1)continue;
                        Vector3 Edge(int j,float t)
                        {
                            float angle=j*TAU/11;
                            float fold=Mathf.Sin(angle*4f)*.045f;
                            return end+((dx*.15f-up*.08f)*Mathf.Cos(angle)+dz*(.096f*Mathf.Sin(angle)))*t
                                  +up*((fold-.067f)*t*t);
                        }
                        Quad(Edge(k,.025f),Edge(k,1),Edge(k+1,1),Edge(k+1,.025f),leaf*R(.85f,1.14f));
                    }
                }
            }
        }
        internal Mesh Finish(string label)
        {
            var m=new Mesh{name="G05 "+label,hideFlags=HideFlags.DontSave};
            m.SetVertices(v);m.SetColors(colors);m.SetUVs(0,uv);m.SetTriangles(tri,0);
            m.RecalculateNormals();
            m.UploadMeshData(true);
            return m;
        }
    }
}

