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
public static class RenewalReel
{
    private const string Pending="RenewalReel03.Pending";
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
    private static string Root => GardenRepairTools.Evidence("film03/route.txt");

    static RenewalReel()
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
        SessionState.SetInt("RenewalReel03.Page",PlayerPrefs.GetInt(GardenTutorialHud.PagePreference,-1));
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
            int page=SessionState.GetInt("RenewalReel03.Page",-1);
            if(page<0) PlayerPrefs.DeleteKey(GardenTutorialHud.PagePreference);
            else PlayerPrefs.SetInt(GardenTutorialHud.PagePreference,page);
            PlayerPrefs.Save();
            EditorApplication.Exit(SessionState.GetInt("RenewalReel03.Exit",2));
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
        SessionState.SetInt("RenewalReel03.Exit",ok?0:2);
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
                byte[] jpg=image.EncodeToJPG(91);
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

    // Reject a whole move before capture if a new occluder would cross the
    // sightline. A constant, smaller arc avoids a per-frame collision twitch.
    private static float ClearRange(Vector3 from,Vector3 look,int layers)
    {
        var ray=look-from;
        return Physics.Raycast(from,ray.normalized,out RaycastHit hit,ray.magnitude,layers,QueryTriggerInteraction.Ignore)?
            hit.distance:ray.magnitude;
    }

    private static Vector3 ArcPoint(Vector3 from,Vector3 look,float t,float direction)
    {
        Vector3 offset=from-look;
        float len=Mathf.Max(.1f,offset.magnitude);
        float rotate=Mathf.Min(3.2f,18f/len)*direction*t;
        float push=Mathf.Min(.16f,.041f*len);
        return look+Quaternion.AngleAxis(rotate,Vector3.up)*offset*(1f-push*t/len)
            +Vector3.up*(t*.042f*(1f-.35f*t*t));
    }

    private static float ArcScale(Camera view,Vector3 origin,Vector3 look,float direction)
    {
        int layers=view.cullingMask & Physics.DefaultRaycastLayers & ~((1<<4)|(1<<5));
        float radius=Mathf.Clamp(view.nearClipPlane*.65f,.06f,.16f);
        if(Physics.CheckSphere(origin,radius,layers,QueryTriggerInteraction.Ignore))return 0f;
        float range=ClearRange(origin,look,layers);
        for(float scale=1f;scale>=.125f;scale*=.5f)
        {
            bool free=true;
            for(int i=-12;i<=12 && free;i++)
            {
                if(i==0)continue;
                Vector3 sample=ArcPoint(origin,look,scale*i/12f,direction);
                Vector3 move=sample-origin;
                float clip=range-move.magnitude-.12f;
                free=!Physics.SphereCast(origin,radius,move.normalized,out RaycastHit _,move.magnitude,layers,QueryTriggerInteraction.Ignore)
                    && !Physics.CheckSphere(sample,radius,layers,QueryTriggerInteraction.Ignore)
                    && ClearRange(sample,look,layers)>=clip;
            }
            if(free)return scale;
        }
        return 0f;
    }

    private static void Dolly(Camera view,string name,int length,Vector3 origin,Vector3 look,float direction)
    {
        float travel=ArcScale(view,origin,look,direction);
        float field=view.fieldOfView;
        Sequence(view,name,length,(i,t)=>{
            float x=2f*(.48f*t+.52f*t*t*(3f-2f*t))-1f;
            var eye=ArcPoint(origin,look,travel*x,direction);
            Quaternion aim=Quaternion.LookRotation(look-eye,Vector3.up);
            if(travel<.25f)aim*=Quaternion.Euler(0f,x*direction*.8f,0f);
            view.transform.SetPositionAndRotation(eye,aim);
            view.fieldOfView=Mathf.Clamp(field-x*(travel<.25f?1.7f:.7f),10f,135f);
        });
    }

    private static void Stage(string name,int length,float direction)
    {
        var view=Camera.main;
        Vector3 origin=view.transform.position;
        Dolly(view,name,length,origin,origin+view.transform.forward*4.75f,direction);
    }

    // For the matched angles, hide the nearby avatars without changing
    // active state, controller, NavMesh agent, animator, or input ownership.
    private static void Landscape(string id,Vector3 point,Vector3 look,bool past)
    {
        var view=Camera.main;
        var grade=past?Object.FindObjectOfType<GardenEraGrade>():null;
        var pipe=UniversalRenderPipeline.asset;
        var hidden=new List<Renderer>();
        var guide=Object.FindObjectOfType<Agent>();
        try
        {
            foreach(var actor in new Component[]{player,guide})
            {
                if(!actor)continue;
                foreach(var r in actor.GetComponentsInChildren<Renderer>(false))
                {
                    if(!r || r.forceRenderingOff)continue;
                    hidden.Add(r);
                    r.forceRenderingOff=true;
                }
            }
            // Normally the grade follows the player's position. This virtual
            // lens is in a different zone, so select its exact local table.
            if(past && grade && pipe && SetLocalGrade!=null)
            {
                if(!(bool)SetLocalGrade.Invoke(grade,new object[]{point,pipe.colorGradingLutSize}))
                    throw new InvalidOperationException("No local grade for "+id);
            }
            float direction=(id=="03-window" || id=="09-bamboo" || id=="14-garden")?-1f:1f;
            Dolly(view,id+(past?"-past":"-now"),92,point,look,direction);
        }
        finally
        {
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            if(grade)grade.SendMessage("LateUpdate",SendMessageOptions.DontRequireReceiver);
        }
    }

    // Use an existing settled Prosperity interval instead of triggering a
    // second transition. The six lenses do not walk the player or take photos.
    private static void Reprise()
    {
        var initial=clock.CurrentState;
        if(initial!=TimeManager.TimeState.Prosperity || clock.IsSwitching)
            throw new InvalidOperationException("Reprise requires the settled garden");
        var view=Camera.main;
        var eye=view.transform.position;
        var orientation=view.transform.rotation;
        int albumCount=album.savedPhotos.Count;
        Vector3 foot=player.transform.position;
        try
        {
            Physics.SyncTransforms();
            Landscape("02-brush",new Vector3(3.15f,1.1f,6.08f),new Vector3(2.86f,.58f,7.55f),true);
            Landscape("03-court",new Vector3(-4.11f,1.15f,-2.44f),new Vector3(-3.1f,.41f,-1.23f),true);
            Landscape("05-dock",new Vector3(-2.65f,2f,-15.3f),new Vector3(2f,1.8f,-21.9f),true);
            Landscape("07-lake",new Vector3(.23f,1.59f,-30),new Vector3(-4,1.46f,-59),true);
            Landscape("08-lily",new Vector3(-1,1.43f,-41),new Vector3(3,1.5f,-24),true);
            Landscape("12-shears",new Vector3(2.02f,16.2f,-121.27f),new Vector3(2.19f,15.7f,-121.94f),true);
            Landscape("01-entrance",new Vector3(2.36f,1.42f,10.52f),new Vector3(2.38f,.87f,7.98f),true);
            Landscape("03-window",new Vector3(-5.03f,1.42f,-4.90f),new Vector3(-6.49f,1.26f,-2.31f),true);
            Landscape("06-pavilion",new Vector3(-1.35f,2.6f,-22.8f),new Vector3(2.3f,2.42f,-24.88f),true);
            Landscape("09-bamboo",new Vector3(-4.07f,2.67f,-72.09f),new Vector3(-2.52f,1.98f,-76.44f),true);
            Landscape("11-sundial",new Vector3(-2.18f,2.54f,-96.45f),new Vector3(-2.5f,1.76f,-99.63f),true);
            Landscape("14-garden",new Vector3(3.50f,17.65f,-118.62f),new Vector3(-1f,12.98f,-111.2f),true);
        }
        finally
        {
            view.transform.SetPositionAndRotation(eye,orientation);
            if(clock.CurrentState!=initial)clock.ApplyState(initial);
            Physics.SyncTransforms();
        }
        Note("Reprise preserved era, player and album",clock.CurrentState==initial &&
            (player.transform.position-foot).sqrMagnitude<.00001f && album.savedPhotos.Count==albumCount);
    }

    private static void BoatFilm(BoatTimelineInteract boat)
    {
        var view=boat.boatFPCamera;
        var director=boat.boatDirector;
        if(!view || !view.isActiveAndEnabled || !director)
            throw new InvalidOperationException("Boat lens inactive");
        var time=director.time;
        var mode=director.timeUpdateMode;
        var pos=view.transform.localPosition;
        var rot=view.transform.localRotation;
        double duration=director.duration;
        if(double.IsNaN(duration) || double.IsInfinity(duration) || duration<.5)
            throw new InvalidOperationException("Bad boat duration");
        double start=Math.Max(0,Math.Min(duration*.21,duration-5.1));
        double interval=Math.Min(1d/FilmFps,(duration-start-.08)/119d);
        try
        {
            director.timeUpdateMode=UnityEngine.Playables.DirectorUpdateMode.Manual;
            Sequence(view,"07-boat",120,(i,t)=>{
                director.time=start+i*interval;
                director.Evaluate();
                view.transform.localRotation*=Quaternion.Euler(0f,Mathf.Lerp(-1.6f,1.6f,t),0f);
            });
        }
        finally
        {
            try{director.time=time;director.Evaluate();}
            finally
            {
                director.timeUpdateMode=mode;
                view.transform.localPosition=pos;
                view.transform.localRotation=rot;
                Physics.SyncTransforms();
            }
        }
    }

    private static void Picture(string name, Camera view=null)
    {
        if(!view) view=Camera.main;
        if(!view) {Note("Camera "+name,false); return;}
        GardenArtPreview.Capture(view,"../film03/"+name+".png");
    }

    private static IEnumerable<float> Switch(TimeManager.TimeState state)
    {
        if(clock.CurrentState==state) yield break;
        for(int f=0;!GardenUiInput.CanExplore && f<15;f++) yield return .15f;
        clock.StartCoroutine("SwitchTimeRoutine");
        yield return 1.2f;
        for(int n=0;n<20 && clock.IsSwitching;n++) yield return .2f;
        Note("Era "+state,clock.CurrentState==state && !clock.IsSwitching);
    }

    // Sample the nearest unobstructed surface and run the same focus query as the E key.
    // Retain failed approaches in the report rather than accepting a remote click.
    private static bool Stand(Behaviour item)
    {
        var col=item?item.GetComponent<Collider>():null;
        if(!col || !col.enabled || !item.isActiveAndEnabled || !GardenUiInput.Exploring) return false;
        var b=col.bounds;
        var centre=b.center;
        float foot=player.transform.position.y-player.controller.bounds.min.y;
        var candidates=new List<Vector3>();
        for(int i=0;i<16;i++)
        {
            float a=i*Mathf.PI/8;
            var dir=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            float radius=Mathf.Abs(dir.x)*b.extents.x+Mathf.Abs(dir.z)*b.extents.z;
            foreach(float offset in new[]{.43f,.14f,.60f,-.18f})
            {
                var column=centre+dir*Mathf.Max(.12f,radius+offset);
                var hits=Physics.RaycastAll(column+Vector3.up*1.6f,Vector3.down,4.3f,(1<<0)|(1<<3),QueryTriggerInteraction.Ignore);
                foreach(var hit in hits)
                {
                    if(hit.normal.y<.62f || hit.collider==col || hit.collider is CharacterController || hit.collider.GetComponentInParent<Agent>()) continue;
                    if(hit.point.y>Mathf.Max(centre.y+.2f,b.max.y-.05f))continue;
                    Vector3 pos=hit.point+Vector3.up*(foot+.13f);
                    var low=pos+Vector3.up*(.28f-foot);
                    if(Physics.CheckCapsule(low,low+Vector3.up*.52f,.205f,(1<<0)|(1<<3),QueryTriggerInteraction.Ignore)) continue;
                    candidates.Add(pos);
                }
            }
        }
        // Choose viewpoints that do not rely on an overlap with another collectible.
        foreach(var p in candidates)
        {
            var look=centre-p;look.y=0;
            if(look.sqrMagnitude<.001f)continue;
            var q=Quaternion.LookRotation(look);
            camera.currentX=q.eulerAngles.y;
            camera.currentY=16;
            player.Warp(p,q);
            Physics.SyncTransforms();
            player.controller.Move(Vector3.down*.20f);
            player.SendMessage("UpdateFocus");
            if(ReferenceEquals(player.CurrentAction,item))return true;
        }
        return false;
    }

    private static bool Use(Behaviour b,string code)
    {
        bool near=Stand(b);
        var focus=player.CurrentAction as Behaviour;
        string details=code+" @ "+player.transform.position.ToString("F2")+" "+(near?player.CurrentAction.GetPrompt():("nearest "+(focus?focus.name:"-")));
        bool success=near && player.Interact();
        Note(details,success);
        if(success)count++;
        return success;
    }

    private static IEnumerable<float> Collect(string id)
    {
        yield return .1f;
        var item=Object.FindObjectsOfType<ItemPickup>().FirstOrDefault(c=>c.itemToAdd && (c.itemToAdd.id==id||c.itemToAdd.itemName==id) && (id!="tool_clean"||c.itemToAdd.itemName=="扫帚"));
        if(!item){Note("Pickup "+id,false);yield break;}
        var data=item.itemToAdd;
        bool got=Use(item,"Pickup "+id);
        yield return .08f;
        if(got)Note(data.DisplayName+" stored",InventoryManager.Instance.HasItem(data));
    }

    private static IEnumerable<float> Repair(string id)
    {
        yield return .13f;
        var action=Object.FindObjectsOfType<FragmentCombineInteract>().FirstOrDefault(c=>c.requiredFragments.Any(p=>p && p.id==id));
        if(!action){Note("Repair unavailable "+id,false);yield break;}
        var result=action.repairedModelPrefab;
        var parts=action.requiredFragments.ToArray();
        bool used=Use(action,"Repair "+id);
        yield return .15f;
        if(used)Note(id+" restored",result && result.activeInHierarchy && parts.All(i=>InventoryManager.Instance.WasUsed(i)));
    }

    private static IEnumerable<float> Photograph(string id,Vector3 point,Vector3 look,string name)
    {
        yield return .24f;
        if(!GardenUiInput.CanExplore){Note("Lens unavailable "+id,false);yield break;}
        Camera.main.transform.rotation=Quaternion.LookRotation(look-point);
        camera.SendMessage("SwitchMode");
        yield return 1;
        for(int i=0;i<10 && camera.currentMode==UniversalCamera.CameraMode.Transition;i++)yield return .25f;
        if (id=="louchuang")
        {
            var last=Camera.main.transform.rotation;
            var behind=new Vector3(-3.57f,1.42f,-4.09f);
            var obstruction=Quaternion.LookRotation(new Vector3(-4.21f,1.41f,-3.46f)-behind);
            Camera.main.transform.SetPositionAndRotation(behind,obstruction);
            lens.CheckSubjects();
            Note("Reticle on tree rejected",lens.FocusedId==null);
            Camera.main.transform.rotation=last;
        }
        Camera.main.transform.position=point;
        yield return .18f;
        Picture(name);
        Landscape(name,point,look,false);
        int before=album.savedPhotos.Count;
        lens.TakePhoto();
        yield return .18f;
        string received=album.savedPhotos.Count>before?album.savedPhotos.Last().photoID:"-";
        Note("Lens "+id+" -> "+received,received==id);
        if(camera.currentMode==UniversalCamera.CameraMode.Photo) camera.SendMessage("SwitchMode");
        yield return 1.15f;
    }

    private static IEnumerable<float> Solve(bool sequential,string picture)
    {
        yield return .2f;
        var p=Object.FindObjectsOfType<RotatePuzzleInteraction>().FirstOrDefault(i=>i.isSequential==sequential);
        if(!p || !Use(p,"Dial "+picture))yield break;
        var controller=RotateMiniGameManager.Instance;
        yield return 1.2f;
        Picture(picture);
        controller.Cancel();
        yield return .15f;
        if(!Use(p,"Resume "+picture))yield break;
        for(int i=0;i<p.puzzleTargets.Length;i++)
        {
            if(!sequential && i>0) controller.SelectPart(1);
            var piece=p.puzzleTargets[i];
            for(int turn=0;turn<90;turn++)
            {
                float angle=Mathf.DeltaAngle(0,piece.localEulerAngles[(int)p.axisToRotate]);
                if(Mathf.Abs(angle)<.001f)break;
                controller.Turn(-Mathf.Sign(angle),.075f);
            }
            controller.Turn(0,0);
            yield return .05f;
        }
        Note("Aligned "+picture,p.Solved && !GardenUiInput.HasOwner);
        if(!p.Solved)controller.Cancel();
        yield return .28f;
    }

    private static IEnumerable<float> Wipe()
    {
        yield return .2f;
        var plaque=Object.FindObjectOfType<PlaqueWipeInteraction>();
        if(!plaque || !Use(plaque,"Plaque"))yield break;
        var ui=WipeMiniGameUI.Instance;
        var data=plaque.itemToAdd;
        yield return .35f;
        Picture("05-plaque");
        for(int i=0;i<9;i++)ui.Wipe(new Vector2(i/8f,.2f));
        ui.Cancel();
        yield return .2f;
        foreach(var delay in Switch(TimeManager.TimeState.Prosperity)) yield return delay;
        foreach(var delay in ResumeVisit(false))yield return delay;
        foreach(var delay in Switch(TimeManager.TimeState.Decay)) yield return delay;
        plaque=Object.FindObjectOfType<PlaqueWipeInteraction>();
        ui=WipeMiniGameUI.Instance;
        data=plaque.itemToAdd;
        if(!Use(plaque,"Resume plaque"))yield break;
        for(int k=0;k<12 && ui.wipePanel.activeInHierarchy;k++)
        {
            for(int j=0;j<16;j++)ui.Wipe(new Vector2((k%2==0?j:15-j)/15f,k/11f));
            yield return .025f;
        }
        yield return 2.25f;
        Note("Plaque finished",!ui.wipePanel.activeInHierarchy && InventoryManager.Instance.WasUsed(data));
        if(ui.wipePanel.activeInHierarchy) ui.Cancel();
    }
    private static IEnumerable<float> Talk(string where)
    {
        var guide=Object.FindObjectOfType<Maomao>();
        for(int f=0;f<8 && guide && !guide.IsPlayerNearby;f++)yield return .12f;
        if (!guide) {Note("Guide missing "+where,false);yield break;}
        bool near=guide.IsPlayerNearby;
        if(near) guide.SendMessage("BeginConversation");
        yield return .22f;
        bool talk=near && guide.dialoguePanel && guide.dialoguePanel.activeInHierarchy && GardenUiInput.HasOwner;
        Note("Guide available "+where+" @ "+guide.transform.position.ToString("F2")+" d="+
            Vector3.Distance(guide.transform.position,player.transform.position).ToString("F2"),talk);
        if(talk) guide.SendMessage("EndConversation");
        yield return .16f;
    }

    private static void RefreshScene()
    {
        player=Move3D.Active;
        camera=UniversalCamera.Instance;
        lens=Object.FindObjectOfType<PhotoSystem>();
        clock=TimeManager.Instance;
        album=AlbumManager.Instance;
        bag=Object.FindObjectOfType<InventoryUI>();
    }

    private static void Click(Transform root,string path)
    {
        var target=root.Find(path);
        if (!target || !target.gameObject.activeInHierarchy || !target.TryGetComponent<Button>(out var button))
            throw new InvalidOperationException("Unavailable button "+path);
        button.onClick.Invoke();
    }

    // Observe controller contacts from the running scene only. Do not move the
    // player, clear a lock, retry a failed save or relax the water threshold.
    private static bool ReadyToCheckpoint()
    {
        var mover=Move3D.Active;
        return mover && mover==player && mover.controller && mover.controller.enabled &&
            GardenUiInput.CanExplore && mover.controller.isGrounded && !mover.InAir &&
            mover.WaterDepth<=Move3D.DeepWater && !AlembicPhotoEventListener.IsRepairing &&
            !PlaqueWipeInteraction.IsFinishing && TimeManager.Instance && !TimeManager.Instance.IsSwitching;
    }

    private static string CheckpointState()
    {
        var mover=Move3D.Active;
        if(!mover || !mover.controller)return "missing controller";
        return "ground="+mover.controller.isGrounded+" air="+mover.InAir+
               " enabled="+mover.controller.enabled+" samePlayer="+(player==mover)+
               " depth="+mover.WaterDepth.ToString("F3")+" canExplore="+GardenUiInput.CanExplore+
               " repairing="+AlembicPhotoEventListener.IsRepairing+" finishing="+PlaqueWipeInteraction.IsFinishing+
               " switching="+(!TimeManager.Instance || TimeManager.Instance.IsSwitching)+
               " frame="+Time.frameCount;
    }

    private static IEnumerable<float> WaitForCheckpoint(string stage)
    {
        if(ReadyToCheckpoint()) yield break;
        var initial=CheckpointState();
        int polls=0;
        while (!ReadyToCheckpoint() && polls<36)
        {
            polls++;
            yield return .05f;
        }
        Debug.Log("REEL03_CONTACT "+stage+" polls="+polls+" initial="+initial+" final="+CheckpointState());
    }

    private static IEnumerable<float> ResumeVisit(bool complete)
    {
        foreach(var tick in WaitForCheckpoint("manual"))yield return tick;
        var pause=Object.FindObjectOfType<GardenPause>();
        var pose=player.transform.position;
        var state=clock.CurrentState;
        var photos=album.savedPhotos.Select(p=>p.photoID).ToArray();
        var collected=InventoryManager.Instance.inventory.Select(p=>p.id).ToArray();
        var consumed=InventoryManager.Instance.Used.Select(p=>p.id).OrderBy(x=>x).ToArray();
        var mask=WipeMiniGameUI.Instance.Cleaned;
        string file=GardenJournal.PreviewFile;
        if (!Application.isBatchMode || string.IsNullOrEmpty(file) || !Path.GetFullPath(file).StartsWith(
            Path.Combine(Path.GetTempPath(),"GardenVisitPreview-"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Expected an isolated preview visit file.");
        bool checkpointSaved=GardenJournal.Instance.Save() && File.Exists(file);
        Note("Manual checkpoint "+state+" @ "+pose.ToString("F2")+
            (checkpointSaved?"":" "+CheckpointState()),checkpointSaved);
        if(!checkpointSaved)yield break;
        pause.Open();
        yield return .4f;
        Note("Pause owns controls",pause.IsOpen && !GardenUiInput.CanExplore && Time.timeScale==0);
        if(!pause.IsOpen) yield break;
        if(!complete) Picture("19-pause");
        var panel=pause.transform.Find("Garden pause/Pause sheet");
        Click(panel,"Choices/Menu");
        yield return .18f;
        if(!complete) Picture("20-confirm");
        Click(panel,"Confirmation/Back");
        Click(panel,"Choices/Resume");
        yield return .2f;
        Note("Cancel return to menu",GardenUiInput.CanExplore && Time.timeScale>0);
        pause.Open();
        yield return .2f;
        Click(panel,"Choices/Menu");
        if(complete)
        {
            // Only the isolated editor fixture may be deliberately truncated.
            if (!File.Exists(file+".bak")) throw new Exception("Missing fixture backup");
            File.WriteAllText(file,"damaged editor preview");
            Click(panel,"Confirmation/Leave");
        }
        else Click(panel,"Confirmation/Save and leave");
        yield return 1.25f;
        for(int i=0;i<25 && !Object.FindObjectOfType<StartPanel>();i++) yield return .2f;
        yield return .55f;
        var start=Object.FindObjectOfType<StartPanel>();
        if(!start) throw new InvalidOperationException("No menu after scene reload");
        if(!complete) Picture("21-resume");
        Note("Fresh scene before continue",!GardenUiInput.Playing && AlbumManager.Instance.savedPhotos.Count==0 &&
            Object.FindObjectsOfType<ItemPickup>(true).Length==19 && Time.timeScale>0);
        Click(start.transform,"Resume visit");
        yield return 1.1f;
        RefreshScene();
        Note((complete?"Recovered backup":"Loaded visit")+" @ "+player.transform.position.ToString("F2"),GardenUiInput.CanExplore &&
            Vector3.Distance(pose,player.transform.position)<.6f && clock.CurrentState==state);
        if (!GardenUiInput.Playing) throw new Exception("Visit did not load.");
        foreach(var delay in Talk("loaded "+state))yield return delay;
        Note("Inventory restored "+collected.Length+" held "+consumed.Length+" used",
            collected.SequenceEqual(InventoryManager.Instance.inventory.Select(p=>p.id)) &&
            consumed.SequenceEqual(InventoryManager.Instance.Used.Select(p=>p.id).OrderBy(x=>x)));
        bool images=photos.SequenceEqual(album.savedPhotos.Select(p=>p.photoID));
        foreach(var photo in album.savedPhotos)
        {
            var small=photo.Decode(false);var big=photo.Decode(true);
            images=images && small && big && small.width>0 && big.width>0 && photo.annotation.Length>10;
            if(small)Object.Destroy(small);
            if(big)Object.Destroy(big);
        }
        Note("Decoded all saved photos and thumbnails "+photos.Length,images);
        Note("Restored entrance and consumed pickups",!Object.FindObjectOfType<AlembicPhotoEventListener>(true) &&
             !Object.FindObjectOfType<PhotoDestroyEventListener>(true) &&
             !Object.FindObjectsOfType<ItemPickup>(true).Any(x=>collected.Contains(x.itemToAdd.id)||consumed.Contains(x.itemToAdd.id)));
        if(!complete)
        {
            Note("Partial plaque pixels "+mask,mask>0 && mask==WipeMiniGameUI.Instance.Cleaned);
            Picture("22-returned");
            yield break;
        }
        var locks=Object.FindObjectsOfType<RotatePuzzleInteraction>(true);
        Note("Persisted mechanisms and vines",locks.Length==2 && locks.All(r=>r.Solved && !r.obj) &&
            !Object.FindObjectsOfType<RubbleInteraction>(true).Any(r=>r.requiredTool));
        Note("Persisted repairs and study door",!Object.FindObjectOfType<ItemPickup>(true) &&
            !Object.FindObjectOfType<PlaqueWipeInteraction>(true) && !Object.FindObjectOfType<FragmentCombineInteract>(true) &&
            Object.FindObjectOfType<PlayAnimationInteract>(true).Triggered);
        Note("Persisted water levels",Object.FindObjectsOfType<LakeWaterController>(true).All(l=>Mathf.Abs(l.transform.localPosition.y-l.endY)<.02f));
        Picture("23-study-continued");
            Stage("23-study",72,-1f);
        album.ToggleAlbum();
        yield return .45f;
        Picture("24-album-continued");
        if(album.IsOpen)album.ToggleAlbum();
        yield return .25f;
        foreach(var tick in WaitForCheckpoint("re-save"))yield return tick;
        Note("Can save again after backup recovery "+CheckpointState(),GardenJournal.Instance.Save() && new FileInfo(file).Length>100 &&
            new FileInfo(file+".bak").Length>100);
        // Remove preview files created by this batch only.
        if (File.Exists(file)) File.Delete(file);
        if (File.Exists(file+".bak")) File.Delete(file+".bak");
        if (!Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(file)).Any()) Directory.Delete(Path.GetDirectoryName(file),false);
    }

    private static IEnumerable<float> FullLakeWalk()
    {
        var steps=GameObject.Find(GardenQuay.ObjectName);
        if(!steps){Note("Pavilion stairs exist", false);yield break;}
        var t=steps.transform;
        var start=t.TransformPoint(0,.72f,-3.64f);
        var face=t.rotation;
        camera.currentX=face.eulerAngles.y;
        camera.currentY=15f;
        player.WarpToSurface(start,face);
        yield return .7f;
        var from=player.transform.position;
        float maxDepth=player.WaterDepth;
        var companion=Object.FindObjectOfType<Agent>();
        Note("Guide uses navigation without a second blocking controller",
            companion && companion.agent && companion.agent.isOnNavMesh &&
            (!companion.TryGetComponent<CharacterController>(out var guideBody) || !guideBody.enabled) &&
            companion.GetComponents<Collider>().Any(c=>c.enabled && c.isTrigger));
        float closest=float.PositiveInfinity;
        Vector2 limits=new Vector2(0,0);
        Picture("25-full-lake-approach");
        // Use the loaded scene at its real water level and the same controller
        // throughout. Stop frequently for Update() to run the shore protection.
        float distance=0f;
        for(int j=0;j<25;j++)
        {
            for(int i=0;i<4;i++)
            {
                var delta=t.forward*.04f;
                player.controller.Move(delta+Vector3.down*.041f);
                maxDepth=Mathf.Max(maxDepth,player.WaterDepth);
                distance+=.04f;
                closest=Mathf.Min(closest,Vector3.ProjectOnPlane(player.transform.position-companion.transform.position,Vector3.up).magnitude);
                float x=t.InverseTransformPoint(player.transform.position).x;
                limits=new Vector2(Mathf.Min(limits.x,x),Mathf.Max(limits.y,x));
            }
            yield return .05f;
        }
        yield return .3f;
        foreach(var tick in WaitForCheckpoint("upper landing"))yield return tick;
        var up=player.transform.position;
        bool dry=player.WaterDepth<=.035f;
        Picture("26-full-lake-crest");
        for(int j=0;j<10;j++)
        {
            for(int i=0;i<10;i++)player.controller.Move(-t.forward*.04f+Vector3.down*.041f);
            yield return .05f;
        }
        yield return .35f;
        foreach(var tick in WaitForCheckpoint("lower landing"))yield return tick;
        var end=player.transform.position;
        Note("Stair lateral range "+limits.ToString("F3")+" m, nearest guide "+closest.ToString("F3")+" m",closest>.425f && limits.magnitude<.06f);
        Note("Full lake stair round trip "+from.ToString("F2")+" crest "+up.ToString("F2")+
            " returned "+end.ToString("F2")+" peak depth "+maxDepth.ToString("F3")+
            " crestZ="+t.InverseTransformPoint(up).z.ToString("F3")+" dry="+dry+
            " startErr="+Vector3.Distance(start,from).ToString("F3")+
            " endErr="+Vector3.Distance(end,start).ToString("F3")+" "+CheckpointState(),
            distance>3.9f && Vector3.Distance(start,from)<.26f && up.y>1.6f && up.y<1.98f &&
            t.InverseTransformPoint(up).z>.07f && dry && Vector3.Distance(end,start)<.27f &&
            maxDepth>.2f && maxDepth<=Move3D.DeepWater && player.controller.isGrounded && GardenUiInput.CanExplore);
    }

    private static IEnumerable<float> HighWaterStone(string id)
    {
        var item=Object.FindObjectsOfType<ItemPickup>().FirstOrDefault(p=>p.itemToAdd && p.itemToAdd.id==id);
        if(!item || !Stand(item)){Note("Reach stone "+id,false);yield break;}
        var at=player.transform.position;
        yield return .72f;
        Note("High water "+id+" depth "+player.WaterDepth.ToString("F3")+" @ "+player.transform.position.ToString("F2"),
            Vector3.Distance(at,player.transform.position)<.5f && ReferenceEquals(player.CurrentAction,item));
        var data=item.itemToAdd;
        bool picked=player.Interact();
        if(picked)count++;
        yield return .14f;
        Note("High water pickup "+id,picked && InventoryManager.Instance.HasItem(data));
    }

    private static IEnumerator Tour()
    {
        var menu=Object.FindObjectOfType<StartPanel>();
        if(!menu) throw new InvalidOperationException("Missing menu");
        menu.start.onClick.Invoke();
        yield return 1.25f;
        player=Move3D.Active;
        camera=UniversalCamera.Instance;
        lens=Object.FindObjectOfType<PhotoSystem>();
        clock=TimeManager.Instance;
        album=AlbumManager.Instance;
        bag=Object.FindObjectOfType<InventoryUI>();
        Note("Start "+player.transform.position.ToString("F2"),GardenUiInput.CanExplore);
        Picture("00-start");
        Stage("00-start",48,1f);
        foreach(var delay in Photograph("zhaobi_full",new Vector3(2.36f,1.42f,10.52f),new Vector3(2.38f,.87f,7.98f),"01-entrance"))yield return delay;
        for(int i=0;i<23 && AlembicPhotoEventListener.IsRepairing;i++)yield return .5f;
        Note("Restored entrance",!Object.FindObjectOfType<AlembicPhotoEventListener>(true));
        foreach(var delay in Switch(TimeManager.TimeState.Prosperity)) yield return delay;
        foreach(var delay in Collect("扫帚")) yield return delay;
        foreach(var delay in Switch(TimeManager.TimeState.Decay)) yield return delay;
        Use(Object.FindObjectsOfType<RubbleInteraction>().FirstOrDefault(r=>r.name=="障碍"),"Entry path");
        for(int i=1;i<=7;i++)
            foreach(var delay in Collect("fragment0"+i))yield return delay;
        bag.Open();
        yield return .3f;
        Picture("02-fragments");
        bag.Close();
        foreach(var delay in Repair("fragment01")) yield return delay;
        yield return 4.35f;
        foreach(var delay in Photograph("louchuang",new Vector3(-5.03f,1.42f,-4.90f),new Vector3(-6.49f,1.26f,-2.31f),"03-window"))yield return delay;
        foreach(var id in new[]{"suipian","suipian1","leg"})
            foreach(var delay in Collect(id))yield return delay;
        foreach(var id in new[]{"suipian","leg"})
            foreach(var delay in Repair(id))yield return delay;
        foreach(var delay in Switch(TimeManager.TimeState.Prosperity))yield return delay;
        var branch=Object.FindObjectsOfType<ItemPickup>().FirstOrDefault(i=>i.name=="枯枝");
        if(branch && Stand(branch)) {yield return .35f; Picture("04-twig");}
        foreach(var delay in Collect("带芽枝条")) yield return delay;
        foreach(var delay in Switch(TimeManager.TimeState.Decay))yield return delay;
        foreach(var delay in Repair("budding_branch"))yield return delay;
        foreach(var delay in Wipe())yield return delay;
        var lake=Object.FindObjectsOfType<LakeWaterController>().FirstOrDefault(l=>l.name=="旧湖");
        if(lake)Note("Lake y="+lake.transform.localPosition.y.ToString("F3"),Mathf.Abs(lake.transform.localPosition.y-lake.endY)<.02f);
        foreach(var delay in FullLakeWalk())yield return delay;
        foreach(var delay in HighWaterStone("stone"))yield return delay;
        foreach(var delay in HighWaterStone("stone1"))yield return delay;
        foreach(var delay in Repair("stone"))yield return delay;
        foreach(var delay in Photograph("duijing_ting",new Vector3(-1.35f,2.6f,-22.8f),new Vector3(2.3f,2.42f,-24.88f),"06-pavilion")) yield return delay;
        var boat=Object.FindObjectOfType<BoatTimelineInteract>();
        if(boat && Use(boat,"Boarding"))
        {
            yield return 1.3f;
            if(boat.boatFPCamera && boat.boatFPCamera.isActiveAndEnabled) Picture("07-boat",boat.boatFPCamera);
            BoatFilm(boat);
            for(int i=0;GardenUiInput.HasOwner && i<120;i++)yield return .5f;
            Note("Dock "+player.transform.position.ToString("F2")+" camera "+(Camera.main?Camera.main.name:"-"),
                player.controller.enabled && !GardenUiInput.HasOwner && Vector3.Distance(player.transform.position,boat.disembarkPoint.position)<1.8f);
        }
        if(!GardenUiInput.Playing || GardenUiInput.HasOwner) throw new InvalidOperationException("Still on boat");
        yield return .45f;
        Picture("08-landing");
        foreach(var delay in Talk("dock"))yield return delay;
        foreach(var id in new[]{"lanhua","fenweizhu","heisong","zhuzi"})
            foreach(var delay in Collect(id))yield return delay;
        foreach(var id in new[]{"lanhua","fenweizhu","heisong","zhuzi"})
            foreach(var delay in Repair(id))yield return delay;
        foreach(var delay in Photograph("kuangjing",new Vector3(-4.07f,2.67f,-72.09f),new Vector3(-2.52f,1.98f,-76.44f),"09-bamboo"))yield return delay;
        foreach(var delay in Solve(false,"10-dial"))yield return delay;
        foreach(var delay in Photograph("loujing",new Vector3(-2.18f,2.54f,-96.45f),new Vector3(-2.5f,1.76f,-99.63f),"11-sundial"))yield return delay;
        foreach(var delay in Solve(true,"12-stones"))yield return delay;
        var summit=Object.FindObjectsOfType<RotatePuzzleInteraction>().FirstOrDefault(r=>r.summit);
        if(summit && summit.Solved && Use(summit,"Ascend"))
        {
            yield return 1.8f;
            Note("Summit "+player.transform.position.ToString("F2"),!GardenUiInput.HasOwner && player.transform.position.y>15);
            Picture("13-summit");
            Stage("13-summit",48,-1f);
            foreach(var delay in Talk("summit"))yield return delay;
        }
        foreach(var delay in Switch(TimeManager.TimeState.Prosperity)) yield return delay;
        Reprise();
        foreach(var delay in Collect("剪刀"))yield return delay;
        foreach(var delay in Switch(TimeManager.TimeState.Decay))yield return delay;
        foreach(var vine in Object.FindObjectsOfType<RubbleInteraction>().Where(r=>r.requiredTool && r.requiredTool.id=="tool_clean1").OrderBy(r=>r.transform.position.x))
        {
            Use(vine,"Vines "+vine.name);
            yield return .2f;
        }
        foreach(var delay in Photograph("jiejing",new Vector3(3.50f,17.65f,-118.62f),new Vector3(-1f,12.98f,-111.2f),"14-garden"))yield return delay;
        album.ToggleAlbum();
        yield return .44f;
        Picture("15-six-views");
        Note("Six techniques "+string.Join(",",album.savedPhotos.Select(p=>p.photoID)),album.savedPhotos.Select(p=>p.photoID).Distinct().Count()==6);
        if(album.IsOpen)album.ToggleAlbum();
        yield return .2f;
        var exit=Object.FindObjectOfType<TeleportInteract>();
        if(Use(exit,"Study"))
        {
            yield return 1.7f;
            Note("Courtyard "+player.transform.position.ToString("F2"),GardenUiInput.CanExplore && player.transform.position.z < -125 && player.transform.position.y > 1.25f);
            Picture("16-study");
            Stage("16-courtyard",48,1f);
            foreach(var delay in Talk("courtyard"))yield return delay;
        }
        Use(Object.FindObjectOfType<PlayAnimationInteract>(),"Door");
        yield return 1.5f;
        var reading=Object.FindObjectOfType<VideoReadInteract>();
        if(Use(reading,"Book"))
        {
            yield return 1;
            reading.ShowBook();
            yield return .4f;
            Note("Book shown",reading.nextUIPanel && reading.nextUIPanel.activeInHierarchy);
            Picture("17-reading");
            var reader=Object.FindObjectOfType<book>();
            if(reader)
            {
                var pageImage=reader.GetComponent<Image>();
                var spreads=new List<Sprite>{pageImage.sprite};
                var tips=reading.nextUIPanel.GetComponentsInChildren<TMP_Text>();
                Note("Reading controls",tips.Any(t=>t.text.Contains("翻页") && t.isActiveAndEnabled && t.textInfo.characterCount>5));
                for(int step=1;step<=5;step++)
                {
                    reader.PlayAnimation();
                    yield return 1.65f;
                    Picture(step==1?"18-next-page":"18-page-"+(step+1));
                    spreads.Add(pageImage.sprite);
                }
                Note("Distinct book spreads "+spreads.Distinct().Count(),spreads.Distinct().Count()==6 && reader.Page==5);
                Note("Last page controls",tips.Any(t=>t.text.Contains("首页")));
                Click(reading.nextUIPanel.transform,"Book controls/Page buttons/Previous");
                yield return 1.5f;
                Note("Return to fifth spread",reader.Page==4 && pageImage.sprite==spreads[4]);
                reader.PlayAnimation();
                yield return 1.5f;
                reader.PlayAnimation();
                yield return .2f;
                Note("Wrap to the first spread",reader.Page==0 && pageImage.sprite==spreads[0]);
                reader.Previous();
                yield return .2f;
                Note("Wrap back to the last spread",reader.Page==5 && pageImage.sprite==spreads[5]);
            }
            reading.Close();
            yield return .3f;
            reached=GardenUiInput.CanExplore;
            Note("Controls restored after reading",reached);
        }
        if (reached)
        {
            foreach(var tick in WaitForCheckpoint("complete visit"))yield return tick;
            bool completeSaved=GardenJournal.Instance.Save();
            Note("Complete visit before backup "+CheckpointState(),completeSaved);
            if(completeSaved)
            {
                yield return .16f;
                foreach(var delay in ResumeVisit(true))yield return delay;
            }
        }
        Note("Exhibits visited "+count,count==42);
        Note("Film exposures "+filmed+"/1992",filmed==1992);
    }
}
