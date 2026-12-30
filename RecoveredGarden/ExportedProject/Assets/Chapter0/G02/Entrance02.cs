using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;
namespace Court02
{
    [DefaultExecutionOrder(935)]
    public sealed class Entrance02 : MonoBehaviour
    {
        const string Level="Assets/Scenes/level0.unity";
        const string Rig="C0_G02";
        const string Prefix="G02/";
        const float Ground=-.091396f;
        static readonly int Phase=Shader.PropertyToID("_Phase"), June=Shader.PropertyToID("_June");
        readonly List<Renderer> hidden=new List<Renderer>(208);
        readonly List<MeshRenderer> batch=new List<MeshRenderer>(192);
        Material stone,jade;
        GameObject present,past;
        Transform gate;
        AlembicPhotoEventListener repair;
        bool built,meadow,summer,winter;
        GardenBotanyRig source;
        float previous=-1;
        int seek;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook(){
            Drop();
            Application.lowMemory-=Drop;Application.lowMemory+=Drop;
            Application.quitting-=Drop;Application.quitting+=Drop;
            SceneManager.sceneLoaded-=Loaded;
            SceneManager.sceneLoaded+=Loaded;
        }
        static void Loaded(Scene s,LoadSceneMode mode){Attach(s);}
        public static Entrance02 Attach(Scene s){
            if(!s.IsValid() || !s.isLoaded || s.path!=Level)return null;
            Transform area=null;
            AlembicPhotoEventListener clock=null;
            GardenBotanyRig vegetation=null;
            foreach(var root in s.GetRootGameObjects()){
                string label=root.name.Trim();
                if(label==Rig)return root.GetComponent<Entrance02>();
                if(label=="新场景")area=Child(root.transform,"A区：迎翠门庭（障景）");
                else if(label=="xiufu")clock=root.GetComponent<AlembicPhotoEventListener>();
                else if(label=="Garden | Seasonal planting")vegetation=root.GetComponent<GardenBotanyRig>();
            }
            // Only the immutable mesh bank may survive a scene change. Old wall renderers
            // must leave with their scene even when the next level has the same path.
            var go=new GameObject(Rig);
            SceneManager.MoveGameObjectToScene(go,s);
            var owner=go.AddComponent<Entrance02>();
            owner.gate=area;owner.repair=clock;owner.source=vegetation;
            return owner;
        }
        static Transform Child(Transform root,string label){
            if(root)foreach(Transform t in root)if(t.name.Trim()==label)return t;
            return null;
        }
        // One bank per play session, never a reference to the scene, a Renderer, a material or gameplay.
        // New additive loads may replace the bank while the old scene is still drawing.
        sealed class Geometry {
            internal float floor;
            internal bool compact;
            internal int users;
            internal Mesh screen,court,autumn,june,dry,green,rock;
            internal Texture2D grain;
            internal bool Fits(float y,bool low){
                return low==compact && Mathf.Abs(y-floor)<.0001f && grain && screen && court &&
                       autumn && june && dry && green && rock;
            }
            internal void Clear(){
                Release(screen);Release(court);Release(autumn);Release(june);
                Release(dry);Release(green);Release(rock);Release(grain);
            }
        }
        static Geometry bank;
        Geometry geometry;
        static T Runtime<T>(T value) where T:Object{
            if(value)value.hideFlags=HideFlags.DontSave;
            return value;
        }
        static void Release(Object value){
            // The only callers pass meshes, textures and materials constructed here.
            if(!value)return;
#if UNITY_EDITOR
            if(!Application.isPlaying){Object.DestroyImmediate(value);return;}
#endif
            Object.Destroy(value);
        }
        static void Drop(){
            var old=bank;
            bank=null;
            if(old!=null && old.users==0)old.Clear();
        }
        void Acquire(float y,bool low){
            var cached=bank;
            bool warm=cached!=null && cached.Fits(y,low);
            if(!warm){
                var next=new Geometry{floor=y,compact=low};
                try{Build(next);}
                catch{next.Clear();throw;}
                Drop();
                bank=next;
            }
            geometry=bank;
            geometry.users++;
            warmLoad=warm;
        }
        bool warmLoad;
        static void Build(Geometry data){
            float ground=data.floor;
            data.grain=Runtime(Grain());
            var wall=new Masonry(74240);
            wall.Screen(ground);
            data.screen=Runtime(wall.End("G02 | 照壁"));
            wall.NextStream();wall.Court(ground);
            data.court=Runtime(wall.End("G02 | 门庭"));
            var greens=new GardenFronds(data.compact,false);
            data.autumn=Runtime(Maple02.Make(false));
            data.autumn.UploadMeshData(true);
            data.dry=Runtime(Grow(false,ground,greens));
            data.june=Runtime(Maple02.Make(true));
            data.june.UploadMeshData(true);
            data.green=Runtime(Grow(true,ground,greens));
            data.rock=Runtime(Rock());
        }

        GameObject Node(string label,Transform parent){
            var go=new GameObject(label);
            go.transform.SetParent(parent,false);
            return go;
        }
        Transform Piece(string label,Mesh m,Material mat,Transform parent){
            var go=Node(label,parent);
            go.AddComponent<MeshFilter>().sharedMesh=m;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.shadowCastingMode=ShadowCastingMode.TwoSided;
            return go.transform;
        }
        void Hide(Renderer r){
            if(!r||r.forceRenderingOff)return;
            hidden.Add(r); r.forceRenderingOff=true;
        }
        void Mask(Transform t){
            if(!t)return;
            t.GetComponentsInChildren<MeshRenderer>(true,batch);
            foreach(var r in batch)Hide(r);
            batch.Clear();
        }
        void OnEnable(){
            if(!built)return;
            foreach(var r in hidden)if(r)r.forceRenderingOff=true;
            foreach(Transform t in transform)t.gameObject.SetActive(true);
            previous=-1;Refresh();
        }
        void Start(){
            if(gameObject.scene.path!=Level)return;
            try{Construct();}
            catch(Exception e){enabled=false;Debug.LogException(e,this);}
        }
        void Construct(){
            // A component attached manually or before another sceneLoaded callback may need a late lookup.
            if(!gate || !repair || !source){
                foreach(var root in gameObject.scene.GetRootGameObjects()){
                    string label=root.name.Trim();
                    if(!gate && label=="新场景")gate=Child(root.transform,"A区：迎翠门庭（障景）");
                    else if(!repair && label=="xiufu")repair=root.GetComponent<AlembicPhotoEventListener>();
                    else if(!source && label=="Garden | Seasonal planting")source=root.GetComponent<GardenBotanyRig>();
                    if(gate && repair && source)break;
                }
            }
            var restored=Child(gate,"完好2"); var before=Child(gate,"2");
            var shader=Resources.Load<Shader>(Prefix+"CarvedStone");
            var leaf=Resources.Load<Shader>("GardenBotany/JadeLeaves");
            if(!restored||!before||!shader||!shader.isSupported||!leaf||!leaf.isSupported){
                Debug.LogWarning("C0_G02 missing gate or shader. Keeping source renderers.");return;
            }
            float ground=Ground;
            if(Physics.Raycast(new V(2.43f,.34f,9.15f),V.down,out var hit,.7f,9,QueryTriggerInteraction.Ignore)
               && hit.normal.y>.985f && Mathf.Abs(hit.point.y)<.17f && !(hit.collider is CharacterController))ground=hit.point.y;
            bool compact=Application.isMobilePlatform || SystemInfo.graphicsMemorySize<2200 || QualitySettings.GetQualityLevel()==0;
#if UNITY_EDITOR
            // The capture rig applies its graphics tier after the first Start.
            if(Application.isBatchMode && Environment.GetEnvironmentVariable("C0_LITE")=="1")compact=true;
#endif
            Acquire(ground,compact);
            stone=new Material(shader){name="G02 | 澄泥与青灰"};
            // Bind this scene's current pose before publishing its first renderer.
            stone.SetFloat(Phase,repair?repair.RepairProgress:1f);
            stone.SetTexture("_Grain",geometry.grain);
            jade=new Material(leaf){name="G02 | 槭与苔草"};
            Piece("梅窗照壁 · 断口与归瓦",geometry.screen,stone,transform);
            Piece("门庭 · 分径与柱础",geometry.court,stone,transform);
            present=Season(false,ground);past=Season(true,ground);
            if(geometry.rock){
                var t=Piece("墙隅 · 太湖石",geometry.rock,stone,transform);
                t.localPosition=new V(-.447f,ground-.019f,8.577f);
                t.localRotation=Quaternion.Euler(0,-54,0);
            }
            // Never deactivate original transforms. Their collider, photo ID, saved state and
            // Alembic player remain the single source of truth. Mask only the wall's visuals.
            Mask(Child(before,"场景根"));Mask(Child(restored,"场景根"));
            if(repair)Mask(repair.transform);
            built=true;Refresh();
#if UNITY_EDITOR
            if(Application.isBatchMode)Debug.Log("G02 attach scene="+gameObject.scene.handle+" root="+GetInstanceID()+
                " stone="+stone.GetInstanceID()+" phase="+stone.GetFloat(Phase)+" live="+geometry.users);
#endif
            Debug.Log("C0_G02 active | bed "+ground.ToString("F4")+" | screens "+hidden.Count+" | geometry "+(warmLoad?"warm":"cold")+" | fronds "+(compact?"compact":"full")+" | source clock "+(repair?repair.requiredTargetID:"restored"));
        }
        GameObject Season(bool green,float h){
            var group=Node(green?"兴盛 · 竹青":"衰败 · 霜叶",transform);
            var crown=green?geometry.june:geometry.autumn;
            var tree=Piece("鸡爪槭",crown,jade,group.transform);
            tree.localPosition=new V(4.085f,h-.012f,8.115f);
            tree.localRotation=Quaternion.Euler(0,210,0);
            tree.localScale=new V(1.05f,1.07f,.8f);
            Piece("墙脚 · 疏竹蕨草",green?geometry.green:geometry.dry,jade,group.transform);
            return group;
        }
        static Mesh Grow(bool green,float h,GardenFronds workspace){
            var g=workspace.Begin(10604,"A02");
            V Base(float x,float z)=>new V(x,h-.012f,z);
            g.Bamboo(Base(-.57f,8.237f),green?1.15f:.99f);
            g.Bamboo(Base(2.465f,5.895f),green?1.025f:.942f);
            g.Fern(Base(2.32f,5.946f),1.05f);
            g.Rush(Base(2.714f,6.123f),1.14f,false);
            g.Rush(Base(1.673f,5.364f),1.23f,true);
            g.Bamboo(Base(5.21f,7.36f),green?1.37f:1.18f);
            g.Fern(Base(.971f,8.143f),.87f);
            g.Fern(Base(3.922f,8.174f),1.14f);
            g.Fern(Base(4.952f,8.615f),.99f);
            g.Fern(Base(-.467f,8.170f),.59f);
            g.Rush(Base(3.716f,8.231f),.59f,true);
            g.Rush(Base(1.226f,8.192f),.91f,true);
            g.Fern(Base(1.426f,8.186f),.77f);
            g.Fern(Base(3.496f,8.17f),.836f);
            g.Fern(Base(4.724f,8.879f),1.07f);
            g.Fern(Base(-.369f,8.983f),.686f);
            g.Rush(Base(.875f,5.063f),1.11f,false);
            g.Rush(Base(.768f,5.29f),.81f,false);
            g.Rush(Base(-.488f,9.026f),.652f,false);
            g.Rush(Base(4.938f,8.857f),1.36f,false);
            if(green){
                g.Plantain(Base(3.794f,8.192f),.91f,true);
                g.Plantain(Base(1.13f,8.19f),.68f,true);
                g.Fern(Base(.905f,7.657f),.95f);
                g.Bamboo(Base(4.91f,7.095f),.94f);
            }
            int tintCount=g.Vertices;
            UnderEaves(g,h,green);
            var m=g.Finish("G02 | 墙畔");
            if(!green){
                var colors=m.colors32;
                for(int k=0;k<tintCount;k++){
                    Color c=colors[k];
                    colors[k]=new Color(.082f+c.g*.645f,.08f+c.g*.733f,.046f+c.g*.35f,c.a);
                }
                m.colors32=colors;
            }
            m.UploadMeshData(true);
            return m;
        }
        // Use the shared JadeLeaves mesh and palette. Small tufts collect on the shaded side of the edging.
        static void UnderEaves(GardenFronds g,float h,bool green){
            V At(float x,float z)=>new V(x,h-.006f,z);
            var rng=new System.Random(12027);
            float Rand()=> (float)rng.NextDouble();
            void Drift(float x,float z,float rx,float rz,float slope,int count,float height){
                float c=Mathf.Cos(slope),s=Mathf.Sin(slope);
                for(int i=0;i<count;i++){
                    float a=Rand()*6.283185f,r=Mathf.Sqrt(Rand());
                    float u=Mathf.Cos(a)*rx*r,v=Mathf.Sin(a)*rz*r;
                    V p=At(x+u*c-v*s,z+u*s+v*c);
                    float scale=(1.09f-.47f*r)*(.81f+Rand()*.45f);
                    if(green||i%3==0)g.Meadow(p,height*scale,Rand(),!green,.65f,true);
                    if(!green && i%2==0)g.Litter(p+V.up*.008f,Rand()*6.283185f,.065f+.058f*Rand(),Rand());
                }
            }
            Drift(1.057f,.004f,.588f,.206f,-.77f,32,.151f);
            Drift(.335f,.182f,.321f,.133f,.08f,14,.096f);
            Drift(-.246f,-.568f,.248f,.087f,1.43f,7,.088f);
            Drift(1.46f,2.547f,.49f,.227f,.35f,25,.155f);
            Drift(-1.078f,2.811f,.424f,.192f,-.88f,20,.109f);
            Drift(.932f,3.839f,.411f,.107f,1.23f,11,.096f);
            Drift(1.642f,5.596f,.533f,.144f,.627f,16,.124f);
            Drift(3.159f,6.299f,.289f,.079f,.605f,7,.102f);
            Drift(4.032f,8.287f,.423f,.172f,-.34f,17,.118f);
            Drift(1.504f,8.24f,.446f,.086f,.064f,14,.092f);
            Drift(3.168f,8.211f,.325f,.093f,-.066f,8,.068f);
            Drift(1.172f,7.587f,.275f,.109f,.255f,9,.077f);
            g.Fern(At(1.194f,-.226f),green?1.29f:.76f);
            g.Rush(At(1.507f,2.486f),green?1.18f:.69f,green);
            g.Rush(At(-1.212f,2.927f),green?.74f:.48f,false);
            g.Fern(At(3.975f,7.806f),green?.87f:.65f);
            if(green){
                g.Plantain(At(.922f,.072f),1.07f,true);
                g.Plantain(At(.802f,.189f),.73f,false);
                g.Rush(At(1.105f,-.657f),1.035f,false);
                g.Fern(At(.116f,.076f),.681f);
                g.Plantain(At(1.195f,2.415f),.77f,true);
                g.Fern(At(-1.101f,2.669f),.962f);
                g.Plantain(At(1.887f,5.816f),.821f,false);
            }
            // Keep the path and the trigger-side work area clear. Collect low leaves in rain pockets.
            Drift(.493f,9.815f,.218f,.104f,-.21f,9,.096f);
            Drift(4.341f,9.75f,.231f,.098f,.27f,8,.107f);
            Drift(-.587f,4.523f,.324f,.064f,1.48f,14,.128f);
            Drift(-.637f,3.762f,.292f,.081f,1.66f,8,.098f);
            Drift(1.613f,2.414f,.446f,.128f,-1.087f,16,.136f);
            Drift(.658f,.355f,.382f,.14f,-.228f,12,.064f);
            Drift(.94f,1.687f,.38f,.107f,-1.18f,9,.089f);
            Drift(5.352f,7.812f,.281f,.083f,1.363f,10,.132f);
            g.Fern(At(-.562f,4.623f),green?.839f:.594f);
            g.Rush(At(.523f,9.838f),green?.871f:.634f,false);
            g.Fern(At(4.393f,9.75f),green?.916f:.688f);
            if(green){
                g.Plantain(At(-.611f,3.682f),.746f,false);
                g.Rush(At(1.758f,2.322f),.705f,false);
                g.Fern(At(.997f,1.188f),.877f);
                g.Rush(At(1.243f,.213f),.621f,false);
                g.Rush(At(5.342f,7.958f),.741f,false);
            }
        }
        static Mesh Rock(){
            var data=Resources.Load<TextAsset>(Prefix+"Taihu");
            if(!data)return null;
            using(var rd=new BinaryReader(new MemoryStream(data.bytes))){
                int n=rd.ReadInt32(),q=rd.ReadInt32();
                if(n<=0||n>65535||q<=0||q>90000||rd.BaseStream.Length!=8+n*32+q*4)return null;
                var v=new V[n];var norm=new V[n];var rgb=new Color32[n];
                var tag=new Vector4[n];var index=new int[q];
                for(int i=0;i<n;i++){
                    v[i]=new V(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                    norm[i]=new V(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                    rd.ReadSingle();rd.ReadSingle();
                    rgb[i]=Color.Lerp(new Color32(69,78,67,255),new Color32(135,140,134,255),Mathf.Clamp01(v[i].y*1.14f+norm[i].y*.15f+.28f));
                    tag[i]=new Vector4(5,1,1,0);
                }
                for(int i=0;i<q;i++)index[i]=rd.ReadInt32();
                var m=new Mesh{name="G02 | 湖石",vertices=v,normals=norm,colors32=rgb,triangles=index};
                m.SetUVs(0,tag); Array.Clear(tag,0,n);m.SetUVs(1,tag);m.SetUVs(2,tag);
                m.UploadMeshData(true);
                return m;
            }
        }
        static Texture2D Grain(){
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="G02 | 石纹",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat};
            var rnd=new System.Random(1741);
            var seed=new float[size*size];
            for(int i=0;i<seed.Length;i++)seed[i]=(float)rnd.NextDouble();
            // Four periodic octaves share the same 32 smooth interpolation weights.
            var weights=new float[32];
            for(int i=0;i<32;i++)weights[i]=Mathf.SmoothStep(0,1,i/32f);
            float N(int x,int y,int shift){
                int a=x>>shift,b=y>>shift,mask=(size>>shift)-1;
                int u=(a+1)&mask,v=(b+1)&mask;
                float dx=weights[(x<<(5-shift))&31],dy=weights[(y<<(5-shift))&31];
                float first=Mathf.LerpUnclamped(seed[a+b*size],seed[u+b*size],dx);
                float second=Mathf.LerpUnclamped(seed[a+v*size],seed[u+v*size],dx);
                return Mathf.LerpUnclamped(first,second,dy);
            }
            var pixels=new Color32[seed.Length];
            for(int j=0;j<size;j++)for(int i=0;i<size;i++){
                int k=i+j*size;
                float micro=seed[k],dust=N(i,j,2),pore=N(j,i,4);
                pixels[k]=new Color(micro,.62f*dust+.23f*micro+.15f*pore,.70f*pore+.30f*N(i,j,3),N(i,j,5)*.72f+dust*.28f);
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }
        public void Refresh(){
            if(!built||!enabled)return;
            var time=TimeManager.Instance;
            bool green=time && time.CurrentState==TimeManager.TimeState.Prosperity;
            if(green!=summer||previous<0){
                summer=green;
                present.SetActive(!green);past.SetActive(green);
                stone.SetFloat(June,green?1:0);
            }
            if((green?!meadow:!winter) && seek<24){
                // The botany root is DontSave, which excludes it from FindObjectOfType.
                if(!source)foreach(var root in gameObject.scene.GetRootGameObjects())
                    if(root.TryGetComponent<GardenBotanyRig>(out var owner)){source=owner;break;}
                seek++;
                if(source){
                    if(green){
                        var a=source.transform.Find("Understorey/A | low meadow");
                        var b=source.transform.Find("Understorey/A | screen corners");
                        if(a)Hide(a.GetComponent<Renderer>());
                        if(b)Hide(b.GetComponent<Renderer>());
                        meadow=a&&b;
                    }else{
                        var c=source.transform.Find("Winter stubble/A | stubble");
                        if(c)Hide(c.GetComponent<Renderer>());
                        winter=true;
                    }
                }
            }
            float phase=1f;
            if(!green && repair){
                phase=repair.RepairProgress;
            }
            if(phase!=previous){stone.SetFloat(Phase,phase);previous=phase;}
        }
        void LateUpdate(){Refresh();}
        void OnDisable(){
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            foreach(Transform t in transform)t.gameObject.SetActive(false);
        }
        void OnDestroy(){
#if UNITY_EDITOR
            if(Application.isBatchMode && stone)Debug.Log("G02 release scene="+gameObject.scene.handle+" root="+GetInstanceID()+
                " stone="+stone.GetInstanceID()+" phase="+stone.GetFloat(Phase));
#endif
            Release(stone);Release(jade);
#if UNITY_EDITOR
            if(!Application.isPlaying)Drop();
#endif
            if(geometry!=null && --geometry.users==0 && geometry!=bank)geometry.Clear();
            geometry=null;
        }
    }
}
