#if UNITY_STANDALONE_WIN && !UNITY_ANDROID && !UNITY_IOS
#define GARDEN_PC_LOOK
#endif
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Level0 owns one transient grade. Never edit the shared URP asset or a project material.
[DefaultExecutionOrder(800)]
public sealed class GardenEraGrade : MonoBehaviour
{
    const int GradeLayer=30;
    static readonly float[] Cuts = { 4f,-9f,-22f,-53f,-92f,-109f,-154f };
    static readonly float[] Radius = { 3f,4f,5f,16f,3f,5f,12f };
    // EV offsets, in order: gate, gallery, quay, lake, round window, bamboo, terrace, study.
    static readonly float[] Summer = { .04f,.17f,-.025f,-.025f,.06f,.08f,-.035f,.18f };
    static readonly float[] Autumn = { .095f,.16f,.015f,.015f,.08f,.11f,-.035f,.20f };
    // No directional shadow map in the performance pipeline. Pull back unoccluded
    // paving and wood without dimming shaded gallery windows or the borrowed view.
    static readonly float[] OpenSummer = { -.055f,.145f,-.18f,-.05f,.015f,-.045f,-.035f,.145f };
    static readonly float[] OpenAutumn = { -.01f,.145f,-.115f,-.01f,.04f,.005f,-.035f,.17f };
    static GardenEraGrade owner;
    public static bool OwnsLighting => owner && owner.isActiveAndEnabled;
    Volume volume;
    VolumeProfile settings;
    ColorLookup lookup;
    ColorAdjustments adjustments;
    WhiteBalance balance;
    Bloom bloom;
    UniversalAdditionalCameraData source;
    LayerMask savedMask;
    Camera bound;
    bool savedPost,savedDither;
    AntialiasingMode savedAA;
    AntialiasingQuality savedQuality;
    int cameraTier=-1;
    Texture2D summerLut,autumnLut;
    Material summerSky,autumnSky;
    Light key;
    Camera boat,photo;
    int size,previous=-1;
    bool day,ready,openLight;
    // Four finite, pure colour tables across scene loads (max 288 KiB). No Unity
    // objects or native buffers are retained here. A different grid stays local.
    sealed class Swatches
    {
        internal readonly Color32[] pixels;
        internal int count;
#if GARDEN_PC_LOOK
        internal bool compensated;
#endif
        internal Swatches(int n){pixels=new Color32[n*n*n];}
    }
    static readonly Swatches[] tables=new Swatches[4];
#if GARDEN_PC_LOOK
    // Separate high-tier tables. A level change keeps only the colour bytes.
    static readonly Swatches[] deskTables=new Swatches[2];
    static bool forceNeutral;
    Tonemapping tone;
    bool deskActive,deskWanted;
#endif
    bool primePending;
    int primeFrame;
    int activeTier=-1;
    bool mobile;
    LightShadows savedShadows;
    Quaternion savedRotation;
    float savedIntensity,savedStrength;
    Color savedColor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        // Also reset when entering Play Mode without a domain reload.
        System.Array.Clear(tables,0,tables.Length);
#if GARDEN_PC_LOOK
        System.Array.Clear(deskTables,0,deskTables.Length);
        forceNeutral=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-garden-neutral")>=0;
#endif
        SceneManager.sceneLoaded-=Connect;
        SceneManager.sceneLoaded+=Connect;
    }
    static void Connect(Scene scene,LoadSceneMode mode)
    {
        if(scene.path!="Assets/Scenes/level0.unity" || (owner && owner.gameObject.scene==scene))return;
        // A DontSave root survives LoadScene along with its renderers and camera
        // callbacks. Let level0 own the host. OnDestroy releases runtime resources.
        var host=new GameObject("Garden | Era lighting");
        SceneManager.MoveGameObjectToScene(host,scene);
        host.layer=GradeLayer;
        host.AddComponent<GardenEraGrade>();
        host.AddComponent<GardenPondLight>();
        host.AddComponent<GardenObjects>();
        host.AddComponent<GardenGateInlay>();
    }
    void Awake()
    {
        mobile=Application.isMobilePlatform;
        volume=gameObject.AddComponent<Volume>();
        volume.enabled=false;
        volume.priority=200;
        volume.isGlobal=true;
        settings=ScriptableObject.CreateInstance<VolumeProfile>();
        settings.hideFlags=HideFlags.DontSave;
        volume.sharedProfile=settings;
        lookup=settings.Add<ColorLookup>();
        adjustments=settings.Add<ColorAdjustments>();
        balance=settings.Add<WhiteBalance>();
#if GARDEN_PC_LOOK
        tone=settings.Add<Tonemapping>();
        tone.mode.Override(TonemappingMode.Neutral);
#else
        settings.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
#endif
        bloom=settings.Add<Bloom>();
        bloom.threshold.Override(1.24f);
        bloom.scatter.Override(.39f);
        bloom.highQualityFiltering.Override(false);
        foreach(var l in FindObjectsOfType<Light>()){
            if(l.gameObject.scene!=gameObject.scene || l.type!=LightType.Directional || !l.enabled)continue;
            if(!key || l==RenderSettings.sun)key=l;
        }
        if(key){
            savedShadows=key.shadows;savedStrength=key.shadowStrength;
            savedRotation=key.transform.rotation;savedIntensity=key.intensity;savedColor=key.color;
        }
        foreach(var c in FindObjectsOfType<Camera>(true)){
            if(c.gameObject.scene!=gameObject.scene)continue;
            if(c.name=="BoatCamera")boat=c;
            if(c.name=="PhotoCamera")photo=c;
        }
    }
    void OnEnable()
    {
        owner=this;ready=false;previous=-1;
        RenderPipelineManager.beginCameraRendering+=PrepareCapture;
    }

    // URP 14 SingleCameraRequest calls BeginCameraRendering but bypasses
    // UpdateVolumeFramework. Synchronise a still/album exposure before its pass.
    // Screen cameras already update via URP. Never attach the lookup to reflections.
    void PrepareCapture(ScriptableRenderContext context,Camera cam)
    {
        if(!cam || cam!=bound || !cam.targetTexture || !source || !volume.enabled)return;
        var manager=VolumeManager.instance;
        manager.ResetMainStack();
        manager.Update(source.volumeTrigger?source.volumeTrigger:cam.transform,source.volumeLayerMask);
#if UNITY_EDITOR
        if(Application.isBatchMode && (logged & (day?2:1))==0){
            logged|=day?2:1;
            var l=manager.stack.GetComponent<ColorLookup>();
            var t=manager.stack.GetComponent<Tonemapping>();
            var e=manager.stack.GetComponent<ColorAdjustments>();
            Debug.Log($"G01_CAPTURE {cam.name} post={source.renderPostProcessing} lut={l.texture.value?.name} active={l.IsActive()} size={size} mode={t.mode.value} aa={source.antialiasing} EV={e.postExposure.value:F3} fog={RenderSettings.fogDensity:F5} sun={key?.transform.eulerAngles.ToString()}");
        }
#endif
    }
#if UNITY_EDITOR
    int logged;
#endif

    static Material Sky(Material original,Shader shader,bool summer)
    {
        if(!shader || !shader.isSupported || !original)return null;
        var sky=new Material(shader){hideFlags=HideFlags.DontSave,name=summer?"Garden | Morning":"Garden | Late autumn"};
        if(original.HasProperty("_Tex"))sky.SetTexture("_Tex",original.GetTexture("_Tex"));
        sky.SetFloat("_Autumn",summer?0:1);
        return sky;
    }
    void Atmosphere(bool summer)
    {
        // Preserve disk and shadow direction in both tiers.
        // The altitude and azimuth of the solar disk come from the actual shadow light.
        var rotation=summer?Quaternion.Euler(30f,136f,0):Quaternion.Euler(23f,216f,0);
        if(key){
            key.transform.rotation=rotation;
            key.color=summer?new Color(1f,.936f,.810f):new Color(1f,.852f,.674f);
            key.intensity=openLight?(summer?1.14f:1.04f):(summer?1.27f:1.13f);
            key.shadows=LightShadows.Soft;
            key.shadowStrength=summer?.805f:.79f;
        }
        var manager=SkyboxManager.Instance;
        if(manager){
            if(!summerSky && !autumnSky){
                var shader=Resources.Load<Shader>("GardenGrade/GardenSky");
                summerSky=Sky(manager.prosperitySkybox,shader,true);
                autumnSky=Sky(manager.decaySkybox,shader,false);
            }
            var sky=summer?summerSky:autumnSky;
            if(sky)sky.SetVector("_ToSun",rotation*Vector3.back);
            else sky=summer?manager.prosperitySkybox:manager.decaySkybox;
            if(sky)RenderSettings.skybox=sky;
        }
        RenderSettings.ambientMode=AmbientMode.Trilight;
        // Slightly bluer sky fill separates foliage under the eaves from sunlit lime.
        // Reduce the ground bounce in the unshadowed tier, with a gentler horizon fill.
        var skyFill=summer?new Color(.682f,.798f,.92f):new Color(.651f,.729f,.824f);
        var horizon=summer?new Color(.551f,.604f,.612f):new Color(.566f,.559f,.545f);
        var bounce=summer?new Color(.374f,.405f,.354f):new Color(.411f,.35f,.303f);
        RenderSettings.ambientSkyColor=openLight?skyFill*.91f:skyFill;
        RenderSettings.ambientEquatorColor=openLight?horizon*.93f:horizon;
        RenderSettings.ambientGroundColor=openLight?bounce*.75f:bounce;
        RenderSettings.reflectionIntensity=summer?.39f:.30f;
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogColor=summer?new Color(.647f,.790f,.858f):new Color(.738f,.715f,.666f);
        RenderSettings.fogDensity=summer?.00415f:.00484f;
        // Keep the camera under the same sky when TimeManager reapplies the current era.
        if(!ready || day!=summer)DynamicGI.UpdateEnvironment();
        day=summer;ready=true;previous=-1;
    }

    // This signature is used by the original survey, cinematic and review tools.
    public static void Locate(Vector3 p,out int first,out int second,out int step)
    {
        // Blend the low study entrance across the landing as well as along the path.
        // Elevated views still use the terrace exposure even behind the back wall.
        for(int i=0;i<Cuts.Length;i++){
            float t=(Cuts[i]+Radius[i]-p.z)/(2f*Radius[i]);
            if(i==6 && p.z<-122f && p.y<12f)
                t=Mathf.Max(t,Mathf.Min((-122f-p.z)*.125f,(12f-p.y)/6f));
            if(t>=1)continue;
            first=i;second=i+1;
            step=Mathf.RoundToInt(32f*Mathf.SmoothStep(0,1,Mathf.Clamp01(t)));
            return;
        }
        first=second=7;step=0;
    }
    static float Ramp(float lo,float hi,float x)
    {
        if(x<=lo)return 0;
        if(x>=hi)return 1;
        float t=(x-lo)/(hi-lo);return t*t*(3-2*t);
    }
    static byte Channel(float x)
    {
        if(x<=0)return 0;
        if(x>=1)return 255;
        return (byte)Mathf.RoundToInt(255*x);
    }

    // URP14 user LUTs use display RGB coordinates, even in a linear scene.
    // Keep the white axis clear and keep the warm wood/red lacquer outside the foliage selection.
    static Color32 Grade(float r,float g,float b,bool summer)
    {
        float y=.2126f*r+.7152f*g+.0722f*b;
        float chroma=Mathf.Max(r,Mathf.Max(g,b))-Mathf.Min(r,Mathf.Min(g,b));
        float mid=4*y*(1-y), low=1-Ramp(.10f,.53f,y), hi=Ramp(.64f,1f,y);
        float lime=Ramp(.19f,.58f,g-b)*Ramp(-.14f,.155f,g-r)*(1f-Ramp(.21f,.52f,g-r))*Ramp(.39f,.88f,y);
        float green=Ramp(-.085f,.055f,g-r)*Ramp(.015f,.17f,g-b)*Ramp(.036f,.14f,chroma);
        float water=Ramp(.016f,.16f,g-r)*(1-Ramp(.01f,.11f,g-b))*Ramp(-.12f,.02f,g-b);
        float red=Ramp(.04f,.25f,r-g)*Ramp(.02f,.20f,r-b);
        float tint=mid*green;
        float warm=red*mid*Ramp(.25f,.57f,y);
        float v=y+mid*(y-.45f)*(summer?.306f:.255f)*Ramp(.09f,.31f,y)
                +.018f*low*Ramp(0,.12f,y)-.026f*hi;
        float sat=1f+mid*(summer?.048f:.016f)-.21f*hi-.12f*red-.062f*warm;
        // Protect fired red in the darks. Keep the sunlit timbers below the white plaster.
        v-=warm*(summer?.027f:.017f);
        float cr=v+(r-y)*sat, cg=v+(g-y)*sat, cb=v+(b-y)*sat;
        float cool=low*Ramp(0,.18f,y);
        cr-=.008f*cool;cg+=.003f*cool;cb+=.010f*cool;
        if(summer){
            cr-=tint*(.032f+.014f*low)+.016f*mid*water+.076f*lime;
            cg+=tint*(.028f+.012f*low)+.010f*mid*water-.085f*lime;
            cb+=tint*(.026f+.022f*low)+.008f*mid*water+.029f*lime;
        }else{
            // Sun-bleached leaf tops, blue-grey water and retained red pigments.
            cr+=tint*.091f+.016f*mid*red;
            cg-=tint*.028f+.009f*mid*red;
            cb+=tint*(.033f*low-.012f)+mid*water*.028f;
        }
        // Open recoverable wood grain below the eaves. Preserve true black.
        float toe=(summer?.047f:.065f)*(1-Ramp(.015f,.205f,y))*Ramp(0,.046f,y);
        return new Color32(Channel(cr+toe),Channel(cg+toe),Channel(cb+toe),255);
    }
#if GARDEN_PC_LOOK
    static Color32 Match(float r,float g,float b,bool summer){
        float y=.2126f*r+.7152f*g+.0722f*b;
        float t=Ramp(.0f,.045f,y),low=1f-Ramp(.055f,.59f,y);
        float lift=(.022f+.076f*t)*low-.054f*Ramp(.405f,.714f,y)*(1f-Ramp(.865f,1f,y));
        float color=.882f+.089f*low+.118f*Ramp(.64f,.98f,y);
        // Keep an A3-like display toe. Preserve the A4 middle and shoulder. The valley
        // between them restores a modest luminance gap below the mountain ridge.
        float center=Ramp(.205f,.438f,y)*(1f-Ramp(.505f,.773f,y));
        float jade=Ramp(.010f,.155f,g-r)*(1f-Ramp(.09f,.19f,b-g));
        float v=y+lift-.031f*center-.019f*Ramp(.052f,.292f,y)*(1-Ramp(.82f,.96f,y));
        color-=jade*(.046f+.026f*center)*Ramp(.12f,.36f,y);
        // Protect the darkest wood from hue loss and contain saturated reflected foliage.
        float mineral=Ramp(.044f,.154f,g-r)*(1f-Ramp(.054f,.135f,Mathf.Max(g-b,b-g)));
        color-=.090f*mineral*Ramp(.1f,.245f,y);
        color-=.043f*Ramp(.51f,.93f,r-g)*Ramp(.51f,.93f,r-b);
        color+=.044f*Ramp(.008f,.043f,y)*(1f-Ramp(.057f,.125f,y));
        r=Mathf.Clamp01(v+(r-y)*color);
        g=Mathf.Clamp01(v+(g-y)*color);
        b=Mathf.Clamp01(v+(b-y)*color);
        return Grade(r,g,b,summer);
    }

    static Swatches DeskTable(bool summer)
    {
        int slot=summer?1:0;
        return deskTables[slot]??(deskTables[slot]=new Swatches(32){compensated=true});
    }
    static Texture2D EnsureDesk(bool summer)
    {
        var table=DeskTable(summer);
        if(table.count!=table.pixels.Length)Bake(table,32,summer,32);
        return Upload(table,32,summer);
    }
#endif
    static Swatches Table(int n,bool summer)
    {
        int slot=(n==32?2:0)+(summer?1:0);
        return tables[slot]??(tables[slot]=new Swatches(n));
    }

    // Only complete rows are stored. There is no cross-frame NativeArray.
    static void Bake(Swatches table,int n,bool summer,int rows)
    {
        int start=table.count/(n*n);
        int end=Mathf.Min(n,start+rows);
        int i=table.count;
        float step=1f/(n-1);
#if GARDEN_PC_LOOK
        if(table.compensated){
            for(int g=start;g<end;g++)for(int b=0;b<n;b++)for(int r=0;r<n;r++)
                table.pixels[i++]=Match(r*step,g*step,b*step,summer);
        }
        else
#endif
        {
            for(int g=start;g<end;g++)for(int b=0;b<n;b++)for(int r=0;r<n;r++)
                table.pixels[i++]=Grade(r*step,g*step,b*step,summer);
        }
        table.count=i;
    }
    static Texture2D Upload(Swatches table,int n,bool summer)
    {
        var tex=new Texture2D(n*n,n,TextureFormat.RGBA32,false,true){
            name=summer?"Garden | Summer":"Garden | Autumn",filterMode=FilterMode.Bilinear,
            wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
        var cells=tex.GetRawTextureData<Color32>();
        for(int i=0;i<table.count;i++)cells[i]=table.pixels[i];
        tex.Apply(false,true);
        return tex;
    }
    static Texture2D Ensure(int n,bool summer)
    {
        var table=(n==16 || n==32)?Table(n,summer):new Swatches(n);
        if(table.count!=table.pixels.Length)Bake(table,n,summer,n);
        return Upload(table,n,summer);
    }
    // Prepare only the unseen season in slices. A switch or album capture before
    // completion always finishes it synchronously, never exposing a partial table.
    void Prime()
    {
        if(!primePending || primeFrame==Time.frameCount)return;
        primeFrame=Time.frameCount;
#if GARDEN_PC_LOOK
        var table=deskActive?DeskTable(!day):Table(size,!day);
#else
        var table=Table(size,!day);
#endif
        if(table.count!=table.pixels.Length)Bake(table,size,!day,size==16?4:1);
        primePending=table.count!=table.pixels.Length;
    }
    bool UpdateLut(Vector3 p,int n)
    {
        if(n<16 || n>65)return false;
#if GARDEN_PC_LOOK
        if(n!=size || deskWanted!=deskActive){
#else
        if(n!=size){
#endif
            if(n*n>SystemInfo.maxTextureSize)return false;
#if GARDEN_PC_LOOK
            deskActive=deskWanted;
            tone.mode.Override(deskActive?TonemappingMode.ACES:TonemappingMode.Neutral);
#endif
            if(summerLut)Destroy(summerLut);
            if(autumnLut)Destroy(autumnLut);
            size=n;previous=-1;
            summerLut=autumnLut=null;
            primePending=n==16 || n==32;
            primeFrame=Time.frameCount;
        }
        if(!(day?summerLut:autumnLut)){
#if GARDEN_PC_LOOK
            var live=deskActive?EnsureDesk(day):Ensure(n,day);
#else
            var live=Ensure(n,day);
#endif
            if(day)summerLut=live;else autumnLut=live;
            previous=-1;
        }
        Locate(p,out int a,out int b,out int step);
        bool lite=mobile || activeTier==0;
        int k=(((day?1:0)*2+(lite?1:0))*8+a)*33+step;
        if(k==previous)return true;
        previous=k;
        var exposure=openLight?(day?OpenSummer:OpenAutumn):(day?Summer:Autumn);
        float zone=Mathf.Lerp(exposure[a],exposure[b],step/32f);
#if GARDEN_PC_LOOK
        adjustments.postExposure.Override((day?.295f:.265f)+zone+(deskActive?.62f:0f));
#else
        adjustments.postExposure.Override((day?.295f:.265f)+zone);
#endif
        balance.temperature.Override(day?-2f:2f);
        balance.tint.Override(day?1f:2f);
        bloom.intensity.Override(lite?0f:(day?.062f:.039f));
        lookup.texture.Override(day?summerLut:autumnLut);
        lookup.contribution.Override(day?.96f:.93f);
        return true;
    }
    void LateUpdate()
    {
        var clock=TimeManager.Instance;
        var pipe=UniversalRenderPipeline.asset;
        if(!clock || !pipe){Restore();return;}
        bool next=clock.CurrentState==TimeManager.TimeState.Prosperity;
        Material expected=next?summerSky:autumnSky;
        activeTier=QualitySettings.GetQualityLevel();
        bool noShadows=!pipe.supportsMainLightShadows;
        if(!ready || day!=next || openLight!=noShadows || (expected && RenderSettings.skybox!=expected)){
            openLight=noShadows;
            Atmosphere(next);
        }
        Camera cam=Camera.main;
        if(!cam && boat && boat.isActiveAndEnabled)cam=boat;
        if(!cam && photo && photo.isActiveAndEnabled)cam=photo;
        var data=source;
        if(!cam || ((cam!=bound || !data) && !cam.TryGetComponent(out data))){Restore();return;}
#if GARDEN_PC_LOOK
        // URP's LDR lookup runs after tone mapping. Never apply it to the HDR grading path.
        deskWanted=!forceNeutral && !mobile && activeTier==2 && !noShadows && pipe.supportsHDR
            && pipe.colorGradingMode==ColorGradingMode.LowDynamicRange && pipe.colorGradingLutSize==32;
#endif
        if(!UpdateLut(cam.transform.position,pipe.colorGradingLutSize)){Restore();return;}
        if(source!=data){
            Restore();source=data;bound=cam;
            savedMask=source.volumeLayerMask;savedPost=source.renderPostProcessing;
            savedDither=source.dithering;
            source.volumeLayerMask=(savedPost?savedMask.value:0)|(1<<GradeLayer);
            source.renderPostProcessing=true;
            savedAA=source.antialiasing;savedQuality=source.antialiasingQuality;
        }
        int tier=activeTier;
        if(cameraTier!=tier){
            cameraTier=tier;
            // Desktop only. Treat cutout leaves, railings and single-sample photos.
            bool fine=!mobile && tier>=2 && savedAA==AntialiasingMode.None;
            source.antialiasing=fine?AntialiasingMode.SubpixelMorphologicalAntiAliasing:savedAA;
            source.antialiasingQuality=fine?AntialiasingQuality.High:savedQuality;
            source.dithering=!mobile && tier>0;
        }
        if(!volume.enabled)volume.enabled=true;
        if(primePending)Prime();
    }
    void Restore()
    {
        if(volume)volume.enabled=false;
        if(source){
            source.volumeLayerMask=savedMask;source.renderPostProcessing=savedPost;source.dithering=savedDither;
            source.antialiasing=savedAA;source.antialiasingQuality=savedQuality;
        }
        source=null;bound=null;cameraTier=-1;
    }
    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=PrepareCapture;
        Restore();
        if(owner!=this)return;
        owner=null;
        if(key){
            key.color=savedColor;key.intensity=savedIntensity;key.transform.rotation=savedRotation;
            key.shadows=savedShadows;key.shadowStrength=savedStrength;
        }
        var manager=SkyboxManager.Instance;
        if(ready && manager && manager.gameObject.scene==gameObject.scene && gameObject.scene.isLoaded){
            if(day)manager.SetProsperitySky();else manager.SetDecaySky();
        }
    }
    void OnDestroy()
    {
        if(summerLut)Destroy(summerLut);
        if(autumnLut)Destroy(autumnLut);
        if(summerSky)Destroy(summerSky);
        if(autumnSky)Destroy(autumnSky);
        if(settings){
            foreach(var item in settings.components)if(item)Destroy(item);
            settings.components.Clear();
            Destroy(settings);
        }
    }
}

