#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using UnityEngine;
using UnityEngine.UI;

namespace Garden.Mobile
{
    internal enum Mark
    {
        Empty, Base, Thumb, Sail, Album, Bag, Season, Lens, Guide, Pause, Crouch, Jump,
        Act, Talk, Shutter, Back, Raise, Lower, TurnLeft, TurnRight, Up, Down, Leaf,
        Prev, Next, Pan, Pinch, Clean, Save
    }

    // Draw the UI in vector strokes, independent of platform glyph coverage.
    // Names of the instantiated objects remain available for assistive adapters.
    [AddComponentMenu("")]
    public sealed class GardenTouchMark : MaskableGraphic
    {
        Mark sign;
        bool down,accent,dim,foreground;
        VertexHelper mesh;
        GardenTouchMark nib;
        Texture2D sheet;
        float k,edge;
        Color ink;
        public string AccessibleName { get; private set; }
        public override Texture mainTexture => sheet ? sheet : base.mainTexture;

        // Match the brush silhouette on the artist's original start button.
        // Distances sample its 50% alpha edge about (1418.5,566), 7.5 degrees apart.
        static readonly float[] Rim =
        {
            36.1f,39.0f,40.0f,41.8f,41.7f,42.6f,44.1f,42.8f,43.2f,40.5f,38.7f,37.7f,
            37.4f,37.7f,34.5f,32.5f,31.2f,30.4f,29.7f,28.7f,30.1f,30.7f,30.3f,33.5f,
            34.5f,36.9f,39.7f,41.5f,38.0f,35.3f,38.1f,35.0f,36.5f,36.0f,36.1f,37.7f,
            37.4f,35.2f,36.2f,35.1f,34.6f,34.6f,35.3f,33.6f,34.7f,36.3f,36.7f,36.4f
        };
        static Texture2D original;
        static Texture2D StartArt()
        {
            if(original)return original;
            var prefab=Resources.Load<GameObject>("ui/StartPanel");
            var panel=prefab?prefab.GetComponent<StartPanel>():null;
            var image=panel && panel.start?panel.start.image:null;
            var source=image?image.sprite:null;
            // Unpacked source only. A repacked or replaced title uses the traced silhouette.
            if(source && source.name=="图层 3_1" && !source.packed && source.texture &&
                source.texture.name=="图层 3" && source.texture.width*9==source.texture.height*16)
                original=source.texture;
            return original;
        }
        internal void Paint(Mark mark,string nameForReader,bool held,bool highlight,bool disabled)
        {
            AccessibleName=nameForReader;
            if(sign==mark && held==down && accent==highlight && disabled==dim)return;
            sign=mark;down=held;accent=highlight;dim=disabled;
            if(!foreground)
            {
                if(!nib)
                {
                    sheet=StartArt();
                    SetMaterialDirty();
                    var rect=GardenPaper.Rect(transform,"笔画",0,0,0,0);
                    GardenPaper.Fill(rect);
                    nib=rect.gameObject.AddComponent<GardenTouchMark>();
                    nib.raycastTarget=false;
                    nib.foreground=true;
                }
                nib.Paint(mark,nameForReader,held,highlight,disabled);
            }
            SetVerticesDirty();
        }
        void Vertex(Vector2 p,Color32 c) { mesh.AddVert(p*k,c,Vector2.zero); }
        void Quad(int n)
        {
            mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
        }
        // Draw from GPU UVs. No ReadPixels, texture copy, custom shader or importer change.
        void Print(float a,float b,float x,float y,float xx,float yy,float opacity,bool swipe)
        {
            float half=swipe?26f:42.5f;
            float l=swipe?a*.075f:0, r=swipe?b*.075f:0;
            Color32 wash=new Color(1,1,1,opacity);
            int n=mesh.currentVertCount;
            mesh.AddVert(new Vector2(a,l-half)*k,wash,new Vector2(x/1920,1-yy/1080));
            mesh.AddVert(new Vector2(a,l+half)*k,wash,new Vector2(x/1920,1-y/1080));
            mesh.AddVert(new Vector2(b,r+half)*k,wash,new Vector2(xx/1920,1-y/1080));
            mesh.AddVert(new Vector2(b,r-half)*k,wash,new Vector2(xx/1920,1-yy/1080));
            Quad(n);
        }
        void Brush()
        {
            bool baseRing=sign==Mark.Base;
            float opacity=baseRing?(down?.27f:.16f):dim?.35f:down?.94f:.74f;
            if(sheet)
            {
                Print(-43.75f,43.75f,1401,549,1436,583,opacity,false);
                if(!baseRing && (accent || down))
                {
                    // Only the clean ends of the green brush stroke, never the words.
                    Print(-48,-21,1444,558,1463,592,1,true);
                    Print(-21,21,1463,558,1465,592,1,true);
                    Print(21,48,1603,558,1622,592,1,true);
                }
            }
            else
            {
                ink=new Color(.016f,.028f,.026f,opacity);
                Outline(0,48);
                if(!baseRing && (accent || down))
                {
                    ink=new Color(.376f,.78f,.545f);
                    Path(-25,-2,25,2,32);
                }
            }
        }
        void Outline(float pad,float width)
        {
            int n=mesh.currentVertCount;
            for(int i=0;i<=Rim.Length;i++)
            {
                int j=i%Rim.Length;
                float a=j*2*Mathf.PI/Rim.Length;
                Vector2 p=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                float radius=Rim[j]+pad;
                Vertex(p*radius,ink);Vertex(p*Mathf.Max(0,radius-width),ink);
                if(i>0)
                {
                    mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n+2,n+1,n+3);
                    n+=2;
                }
            }
        }
        void Path(float x,float y,float xx,float yy,float width=3.8f)
        {
            Vector2 a=new Vector2(x,y), b=new Vector2(xx,yy), t=(b-a).normalized;
            Vector2 g=new Vector2(-t.y,t.x);
            float start=width*.56f+edge, end=width*.39f+edge;
            int n=mesh.currentVertCount;
            Vertex(a+(g-t)*start,ink);Vertex(b+(g+t)*end,ink);
            Vertex(b+(t-g)*end,ink);Vertex(a-(g+t)*start,ink);
            Quad(n);
        }
        void Arc(float radius,float width,float cx=0,float cy=0,float start=0,float end=360)
        {
            int segments=Mathf.Max(10,Mathf.CeilToInt(Mathf.Abs(end-start)*.17f));
            int n=mesh.currentVertCount;
            for(int i=0;i<=segments;i++)
            {
                float a=Mathf.Deg2Rad*Mathf.Lerp(start,end,i/(float)segments);
                Vector2 p=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                Vector2 o=new Vector2(cx,cy);
                Vertex(o+p*(radius+edge),ink);Vertex(o+p*Mathf.Max(0,radius-width-edge),ink);
                if(i==0)continue;
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n+2,n+1,n+3);
                n+=2;
            }
        }
        void Box(float x,float y,float r,float h)
        {
            Path(x-r,y-h,x+r,y-h);Path(x+r,y-h,x+r,y+h);
            Path(x+r,y+h,x-r,y+h);Path(x-r,y+h,x-r,y-h);
        }
        void Pointer(float d,float y=0)
        {
            Path(-10*d,y+15,7*d,y);Path(7*d,y,-10*d,y-15);
        }
        void Vertical(float d)
        {
            Path(0,-18*d,0,17*d);
            Path(-13,4*d,0,17*d);Path(0,17*d,13,4*d);
        }
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            mesh=helper;mesh.Clear();edge=0;
            if(sign==Mark.Empty)return;
            k=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)/100;
            if(!foreground){Brush();return;}
            var paper=GardenPaper.Paper;
            paper.a=dim?.45f:.96f;
            if(sign==Mark.Base)
            {
                paper.a=down?.64f:.46f;
                ink=paper;Outline(.5f,.75f);
                for(int i=0;i<4;i++)
                {
                    float a=i*Mathf.PI*.5f;
                    Vector2 p=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    float r=Rim[i*12]-4;
                    Arc(1.25f,1.25f,r*p.x,r*p.y);
                }
                return;
            }
            ink=paper;
            Outline(1.25f,dim?1.6f:2.25f);
            if(sign==Mark.Thumb)
            {
                if(!down){paper.a=.82f;ink=paper;Outline(-2,46);}
                ink=GardenPaper.Seal;
                Path(0,0,.5f,.1f,13);
                return;
            }
            if(down || accent)
            {
                // Pale keyline under dark brush strokes, as on the hand-lettered menu.
                ink=GardenPaper.Paper;edge=1.38f;Symbol();
                ink=new Color(.035f,.057f,.049f);edge=0;Symbol();
                if(sign==Mark.Shutter || down)
                {
                    ink=GardenPaper.Seal;
                    if(sign==Mark.Shutter)Arc(16,16);
                    else Path(22,-28,23,-28,9);
                }
            }
            else Symbol();
        }
        void Symbol()
        {
            switch(sign)
            {
                case Mark.Lens:
                    Box(0,-3,21,14);Arc(10,3.8f,0,-3);
                    Path(-11,11,-6,17);Path(-6,17,5,17);Path(5,17,10,11);
                    break;
                case Mark.Shutter:
                    Arc(25,2.6f);Arc(19,19);break;
                case Mark.Bag:
                    Arc(15,3.8f,0,2,0,180);Path(-13,2,-17,-16);Path(13,2,17,-16);
                    Path(-17,-16,17,-16);Path(-13,0,13,0);Path(0,2,0,-6);
                    break;
                case Mark.Album:
                    Box(-4,0,16,18);Path(18,-17,18,16);Path(-10,-18,-10,18);
                    Path(-3,8,5,8,2.8f);Path(-3,2,2,2,2.8f);break;
                case Mark.Season:
                    // Sun emerging above reflected water.
                    Arc(12,4,0,-1,0,180);Path(-21,-4,21,-4);
                    Path(-13,-11,13,-11,3);Path(-6,-17,6,-17,2.4f);
                    Path(0,17,0,21,3);Path(-15,10,-18,13,3);Path(15,10,18,13,3);break;
                case Mark.Guide:
                    Arc(13,4.9f,0,9,-54,169);
                    Path(6,0,0,-5,4.7f);Path(0,-5,0,-9,4.3f);
                    Arc(3.4f,3.4f,0,-19);break;
                case Mark.Pause:
                    Path(-7,-14,-7,14,6);Path(7,-14,7,14,6);break;
                case Mark.Crouch:
                    Arc(5,5,9,15);Path(2,7,-10,-4,5);
                    Path(-10,-4,8,-4,4);Path(8,-4,-2,-16,4);Path(-2,-16,-16,-16,4);
                    Path(2,7,10,3,3);Path(10,3,18,3,3);break;
                case Mark.Jump:
                    Path(-18,-18,18,-18,3);Path(0,-8,0,17);Path(-14,4,0,17);Path(0,17,14,4);break;
                case Mark.Raise:case Mark.Up: Vertical(1);break;
                case Mark.Lower:case Mark.Down: Vertical(-1);break;
                case Mark.Prev: Pointer(-1);break;
                case Mark.Next: Pointer(1);break;
                case Mark.TurnLeft:case Mark.TurnRight:
                    float d=sign==Mark.TurnLeft?-1:1;
                    if(d<0)Arc(19,4,0,0,200,500);else Arc(19,4,0,0,40,340);
                    Path(d*13,20,d*15,9);Path(d*15,9,d*4,9);break;
                case Mark.Back:
                    Path(-14,14,14,-14,4);Path(14,14,-14,-14,4);break;
                case Mark.Talk:
                    Box(0,3,19,13);Path(-11,-10,-11,-18,3);
                    Path(-11,-18,-2,-10,3);for(int i=-1;i<=1;i++)Arc(2.1f,2.1f,8*i,3);break;
                case Mark.Act:
                    Path(-10,-6,-10,12,3);Arc(4,3,-7,12,0,180);Path(-4,12,-4,0,3);
                    Path(-4,4,12,1,3);Path(12,1,15,-7,3);Path(15,-7,10,-18,3);
                    Path(10,-18,-6,-18,3);Path(-6,-18,-19,-4,3);
                    Path(-19,-4,-16,0,3);Path(-16,0,-10,-6,3);
                    Path(-7,21,-7,25,2);Path(3,17,6,20,2);Path(-17,17,-20,20,2);break;
                case Mark.Sail:
                    Path(-18,-8,18,-8);Path(-18,-8,-12,-15);Path(18,-8,12,-15);
                    Path(-12,-15,12,-15);Path(0,-8,0,21);Path(0,18,14,0);Path(0,0,14,0);break;
                case Mark.Leaf:
                    Box(-9,0,10,15);Box(11,0,10,15);Path(-1,-17,2,-17,3);break;
                case Mark.Pan:
                    Path(-21,0,21,0,3);Path(-20,0,-12,7,3);Path(-20,0,-12,-7,3);
                    Path(20,0,12,7,3);Path(20,0,12,-7,3);break;
                case Mark.Pinch:
                    Arc(5,5,10,10);Arc(5,5,-10,-10);Path(-18,8,-18,18,3);
                    Path(-18,18,-8,18,3);Path(18,-8,18,-18,3);Path(8,-18,18,-18,3);break;
                case Mark.Clean:
                    Path(-22,-4,1,19);Path(1,19,17,3);Path(17,3,-6,-20);Path(-6,-20,-22,-4);
                    Path(-13,5,3,-11);break;
                case Mark.Save:
                    Box(0,0,17,17);Box(0,-10,8,7);Path(-8,17,-8,5);Path(-8,5,6,5);Path(6,5,6,17);break;
            }
        }
    }
}
#endif
