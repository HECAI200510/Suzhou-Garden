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
public static class OriginsCamera
{
    private const string Pending="OriginsCamera03.Pending";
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

    static OriginsCamera()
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
        EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        SessionState.SetBool(Pending,true);
        SessionState.SetInt("OriginsCamera03.Page",PlayerPrefs.GetInt(GardenTutorialHud.PagePreference,-1));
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
            StartReel();
            route=Tour();
            frame=Time.frameCount+3;
            due=EditorApplication.timeSinceStartup+3;
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending,false);
            int page=SessionState.GetInt("OriginsCamera03.Page",-1);
            if(page<0) PlayerPrefs.DeleteKey(GardenTutorialHud.PagePreference);
            else PlayerPrefs.SetInt(GardenTutorialHud.PagePreference,page);
            PlayerPrefs.Save();
            EditorApplication.Exit(SessionState.GetInt("OriginsCamera03.Exit",2));
        }
    }

    private static void Step()
    {
        if(route==null || !EditorApplication.isPlaying || Time.frameCount<frame || EditorApplication.timeSinceStartup<due) return;
        try
        {
            if(route.MoveNext())
            {
                frame=Time.frameCount+2;
                due=EditorApplication.timeSinceStartup+Convert.ToSingle(route.Current);
                return;
            }
        }
        catch(Exception e){problems.Add(e.ToString());}
        route=null;
        File.WriteAllLines(Root,notes.Concat(problems));
        bool ok=problems.Count==0 && reached;
        Debug.Log(ok?"REEL03_OK":"REEL03_FAILED");
        SessionState.SetInt("OriginsCamera03.Exit",ok?0:2);
        EditorApplication.isPlaying=false;
    }

    private static void Note(string s,bool passed=true)
    {
        string line=(passed?"OK  ":"--  ")+s;
        notes.Add(line);
        if(!passed) problems.Add("Missed "+s);
        File.WriteAllLines(Root,notes);
        Debug.Log("REEL03_VISIT "+line);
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
    private static void Sequence(Camera view,string name,int length,Action<int,float> pose)
    {
        if(!view)throw new InvalidOperationException("Missing camera for "+name);
        string folder=Path.Combine(ReelRoot,"frames",name);
        Directory.CreateDirectory(folder);
        Debug.Log("REEL03_BEGIN "+name+" frames="+length);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var lake=Object.FindObjectOfType<GardenPondLight>();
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
                    pose(i,(float)i/(length-1));
                    view.targetTexture=rt;
                    view.rect=new Rect(0,0,1,1);
                    view.aspect=(float)FilmWidth/FilmHeight;
                    view.cullingMask=oldMask & ~(1<<5);
                    // A single Editor update normally shares one reflection.
                    // Invalidate the cache for each different virtual exposure.
                    if(lake && ReflectionFrame!=null)ReflectionFrame.SetValue(lake,-100);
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
        Debug.Log("REEL03_DONE "+row);
    }

    static string OutputBase => @"D:\Tripo\交付制作\全园翻新\造园\运镜";
    static string SetName => Environment.GetCommandLineArgs().First(x=>x.StartsWith("--gardenTake=")).Split('=')[1];
    static bool Check => SetName.StartsWith("survey");
    static void Snap(string tag) {
        GardenArtPreview.Capture(Camera.main,"../"+SetName+"/"+tag+".png",1280,720);
    }
    static void Roads(bool past){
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
            foreach(var s in File.ReadAllLines(Path.Combine(OutputBase,SetName+".txt"))){
                if(s.Length<2||s[0]=='#')continue;
                var args=s.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                if(args.Length!=16)throw new Exception("Bad shot "+s);
                var key=args[0]; if(!past && !new[]{"Gate","Forest","Wall","Circle","Dock","Borrow"}.Contains(key))continue;
                var a=args.Skip(1).Select(v=>float.Parse(v,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Vector3 start=new Vector3(a[1],a[2],a[3]),at0=new Vector3(a[4],a[5],a[6]),end=new Vector3(a[8],a[9],a[10]),at1=new Vector3(a[11],a[12],a[13]);
                if(past&&grade&&pipe&&SetLocalGrade!=null)SetLocalGrade.Invoke(grade,new object[]{(start+end)*.5f,pipe.colorGradingLutSize});
                var fwd=(end-start);
                var side=Vector3.Cross(Vector3.up,fwd).normalized*Mathf.Min(.58f,fwd.magnitude*.092f);
                Sequence(view,key+(past?"":"Dry"),Check?5:Mathf.RoundToInt(a[0]*24),(i,u)=>{
                 var t=u*.43f+Mathf.SmoothStep(0f,1f,u)*.57f;
                 var eye=Vector3.Lerp(start,end,t)+side*(t*(1-t)*4f);
                 var look=Vector3.Lerp(at0,at1,t);
                 view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
                 view.fieldOfView=Mathf.Lerp(a[7],a[14],t);
                });
            }
        }finally{
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            if(grade)grade.SendMessage("LateUpdate",SendMessageOptions.DontRequireReceiver);
        }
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
        Roads(false);
        yield return .15f;
        camera.SendMessage("SwitchMode");yield return 1.4f;
        var point=new Vector3(2.36f,1.42f,10.52f);
        Camera.main.transform.SetPositionAndRotation(point, Quaternion.LookRotation(new Vector3(2.38f,.87f,7.98f)-point));
        lens.CheckSubjects();
        yield return .18f;
        Snap("camera");
        var before=AlbumManager.Instance.savedPhotos.Count;
        lens.TakePhoto();
        yield return .27f;
        Snap("shutter");
        Note("Recorded entry", AlbumManager.Instance.savedPhotos.Count>before);
        if(camera.currentMode==UniversalCamera.CameraMode.Photo)camera.SendMessage("SwitchMode");
        yield return 1.2f;
        for(int i=0;i<24 && AlembicPhotoEventListener.IsRepairing;i++)yield return .5f;
        var alb=AlbumManager.Instance;
        if(!alb.IsOpen)alb.ToggleAlbum();
        yield return .4f;
        Snap("album");
        if(alb.IsOpen)alb.ToggleAlbum();
        yield return .4f;
        clock.ApplyState(TimeManager.TimeState.Prosperity);
        yield return 1.3f;
        Physics.SyncTransforms();
        Roads(true);
        reached=true;
    }
}