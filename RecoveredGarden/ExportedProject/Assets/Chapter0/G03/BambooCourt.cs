using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Form=Chapter0.G03.GroveMesh.Form;

namespace Chapter0.G03
{
    [DefaultExecutionOrder(905), DisallowMultipleComponent]
    public sealed class BambooCourt : MonoBehaviour
    {
        [Serializable] public struct Bed
        {
            public string label;
            public Vector2 centre, radius;
            public float yaw, vigour;
            public int culms;
            public Bed(string name,float x,float z,float a,float b,float angle,int n,float h)
            { label=name;centre=new Vector2(x,z);radius=new Vector2(a,b);yaw=angle;culms=n;vigour=h; }
        }
        [Header("F 日晷院 • 根节点保持世界原点")]
        public Material sharedFoliage;
        [Tooltip("门前花纹盘与日晷，保留原网格和互动灯")]
        public Shader bronzeFace;
        public int seed=32209;
        public bool compact;
        public bool replaceOldPlants=true;
        [Tooltip("沿门内侧到日晷近侧的踏步中心，XZ 米")]
        public Vector2[] path={
            new Vector2(-5.42f,-94.44f),new Vector2(-5.31f,-95.07f),
            new Vector2(-5.01f,-95.67f),new Vector2(-4.56f,-96.16f),
            new Vector2(-4f,-96.53f),new Vector2(-3.45f,-96.92f),
            new Vector2(-3.05f,-97.43f)
        };
        public Bed[] beds={
            new Bed("西 • 迎门",-.18f,-95.28f,1.54f,.59f,18,7,.77f),
            new Bed("西 • 低梢",-7.34f,-98.94f,1.79f,.73f,63,6,.74f),
            new Bed("西 • 古木下",-8.36f,-96.82f,2.75f,1.08f,13,13,1.03f),
            new Bed("西 • 石后",-6.58f,-101.69f,1.92f,1.17f,37,11,.89f),
            new Bed("西 • 借影",-9.68f,-104.28f,2.45f,.83f,-13,11,1.06f),
            new Bed("西 • 远林",-14.85f,-102.98f,3.41f,1.31f,19,13,.97f),
            new Bed("东 • 门下",2.21f,-95.45f,1.03f,.58f,4,6,.81f),
            new Bed("东 • 中庭",2.13f,-98.17f,1.77f,.81f,-42,9,.92f),
            new Bed("东 • 夹石",4.93f,-100.84f,2.04f,.96f,51,11,1.08f),
            new Bed("东 • 高枝",5.67f,-96.74f,2.10f,.85f,9,10,1.12f),
            new Bed("晷后 • 入画",.48f,-103.21f,1.69f,.8f,22,7,.93f),
            new Bed("晷后 • 风隙",-4.81f,-104.27f,1.55f,.7f,-21,7,.96f),
            new Bed("晷后 • 斜照",-1.66f,-105.28f,1.56f,.42f,6,4,.68f),
            new Bed("东 • 背林",3.67f,-104.29f,2.09f,.79f,-17,11,1.09f)
        };

        const string ScenePath="Assets/Scenes/level0.unity";
        static readonly int VisitorId=Shader.PropertyToID("_Visitor03");
        static readonly Vector2 Dial=new Vector2(-2.5f,-99.86f);
        readonly List<Renderer> masked=new List<Renderer>(36);
        readonly List<Vector2> tall=new List<Vector2>(192);
        readonly List<Vector2> boulders=new List<Vector2>(48);
        readonly RaycastHit[] hits=new RaycastHit[28];
        readonly Plane[] planes=new Plane[6];
        readonly Dictionary<int,Family> families=new Dictionary<int,Family>();
        readonly List<Family> available=new List<Family>(32);
        readonly Bounds zone=new Bounds(new V(-4.8f,4.6f,-99.3f),new V(32,13,24));
        Material material;
        System.Random random;
        bool low, ready, summer, batched, foundF;
        float searchTime;
        GroveMesh builder;
        int pass, cursor, building=-1;
        bool firstSummer, planted;
        IEnumerator<int> pending;
        readonly Dictionary<Collider,bool> surfaces=new Dictionary<Collider,bool>(24);
        GardenBotanyRig understorey;
        MeshRenderer gateStem,gateLeaf;
        public int Count {get;private set;}
        public int Rejected {get;private set;}
        public int Submitted {get;private set;}
        public int Faces {get;private set;}
        public int Batches {get;private set;}
        public int LegacyHidden => masked.Count;
        public int TallCount => tall.Count;
        public int Stones {get;private set;}
        public float MinSoil {get;private set;}=10000;
        public float MaxSoil {get;private set;}=-10000;

        // Union of all six mesh slots, transformed once for each rooted pose.
        // This deliberately includes both seasons and the broadest leaf level.
        struct Hull
        {
            public V centre,extent;
            public Hull(Matrix4x4 m,V c,V e){
                centre=m.MultiplyPoint3x4(c);
                extent=new V(
                    Mathf.Abs(m.m00)*e.x+Mathf.Abs(m.m01)*e.y+Mathf.Abs(m.m02)*e.z+.115f,
                    Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z+.115f,
                    Mathf.Abs(m.m20)*e.x+Mathf.Abs(m.m21)*e.y+Mathf.Abs(m.m22)*e.z+.115f);
            }
        }
        struct Cut
        {
            public V n,w;
            public float d;
            public bool canCastIn;
            public void Set(Plane plane,V rays,bool protectAll,bool directional){
                n=plane.normal;d=plane.distance;
                w=new V(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z));
                canCastIn=protectAll||directional&&V.Dot(n,rays)>-.04f;
            }
        }
        readonly Cut[] cuts=new Cut[6];
        void ClipPlanes()
        {
            var pipe=GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var sun=RenderSettings.sun;
            bool direct=pipe&&pipe.supportsMainLightShadows&&sun;
            V rays=direct?sun.transform.forward:V.zero;
            bool protect=!pipe||pipe.supportsAdditionalLightShadows||(pipe.supportsMainLightShadows&&!sun);
            for(int i=0;i<6;i++)cuts[i].Set(planes[i],rays,protect,direct);
        }

        sealed class Family
        {
            public Form form;
            public int variant;
            public readonly List<Matrix4x4> poses=new List<Matrix4x4>();
            public readonly List<Vector3> anchors=new List<Vector3>();
            public readonly Mesh[] meshes=new Mesh[6];
            public readonly int[] tris=new int[6];
            public readonly int[] count=new int[3];
            public readonly Matrix4x4[][] visible=new Matrix4x4[3][];
            public float range,near,mid,margin,rise;
            public bool casts;
            public int lastLod,firstLod,courtCount;
            public Bounds area;
            public Hull[] hulls;
            public void BuildHulls(){
                Bounds box=default;
                bool first=true;
                for(int i=0;i<meshes.Length;i++){
                    if(!meshes[i])continue;
                    Bounds m=meshes[i].bounds;
                    if(first){box=m;first=false;}
                    else {box.Encapsulate(m.min);box.Encapsulate(m.max);}
                }
                if(first)return;
                V c=box.center,e=box.extents;
                hulls=new Hull[poses.Count];
                for(int i=0;i<hulls.Length;i++)hulls[i]=new Hull(poses[i],c,e);
            }
            public void Prepare(bool reduced){
                bool tree=form<=Form.Osmanthus;
                bool rocks=form==Form.Stone||form==Form.Rock;
                bool small=form>=Form.Fern&&form<=Form.Litter;
                float k=reduced?.67f:1;
                range=tree?(reduced?39:56):rocks?32*k:small?15*k:24*k;
                near=(tree?8.5f:small?5:7)*k;
                mid=(tree?20:12)*k;
                margin=tree?4.6f:rocks?1.4f:1.08f;
                rise=tree?2.8f:.38f;
                casts=tree||form==Form.Azalea||form==Form.Rock||(!reduced&&form==Form.Sasa);
                firstLod=reduced&&(form<=Form.Azalea||form==Form.Fern)?1:0;
                lastLod=rocks||form==Form.Litter?0:form<=Form.Azalea?2:1;
                for(int j=firstLod;j<=lastLod;j++)visible[j]=new Matrix4x4[poses.Count];
                if(anchors.Count>0){
                    area=new Bounds(anchors[0],V.zero);
                    for(int i=1;i<anchors.Count;i++)area.Encapsulate(anchors[i]);
                    area.center+=V.up*rise;
                }
            }
            public int ReadyLevel(int level,int offset){
                // Temporary coarser mesh while a closer tier is being prepared.
                while(level<lastLod&&!meshes[level+offset])level++;
                return level;
            }
        }

        // Finish one twig group at a time outside the rendering callback. Generate the
        // two silhouettes before the finer levels so a season change is a slot switch.
        void Grow()
        {
            if(pass>=6)return;
            if(builder==null){builder=new GroveMesh(low);firstSummer=summer;}
            float until=Time.realtimeSinceStartup+(low?.00058f:.00089f);
            do {
                var f=available[cursor];
                int lod=f.lastLod-pass/2;
                bool live=(pass%2==0)==firstSummer;
                if(lod>=f.firstLod&&(pass%2==0||f.form<Form.Stone)){
                    if(building<0){
                        building=lod+((live||f.form>=Form.Stone)?0:3);
                        builder.Begin(f.form,f.variant,lod,live);
                    }
                    if(!builder.FinishedBranch())continue;
                    f.meshes[building]=builder.Finish(out f.tris[building]);
                    building=-1;
                    if(lod==f.firstLod&&(pass%2==1||f.form>=Form.Stone))f.BuildHulls();
                }
                if(++cursor==available.Count){pass++;cursor=0;}
                if(pass==6){builder=null;break;}
            }while(Time.realtimeSinceStartup<until);
        }

        // The original four pools live under the prosperous tiger. The reduced
        // pipeline omits additional lights. Read their footprints, not the answers.
        Light[] poolSources;
        Mesh poolMesh;
        Material poolMaterial;
        bool triedPools;

        bool MissingSpots()
        {
            if(!(compact||Application.isMobilePlatform||QualitySettings.GetQualityLevel()==0||low))return false;
            var urp=GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            return urp&&urp.additionalLightsRenderingMode==UnityEngine.Rendering.Universal.LightRenderingMode.Disabled;
        }
        void PreparePools()
        {
            if(triedPools||poolSources==null||poolSources.Length!=10||!MissingSpots())return;
            triedPools=true;
            var shader=Resources.Load<Shader>("G03SunMarks");
            if(!shader||!shader.isSupported)return;
            var pos=new V[40];
            var uv=new Vector2[40];
            var tris=new int[60];
            for(int n=0;n<10;n++)
            {
                var l=poolSources[n];
                if(!l||l.type!=LightType.Spot||l.transform.forward.y>-.99999f)return;
                var lamp=l.transform.position;
                if(!Soil(new Vector2(lamp.x,lamp.z),out V centre,false))return;
                float height=lamp.y-centre.y;
                if(height<=0||height>=l.range)return;
                float r=Mathf.Tan(l.spotAngle*(Mathf.Deg2Rad*.5f))*height;
                if(r<.12f||r>.27f)return;
                // The surveyed lawn is flat here. A tiny lift avoids depth ties
                // with the grass, and the ordinary depth test retains occlusion.
                centre+=V.up*.002f;
                int i=n*4,j=n*6;
                uv[i]=new Vector2(-1,-1);uv[i+1]=new Vector2(-1,1);
                uv[i+2]=new Vector2(1,1);uv[i+3]=new Vector2(1,-1);
                for(int t=i;t<i+4;t++)pos[t]=centre+new V(uv[t].x*r,0,uv[t].y*r);
                tris[j]=i;tris[j+1]=i+1;tris[j+2]=i+2;
                tris[j+3]=i;tris[j+4]=i+2;tris[j+5]=i+3;
            }
            poolMesh=new Mesh{name="G03.Ground pools",hideFlags=HideFlags.DontSave,vertices=pos,uv=uv,triangles=tris};
            poolMesh.UploadMeshData(true);
            poolMaterial=new Material(shader){name="G03.Sun marks",hideFlags=HideFlags.DontSave};
        }
        void PaintPools(Camera camera,V eye,bool main)
        {
            if(!summer||poolSources==null||!TimeManager.Instance||
                TimeManager.Instance.CurrentState!=TimeManager.TimeState.Prosperity)return;
            if(camera.cameraType!=CameraType.Game||
               (eye-new V(Dial.x,1.115f,Dial.y)).sqrMagnitude>24*24)return;
            if(!poolMesh||!poolMaterial||!MissingSpots()||
               !GeometryUtility.TestPlanesAABB(planes,poolMesh.bounds))return;
            // The four groups form a single observation. Never display a partial
            // count or allow an inactive original lamp to leave a mark.
            for(int i=0;i<poolSources.Length;i++){
                var l=poolSources[i];
                if(!l||!l.isActiveAndEnabled||l.intensity<=0||(l.cullingMask&1)==0)return;
            }
            Graphics.DrawMesh(poolMesh,Matrix4x4.identity,poolMaterial,gameObject.layer,camera,0,null,
                ShadowCastingMode.Off,false,null,LightProbeUsage.Off,null);
            if(main){Batches++;Faces+=20;Submitted++;}
        }


        void OnEnable()
        {
            if(!Application.isPlaying||gameObject.scene.path!=ScenePath)return;
            if(!sharedFoliage||!sharedFoliage.shader.isSupported){Debug.LogWarning("G03 | no material, retaining original grove");return;}
            low=compact||Application.isMobilePlatform||QualitySettings.GetQualityLevel()==0||SystemInfo.graphicsMemorySize<2200;
#if UNITY_EDITOR
            // The integration capture selects its quality tier after enable.
            if(Application.isBatchMode&&Environment.GetEnvironmentVariable("C0_LITE")=="1")low=true;
#endif
            batched=SystemInfo.supportsInstancing;
            material=new Material(sharedFoliage){hideFlags=HideFlags.DontSave,enableInstancing=batched};
            RenderPipelineManager.beginCameraRendering+=Paint;
        }
        void LateUpdate()
        {
            if(!material)return;
            var clock=TimeManager.Instance;
            summer=clock&&clock.CurrentState==TimeManager.TimeState.Prosperity;
            if(!ready)
            {
                if(!planted){
                    Plant();
                    if(!planted)return;
                }
                if(Count<20||tall.Count<4){Debug.LogWarning("G03 | no planting surface");enabled=false;return;}
                // A warm-up era switch must not leave some families without a
                // fallback. Displace the legacy set only once both silhouettes exist.
                if(pass<2){Grow();return;}
                ready=true;
                if(replaceOldPlants||bronzeFace)BindCourt();
                Debug.Log("G03 | "+(low?"compact":"full")+" instances="+Count+" bamboo/tree="+tall.Count+" stones="+Stones+" ground="+MinSoil+".."+MaxSoil+" variants="+available.Count);
            }
            Grow();
            if(!triedPools&&summer)PreparePools();
            if(replaceOldPlants&&!foundF&&summer&&Time.unscaledTime>=searchTime)
            {
                searchTime=Time.unscaledTime+1;
                if(!understorey)
                    foreach(var r in gameObject.scene.GetRootGameObjects())
                        if(r.name=="Garden | Seasonal planting"&&r.TryGetComponent<GardenBotanyRig>(out understorey))break;
                var rig=understorey;
                if(rig){
                    var a=rig.transform.Find("Understorey/F | low meadow");
                    var b=rig.transform.Find("Understorey/F | stone and fern");
                    if(a)Mask(a.GetComponent<Renderer>());
                    if(b)Mask(b.GetComponent<Renderer>());
                    foundF=a&&b;
                }
            }
        }
        void Mask(Renderer r)
        {
            if(!r||r.forceRenderingOff)return;
            r.forceRenderingOff=true;masked.Add(r);
        }
        // The one clump immediately in front of the four reliefs has a static trunk
        // and a separate enlarged leaf mesh. Leave both untouched until the whole
        // substitute is rooted. Reuse existing prototypes and respect its era switch.
        void PlantGate()
        {
            foreach(var top in gameObject.scene.GetRootGameObjects()){
                if(top.name!="E区：湖心亭（框景）")continue;
                var tree=top.transform.Find("植物兴盛/凤尾竹/Assembly_5/maxtree_windtree_029_01");
                if(!tree)return;
                var a=tree.Find("LimeExp_001_0_Defintion");
                var b=tree.Find("LimeExp_001_2_Defintion");
                if(!a||!b||(a.position-new V(-1.93f,.86f,-89.48f)).sqrMagnitude>.004f||
                   (b.position-a.position).sqrMagnitude>.004f||a.GetComponent<Collider>()||b.GetComponent<Collider>()||
                   !a.TryGetComponent<MeshRenderer>(out var stem)||!b.TryGetComponent<MeshRenderer>(out var leaf)||
                   !stem.enabled||!leaf.enabled||stem.forceRenderingOff||leaf.forceRenderingOff)return;
                bool Shoot(Form species,float x,float z,float girth,float length,float yaw,int variant,float lean)
                    => Place(species,new Vector2(x,z),new V(girth,length,girth),yaw,variant,lean);
                if(!Shoot(Form.Cane,-1.86f,-89.83f,.81f,.94f,190,0,-3))return;
                gateStem=stem;gateLeaf=leaf;
                Shoot(Form.Jade,-2.27f,-89.66f,.76f,.83f,137,2,-5);
                Shoot(Form.Cane,-2.54f,-90.05f,.87f,.99f,301,1,9);
                Shoot(Form.Sapling,-1.57f,-89.54f,.71f,.82f,154,0,-7);
                Shoot(Form.Sapling,-2.32f,-89.12f,.83f,1.08f,266,2,5);
                Shoot(Form.Cane,-1.93f,-89.23f,.63f,.74f,158,2,-4);
                Shoot(Form.Sasa,-1.93f,-89.55f,.89f,1.16f,171,0,0);
                Shoot(Form.Sasa,-2.48f,-89.41f,.96f,.93f,43,1,0);
                Shoot(Form.Sasa,-1.65f,-89.09f,.74f,.81f,257,0,0);
                return;
            }
        }
        struct Disc
        {
            public MeshRenderer face;
            public Material previous,current;
        }
        readonly Disc[] plates=new Disc[20];
        // Keep the authored flower relief. Axes are fitted to the back of each original
        // mesh, so the illumination moves with neither the player's orbit nor the UV seam.
        void BindPlates(Transform root)
        {
            if(!bronzeFace||!bronzeFace.isSupported)return;
            var group=root.Find("yvanpan luan");
            if(!group||!group.TryGetComponent<RotatePuzzleInteraction>(out var puzzle)||
               puzzle.isSequential||!puzzle.rewardItem||puzzle.rewardItem.id!="disk"||
               puzzle.puzzleTargets==null||puzzle.puzzleTargets.Length!=4)return;
            foreach(var target in puzzle.puzzleTargets)
                BindPlate(group,target,0);
            // The prosperous court has its own four reference plates, in a different order.
            // Bind by the engraved model name, never copy rotations from this reference.
            var reference=root.Find("yvanpan");
            if(reference&&reference.childCount==4)
                for(int i=0;i<4;i++)BindPlate(reference,reference.GetChild(i),4);
        }
        void BindPlate(Transform group,Transform target,int offset)
        {
                if(!target||target.parent!=group||target.childCount!=1)return;
                var model=target.GetChild(0);
                if(!model.TryGetComponent<MeshRenderer>(out var face)||!face.sharedMaterial)return;
                int index;
                Vector4 centre,axis,shape;
                switch(model.name){
                    case "梅":
                        index=0;
                        centre=new Vector4(.000533f,-.040545f,-.579941f,.587634f);
                        axis=new Vector4(.000007f,1,.000012f,.0690f);
                        shape=new Vector4(.0102f,.0026f,.927f,-1);break;
                    case "竹":
                        index=1;
                        centre=new Vector4(.006215f,-.067294f,-.509261f,.563167f);
                        axis=new Vector4(-.096517f,.923479f,-.371311f,.1203f);
                        shape=new Vector4(.010f,.0158f,.912f,1);break;
                    case "菊":
                        index=2;
                        centre=new Vector4(-.00077f,-.078315f,-.571448f,.579131f);
                        axis=new Vector4(-.000021f,1,.000081f,.1024f);
                        shape=new Vector4(.021f,0,.927f,0);break;
                    case "兰":
                        index=3;
                        centre=new Vector4(-.000209f,.327509f,-.447833f,.448954f);
                        axis=new Vector4(.000721f,1,-.00019f,.0797f);
                        shape=new Vector4(.011f,0,.942f,0);break;
                    default:return;
                }
                index+=offset;
                if(plates[index].current)return;
                var finish=new Material(bronzeFace){name="G03."+model.name,hideFlags=HideFlags.DontSave};
                finish.SetVector("_BronzeCentre",centre);
                finish.SetVector("_BronzeAxis",axis);
                finish.SetVector("_BronzeShape",shape);
                plates[index]=new Disc{face=face,previous=face.sharedMaterial,current=finish};
                face.sharedMaterial=finish;
        }
        // The dial and both sets of guardians were assigned the same albedo as
        // stepping stones elsewhere. Swap renderer slots here, never edit the asset.
        readonly Material[] wares=new Material[3];
        void Ware(Transform model,int slot,int kind)
        {
            if(!model||!bronzeFace||!bronzeFace.isSupported||plates[slot].current||
               !model.TryGetComponent<MeshRenderer>(out var face)||!face.sharedMaterial)return;
            var old=face.sharedMaterial;
            if((model.position-new V(-2.5f,1.91f,-99.86f)).sqrMagnitude>1.24f||
               !old.name.StartsWith("texture_pbr_20250901 1",StringComparison.Ordinal))return;
            var finish=wares[kind];
            if(!finish){
                finish=new Material(bronzeFace){name="G03.Dial."+kind,hideFlags=HideFlags.DontSave};
                finish.SetFloat("_Ware",kind+1);
                if(old.HasProperty("_BaseMap"))finish.SetTexture("_Surface",old.GetTexture("_BaseMap"));
                wares[kind]=finish;
            }
            plates[slot]=new Disc{face=face,previous=old,current=finish};
            face.sharedMaterial=finish;
        }
        void BindDial(Transform group)
        {
            if(group.name=="F区：叠翠假山（漏景）"){
                Ware(group.Find("Properity/青龙"),8,1);
                Ware(group.Find("Properity/白虎"),9,1);
                Ware(group.Find("Properity/朱雀"),10,1);
                Ware(group.Find("Properity/玄武"),11,1);
                Ware(group.Find("Decay/bf (1)/青龙 (1)"),12,1);
                Ware(group.Find("Decay/bf/白虎 (1)"),13,1);
                Ware(group.Find("Decay/bf (2)/朱雀 (1)"),14,1);
                Ware(group.Find("Decay/bf (3)/玄武 (1)"),15,1);
            }else{
                int start=group.name=="rigui"?16:18;
                Ware(group.Find("polySurface1"),start,0);
                Ware(group.Find("polySurface2"),start+1,2);
            }
        }

        // rigui (1) is the always-visible shell. The interaction host rigui has
        // the same two children in Decay. Retain the host and its photo collider.
        // Only these two renderer slots may have a duplicate. Layer 3 is
        // the interactable host, layer 0 retains the same shell year-round.
        int shellSlots;
        bool hostOnly;
        void ShellView(int mask){
            if(shellSlots==0)return;
            bool separate=(mask&1)==0&&(mask&8)!=0;
            if(hostOnly==separate)return;
            hostOnly=separate;
            for(int i=0;i<2;i++)if((shellSlots&(1<<i))!=0&&plates[16+i].face)
                plates[16+i].face.forceRenderingOff=!separate;
        }
        void CullDuplicateShell()
        {
            for(int i=16;i<=17;i++){
                var host=plates[i].face;var shell=plates[i+2].face;
                if(!host||!shell||!shell.gameObject.activeInHierarchy||!shell.enabled||shell.forceRenderingOff||
                   host.sharedMaterial!=shell.sharedMaterial||host.gameObject.layer!=3||shell.gameObject.layer!=0||host.forceRenderingOff||
                   !host.transform.localToWorldMatrix.Equals(shell.transform.localToWorldMatrix))continue;
                if(!host.TryGetComponent<MeshFilter>(out var a)||!shell.TryGetComponent<MeshFilter>(out var b)||
                   !a.sharedMesh||a.sharedMesh!=b.sharedMesh)continue;
                Mask(host);shellSlots|=1<<(i-16);
            }
        }
        void BindCourt()
        {
            if(replaceOldPlants&&gateStem&&gateLeaf){Mask(gateStem);Mask(gateLeaf);}
            foreach(var top in gameObject.scene.GetRootGameObjects())
            {
                if(top.name=="Garden | Seasonal planting"){top.TryGetComponent<GardenBotanyRig>(out understorey);continue;}
                if(top.name=="F区：叠翠假山（漏景）"){
                    var original=top.transform.Find("Properity/白虎");
                    if(original)poolSources=original.GetComponentsInChildren<Light>(true);
                }
                if(bronzeFace&&(top.name=="rigui"||top.name=="rigui (1)"||top.name=="F区：叠翠假山（漏景）"))BindDial(top.transform);
                if(top.name=="E→F衔接：门前密码盘"){BindPlates(top.transform);continue;}
                if(!replaceOldPlants||top.name!="F区：叠翠假山（漏景）")continue;
                foreach(string sub in new[]{"Properity/zf/竹子","Decay/zf (1)/竹子"})
                {
                    Transform plants=top.transform.Find(sub);
                    if(!plants)continue;
                    foreach(var r in plants.GetComponentsInChildren<MeshRenderer>(true))
                        if(r.name.StartsWith("node_0",StringComparison.Ordinal)||r.name.StartsWith("LimeExp_001_",StringComparison.Ordinal))Mask(r);
                }
            }
            if(bronzeFace)CullDuplicateShell();
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=Paint;
            for(int i=0;i<plates.Length;i++){
                var disc=plates[i];
                if(disc.face&&disc.face.sharedMaterial==disc.current)disc.face.sharedMaterial=disc.previous;
                if(i<8&&disc.current)Destroy(disc.current);
                plates[i]=default;
            }
            for(int i=0;i<wares.Length;i++){
                if(wares[i])Destroy(wares[i]);
                wares[i]=null;
            }
            foreach(var r in masked)if(r)r.forceRenderingOff=false;
            shellSlots=0;hostOnly=false;masked.Clear();gateStem=gateLeaf=null;foundF=false;searchTime=0;
            builder=null;pass=cursor=0;building=-1;
            pending?.Dispose();pending=null;planted=false;
            surfaces.Clear();understorey=null;
            foreach(var family in available)foreach(var mesh in family.meshes)if(mesh)Destroy(mesh);
            families.Clear();available.Clear();tall.Clear();boulders.Clear();
            if(poolMaterial)Destroy(poolMaterial);
            if(poolMesh)Destroy(poolMesh);
            poolMaterial=null;poolMesh=null;poolSources=null;triedPools=false;
            if(material)Destroy(material);
            material=null;ready=false;Count=Rejected=Stones=Submitted=Faces=Batches=0;
            MinSoil=10000;MaxSoil=-10000;
        }
        void Paint(ScriptableRenderContext ctx,Camera cam)
        {
            if(ready&&shellSlots!=0&&cam)ShellView(cam.cullingMask);
            if(!ready||!material||!cam||cam.cameraType==CameraType.Preview||(cam.cullingMask&(1<<gameObject.layer))==0)return;
            var p=cam.transform.position;
            bool main=cam==Camera.main;
            if(main)Submitted=Faces=Batches=0;
            if(zone.SqrDistance(p)>57*57)return;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            if(!GeometryUtility.TestPlanesAABB(planes,zone))return;
            PaintPools(cam,p,main);
            ClipPlanes();
            var orbit=UniversalCamera.Instance;
            Vector4 actor=Vector4.zero;
            if(main&&orbit&&orbit.target&&orbit.currentMode==UniversalCamera.CameraMode.ThirdPerson){
                actor=orbit.target.position;actor.w=1;
            }
            material.SetVector(VisitorId,actor);
            bool reduced=low||cam.cameraType==CameraType.Reflection;
            bool entry=summer&&gateStem&&gateLeaf&&gateStem.gameObject.activeInHierarchy;
            foreach(var f in available){
                if(f.area.SqrDistance(p)>f.range*f.range)continue;
                int offset=summer||f.form>=Form.Stone?0:3;
                if(!f.meshes[f.lastLod+offset])continue;
                f.count[0]=f.count[1]=f.count[2]=0;
                float padding=f.casts?f.margin+2.5f:f.margin;
                int length=entry?f.anchors.Count:f.courtCount;
                for(int i=0;i<length;i++){
                    V pos=f.anchors[i];pos.y+=f.rise;
                    float d=(pos-p).sqrMagnitude;
                    if(d>f.range*f.range)continue;
                    int j=0;
                    if(f.hulls==null){
                        for(;j<6;j++)if(planes[j].GetDistanceToPoint(pos)<-padding)break;
                    }else{
                        Hull h=f.hulls[i];
                        for(;j<6;j++){
                            ref Cut cut=ref cuts[j];
                            // Preserve the wider caster margin on any plane from
                            // which projected shadows can reach visible ground.
                            if(f.casts&&cut.canCastIn){
                                if(V.Dot(cut.n,pos)+cut.d< -padding)break;
                            }else if(V.Dot(cut.n,h.centre)+cut.d+V.Dot(cut.w,h.extent)<0)break;
                        }
                    }
                    if(j!=6)continue;
                    int level=d<f.near*f.near?0:d<f.mid*f.mid?1:2;
                    if(reduced&&level==0&&(f.form<=Form.Azalea||f.form==Form.Fern))level=1;
                    level=Math.Min(f.lastLod,level);
                    if(pass<6)level=f.ReadyLevel(level,offset);
                    f.visible[level][f.count[level]++]=f.poses[i];
                }
                for(int level=0;level<3;level++){
                    int size=f.count[level];if(size==0)continue;
                    int key=level+offset;
                    var mesh=f.meshes[key];
                    if(!mesh||f.tris[key]==0)continue;
                    var cast=f.casts&&(!reduced||level<2)?ShadowCastingMode.On:ShadowCastingMode.Off;
                    var matrices=f.visible[level];
                    if(main){Submitted+=size;Faces+=size*f.tris[key];Batches+=batched?(size+1022)/1023:size;}
                    if(batched){
                        Graphics.DrawMeshInstanced(mesh,0,material,matrices,size,null,cast,true,gameObject.layer,cam,LightProbeUsage.Off,null);
                    }else{
                        for(int k=0;k<size;k++)Graphics.DrawMesh(mesh,matrices[k],material,gameObject.layer,cam,0,null,cast,true,null,LightProbeUsage.Off,null);
                    }
                }
            }
        }

        float Rand(float a=0,float b=1)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        static Vector2 Rad(float t)=>new Vector2(Mathf.Cos(t),Mathf.Sin(t));
        static float Sq(float f)=>f*f;
        static bool Near(List<Vector2> items,Vector2 p,float gap)
        {
            for(int i=0;i<items.Count;i++)if((items[i]-p).sqrMagnitude<gap*gap)return true;
            return false;
        }
        bool Free(Vector2 p,float margin)
        {
            // Keep four light marks, subject, gate mechanism, return path and the rear opening free.
            if(p.y>-94.73f||p.y< -105.88f||p.x< -18.7f||p.x>8.05f)return false;
            if((p-Dial).sqrMagnitude<Sq(2.17f+margin))return false;
            if(p.y< -101.25f&&p.x> -6.34f-margin&&p.x< -5.02f+margin)return false;
            if(p.y> -94.55f&&p.x>1.2f)return false;
            // Real opening and both ends of the original Forest dolly.
            if((p-new Vector2(-5.44f,-94.12f)).sqrMagnitude<Sq(1.11f+margin))return false;
            Vector2 trackStart=new Vector2(-3.32f,-95.53f),track=new Vector2(2.49f,-1.21f);
            float u=Mathf.Clamp01(Vector2.Dot(p-trackStart,track)/track.sqrMagnitude);
            if((p-trackStart-u*track).sqrMagnitude<Sq(.72f+margin))return false;
            if(p.y> -94.95f&&p.x< -8)return false;
            for(int i=1;i<path.Length;i++)
            {
                var line=path[i]-path[i-1];
                float t=Mathf.Clamp01(Vector2.Dot(p-path[i-1],line)/Mathf.Max(.0001f,line.sqrMagnitude));
                if((p-path[i-1]-line*t).sqrMagnitude<Sq(.78f+margin))return false;
            }
            return true;
        }
        bool Soil(Vector2 p,out V result,bool openSky=true)
        {
            result=new V(p.x,-10,p.y);
            int n=Physics.RaycastNonAlloc(new V(p.x,5.5f,p.y),V.down,hits,5.28f,1,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var h=hits[i];
                if(h.point.y<.55f||h.point.y>1.46f||h.normal.y<.90f||h.rigidbody)continue;
                var soil=h.collider;
                if(!surfaces.TryGetValue(soil,out bool allowed)){
                    var name=soil.name;
                    allowed=name.StartsWith("dixing",StringComparison.OrdinalIgnoreCase)||name.StartsWith("Mesh735",StringComparison.Ordinal);
                    surfaces.Add(soil,allowed);
                }
                if(!allowed)continue;
                if(h.point.y>result.y)result=h.point;
            }
            if(result.y<0)return false;
            if(!openSky)return true;
            for(int i=0;i<n;i++)
            {
                var h=hits[i];
                float rise=h.point.y-result.y;
                if(rise>.041f&&rise<4.3f&&!h.rigidbody&&!(h.collider is CharacterController)&&!h.collider.GetComponentInParent<Agent>())return false;
            }
            return true;
        }
        bool Place(Form form,Vector2 xz,V scale,float yaw,int variation=0,float tilt=0)
        {
            // The east scholar rock projects over its footprint at shoulder height.
            // A downward soil ray alone cannot see this lip.
            if(form<=Form.Sapling&&(xz-new Vector2(2.96f,-98.24f)).sqrMagnitude<.035f){
                var clear=xz+new Vector2(-.14f,.12f);
                if(Free(clear,.72f)&&!Near(tall,clear,.37f)&&!Near(boulders,clear,.58f))xz=clear;
            }
            if(!Soil(xz,out V position)){Rejected++;return false;}
            MinSoil=Mathf.Min(MinSoil,position.y);MaxSoil=Mathf.Max(MaxSoil,position.y);
            int key=(int)form*16+variation;
            if(!families.TryGetValue(key,out Family f))
            {
                f=new Family{form=form,variant=variation};families.Add(key,f);available.Add(f);
            }
            if(form<=Form.Osmanthus)tall.Add(xz);
            if(form==Form.Rock)boulders.Add(xz);
            if(form==Form.Stone)Stones++;
            f.poses.Add(Matrix4x4.TRS(position,Quaternion.Euler(0,yaw,tilt),scale));
            f.anchors.Add(position);Count++;return true;
        }
        void Clump(Form form,float x,float z,float size,float angle,int variant=0)
        {
            var p=new Vector2(x,z);
            if(Free(p,.26f))Place(form,p,V.one*size,angle,variant);
        }
        void Outcrop(float x,float z,float size,float angle)
        {
            V scale=new V(size,size*.75f,size*.76f);
            Vector2 origin=new Vector2(x,z);
            for(int i=0;i<4;i++){
                var p=origin+Rad((angle+125*i)*Mathf.Deg2Rad)*(i==0?0:Rand(.34f,.58f)*size);
                float s=i==0?1:Rand(.28f,.59f);
                if(Free(p,.45f))Place(Form.Rock,p,scale*s,Rand(0,360),i%3);
            }
        }
        // A root can clear a rock's pivot while the crown emerges through its sloping face.
        // Trim after planting so the local correction cannot reseed the route, culms or crowns.
        void ClearStoneFaces()
        {
            foreach(var rocks in available){
                if(rocks.form!=Form.Rock)continue;
                foreach(var stone in rocks.poses){
                    float size=stone.MultiplyVector(V.right).magnitude;
                    if(size<.31f)continue;
                    V centre=stone.MultiplyPoint3x4(new V(.065f,0,.055f));
                    foreach(var plants in available){
                        if(plants.form<Form.Azalea||plants.form>Form.Litter)continue;
                        float spread=plants.form==Form.Azalea?.39f:plants.form==Form.Sasa?.35f:
                            plants.form==Form.Fern?.15f:plants.form==Form.Sedge?.11f:.025f;
                        for(int i=plants.anchors.Count-1;i>=0;i--){
                            V d=plants.anchors[i]-centre;
                            float sq=d.x*d.x+d.z*d.z;
                            if(sq>2)continue;
                            float reach=.545f*size+Mathf.Min(size*.36f,spread*plants.poses[i].m11);
                            if(sq>=reach*reach)continue;
                            plants.anchors.RemoveAt(i);
                            plants.poses.RemoveAt(i);
                            Count--;Rejected++;
                        }
                    }
                }
            }
        }
        // Trim the reach of the outer fronds, preserving each accepted soil contact.
        // Work in the stretched rock's own basis, including the little stones at its foot.
        void FitMargins()
        {
            foreach(var rocks in available){
                if(rocks.form!=Form.Rock)continue;
                foreach(var stone in rocks.poses){
                    V side=stone.MultiplyVector(V.right);
                    float width=side.magnitude;
                    side/=width;
                    V centre=stone.MultiplyPoint3x4(new V(.065f,0,.055f));
                    float radius=width*(rocks.variant==0?.652f:rocks.variant==1?.599f:.565f);
                    foreach(var f in available){
                        if(f.form<Form.Azalea||f.form>Form.Litter)continue;
                        float reach=f.form==Form.Azalea?.84f:f.form==Form.Sasa?.68f:
                            f.form==Form.Fern?.50f:f.form==Form.Sedge?.42f:f.form==Form.Grass?.19f:.415f;
                        for(int i=f.poses.Count-1;i>=0;i--){
                            V d=f.anchors[i]-centre;
                            if(d.sqrMagnitude>4.6f)continue;
                            float u=side.x*d.x+side.z*d.z;
                            float v=(side.z*d.x-side.x*d.z)/.76f;
                            float gap=(Mathf.Sqrt(u*u+v*v)-radius)*.85f;
                            var pose=f.poses[i];
                            float spread=reach*Mathf.Sqrt(pose.m00*pose.m00+pose.m20*pose.m20);
                            if(gap>=spread)continue;
                            float cut=gap/spread;
                            if(cut<.32f){
                                f.anchors.RemoveAt(i);f.poses.RemoveAt(i);Count--;Rejected++;
                            }else{
                                pose.m00*=cut;pose.m02*=cut;pose.m20*=cut;pose.m22*=cut;
                                pose.m11*=Mathf.Sqrt(cut);
                                f.poses[i]=pose;
                            }
                        }
                    }
                }
            }
        }

        void Plant()
        {
            if(pending==null)pending=PlantBeds();
            float end=Time.realtimeSinceStartup+(low?.00054f:.00072f);
            do{
                if(!pending.MoveNext()){
                    pending.Dispose();pending=null;
                    planted=true;surfaces.Clear();return;
                }
            }while(Time.realtimeSinceStartup<end);
        }
        IEnumerator<int> PlantBeds()
        {
            random=new System.Random(seed);
            for(int i=0;i<path.Length;i++){
                var p=path[i];var dir=path[Math.Min(i+1,path.Length-1)]-path[Math.Max(0,i-1)];
                float yaw=Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg+Rand(-4,4);
                float width=Rand(.92f,1.29f),length=Rand(.54f,.64f);
                if(i==2||i==5)width*=.84f;
                if(i==3||i==6)length*=.90f;
                if(i==4||i==5)yaw+=180;
                if((p-Dial).sqrMagnitude>Sq(2.37f))Place(Form.Stone,p,new V(width,Rand(.75f,1),length),yaw,i%4);
            }
            Clump(Form.Maple,-6.91f,-97.81f,1.04f,40);
            Clump(Form.Osmanthus,3.87f,-102.53f,1.18f,174);
            Clump(Form.Osmanthus,-12.25f,-101,.94f,317);
            Clump(Form.Maple,6.95f,-96.55f,.84f,210,1);
            Outcrop(-.36f,-95.03f,.68f,38);
            Outcrop(-5.77f,-98.91f,1.35f,13);
            Outcrop(-.18f,-101.85f,.83f,129);
            Outcrop(1.67f,-96.94f,1.24f,66);
            Outcrop(4.83f,-99.36f,.88f,161);
            Outcrop(-9.4f,-102.42f,1.04f,143);
            Outcrop(-4.23f,-103.5f,.9f,-18);
            foreach(var bed in beds)
            {
                yield return 0;
                Vector2 u=Rad(bed.yaw*Mathf.Deg2Rad),v=new Vector2(-u.y,u.x);
                float phase=Rand(0,6.28f);
                Vector2 Offset(float angle,float r)=>bed.centre+(u*(bed.radius.x*Mathf.Cos(angle))+v*(bed.radius.y*Mathf.Sin(angle)))*r;
                int put=0;
                for(int j=0;j<bed.culms*4&&put<bed.culms;j++)
                {
                    float t=j*2.399963f+phase+Rand(-.51f,.51f);
                    var p=Offset(t,Mathf.Sqrt(Rand(.03f,1f)));
                    if(!Free(p,.72f)||Near(tall,p,.37f)||Near(boulders,p,.58f))continue;
                    Form kind=Rand()<.18f?Form.Sapling:Rand()<.45f?Form.Cane:Form.Jade;
                    float height=bed.vigour*Rand(.79f,1.21f);
                    float width=Rand(.71f,1.24f)*Mathf.Sqrt(height);
                    float lean=Rand(-6.3f,4.6f),yaw=Rand(-180,180);
                    int variant=random.Next(3);
                    // Fan the rear culms away from the gnomon; keep the borrowed view of the pavilion.
                    if(p.y< -102.32f&&p.x> -2.55f&&p.x<1.50f){
                        float wave=Mathf.Sin(p.x*8.57f+p.y*3.22f);
                        width*=.81f+.12f*wave;
                        lean=-5.4f+wave*3.66f;
                        yaw=(p.x<-.68f?180:0)+32*wave;
                        height*=.975f+.155f*wave;
                    }
                    if(Place(kind,p,new V(width,height,width),yaw,variant,lean))put++;
                }
                // Breaks between evergreen masses let the culms read against sunlit plaster.
                for(int j=0;j<bed.culms/2+2;j++)
                {
                    var p=Offset(j*2.39996f+phase+Rand(-.8f,.8f),Rand(.63f,1.49f));
                    if(!Free(p,.31f)||Near(tall,p,.34f)||Near(boulders,p,.42f))continue;
                    float size=Rand(.68f,1.34f);
                    Place(j%3==1?Form.Azalea:Form.Sasa,p,V.one*size,Rand(0,360),j%2);
                }
                for(int j=0;j<bed.culms+6;j++)
                {
                    float a=j*2.39996f+phase;
                    var p=Offset(a,Rand(.65f,1.72f));
                    Fringe(p,Rand(.65f,1.34f),j);
                }
            }
            for(int i=0;i<path.Length;i++)
            {
                Vector2 dir=path[Math.Min(i+1,path.Length-1)]-path[Math.Max(0,i-1)];
                var side=new Vector2(-dir.y,dir.x).normalized;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    if((i+sign+3)%4==1)continue;
                    var p=path[i]+side*(sign*Rand(.99f,1.29f));
                    Fringe(p,Rand(.47f,.93f),i+sign+1);
                    if(Free(p,.1f)&&i%3==0)Place(Form.Rock,p,new V(.34f,.18f,.32f),Rand(0,360),1);
                }
            }
            yield return 0;
            // Keep the shade plants in drifts, thinning at the open edges.
            Pocket(-1.04f,-98.02f,1.04f,.54f,.74f,9);
            Pocket(.44f,-99.26f,1.24f,.79f,1,17);
            Pocket(-.65f,-101.92f,1.63f,.75f,.9f,15);
            Pocket(-4.78f,-101.66f,.56f,.79f,.73f,11);
            Pocket(-5.52f,-98.83f,.98f,1.13f,.96f,16);
            Pocket(-6.38f,-96.87f,.8f,1.44f,.86f,17);
            Pocket(-2.32f,-97.48f,.83f,.51f,.49f,9);
            Pocket(-1.03f,-95.09f,.98f,.45f,.68f,9);
            Pocket(-4.34f,-97.53f,.84f,.45f,.55f,10);
            yield return 0;
            // Low, discontinuous patches tuck under the gate and the open camera corridor.
            // Keep the former seed sequence above intact.
            Scatter(-4.23f,-95.39f,.25f,.64f,16, .58f,15);
            Scatter(-3.50f,-96.36f,.52f,.16f,-24,.44f,9);
            Scatter(-2.91f,-96.84f,.51f,.22f,-31,.49f,8);
            Scatter(-2.13f,-95.16f,.74f,.21f,-16,.62f,14);
            Scatter(-1.39f,-97.34f,.78f,.30f, 12,.68f,14);
            Scatter(-5.98f,-96.12f,.29f,.65f,-19,.73f,12);
            Scatter(-4.62f,-97.41f,.43f,.28f,-34,.54f,7);
            Scatter(.15f,-100.14f,.54f,.88f,37,.85f,10);
            Scatter(-2.47f,-102.69f,.95f,.43f,12,.88f,13);
            yield return 0;
            // Low windrows at the shoulders of the path. Keep the existing seed stream.
            void Drift(float x,float z,float size,float yaw,int variant){
                var p=new Vector2(x,z);
                if(Free(p,0)&&!Near(tall,p,.16f)&&!Near(boulders,p,.64f))
                    Place(Form.Litter,p,V.one*size,yaw,variant);
            }
            Drift(-6.46f,-95.08f,.96f, 24,1);
            Drift(-5.76f,-96.48f,.63f, 71,0);
            Drift(-5.20f,-97.53f,.84f,152,1);
            Drift(-3.00f,-94.80f,.69f, 36,1);
            Drift(-2.24f,-97.01f,.72f,240,0);
            Drift( -.44f,-97.67f,.93f, 98,1);
            Drift( -.16f,-98.51f,.63f,208,0);
            Drift(-3.66f,-102.64f,1.07f, 14,1);
            ClearStoneFaces();
            yield return 0;
            FitMargins();
            yield return 0;
            foreach(var f in available)f.courtCount=f.anchors.Count;
            if(replaceOldPlants)PlantGate();
            foreach(var f in available){
                if(f.poses.Count>1023)throw new InvalidOperationException("G03: split the enlarged bed before exceeding 1023 instances per prototype.");
                f.Prepare(low);
            }
        }
        void Scatter(float x,float z,float a,float b,float yaw,float size,int count)
        {
            Vector2 u=Rad(yaw*Mathf.Deg2Rad),v=new Vector2(-u.y,u.x);
            float phase=Rand(0,6.28f);
            for(int i=0;i<count;i++){
                var d=Rad(phase+i*2.399963f+Rand(-.31f,.31f));
                float r=Mathf.Sqrt((i+Rand())/count);
                var p=new Vector2(x,z)+(d.x*u*a+d.y*v*b)*r;
                if(!Free(p,-.065f)||Near(boulders,p,.28f)||Near(tall,p,.16f))continue;
                float s=size*(1.29f-.58f*r)*Rand(.7f,1.16f);
                float turn=Rand(0,360);
                if(i%4==0)Place(Form.Litter,p,V.one*s,turn,i%3==0?1:0);
                else if(i%5==0)Place(Form.Fern,p,V.one*(s*.62f),turn,i%2);
                else if(!low||i%3!=2)Place(Form.Grass,p,new V(s*1.26f,s*.81f,s*1.26f),turn,i%2);
            }
        }
        void Pocket(float x,float z,float a,float b,float height,int n)
        {
            var p=new Vector2(x,z);float turn=Rand(0,6.28f);
            for(int j=0;j<n;j++)
            {
                float t=Mathf.Sqrt((j+Rand(.02f,.91f))/n);
                var d=Rad(j*2.399963f+turn+Rand(-.68f,.68f));
                var q=p+new Vector2(a*d.x,b*d.y)*t;
                if(!Free(q,-.035f)||Near(boulders,q,.27f)||Near(tall,q,.11f))continue;
                var scale=height*Rand(.84f,1.22f)*(1.28f-.56f*t);
                var habit=j<3?Form.Sasa:j%4==0?Form.Fern:Form.Sedge;
                Place(habit,q,V.one*scale,Rand(0,360),j%2);
                if(j%2==0)Place(Form.Litter,q,V.one*scale,Rand(0,360),j%2);
            }
        }
        void Fringe(Vector2 p,float s,int index)
        {
            if(!Free(p,.04f)||Near(boulders,p,.26f))return;
            if(index%3!=0)Place(index%4==1?Form.Fern:Form.Sedge,p,V.one*s,Rand(0,360),index%2);
            if(index%3==0)Place(Form.Litter,p,V.one*Rand(.67f,1.13f),Rand(0,360),index%2);
            int n=random.Next(3,7);
            for(int j=0;j<n;j++)
            {
                var xz=p+Rad(Rand(0,6.28f))*Rand(.06f,.58f);
                float scale=s*Rand(.48f,1.12f),yaw=Rand(0,360);
                if((low&&j>=2)||!Free(xz,-.072f)||Near(boulders,xz,.24f))continue;
                Place(Form.Grass,xz,V.one*scale,yaw,j%2);
            }
        }
    }
}

