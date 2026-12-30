using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

// In-game reflection camera. Existing lake controllers still own all water heights.
public sealed class GardenPondLight : MonoBehaviour
{
    Renderer[] lakes;
    Material water;
    Camera mirror;
    RenderTexture target;
    readonly Plane[] frustum = new Plane[6];
    bool[] previousHide;
    Material[] previousWater;
    Texture2D shore;
    C0_G05.Banks banks;
    int previousMask;
    Matrix4x4 drawnVP;
    Camera lastCamera;
    bool offsetVP;

    // A reflected point lies beyond the visible surface. Reusing the last VP
    // unchanged anchors its image to the mud, then snaps it forward at refresh.
    // Shift the origin part way toward the old camera for the cached frames.
    // Start from the submitted VP every time. No accumulation, even on reversal.
    void Follow(Vector3 eye,float travel2)
    {
        if(travel2<.00000025f)
        {
            if(offsetVP){water.SetMatrix(VP,drawnVP);offsetVP=false;}
            return;
        }
        Vector3 d=(at-eye)*.76f;
        var vp=drawnVP;
        vp.m03+=vp.m00*d.x+vp.m01*d.y+vp.m02*d.z;
        vp.m13+=vp.m10*d.x+vp.m11*d.y+vp.m12*d.z;
        vp.m23+=vp.m20*d.x+vp.m21*d.y+vp.m22*d.z;
        vp.m33+=vp.m30*d.x+vp.m31*d.y+vp.m32*d.z;
        water.SetMatrix(VP,vp);
        offsetVP=true;
    }
    bool showing;
    void Reflection(bool show)
    {
        if(showing==show)return;
        showing=show;
        water.SetFloat(Enabled,show ? 1 : 0);
    }
    float lastJoin = -999f;
    static readonly int Season = Shader.PropertyToID("_Summer");
    static readonly int Join = Shader.PropertyToID("_JoinY");
    bool day,first=true;
    int last=-30;
    Vector3 at;
    Quaternion facing;
    float previousHeight=0;
    float lens;
    bool didLog;
    bool busy,disabledMirror;
    static readonly int VP=Shader.PropertyToID("_PondVP"),Enabled=Shader.PropertyToID("_HasReflection");
    void Start()
    {
        if (gameObject.scene.path != "Assets/Scenes/level0.unity") return;
        var roots = gameObject.scene.GetRootGameObjects();
        var shader=Resources.Load<Shader>("GardenGrade/RippleCourt");
        if(!shader || !shader.isSupported)return;
        // Both pairs of lake volumes live in C / 水. Keep a fallback for a reparented basin.
        var surfaces=new List<GardenLakeSurface>(4);
        foreach(var go in roots)
        {
            if(!go.name.StartsWith("C区",System.StringComparison.Ordinal))continue;
            var branch=go.transform.Find("水");
            if(branch)branch.GetComponentsInChildren(true,surfaces);
            if(surfaces.Count==4)break;
        }
        if(surfaces.Count!=4)
        {
            surfaces.Clear();
            var batch=new List<GardenLakeSurface>(4);
            foreach(var go in roots)
            {
                go.GetComponentsInChildren(true,batch);
                surfaces.AddRange(batch);
            }
        }
        var sheets=new List<Renderer>(4);
        foreach(var s in surfaces)if(s && s.TryGetComponent<Renderer>(out var sheet))sheets.Add(sheet);
        lakes=sheets.ToArray();
        water=new Material(shader){hideFlags=HideFlags.DontSave};
        water.SetTexture("_Ripple",Resources.Load<Texture2D>("GardenGrade/Wave"));
        previousHide = new bool[lakes.Length];
        previousWater = new Material[lakes.Length];
        for (int i=0;i<lakes.Length;i++)
        {
            previousWater[i]=lakes[i].sharedMaterial;
            lakes[i].sharedMaterial=water;
        }
        // The R8 shore field is sampled in world space by both water meshes.
        var map = Resources.Load<TextAsset>("C0_G05/Shore");
        if (map && map.GetData<byte>().Length == 192*432 && SystemInfo.SupportsTextureFormat(TextureFormat.R8))
        {
            shore = new Texture2D(192,432,TextureFormat.R8,false,true)
                {name="C0_G05 shore",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
            shore.SetPixelData(map.GetData<byte>(),0);
            shore.Apply(false,true);
            water.SetTexture("_Bank",shore);
        }
        banks = new C0_G05.Banks(roots,transform,water.GetTexture("_Ripple"),shore);
        Debug.Log("POND_QA lake count "+lakes.Length+" material "+(lakes.Length>0?lakes[0].sharedMaterial.name:"none"));
        RenderPipelineManager.beginCameraRendering+=Draw;
    }
    void OnEnable(){last=-100;disabledMirror=false;}
    void OnDisable(){if(water)Reflection(false);}
    void LateUpdate()
    {
        if (!water) return;
        bool next=TimeManager.Instance && TimeManager.Instance.CurrentState==TimeManager.TimeState.Prosperity;
        if(first || next!=day)
        {
            first=false;
            day=next;
            disabledMirror=false;
            last=-100;
            water.SetFloat(Season,day ? 1 : 0);
        }
        // Reuse the authoritative foot-probe heights, including partial repairs.
        float near=GardenLakeSurface.Depth(new Vector3(-4,0,-17));
        float far=GardenLakeSurface.Depth(new Vector3(-4,0,-54));
        if (float.IsNegativeInfinity(near) || float.IsNegativeInfinity(far)) return;
        float seam=(near+far)*.5f;
        if (Mathf.Abs(seam-lastJoin)>.0001f)
        {
            lastJoin=seam;
            water.SetFloat(Join,seam);
        }
        banks?.Update(day,near,far);
    }
    void Draw(ScriptableRenderContext ctx,Camera src)
    {
        if(!this || busy || !water || !src || src.cameraType!=CameraType.Game || src==mirror || !isActiveAndEnabled)return;
        if(!src.CompareTag("MainCamera") && src.name!="BoatCamera" && src.name!="PhotoCamera")return;
        if(disabledMirror)return;
        Vector3 eye=src.transform.position;
        if(eye.z>4 || eye.z< -129 || !UniversalRenderPipeline.asset){Reflection(false);return;}
        float height=-999f;
        GeometryUtility.CalculateFrustumPlanes(src,frustum);
        float nearest=99999f;
        foreach(var lake in lakes){
            if(!lake || !lake.enabled || !lake.gameObject.activeInHierarchy)continue;
            var box=lake.bounds;
            float level=box.max.y;
            if(level<-.09f || level>=eye.y-.025f)continue;
            // Test the visible sheet, not the two metre deep submerged volume.
            var middle=box.center;middle.y=level;
            var extents=box.extents;extents.y=.105f;
            box.center=middle;box.extents=extents;
            if(!GeometryUtility.TestPlanesAABB(frustum,box))continue;
            float score=box.SqrDistance(eye);
            if(score<nearest){nearest=score;height=level;}
        }
        if(height< -.09f || nearest>3800){Reflection(false);return;}
        bool lite=Application.isMobilePlatform || QualitySettings.GetQualityLevel()==0;
        // Overscan the mirror instead of fading the image edges to a flat sky colour.
        // Original centre sampling density stays at 320 / 848 pixels across.
        int visible=lite?320:848;
        int width=visible+(lite?16:32);
        float aspect=Mathf.Max(.1f,src.aspect);
        int h=Mathf.Clamp(Mathf.RoundToInt(width/aspect),112,832);
        int mask=src.cullingMask & ~((1<<5)|(1<<4));
        int delta=Time.frameCount-last;
        // A photo camera can borrow the current reflection if its view really matches.
        if(target && target.IsCreated() && target.width==width && target.height==h && previousMask==mask
            && !(Application.isEditor && Application.isBatchMode && src.targetTexture))
        {
            float distance2=(eye-at).sqrMagnitude;
            float angle=Quaternion.Angle(src.transform.rotation,facing);
            float lift=Mathf.Abs(height-previousHeight);
            float zoom=Mathf.Abs(src.fieldOfView-lens);
            bool still=distance2<.000036f && angle<.045f && lift<.004f && zoom<.015f;
            bool slow=distance2<.024f && angle<.9f && lift<.012f && zoom<.25f;
            bool cut=distance2>1.44f || angle>10f || lift>.085f || zoom>3;
            int period=still ? (lite?72:36) : slow ? (lite?7:4) : (lite?5:2);
            // Protect the first frame entering or leaving the boat. Limit the
            // exposure of the old edge during a quick pan on the low tier.
            if(!still && lastCamera!=src)cut=true;
            if(lite && angle>3f && delta>=2)cut=true;
            if(!cut && delta<period){Follow(eye,distance2);Reflection(true);return;}
        }
        if(!mirror){
            var g=new GameObject("Garden | Water reflection"){hideFlags=HideFlags.HideAndDontSave};
            mirror=g.AddComponent<Camera>();mirror.enabled=false;
            var data=mirror.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=false;data.renderShadows=false;data.volumeLayerMask=0;
            data.requiresColorOption=CameraOverrideOption.Off;data.requiresDepthOption=CameraOverrideOption.Off;
        }


        if(!target||!target.IsCreated()||target.width!=width||target.height!=h){
            if(target){target.Release();Destroy(target);}
            target=new RenderTexture(width,h,16,RenderTextureFormat.ARGB32){name="Garden.Reflection",filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
            target.Create();
        }
        previousMask=mask;
        at=eye;facing=src.transform.rotation;previousHeight=height;lens=src.fieldOfView;last=Time.frameCount;
        mirror.CopyFrom(src);
        mirror.enabled=false;mirror.cameraType=CameraType.Reflection;
        mirror.allowMSAA=false;mirror.allowHDR=false;
        mirror.useOcclusionCulling=false;mirror.cullingMask=mask;
        mirror.targetTexture=target;
        mirror.rect=new Rect(0,0,1,1);mirror.aspect=src.aspect;
        mirror.farClipPlane=Mathf.Min(src.farClipPlane,lite?67f:105f);
        mirror.clearFlags=CameraClearFlags.Skybox;
        var flip=Matrix4x4.identity;flip.m11=-1;flip.m13=2*height;
        var view=src.worldToCameraMatrix*flip;
        mirror.transform.SetPositionAndRotation(flip.MultiplyPoint3x4(eye),Quaternion.LookRotation(Vector3.Reflect(src.transform.forward,Vector3.up),Vector3.Reflect(src.transform.up,Vector3.up)));
        mirror.worldToCameraMatrix=view;
        var clipNormal=view.MultiplyVector(Vector3.up).normalized;
        var clipPosition=view.MultiplyPoint3x4(new Vector3(0,height+.018f,0));
        mirror.ResetProjectionMatrix();
        var guard=mirror.projectionMatrix;
        float shrink=(float)visible/width;
        guard.m00*=shrink;guard.m11*=shrink;
        mirror.projectionMatrix=guard;
        mirror.projectionMatrix=mirror.CalculateObliqueMatrix(new Vector4(clipNormal.x,clipNormal.y,clipNormal.z,-Vector3.Dot(clipPosition,clipNormal)));
        var inv=GL.invertCulling;
        busy=true;
        try{
            for(int k=0;k<lakes.Length;k++) if(lakes[k])
            {
                previousHide[k]=lakes[k].forceRenderingOff;
                lakes[k].forceRenderingOff=true;
            }
            GL.invertCulling=!inv;
            UniversalRenderPipeline.RenderSingleCamera(ctx,mirror);
            // Project the visible sheet through the original view. The mirrored
            // projection only matches it on the exact reflection plane. The far
            // sheet can be 11 cm lower and used to fold the roof at the seam.
            drawnVP=GL.GetGPUProjectionMatrix(mirror.projectionMatrix,true)*src.worldToCameraMatrix;
            lastCamera=src;
            offsetVP=false;
            water.SetMatrix(VP,drawnVP);
            if(!didLog){didLog=true;Debug.Log("POND_QA reflected "+src.name+" "+height+" mat "+lakes[0].sharedMaterial.name);}
            water.SetTexture("_Mirror",target);Reflection(true);
        }catch(Exception e){
            disabledMirror=true;Reflection(false);Debug.LogWarning("Garden mirror fallback: "+e.Message);
        }finally{
            GL.invertCulling=inv;
            for(int k=0;k<lakes.Length;k++) if(lakes[k])lakes[k].forceRenderingOff=previousHide[k];
            busy=false;
        }
    }
    void OnDestroy(){
        RenderPipelineManager.beginCameraRendering-=Draw;
        if(target){target.Release();Destroy(target);}
        if(mirror)Destroy(mirror.gameObject);
        banks?.Dispose();
        if(lakes!=null && previousWater!=null)
            for(int i=0;i<lakes.Length;i++)
                if(lakes[i] && lakes[i].sharedMaterial==water)lakes[i].sharedMaterial=previousWater[i];
        if(shore)Destroy(shore);
        if(water)Destroy(water);
    }
}

