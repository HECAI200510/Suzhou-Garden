using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

// Editor-only inspection of the existing scene. Positions between exhibits are
// sampled from the ground, not a claim that a player walked the entire distance.
[InitializeOnLoad]
public static class Chapter0Capture
{
    private const string Pending="Chapter0Capture03.Pending";
    private static readonly List<string> notes=new List<string>(), problems=new List<string>();
    private static IEnumerator route;
    private static double due;
    private static int frame;
    private static Move3D player;
    private static UniversalCamera camera;
    private static InventoryUI bag;
    private static AlbumManager album;
    private static TimeManager clock;
    private static PhotoSystem lens;
    private static int count;
    private static bool reached;
    private static string Root => Path.Combine(OutputBase,SetName,"route.txt");

    static Chapter0Capture()
    {
        EditorApplication.playModeStateChanged+=Mode;
        EditorApplication.update+=Step;
        Application.logMessageReceived+=Log;
    }

    private static void Log(string message,string trace,LogType type)
    {
        if(route==null || type==LogType.Log) return;
        if(type==LogType.Warning && !message.Contains("NavMesh") && !message.Contains("missing") &&
            !message.Contains("Failed to create agent") && !message.Contains("Unicode value")) return;
        if(problems.Count<20 && !problems.Contains(message)) problems.Add(message);
    }

    public static void Begin()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("For batch-mode review only");
        if(Directory.Exists(ReelRoot) && Directory.EnumerateFileSystemEntries(ReelRoot).Any())
            throw new IOException("Film directory already contains evidence. Choose another --folder.");
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/Scenes/level0.unity")throw new Exception("Wrong scene");
        SessionState.SetBool(Pending,true);
        SessionState.SetInt(Pending+"collapsed", PlayerPrefs.GetInt(GardenTutorialHud.CollapsedPreference,-1));
        SessionState.SetInt("Chapter0Capture03.Page",PlayerPrefs.GetInt(GardenTutorialHud.PagePreference,-1));
        EditorApplication.isPlaying=true;
    }

    private static void Mode(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false)) return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            ShaderUtil.allowAsyncCompilation=false;
            Application.runInBackground=true;
            Directory.CreateDirectory(Path.GetDirectoryName(Root));
            if(Environment.GetEnvironmentVariable("C0_LITE")=="1")QualitySettings.SetQualityLevel(0,true);
            StartReel();
            route=(UiCheck || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("C0_PROBE"))) ? Tour() : Morning();
            frame=Time.frameCount+3;
            due=EditorApplication.timeSinceStartup+3;
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending,false);
            int page=SessionState.GetInt("Chapter0Capture03.Page",-1);
            if(page<0) PlayerPrefs.DeleteKey(GardenTutorialHud.PagePreference);
            else PlayerPrefs.SetInt(GardenTutorialHud.PagePreference,page);
            int saved=SessionState.GetInt(Pending+"collapsed",-1);
            if(saved<0) PlayerPrefs.DeleteKey(GardenTutorialHud.CollapsedPreference);
            else PlayerPrefs.SetInt(GardenTutorialHud.CollapsedPreference,saved);
            PlayerPrefs.Save();
            EditorApplication.Exit(SessionState.GetInt("Chapter0Capture03.Exit",2));
        }
    }

    private static void Step()
    {
        if(route==null || !EditorApplication.isPlaying || Time.frameCount<frame || EditorApplication.timeSinceStartup<due) return;
        try
        {
            if(File.Exists(@"D:/Tripo/第零章协作/全停.flag"))throw new OperationCanceledException("STOP");
            if(route.MoveNext())
            {
                if(Convert.ToSingle(route.Current)<0){frame=Time.frameCount+1;due=0;return;}
                frame=Time.frameCount+2;
                due=EditorApplication.timeSinceStartup+Convert.ToSingle(route.Current);
                return;
            }
        }
        catch(Exception e){problems.Add(e.ToString());}
        route=null;
        File.WriteAllLines(Root,notes.Concat(problems));
        bool ok=problems.Count==0 && reached;
        Debug.Log(ok?"C0_SHOTS_OK":"C0_SHOTS_FAILED");
        SessionState.SetInt("Chapter0Capture03.Exit",ok?0:2);
        EditorApplication.isPlaying=false;
    }

    private static void Note(string s,bool passed=true)
    {
        string line=(passed?"OK  ":"--  ")+s;
        notes.Add(line);
        if(!passed) problems.Add("Missed "+s);
        File.WriteAllLines(Root,notes);
        Debug.Log("C0_SHOTS_VISIT "+line);
    }


    // The route itself remains a set of real gameplay checks. The shots below
    // pass only camera samples to URP, never input events or simulated E presses.
    private const int FilmWidth=1280, FilmHeight=720, FilmFps=24;
    private static int filmed;
    private static string ReelRoot => Path.GetDirectoryName(Root);
    private static string ShotLog => Path.Combine(ReelRoot,"shots.csv");
    private static readonly System.Reflection.BindingFlags HiddenInstance =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    private static readonly System.Reflection.FieldInfo ReflectionFrame =
        typeof(GardenPondLight).GetField("last",HiddenInstance);
    private static readonly System.Reflection.MethodInfo SetLocalGrade =
        typeof(GardenEraGrade).GetMethod("UpdateLut",HiddenInstance,null,new[]{typeof(Vector3),typeof(int)},null);

    private static void StartReel()
    {
        filmed=0;
        File.WriteAllText(ShotLog,"segment,frames,fps,width,height,jpeg_bytes,render_ms,era\n");
    }

    // Reuse one RT and one CPU buffer for each uninterrupted sequence. No
    // Editor update or timeScale change is necessary for a virtual dolly.
    private static IEnumerable<float> Sequence(Camera view,string name,int length,Action<int,float> pose)
    {
        if(!view)throw new InvalidOperationException("Missing camera for "+name);
        string folder=Path.Combine(ReelRoot,"frames",name);
        Directory.CreateDirectory(folder);
        Debug.Log("C0_SHOTS_BEGIN "+name+" frames="+length);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var lake=Object.FindObjectOfType<GardenPondLight>();
        var plants=Object.FindObjectOfType<GardenBotanyRig>();
        var cull=typeof(GardenBotanyRig).GetMethod("CullBorders",HiddenInstance);
        var next=typeof(GardenBotanyRig).GetField("nextCull",HiddenInstance);
        long bytes=0;
        var rt=new RenderTexture(FilmWidth,FilmHeight,24,RenderTextureFormat.ARGB32);
        Texture2D image=null;
        try
        {
            if(!rt.Create())throw new InvalidOperationException("No film render texture");
            image=new Texture2D(FilmWidth,FilmHeight,TextureFormat.RGB24,false);
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
            var pixels=new Rect(0,0,FilmWidth,FilmHeight);
            for(int i=0;i<length;++i)
            {
                var previous=RenderTexture.active;
                var oldTarget=view.targetTexture;
                var oldAspect=view.aspect;
                var oldRect=view.rect;
                var oldFov=view.fieldOfView;
                var oldMask=view.cullingMask;
                var eye=view.transform;
                // The boat can move the parent while the timeline is sampled.
                var oldLocal=eye.localPosition;
                var oldRotation=eye.localRotation;
                try
                {
                    if(File.Exists(@"D:/Tripo/第零章协作/全停.flag"))throw new OperationCanceledException("Stopped");
                    pose(i,length==1?0:(float)i/(length-1));
                    if(plants && cull!=null && next!=null){
                        next.SetValue(plants,0f);
                        cull.Invoke(plants,cull.GetParameters().Length==0 ? null : new object[]{view.transform.position});
                    }
                    view.targetTexture=rt;
                    view.rect=new Rect(0,0,1,1);
                    view.aspect=(float)FilmWidth/FilmHeight;
                    view.cullingMask=oldMask & ~(1<<5);
                    // A single Editor update normally shares one reflection.
                    // Invalidate the cache for each different virtual exposure.
                    if(lake && ReflectionFrame!=null)ReflectionFrame.SetValue(lake,-100);
                    if(i==0 && Environment.GetEnvironmentVariable("C0_VINES")=="1" &&
                       (name.StartsWith("G07_Exit") || name.StartsWith("G07_Inside") || name.StartsWith("G07_Framed")))
                        TraceVines(view,name);
                    if(i==0)RenderPipeline.SubmitRenderRequest(view,request);
                    RenderPipeline.SubmitRenderRequest(view,request);
                    RenderTexture.active=rt;
                    image.ReadPixels(pixels,0,0,false);
                }
                finally
                {
                    RenderTexture.active=previous;
                    view.targetTexture=oldTarget;
                    view.rect=oldRect;
                    view.aspect=oldAspect;
                    view.cullingMask=oldMask;
                    view.fieldOfView=oldFov;
                    eye.localPosition=oldLocal;
                    eye.localRotation=oldRotation;
                }
                // Encode straight from the CPU readback, with no GPU upload.
                byte[] jpg=image.EncodeToJPG(93);
                if(jpg==null || jpg.Length<256)throw new IOException("Empty JPEG in "+name);
                File.WriteAllBytes(Path.Combine(folder,i.ToString("D4")+".jpg"),jpg);
                bytes+=jpg.Length;
                if((!Check||name=="Repair") && i+1<length)yield return -1f;
            }
        }
        finally
        {
            if(lake && ReflectionFrame!=null)ReflectionFrame.SetValue(lake,-100);
            if(image)Object.DestroyImmediate(image);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
        watch.Stop();
        filmed+=length;
        string row=name+","+length+","+FilmFps+","+FilmWidth+","+FilmHeight+","+bytes+","+watch.ElapsedMilliseconds+","+TimeManager.Instance.CurrentState;
        File.AppendAllText(ShotLog,row+"\n");
        Debug.Log("C0_SHOTS_DONE "+row);
    }

    public static void Capture(Camera camera,string file,int width=1920,int height=1080)
    {
        CaptureAt(camera,file,width,height,.065f);
    }
    static void CaptureAt(Camera camera,string file,int width,int height,float offset,Action<Texture2D> inspect=null)
    {
        var overlays=UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras=overlays.Select(c=>c.worldCamera).ToArray();var distances=overlays.Select(c=>c.planeDistance).ToArray();
        var scalers=overlays.Select(c=>c.GetComponent<CanvasScaler>()).ToArray();var enabled=scalers.Select(s=>s && s.enabled).ToArray();var factors=overlays.Select(c=>c.scaleFactor).ToArray();
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);target.Create();
        var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var oldAspect=camera.aspect;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        try {
            camera.targetTexture=target;camera.aspect=(float)width/height;
            for(int i=0;i<overlays.Length;i++){
                if(scalers[i]) {scalers[i].enabled=false;var reference=scalers[i].referenceResolution;overlays[i].scaleFactor=scalers[i].screenMatchMode==CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(width/reference.x,height/reference.y) : Mathf.Pow(2,Mathf.Lerp(Mathf.Log(width/reference.x,2),Mathf.Log(height/reference.y,2),scalers[i].matchWidthOrHeight));}
                overlays[i].renderMode=RenderMode.ScreenSpaceCamera;overlays[i].worldCamera=camera;
                // Overlay UI normally ignores world depth. Keep this diagnostic camera-plane
                // conversion just beyond the near clip so the player cannot occlude the UI.
                overlays[i].planeDistance=camera.nearClipPlane+offset;
            }
            Canvas.ForceUpdateCanvases();
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            RenderPipeline.SubmitRenderRequest(camera,request);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            RenderTexture.active=target;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
            if(file!=null)File.WriteAllBytes(Path.Combine(ReelRoot,file),image.EncodeToPNG());
            inspect?.Invoke(image);
            if(UiCheck) UiGeometry(camera,file,offset,overlays);
        } finally {
            for(int i=0;i<overlays.Length;i++){overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;overlays[i].worldCamera=cameras[i];overlays[i].planeDistance=distances[i];overlays[i].scaleFactor=factors[i];if(scalers[i])scalers[i].enabled=enabled[i];}
            camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        }
    }


    static string OutputBase => Environment.GetEnvironmentVariable("C0_ROOT");
    static string SetName => Environment.GetEnvironmentVariable("C0_TAKE");
    static bool Check => Environment.GetEnvironmentVariable("C0_FILM")!="1";
    static bool UiCheck => Environment.GetEnvironmentVariable("C0_PROBE")=="ui";
    static void UiGeometry(Camera eye,string image,float offset,Canvas[] layers)
    {
        var path=Path.Combine(ReelRoot,"ui","text.tsv");
        var points=new Vector3[4];
        using(var sw=new StreamWriter(path,true)) {
            if(sw.BaseStream.Length==0)sw.WriteLine("image\tframe\tnear\tadded\tlayers\tcanvas\tlabel\tcaption\tfont\tculled\tminZ\tmaxZ\tx0\ty0\tx1\ty1");
            foreach(var text in Object.FindObjectsOfType<TextMeshProUGUI>()) {
                if(!text.isActiveAndEnabled || !text.canvas || !layers.Contains(text.canvas.rootCanvas))continue;
                text.rectTransform.GetWorldCorners(points);
                var ll=points.Select(p=>eye.WorldToScreenPoint(p)).ToArray();
                string caption=(text.text??"").Replace("\t"," ").Replace("\r"," ").Replace("\n"," ");
                sw.WriteLine(string.Join("\t",new object[]{image,Time.frameCount,eye.nearClipPlane,offset,layers.Length,text.canvas.rootCanvas.name,text.name,caption,text.font?text.font.name:"-",text.canvasRenderer.cull,
                    ll.Min(a=>a.z),ll.Max(a=>a.z),ll.Min(a=>a.x),ll.Min(a=>eye.pixelHeight-a.y),ll.Max(a=>a.x),ll.Max(a=>eye.pixelHeight-a.y)}));
            }
        }
    }
    static void Snap(string tag) {
        if(!UiCheck){Capture(Camera.main,tag+".png",1280,720);return;}
        var eye=Camera.main;
        var id=Time.frameCount;
        var pos=eye.transform.position;
        var rot=eye.transform.rotation;
        var lensAngle=eye.fieldOfView;
        var before=eye.targetTexture;
        var folder=Path.Combine(ReelRoot,"ui");
        Directory.CreateDirectory(folder);
        var manifest=Path.Combine(folder,"frames.tsv");
        if(!File.Exists(manifest))File.WriteAllText(manifest,"tag\twidth\theight\tframe\tnear\tmm\tcamera\tfile\n");
        foreach(int width in new[]{1280,1600}){
            // Reverse the sampling order on wide shots to rule out an incidental first draw.
            foreach(int mm in width==1280?new[]{1,65}:new[]{65,1}){
                string file="ui/"+tag+"-"+width+"-"+mm+".png";
                CaptureAt(eye,file,width,720,mm==65?.065f:.001f);
                if(eye.targetTexture!=before || eye.transform.position!=pos || eye.transform.rotation!=rot || eye.fieldOfView!=lensAngle || id!=Time.frameCount)
                    throw new InvalidOperationException("UI frame or pose drift "+file);
                File.AppendAllText(manifest,string.Join("\t",new object[]{tag,width,720,id,eye.nearClipPlane,mm,eye.GetInstanceID(),file})+"\n");
            }
        }
        Note("UI pose "+tag+" frame="+id);
    }
    static void Views(bool past, Camera view, GardenEraGrade grade, UniversalRenderPipelineAsset pipe){
        var path=Path.Combine(OutputBase,SetName+".csv");
        if(!File.Exists(path))return;
        foreach(var row in File.ReadAllLines(path).Skip(1)){
            if(string.IsNullOrWhiteSpace(row))continue;
            var cols=row.Split(',');
            if(cols[7]!="both" && cols[7]!=(past?"past":"now"))continue;
            var a=cols.Skip(1).Take(6).Select(f=>float.Parse(f,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var pos=new Vector3(a[0],a[1],a[2]);
            if(grade&&pipe&&SetLocalGrade!=null)SetLocalGrade.Invoke(grade,new object[]{pos,pipe.colorGradingLutSize});
            string label=cols[0]+(past?"":"Dry");
            Action<int,float> mount=(i,u)=>{
                view.transform.SetPositionAndRotation(pos,Quaternion.Euler(a[4],a[3],0));
                view.fieldOfView=a[5];
            };
            foreach(float t0 in Sequence(view,label,1,mount)){}
            if(!past && Environment.GetEnvironmentVariable("C0_VINES")=="1" &&
                (cols[0]=="G07_Exit"||cols[0]=="G07_Inside"||cols[0]=="G07_Framed")){
                var high=Object.FindObjectsOfType<LODGroup>(true).Where(q=>
                    q.transform.parent && q.transform.parent.name.StartsWith("tengwan(")
                    && q.transform.parent.TryGetComponent<MeshRenderer>(out var source)
                    && source.bounds.center.y>14).ToArray();
                Debug.Log("C0_VINES forced "+high.Length+" / "+label+" frame="+Time.frameCount);
                try{
                    foreach(var q in high)q.ForceLOD(0);
                    foreach(float t0 in Sequence(view,label+"_LOD0",1,mount)){}
                }finally{
                    foreach(var q in high)if(q)q.ForceLOD(-1);
                }
                foreach(float t0 in Sequence(view,label+"_AutoAgain",1,mount)){}
            }
        }
    }
    static IEnumerable<float> Roads(bool past){
        var view=Camera.main;
        var hidden=new List<Renderer>();
        var grade=Object.FindObjectOfType<GardenEraGrade>();
        var pipe=UniversalRenderPipeline.asset;
        try{
            foreach(var actor in new Component[]{player,Object.FindObjectOfType<Agent>()}){
              if(actor) foreach(var r in actor.GetComponentsInChildren<Renderer>(false)){
               if(!r||r.forceRenderingOff)continue;
               hidden.Add(r);r.forceRenderingOff=true;
              }
            }
            ScanBounds(past?"past":"dry");CheckBronze(past?"past":"dry");
            Views(past,view,grade,pipe);
            foreach(var s in File.ReadAllLines(Path.Combine(OutputBase,SetName+".txt"))){
                if(s.Length<2||s[0]=='#')continue;
                var args=s.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                if(args.Length!=16)throw new Exception("Bad shot "+s);
                var key=args[0]; if(!past && !new[]{"Gate","Forest","Wall","Circle","Dock","Borrow"}.Contains(key))continue;
                var a=args.Skip(1).Select(v=>float.Parse(v,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Vector3 start=new Vector3(a[1],a[2],a[3]),at0=new Vector3(a[4],a[5],a[6]),end=new Vector3(a[8],a[9],a[10]),at1=new Vector3(a[11],a[12],a[13]);
                if(grade&&pipe&&SetLocalGrade!=null)SetLocalGrade.Invoke(grade,new object[]{(start+end)*.5f,pipe.colorGradingLutSize});
                var fwd=(end-start);
                var side=Vector3.Cross(Vector3.up,fwd).normalized*Mathf.Min(.58f,fwd.magnitude*.092f);
                foreach(float t0 in Sequence(view,key+(past?"":"Dry"),Check?3:Mathf.RoundToInt(a[0]*24),(i,u)=>{
                 var t=u*.43f+Mathf.SmoothStep(0f,1f,u)*.57f;
                 var eye=Vector3.Lerp(start,end,t)+side*(t*(1-t)*4f);
                 var look=Vector3.Lerp(at0,at1,t);
                 view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
                 view.fieldOfView=Mathf.Lerp(a[7],a[14],t);
                }))yield return t0;
            }
        }finally{
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            if(grade)grade.SendMessage("LateUpdate",SendMessageOptions.DontRequireReceiver);
        }
    }
    static IEnumerable<string> SceneReport(){
        foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()){
            if(root.name.StartsWith("C0_")||root.name.Contains("Garden |")||root.name.StartsWith("G0"))
                yield return root.name+"="+root.GetComponentsInChildren<Renderer>(false).Length;
        }
    }
    // Editor-only. Never prime gameplay with extra camera readbacks before recording the cold path.
    static readonly List<string> phases=new List<string>();
    static readonly List<string> samples=new List<string>();
    struct ColdFrame { public int id, gc; public double ms; public string label; public float fade; public int era; }
    static readonly List<ColdFrame> coldFrames=new List<ColdFrame>(65536);
    static readonly List<string> poses=new List<string>();
    static long tick;
    static string phase="idle";
    static int lastFrame=-1;
    static void ProbeFrame(){
        if(phase=="idle" || Time.frameCount==lastFrame)return;
        var now=System.Diagnostics.Stopwatch.GetTimestamp();
        if(tick>0)coldFrames.Add(new ColdFrame {id=Time.frameCount,label=phase,ms=(now-tick)*1000.0/System.Diagnostics.Stopwatch.Frequency,gc=GC.CollectionCount(0),fade=clock && clock.fadePanel?clock.fadePanel.alpha:0,era=clock?(int)clock.CurrentState:-1});
        lastFrame=Time.frameCount; tick=now;
    }
    static void InvokeCold(string label, Action fn){
        phase=label;
        int before=Time.frameCount,gc=GC.CollectionCount(0);
        var w=System.Diagnostics.Stopwatch.StartNew();fn();w.Stop();
        var cam=Camera.main;
        phases.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0},{1},{2:F3},{3},{4},{5},{6}",label,before,w.Elapsed.TotalMilliseconds,GC.CollectionCount(0)-gc,
            cam?cam.pixelWidth:0,cam?cam.pixelHeight:0,QualitySettings.GetQualityLevel()));
    }
    static IEnumerable<float> Stand(string name,float x,float y,float z,float yaw,float pitch){
        if(camera.currentMode!=UniversalCamera.CameraMode.ThirdPerson)throw new InvalidOperationException("Expected third-person view");
        var origin=new Vector3(x,y,z);
        camera.currentY=pitch;
        player.Warp(origin,Quaternion.Euler(0,yaw,0));
        Physics.SyncTransforms();
        yield return .27f;
        var eye=Camera.main;
        if(name=="p07-Borrow"||name=="p07-Return")TraceVines(eye,name);
        poses.Add(name+","+QualitySettings.GetQualityLevel()+","+clock.CurrentState+","+player.transform.position.ToString("F3").Replace(",","/")+","+eye.transform.position.ToString("F3").Replace(",","/")+","+eye.transform.eulerAngles.ToString("F2").Replace(",","/")+","+eye.fieldOfView.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+","+Vector3.Distance(player.transform.position,origin).ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
        Snap(name);
    }
    // Third-person pose QA. No interaction, pickup, visibility state or scene writes survive the probe.
    static void ReadToolFrame(string id,int recorded,int width,MeshRenderer[] parts) {
        var eye=Camera.main;
        int frameId=Time.frameCount;
        var prior=parts.Select(r=>r.forceRenderingOff).ToArray();
        Color32[] visible=null,hidden=null,again=null;
        var output="tools/"+id+"-"+width+".png";
        CaptureAt(eye,output,width,720,.065f,t=>visible=t.GetPixels32());
        try {
            foreach(var part in parts)part.forceRenderingOff=true;
            CaptureAt(eye,null,width,720,.065f,t=>hidden=t.GetPixels32());
        } finally {
            for(int k=0;k<parts.Length;k++)parts[k].forceRenderingOff=prior[k];
        }
        CaptureAt(eye,null,width,720,.065f,t=>again=t.GetPixels32());
        if(frameId!=Time.frameCount)throw new InvalidOperationException("Tool frame changed");
        int ink=0,unstable=0,left=width,top=720,right=-1,bottom=-1;
        for(int i=0;i<visible.Length;i++){
            var a=visible[i];var b=hidden[i];var c=again[i];
            if(Math.Abs(a.r-c.r)>5||Math.Abs(a.g-c.g)>5||Math.Abs(a.b-c.b)>5){unstable++;continue;}
            if(Math.Abs(a.r-b.r)<12&&Math.Abs(a.g-b.g)<12&&Math.Abs(a.b-b.b)<12)continue;
            int x=i%width,y=719-i/width;
            left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);
            ink++;
        }
        var action=player.CurrentAction;
        string prompt=action==null?"":(action.GetPrompt()??"").Replace("\n"," ").Replace("\t"," ");
        var tr=eye.transform;
        string line=string.Join("\t",new object[]{id,recorded,frameId,clock.CurrentState,width,player.transform.position.ToString("F5"),tr.position.ToString("F5"),tr.eulerAngles.ToString("F3"),eye.fieldOfView,
            prompt,parts.Length,ink,unstable,ink==0?"":left.ToString(),ink==0?"":top.ToString(),ink==0?"":right.ToString(),ink==0?"":bottom.ToString(),output});
        File.AppendAllText(Path.Combine(ReelRoot,"tools","report.tsv"),line+"\n");
    }
    static IEnumerable<float> ToolViews() {
        var source=Path.Combine(OutputBase,SetName+"-tools.tsv");
        if(!File.Exists(source))yield break;
        var folder=Path.Combine(ReelRoot,"tools");Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"report.tsv"),"id\trecorded\tframe\tera\twidth\tplayer\teye\tangles\tfov\tprompt\tmeshes\tdeltaPixels\tdriftPixels\tleft\ttop\tright\tbottom\tfile\n");
        var eye=Camera.main;var originalFov=eye.fieldOfView;
        foreach(string line in File.ReadAllLines(source)){
            if(string.IsNullOrWhiteSpace(line))continue;
            var cols=line.Split('\t');
            int recorded=int.Parse(cols[2]);
            var n=cols.Skip(3).Select(z=>float.Parse(z,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var era=cols[1]=="past"?TimeManager.TimeState.Prosperity:TimeManager.TimeState.Decay;
            if(clock.CurrentState!=era){clock.ApplyState(era);yield return .65f;}
            if(camera.currentMode!=UniversalCamera.CameraMode.ThirdPerson||clock.CurrentState!=era)throw new InvalidOperationException("Tool player state");
            foreach(bool exact in recorded>0?new[]{false,true}:new[]{false}){
                var tag=cols[0]+(exact?"-T"+recorded:"");
                var pos=exact?new Vector3(n[5],n[6],n[7]):new Vector3(n[0],n[1],n[2]);
                var turn=exact?new Quaternion(n[8],n[9],n[10],n[11]):Quaternion.Euler(0,n[3],0);
                camera.currentY=n[4];player.Warp(pos,turn);Physics.SyncTransforms();
                if(exact)camera.currentX=new Quaternion(n[15],n[16],n[17],n[18]).eulerAngles.y;
                yield return .32f;
                // Use the recorded player orientation and eye only for the additional Track1 view.
                var priorPos=eye.transform.position;var priorRot=eye.transform.rotation;
                try {
                    if(exact){
                        eye.transform.SetPositionAndRotation(new Vector3(n[12],n[13],n[14]),new Quaternion(n[15],n[16],n[17],n[18]));
                        eye.fieldOfView=n[19];
                    }
                    string asset=tag.StartsWith("p10-Study",StringComparison.Ordinal)?"lamp":
                        tag.StartsWith("p10-Cut",StringComparison.Ordinal)?"creeper":
                        tag.IndexOf("broom",StringComparison.OrdinalIgnoreCase)>=0?"broom":"shears";
                    var parts=Object.FindObjectsOfType<MeshRenderer>().Where(a=>
                        (a.name=="器物 / "+asset || (a.name=="远景" && a.transform.parent && a.transform.parent.name=="器物 / "+asset))
                        && (a.bounds.center.y>10)==(pos.y>10)).ToArray();
                    foreach(int width in new[]{1280,1600})ReadToolFrame(tag,exact?recorded:0,width,parts);
                } finally {eye.fieldOfView=originalFov;eye.transform.SetPositionAndRotation(priorPos,priorRot);}
                yield return -1f;
            }
        }
        player.ReturnToGate();
        Note("Tools third-person frame pairs");
    }

    static IEnumerable<float> Traverse(bool past){
        if(!past){
            foreach(float f in Stand("p02-Rubble",1.01f,.72f,7.45f,178,17))yield return f;
            foreach(float f in Stand("p02-Way",1.01f,.72f,2.97f,176,14))yield return f;
            foreach(float f in Stand("p04-Fragment",-1.88f,.72f,-.9f,222,20))yield return f;
            foreach(float f in Stand("p04-Tree",-2.33f,.72f,-2.95f,220,23))yield return f;
            foreach(float f in Stand("p04-Window",-5.27f,.72f,-3.63f,-31,7))yield return f;
            foreach(float f in Stand("p05-Shore",-8.59f,.72f,-22.37f,-48,14))yield return f;
            foreach(float f in Stand("p06-Tea",-14.60f,2.33f,-16.30f,162,7))yield return f;
            foreach(float f in Stand("p06-Plaque",.80f,1.79f,-23.08f,119,3))yield return f;
            foreach(float f in Stand("p05-Dock",.80f,1.79f,-25.32f,182,9))yield return f;
            foreach(float f in Stand("p04-Arch",-5.89f,1.87f,-72.65f,158,8))yield return f;
            foreach(float f in Stand("p03-Path",.06f,1.92f,-89.30f,-169,13))yield return f;
            foreach(float f in Stand("p03-Dial",-2.32f,1.92f,-98.04f,-165,18))yield return f;
            foreach(float f in Stand("p07-Borrow",3.57f,16.36f,-120.91f,-31,22))yield return f;
            foreach(float f in Stand("p07-Return",3.48f,16.36f,-122.1f,174,7))yield return f;
            foreach(float f in Stand("p08-Gate",5.04f,1.92f,-131.11f,171,4))yield return f;
            foreach(float f in Stand("p08-Ink",5.27f,1.87f,-133.90f,171,12))yield return f;
        }else{
            foreach(float f in Stand("p02-Broom",3.60f,.72f,7.43f,-39,21))yield return f;
            foreach(float f in Stand("p05-Water",.80f,1.79f,-25.32f,182,8))yield return f;
            foreach(float f in Stand("p07-Peak",3.57f,16.36f,-120.91f,-31,15))yield return f;
        }
        player.ReturnToGate();
        camera.currentY=16;
        camera.SnapToPlayer();
        yield return .45f;
    }
    // Batch-only scene lifecycle QA. Pickups use gameplay callbacks, not a navigation test.
    static readonly List<string> loopStats=new List<string>{
        "step,scene,quality,era,album,held,used,pickups,vines,roots,lamps,stones,activeGameObjects,activeRenderers,meshes,materials,texture2d,renderTexture,audioSources,profilerBytes,managedBytes,gc0"
    };
    static SortedDictionary<string,int> loopStart;
    static string PhotoProof(PhotoData shot){
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            string proof=shot.photoID;
            foreach(var key in new[]{"full","thumbnail"}){
                var b=typeof(PhotoData).GetField(key,HiddenInstance).GetValue(shot) as byte[];
                if(b==null || b.Length<48)throw new InvalidDataException("Empty "+key);
                proof+="|"+b.Length+"|"+BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");
            }
            return proof;
        }
    }
    static RubbleInteraction[] Vines(){
        return Object.FindObjectsOfType<RubbleInteraction>(true).Where(v=>v.requiredTool && v.requiredTool.id=="tool_clean1").OrderBy(v=>v.name).ToArray();
    }
    static void BeforeAfterDraw(string step,string when) {
        var active=Resources.FindObjectsOfTypeAll<Renderer>().Where(r=>r.gameObject.scene.IsValid() && r.gameObject.activeInHierarchy).ToArray();
        var path=Path.Combine(ReelRoot,"firstdraw.tsv");
        if(!File.Exists(path))File.WriteAllText(path,"step\twhen\tframe\tplayerEye\tenabledCount\tname\tid\tenabled\tforcedOff\tdistance\n");
        var eye=Camera.main.transform.position;
        var count=active.Count(r=>r.enabled);
        foreach(var v in active.Where(r=>r.name.EndsWith(" | stubble")||r.name.EndsWith(" | outer verge")).OrderBy(r=>r.name)){
            File.AppendAllText(path,string.Join("\t",new object[]{step,when,Time.frameCount,eye.ToString("F4"),count,v.name,v.GetInstanceID(),v.enabled,v.forceRenderingOff,
                Mathf.Sqrt(v.bounds.SqrDistance(eye)).ToString("F3",System.Globalization.CultureInfo.InvariantCulture)})+"\n");
        }
    }
    static void AuditResidency(string step){
        var active=Resources.FindObjectsOfTypeAll<GameObject>().Where(x=>x.activeInHierarchy&&x.scene.IsValid()).ToArray();
        var render=Resources.FindObjectsOfTypeAll<Renderer>().Where(x=>x.gameObject.scene.IsValid()&&x.gameObject.activeInHierarchy&&x.enabled).ToArray();
        var mesh=Resources.FindObjectsOfTypeAll<Mesh>();
        var mat=Resources.FindObjectsOfTypeAll<Material>();
        var tex=Resources.FindObjectsOfTypeAll<Texture2D>();
        var rt=Resources.FindObjectsOfTypeAll<RenderTexture>();
        var stock=InventoryManager.Instance;
        var roots=active.Count(x=>x.name=="Garden | Era lighting");
        var lamps=render.Count(x=>x.name=="器物 / lamp");
        var stones=render.Count(x=>x.name=="器物 / stone");
        loopStats.Add(string.Join(",",new object[]{step,UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle,
            QualitySettings.GetQualityLevel(),TimeManager.Instance.CurrentState,AlbumManager.Instance.savedPhotos.Count,stock.inventory.Count,stock.Used.Count(),
            Object.FindObjectsOfType<ItemPickup>(true).Length,Vines().Length,roots,lamps,stones,
            active.Length,render.Length,mesh.Length,mat.Length,tex.Length,rt.Length,Object.FindObjectsOfType<AudioSource>().Length,
            UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),GC.GetTotalMemory(false),GC.CollectionCount(0)}));
        File.WriteAllLines(Path.Combine(ReelRoot,"residency.csv"),loopStats);
        if(step=="resume1"||step=="resume4"){
            var groups=new SortedDictionary<string,int>();
            foreach(Object[] set in new Object[][]{render,mesh,mat,tex,rt}){
                foreach(var x in set){
                    if(EditorUtility.IsPersistent(x))continue;
                    string key=x.GetType().Name+"\t"+x.name.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
                    int n;groups.TryGetValue(key,out n);groups[key]=n+1;
                }
            }
            if(step=="resume1")loopStart=groups;
            else{
                var report=new List<string>{"type\tresource\tfirst\tfourth\tdelta"};
                foreach(var key in groups.Keys.Union(loopStart.Keys)){
                    int a,b;loopStart.TryGetValue(key,out a);groups.TryGetValue(key,out b);
                    if(a!=b)report.Add(key+"\t"+a+"\t"+b+"\t"+(b-a));
                }
                File.WriteAllLines(Path.Combine(ReelRoot,"resource-growth.tsv"),report);
                loopStart=null;
            }
        }
        Debug.Log("C0_RELOAD "+loopStats.Last());
    }
    static void TraceVines(Camera eye,string pose){
        var rows=new List<string>();
        var planes=GeometryUtility.CalculateFrustumPlanes(eye);
        foreach(var x in Object.FindObjectsOfType<MeshRenderer>(true)){
            string name=x.name;
            if(!(name.StartsWith("tengwan(") || name=="器物 / creeper" || name=="器物 / ivy" ||
             (name=="远景"&&x.transform.parent && (x.transform.parent.name.EndsWith("creeper")||x.transform.parent.name.EndsWith("ivy")))))continue;
            var parent=x.transform;string route=x.name;
            while((parent=parent.parent))route=parent.name+"/"+route;
            var level=x.GetComponentInParent<LODGroup>(true);
            var filter=x.GetComponent<MeshFilter>();
            string id=filter&&filter.sharedMesh ? filter.sharedMesh.name : "-";
            var row=string.Join("\t",new object[]{pose,eye.transform.position.ToString("F2"),eye.fieldOfView,
              route,id,x.transform.position.ToString("F2"),x.gameObject.activeInHierarchy,x.enabled,x.forceRenderingOff,
              GeometryUtility.TestPlanesAABB(planes,x.bounds),x.bounds.center.ToString("F2"),x.bounds.size.ToString("F2"),
              level?level.size.ToString("F4"):"-",level?level.transform.TransformPoint(level.localReferencePoint).ToString("F2"):"-",
              level?level.transform.lossyScale.ToString("F4"):"-"});
            rows.Add(row);
        }
        var dest=Path.Combine(ReelRoot,"vines.tsv");
        if(!File.Exists(dest))File.WriteAllText(dest,"pose\teye\tfov\tpath\tmesh\tposition\tactive\tenabled\tforcedOff\tfrustum\tcenter\tsize\tlodSize\tlodCenter\tscale\n");
        File.AppendAllLines(dest,rows);
    }
    static IEnumerable<float> Revisit(){
        var invariant=System.Globalization.CultureInfo.InvariantCulture;
        string origin=GardenJournal.PreviewFile;
        if(!Application.isBatchMode||!Path.GetFileName(Path.GetDirectoryName(origin)).StartsWith("GardenVisitPreview-"))
            throw new InvalidOperationException("Expected private batch journal");
        var resumeRows=new List<string>{"step,return_ms,untilPlaying_ms,gcReturn,gcResume"};
        var initial=Object.FindObjectsOfType<ItemPickup>(true);
        string[] parts=Object.FindObjectsOfType<FragmentCombineInteract>(true).Single(o=>o.requiredFragments.Count==7)
            .requiredFragments.Select(x=>x.id).OrderBy(x=>x).ToArray();
        int pristine=initial.Length;
        var vines=Vines();
        if(vines.Length!=2)throw new InvalidOperationException("Expected two separate vine gates, found "+vines.Length);
        string survivor=vines[1].name;
        string[] held=parts.Take(3).Concat(new[]{"tool_clean1"}).ToArray();
        var photo=PhotoProof(AlbumManager.Instance.savedPhotos.Single());
        File.WriteAllText(Path.Combine(ReelRoot,"photo-proof.txt"),photo);
        Note("Prepared partial visit and independent vine targets",held.Distinct().Count()==4&&parts.Distinct().Count()==7);
        foreach(var id in held){
            var pickup=initial.First(x=>x && x.itemToAdd && x.itemToAdd.id==id);
            pickup.OnInteract();yield return -1f;
        }
        VinePairView("start");vines[0].OnInteract();yield return .2f;VinePairView("one");
        var dial=Object.FindObjectsOfType<RotatePuzzleInteraction>(true).OrderBy(o=>o.rewardItem.id).First();
        string dialID=dial.rewardItem.id;
        var angles=dial.Angles();
        for(int i=0;i<angles.Length;i++)angles[i]=(i+1)*45f%360f;
        dial.RestoreAngles(angles,false);
        yield return .6f;
        AuditResidency("seed");ReadWall("seed");OwnershipProbe("seed");CheckBronze("seed");
        for(int i=1;i<=5;i++){
            bool resume=i<=4;
            string step=resume?"resume"+i:"new";
            int old=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            var pause=Object.FindObjectOfType<GardenPause>();pause.Open();
            yield return .12f;
            if(!pause.IsOpen)throw new InvalidOperationException("Pause failed "+step);
            int gc0=GC.CollectionCount(0);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            typeof(GardenPause).GetMethod("GoHome",HiddenInstance).Invoke(pause,new object[]{i==1});
            StartPanel menu=null;
            while(timer.ElapsedMilliseconds<30000){
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle!=old){
                    menu=Object.FindObjectOfType<StartPanel>();
                    if(menu&&menu.start&&menu.isActiveAndEnabled)break;
                }
                yield return -1f;
            }
            double homeMs=timer.Elapsed.TotalMilliseconds;
            int homeGc=GC.CollectionCount(0)-gc0;
            if(!menu||UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle==old)throw new TimeoutException(step+" return to menu");
            yield return 1.2f;
            if(GardenJournal.PreviewFile!=origin || !File.Exists(origin))throw new InvalidOperationException("Changed journal path");
            if(i==1||i==5)MenuAudit("continue"+i);
            var button=resume?menu.transform.Find("Resume visit").GetComponent<Button>():menu.start;
            if(!button || !button.gameObject.activeInHierarchy)throw new InvalidOperationException("Missing button "+step);
            gc0=GC.CollectionCount(0);timer.Restart();
            button.onClick.Invoke();
            while(!GardenUiInput.Playing&&timer.ElapsedMilliseconds<10000)yield return -1f;
            timer.Stop();
            if(!GardenUiInput.Playing)throw new TimeoutException(step+" not playing");
            resumeRows.Add(step+","+homeMs.ToString("F3",invariant)+","+timer.Elapsed.TotalMilliseconds.ToString("F3",invariant)+","+homeGc+","+(GC.CollectionCount(0)-gc0));
            File.WriteAllLines(Path.Combine(ReelRoot,"reentry.csv"),resumeRows);
            yield return 1.5f;
            var stock=InventoryManager.Instance;
            var live=Object.FindObjectsOfType<ItemPickup>(true);
            var actual=live.Where(x=>x.itemToAdd&&parts.Contains(x.itemToAdd.id)).Select(x=>x.itemToAdd.id).OrderBy(x=>x).ToArray();
            var remaining=Vines();
            var record=AlbumManager.Instance.savedPhotos;
            Note(step+" photos and thumbnails",resume?record.Count==1&&PhotoProof(record.Single())==photo:record.Count==0);
            Note(step+" inventory",stock.inventory.Select(x=>x.id).OrderBy(x=>x).SequenceEqual((resume?held:new string[0]).OrderBy(x=>x))&&!stock.Used.Any());
            Note(step+" remaining fragments",actual.SequenceEqual(resume?parts.Skip(3):parts));
            Note(step+" vine gates",resume?remaining.Length==1&&remaining[0].name==survivor:remaining.Length==2);
            if(resume){
                var current=Object.FindObjectsOfType<RotatePuzzleInteraction>(true).Single(x=>x.rewardItem.id==dialID).Angles();
                Note(step+" dial angles",current.Length==angles.Length&&current.Select((v,k)=>Mathf.Abs(Mathf.DeltaAngle(v,angles[k]))<.2f).All(x=>x));
            }else Note("new pickup count",live.Length==pristine);
            AuditResidency(step);ReadWall(step);OwnershipProbe(step);
            BeforeAfterDraw(step,"pre");
            CaptureAt(Camera.main,null,1280,720,.065f);
            BeforeAfterDraw(step,"post");
            TraceVines(Camera.main,step);
            if(i==1||i==4||!resume)Snap("revisit-"+step);
            if(i==4 && remaining.Length==1){
                VinePairView("resume4");remaining[0].OnInteract();yield return .4f;
                Note("second vine removed",Vines().Length==0);VinePairView("bothCut");
            }
            if(!resume)VinePairView("new");
        }
    }


    static string InvalidBounds(Bounds bounds){
        var s=bounds.size;var c=bounds.center;
        foreach(float v in new[]{c.x,c.y,c.z,s.x,s.y,s.z})if(float.IsNaN(v)||float.IsInfinity(v))return "nonfinite";
        if(s.x==0f&&s.y==0f&&s.z==0f)return "all-zero";
        return "";
    }
    static void ScanBounds(string state){
        var rows=new List<string>{"state\tpath\tmesh\tverts\tindices\tlocal\tworld\tlocalIssue\tworldIssue\tactive"};
        int count=0,issues=0,inactive=0,flat=0;
        foreach(var item in Object.FindObjectsOfType<Renderer>(true)){
            Mesh mesh=null;
            if(item is SkinnedMeshRenderer skin)mesh=skin.sharedMesh;
            else if(item is MeshRenderer && item.TryGetComponent<MeshFilter>(out var filter))mesh=filter.sharedMesh;
            if(!mesh || mesh.vertexCount<3 || !item.gameObject.scene.IsValid())continue;
            ulong idx=0;
            for(int k=0;k<mesh.subMeshCount;k++){
                var kind=mesh.GetTopology(k);
                if(kind==MeshTopology.Triangles || kind==MeshTopology.Quads)idx+=mesh.GetIndexCount(k);
            }
            if(idx<3)continue;
            bool shown=item.gameObject.activeInHierarchy&&item.enabled&&!item.forceRenderingOff;
            var local=mesh.bounds;var world=item.bounds;
            string a=InvalidBounds(local),b=InvalidBounds(world);
            if(shown)count++;
            if(a=="" && b==""){
                if(shown && (local.size.x==0||local.size.y==0||local.size.z==0))flat++;
                continue;
            }
            if(shown)issues++;else inactive++;
            var t=item.transform;string route=t.name;while((t=t.parent))route=t.name+"/"+route;
            rows.Add(string.Join("\t",new object[]{state,route,mesh.name,mesh.vertexCount,idx,local.size.ToString("G8"),world.size.ToString("G8"),a,b,shown}));
        }
        File.WriteAllLines(Path.Combine(ReelRoot,"mesh-"+state+".tsv"),rows);
        string report=state+" checked="+count+" issue="+issues+" flatOK="+flat+" hiddenReview="+inactive;
        File.AppendAllText(Path.Combine(ReelRoot,"mesh-check.txt"),report+"\n");
        Debug.Log("C0_MESH "+report);
        if(issues>0)Debug.LogWarning("C0_MESH_BOUNDS review "+report);
    }


    // Keep only primitive IDs and labels between scenes; a diagnostic must not pin Unity objects.
    static HashSet<int> previousIds;
    static string SafeKey(string s){return (s??"").Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');}
    static void OwnershipProbe(string step){
        var owners=new Dictionary<int,string>();
        void RegisterOwner(Object asset,string originName){
            if(!asset)return;
            int key=asset.GetInstanceID();
            if(!owners.ContainsKey(key))owners.Add(key,originName);
        }
        foreach(var renderer in Object.FindObjectsOfType<Renderer>(true)){
            if(!renderer || !renderer.gameObject.scene.IsValid())continue;
            var path=renderer.gameObject.scene.name+"/"+renderer.transform.root.name+"/"+renderer.name;
            if(renderer.TryGetComponent<MeshFilter>(out var f))RegisterOwner(f.sharedMesh,path);
            if(renderer is SkinnedMeshRenderer sk)RegisterOwner(sk.sharedMesh,path);
            foreach(var material in renderer.sharedMaterials){
                if(!material || EditorUtility.IsPersistent(material) || owners.ContainsKey(material.GetInstanceID()))continue;
                RegisterOwner(material,path);
                foreach(var field in material.GetTexturePropertyNames())RegisterOwner(material.GetTexture(field),path+"/"+material.name+"/"+field);
            }
        }
        var live=new HashSet<int>();
        var lines=new List<string>{"stage\tclass\tname\tid\tflags\towner\tnewSincePrevious\tnativeBytes"};
        foreach(Object[] assets in new Object[][]{Resources.FindObjectsOfTypeAll<Mesh>(),Resources.FindObjectsOfTypeAll<Material>(),Resources.FindObjectsOfTypeAll<Texture2D>()}){
            foreach(var x in assets){
                if(!x||EditorUtility.IsPersistent(x))continue;
                int id=x.GetInstanceID();live.Add(id);
                string owner;owners.TryGetValue(id,out owner);
                lines.Add(string.Join("\t",new object[]{step,x.GetType().Name,SafeKey(x.name),id,x.hideFlags,SafeKey(owner??"(no scene renderer)"),
                 previousIds==null?"baseline":previousIds.Contains(id)?"retained":"new",UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(x)}));
            }
        }
        previousIds=live;
        string folder=Path.Combine(ReelRoot,"ownership");Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder,step+".tsv"),lines);
    }
    static void VinePairView(string step){
        var eye=Camera.main;
        foreach(float ignored in Sequence(eye,"pair-"+step,1,(i,t)=>{
            var origin=new Vector3(3.60f,17.30f,-122.83f);
            var aim=new Vector3(3.72f,16.85f,-120.25f);
            eye.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(aim-origin));eye.fieldOfView=64;
        })){}
    }
    static string intactName;
    static void CheckBronze(string step){
        var logFile=Path.Combine(ReelRoot,"bronze.tsv");
        if(!File.Exists(logFile))File.WriteAllText(logFile,"step\tobject\tmaterial\tshader\tsupported\tactive\tid\n");
        int linked=0,active=0;
        foreach(var renderer in Object.FindObjectsOfType<MeshRenderer>(true)){
            var mat=renderer.sharedMaterial;
            if(!mat || !mat.name.StartsWith("G03.")||!mat.shader||mat.shader.name!="Chapter0/G03/FourSeasons")continue;
            var visible=renderer.gameObject.activeInHierarchy&&renderer.enabled&&!renderer.forceRenderingOff;
            if(visible)active++;
            if(mat.shader.isSupported)linked++;
            File.AppendAllText(logFile,string.Join("\t",new object[]{step,renderer.name,mat.name,mat.shader.name,mat.shader.isSupported,visible,mat.GetInstanceID()})+"\n");
        }
        Debug.Log("C0_BRONZE "+step+" linked="+linked+" active="+active);
    }
    static IEnumerable<float> CheckHiddenInlay(){
        var artistic=Object.FindObjectOfType<Court02.Entrance02>();
        var original=Object.FindObjectOfType<GardenGateInlay>();
        if(!artistic||!original)throw new InvalidOperationException("Missing inlay components");
        var type=typeof(GardenGateInlay);
        var faces=(MeshRenderer[])type.GetField("faces",HiddenInstance).GetValue(original);
        var tile=type.GetField("tile",HiddenInstance);
        bool hidden=faces.Length==2&&faces.All(f=>f&&f.forceRenderingOff);
        var unpainted=!(tile.GetValue(original) as Material);
        Note("G02 masks both insets without painting the hidden relief",hidden&&unpainted);
        if(!hidden)yield break;
        try{
            artistic.enabled=false;
            yield return .12f;
            var applied=tile.GetValue(original) as Material;
            Note("original gate fallback restored on demand",applied&&faces.All(f=>f&&!f.forceRenderingOff&&f.sharedMaterials[1]==applied));
        }finally{if(artistic)artistic.enabled=true;}
        yield return .12f;
        Note("G02 masks both insets again",faces.All(f=>f&&f.forceRenderingOff));
    }
    static void ReadWall(string step){
        var wall=Object.FindObjectOfType<AlembicPhotoEventListener>(true);
        if(wall&&wall.obj)intactName=wall.obj.name;
        GameObject completed=wall?wall.obj:null;
        if(!completed && !string.IsNullOrEmpty(intactName)){
            var target=Object.FindObjectsOfType<Transform>(true).FirstOrDefault(t=>t.name==intactName);
            if(target)completed=target.gameObject;
        }
        var file=Path.Combine(ReelRoot,"wall.tsv");
        if(!File.Exists(file))File.WriteAllText(file,"step\tlistenerId\tlistenerActive\tcompletedObject\tcompletedActive\tabcTime\tclock\tmesh\tid\tlocalCenter\tlocalSize\tworldCenter\tworldSize\tphase\tmaterial\tvisible\tframe\n");
        var abcTime=wall&&wall.abcPlayer?wall.abcPlayer.CurrentTime.ToString("F4",System.Globalization.CultureInfo.InvariantCulture):"-";
        var rows=new List<string>();
        foreach(var data in Object.FindObjectsOfType<MeshFilter>(true)){
            var mesh=data.sharedMesh;
            if(!mesh)continue;
            bool original=wall && data.transform.IsChildOf(wall.transform);
            bool intact=completed && data.transform.IsChildOf(completed.transform);
            if(!original && !intact && !(mesh.name.Contains("照壁") && mesh.name.Contains("G02")))continue;
            var rend=data.GetComponent<MeshRenderer>();var look=rend?rend.sharedMaterial:null;
            var progress=look&&look.HasProperty("_Phase")?look.GetFloat("_Phase").ToString("F4",System.Globalization.CultureInfo.InvariantCulture):"-";
            rows.Add(string.Join("\t",new object[]{step,wall?wall.GetInstanceID():0,wall&&wall.isActiveAndEnabled,completed?completed.name:"-",
                completed&&completed.activeInHierarchy,abcTime,wall?wall.RepairProgress.ToString("F4"):"-",mesh.name,mesh.GetInstanceID(),
                mesh.bounds.center.ToString("F4"),mesh.bounds.size.ToString("F4"),rend?rend.bounds.center.ToString("F3"):"-",
                rend?rend.bounds.size.ToString("F3"):"-",progress,look?look.GetInstanceID():0,
                rend&&rend.enabled&&!rend.forceRenderingOff&&rend.gameObject.activeInHierarchy,Time.frameCount}));
        }
        File.AppendAllLines(file,rows);
        Debug.Log("C0_WALL "+step+" records="+rows.Count+" abc="+abcTime+" working="+AlembicPhotoEventListener.IsRepairing);
    }
    static IEnumerable<float> SecondRepair(){
        var eye=UniversalCamera.Instance;
        var capture=Object.FindObjectOfType<PhotoSystem>();
        ReadWall("new-before");Snap("wall-new");
        eye.SendMessage("SwitchMode");yield return 1.4f;
        var point=new Vector3(2.36f,1.42f,10.52f);
        Camera.main.transform.SetPositionAndRotation(point,Quaternion.LookRotation(new Vector3(2.38f,.87f,7.98f)-point));
        capture.CheckSubjects();
        capture.TakePhoto();
        double deadline=EditorApplication.timeSinceStartup+8;
        while(AlbumManager.Instance.savedPhotos.Count<1&&EditorApplication.timeSinceStartup<deadline)yield return -1f;
        Note("new capture recorded once",AlbumManager.Instance.savedPhotos.Count==1);
        yield return .35f;
        if(eye.currentMode==UniversalCamera.CameraMode.Photo)eye.SendMessage("SwitchMode");
        yield return 2.9f;
        ReadWall("new-mid");Snap("wall-mid");
        deadline=EditorApplication.timeSinceStartup+15;
        while(AlembicPhotoEventListener.IsRepairing&&EditorApplication.timeSinceStartup<deadline)yield return .10f;
        yield return .55f;
        ReadWall("new-after");Snap("wall-repaired");
        Note("new repair reached end",!AlembicPhotoEventListener.IsRepairing&&!Object.FindObjectOfType<AlembicPhotoEventListener>(true));
        if(Environment.GetEnvironmentVariable("C0_UNLOAD_TEST")=="1"){
            yield return .5f;
            OwnershipProbe("preUnload");
            var op=Resources.UnloadUnusedAssets();
            while(!op.isDone)yield return -1f;
            yield return .5f;
            OwnershipProbe("postUnload");
            ReadWall("postUnload");
        }
        if(Environment.GetEnvironmentVariable("C0_FALLBACK_TEST")=="1"){
            foreach(float wait in CheckHiddenInlay())yield return wait;
        }
    }


    static void MenuAudit(string step){
        Directory.CreateDirectory(Path.Combine(ReelRoot,"menu"));
        Capture(Camera.main,"menu/"+step+"-16x9.png",1280,720);
        Capture(Camera.main,"menu/"+step+"-20x9.png",1600,720);
    }
    // Editor-only contact tests; use player Controller.Move for every approach, and the real dial UI to open it.
    static IEnumerable<float> EnterGateDial(RotatePuzzleInteraction puzzle) {
        var controller=RotateMiniGameManager.Instance;
        if(!player.Interact())throw new InvalidOperationException("No action from locked portal");
        yield return .55f;
        Note("Gate action starts original dial",GardenUiInput.OwnedBy(controller));
        controller.Cancel();yield return .4f;
        Note("Cancelled dial still blocks passage",!puzzle.Solved && puzzle.obj && GardenUiInput.CanExplore);
        if(!player.Interact())throw new InvalidOperationException("No action after dial cancel");
        yield return .55f;
        if(!GardenUiInput.OwnedBy(controller))throw new InvalidOperationException("No dial on re-entry");
        Capture(Camera.main,"gate/dial.png",1280,720);
        for(int i=0;i<puzzle.puzzleTargets.Length && !puzzle.Solved;i++){
            if(i>0)controller.SelectPart(1);
            var part=puzzle.puzzleTargets[i];
            for(int turn=0;turn<90 && !puzzle.Solved;turn++){
                float angle=Mathf.DeltaAngle(0,part.localEulerAngles[(int)puzzle.axisToRotate]);
                if(Mathf.Abs(angle)<.001f)break;
                controller.Turn(-Mathf.Sign(angle),.075f);
                yield return .025f;
            }
            if(!puzzle.Solved)controller.Turn(0,0);
            yield return .1f;
        }
        yield return .6f;
        Note("Aligned using original Turn and solved callback",puzzle.Solved && !puzzle.obj && GardenUiInput.CanExplore);
        if(!puzzle.Solved)throw new InvalidOperationException("Failed to align first dial");
    }
    static IEnumerable<float> GateSeams(string folder,TimeManager.TimeState era) {
        // Approach the corner, turn along the wall, then try the normal crossing.
        // An independent row for each seam catches a gap between the two collider planes.
        for(int side=-1;side<=1;side+=2){
            foreach(bool entering in new[]{true,false}){
                var spawn=new Vector3(-5.157f+(entering?side*1.91f:0f),1.923f,entering?-91.13f:-95.93f);
                var forward=Vector3.forward*(entering?-.04f:.04f);
                var across=Vector3.right*(entering?-side:side)*.04f;
                player.WarpToSurface(spawn,Quaternion.LookRotation(forward));
                Agent.Rejoin(player);Physics.SyncTransforms();yield return .15f;
                var start=player.transform.position;
                for(int k=0;k<95;k++)player.controller.Move(forward+Vector3.down*.041f);
                var corner=player.transform.position;
                for(int k=0;k<48;k++)player.controller.Move(across+Vector3.down*.041f);
                var turn=player.transform.position;
                for(int k=0;k<100;k++)player.controller.Move(forward+Vector3.down*.041f);
                yield return .23f;
                var end=player.transform.position;
                bool blocked=(entering?end.z> -94.50f:end.z< -92.40f) && player.controller.isGrounded;
                string label=era+"-"+(entering?"in":"out")+"-"+(side>0?"e":"w");
                string line=string.Join("\t",new object[]{label,start.ToString("F4"),corner.ToString("F4"),turn.ToString("F4"),end.ToString("F4"),blocked});
                File.AppendAllText(Path.Combine(folder,"seams.tsv"),line+"\n");
                Note("Locked seam "+label,blocked);
                if(!blocked)Capture(Camera.main,"gate/seam-"+label+".png",1280,720);
            }
        }
    }
    struct DoorFrame {
        internal Vector3 eye, feet;
        internal Quaternion look, facing;
        internal float fov;
    }
    static readonly Dictionary<string,DoorFrame> doorFrames=new Dictionary<string,DoorFrame>();
    static DoorFrame ReadDoor() {
        var view=Camera.main;
        return new DoorFrame{eye=view.transform.position,feet=player.transform.position,look=view.transform.rotation,
            facing=player.transform.rotation,fov=view.fieldOfView};
    }
    static void CompareDoor(string tag,bool open) {
        var eye=Camera.main;
        var current=ReadDoor();
        if(!open)doorFrames[tag]=current;
        var first=doorFrames[tag];
        string file="gate/"+tag+(open?"-clear":"-locked")+".png";
        var manifest=Path.Combine(ReelRoot,"gate","pairs.tsv");
        if(!File.Exists(manifest))File.WriteAllText(manifest,"pair\topen\tframe\tfeet\teye\tlook\tfov\tfeetError\teyeError\tangleError\tvine\tactor\tfile\n");
        try{
            if(open){
                eye.transform.SetPositionAndRotation(first.eye,first.look);eye.fieldOfView=first.fov;
            }
            var pose=ReadDoor();
            float feetError=Vector3.Distance(first.feet,pose.feet);
            float eyeError=Vector3.Distance(first.eye,pose.eye);
            float angleError=Quaternion.Angle(first.look,pose.look);
            var dial=Object.FindObjectsOfType<RotatePuzzleInteraction>(true).Single(d=>!d.isSequential && d.rewardItem && d.rewardItem.id=="disk");
            bool vine=dial.obj && dial.obj.activeInHierarchy;
            int visual=vine?dial.obj.GetComponentsInChildren<Renderer>().Count(v=>v.enabled && !v.forceRenderingOff):0;
            bool match=feetError<=.015f && eyeError<=.0005f && angleError<=.07f && Mathf.Abs(first.fov-pose.fov)<.0001f && dial.Solved==open && vine!=open;
            Capture(eye,file,1280,720);
            File.AppendAllText(manifest,string.Join("\t",new object[]{tag,open,Time.frameCount,pose.feet.ToString("F5"),pose.eye.ToString("F5"),
                pose.look.ToString("F5"),pose.fov,feetError,eyeError,angleError,vine,visual,file})+"\n");
            Note("Paired gate "+tag+" open="+open,match);
        }finally{eye.transform.SetPositionAndRotation(current.eye,current.look);eye.fieldOfView=current.fov;}
    }
    static IEnumerable<float> MatchedDoor(string tag,bool open) {
        if(open) {
            var target=doorFrames[tag];
            player.Warp(target.feet,target.facing);
            Physics.SyncTransforms();
            yield return .28f;
        }
        CompareDoor(tag,open);
    }
    static IEnumerable<float> GateWalk() {
        var puzzle=Object.FindObjectsOfType<RotatePuzzleInteraction>(true).Single(d=>!d.isSequential && d.rewardItem && d.rewardItem.id=="disk");
        var companion=Object.FindObjectOfType<Agent>();
        var folder=Path.Combine(ReelRoot,"gate");
        Directory.CreateDirectory(folder);
        var report=Path.Combine(folder,"walk.tsv");
        File.WriteAllText(Path.Combine(folder,"seams.tsv"),"label\tstart\tcorner\tturn\tend\tblocked\n");
        File.WriteAllText(Path.Combine(folder,"nav.tsv"),"solved\tera\tx\tfront\tback\tstraightClear\n");
        File.WriteAllText(report,"solved\tera\tx\tdirection\tcenter\tstart\tend\tcrossed\tgrounded\tcompanionOnMesh\tprompt\tfocus\tpass\n");
        Note("New dial still locked",puzzle.obj && !puzzle.Solved);
        foreach(bool open in new[]{false,true}){
            foreach(var era in new[]{TimeManager.TimeState.Prosperity,TimeManager.TimeState.Decay}){
                clock.ApplyState(era);yield return .6f;
                Physics.SyncTransforms();
                Note("Gate era "+era+" solved="+open,clock.CurrentState==era && puzzle.Solved==open);
                if(!open)foreach(float wait in GateSeams(folder,era))yield return wait;
                foreach(float x in new[]{-2.324f,-3.27f,-6.93f,-7.83f,-5.157f}){
                    bool center=Math.Abs(x+5.157f)<.01f;
                    NavMeshHit navFront,navBack,stop;
                    int mask=companion.agent.areaMask;
                    bool foundFront=NavMesh.SamplePosition(new Vector3(x,1.923f,-91.13f),out navFront,1.4f,mask);
                    bool foundBack=NavMesh.SamplePosition(new Vector3(x,1.923f,-95.93f),out navBack,1.4f,mask);
                    string clear=foundFront && foundBack?(!NavMesh.Raycast(navFront.position,navBack.position,out stop,mask)).ToString():"no-sample";
                    File.AppendAllText(Path.Combine(folder,"nav.tsv"),string.Join("\t",new object[]{open,era,x,navFront.position.ToString("F4"),navBack.position.ToString("F4"),clear})+"\n");
                    foreach(bool entering in new[]{false,true}){
                        var spawn=new Vector3(x,1.923f,entering?-91.13f:-95.93f);
                        var delta=Vector3.forward*(entering?-.04f:.04f);
                        camera.currentY=17;
                        player.WarpToSurface(spawn,Quaternion.LookRotation(delta));Agent.Rejoin(player);
                        Physics.SyncTransforms();
                        yield return .18f;
                        var start=player.transform.position;
                        string pair=era+"-"+(entering?"front":"back");
                        if(center)CompareDoor(pair+"-approach",open);
                        for(int k=0;k<120;k++)player.controller.Move(delta+Vector3.down*.041f);
                        yield return .23f;
                        var end=player.transform.position;
                        bool reachedFar=entering?end.z< -95.4f:end.z> -91.7f;
                        // The vine is ~1m in front of the opaque side walls.
                        float divider=center?-92.895f:-93.9f;
                        bool stayedNear=entering?end.z>divider:end.z<divider;
                        bool onMesh=companion && companion.agent && companion.agent.isOnNavMesh;
                        var focus=player.CurrentAction;
                        string kind=focus==null?"":focus.GetType().Name;
                        bool ok=Math.Abs(start.z-spawn.z)<.22f && Math.Abs(start.x-spawn.x)<.22f &&
                            (open && center?reachedFar:stayedNear) && player.controller.isGrounded && onMesh &&
                            (open || !center || kind=="GardenDialGate");
                        string label=(open?"clear":"locked")+"-"+era+"-"+(entering?"in":"out")+"-"+x.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);
                        File.AppendAllText(report,string.Join("\t",new object[]{open,era,x,entering?"in":"out",center,start.ToString("F4"),end.ToString("F4"),reachedFar,player.controller.isGrounded,onMesh,focus==null?"":focus.GetPrompt(),kind,ok})+"\n");
                        Note("Portal "+label,ok);
                        if(center || (!ok || (entering && Math.Abs(x+2.324f)<.01f)))Capture(Camera.main,"gate/"+label+".png",1280,720);
                        // Keep the actual end-of-walk picture above. The additional matched comparison is made
                        // after all motion, navigation, contact and input evidence for this leg was recorded.
                        if(center)foreach(float t in MatchedDoor(pair+"-contact",open))yield return t;
                    }
                }
            }
            if(!open)foreach(float dt in EnterGateDial(puzzle))yield return dt;
        }
        player.ReturnToGate();
    }

    // Editor test only. The step delegate is the actual method loaded from the current player assembly.
    // The controller receives scripted horizontal displacements. This is a collision test, not keyboard timing.
    static float SummitOffset(Vector3 position) {
        float x=position.x-3.552820f,z=position.z+121.989017f;
        return Mathf.Max(Mathf.Abs(x*.9933943f-z*.1147512f),
            Mathf.Max(Mathf.Abs(x*.5960716f+z*.8029313f),Mathf.Abs(-x*.3973166f+z*.9176816f)));
    }
    static IEnumerable<float> SummitEra(TimeManager.TimeState target) {
        if(clock.CurrentState==target)yield break;
        var routine=typeof(TimeManager).GetMethod("SwitchTimeRoutine",HiddenInstance);
        if(!GardenUiInput.CanExplore || routine==null)throw new InvalidOperationException("Switch is not available at summit");
        clock.StartCoroutine((IEnumerator)routine.Invoke(clock,null));
        var expiry=Time.realtimeSinceStartup+8;
        while(clock.IsSwitching && Time.realtimeSinceStartup<expiry)yield return .04f;
        yield return .3f;
        Note("Summit transition "+target,!clock.IsSwitching && clock.CurrentState==target && GardenUiInput.CanExplore);
    }
    static void SummitPhoto(string key) {
        var eye=Camera.main;
        foreach(int w in new[]{1280,1600})Capture(eye,"summit/"+key+"-"+w+".png",w,720);
    }
    static IEnumerable<float> SummitWalk() {
        var folder=Path.Combine(ReelRoot,"summit");
        Directory.CreateDirectory(folder);
        var details=Path.Combine(folder,"walk.tsv");
        var actions=Path.Combine(folder,"action.tsv");
        var method=typeof(Move3D).GetMethod("GuardSummitStep",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
        if(method==null)throw new InvalidOperationException("No summit method in this revision");
        var guard=(Func<CharacterController,Vector3,Vector3>)Delegate.CreateDelegate(typeof(Func<CharacterController,Vector3,Vector3>),method);
        var cc=player.controller;
        var start=new Vector3(3.48f,16.35809f,-122.10f);
        var center=new Vector3(3.552820f,16.35809f,-121.989017f);
        float radius=cc.radius*Mathf.Max(Mathf.Abs(cc.transform.lossyScale.x),Mathf.Abs(cc.transform.lossyScale.z));
        var dirs=new List<Vector3>{Vector3.right,Vector3.forward,Vector3.left};
        // Actual Mesh960 vertices. Approach the six edges and six outer corners separately.
        var verts=new[]{new Vector3(1.457708f,center.y,-122.896129f),new Vector3(3.290836f,center.y,-124.256987f),
            new Vector3(5.38595f,center.y,-123.349893f),new Vector3(5.647933f,center.y,-121.081921f),
            new Vector3(3.814796f,center.y,-119.721047f),new Vector3(1.719687f,center.y,-120.628149f)};
        for(int i=0;i<6;i++)dirs.Add(((verts[i]+verts[(i+1)%6])*.5f-center).normalized);
        for(int i=0;i<6;i++)dirs.Add((verts[i]-center).normalized);
        dirs.Add(Vector3.left);
        File.WriteAllText(details,"era\tlabel\tradius\torigin\tend\toutside\tminimumY\tmaximumY\tgrounded\tfiltered\tpeakVerticalChange\tpass\n");
        File.WriteAllText(actions,"id\tera\tposition\teye\tangles\tfov\tprompt\tvines\tshears\n");
        Action<string> record=key=>{
            var tr=Camera.main.transform;
            var focus=player.CurrentAction;
            var label=focus==null?"":(focus.GetPrompt()??"").Replace("\n"," ").Replace("\t"," ");
            string line=string.Join("\t",new object[]{key,clock.CurrentState,player.transform.position.ToString("F5"),
                tr.position.ToString("F5"),tr.eulerAngles.ToString("F3"),Camera.main.fieldOfView,label,Vines().Length,
                InventoryManager.Instance.inventory.Count(t=>t && t.id=="tool_clean1")});
            File.AppendAllText(actions,line+"\n");
            SummitPhoto(key);
        };
        foreach(var era in new[]{TimeManager.TimeState.Decay,TimeManager.TimeState.Prosperity}){
            foreach(var t in SummitEra(era))yield return t;
            for(int j=0;j<dirs.Count;j++){
                var origin=j<3?start:(j==15?new Vector3(3.48f,start.y,-121.68686f):center);
                var facing=dirs[j];camera.currentY=26;
                player.Warp(origin,Quaternion.LookRotation(facing));Agent.Rejoin(player);
                Physics.SyncTransforms();yield return .15f;
                var initial=player.transform.position;
                float bottom=initial.y,top=initial.y,extent=0,dy=0;
                int filtered=0;
                string label=j<3?new[]{"east","north","west"}[j]:(j<9?"edge"+(j-3):(j<15?"vertex"+(j-9):"bench"));
                for(int k=0;k<114;k++){
                    // First 3.04m straight, then push diagonally along the edge.
                    var along=(j%2==1?1f:-1f)*Vector3.Cross(Vector3.up,facing);
                    var motion=(k<76?facing:(facing*.32f+along).normalized)*.04f+Vector3.down*.04f;
                    var tested=guard(cc,motion);
                    if((tested-motion).sqrMagnitude>1e-10f)filtered++;
                    dy=Mathf.Max(dy,Mathf.Abs(tested.y-motion.y));
                    cc.Move(tested);
                    var q=player.transform.position;
                    bottom=Mathf.Min(q.y,bottom);top=Mathf.Max(q.y,top);extent=Mathf.Max(extent,SummitOffset(q));
                    if(q.y<15.98f)break;
                    if(k%12==11)yield return -1f;
                    if(k==75 && (j==2 || j==15)){
                        yield return .14f;record(era+"-"+label+"-stop");
                    }
                }
                yield return .32f;
                var end=player.transform.position;
                var edge=extent+radius-1.97717f;
                bool ok=Vector3.Distance(initial,origin)<.14f && end.y>=16 && bottom>=15.98f && top<16.85f && cc.isGrounded && edge<=.065f && dy<.000001f;
                File.AppendAllText(details,string.Join("\t",new object[]{era,label,radius,initial.ToString("F5"),end.ToString("F5"),edge,bottom,top,cc.isGrounded,filtered,dy,ok})+"\n");
                Note("Summit "+era+" "+label,ok);
                if(j<3||!ok)record(era+"-"+label+"-end");
            }
        }
        camera.currentY=17;
        player.Warp(start,Quaternion.Euler(0,-15,0));Agent.Rejoin(player);Physics.SyncTransforms();yield return .45f;
        record("before-shears");
        bool took=player.CurrentAction is ItemPickup pickup && pickup.itemToAdd && pickup.itemToAdd.id=="tool_clean1" && player.Interact();
        yield return .35f;record("after-shears");
        Note("Summit picked original shears",took && InventoryManager.Instance.inventory.Count(t=>t && t.id=="tool_clean1")==1 && Vines().Length==2);
        foreach(var t in SummitEra(TimeManager.TimeState.Decay))yield return t;
        for(int j=0;j<2;j++){
            var pos=new Vector3(j==0?3.253726f:3.573726f,start.y,-120.9137f);
            var dir=pos-player.transform.position;dir.y=0;
            var rot=Quaternion.Euler(0,j==0?-44.19f:87.53f,0);
            player.transform.rotation=rot;
            camera.SnapToPlayer();camera.currentY=17;
            for(int n=0;n<46 && dir.sqrMagnitude>.0002f;n++){
                cc.Move(guard(cc,Vector3.ClampMagnitude(dir,.036f)+Vector3.down*.04f));
                dir=pos-player.transform.position;dir.y=0;
                if(n%5==4)yield return -1f;
            }
            yield return .38f;
            record("before-cut"+j);
            bool cut=player.CurrentAction is RubbleInteraction vine && vine.requiredTool && vine.requiredTool.id=="tool_clean1" && player.Interact();
            yield return .35f;
            record("after-cut"+j);
            Note("Summit independent vine "+j,cut && Vines().Length==1-j && dir.magnitude<.08f);
        }
        player.ReturnToGate();
    }

    // Editor-only playback of a recorded QA save. Never writes to the user's journal.
    static IEnumerable<float> SixVisit(string journal) {
        string parent=Path.GetDirectoryName(journal);
        if(!Application.isBatchMode || !Path.GetFileName(parent).StartsWith("GardenVisitPreview-") ||
           Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar)!=Path.GetFullPath(Path.Combine(Path.GetTempPath(),Path.GetFileName(parent))) ||
           File.Exists(journal) || File.Exists(journal+".bak")) throw new InvalidOperationException("Fresh batch preview is required");
        string source=Path.Combine(OutputBase,SetName+"-six.garden");
        string expected=Environment.GetEnvironmentVariable("C0_SIX_SHA");
        if(!File.Exists(source) || string.IsNullOrEmpty(expected) || expected.Length!=64)
            throw new InvalidOperationException("Missing QA visit or digest");
        Func<string,string> digest=filename=>{
            using(var input=File.OpenRead(filename))
            using(var hasher=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(hasher.ComputeHash(input)).Replace("-","").ToLowerInvariant();
        };
        if(digest(source)!=expected)throw new InvalidOperationException("QA journal changed");
        Directory.CreateDirectory(parent);
        File.Copy(source,journal,false);
        // StartPanel only creates its resume button during Init. Recreate it via the original scene.
        var old=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var load=UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(old.path);
        var deadline=Time.realtimeSinceStartup+35;
        while(!load.isDone && Time.realtimeSinceStartup<deadline)yield return -1f;
        yield return 1.3f;
        var menu=Object.FindObjectOfType<StartPanel>();
        if(!menu || old.handle==UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle || GardenJournal.PreviewFile!=journal)
            throw new InvalidOperationException("QA resume menu unavailable");
        var button=menu.transform.Find("Resume visit").GetComponent<Button>();
        if(!button || !button.isActiveAndEnabled || !button.IsInteractable())throw new InvalidOperationException("Missing resume button");
        player=Move3D.Active;camera=UniversalCamera.Instance;lens=Object.FindObjectOfType<PhotoSystem>();clock=TimeManager.Instance;
        var rows=new List<string>{"stage\tframe\tera\tcanExplore\tplaying\tresuming\tpictures\tcam\teye\tfov\tsky"};
        Action<string> take=k=>{
            var eye=Camera.main;
            var env=RenderSettings.skybox;
            rows.Add(string.Join("\t",new object[]{k,Time.frameCount,clock.CurrentState,GardenUiInput.CanExplore,GardenUiInput.Playing,
                GardenJournal.Instance.IsResuming,AlbumManager.Instance.savedPhotos.Count,eye.name,eye.transform.position.ToString("F4"),eye.fieldOfView,env?env.name:""}));
            Snap(k);File.WriteAllLines(Path.Combine(ReelRoot,"six.tsv"),rows);
        };
        take("title");
        button.onClick.Invoke();
        deadline=Time.realtimeSinceStartup+15;
        int sample=0;
        while(!GardenUiInput.Playing && Time.realtimeSinceStartup<deadline) {
            if(sample==1 || sample==4 || sample==8)take("wait"+sample);
            sample++;yield return -1f;
        }
        take("entered");
        yield return 1.5f;take("settled");
        var album=AlbumManager.Instance.savedPhotos;
        Note("Actual six-view journal",GardenUiInput.CanExplore && album.Count==6 && album.Select(v=>v.photoID).Distinct().Count()==6);
        File.WriteAllLines(Path.Combine(ReelRoot,"photos.txt"),album.Select(PhotoProof));
        File.WriteAllText(Path.Combine(ReelRoot,"source.sha256"),expected);
        Note("QA save unchanged",digest(source)==expected && digest(journal)==expected);
        foreach(var t in Roads(clock.CurrentState==TimeManager.TimeState.Prosperity))yield return t;
        Note("No missing photos after showing scroll",AlbumManager.Instance.savedPhotos.Count==6);
    }

    static IEnumerator Morning(){
        if(!Application.isBatchMode || GardenJournal.PreviewFile==null || !Path.GetFullPath(GardenJournal.PreviewFile).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Not isolated");
        var menu=Object.FindObjectOfType<StartPanel>();
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="six"){
            foreach(float step in SixVisit(GardenJournal.PreviewFile))yield return step;
            reached=true;yield break;
        }
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="loop")MenuAudit("fresh");
        phases.Add("action,frame,sync_ms,gc0,width,height,tier");
        samples.Add("frame,phase,elapsed_ms,gc0,alpha,era");
        poses.Add("station,tier,era,player,camera,angles,fov,displacement");
        EditorApplication.update+=ProbeFrame;
        InvokeCold("enter",()=>menu.start.onClick.Invoke());
        yield return 1.7f;
        player=Move3D.Active;camera=UniversalCamera.Instance;lens=Object.FindObjectOfType<PhotoSystem>();clock=TimeManager.Instance;
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="summit"){
            EditorApplication.update-=ProbeFrame;
            foreach(float dt in SummitWalk())yield return dt;
            reached=true;yield break;
        }
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="gate"){
            EditorApplication.update-=ProbeFrame;
            foreach(float dt in GateWalk())yield return dt;
            reached=true;yield break;
        }
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="loop"){ReadWall("first");Snap("wall-initial");}
        InvokeCold("viewfinder",()=>camera.SendMessage("SwitchMode"));yield return 1.4f;
        var point=new Vector3(2.36f,1.42f,10.52f);
        Camera.main.transform.SetPositionAndRotation(point,Quaternion.LookRotation(new Vector3(2.38f,.87f,7.98f)-point));
        lens.CheckSubjects();
        var alb=AlbumManager.Instance;int before=alb.savedPhotos.Count;
        var visitTimer=System.Diagnostics.Stopwatch.StartNew();
        InvokeCold("photo",()=>lens.TakePhoto());
        while(alb.savedPhotos.Count<=before && visitTimer.ElapsedMilliseconds<8000)yield return -1f;
        visitTimer.Stop();
        bool recorded=alb.savedPhotos.Count>before;
        yield return .35f;
        if(camera.currentMode==UniversalCamera.CameraMode.Photo)camera.SendMessage("SwitchMode");
        phase="repair";
        yield return 1.35f;
        for(int k=0;k<48 && AlembicPhotoEventListener.IsRepairing;k++)yield return .25f;
        yield return .4f;
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="loop"){ReadWall("first-repaired");Snap("wall-initial-repaired");}
        bool saved=false,savedAgain=false;
        var ack=new List<string>{"request,ack_ms,ok"};
        ack.Add("photo,"+visitTimer.Elapsed.TotalMilliseconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+recorded);
        for(int i=1;i<=2;i++){
            var id="save"+i;
            bool? done=null;
            var start=System.Diagnostics.Stopwatch.StartNew();
            InvokeCold(id,()=>GardenJournal.Instance.SaveAsync(ok=>{start.Stop();done=ok;}));
            while(!done.HasValue&&start.ElapsedMilliseconds<8000)yield return -1f;
            ack.Add(id+","+start.Elapsed.TotalMilliseconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+(done==true));
            if(i==1)saved=done==true;else savedAgain=done==true;
            yield return .60f;
        }
        InvokeCold("album",()=>alb.ToggleAlbum());yield return .45f;
        if(alb.IsOpen)alb.ToggleAlbum();yield return .45f;
        foreach(var era in new[]{TimeManager.TimeState.Prosperity,TimeManager.TimeState.Decay}){
            InvokeCold(era==TimeManager.TimeState.Prosperity?"prosperity":"decay",()=>clock.StartCoroutine("SwitchTimeRoutine"));
            double deadline=EditorApplication.timeSinceStartup+6;
            while(clock.IsSwitching&&EditorApplication.timeSinceStartup<deadline)yield return -1f;
            yield return .28f;
            if(clock.IsSwitching||clock.CurrentState!=era)throw new InvalidOperationException("Failed to switch "+era);
        }
        EditorApplication.update-=ProbeFrame;
        phase="idle";
        foreach(var sample in coldFrames)samples.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2:F3},{3},{4:F3},{5}",sample.id,sample.label,sample.ms,sample.gc,sample.fade,sample.era));
        File.WriteAllLines(Path.Combine(ReelRoot,"ack.csv"),ack);
        File.WriteAllLines(Path.Combine(ReelRoot,"cold.csv"),phases);
        File.WriteAllLines(Path.Combine(ReelRoot,"frames.csv"),samples);
        Note("Recorded entry",recorded);Note("Isolated save",saved&&savedAgain&&File.Exists(GardenJournal.PreviewFile));
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="loop"){
            foreach(float wait in Revisit())yield return wait;
            foreach(float wait in SecondRepair())yield return wait;
            reached=true;yield break;
        }
        if(Environment.GetEnvironmentVariable("C0_PROBE")=="timing"){reached=true;yield break;}
        ScanBounds("player");
        Snap("entry-after");
        foreach(float d in Traverse(false))yield return d;
        clock.ApplyState(TimeManager.TimeState.Prosperity);yield return 1.1f;
        foreach(float d in Traverse(true))yield return d;
        File.WriteAllLines(Path.Combine(ReelRoot,"stations.csv"),poses);
        foreach(float step in ToolViews())yield return step;
        reached=true;
    }

    static IEnumerator Tour(){
        var menu=Object.FindObjectOfType<StartPanel>();
        if(!menu) throw new InvalidOperationException("Missing menu");
        Snap("menu");
        menu.start.onClick.Invoke();
        yield return 1.4f;
        player=Move3D.Active;camera=UniversalCamera.Instance;lens=Object.FindObjectOfType<PhotoSystem>();clock=TimeManager.Instance;
        Snap("walk");
        var guideUI=GardenTutorialHud.Instance;
        if(guideUI && guideUI.IsCollapsed){
         var btn=guideUI.Card.Find("Open instructions").GetComponent<Button>();
         btn.onClick.Invoke();yield return .37f;Snap("help");guideUI.SetPage(1);yield return .25f;Snap("help2");btn.onClick.Invoke();yield return .4f;
        }
        Debug.Log("C0_ACTIVE "+string.Join(";",SceneReport()));
        if(!Check||Environment.GetEnvironmentVariable("C0_REPAIR")=="1")Time.captureFramerate=FilmFps;
        if(UiCheck) {
            var pause=Object.FindObjectOfType<GardenPause>();
            pause.Open();
            yield return .37f;
            Note("Pause opened",pause.IsOpen);
            Snap("pause");
            pause.Resume();
            yield return .35f;
            Note("Pause resumed",!pause.IsOpen);
        } else foreach(float step in Roads(false))yield return step;
        yield return .15f;
        camera.SendMessage("SwitchMode");yield return 1.4f;
        var point=new Vector3(2.36f,1.42f,10.52f);
        Camera.main.transform.SetPositionAndRotation(point, Quaternion.LookRotation(new Vector3(2.38f,.87f,7.98f)-point));
        lens.CheckSubjects();
        yield return .18f;
        Snap("camera");
        var before=AlbumManager.Instance.savedPhotos.Count;
        lens.TakePhoto();
        var waitForAlbum=System.Diagnostics.Stopwatch.StartNew();
        while(AlbumManager.Instance.savedPhotos.Count<=before && waitForAlbum.ElapsedMilliseconds<8000)yield return -1f;
        if(Environment.GetEnvironmentVariable("C0_REPAIR")=="1" && AlembicPhotoEventListener.IsRepairing){
            var eye=Camera.main;
            var agents=new Component[]{player,Object.FindObjectOfType<Agent>()};
            var hide=agents.Where(a=>a).SelectMany(a=>a.GetComponentsInChildren<Renderer>(true)).Where(x=>x&&!x.forceRenderingOff).ToList();
            foreach(var r in hide)r.forceRenderingOff=true;
            try {
                foreach(float step in Sequence(eye,"Repair",204,(i,u)=>{
                    eye.transform.SetPositionAndRotation(point, Quaternion.LookRotation(new Vector3(2.38f,.87f,7.98f)-point));
                    eye.fieldOfView=52;
                }))yield return step;
            }finally{foreach(var r in hide)if(r)r.forceRenderingOff=false;}
        }
        yield return .27f;
        Snap("shutter");
        Note("Recorded entry", AlbumManager.Instance.savedPhotos.Count>before);
        if(Check && AlbumManager.Instance.savedPhotos.Count>before && before==0 && GardenJournal.PreviewFile!=null){
            string folder=Path.Combine(ReelRoot,"journal");
            Directory.CreateDirectory(folder);
            var saved=AlbumManager.Instance.savedPhotos.Single();
            File.WriteAllText(Path.Combine(folder,"photo-proof.txt"),PhotoProof(saved));
            foreach(string kind in new[]{"full","thumbnail"}){
                var bytes=(byte[])typeof(PhotoData).GetField(kind,HiddenInstance).GetValue(saved);
                File.WriteAllBytes(Path.Combine(folder,kind+".jpg"),bytes);
            }
        }
        if(camera.currentMode==UniversalCamera.CameraMode.Photo)camera.SendMessage("SwitchMode");
        yield return 1.2f;
        for(int i=0;i<24 && AlembicPhotoEventListener.IsRepairing;i++)yield return .5f;
        var alb=AlbumManager.Instance;
        if(!alb.IsOpen)alb.ToggleAlbum();
        yield return .4f;
        Snap("album");
        if(alb.IsOpen)alb.ToggleAlbum();
        yield return .4f;
        if(UiCheck){reached=true;yield break;}
        clock.ApplyState(TimeManager.TimeState.Prosperity);
        yield return 1.3f;
        Physics.SyncTransforms();
        Snap("past-player");
        Debug.Log("C0_PAST "+string.Join(";",SceneReport()));
        foreach(float step in Roads(true))yield return step;
        Time.captureFramerate=0;
        reached=true;
    }
}
