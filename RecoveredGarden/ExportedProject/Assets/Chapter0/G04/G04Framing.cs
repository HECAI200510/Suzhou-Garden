using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 04  东廊画影 / 圆形空窗 / 叠翠院门。补齐月门实墙碰撞，所有任务仍以原件为准。
[DefaultExecutionOrder(320)]
public sealed class G04Framing : MonoBehaviour
{
    const string Root = "C0_G04";
    readonly List<MeshRenderer> hidden = new List<MeshRenderer>();
    G04Carving carver;
    Material finish;
    Texture2D summer, autumn;
    TimeManager clock;
    GameObject west, middle, restoredMiddle;
    bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Listen()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
#if UNITY_ANDROID || UNITY_EDITOR
        Application.lowMemory -= ReleaseIdle;
        Application.lowMemory += ReleaseIdle;
#endif
    }

    static void Attach(Scene scene, LoadSceneMode mode)
    {
        if (!Application.isPlaying || scene.name != "level0" || !scene.isLoaded) return;
        foreach (var obj in scene.GetRootGameObjects()) if (obj.name == Root) return;
        var holder = new GameObject(Root);
        if (holder.scene != scene) SceneManager.MoveGameObjectToScene(holder, scene);
        holder.AddComponent<G04Framing>();
    }

    void Start()
    {
        var scene = gameObject.scene;
        if (scene.name != "level0" || !Application.isPlaying) return;
        var roots = scene.GetRootGameObjects();
        var gate = Array.Find(roots, r => r.name.Contains("门前密码盘"));
        pendingWings = gate && gate.transform.Find("门 (1)/门框 (1)/polySurface2");
        var original = Array.Find(roots, r => r.name == "新场景");
        var court = original ? original.transform.Find("B区：东廊画影（隔景）") : null;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        clock = TimeManager.Instance;
        if (!court || !shader || !shader.isSupported || !clock) return;
        if(!freshMap || !wornMap)
        {
            G04Carving.Palettes(out var sun,out var shade);
            if(!freshMap){freshMap=MakeMap(true,sun);++mapBuilds;}
            if(!wornMap){wornMap=MakeMap(false,shade);++mapBuilds;}
        }
        summer=freshMap;
        autumn=wornMap;
        finish = new Material(shader){ name = "04 / 灰瓦·栗木·斑竹" };
        finish.SetFloat("_Smoothness", .22f);
        finish.SetFloat("_Metallic", 0);
        // The two copies of the old centre grille are coincident. The broken
        // opening, pickups, Animator and Window lens are separate siblings.
        Panel(court, "xs/xins (2)", Detail.West, out west);
        Panel(court, "xs/xins (3)", Detail.Middle, out restoredMiddle);
        Panel(court, "仅衰败/xins (5)", Detail.Broken, out middle);
        BindRepair(court);
        if(court.Find("石桌"))Place("东廊 / 砌石与树脚",Detail.Court);
        LayFragment(court);
        var end = new List<MeshRenderer>();
        FindLattice(court, "xs/xins (1)", end);
        FindLattice(court, "仅衰败/xins (4)", end);
        if (end.Count == 2)
        {
            Place("东廊 / 菱花", Detail.End);
            foreach (var r in end) Suppress(r);
        }
        var roundWall = Array.Find(roots, r => r.name.Contains("湖心亭（框景）"));
        if (roundWall && roundWall.transform.Find("圆形空窗"))
            Place("湖心 / 素月", Detail.Moon);
        if (roundWall)
        {
            FramePlant(roundWall.transform,"黑松","Group_1_1",true);
            FramePlant(roundWall.transform,"牡丹","Assembly-12",false);
        }

        if (pendingWings)
            Place("叠翠 / 月门", Detail.Door);

        var posts = new MeshRenderer[G04Carving.Piers.Length];
        int count=0;
        foreach(var obj in roots)
        {
            if (!obj.name.StartsWith("Cylinder",StringComparison.Ordinal)) continue;
            var pos=obj.transform.position;
            for(int j=0;j<posts.Length;j++)
            {
                if(posts[j] || (pos-G04Carving.Piers[j]).sqrMagnitude>=.0009f) continue;
                if(obj.GetComponent<CapsuleCollider>() && obj.TryGetComponent<MeshRenderer>(out var r))
                {
                    posts[j]=r;
                    ++count;
                }
                break;
            }
            if(count==posts.Length) break;
        }
        if(count==posts.Length)
        {
            Place("曲廊 / 柱础与挂落", Detail.Gallery);
            Place("曲廊 / 窗后疏篁", Detail.Bamboo);
            ReplaceSeats(original.transform);
            foreach (var r in posts) Suppress(r);
        }
        carver=null;
        ++users;
        initialized = true;
        Watch();
        Debug.Log("[G04] level0 views = " + placed + ", mesh builds = " + meshBuilds + ", map builds = " + mapBuilds + ", original renderers covered = " + hidden.Count);
    }

    void Panel(Transform court, string path, Detail id, out GameObject panel)
    {
        panel = null;
        var targets = new List<MeshRenderer>();
        FindLattice(court, path, targets);
        if (targets.Count == 0) return;
        panel = Place("东廊 / " + (id == Detail.West ? "海棠" : "冰裂") + " " + path, id);
        foreach (var r in targets) Suppress(r);
    }

    static void FindLattice(Transform court, string path, List<MeshRenderer> list)
    {
        var bay = court.Find(path);
        if (!bay) return;
        foreach (Transform child in bay)
        {
            if (!child.name.StartsWith("polySurface4 polySurface3", StringComparison.Ordinal)) continue;
            if (child.TryGetComponent<MeshRenderer>(out var r) && r.enabled && !r.forceRenderingOff) list.Add(r);
        }
    }

    void Suppress(MeshRenderer r)
    {
        if (r.forceRenderingOff) return;
        hidden.Add(r);
        r.forceRenderingOff = true;
    }

    // Only fixed, uploaded geometry and texture pixels are common to two visits.
    // Do not cache renderers, materials, actors, animations or pickup state.
    enum Detail { West, Middle, Broken, End, Court, Moon, Door, Gallery, Bamboo, Pine, Lattice, Seats, Count }
    static readonly Mesh[] library=new Mesh[(int)Detail.Count];
    static Texture2D freshMap, wornMap;
    static int users;
    int placed, meshBuilds, mapBuilds;
    static void ReleaseIdle()
    {
        if(users!=0)return;
        for(int i=0;i<library.Length;i++)
        {
            if(library[i]) Destroy(library[i]);
            library[i]=null;
        }
        if(freshMap) Destroy(freshMap);
        if(wornMap) Destroy(wornMap);
        freshMap=wornMap=null;
    }
    // A Unity asset may be unloaded or destroyed independently. Test each slot.
    G04Carving Create(Detail id)
    {
        if(carver==null)carver=new G04Carving();
        switch(id)
        {
            case Detail.West: return carver.Window(-5.713f,0);
            case Detail.Middle: return carver.Window(-2.9014f,1);
            case Detail.Broken: return carver.Window(-2.9253f,1);
            case Detail.End: return carver.Window(.0942f,2);
            case Detail.Court: return carver.Court();
            case Detail.Moon: return carver.Round();
            case Detail.Door: return carver.Gate();
            case Detail.Gallery: return carver.Walk();
            case Detail.Bamboo: return carver.Plants();
            case Detail.Pine: return carver.PineTree();
            case Detail.Lattice: return carver.RepairedWindow();
            case Detail.Seats: return carver.Seats();
            default: throw new ArgumentOutOfRangeException(nameof(id));
        }
    }
    GameObject Place(string title,Detail id)
    {
        ++placed;
        var m=library[(int)id];
        if(!m)
        {
            var batch=Create(id);
            m=new Mesh{name=title};
            m.SetVertices(batch.v);
            m.SetUVs(0,batch.uv);
            m.SetTriangles(batch.tri,0);
            m.RecalculateNormals();
            m.UploadMeshData(true);
            library[(int)id]=m;
            ++meshBuilds;
        }
        var go = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = m;
        go.GetComponent<MeshRenderer>().sharedMaterial = finish;
        return go;
    }

    static Texture2D MakeMap(bool past, Color32[] data)
    {
        var tex = new Texture2D(256,256,TextureFormat.RGBA32,true,false)
        {
            name = past ? "04 / 雨后" : "04 / 暮秋", wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels32(data);
        tex.Apply(true,true);
        return tex;
    }

    // The original static batches are in world space. Do not move their transforms.
    // Only these two named visual-only subtrees may be retired. Their parents
    // and siblings carry the puzzle links, pots, collision volumes and cameras.
    sealed class Vista
    {
        public Transform original, repaired;
        public GameObject model;
        public void Show()
        {
            bool live=(original && original.parent.gameObject.activeInHierarchy)
                   || (repaired && repaired.parent.gameObject.activeInHierarchy);
            if(model && model.activeSelf!=live) model.SetActive(live);
        }
        public void Swap(bool use)
        {
            if (original) original.gameObject.SetActive(!use);
            if (repaired) repaired.gameObject.SetActive(!use);
            if (use) Show(); else if(model) model.SetActive(false);
        }
    }
    readonly List<Vista> views = new List<Vista>();
    void FramePlant(Transform e,string species,string part,bool pine)
    {
        var original=e.Find("植物兴盛/"+species+"/"+part);
        var repaired=e.Find("对应/"+species+" (1)/"+part);
        if(!original || !repaired || !original.gameObject.activeSelf || !repaired.gameObject.activeSelf) return;
        foreach(var group in new[]{original,repaired})
            if(group.GetComponentInChildren<Collider>(true) || group.GetComponentInChildren<MonoBehaviour>(true)
                || group.GetComponentInChildren<Animator>(true)) return;
        GameObject model;
        if(pine) model=Place("月门 / 斜松", Detail.Pine);
        else
        {
            // The paired, unbatched peony has ten renderers. Share its meshes,
            // materials and textures, but set it back beyond the gate's right jamb.
            if(repaired.childCount>3 || repaired.GetComponentsInChildren<MeshRenderer>(true).Length>16) return;
            var flowers=Instantiate(repaired,transform,false);
            flowers.name="月门 / 牡丹";
            flowers.SetPositionAndRotation(new Vector3(-2.71f,.94f,-91.48f),repaired.rotation);
            flowers.localScale=repaired.lossyScale*.46f;
            model=flowers.gameObject;
        }
        var pair=new Vista{original=original,repaired=repaired,model=model};
        views.Add(pair);
        pair.Swap(true);
    }
    // A repair can reveal its existing parent without changing the era.
    // Two permanent masonry wings in level0, independent of the removable vine.
    // Their local X axis follows the deep masonry, not the rotated front trim.
    bool pendingWings;
    void BindWings(Move3D visitor)
    {
        var centre=new Vector3(-5.202f,0,-93.99f);
        var rotation=Quaternion.Euler(0,1.99f,0);
        var body=visitor.controller;
        var scale=visitor.transform.lossyScale;
        var here=Quaternion.Inverse(rotation)*(visitor.transform.TransformPoint(body.center)-centre);
        float radius=body.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
        float halfLine=Mathf.Max(0,body.height*Mathf.Abs(scale.y)*.5f-radius);
        // Both authored controllers use an 8 cm contact skin. Ignore ordinary wall contact.
        float effectiveRadius=Mathf.Max(.01f,radius-.08f);
        bool embedded=false;
        const float far=3.376f, bottom=1.02f, halfDepth=.619f;
        for(int side=-1;side<=1;side+=2)
        {
            var wing=new GameObject(side<0?"叠翠 / 西墙":"叠翠 / 东墙");
            wing.transform.SetParent(transform,false);
            wing.transform.SetPositionAndRotation(centre,rotation);
            // Continuous jambs inside the two full-height wall sections. A
            // stepped proxy on the lower arch becomes a walkable staircase.
            const float inside=1.38f, top=3.60f;
            var box=wing.AddComponent<BoxCollider>();
            box.center=new Vector3(side*(inside+far)*.5f,(bottom+top)*.5f,0);
            box.size=new Vector3(far-inside,top-bottom,2*halfDepth);
            float x=side*here.x;
            float dx=x-Mathf.Clamp(x,inside,far);
            float dy=here.y-Mathf.Clamp(here.y,bottom-halfLine,top+halfLine);
            float dz=here.z-Mathf.Clamp(here.z,-halfDepth,halfDepth);
            if(dx*dx+dy*dy+dz*dz<effectiveRadius*effectiveRadius)embedded=true;

            var cut=wing.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            cut.shape=UnityEngine.AI.NavMeshObstacleShape.Box;
            cut.center=box.center;
            cut.size=box.size;
            cut.carving=true;
        }
        // Restoring a visit places the companion before the new jambs have
        // carved the baked surface. Recheck only a visit near the gate, once.
        if (Mathf.Abs(here.x) < 5.7f && Mathf.Abs(here.z) < 3.0f &&
            Mathf.Abs(here.y - 1.92f) < 1.1f)
            StartCoroutine(CheckLanding(visitor));
        if(!embedded)return;
        // Keep the side of the wall from which the visitor approached. Both
        // clear strips are on level ground, outside the existing vine's hull.
        var safe=centre+rotation*new Vector3(Mathf.Clamp(here.x,-3.1f,3.1f),1.923f,
            here.z>=0?1.79f:-1.72f);
        visitor.WarpToSurface(safe,visitor.transform.rotation);
        Agent.Rejoin(visitor);
    }

    System.Collections.IEnumerator CheckLanding(Move3D visitor)
    {
        yield return new WaitForSecondsRealtime(.64f);
        if (!visitor || Move3D.Active!=visitor || !GardenUiInput.Playing) yield break;
        foreach(var guide in FindObjectsOfType<Agent>())
        {
            if (guide.targeter!=visitor.transform || !guide.agent || !guide.agent.isActiveAndEnabled) continue;
            var nav=guide.agent;
            var filter=new UnityEngine.AI.NavMeshQueryFilter { agentTypeID=nav.agentTypeID, areaMask=nav.areaMask };
            if (!UnityEngine.AI.NavMesh.SamplePosition(visitor.transform.position,out var floor,1.5f,filter)) continue;
            var path=new UnityEngine.AI.NavMeshPath();
            if (nav.isOnNavMesh && UnityEngine.AI.NavMesh.CalculatePath(nav.transform.position,floor.position,filter,path) &&
                path.status==UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
            Agent.Rejoin(visitor);
            yield break;
        }
    }

    void LateUpdate()
    {
        // Continue restores the player before StartPanel sets Playing. On a
        // legacy visit let WarpToSurface land on the original floor first.
        if(pendingWings && GardenUiInput.Playing && Move3D.Active && Move3D.Active.controller)
        {
            pendingWings=false;
            BindWings(Move3D.Active);
        }
        foreach(var view in views)view.Show();
        RepairView(true);
        ShardState();
    }


    struct LoosePiece
    {
        public MeshRenderer source;
        public GameObject shape;
    }
    readonly List<LoosePiece> pieces=new List<LoosePiece>(7);
    struct Bush
    {
        public Transform plant;
        public Vector3 original,scale,target;
        public float size;
        public void Restore(bool use)
        {
            if(!plant)return;
            plant.localScale=use ? scale*size : scale;
            plant.position=use ? target : original;
        }
    }
    readonly List<Bush> shrubs=new List<Bush>(2);
    void RegisterBush(Transform bush,float scale,Vector3 target)
    {
        if(!bush || bush.GetComponentInChildren<Collider>(true) ||
            bush.GetComponentInChildren<MonoBehaviour>(true) || bush.GetComponentInChildren<Animator>(true))
            return;
        shrubs.Add(new Bush {plant=bush,original=bush.position,scale=bush.localScale,target=target,size=scale});
    }
    void ThinShrub(bool show)
    {
        foreach(var b in shrubs) b.Restore(show);
    }
    void LayFragment(Transform court)
    {
        // This loose offcut on the wall has no item, animator or interaction.
        // It is separate from both the seven pickups and the repair action.
        var remnant=court.Find("仅衰败/touchuangbg/polySurface3/polySurface8/polySurface9/polySurface14");
        if(remnant && remnant.TryGetComponent<MeshRenderer>(out var orphan)
            && !remnant.GetComponent<Collider>() && !remnant.GetComponent<MonoBehaviour>()
            && (orphan.bounds.center-new Vector3(-6.495f,.220f,-3.611f)).sqrMagnitude<.0025f)
            Suppress(orphan);
        RegisterBush(court.Find("野牡丹_01"),.43f,new Vector3(-3.746f,-.038f,-4.236f));
        RegisterBush(court.Find("野牡丹_01 (2)"),.64f,new Vector3(2.689f,-.010f,1.129f));
        ThinShrub(true);
        // Keep pickups, item IDs and triggers at their recovered transforms.
        // Horizontal coordinates of each visible centre stay over its trigger.
        foreach(var spot in G04Carving.Landing)
        {
            var part=court.Find("仅衰败/touchaungsuipian/"+spot.id);
            if(!part || !part.TryGetComponent<ItemPickup>(out var pickup) ||
                !pickup.itemToAdd || pickup.itemToAdd.id!="fragment"+spot.id ||
                !part.TryGetComponent<BoxCollider>(out var box) || !box.isTrigger ||
                !part.TryGetComponent<MeshRenderer>(out var shard) || shard.forceRenderingOff
                || !part.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
            var b=mf.sharedMesh.bounds;
            if(b.size.y<.03f || b.size.y>.115f || b.size.z>.009f)continue;
            float scale=spot.length/b.size.y;
            var q=Quaternion.LookRotation(Vector3.up,spot.axis);
            var center=spot.point+Vector3.up*(b.extents.z*scale+.002f);
            var flat=new GameObject("东廊 / 透窗碎片 "+spot.id,typeof(MeshFilter),typeof(MeshRenderer));
            flat.layer=part.gameObject.layer;
            var t=flat.transform;
            t.SetParent(transform,false);
            t.localScale=Vector3.one*scale;
            t.SetPositionAndRotation(center-q*(b.center*scale),q);
            flat.GetComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
            flat.GetComponent<MeshRenderer>().sharedMaterials=shard.sharedMaterials;
            Suppress(shard);
            pieces.Add(new LoosePiece{source=shard,shape=flat});
        }
        ShardState();
    }
    void ShardState()
    {
        for(int j=pieces.Count-1;j>=0;j--)
        {
            var p=pieces[j];
            if(!p.source){if(p.shape)Destroy(p.shape);pieces.RemoveAt(j);continue;}
            bool visible=p.source.enabled && p.source.gameObject.activeInHierarchy;
            if(p.shape.activeSelf!=visible)p.shape.SetActive(visible);
        }
    }

    Animator repair;
    List<ItemData> windowParts;
    FragmentCombineInteract brokenWindow;
    bool resumeWindow;
    GameObject repairedPanel;
    readonly List<MeshRenderer> oldSlats = new List<MeshRenderer>(8);
    void BindRepair(Transform court)
    {
        var animated=court.Find("仅衰败/touchuang+touchuang(an)");
        if(!animated || !animated.TryGetComponent<Animator>(out repair)) return;
        foreach(var r in animated.GetComponentsInChildren<MeshRenderer>(true))
        {
            // Two plaster fragments, the lens, and the small reference mesh
            // remain exactly as animated. Only the eight wooden pieces change.
            if(r.enabled && !r.forceRenderingOff && r.sharedMaterial &&
                r.sharedMaterial.name.StartsWith("standardSurface1_Base_color",StringComparison.Ordinal))
                oldSlats.Add(r);
        }
        if(oldSlats.Count!=8) return;
        // Keep the same recipe as the journal. The trigger is destroyed on repair.
        foreach(var parts in court.GetComponentsInChildren<FragmentCombineInteract>(true))
            if(parts.repairedModelPrefab==animated.gameObject && parts.requiredFragments?.Count==7)
            {
                brokenWindow=parts;
                windowParts=parts.requiredFragments;
                break;
            }
        repairedPanel=Place("东廊 / 补缀海棠",Detail.Lattice);
        repairedPanel.SetActive(false);
    }
    void RepairView(bool allow)
    {
        if(!repairedPanel)return;
        if(resumeWindow && allow && repair && repair.isActiveAndEnabled)
        {
            if(!repair.isInitialized)repair.Update(0f);
            if(repair.isInitialized)
            {
                var current=repair.GetCurrentAnimatorStateInfo(0);
                if(current.normalizedTime<.999f)
                {
                    repair.Play(current.fullPathHash,0,1f);
                    repair.Update(0f);
                }
                // Destroy is deferred. A camera can sample this very frame.
                if(brokenWindow && brokenWindow.gameObject.activeInHierarchy)
                    foreach(var r in brokenWindow.GetComponentsInChildren<MeshRenderer>())
                        r.forceRenderingOff=true;
                resumeWindow=false;
            }
        }
        bool finished=allow && repair && repair.isActiveAndEnabled && repair.isInitialized
            && repair.GetCurrentAnimatorStateInfo(0).normalizedTime>=.999f;
        if(finished==repairedPanel.activeSelf)return;
        foreach(var r in oldSlats)if(r)r.forceRenderingOff=finished;
        repairedPanel.SetActive(finished);
    }

    void ReplaceSeats(Transform garden)
    {
        Transform gallery=null;
        foreach(Transform area in garden)
            if(area.name.Trim()=="A区：迎翠门庭（障景）")gallery=area.Find("meirenkaopousun (8)/pCube10");
        if(!gallery)return;
        var seats=new List<MeshRenderer>(6);
        foreach(Transform part in gallery)
        {
            if(!part.name.StartsWith("polySurface2",StringComparison.Ordinal))continue;
            if(part.TryGetComponent<MeshRenderer>(out var r) && r.enabled && !r.forceRenderingOff &&
               r.transform.position.x< -4 && r.transform.position.z<6) seats.Add(r);
        }
        if(seats.Count!=6)return;
        Place("曲廊 / 鹅颈靠",Detail.Seats);
        foreach(var r in seats)Suppress(r);
    }
    void Watch()
    {
        clock.OnTimeChanged -= State;
        clock.OnTimeChanged += State;
        State(clock.CurrentState);
    }
    void State(TimeManager.TimeState state)
    {
        bool past = state == TimeManager.TimeState.Prosperity;
        // Restore and era changes both occur after the journal restores used items.
        // Normal assembly has no era event, so its first animation plays in full.
        var bag=InventoryManager.Instance;
        resumeWindow=!past && windowParts!=null && bag;
        if(resumeWindow)
            foreach(var part in windowParts)
                if(!bag.WasUsed(part)){resumeWindow=false;break;}
        if (west) west.SetActive(past);
        if (middle) middle.SetActive(!past);
        if (restoredMiddle) restoredMiddle.SetActive(past);
        finish.SetTexture("_BaseMap",past ? summer : autumn);
    }
    void OnEnable()
    {
        if (!initialized || !clock) return;
        ThinShrub(true);
        foreach (var view in views) view.Swap(true);
        foreach (var r in hidden) if (r) r.forceRenderingOff = true;
        Watch();
    }
    void OnDisable()
    {
        if (clock) clock.OnTimeChanged -= State;
        ThinShrub(false);
        RepairView(false);
        foreach (var view in views) view.Swap(false);
        foreach (var r in hidden) if (r) r.forceRenderingOff = false;
    }
    void OnDestroy()
    {
        if (finish) Destroy(finish);
        if(initialized)--users;
    }
}

// World-space modelling. One opaque, shadow-casting batch per sightline. Never
// add a collider, change an existing layer, or draw a transparent window card.
internal sealed class G04Carving
{
    // Place copies vertices, UVs and indices into a Unity Mesh immediately.
    // Reuse the work arrays for the next carving, then release them at Start's end.
    internal readonly List<Vector3> v=new List<Vector3>(15960);
    internal readonly List<Vector2> uv=new List<Vector2>(15960);
    internal readonly List<int> tri=new List<int>(23940);
    G04Carving Begin()
    {
        v.Clear();
        uv.Clear();
        tri.Clear();
        origin=Vector3.zero;
        grit=17243;
        return this;
    }
    static readonly Vector3 Y = Vector3.up, X = Vector3.right, Z = Vector3.forward;
    static readonly Vector3 Along = new Vector3(.66745f,0,.74466f).normalized;
    static readonly Vector3 Out = new Vector3(.74466f,0,-.66745f).normalized;
    const float Tau = 6.283185307f;
    const int Ash = 0, Slate = 1, Shell = 2, Pearl = 3, Wood = 4, Russet = 5, Ink = 6, Clay = 7;
    const int Bud = 8, Leaf = 9, Pine = 10, Cane = 11, Pale = 12, Stone = 13, Wet = 14, Moss = 15;
    static float C(float a) => (float)Math.Cos(a);
    static float S(float a) => (float)Math.Sin(a);

    internal static void Palettes(out Color32[] a,out Color32[] b)
    {
        int[] bright={0x647371,0x404e50,0xcfcbb8,0xe5deca,0x713f30,0x8c5039,0x382b25,0xa1907b,
                    0xa4bd51,0x528343,0x245c46,0x77894c,0x9da694,0x7a8381,0x354342,0x536342};
        int[] wornColors={0x626966,0x394444,0xb1a990,0xcbc2ab,0x58382f,0x774938,0x362924,0x97836d,
                    0xbb883c,0x808142,0x46583b,0x80733f,0x949482,0x6c736f,0x323e3d,0x505636};
        a=new Color32[256*256];b=new Color32[256*256];
        uint seed = 4027;
        // Same texel grain for both seasons. Evaluate the sine terms only once.
        for(int y=0;y<64;y++) for(int x=0;x<64;x++)
        {
            float p=S(.13f*x+.4f*S(y*.22f))*S(.17f*y+.8f*S(x*.35f));
            float stria=S(y*1.73f+.47f*S(.16f*x)+.46f*S(.45f*y+.12f*x));
            float bedding=.35f*S(.43f*x-.18f*y)+.23f*S(.31f*y+.12f*x)+.42f*S(.083f*y+.24f*x);
            float seam=Math.Abs(S(.16f*x+.069f*y+.35f*p+.09f*stria));
            float worn=1-Math.Min(1,Math.Min(Math.Min(x,63-x),Math.Min(y,63-y))*.104f);
            for(int tile=0;tile<16;tile++)
            {
                seed=unchecked(1664525u*seed+1013904223u);
                float sand=(seed>>24)/255f-.5f;
                float sun,shade;
                if(tile==Stone||tile==Ash){
                    sun=.993f+.125f*bedding+.119f*sand-.16f*worn+.037f*p;
                    if(seam<.056f&&sand>-.28f)sun+=.13f;
                    shade=sun-.06f*Math.Abs(bedding);
                }else{
                    bool wood=tile>=Wood&&tile<=Clay;
                    float baseLight=1+(wood?stria*.075f:0)+sand*(wood?.08f:.135f);
                    sun=baseLight+p*.047f;
                    shade=baseLight+p*.087f;
                    if(y<6||y>57){sun*=.86f;shade*=.86f;}
                    if(p<-.34f)shade*=.91f;
                }
                int at=(y+(tile>>2)*64)*256+x+(tile&3)*64;
                int c=bright[tile],d=wornColors[tile];
                a[at]=new Color32(Tone(c>>16,sun),Tone((c>>8)&255,sun),Tone(c&255,sun),255);
                b[at]=new Color32(Tone(d>>16,shade),Tone((d>>8)&255,shade),Tone(d&255,shade),255);
            }
        }
    }
    static byte Tone(int c,float light)
    {
        int value=(int)(c*light);
        return value>255?(byte)255:(byte)value;
    }
    void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tile)
    {
        int n=v.Count;
        v.Add(a);v.Add(b);v.Add(c);v.Add(d);
        float u=(tile%4)*.25f+.0175f, w=(tile/4)*.25f+.0175f;
        uv.Add(new Vector2(u,w));uv.Add(new Vector2(u+.215f,w));
        uv.Add(new Vector2(u+.215f,w+.215f));uv.Add(new Vector2(u,w+.215f));
        tri.Add(n);tri.Add(n+1);tri.Add(n+2);tri.Add(n);tri.Add(n+2);tri.Add(n+3);
    }

    // A joinery strip with closed ends. The short edge lies in the window plane.
    void Bar(Vector3 a,Vector3 b,Vector3 normal,float width,float depth,int tile,bool caps=true)
    {
        Vector3 side=Vector3.Cross(normal,b-a).normalized*(width*.5f), f=normal*(depth*.5f);
        Face(a-side+f,b-side+f,b+side+f,a+side+f,tile);
        Face(b-side-f,a-side-f,a+side-f,b+side-f,tile);
        Face(a+side+f,b+side+f,b+side-f,a+side-f,tile);
        Face(b-side+f,a-side+f,a-side-f,b-side-f,tile);
        if(!caps)return;
        Face(a-side-f,a-side+f,a+side+f,a+side-f,tile);
        Face(b-side+f,b-side-f,b+side-f,b+side+f,tile);
    }

    // A continuous moulding. The two contours meet exactly at every mitre.
    void Course(Func<float,Vector3> at,Vector3 n,float inner,float outer,float front,float back,
                int count,int tile,int variation=-1,bool open=false)
    {
        for (int k=0;k<count;k++)
        {
            var a=at((float)k/count);
            var b=at((float)(k+1)/count);
            var ai=origin+(a-origin)*inner;
            var bi=origin+(b-origin)*inner;
            var ao=origin+(a-origin)*outer;
            var bo=origin+(b-origin)*outer;
            var f=front*n;
            var r=back*n;
            int finish=(variation<0 || (k*7%11)<6) ? tile : variation;
            Face(ai+f,ao+f,bo+f,bi+f,finish);
            Face(bi+r,bo+r,ao+r,ai+r,finish);
            Face(ao+f,ao+r,bo+r,bo+f,finish);
            Face(bi+f,bi+r,ai+r,ai+f,finish);
            if (!open) continue;
            if (k==0) Face(ai+r,ao+r,ao+f,ai+f,finish);
            if (k==count-1) Face(bi+f,bo+f,bo+r,bi+r,finish);
        }
    }
    Vector3 origin;
    static Vector3 Between(Vector3[] p,float t)
    {
        var u=t*(p.Length-1);
        int i=Math.Min((int)u,p.Length-2);
        return p[i]+(p[i+1]-p[i])*(u-i);
    }

    internal G04Carving Window(float u,int style)
    {
        var m=Begin();
        // The front and rear heads differ by 137 mm. Return the reveal into
        // the lower head, leaving the shadow of the original plaster exposed.
        var o=m.origin=Along*u+Out*(-3.3597f-.00157f*u)+Y*1.3818f;
        Vector3 P(float x,float y,float depth=0) => o-Along*x+Y*y+Out*depth;
        Vector3[] corners={P(.841f,.472f),P(.421f,.756f),P(-.421f,.756f),P(-.841f,.472f),
            P(-.841f,-.472f),P(-.421f,-.756f),P(.421f,-.756f),P(.841f,-.472f),P(.841f,.472f)};
        Vector3 Frame(float t)=> Between(corners,t);
        m.Course(Frame,Out,.918f,1.017f,.089f,-.084f,8,Shell);
        m.Course(Frame,Out,1.014f,1.044f,.074f,.048f,8,Pearl);
        m.Course(Frame,Out,.944f,.973f,.103f,.087f,8,Pearl);
        m.Course(Frame,Out,.894f,.921f,.071f,-.061f,8,Slate);
        m.Course(Frame,Out,.864f,.895f,.049f,-.049f,8,Ash);
        // A projecting sill and a water drip. The old collision plane stays put.
        m.Bar(P(-.485f,-.792f,.078f),P(.485f,-.792f,.078f),Out,.052f,.115f,Ash);
        m.Bar(P(-.451f,-.831f,.07f),P(.451f,-.831f,.07f),Out,.024f,.076f,Slate);

        void Rib(float x1,float y1,float x2,float y2,float w=.023f,int tile=Shell)
            => m.Bar(P(x1,y1,.009f),P(x2,y2,.009f),Out,w,.053f,tile);
        if(style==0)
        {
            // Quatrefoil light with linked corner lozenges.
            Vector3 Blossom(float t)
            {
                float a=t*Tau,r=.408f+.073f*C(4*a);
                return P(r*C(a),r*S(a));
            }
            m.Course(Blossom,Out,.947f,1.015f,.041f,-.024f,64,Pearl);
            m.Course(Blossom,Out,1.015f,1.046f,.031f,-.016f,64,Ash);
            foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1})
            {
                Rib(.245f*x,.245f*y,.41f*x,.41f*y);
                Rib(.41f*x,.41f*y,.575f*x,.245f*y);
                Rib(.575f*x,.245f*y,.733f*x,.406f*y);
                Rib(.41f*x,.41f*y,.244f*x,.575f*y);
                Rib(.244f*x,.575f*y,.32f*x,.655f*y);
                Rib(.575f*x,.245f*y,.49f*x,0);
                Rib(.244f*x,.575f*y,0,.49f*y);
                Rib(.575f*x,.245f*y,.733f*x,.087f*y);
            }
        }
        else if(style==1)
        {
            // Broken ice. Neighbours share each node, with an unbarred central cell.
            Vector2[] nodes={new Vector2(-.39f,.023f),new Vector2(-.22f,.33f),new Vector2(.115f,.412f),
                new Vector2(.352f,.13f),new Vector2(.24f,-.238f),new Vector2(-.132f,-.352f),
                new Vector2(-.51f,.335f),new Vector2(-.12f,.65f),new Vector2(.423f,.405f),
                new Vector2(.575f,-.096f),new Vector2(.35f,-.493f),new Vector2(-.371f,-.51f),
                new Vector2(-.726f,-.168f),new Vector2(-.73f,.23f),new Vector2(-.395f,.638f),
                new Vector2(.297f,.657f),new Vector2(.731f,.274f),new Vector2(.732f,-.27f),
                new Vector2(.16f,-.656f),new Vector2(-.304f,-.658f),new Vector2(-.584f,-.502f),
                new Vector2(.55f,-.529f),new Vector2(.54f,.541f),new Vector2(-.725f,-.375f)};
            int[] bars={0,1,1,2,2,3,3,4,4,5,5,0,0,12,1,6,1,7,2,8,3,9,4,10,5,11,6,13,
                6,14,7,15,8,16,8,22,9,16,9,17,10,18,10,21,11,19,11,20,12,6,12,23};
            for(int j=0;j<bars.Length;j+=2)
            {
                var a=nodes[bars[j]];var b=nodes[bars[j+1]];
                Rib(a.x,a.y,b.x,b.y,j<12?.033f:.024f,j<12?Pearl:Shell);
            }
        }
        else
        {
            // Double diamond and a small linked lozenge in each return.
            foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1})
            {
                Rib(.51f*x,0,0,.51f*y,.030f,Pearl);
                Rib(.60f*x,0,0,.60f*y,.020f,Ash);
                Rib(.72f*x,0,.60f*x,0);
                Rib(0,.66f*y,0,.51f*y);
                Rib(.435f*x,.165f*y,.61f*x,.34f*y);
                Rib(.61f*x,.34f*y,.463f*x,.492f*y);
                Rib(.463f*x,.492f*y,.287f*x,.313f*y);
                Rib(.61f*x,.34f*y,.732f*x,.218f*y);
                Rib(.463f*x,.492f*y,.302f*x,.653f*y);
            }
        }
        return m;
    }

    internal G04Carving RepairedWindow()
    {
        // The fractured wall has another pivot, rake and reveal depth. Survey
        // the original polySurface4 aperture independently of the intact row.
        var m=Window(-6.006f,0);
        Vector3 pivot=m.origin;
        var at=Along*(-6.006f)+Out*(-3.263f)+Y*1.375f;
        for(int i=0;i<m.v.Count;i++)
        {
            var d=m.v[i]-pivot;
            float u=Vector3.Dot(d,Along);
            m.v[i]=at+Along*(1.039f*u)+Y*(.974f*d.y)+Out*(Vector3.Dot(d,Out)*1.36f-.032f*u);
        }
        return m;
    }

    internal G04Carving Seats()
    {
        var m=Begin();
        for(int i=0;i<8;i++)
        {
            if(i%4==3)continue;
            var a=Piers[i];var b=Piers[i+1];a.y=b.y=0;
            var d=(b-a).normalized;
            var side=Vector3.Cross(d,Y)*(i<4?1:-1);
            float len=(b-a).magnitude;
            Vector3 P(float x,float y,float z)=>a+d*x+Y*y+side*z;
            void Beam(float y,float z,float h,float depth,int tile)
                => m.Bar(P(.09f,y,z),P(len-.09f,y,z),side,h,depth,tile);
            Beam(.107f,.085f,.064f,.241f,Wood);
            Beam(.148f,.085f,.023f,.264f,Russet);
            Beam(.406f,-.061f,.051f,.063f,Wood);
            Beam(.437f,-.061f,.018f,.069f,Russet);
            Beam(.304f,-.117f,.027f,.04f,Ink);
            for(int j=0;j<3;j++)
            {
                float x=.27f+(len-.54f)*j*.5f;
                m.Bar(P(x,-.089f,.09f),P(x,.096f,.09f),side,.112f,.181f,Slate);
            }
            int n=(int)Math.Ceiling((len-.32f)/.283f);
            for(int j=0;j<=n;j++)
            {
                float x=.16f+(len-.32f)*j/n;
                var p=P(x,.154f,.003f);
                for(int k=1;k<=5;k++)
                {
                    float t=k/5f;
                    var q=P(x,.154f+.239f*t,.004f-.12f*S(t*2.58f));
                    m.Bar(p,q,d,.031f,.038f,Wood,false);
                    p=q;
                }
            }
        }
        return m;
    }
    // Centre band and staggered border courses on the surveyed level surface.
    // All twelve ground hits are at -0.0914 m. Leave less than 9 mm of relief.
    void Pavement()
    {
        Vector3 Station(int i,float t)
        {
            var p=Piers[i]+t*(Piers[i+4]-Piers[i]);
            p.y=-.083f;
            return p;
        }
        for(int bay=0;bay<3;bay++)
        {
            Vector3 Q(float x,float z)
            {
                var a=Station(bay,x);
                return a+(Station(bay+1,x)-a)*z;
            }
            Face(Q(-.13f,0)-Y*.004f,Q(1.13f,0)-Y*.004f,Q(1.13f,1)-Y*.004f,Q(-.13f,1)-Y*.004f,Wet);
            float[] row={-.13f,.053f,.184f,.5f,.816f,.947f,1.13f};
            for(int i=0;i<6;i++)
            {
                int n=(i==2 || i==3)?6:9;
                float shift=i%2==0?0:.5f;
                for(int k=-1;k<n;k++)
                {
                    float low=Math.Max(0,(k+shift)/n)+.0016f, high=Math.Min(1,(k+1+shift)/n)-.0016f;
                    if(high<=low)continue;
                    float left=row[i]+.002f,right=row[i+1]-.002f;
                    int tile=i==1||i==4?Slate:((k*13+bay*5+i)%3==0?Ash:Stone);
                    Face(Q(left,low),Q(right,low),Q(right,high),Q(left,high),tile);
                }
            }
        }
    }
    // The surveyed B court is flat. Leave a narrow soil margin beside the
    // foundation, and vary the paving surface by millimetres, never a step.
    internal readonly struct PlaceOn
    {
        internal readonly string id;
        internal readonly Vector3 point,axis;
        internal readonly float length;
        internal PlaceOn(string n,float x,float y,float z,float dx,float dz,float l)
        {
            id=n;point=new Vector3(x,y,z);axis=new Vector3(dx,0,dz).normalized;length=l;
        }
    }
    // Relative to the actual stone top and flagstones, measured in metres.
    internal static readonly PlaceOn[] Landing={
        new PlaceOn("01",.568f,-.0914f,2.156f,.72f,.69f,.639f),
        new PlaceOn("02",1.791f,-.0914f,-1.805f,.91f,-.42f,.684f),
        new PlaceOn("03",1.916f,-.0914f,.68f,.79f,.61f,.682f),
        new PlaceOn("06",-2.903f,.518f,-1.196f,.77f,-.638f,.839f),
        new PlaceOn("04",-2.75f,-.054f,-4.012f,-.66913f,-.74314f,.654f),
        new PlaceOn("05",-4.504f,-.041f,-5.606f,.20f,.98f,.394f),
        new PlaceOn("07",-5.124f,-.047f,-5.623f,-.18f,1,.577f)
    };

    const float Soil=-.0914f;
    static readonly Vector3 Desk=new Vector3(-3.035f,Soil,-1.069f);
    static Vector3 TileAt(float u,float v) => Desk+Along*u+Out*v;
    uint grit=17243;
    float Rand(){ grit=unchecked(1664525u*grit+1013904223u);return (grit>>16)/65536f; }
    Vector3[] edge;
    void Slab(Vector3 at,Vector3 u,Vector3 w,float width,float depth,float high,int tile,float chip)
    {
        if(edge==null)edge=new Vector3[8];
        // Four individually worn corners. Cross(u,w) points up.
        var a=u*(width*.5f);var b=w*(depth*.5f);
        var h=at+Y*high;
        float Notch()=>chip*(.45f+Rand());
        edge[0]=h-a-b+u*Notch(); edge[1]=h+a-b-u*Notch();
        edge[2]=h+a-b+w*Notch(); edge[3]=h+a+b-w*Notch();
        edge[4]=h+a+b-u*Notch(); edge[5]=h-a+b+u*Notch();
        edge[6]=h-a+b-w*Notch(); edge[7]=h-a-b+w*Notch();
        int start=v.Count,rot=(int)(Rand()*4);
        for(int j=0;j<8;j++){
            var p=edge[j];var q=p-h;
            float s=Vector3.Dot(q,u)/width,t=Vector3.Dot(q,w)/depth;
            v.Add(p);
            uv.Add(new Vector2((tile%4)*.25f+.125f+((rot&1)>0?-s:s)*.209f,
                (tile/4)*.25f+.125f+((rot&2)>0?-t:t)*.209f));
        }
        for(int j=1;j<7;j++){tri.Add(start);tri.Add(start+j);tri.Add(start+j+1);}
        for(int j=0;j<8;j++){
            var l=edge[j];var r=edge[(j+1)%8];
            Vector3 Border(Vector3 z)=>z+(z-h).normalized*.008f-Y*.007f;
            var la=Border(l);var ra=Border(r);
            Face(r,l,la,ra,tile==Slate?Wet:Ash);
            Face(ra,la,la-Y*high,ra-Y*high,Wet);
        }
    }
    // Tapered buttresses meet the existing fluted bark. Thin blades follow
    // the outer perimeter rather than passing through the paving or pickups.
    void Skirt(Vector3 p,float phase)
    {
        const int n=18;
        Vector3 Ray(float a)=>X*C(a)+Z*S(a);
        Vector3 Ground(int j,float t){
            float a=j*Tau/n+phase;
            float r=.361f+.039f*S(a*7)+.064f*C(a*3);
            return p+Ray(a)*(r*t)+Y*(.009f+(.8f-t)*.032f);
        }
        for(int j=0;j<n;j++){
            Face(Ground(j,.08f),Ground(j+1,.08f),Ground(j+1,.54f),Ground(j,.54f),Ink);
            Face(Ground(j,.54f),Ground(j+1,.54f),Ground(j+1,1.15f),Ground(j,1.15f),Moss);
        }
        for(int j=0;j<8;j++){
            float a=phase+j*Tau/8+.25f*Rand(),len=.29f+.154f*Rand();
            var tip=p+Ray(a)*len-Y*.027f;
            var knee=p+Ray(a+.21f)*.133f+Y*(.032f+Rand()*.020f);
            var begin=p+Ray(a)*.059f+Y*(.12f+Rand()*.083f);
            Turn(begin,knee,.021f,.035f,Clay,6);
            Turn(knee,tip,.035f,.014f,Clay,6);
            if(j%3==0)Turn(Vector3.Lerp(knee,tip,.38f),p+Ray(a+.39f)*len-Y*.012f,.027f,.005f,Clay,5);
        }
        for(int j=0;j<10;j++){
            float a=phase+j*2.4f;
            var pt=p+Ray(a)*(.26f+.21f*Rand());
            Liriope(pt,.137f+Rand()*.097f);
        }
    }
    void Liriope(Vector3 p,float height)
    {
        for(int k=0;k<9;k++){
            float a=Rand()*Tau;
            var d=X*C(a)+Z*S(a);var s=Vector3.Cross(Y,d)*(.006f+.005f*Rand());
            var r=p+d*(Rand()*.053f)+Y*.003f;
            var elbow=r+d*height*.27f+Y*(height*(.62f+.28f*Rand()));
            var tip=r+d*(height*(.44f+.5f*Rand()))+Y*height*(.35f+.63f*Rand());
            int t=k%3==0?Bud:Leaf;
            Face(r-s,r+s,elbow+s,elbow-s,k%2==0?Pine:Leaf);
            Face(elbow-s,elbow+s,tip+s*.04f,tip-s*.04f,t);
            Face(elbow+s,elbow-s,tip-s*.04f,tip+s*.04f,Leaf);
        }
    }
    internal G04Carving Court()
    {
        var m=Begin();
        void Row(float z,float depth,float left,float right,int count)
        {
            float x=left;
            for(int j=0;j<count;j++){
                float end=j==count-1?right:left+(right-left)/count*(j+1+.28f*(m.Rand()-.5f));
                float d=depth-.028f;
                int tile=m.Rand()<.37f?Ash:Stone;
                m.Slab(TileAt((x+end)*.5f,z),Along,Out,end-x-.032f,d,.011f+.005f*m.Rand(),tile,.034f);
                x=end;
            }
        }
        Row(-1.09f,.32f,-.98f,1.16f,3);
        Row(-.718f,.42f,-1.56f,1.53f,4);
        Row(-.278f,.46f,-1.38f,1.88f,4);
        Row(.184f,.46f,-1.21f,2.23f,5);
        Row(.635f,.44f,-1.39f,1.72f,4);
        Row(1.04f,.36f,-.95f,1.08f,3);
        for(int i=0;i<3;i++){
            float a=.27f*i-.29f;
            var d=Along*C(a)+Out*S(a);
            var w=Out*C(a)-Along*S(a);
            m.Slab(TileAt(1.42f+.401f*i,1.16f+.218f*i),d,w,.398f,.330f,.013f,Stone,.089f);
        }
        // Octagonal bedstone below the foot. Its edge is within the table footprint.
        m.origin=Desk;
        Vector3 Ring(float t)=>Desk+Along*C(Tau*t+.39f)+Out*S(Tau*t+.39f);
        m.Course(Ring,Y,.118f,.54f,.020f,.008f,8,Wet);
        m.Course(Ring,Y,.115f,.509f,.028f,.019f,8,Slate);
        // Thin slate water table under the plaster. Its ends stop short of the returns.
        for(int j=0;j<10;j++){
            float x=-4.30f+j*.862f;
            var a=TileAt(x,-1.761f);
            m.Bar(a+Y*.073f,a+Along*.856f+Y*.073f,Out,.161f,.151f,j%3==0?Ash:Slate);
        }
        m.Bar(TileAt(-4.31f,-1.754f)+Y*.157f,TileAt(4.32f,-1.754f)+Y*.157f,Out,.038f,.176f,Ash);
        for(int j=0;j<21;j++) {
            float u=-3.58f+.287f*j;
            if(j%5==2||j%7==0)continue;
            var p=TileAt(u,-1.64f+.16f*m.Rand());
            m.Slab(p,Along,Out,.118f+.101f*m.Rand(),.105f+.061f*m.Rand(),.017f+.028f*m.Rand(),j%3==0?Moss:Slate,.034f);
            if(j%3!=1)m.Liriope(p+Out*.096f,.137f+.107f*m.Rand());
        }
        // A few fallen edging stones also act as the resting planes for the timber.
        foreach(var spot in Landing){
            if(spot.id=="06" || spot.point.y<=Soil)continue;
            var step=spot.point;step.y=Soil;
            m.Slab(step,spot.axis,Vector3.Cross(Y,spot.axis),
                spot.length+.133f,spot.id=="07"?.452f:.522f,spot.point.y-Soil,Stone,.06f);
        }

        m.Skirt(new Vector3(-4.207f,Soil,-3.461f),.32f);
        m.Skirt(new Vector3(.47f,Soil,-.55f),1.12f);
        m.Drift(new Vector3(-3.968f,Soil,-5.302f),.312f,1.22f);
        m.Drift(new Vector3(-3.14f,Soil,-4.997f),.375f,.81f);
        m.Drift(new Vector3(-2.454f,Soil,-4.515f),.414f,1.32f);
        m.WindowFoot();
        return m;
    }

    // Broken plaster (touchuangbg) lifts away during repair. Keep the
    // dressing below the sill, outside both timber pads and the animated mesh.
    void WindowFoot()
    {
        Vector3 heel=TileAt(-4.17f,-1.548f);
        Vector3 toe=TileAt(-1.55f,-1.642f);
        var hem=toe-heel;
        for(int i=0;i<6;i++){
            var a=heel+hem*(i/6f);
            var b=heel+hem*((i+1)/6f)-Along*.002f;
            float h=i==1||i==4?.052f:.063f;
            Bar(a+Y*(h*.42f),b+Y*(h*.42f),Out,h,.118f,i%3==1?Wet:Slate);
        }

        // The return meets the plaster obliquely. Stop well before 05/07.
        var rear=new Vector3(-7.006f,Soil,-3.105f);
        var d=new Vector3(.526f,0,-.8505f);
        var n=new Vector3(.8505f,0,.526f);
        for(int j=0;j<7;j++){
            float t=.018f+j*.386f;
            var p=rear+d*t+n*(.014f+.014f*Rand());
            Bar(p+Y*.023f,p+d*(.384f-.005f*Rand())+Y*.023f,n,.059f,.125f,j%3==0?Slate:Ash);
        }
        void Fan(Vector3 p,Vector3 along,Vector3 normal,float k)
        {
            var u=(along+normal*.16f).normalized;
            Slab(p,u,Vector3.Cross(Y,u),k*.197f,k*.142f,k*.049f,Slate,.051f*k);
            var a=p+along*(k*.154f)+normal*.076f*k;
            Slab(a,along,Vector3.Cross(Y,along),k*.091f,k*.069f,k*.027f,Stone,.024f*k);
            var b=p+along*(k*.249f)-normal*.022f*k;
            Slab(b,u,Vector3.Cross(Y,u),k*.068f,k*.046f,k*.016f,Moss,.012f*k);
            Liriope(p+normal*(k*.080f)-along*.034f*k,k*.174f);
        }
        Fan(rear+d*.23f+n*.104f,d,n,1.10f);
        Fan(rear+d*1.07f+n*.093f,d,n,.67f);
        Fan(rear+d*2.17f+n*.085f,d,n,.91f);
        Fan(TileAt(-3.99f,-1.435f),Along,Out,.88f);
        Fan(TileAt(-3.28f,-1.462f),Along,Out,.54f);
        Fan(TileAt(-2.89f,-.668f),Along,-Out,.72f);
        Fan(TileAt(-2.10f,-.366f),Along,Out,.87f);
        Fan(TileAt(-2.267f,-1.205f),-Out,-Along,1.02f);
    }

    internal G04Carving Round()
    {
        var m = Begin();
        // Coordinates from the actual static-batch ring, not the off-centre
        // quest anchor. Its clear opening is 1.31 x 1.37 metres.
        var o=m.origin=new Vector3(-3.2223f,2.294f,-74.643f);
        Vector3 Circle(float t) => o+.9572f*C(t*Tau)*X+S(t*Tau)*Y;
        m.Course(Circle,Z,.689f,.771f,.018f,-.036f,96,Slate);
        m.Course(Circle,Z,.699f,.756f,.033f,.016f,96,Ash);
        m.Course(Circle,Z,.759f,.782f,.042f,-.029f,96,Pale);
        m.Course(Circle,Z,.783f,.799f,.012f,-.030f,96,Slate);
        m.Course(Circle,Z,.694f,.743f,-.182f,-.203f,96,Slate);
        // Cover the recovered wall's split reveal at z = -74.73755 m.
        m.Course(Circle,Z,.676f,.692f,-.084f,-.105f,96,Slate);
        // Thin mortar joints follow the voussoirs. Keep all of them outside
        // the scene's physical opening.
        for (int i=0;i<32;i++)
        {
            var r=Circle((i+.5f)/32)-o;
            m.Bar(o+r*.7f+Z*.034f,o+r*.756f+Z*.034f,Z,.005f,.003f,Slate,false);
        }
        // The reclaimed wall has a 3.3 mm gap between the two halves of both ends.
        foreach (float end in new[]{-5.44102f,-1.00363f})
        {
            var foot=new Vector3(end,1.084f,-74.73755f);
            m.Bar(foot,foot+Y*2.42f,X,.0049f,.003f,Ash);
        }
        m.Drift(new Vector3(-7.981f,1.0612f,-75.982f),-1.622f,1.35f);
        m.Drift(new Vector3(-7.727f,1.0612f,-77.082f),-.605f,1.10f);
        m.Drift(new Vector3(-7.13f,1.0612f,-77.414f),.283f,.98f);
        return m;
    }

    // Short fans of weathered chips and leaves on the original rock-to-soil seams.
    // Fixed cluster anchors come from LakeWindow_Terrain and dixing respectively.
    void Drift(Vector3 p,float radians,float scale)
    {
        var d=X*C(radians)+Z*S(radians);
        var w=Vector3.Cross(Y,d);
        for(int j=0;j<4;j++)
        {
            float k=scale*(1f-j*.16f);
            var at=p+scale*(d*(j*.197f)+w*(j%2==0?-.083f:.026f));
            var u=(d+w*(Rand()-.5f)).normalized;
            var v=Vector3.Cross(Y,u);
            // Broken, recessed bases under each group keep the soil visible between fans.
            Slab(at,u,v,.201f*k,.145f*k,(.011f+Rand()*.034f)*k,j==1?Slate:j==3?Stone:Moss,.046f*k);
            if(j!=2)Liriope(at+w*(j==1?.054f:-.067f)*k,.248f*k);
            for(int i=0;i<3;i++)
            {
                float a=Rand()*Tau;
                var r=d*C(a)+w*S(a);
                var l=Vector3.Cross(Y,r)*(.018f*k);
                var root=at+r*(k*(.14f+.101f*Rand()))+Y*.004f;
                var fold=root+r*(.053f*k)+Y*(.018f*k);
                var tip=root+r*(.128f*k)+Y*(.004f*k);
                Face(root-l*.10f,fold-l,fold+l,root+l*.10f,i==1?Leaf:Clay);
                Face(fold-l,tip-l*.04f,tip+l*.04f,fold+l,i==1?Bud:Cane);
            }
        }
    }
    void DoorEdge()
    {
        var z=new Vector3(.0347f,0,.9994f).normalized;
        var x=Vector3.Cross(Y,z);
        var p=new Vector3(-5.176f,1.112f,-93.263f);
        // Return the blue-grey arch moulding into stone footings outside the opening.
        for(int side=-1;side<=1;side+=2)
        {
            var v=x*side;
            for(int j=0;j<5;j++)
            {
                var start=p+v*(.605f+j*.552f);
                Bar(start+.048f*Y-z*.064f,start+v*.544f+.048f*Y-z*.064f,z,.127f,.249f,j%2==0?Slate:Wet);
            }
            Bar(p+v*.606f+Y*.119f-z*.063f,p+v*3.36f+Y*.119f-z*.063f,z,.028f,.269f,Ash);
            Bar(p+v*.576f+Y*.027f,p+v*.776f+Y*.027f,z,.091f,.192f,Slate);
        }
    }


    internal G04Carving Gate()
    {
        var m=Begin();
        var o=m.origin=new Vector3(-5.148f,2.49f,-93.190f);
        Vector3 normal=new Vector3(.0636f,0,.99798f).normalized;
        Vector3 axis=Vector3.Cross(Y,normal);
        // Match the non-circular masonry arch. It has straight legs and a
        // short flat at each spring, so a complete torus would cross the path.
        Vector2[] half={new Vector2(.594f,-1.49f),new Vector2(.535f,-1.206f),
            new Vector2(.876f,-1.054f),new Vector2(1.18f,-.779f),new Vector2(1.38f,-.428f),
            new Vector2(1.453f,-.05f),new Vector2(1.453f,.05f),new Vector2(1.38f,.428f),
            new Vector2(1.18f,.779f),new Vector2(.876f,1.054f),new Vector2(.49f,1.224f),new Vector2(0,1.29f)};
        var arch=new Vector3[half.Length*2-1];
        for(int i=0;i<half.Length;i++)
        {
            arch[i]=o+axis*half[i].x+Y*half[i].y;
            arch[arch.Length-1-i]=o-axis*half[i].x+Y*half[i].y;
        }
        Vector3 Rim(float t)=>Between(arch,t);
        int n=arch.Length-1;
        m.Course(Rim,normal,.968f,1.062f,.017f,-.155f,n,Slate,-1,true);
        m.Course(Rim,normal,.976f,1.038f,.039f,.015f,n,Ash,Stone,true);
        m.Course(Rim,normal,1.041f,1.068f,.058f,-.04f,n,Pale,-1,true);
        m.Course(Rim,normal,.969f,.982f,.049f,.033f,n,Wet,-1,true);
        for(int j=1;j<n;j++)
        {
            Vector3 edge=arch[j]-o;
            m.Bar(o+edge*.982f+normal*.04f,o+edge*1.04f+normal*.04f,normal,.009f,.008f,Wet,false);
        }
        m.DoorEdge();
        return m;
    }

    // Front and rear rows follow the original eight capsule axes, including
    // the splay at the turn nearest the gate.
    internal static readonly Vector3[] Piers={
        new Vector3(-7.395f,1.1895f,-.948f), new Vector3(-6.478f,1.2f,1.116f),
        new Vector3(-5.13f,1.2f,3.489f), new Vector3(-3.716f,1.2f,5.731f),
        new Vector3(-8.873f,1.1895f,-.948f), new Vector3(-8.055626f,.906f,1.71861f),
        new Vector3(-6.646626f,.831f,3.81361f),new Vector3(-5.002f,.943f,6.11361f)
    };

    void Turn(Vector3 a,Vector3 b,float ra,float rb,int tile,int count)
    {
        var dir=(b-a).normalized;
        var radial=Vector3.Cross(dir,Math.Abs(dir.x)>.9f?Z:X).normalized;
        var right=Vector3.Cross(dir,radial);
        var prev=radial;
        for(int i=1;i<=count;i++)
        {
            var next=radial*C(Tau*i/count)+right*S(Tau*i/count);
            Face(a+prev*ra,a+next*ra,b+next*rb,b+prev*rb,tile);
            prev=next;
        }
    }
    internal G04Carving Walk()
    {
        var m=Begin();
        m.Pavement();
        Vector3 Base(int i)=>Piers[i]-Y*Piers[i].y;
        for(int i=0;i<Piers.Length;i++)
        {
            var p=Base(i);
            float top=2.38f;
            void Lathe(float a,float b,float r,float s,int tile)
                =>m.Turn(p+Y*a,p+Y*b,r,s,tile,16);
            Lathe(-.18f,.137f,.148f,.148f,Slate);
            Lathe(.137f,.168f,.148f,.129f,Stone);
            Lathe(.168f,.193f,.129f,.146f,Ash);
            Lathe(.193f,.235f,.146f,.146f,Stone);
            Lathe(.235f,.267f,.146f,.115f,Pale);
            Lathe(.267f,.292f,.115f,.111f,Slate);
            Lathe(.292f,.321f,.111f,.101f,Ink);
            Lathe(.321f,top,.101f,.09f,Wood);
            Lathe(2.035f,2.048f,.092f,.101f,Ink);
            Lathe(2.048f,2.083f,.101f,.099f,Russet);
            Lathe(2.083f,2.106f,.099f,.11f,Ink);
            Lathe(2.106f,2.192f,.11f,.116f,Wood);
            m.Bar(p+Y*2.218f-X*.152f,p+Y*2.218f+X*.152f,Z,.078f,.285f,Russet);
            m.Bar(p+Y*2.267f-X*.181f,p+Y*2.267f+X*.181f,Z,.045f,.313f,Ink);
        }
        void Bay(int a,int b,bool longSide)
        {
            var p=Base(a);var q=Base(b);
            Vector3 d=(q-p).normalized,normal=Vector3.Cross(d,Y);
            void Rail(float y,float width,float depth,int tile)
                =>m.Bar(p+Y*y,q+Y*y,normal,width,depth,tile);
            if(!longSide)
            {
                Rail(2.166f,.099f,.11f,Wood);
                Rail(2.111f,.017f,.119f,Ink);
                return;
            }
            Rail(2.344f,.151f,.15f,Wood);
            Rail(2.259f,.036f,.157f,Ink);

            Rail(2.142f,.045f,.092f,Russet);
            Rail(2.113f,.018f,.089f,Ink);
            int cells=(int)Math.Round((q-p).magnitude/.31f);
            for (int j=1;j<cells;j++)
            {
                var t=p+(q-p)*((float)j/cells);
                m.Bar(t+Y*2.163f,t+Y*2.246f,normal,.028f,.047f,Wood);
                m.Bar(t+Y*2.164f+d*.057f,t+Y*2.246f+d*.057f,normal,.022f,.044f,Wood);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector3 from=sign<0?q:p;
                Vector3 J(float u,float y)=>from+d*(u*sign)+Y*y;
                m.Bar(J(.079f,1.874f),J(.365f,2.114f),normal,.042f,.076f,Wood);
                m.Bar(J(.09f,1.977f),J(.255f,2.114f),normal,.023f,.05f,Russet);
                m.Bar(J(.085f,2.014f),J(.248f,2.014f),normal,.029f,.055f,Ink);
                m.Bar(J(.246f,2.009f),J(.246f,2.115f),normal,.025f,.055f,Ink);
            }
        }
        for(int i=0;i<4;i++)
        {
            Bay(i,i+4,false);
            if(i<3){Bay(i,i+1,true);Bay(i+4,i+5,true);}
        }
        return m;
    }

    // The bole bends away from the eye and carries separate layered sprays.
    // The edge facing the opening is sparse, leaving the puzzle axis readable.
    internal G04Carving PineTree()
    {
        var m=Begin();
        Vector3 root=new Vector3(-7.51f,.9f,-91.33f);
        Vector3[] path={root-Y*.07f,root+Y*.29f,root+Y*.77f+.16f*X+.07f*Z,
            root+Y*1.27f-.21f*X+.04f*Z,root+Y*1.68f-.37f*X-.13f*Z,
            root+Y*2.18f-.23f*X-.22f*Z,root+Y*2.44f+.11f*X-.18f*Z,
            root+Y*2.99f+.27f*X-.09f*Z,root+Y*3.32f+.18f*X+.11f*Z,
            root+Y*3.53f+.55f*X+.14f*Z};
        uint seed=54167;
        float Unit(){seed=unchecked(seed*1664525u+1013904223u);return (seed>>8)*(1f/16777216f);}
        void Limb(Vector3 a, Vector3 b, float ra, float rb,int sides=6)
        {
            var axis=(b-a).normalized;
            m.Turn(a-axis*ra*.53f,b+axis*rb*.55f,ra,rb,Ink,sides);
        }
        for(int i=1;i<path.Length;i++)
            Limb(path[i-1],path[i],.16f-i*.014f,.147f-i*.014f,10);
        for(int i=0;i<6;i++)
            Limb(path[1]-Y*.13f,root-Y*.027f+(X*C(i*1.04f)+Z*S(i*1.04f))*.39f,.075f,.021f);
        void Tuft(Vector3 at,float sz)
        {
            for(int j=0;j<10;j++)
            {
                float a=Unit()*Tau;
                Vector3 d=X*C(a)+Z*S(a),tangent=Vector3.Cross(d,Y);
                Vector3 basePoint=at+d*(.22f*Unit()*sz);
                Vector3 tip=basePoint+(d*(.39f+.61f*Unit())+Y*(.19f+.5f*Unit()))*sz;
                Vector3 ridge=basePoint+(tip-basePoint)*.56f;
                Vector3 span=(tangent+Y*(.8f*Unit()-.4f))*sz*(.07f+.19f*Unit());
                int tile=j%4==0?Leaf:Pine;
                m.Face(basePoint,ridge+span,tip,ridge-span,tile);
                m.Face(basePoint,ridge-span,tip,ridge+span,tile);
            }
        }
        void Branch(int index,float length,float angle,float rise)
        {
            var a=path[index];var d=X*C(angle)+Z*S(angle);
            var b=a+d*length*.48f+Y*rise*.35f;
            var tip=a+d*length+Y*rise;
            Limb(a,b,.066f,.039f);Limb(b,tip,.04f,.014f);
            for(int k=0;k<7;k++)
            {
                float u=.17f+.83f*(k/6f);
                Vector3 start=b+(tip-b)*u;
                Vector3 side=Vector3.Cross(d,Y)*((k%2==0?1:-1)*(.13f+Unit()*.43f));
                Vector3 end=start+side+Y*(.11f+.25f*Unit());
                Limb(start,end,.016f,.005f,4);
                Tuft(end,.35f+.19f*Unit());
                Tuft(end+side*.35f+Y*.09f,.28f+.08f*Unit());
            }
        }
        Branch(2,.83f,2.54f,.14f);Branch(3,.88f,-.84f,.28f);
        Branch(4,.76f,1.4f,.27f);Branch(5,.86f,-2.3f,.29f);
        Branch(6,1.38f,.18f,.42f);Branch(7,.93f,2.79f,.34f);
        Branch(8,1.12f,-.63f,.28f);Branch(9,.63f,1.98f,.28f);
        return m;
    }
    internal G04Carving Plants()
    {
        var m=Begin();
        // Three unequal sprays behind the rear line. Their parallax differs
        // from both the flush lattice and the pillars. Keep the path open.
        uint seed=817;
        float Rand(){seed=unchecked(seed*1664525u+1013904223u);return (seed>>8)*(1f/16777216f);}
        void BambooLeaf(Vector3 start,Vector3 end,float width,int tile,float rise)
        {
            Vector3 along=end-start;
            Vector3 wing=Vector3.Cross(Out,along).normalized*width;
            var bend=Y*rise+Out*(width*.75f);
            // Roll the blade about the stalk; the silhouette tapers at both ends.
            var a=start+along*.30f+bend*.83f;
            var b=start+along*.64f+bend*.94f;
            var left=a+wing*.94f;var right=a-wing*.94f;
            var twist=(wing+Out*(width*.38f))*.73f;
            var heel=wing*.09f;
            m.Face(start+heel,left,right,start-heel,tile);
            m.Face(start-heel,right,left,start+heel,tile);
            m.Face(left,b+twist,b-twist,right,tile);
            m.Face(right,b-twist,b+twist,left,tile);
            var endEdge=wing*.041f;
            m.Face(b+twist,end+endEdge,end-endEdge,b-twist,tile);
            m.Face(b-twist,end-endEdge,end+endEdge,b+twist,tile);
        }
        void Blade(Vector3 a,Vector3 tip,float width,int tile)
        {
            BambooLeaf(a,tip,width*(.46f+.29f*Rand()),tile,.009f+.017f*Rand());
        }
        void Spray(float u,float depth,float height,int stems)
        {
            for(int i=0;i<stems;i++)
            {
                Vector3 foot=Along*(u+Rand()*.36f)+Out*(depth-.24f*Rand())-Y*.08f;
                Vector3 tilt=Along*(Rand()-.55f)*.71f+Out*(Rand()-.5f)*.26f;
                float h=height*(.72f+.45f*Rand());
                Vector3 Stalk(float t)=>foot+Y*(h*t)+tilt*(t*t);
                m.Turn(foot,Stalk(.53f),.017f,.012f,Cane,6);
                m.Turn(Stalk(.53f),Stalk(1),.012f,.006f,Cane,6);
                for (int k=0;k<6;k++)
                {
                    float t=.24f+k*.142f;
                    Vector3 p=Stalk(t);
                    m.Turn(p-Y*.007f,p+Y*.009f,.018f-t*.008f,.019f-t*.008f,Pine,6);
                    if(k<2)continue;
                    Vector3 step=Along*((k+i)%2==0?1:-1)*(.25f+Rand()*.27f)+Out*(Rand()-.5f)*.53f;
                    var end=p+step+Y*(.11f+.17f*Rand());
                    m.Turn(p,end,.005f,.002f,Pine,4);
                    for(int n=0;n<8;n++)
                    {
                        float f=.20f+.8f*n/7;
                        var l=p+(end-p)*f;
                        var tip=l+step*(.21f+Rand()*.41f)+Y*(.25f*Rand()-.16f*f-.06f)+Out*(.32f*Rand()-.16f);
                        Blade(l,tip,.017f+Rand()*.018f,Rand()>.78f?Bud:(n%3==0?Pine:Leaf));
                    }
                }
            }
        }
        // Between plaster and gallery. Stems enter from below the sill,
        // branch across the light part of the rear wall and bend back out.
        void Fan(float u,float depth,float reach,float h)
        {
            Vector3 foot=Along*u+Out*depth-Y*.086f;
            Vector3 Stem(float t)=>foot+Along*(reach*t*(.42f+.58f*t))+Y*(h*t)+Out*(.045f*S(t*3.14f));
            for(int k=0;k<7;k++)
            {
                var a=Stem(k/7f);var b=Stem((k+1)/7f);
                m.Turn(a,b,.016f-.0015f*k,.0145f-.0015f*k,k<2?Pine:Cane,7);
                m.Turn(b-Y*.013f,b+Y*.004f,.02f-.0015f*k,.017f-.0015f*k,Pine,7);
                if(k<3) continue;
                float sign=k%2==0?-1:1;
                Vector3 tip=b+Along*(sign*(.24f+.18f*Rand()))+Y*(.065f+.12f*Rand())+Out*(Rand()-.5f)*.17f;
                m.Turn(b,tip,.006f,.0016f,Pine,5);
                for(int j=0;j<7;j++)
                {
                    float t=.11f+.14f*j;
                    Vector3 start=b+(tip-b)*t;
                    var end=start+Along*(sign*(.109f+.14f*Rand()))+Y*((j%2==0?.067f:-.087f)-.108f*t+.042f*S(1.4f*k+3*j))+Out*(.18f*Rand()-.05f);
                    float w=.012f+.009f*Rand();
                    int shade=Rand()<.22f?Bud:(j%3==0?Pine:Leaf);
                    BambooLeaf(start,end,w,shade,.019f+.013f*S(k+j));
                }
            }
        }
        Fan(-4.89f,-3.92f,-.65f,1.76f);
        Fan(-4.79f,-3.99f,-.27f,2.05f);
        Fan(-2.83f,-3.85f,.75f,1.63f);
        Fan(.79f,-3.93f,.37f,1.93f);
        Fan(.82f,-4.1f,-.28f,1.29f);
        Spray(-6.11f,-6.98f,2.1f,3);
        Spray(-3.67f,-7.82f,1.88f,4);
        Spray(-.43f,-8.12f,2.38f,3);
        return m;
    }
}







