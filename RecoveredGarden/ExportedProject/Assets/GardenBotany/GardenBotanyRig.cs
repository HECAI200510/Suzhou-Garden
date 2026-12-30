using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Separate beds for both eras. All distances in metres in the recovered level0 scene.
// Original renderer slots are restored on disable. No changes to colliders or saves.
[DefaultExecutionOrder(850)]
public sealed class GardenBotanyRig : MonoBehaviour
{
    const string RootName = "Garden | Seasonal planting";
    static readonly int TurfID=Shader.PropertyToID("_GardenTurfSeason");
    static readonly int MapID=Shader.PropertyToID("_GardenHabitat09");
    static readonly int PatchID=Shader.PropertyToID("_GardenPatch09");
    static readonly int ReadyID=Shader.PropertyToID("_GardenHabitatReady09");
    GardenHabitat09 field;
    Texture2D habitat,patch;
    Transform dormant;
    Transform court02;
    MeshCollider island;
    bool tablePaving;
    Material shore;
    readonly List<MeshRenderer> shoreFaces=new List<MeshRenderer>(5);
    readonly List<Material> shoreOriginal=new List<Material>(5);
    Renderer screenCorners;
    readonly List<MeshRenderer> willows=new List<MeshRenderer>(2);
    readonly List<Material[]> originalWillow=new List<Material[]>(2);
    Material[] willow;
    MeshRenderer titleTree,elm,amber;
    MeshRenderer verge;
    Material[] elmOriginal,amberOriginal,elmLake,amberLake;
    bool titleTrim;
    bool buildingDry,dormantBuilt,failed;
    readonly Collider[] blockers=new Collider[16];
    public int RejectedRoots { get; private set; }
    public int DryTufts { get; private set; }
    bool turf;
    Material canopy;
    bool built;
    readonly List<Mesh> owned = new List<Mesh>();
    readonly List<Wet> blooms = new List<Wet>();
    float lastStep=1f;
    Transform garden;
    struct Wet { public Transform at; public Vector3 probe; public float minY; }
    readonly RaycastHit[] hits = new RaycastHit[24];
    bool low;
    public int Triangles { get; private set; }
    public int RootedClumps { get; private set; }
    public int LotusBeds => blooms.Count;
    public int OpenBeds { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnLoad;
        SceneManager.sceneLoaded += OnLoad;
    }
    static void OnLoad(Scene scene, LoadSceneMode mode)
    {
        if (scene.path=="Assets/Scenes/level0.unity") Attach(scene);
    }
    public static GardenBotanyRig Attach(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        foreach(var top in scene.GetRootGameObjects())
            if (top.name==RootName && top.TryGetComponent<GardenBotanyRig>(out var rig)) return rig;
        GameObject host=new GameObject(RootName);
        // Only edit-mode previews must stay out of the saved scene. At run
        // time the scene owns the rig, all descendants and the render callback.
        if(!Application.isPlaying)host.hideFlags=HideFlags.DontSave;
        SceneManager.MoveGameObjectToScene(host,scene);
        return host.AddComponent<GardenBotanyRig>();
    }
    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering+=BeforeView;
        if(willow!=null)SetWillow(true);
        SetShore(true);
        SetLake(true);
    }
    static MeshRenderer TreeAt(Transform row,string path,Vector3 foot)
    {
        var tr=row?row.Find(path):null;
        if(!tr || (tr.position-foot).sqrMagnitude>.01f ||
            !tr.TryGetComponent<MeshRenderer>(out var r) || !r.enabled ||
            !r.gameObject.activeInHierarchy || r.forceRenderingOff)return null;
        return r;
    }
    void InspectLake(Transform east,Transform west)
    {
        titleTree=TreeAt(west,"SM_tree_fareast_02 (3)",new Vector3(-3,-2.32f,8.26f));
        elm=TreeAt(east,"SM_tree_fareast_01 (5)",new Vector3(9.101f,1.009f,-46.167f));
        amber=TreeAt(west,"SM_tree_large_fareast_01 (6)",new Vector3(-14.911f,-.4f,-43.915f));
        if(!elm || !amber)return;
        elmOriginal=elm.sharedMaterials;
        amberOriginal=amber.sharedMaterials;
        if(elmOriginal.Length!=2 || amberOriginal.Length!=2 || !elmOriginal[0] ||
           !amberOriginal[0] || !amberOriginal[1] || elmOriginal[0].name!="M_tree_base" ||
           amberOriginal[0].name!="M_tree_base 1" || amberOriginal[1].name!="M_leaves_standard 3" ||
           !amberOriginal[1].HasProperty("_AlphaClipThreshold"))return;
        // Share the old walnut-coloured bark. Keep the existing alpha-test
        // pass and wind keywords, change only this crown's edge and pigment.
        elmLake=new[]{amberOriginal[0],elmOriginal[1]};
        var leaf=new Material(amberOriginal[1]){hideFlags=HideFlags.DontSave,name="G09 | amber lake"};
        // Trim the dark fringe of the albedo atlas without introducing
        // another layer of shadowed cards in the amber patch.
        leaf.SetFloat("_AlphaClipThreshold",.415f);
        leaf.SetColor("_Color",new Color(.99f,.804f,.655f,1));
        amberLake=new[]{amberOriginal[0],leaf};
        SetLake(true);
        #if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("Garden | G09 lake forks, title tree "+(titleTree!=null));
        #endif
    }
    void SetLake(bool active)
    {
        if(elmLake==null)return;
        if(elm)elm.sharedMaterials=active?elmLake:elmOriginal;
        if(amber)amber.sharedMaterials=active?amberLake:amberOriginal;
    }
    void TrimTitle(bool cut)
    {
        if(verge && verge.enabled!=cut)verge.enabled=cut;
        if(!titleTree || titleTrim==cut)return;
        // Keep the canopy shadow at the gate. The first garden camera,
        // including continue-from-save, always sees the original canopy.
        if(titleTree.shadowCastingMode==(cut?ShadowCastingMode.On:ShadowCastingMode.ShadowsOnly))
            titleTree.shadowCastingMode=cut?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.On;
        else if(cut)return;
        titleTrim=cut;
    }
    // These original, batched rocks have the same gray vein texture
    // as the summit. The shared limestone material supplies a continuous
    // world projection without touching the mesh, colliders or G05 water.
    void InspectShore(Transform stones,G07Backdrop backdrop)
    {
        if(!stones || !backdrop || !backdrop.isActiveAndEnabled)return;
        var mat=backdrop.limestone;
        if(!mat || !mat.shader || !mat.shader.isSupported || !mat.HasProperty("_BaseMap"))return;
        var gray=mat.GetTexture("_BaseMap");
        if(!gray)return;
        void Keep(string path)
        {
            var t=stones.Find(path);
            if(!t || !t.TryGetComponent<MeshRenderer>(out var r) || r.forceRenderingOff)return;
            var src=r.sharedMaterial;
            if(!src || src.name!="Stone_Vein_Gray" || !src.HasProperty("_BaseMap") ||
               src.GetTexture("_BaseMap")!=gray)return;
            shoreFaces.Add(r);
            shoreOriginal.Add(src);
        }
        Keep("石头堆 (40)/Mesh6878");
        Keep("石头堆 (11)/Mesh6878 (7)");
        Keep("石头堆 (27)/Mesh6878");
        Keep("石头堆 (29)/Mesh6878");
        // The E-F puzzle plates and the controller are separate objects.
        Keep("石头堆 (37)/Mesh6878");
        shore=mat;
        SetShore(true);
        #if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("Garden | G09 projected rocks "+shoreFaces.Count);
        #endif
    }
    void SetShore(bool active)
    {
        if(!shore)return;
        for(int j=0;j<shoreFaces.Count;j++)
        {
            var r=shoreFaces[j];
            if(r && r.sharedMaterial==(active?shoreOriginal[j]:shore))
                r.sharedMaterial=active?shore:shoreOriginal[j];
        }
    }
    // Only the original C court willow and its repaired twin have this three-slot mesh.
    // The recovered trunk, tips and leaves shared a single yellow-green leaf texture.
    void InspectWillow(GameObject top)
    {
        void Pick(string path)
        {
            var part=top.transform.Find(path);
            if(!part || !part.TryGetComponent<MeshRenderer>(out var r))return;
            var slots=r.sharedMaterials;
            if(slots.Length!=3 || !slots[0] || !slots[1] || !slots[2] ||
               slots[0].name!="杆" || slots[1].name!="梢" || slots[2].name!="叶3")return;
            if(willow==null)
            {
                var bark=Resources.Load<Shader>("GardenBotany/Willow09");
                if(!bark || !bark.isSupported)return;
                willow=new[]{new Material(bark){hideFlags=HideFlags.DontSave,name="G09 | willow bark"},
                    WillowTint(slots[1],.53f,.57f,.65f),WillowTint(slots[2],.52f,.73f,.87f)};
            }
            willows.Add(r);
            originalWillow.Add(slots);
            r.sharedMaterials=willow;
        }
        Pick("垂柳2_SU2017/VRayProxy_K垂柳B/多边形");
        Pick("xiufu/VRayProxy_K垂柳B/多边形");
        if(willows.Count>0)Debug.Log("Garden | G09 willow renderers "+willows.Count);
    }
    static Material WillowTint(Material source,float red,float green,float blue)
    {
        var copy=new Material(source){hideFlags=HideFlags.DontSave,name="G09 | "+source.name};
        var tint=new Color(red,green,blue,source.GetColor("_BaseColor").a);
        copy.SetColor("_BaseColor",tint);
        copy.SetColor("_Color",tint);
        copy.SetFloat("_Smoothness",.14f);
        return copy;
    }
    void SetWillow(bool on)
    {
        for(int j=0;j<willows.Count;j++)
            if(willows[j])willows[j].sharedMaterials=on?willow:originalWillow[j];
    }
    static bool AtTitle(Vector3 p)=>!GardenUiInput.Playing &&
        (p-new Vector3(.26f,3.252f,16.3f)).sqrMagnitude<.01f;
    #if UNITY_EDITOR
    int winterFrames;
    double winterPeak,winterTotal;
    bool reportedPlaying,reportedTitle;
    void ReportView(Vector3 p)
    {
        if(!Application.isBatchMode)return;
        bool title=AtTitle(p);
        if(title?reportedTitle:(!GardenUiInput.Playing || reportedPlaying))return;
        if(title)reportedTitle=true;else reportedPlaying=true;
        int live=0,mask=0;
        foreach(var part in borders)if(part.view && part.view.gameObject.activeInHierarchy)
        {
            live++;
            if(part.view.enabled)mask|=1<<(part.view.name[0]-'A');
        }
        Debug.Log("Garden | G09 first draw "+(title?"title":"play")+" eye="+p+
            " ready="+(turf?built:dormantBuilt)+" tufts="+(turf?shoots:DryTufts)+
            " beds="+live+" mask="+mask.ToString("X")+" verge="+(verge && verge.enabled)+
            " winter frames="+winterFrames+" peak ms="+winterPeak.ToString("F2")+" total ms="+winterTotal.ToString("F2"));
    }
    #endif
    Camera boatView;
    bool IsBoatView(Camera eye)
    {
        // During the crossing the main camera is inactive. The seat's camera
        // is untagged. Bind once by the actual carrier, never by a name alone.
        if(!boatView && GardenUiInput.HasOwner)
        {
            var boat=eye.GetComponentInParent<BoatTimelineInteract>();
            if(boat && boat.boatFPCamera==eye)boatView=eye;
        }
        return eye==boatView;
    }
    void BeforeView(ScriptableRenderContext context,Camera eye)
    {
        // Also catches single-camera render requests and multi-shot captures
        // in the same frame. Reflection cameras never own the distance budget.
        if(eye && eye.cameraType==CameraType.Game && (eye.CompareTag("MainCamera") || IsBoatView(eye)))
        {
            var p=eye.transform.position;
            TrimTitle(AtTitle(p));
            CullBorders(p);
            #if UNITY_EDITOR
            ReportView(p);
            #endif
        }
    }
    // The save has already restored the lake and repair colliders. Keep the
    // entrance pose until the first complete summer mesh can be displayed.
    internal bool HoldTitleForGarden
    {
        get
        {
            if(built || failed || !isActiveAndEnabled || !Application.isPlaying ||
                GardenUiInput.Playing || !GardenJournal.Instance || !GardenJournal.Instance.IsResuming)
                return false;
            var eye=Camera.main;
            return eye && AtTitle(eye.transform.position);
        }
    }
    void LateUpdate(){Refresh();}
    public void Refresh()
    {
        var time=TimeManager.Instance;
        if(time)
        {
            bool green=time.CurrentState==TimeManager.TimeState.Prosperity;
            bool covered=green && Application.isPlaying && time.IsSwitching && time.fadePanel &&
                time.fadePanel.isActiveAndEnabled && time.fadePanel.alpha>.52f;
            if(green && !built && !time.IsSwitching && HoldTitleForGarden)covered=true;
            // The winter borders are behind the closed entrance. Only defer
            // them at the title pose. A quick start or load drains them now.
            if(!green && !dormantBuilt && !garden && Application.isPlaying && !time.IsSwitching && !GardenUiInput.Playing)
            {
                var eye=Camera.main;
                covered=eye && AtTitle(eye.transform.position);
            }
            #if UNITY_EDITOR
            if(!green && !dormantBuilt && Application.isBatchMode)
            {
                long begin=System.Diagnostics.Stopwatch.GetTimestamp();
                SetSeason(false,covered);
                double ms=(System.Diagnostics.Stopwatch.GetTimestamp()-begin)*1000d/System.Diagnostics.Stopwatch.Frequency;
                winterFrames++;
                winterPeak=System.Math.Max(winterPeak,ms);
                winterTotal+=ms;
                return;
            }
            #endif
            SetSeason(green,covered);
        }
    }
    // Explicit preview hook for an editor camera. Does not change the era of the scene.
    public void SetSeason(bool green)=>SetSeason(green,false);
    void SetSeason(bool green,bool covered)
    {
        if(!habitat)
        {
            field=new GardenHabitat09();
            habitat=field.Upload();
            patch=GardenHabitat09.PatchTile();
            Transform stones=null,east=null,west=null;
            G07Backdrop backdrop=null;
            foreach(var root in gameObject.scene.GetRootGameObjects())
            {
                string label=root.name;
                if(label=="tree")east=root.transform;
                if(label=="tree (1)")west=root.transform;
                if(label=="新场景")stones=root.transform.Find("地形/地形+石头+假山/石头");
                if(label=="C0_G07")backdrop=root.GetComponent<G07Backdrop>();
                if(label=="C0_G02")court02=root.transform;
                if(label=="LakeWindow_Terrain")island=root.GetComponent<MeshCollider>();
                if(label=="C0_G04" && root.activeInHierarchy)
                    foreach(Transform piece in root.transform)
                        if(piece.name=="东廊 / 砌石与树脚" && piece.gameObject.activeInHierarchy)tablePaving=true;
                if(label.StartsWith("C区",System.StringComparison.Ordinal))InspectWillow(root);
            }
            InspectShore(stones,backdrop);
            InspectLake(east,west);
            low=Application.isMobilePlatform || SystemInfo.graphicsMemorySize<2200 || QualitySettings.GetQualityLevel()==0;
            #if UNITY_EDITOR
            // C0_LITE is set before play mode. The capture rig applies quality
            // later than the first vegetation build on some editor reloads.
            if(Application.isBatchMode && System.Environment.GetEnvironmentVariable("C0_LITE")=="1")low=true;
            #endif
        }
        if(!mapBound)
        {
            Shader.SetGlobalTexture(MapID,habitat);
            Shader.SetGlobalTexture(PatchID,patch);
            Shader.SetGlobalFloat(ReadyID,1f);
            Shader.SetGlobalFloat(TurfID,green?1f:0f);
            mapBound=true;
        }
        if(turf!=green)
        {
            turf=green;
            Shader.SetGlobalFloat(TurfID,green?1f:0f);
        }
        if(failed)return;
        if(!canopy)
        {
            var shader=Resources.Load<Shader>("GardenBotany/JadeLeaves");
            if (!shader || !shader.isSupported) {failed=true;Debug.LogWarning("Garden | foliage shader unavailable");return;}
            canopy=new Material(shader){hideFlags=HideFlags.DontSave,name="Jade | leaf, calyx and water",
                enableInstancing=SystemInfo.supportsInstancing};
        }
        if(!dormantBuilt && (!green || buildingDry))
        {
            if(!dormant)
            {
                dormant=Child("Winter stubble",transform);
                dormant.gameObject.SetActive(false);
            }
            // Never let a green restore consume the unfinished winter job.
            if(!BuildBeds(true,covered))return;
            dormantBuilt=true;
            if(built)field=null;
            groundCache.Clear();
            Debug.Log("Garden | G09 stubble "+DryTufts+" | total triangles "+Triangles);
        }
        if (!green)
        {
            if (garden && garden.gameObject.activeSelf) garden.gameObject.SetActive(false);
            if(!dormant.gameObject.activeSelf){dormant.gameObject.SetActive(true); nextCull=0;}
            OpenBeds=0;
            return;
        }
        if(dormant && dormant.gameObject.activeSelf)dormant.gameObject.SetActive(false);
        if (!built)
        {
            if(!CompleteGarden(covered && dormant))return;
        }
        if (!garden) return;
        int open=0;
        // G05 only tilts the rendered lake at the join. Set the visible
        // sheet's slope about each pad bed; visibility still uses gameplay depth.
        float halfStep=0;
        if(blooms.Count!=0)
        {
            float front=GardenLakeSurface.Depth(new Vector3(-4,0,-17));
            float back=GardenLakeSurface.Depth(new Vector3(-4,0,-54));
            float delta=.5f*(back-front);
            if(Mathf.Abs(delta)<.16f)halfStep=delta;
        }
        bool tilt=Mathf.Abs(lastStep-halfStep)>.00002f;
        Quaternion nearPitch=default,farPitch=default;
        if(tilt)
        {
            lastStep=halfStep;
            nearPitch=Quaternion.Euler(halfStep*Mathf.Rad2Deg/32.20f,0,0);
            farPitch=Quaternion.Euler(halfStep*Mathf.Rad2Deg/61.90f,0,0);
        }
        foreach(var b in blooms)
        {
            // The old and restored lakes have separate live colliders and different elevations.
            // Depth at world y=0 is the current surface height, not the eventual repaired level.
            float h=GardenLakeSurface.Depth(b.probe);
            bool show=h>b.minY && h<1.25f;
            bool near=b.probe.z>=-42.04f;
            if(tilt)b.at.localRotation=near?nearPitch:farPitch;
            if (show)
            {
                var p=b.probe;
                float along=near?(-p.z-9.84f)/32.20f:-(103.94f+p.z)/61.90f;
                p.y=h+halfStep*along;
                if ((b.at.position-p).sqrMagnitude>.00000001f) b.at.position=p;
                open++;
            }
            if (b.at.gameObject.activeSelf!=show) b.at.gameObject.SetActive(show);
        }
        OpenBeds=open;
        if (!garden.gameObject.activeSelf) {garden.gameObject.SetActive(true);nextCull=0;}
    }
    // Experiment only. Restore the repairs first, then prepare a hidden
    // garden without publishing the time change or replacing the dry border.
    // Only winter owns meshes before the first pre-Apply slice. Never discard
    // existing world scenery or reuse a partially written plant on error.
    int winterMeshes,winterBorders,winterFaces,winterRejected,savedPlantSeed;
    void RevertPreparation()
    {
        EndGrow();
        if(garden){
            garden.SetParent(null,false);
            Free(garden.gameObject);
            garden=null;
        }
        for(int i=owned.Count-1;i>=winterMeshes;i--)Free(owned[i]);
        owned.RemoveRange(winterMeshes,owned.Count-winterMeshes);
        borders.RemoveRange(winterBorders,borders.Count-winterBorders);
        blooms.Clear();
        screenCorners=null;
        groundCache.Clear();
        RootedClumps=shoots=OpenBeds=0;
        Triangles=winterFaces;
        RejectedRoots=winterRejected;
        seed=savedPlantSeed;
        lastTitleWork=0;
        preparingTable=false;fallenTile=null;
    }
    bool beforeApply;
    // 兴盛存档的植被分批准备，维持标题页遮盖。最后一批和正式显景挤到同一帧，会让第一次移动前出现停顿。
    internal bool PrepareBeforeApply()
    {
        if(!HoldTitleForGarden || !dormantBuilt || !dormant || !canopy)return false;
        if(!garden){
            winterMeshes=owned.Count;
            winterBorders=borders.Count;
            winterFaces=Triangles;
            winterRejected=RejectedRoots;
            savedPlantSeed=seed;
        }
        beforeApply=true;
        try{
            bool done=CompleteGarden(true);
            if(done || growing.Current==1){groundCache.Clear();return false;}
            return true;
        }
        catch(System.Exception e)
        {
            RevertPreparation();
            Debug.LogWarning("Garden | prewarm skipped, retry on entry | "+e.GetType().Name);
            return false;
        }
        finally{beforeApply=false;}
    }
    bool CompleteGarden(bool slice)
    {
            if(!garden)
            {
                garden=Child("Understorey",transform);
                garden.gameObject.SetActive(false);
            }
            if(!BuildBeds(false,slice))return false;
            built=true;
            if(dormant)field=null;
            groundCache.Clear();
            Debug.Log("Garden | botany | "+(low?"compact":"detailed")+" | clumps "+RootedClumps+" | beds "+LotusBeds+" | meadow tufts "+shoots+" | triangles "+Triangles);
        return true;
    }
    GardenFronds workspace;
    IEnumerator<byte> growing;
    IEnumerable<byte> Grow(bool dry)
    {
        buildingDry=dry;
        workspace=new GardenFronds(low,dry);
        if(dry)
        {
            var margin=workspace.Begin(6128,"A | outer verge");
            margin.Verge(GardenHabitat09.Verge);
            AddMesh(margin.Name,margin,Vector3.zero,false);
            yield return 0;
        }
        if(elmLake!=null)
        {
            var twigs=workspace.Begin(9184,"D | lake forks");
            twigs.LakeForks(dry);
            AddMesh(twigs.Name,twigs,Vector3.zero,false);
            yield return 0;
        }
        if(!dry){
            foreach(var step in Plant())yield return step;
            if(beforeApply){
                // Two zone beginnings and twelve original drift seeds precede C.
                borderSeed=73921+14;
                foreach(var step in RearBeds())yield return step;
                int previousCount=shoots,previousRejected=RejectedRoots;
                preparingTable=true;
                borderSeed=73928;
                foreach(var step in TableBeds())yield return step;
                preparingTable=false;
                yield return 1;
                if(fallenTile && fallenTile.enabled && fallenTile.gameObject.activeInHierarchy){
                    // If the obstacle survived a repair, repeat B using live physics.
                    grass=null;shoots=previousCount;RejectedRoots=previousRejected;
                    borderSeed=73928;
                    foreach(var step in TableBeds())yield return step;
                }
                fallenTile=null;
                Border(null);
                borderSeed=73921;
                foreach(var step in EntranceBeds())yield return step;
                Border(null);
                yield break;
            }
        }
        foreach(var step in PlantBorders())yield return step;
    }
    // Yield only between complete plants or clusters. No collider query, random
    // sequence, index pair or enabled mesh ever spans a suspension point.
    static bool Advance(IEnumerator<byte> jobs,long deadline)
    {
        while(jobs.MoveNext())
            if(deadline>0 && (jobs.Current==1 || System.Diagnostics.Stopwatch.GetTimestamp()>=deadline))return false;
        return true;
    }
    float lastTitleWork;
    // Time-box complete clusters, not a fixed count. The first restore frame
    // also unpacks the album. Later absorb idle time up to a 24 ms target,
    // retaining 2 ms for cluster rounding. At 30 Hz keep the existing policy.
    float TitleBudget(float dt,float ordinary)
    {
        if(lastTitleWork<=0)return Mathf.Min(ordinary,.004f);
        float outside=Mathf.Max(.005f,dt-Mathf.Min(lastTitleWork,.016f));
        float room=Mathf.Clamp(.022f-outside,.006f,.0145f);
        return Mathf.Lerp(room,ordinary,Mathf.InverseLerp(.022f,.030f,dt));
    }
    bool BuildBeds(bool dry,bool covered)
    {
        UnityEngine.Profiling.Profiler.BeginSample(dry?"Garden09.Stubble":"Garden09.UnderstoreySlice");
        bool paused=false;
        try
        {
            if(growing==null)growing=Grow(dry).GetEnumerator();
            // Allow more work per frame at 30 Hz. Drain before the fade clears.
            long deadline=0,start=0;
            if(covered)
            {
                float budget=dry?.00175f:Mathf.Clamp(Time.unscaledDeltaTime*.49f,.006f,.016f);
                bool title=!dry && !GardenUiInput.Playing && GardenJournal.Instance &&
                    GardenJournal.Instance.IsResuming && !TimeManager.Instance.IsSwitching;
                if(title)budget=TitleBudget(Time.unscaledDeltaTime,budget);
                long now=System.Diagnostics.Stopwatch.GetTimestamp();
                if(title)start=now;
                deadline=now+
                    (long)(System.Diagnostics.Stopwatch.Frequency*budget);
            }
            paused=!Advance(growing,deadline);
            if(start!=0)lastTitleWork=paused?
                (float)(System.Diagnostics.Stopwatch.GetTimestamp()-start)/System.Diagnostics.Stopwatch.Frequency:0;
            return !paused;
        }
        finally
        {
            if(!paused)EndGrow();
            UnityEngine.Profiling.Profiler.EndSample();
        }
    }
    void EndGrow()
    {
        growing?.Dispose();
        growing=null;
        workspace=grass=batch=null;
        buildingDry=false;
    }
    static Transform Child(string name,Transform parent)
    {
        var child=new GameObject(name);
        if(!Application.isPlaying)child.hideFlags=HideFlags.DontSave;
        child.transform.SetParent(parent,false);
        return child.transform;
    }
    Transform AddMesh(string label,GardenFronds data, Vector3 origin, bool water)
    {
        if (data.Vertices==0) return null;
        var mesh=data.Finish(label);
        owned.Add(mesh);
        Triangles+=data.Triangles;
        bool front=label=="A | outer verge";
        var t=Child(label,front?transform:buildingDry?dormant:garden);
        t.position=origin;
        var f=t.gameObject.AddComponent<MeshFilter>();
        f.sharedMesh=mesh;
        var r=t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial=canopy;
        r.shadowCastingMode=low || water || front || label=="D | lake forks" ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
        r.receiveShadows=true;
        r.lightProbeUsage=LightProbeUsage.Off;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
        if(label=="A | screen corners")screenCorners=r;
        if(front){verge=r;verge.enabled=titleTrim;}
        return t;
    }
    bool mapBound;
    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=BeforeView;
        SetWillow(false);
        SetShore(false);
        TrimTitle(false);
        SetLake(false);
        if(mapBound && Shader.GetGlobalTexture(MapID)==habitat)
        {
            Shader.SetGlobalFloat(TurfID,0f);
            Shader.SetGlobalFloat(ReadyID,0f);
            Shader.SetGlobalTexture(MapID,null);
            Shader.SetGlobalTexture(PatchID,null);
        }
        mapBound=false;turf=false;
        if(dormant)dormant.gameObject.SetActive(false);
        if(garden)garden.gameObject.SetActive(false);
    }
    void OnDestroy()
    {
        #if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("Garden | G09 dispose "+owned.Count+" owned meshes");
        #endif
        EndGrow();
        foreach(var m in owned) Free(m);
        Free(canopy);
        Free(habitat);
        Free(patch);
        if(willow!=null)foreach(var m in willow)Free(m);
        if(amberLake!=null)Free(amberLake[1]);
    }
    static void Free(Object o)
    {
        if (!o)return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    // Search only the top of actual terrain/shore meshes, never a pavilion roof,
    // an item, an actor, a stepping stone, a window, or a repaired prop.
    readonly Dictionary<Collider,int> groundCache=new Dictionary<Collider,int>();
    int GroundType(Collider c)
    {
        if(groundCache.TryGetValue(c,out int kind))return kind;
        string n=c.name;
        if(n.StartsWith("dixing",System.StringComparison.OrdinalIgnoreCase) ||
           (n.StartsWith("Mesh735",System.StringComparison.Ordinal) && c.bounds.size.sqrMagnitude>4f))kind=2;
        else if(n.StartsWith("Mesh6878",System.StringComparison.Ordinal) ||
                n=="LakeWindow_Terrain")kind=1;
        groundCache.Add(c,kind);
        return kind;
    }
    // The rock's coarse collider also covers ground outside its visual edge.
    // Only these surveyed spots may use the island collider directly.
    bool WindowSeat(float x,float z,out Vector3 p)
    {
        p=Vector3.zero;
        if(!island || !island.enabled || !island.gameObject.activeInHierarchy ||
           !island.Raycast(new Ray(new Vector3(x,1.35f,z),Vector3.down),out var hit,.38f) ||
           hit.normal.y<.96f || Mathf.Abs(hit.point.y-1.061f)>.028f)return false;
        p=hit.point;
        return true;
    }
    // The temporary fallen-tile box is the one extra B blocker in winter.
    // Only skip that surveyed collider while assembling a private summer batch.
    bool preparingTable;
    Collider fallenTile;
    bool WinterTile(Collider c)
    {
        if(!preparingTable || !beforeApply)return false;
        if(fallenTile)return c==fallenTile;
        if(!(c is BoxCollider) || c.name!="瓦 (5)")return false;
        var era=c.GetComponentInParent<DualStateObject>();
        if(!era || era.visualOnly || era.objectEra!=TimeManager.TimeState.Decay ||
           (c.bounds.center-new Vector3(-4.11f,1.33f,.55f)).sqrMagnitude>.01f)return false;
        fallenTile=c;
        return true;
    }
    float rootSink;
    bool Seat(float x,float z,out Vector3 p,bool turfOnly=false)
    {
        p=new Vector3(x,-90,z);
        int count=Physics.RaycastNonAlloc(new Vector3(x,3.8f,z),Vector3.down,hits,4.9f,1,QueryTriggerInteraction.Ignore);
        if(turfOnly && count==hits.Length)return false;
        for(int i=0;i<count;i++)
        {
            var h=hits[i];
            if(h.normal.y<(turfOnly?.76f:.53f) || h.point.y>2.15f || h.point.y<=p.y || h.rigidbody)continue;
            if(GroundType(h.collider)<(turfOnly?2:1))continue;
            p=h.point;
            if(turfOnly)rootSink=.009f+.028f*Mathf.Sqrt(Mathf.Max(0f,1f-h.normal.y*h.normal.y))/h.normal.y;
        }
        if(p.y<=-.36f)return false;
        // A patch must not poke through paving, stairs, props or foundation stones.
        if(turfOnly)
            for(int i=0;i<count;i++)
            {
                var h=hits[i];
                float above=h.point.y-p.y;
                if(above>-.006f && above<.39f && GroundType(h.collider)<2 && !h.rigidbody && !WinterTile(h.collider))return false;
            }
        return true;
    }
    // Hand-surveyed loose ellipses, not a scatter over the whole level.
    // Sizes are half axes in metres. Off-axis satellites make uneven banks;
    // there are no new colliders, and each shoot has a terrain ray of its own.
    GardenFronds grass;
    int borderSeed=73921;
    int shoots;
    sealed class BorderLod
    {
        public bool entrance, dryWindow;
        public Renderer view;
        public Mesh mesh;
        public int full, sparse;
        public bool reduced;
    }
    readonly List<BorderLod> borders=new List<BorderLod>(15);
    float nextCull;
    Vector3 lastEye;
    void CullBorders(Vector3 eye)
    {
        if (Time.unscaledTime<nextCull && (lastEye-eye).sqrMagnitude<2.25f) return;
        nextCull=Time.unscaledTime+.24f;
        lastEye=eye;
        float limit=low?16f:28f;
        // G02 is render-only paving, absent from physics queries in both eras.
        // Allow the original beds as fallback whenever that courtyard is inactive.
        bool paved=court02 && court02.gameObject.activeInHierarchy && court02.childCount>1 &&
                   court02.GetChild(1).gameObject.activeInHierarchy;
        if(screenCorners && screenCorners.enabled==paved)screenCorners.enabled=!paved;
        foreach(var entry in borders)
        {
            var r=entry.view;
            if(!r || !r.gameObject.activeInHierarchy)continue;
            float far=limit+(r.enabled?2f:0);
            // Only the original window rock should lead this batch into view.
            // Limit the CPU test, leaving the true renderer bounds untouched.
            var box=r.bounds;
            if(entry.dryWindow && box.min.z < -73.15f)
            {
                var end=box.max;
                end.z=Mathf.Min(end.z,-73.15f);
                box.SetMinMax(box.min,end);
            }
            float distance=box.SqrDistance(eye);
            bool show=distance<far*far && !(paved && entry.entrance);
            if(show!=r.enabled) r.enabled=show;
            float change=(low?7.5f:13f)+(entry.reduced?0:1.5f);
            bool reduced=distance>change*change;
            if(!show || reduced==entry.reduced)continue;
            // The first index range contains whole tufts, not every nth triangle.
            var sub=entry.mesh.GetSubMesh(0);
            sub.indexCount=reduced?entry.sparse:entry.full;
            entry.mesh.SetSubMesh(0,sub,MeshUpdateFlags.DontRecalculateBounds);
            entry.reduced=reduced;
        }
    }
    bool forest;
    void Border(string zone)
    {
        if(grass!=null && grass.Vertices>0)
        {
            var obj=AddMesh(grass.Name,grass,Vector3.zero,false);
            var r=obj.GetComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;
            borders.Add(new BorderLod{view=r,mesh=obj.GetComponent<MeshFilter>().sharedMesh,entrance=grass.Name.StartsWith("A |",System.StringComparison.Ordinal),
                dryWindow=buildingDry && grass.Name=="E | stubble",
                full=grass.Triangles*3,sparse=grass.SparseCount});
        }
        forest=zone=="F";
        grass=zone==null ? null : workspace.Begin(++borderSeed,zone+(buildingDry?" | stubble":" | low meadow"));
    }
    // G04's paving is visual-only. Match its six rows and three staggered
    // approach stones in the table's local axes, including the blade envelope.
    static bool OnTablePaving(Vector3 p,float pad)
    {
        if(p.z>2.6f || p.z< -4f || p.x< -6.2f || p.x>1.5f)return false;
        float x=p.x+3.035f,z=p.z+1.069f;
        float u=.66745f*x+.74466f*z,v=.74466f*x-.66745f*z;
        bool Row(float mid,float extent,float left,float right)=>
            Mathf.Abs(v-mid)<extent+pad && u>left-pad && u<right+pad;
        if(Row(-1.09f,.16f,-.98f,1.16f) || Row(-.718f,.21f,-1.56f,1.53f) ||
            Row(-.278f,.23f,-1.38f,1.88f) || Row(.184f,.23f,-1.21f,2.23f) ||
            Row(.635f,.22f,-1.39f,1.72f) || Row(1.04f,.18f,-.95f,1.08f))return true;
        for(int i=0;i<3;i++)
        {
            float a=u-1.42f-.401f*i,b=v-1.16f-.218f*i;
            if(a*a+b*b<(.26f+pad)*(.26f+pad))return true;
        }
        return false;
    }
    bool Clearance(Vector3 p,float size)
    {
        // Reject a blade envelope that touches plinths, low paving or vertical walls.
        // A dense collision stack is ambiguous, so discard that root conservatively.
        float radius=.044f+1.1f*size;
        if(tablePaving && OnTablePaving(p,radius))return false;
        int count=Physics.OverlapSphereNonAlloc(p+Vector3.up*(size*.55f),radius,blockers,1,QueryTriggerInteraction.Ignore);
        if(count==blockers.Length)return false;
        for(int i=0;i<count;i++)
        {
            var c=blockers[i];
            if(!c.attachedRigidbody && !(c is CharacterController) && GroundType(c)<2 && !WinterTile(c))return false;
        }
        return true;
    }
    bool BankSupport(Vector3 p)
    {
        // At quay lips the centre may be on land with half the blade roots in air.
        // Preserve the original centre's slope setting after the perimeter probes.
        float saved=rootSink;
        bool supported=Support(p,.035f,0) && Support(p,-.035f,0) &&
                       Support(p,0,.035f) && Support(p,0,-.035f);
        rootSink=saved;
        return supported;
    }
    bool Support(Vector3 p,float dx,float dz)
    {
        return Seat(p.x+dx,p.z+dz,out var q,true) && Mathf.Abs(q.y-p.y)<.034f;
    }
    void Drift(float x,float z,float a,float b,float angle,float height,int pockets)
    {
        var rng=new System.Random(++borderSeed);
        if(buildingDry && forest)return;
        var select=new System.Random(borderSeed^0x2b79);
        float R(float lo,float hi)=>lo+(hi-lo)*(float)rng.NextDouble();
        float q=angle*Mathf.Deg2Rad;
        Vector3 u=new Vector3(Mathf.Cos(q),0,Mathf.Sin(q)), v=new Vector3(-u.z,0,u.x);
        Vector3 centre=new Vector3(x,0,z);
        float start=R(0,6.283185f);
        for(int i=0;i<pockets;i++)
        {
            // The same centres and silhouettes survive quality changes.
            float t=start+2.399963f*i+R(-.76f,.76f);
            float r=Mathf.Sqrt((i+R(.1f,.95f))/pockets);
            Vector3 core=centre+(u*(a*Mathf.Cos(t))+v*(b*Mathf.Sin(t)))*r;
            float scale=height*R(.77f,1.19f)*(1-.27f*r);
            float hue=R(.09f,.84f);
            float radius=R(.113f,.325f);
            int group=rng.Next(5,12);
            for(int j=0;j<group;j++)
            {
                float phase=R(0,6.283185f);
                float span=j==0 ? 0 : radius*R(.24f,1.3f);
                Vector3 place=core+u*(Mathf.Cos(phase)*span*1.19f)+v*(Mathf.Sin(phase)*span*.84f);
                float size=scale*R(.71f,1.26f)*(1-.27f*span/radius);
                if(low && (j>=4 || i%4==3)) continue;
                Color env=field.Sample(place);
                float damp=Mathf.Clamp01(env.b+.42f*env.a);
                float density=Mathf.Clamp01(.78f+.16f*damp+.11f*env.a-.29f*env.g-.93f*env.r);
                if(buildingDry)density*=.31f;
                if(env.g>.82f || select.NextDouble()>density)continue;
                size*=Mathf.Clamp(1f-.56f*env.r-.23f*env.g+.07f*damp,.48f,1.05f);
                if(buildingDry)size*=.72f;
                if(!Seat(place.x,place.z,out Vector3 ground,true))continue;
                float water=GardenLakeSurface.Depth(ground,true);
                if(water>-.025f)continue;
                if((env.b>.04f || water>-.72f) && !BankSupport(ground)){RejectedRoots++;continue;}
                if(!Clearance(ground,size)){RejectedRoots++;continue;}
                ground.y-=rootSink;
                float tint=Mathf.Clamp01(.16f+.74f*hue-.30f*damp-.34f*env.g+.16f*env.r);
                grass.Meadow(ground,size,tint,buildingDry,Mathf.Max(env.g,env.a*.66f),j==0 || j==2 || j==4);
                if(buildingDry)DryTufts++; else shoots++;
            }
        }
    }
    void LeafPocket(float x,float z,int count,int seedValue)
    {
        if(!buildingDry)return;
        var random=new System.Random(seedValue);
        float R()=> (float)random.NextDouble();
        for(int j=0;j<count;j++)
        {
            float px=x+(R()-.5f)*.86f,pz=z+(R()-.5f)*.45f;
            float angle=R()*6.2831853f,length=.063f+R()*.056f,tint=R();
            if(low && (j&1)==1)continue;
            if(!Seat(px,pz,out var heel,true) || rootSink>.011f)continue;
            if(GardenLakeSurface.Depth(heel,true)>-.04f || !Clearance(heel,.09f))continue;
            if(!Seat(px+Mathf.Cos(angle)*length,pz+Mathf.Sin(angle)*length,out var end,true))continue;
            if(Mathf.Abs(end.y-heel.y)>.004f)continue;
            grass.Litter(heel-Vector3.up*.0006f,angle,length,tint);
        }
    }
    void WindowFoot()
    {
        // Terrain-side roots along the surveyed projection of rock (40).
        // Exclude the plinth, the main approach and the circular opening.
        void Pocket(float x,float z,float heading,float length,float age)
        {
            if((buildingDry && age<.51f) || (low && length<.12f))return;
            if(!WindowSeat(x,z,out var p))return;
            grass.RockFern(p-Vector3.up*.009f,heading,length,age,buildingDry);
        }
        Pocket(-2.46f,-73.946f,-2.56f,.118f,.71f);
        Pocket(-2.53f,-73.855f,-2.73f,.157f,.33f);
        Pocket(-2.49f,-73.824f,-2.19f,.096f,.62f);
        Pocket(-2.58f,-73.79f,-2.35f,.146f,.88f);
        Pocket(-2.62f,-73.725f,-2.73f,.103f,.27f);
        Pocket(-2.793f,-73.484f,-2.61f,.129f,.58f);
        Pocket(-2.837f,-73.417f,-2.22f,.109f,.28f);
        Pocket(-2.904f,-73.388f,-2.48f,.164f,.46f);
        Pocket(-2.96f,-73.343f,-1.85f,.099f,.76f);
        Pocket(-3.19f,-73.344f,-1.23f,.136f,.34f);
        Pocket(-3.25f,-73.306f,-1.65f,.112f,.58f);
        Pocket(-3.55f,-73.412f,-1.42f,.127f,.23f);
        Pocket(-4.24f,-73.644f,-.83f,.133f,.61f);
        Pocket(-4.32f,-73.694f,-.95f,.096f,.39f);
        Pocket(-4.43f,-73.761f,-1.11f,.155f,.43f);
        Pocket(-4.51f,-73.786f,-.79f,.125f,.82f);
        Pocket(-4.63f,-73.898f,-1.23f,.141f,.48f);
        if(!buildingDry)return;
        // The same flat island extends either side of the landing. Use the
        // surveyed terrace, never the lake bed underneath or the landing rock.
        void Sedge(float x,float z,float heading,float height,int blades)
        {
            if(WindowSeat(x,z,out var p))
                grass.LandingSedge(p-Vector3.up*.009f,heading,height,blades);
        }
        Sedge(-1.54f,-68.46f, .36f,.184f,low?3:5);
        Sedge(-5.54f,-68.19f,2.86f,.154f,low?3:4);
        if(low)return;
        Sedge(-1.16f,-68.33f,-.72f,.092f,2);
        Sedge(-5.82f,-67.75f,2.07f,.113f,3);
        Sedge(-1.87f,-68.79f,1.36f,.079f,2);
    }
    IEnumerable<byte> PlantBorders()
    {
        foreach(var step in FrontBeds())yield return step;
        foreach(var step in RearBeds())yield return step;
    }
    IEnumerable<byte> FrontBeds()
    {
        borderSeed=73921;
        foreach(var step in EntranceBeds())yield return step;
        foreach(var step in TableBeds())yield return step;
    }
    IEnumerable<byte> EntranceBeds()
    {
        // Raised edges by the entrance. Keep the screen, broom and return path free.
        Border("A");
        Drift(.58f,8.41f,1.27f,.65f,73,.168f,13);
        Drift(4.54f,8.17f,1.20f,.59f,78,.157f,15);
        yield return 0;
        Drift(2.34f,8.29f,1.60f,.23f,2,.074f,11);
        Drift(4.44f,5.92f,1.4f,.79f,112,.179f,11);
        yield return 0;
        Drift(-.63f,6.11f,2.36f,.73f,74,.139f,12);
        Drift(1.86f,10.02f,1.82f,.68f,9,.056f,10);
        yield return 0;
    }
    IEnumerable<byte> TableBeds()
    {
        Border("B");
        Drift(-6.47f,-2.46f,1.95f,.43f,-8,.107f,14);
        Drift(-8.22f,-4.34f,1.86f,.64f,71,.166f,14);
        yield return 0;
        Drift(-3.17f,-2.97f,1.9f,.50f,12,.126f,12);
        Drift(-4.43f,-5.38f,2.26f,.76f,-8,.060f,11);
        yield return 0;
        Drift(3.67f,-5.76f,1.9f,.72f,74,.169f,11);
        Drift(1.92f,-7.78f,1.7f,.79f,8,.133f,12);
        yield return 0;
        LeafPocket(-6.22f,-2.78f,14,951);
        LeafPocket(-5.82f,-3.47f,9,952);
        LeafPocket(-4.38f,-3.82f,8,953);
        LeafPocket(-7.07f,-4.13f,11,954);
        // B2 table. Trace the foot of the diagonal gallery wall, leaving the
        // table, broken lattice and the two approaches open. Preserve later seeds.
        int savedSeed=borderSeed;
        borderSeed=83531;
        Drift(-4.31f,-.46f,.78f,.22f,47,.123f,15);
        Drift(-3.51f,.36f,.84f,.23f,48,.144f,14);
        yield return 0;
        Drift(-2.5f,1.55f,.94f,.39f,45,.179f,12);
        Drift(-3.75f,-1.09f,.37f,.21f,57,.081f,6);
        yield return 0;
        Drift(-2.51f,-.71f,.47f,.22f,101,.087f,7);
        Drift(.34f,-.44f,.92f,.67f,-51,.147f,14);
        yield return 0;
        Drift(1.78f,3.31f,1.14f,.42f,-36,.126f,10);
        LeafPocket(-4.24f,-.66f,8,971);
        LeafPocket(-3.83f,-1.26f,6,972);
        LeafPocket(-2.43f,-1.06f,5,973);
        LeafPocket(.32f,-.83f,14,974);
        borderSeed=savedSeed;
        // The stepping stones, docking edge and landing ramp are left open.
    }
    IEnumerable<byte> RearBeds()
    {
        Border("C");
        Drift(-11.64f,-13.48f,2.27f,.76f,117,.17f,14);
        yield return 0;
        Drift(-16.44f,-14.2f,2.91f,.91f,91,.194f,16);
        Drift(-16.72f,-18.81f,2.08f,.85f,71,.14f,12);
        yield return 0;
        Drift(-13.68f,-19.76f,2.58f,.63f,14,.158f,15);
        Border("D");
        Drift(3.82f,-25.84f,1.99f,.60f,70,.189f,14);
        yield return 0;
        Drift(.36f,-24.28f,1.22f,.55f,50,.146f,9);
        Drift(-2.53f,-25.63f,2.11f,.65f,51,.129f,11);
        yield return 0;
        Drift(4.05f,-28.27f,2.51f,.74f,92,.17f,13);
        Border("E");
        Drift(-7.19f,-65.64f,2.36f,.83f,46,.175f,15);
        yield return 0;
        Drift(-1.20f,-66.76f,1.54f,.85f,-22,.172f,13);
        Drift(-8.1f,-69.14f,2.78f,.79f,82,.151f,13);
        yield return 0;
        Drift(-6.61f,-73.14f,2.40f,.57f,4,.164f,14);
        Drift(-.52f,-72.43f,2.59f,.97f,48,.165f,14);
        yield return 0;
        Drift(-3.38f,-72.53f,2.15f,.68f,-6,.067f,10);
        Drift(-6.57f,-78.94f,2.05f,.87f,8,.173f,12);
        yield return 0;
        LeafPocket(-4.79f,-73.92f,12,961);
        LeafPocket(-5.03f,-73.31f,7,962);
        LeafPocket(-1.3f,-73.71f,8,963);
        WindowFoot();
        // Keep the dial, four cast shadows and camera cone clear.
        Border("F");
        Drift(-6.45f,-91.51f,2.24f,.84f,-21,.193f,16);
        Drift(2.58f,-91.7f,2.54f,.82f,-53,.157f,14);
        yield return 0;
        Drift(-6.46f,-97.75f,3.06f,.82f,80,.169f,17);
        Drift(.91f,-97.83f,2.58f,.77f,79,.147f,13);
        yield return 0;
        Drift(-4.99f,-101.68f,2.36f,.68f,-2,.157f,16);
        Drift(-.53f,-101.72f,2.32f,.62f,7,.141f,12);
        yield return 0;
        Drift(-2.26f,-95.27f,1.74f,.53f,-8,.061f,9);
        Border("G");
        Drift(-7.63f,-108.43f,3.56f,1.34f,21,.193f,18);
        yield return 0;
        Drift(3.78f,-103.97f,2.77f,.90f,-17,.163f,16);
        Drift(-1.63f,-106.43f,2.31f,.97f,16,.124f,11);
        yield return 0;
        Border("S");
        Drift(2.47f,-130.06f,1.82f,.82f,11,.144f,13);
        Drift(8.72f,-130.4f,1.89f,.81f,5,.147f,13);
        yield return 0;
        Drift(9.65f,-126.93f,2.70f,.87f,74,.152f,12);
        Drift(2.92f,-126.77f,2.21f,1.06f,78,.121f,10);
        yield return 0;
        Border(null);
    }

    enum Habit { Fern, Rush, Hosta, Bamboo }
    GardenFronds batch;
    int seed=4928;
    void Group(string label)
    {
        if (batch!=null)AddMesh(batch.Name,batch,Vector3.zero,false);
        batch=label==null ? null : workspace.Begin(++seed,label);
    }
    void Edge(Habit type,float x,float z,float scale,int stems=4,float angle=0)
    {
        float a=angle*Mathf.Deg2Rad;
        Vector3 dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        var random=new System.Random(++seed);
        for(int j=0;j<stems;j++)
        {
            float d=(float)random.NextDouble()*.32f-.16f;
            var where=new Vector3(x,0,z)+(dir*((j-.5f*(stems-1))*.31f)+new Vector3(dir.z,0,-dir.x)*d)*scale;
            float size=scale*(.74f+.35f*(float)random.NextDouble());
            if (low && j%3==2)continue;
            if(type==Habit.Rush)
            {
                // Irregular stagger, preserving each surveyed patch centre.
                float lateral=.14f*Mathf.Sin(seed*1.61f+j*2.74f);
                float along=.119f*Mathf.Sin(seed*.94f+j*3.76f);
                where+=scale*(dir*along+new Vector3(dir.z,0,-dir.x)*lateral);
                size*=.91f+.214f*Mathf.Cos(j*1.76f+seed*.6f);
            }
            if (!Seat(where.x,where.z,out var p))continue;
            if (GardenLakeSurface.Depth(p,true)>.06f)continue;
            p.y-=.024f;
            RootedClumps++;
            if (type==Habit.Bamboo && j%3==0) batch.Bamboo(p,size);
            else if(type==Habit.Fern || type==Habit.Bamboo)batch.Fern(p,size);
            else if(type==Habit.Hosta)batch.Plantain(p,size,j==1);
            else batch.Rush(p,size,(j*41+seed*17)%7<2);
        }
    }
    void Pond(string label,float x,float z,float scale,float direction,int leaves,int flowers)
    {
        var mid=new Vector3(x,0,z);
        float full=GardenLakeSurface.Depth(mid,true);
        // Outside the active lake there is no fallback horizontal plane.
        if (float.IsNegativeInfinity(full)) return;
        var b=workspace.Begin(++seed,label);
        float dirt=-.20f;
        float a=direction*Mathf.Deg2Rad;
        var longAxis=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        var shortAxis=new Vector3(-longAxis.z,0,longAxis.x);
        int made=0;
        for(int i=0;i<leaves;i++)
        {
            if (low && i>=leaves*3/4)continue;
            // Phyllotaxis with elliptical spread avoids rows, while petals occupy the inner whorl.
            float t=i*2.39996f+.23f;
            float r=Mathf.Sqrt(i)*.40f*scale;
            Vector3 pos=(longAxis*Mathf.Cos(t)*1.38f+shortAxis*Mathf.Sin(t)*.80f)*r;
            var q=mid+pos;
            float level=GardenLakeSurface.Depth(q,true);
            if (float.IsNegativeInfinity(level) || Mathf.Abs(level-full)>.075f)continue;
            if (Seat(q.x,q.z,out var root))
            {
                if (root.y>full-.135f)continue;
                dirt=Mathf.Max(dirt,root.y);
            }
            b.Pad(pos,scale,i);
            if (made==0 && flowers>0)b.Lotus(pos+shortAxis*.046f,scale,false);
            if (made==4 && flowers>1)b.Lotus(pos-longAxis*.051f,scale*.79f,true);
            made++;
        }
        if (made<3)return;
        var tform=AddMesh(label,b,mid,true);
        if (tform)blooms.Add(new Wet{at=tform,probe=mid,minY=dirt+.12f});
    }
    IEnumerable<byte> Plant()
    {
        // Scene survey and verified camera axes from GardenExhibitPreview.
        // Keep both sides of the entrance screen low. Broom is at (3.45,7.23).
        Group("A | screen corners");
        Edge(Habit.Fern,1.01f,8.04f,.80f,3,62);
        Edge(Habit.Hosta,3.83f,8.12f,.67f,3,-42);
        yield return 0;
        Edge(Habit.Rush,4.06f,8.55f,.80f,4,80);
        Edge(Habit.Bamboo,4.63f,6.21f,.83f,4,68);
        yield return 0;
        // The oblique photo axis is (-5.03,-4.90) -> (-6.49,-2.31).
        Group("B | gallery border");
        Edge(Habit.Bamboo,-8.12f,-3.65f,.83f,3,88);
        Edge(Habit.Fern,-7.58f,-2.70f,1.1f,5,-8);
        yield return 0;
        Edge(Habit.Hosta,-6.18f,-2.61f,.85f,4,4);
        Edge(Habit.Rush,-4.12f,-2.48f,.64f,4,6);
        yield return 0;
        Edge(Habit.Fern,-2.87f,-2.72f,.90f,5,-15);
        Edge(Habit.Bamboo,3.86f,-5.29f,1.08f,4,80);
        yield return 0;
        Edge(Habit.Rush,2.08f,-7.75f,1.16f,5,16);
        int beforeTable=seed;
        Edge(Habit.Fern,-4.41f,-.31f,.59f,2,41);
        yield return 0;
        Edge(Habit.Hosta,-3.58f,.42f,.63f,3,48);
        Edge(Habit.Fern,-2.73f,1.46f,.80f,3,43);
        yield return 0;
        Edge(Habit.Rush,.29f,-.32f,.64f,3,71);
        seed=beforeTable;
        // Both banks. Leave the seven-step quay and centre line along the stepping stones clear.
        Group("C | waterside garden");
        Edge(Habit.Fern,-10.8f,-14.33f,1.03f,5,85);
        yield return 0;
        Edge(Habit.Bamboo,-16.91f,-13.12f,1.22f,4,84);
        Edge(Habit.Hosta,-16.96f,-17.88f,1.16f,4,85);
        yield return 0;
        Edge(Habit.Rush,-12.74f,-19.44f,1.22f,6,15);
        Edge(Habit.Fern,-14.46f,-20.33f,1.28f,5,23);
        yield return 0;
        Group("D | pavilion bank");
        Edge(Habit.Rush,3.98f,-25.80f,1.02f,4,64);
        Edge(Habit.Fern,3.70f,-24.45f,.88f,3,74);
        yield return 0;
        Edge(Habit.Rush,1.04f,-23.56f,.77f,3,82);
        Edge(Habit.Hosta,.64f,-24.84f,.64f,4,70);
        yield return 0;
        Edge(Habit.Rush,-1.92f,-24.33f,1.00f,4,66);
        // The boat approaches the island at (-3.72,-65.25).
        Group("E | island fringe");
        Edge(Habit.Rush,-6.60f,-64.72f,1.32f,6,20);
        yield return 0;
        Edge(Habit.Hosta,-7.52f,-65.57f,1.17f,4,83);
        Edge(Habit.Fern,-2.19f,-66.78f,1.07f,4,3);
        yield return 0;
        Edge(Habit.Rush,-.82f,-66.97f,1.05f,4,-20);
        Edge(Habit.Bamboo,-8.16f,-68.3f,1.12f,4,87);
        yield return 0;
        Edge(Habit.Hosta,-8.01f,-73.11f,.91f,4,78);
        Edge(Habit.Fern,-5.48f,-73.65f,.91f,4,10);
        yield return 0;
        Edge(Habit.Fern,-1.54f,-73.74f,.94f,4,-25);
        Edge(Habit.Rush,1.06f,-70.25f,.94f,6,79);
        yield return 0;
        Edge(Habit.Rush,-6.7f,-78.41f,1.18f,5,-10);
        // Two wall borders. No new geometry within the dial circle, nor between it and the lens.
        Group("F | stone and fern");
        Edge(Habit.Fern,-4.93f,-91.85f,.95f,5,-56);
        yield return 0;
        Edge(Habit.Bamboo,-7.03f,-90.84f,1.15f,5,-18);
        Edge(Habit.Rush,2.63f,-91.56f,1.29f,6,-40);
        yield return 0;
        Edge(Habit.Hosta,-5.44f,-100.82f,1.10f,5,11);
        Edge(Habit.Fern,-4.55f,-101.23f,.90f,5,-20);
        yield return 0;
        Edge(Habit.Bamboo,-7.23f,-101.38f,1.10f,5,-19);
        Edge(Habit.Rush,.54f,-101.39f,.98f,6,11);
        yield return 0;
        Edge(Habit.Fern,-.35f,-100.86f,.79f,4,45);
        // Borrowed view below the summit, never on the upper platform with the shears and vines.
        Group("G | foothills");
        Edge(Habit.Bamboo,-8.83f,-107.52f,1.44f,6,44);
        yield return 0;
        Edge(Habit.Hosta,-6.67f,-107.82f,1.44f,6,16);
        Edge(Habit.Fern,-4.38f,-106.66f,1.67f,5,31);
        yield return 0;
        Edge(Habit.Bamboo,5.01f,-103.58f,1.25f,5,-13);
        Edge(Habit.Rush,1.90f,-104.10f,1.52f,6,33);
        yield return 0;
        // Actual book approach at (5.97,-133.71). Low clusters beside both stair cheeks.
        Group("S | study eaves");
        Edge(Habit.Bamboo,1.90f,-130.82f,.90f,4,0);
        Edge(Habit.Fern,3.39f,-130.85f,1.03f,4,20);
        yield return 0;
        Edge(Habit.Hosta,7.58f,-130.82f,1.02f,4,-12);
        Edge(Habit.Rush,8.54f,-130.91f,1.12f,4,15);
        yield return 0;
        Edge(Habit.Bamboo,9.58f,-130.25f,1.18f,4,38);
        Group(null);

        // Water pockets sit outside the crossing and the middle of the boat lane.
        Pond("C01",-7.60f,-12.45f,.86f,-12,8,1);
        yield return 0;
        Pond("C02",-4.03f,-14.58f,.85f,15,8,1);
        Pond("C03",-1.25f,-16.86f,.94f,65,11,2);
        yield return 0;
        Pond("C04",-6.29f,-17.96f,1.03f,22,10,2);
        Pond("C05",-4.37f,-24.32f,.90f,-34,9,1);
        yield return 0;
        Pond("D01",4.82f,-27.41f,.85f,40,9,1);
        Pond("D02",-4.20f,-28.12f,1.05f,55,11,2);
        yield return 0;
        Pond("D03",-7.07f,-32.51f,1.25f,42,13,2);
        Pond("D04",4.41f,-35.47f,.98f,-70,10,1);
        yield return 0;
        Pond("DE1",-12.99f,-45.95f,1.32f,48,14,2);
        Pond("DE2",7.04f,-47.75f,1.19f,21,15,2);
        yield return 0;
        Pond("DE3",8.24f,-54.73f,1.30f,-37,14,2);
        Pond("DE4",-11.48f,-57.16f,1.32f,-76,12,1);
        yield return 0;
        Pond("E01",-8.71f,-62.72f,1.27f,21,12,2);
        Pond("E02",-.17f,-64.05f,1.07f,-28,11,1);
        yield return 0;
        Pond("E03",3.95f,-69.13f,1.36f,75,14,2);
        Pond("E04",-10.67f,-72.67f,1.28f,82,15,2);
        yield return 0;
        Pond("E05",-.09f,-76.76f,.87f,62,9,1);
        Pond("E06",-5.30f,-84.13f,.92f,52,9,1);
        yield return 0;
        Pond("E07",.70f,-85.39f,.94f,-53,8,1);
    }
}


