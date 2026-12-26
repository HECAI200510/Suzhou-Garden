using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

[InitializeOnLoad]
public static class GardenTerrainPreview
{
    private const string Active="GardenTerrainPreview.Active",Stage="GardenTerrainPreview.Stage",Due="GardenTerrainPreview.Due";
    [Serializable] public class Route {public string era,name,status;public bool startFound,endFound;public Vector3 start,end;public Vector3[] corners;}
    [Serializable] public class MeshDump {public Vector3[] vertices;public int[] indices;}
    [Serializable] public class Report {public bool menuWhiteOutlinedHupo,groundMatchesMesh,cameraAboveGround,walkAcrossSlope,agentReachedTarget,agentOnMeshAfterSwitch,eraDataSwitched;public int groundColliders,walkSteps;public float walkEndZ,agentDistance;public Route[] routes;public string[] errors;}
    private static Report report=new Report();private static List<string> errors=new List<string>();private static List<Route> routes=new List<Route>();
    private static NavMeshAgent probe;private static Vector3 destination;private static double agentDeadline;
    static GardenTerrainPreview(){EditorApplication.playModeStateChanged+=OnMode;EditorApplication.update+=Tick;Application.logMessageReceived+=OnLog;}
    private static void OnLog(string message,string stack,LogType type){if(SessionState.GetBool(Active,false)&&EditorApplication.isPlaying&&(type==LogType.Error||type==LogType.Exception||message.Contains("Failed to create agent")))errors.Add(message);}
    public static void ApplyAndBegin(){GardenTerrainRepair.Apply();Begin();}
    [MenuItem("Tools/Garden/Verify navigation routes")]
    public static void Begin(){if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;SessionState.SetBool(Active,true);SessionState.SetInt(Stage,0);ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");EditorApplication.isPlaying=true;}
    private static void OnMode(PlayModeStateChange mode){if(!SessionState.GetBool(Active,false))return;if(mode==PlayModeStateChange.EnteredPlayMode){ShaderUtil.allowAsyncCompilation=false;Application.runInBackground=true;Next(0,7);}if(mode==PlayModeStateChange.EnteredEditMode&&SessionState.GetInt(Stage,0)==99){SessionState.SetBool(Active,false);if(Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt("GardenTerrainPreview.Exit",0));}}
    private static void Next(int stage,float delay){SessionState.SetInt(Stage,stage);SessionState.SetFloat(Due,(float)EditorApplication.timeSinceStartup+delay);}
    private static void Capture(string file){GardenArtPreview.Capture(Camera.main,"../terrain-nav/"+file);}
    private static void Tick()
    {
        if(!SessionState.GetBool(Active,false)||!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<SessionState.GetFloat(Due,float.MaxValue))return;
        try
        {
            int stage=SessionState.GetInt(Stage,0);
            if(stage==0)
            {
                var menu=UnityEngine.Object.FindObjectOfType<StartPanel>();if(!menu||menu.group.alpha<.99f){Next(0,1);return;}menu.setting.onClick.Invoke();Next(1,.7f);
            }
            else if(stage==1)
            {
                var menu=UnityEngine.Object.FindObjectOfType<SettingPanel>();var labels=menu.GetComponentsInChildren<Text>();
                report.menuWhiteOutlinedHupo=labels.Length==3&&labels.All(t=>t.color==Color.white&&t.font.name=="STHUPO"&&t.GetComponent<Outline>()&&t.GetComponent<Outline>().effectColor==Color.black);
                Capture("01-settings.png");menu.quit.onClick.Invoke();Next(2,.7f);
            }
            else if(stage==2)
            {
                UnityEngine.Object.FindObjectOfType<StartPanel>().start.onClick.Invoke();GardenTutorialHud.SetGameActive(false);
                foreach(var menu in UnityEngine.Object.FindObjectsOfType<BasePanel>())menu.gameObject.SetActive(false);
                var camera=UnityEngine.Object.FindObjectOfType<UniversalCamera>();camera.isInputLocked=true;
                var player=UnityEngine.Object.FindObjectOfType<Move3D>();player.isInputLocked=true;
                var ground=UnityEngine.Object.FindObjectsOfType<MeshRenderer>().Where(r=>r.sharedMaterials.Any(m=>m&&m.shader.name=="Garden/Grass Ground")).ToArray();
                report.groundColliders=ground.Length;report.groundMatchesMesh=ground.All(r=>r.GetComponent<MeshCollider>()&&r.GetComponent<MeshCollider>().enabled&&!r.GetComponent<MeshCollider>().convex&&MatchesSurface(r)&&!r.GetComponents<BoxCollider>().Any(c=>c.enabled));
                CheckRoutes("Decay");CheckWalking();CheckCamera(camera);
                var cam=Camera.main;cam.transform.position=new Vector3(1.4f,1.65f,-82.4f);cam.transform.LookAt(new Vector3(-3.2f,1.7f,-74.6f));Capture("02-lake-window.png");
                cam.transform.position=new Vector3(5,9,-85);cam.transform.LookAt(new Vector3(-3,0,-74));Capture("03-bank-overview.png");
                cam.transform.position=new Vector3(-1.5f,2.85f,-16.5f);cam.transform.LookAt(new Vector3(1.55f,.8f,-20.3f));Capture("04-quay.png");
                cam.transform.position=new Vector3(4.4f,2.3f,-16.9f);cam.transform.LookAt(new Vector3(1.65f,.65f,-19.8f));Capture("05-quay-side.png");
                if(!NavMesh.SamplePosition(new Vector3(2,0,-81.5f),out var a,2,NavMesh.AllAreas)||!NavMesh.SamplePosition(new Vector3(2,1,-71),out var b,2,NavMesh.AllAreas))throw new Exception("Local traversal endpoints not on NavMesh");
                var go=new GameObject("Navigation verification agent");go.transform.position=a.position;probe=go.AddComponent<NavMeshAgent>();probe.radius=.32f;probe.height=1.6f;probe.speed=3;probe.acceleration=12;probe.angularSpeed=720;probe.stoppingDistance=.1f;destination=b.position;probe.SetDestination(destination);agentDeadline=EditorApplication.timeSinceStartup+20;Next(3,1);
            }
            else if(stage==3)
            {
                report.agentDistance=Vector3.Distance(probe.transform.position,destination);
                if(report.agentDistance>.3f&&EditorApplication.timeSinceStartup<agentDeadline){Next(3,.5f);return;}
                report.agentReachedTarget=report.agentDistance<.3f;
                var player=UnityEngine.Object.FindObjectOfType<Move3D>();
                if (player) player.isInputLocked=false;
                TimeManager.Instance.StartCoroutine("SwitchTimeRoutine");Next(4,2);
            }
            else if(stage==4)
            {
                var state=UnityEngine.Object.FindObjectOfType<GardenNavigationState>();report.eraDataSwitched=TimeManager.Instance.CurrentState==TimeManager.TimeState.Prosperity&&state.surface.navMeshData==state.prosperity;
                CheckRoutes("Prosperity");report.agentOnMeshAfterSwitch=UnityEngine.Object.FindObjectsOfType<NavMeshAgent>().Where(a=>a.enabled).All(a=>a.isOnNavMesh);
                if (Application.isBatchMode)
                {
                    int missed=GardenWalkingTest.Verify();
                    if (missed>0) errors.Add("GARDEN_WALK_INCOMPLETE "+missed+" legs require review.");
                }
                Finish();
            }
        }
        catch(Exception e){errors.Add(e.ToString());Finish();}
    }
    private static bool MatchesSurface(MeshRenderer renderer)
    {
        var collider = renderer.GetComponent<MeshCollider>();
        if (!collider || !collider.sharedMesh) return false;
        if (collider.sharedMesh == renderer.GetComponent<MeshFilter>().sharedMesh)
            return !renderer.isPartOfStaticBatch;
        if (!AssetDatabase.GetAssetPath(collider.sharedMesh).StartsWith(GardenCollisionMesh.Folder + "/")) return false;
        var bounds = renderer.bounds;
        bounds.Expand(.4f + .08f * bounds.extents.magnitude);
        var mesh = collider.sharedMesh;
        foreach (var v in mesh.vertices)
            if (!bounds.Contains(renderer.transform.TransformPoint(v))) return false;
        return mesh.vertexCount >= 3;
    }
    private static void CheckRoutes(string era)
    {
        var points=new[]{new Vector3(2,0,9),new Vector3(1,0,-12),new Vector3(2,0,-35),new Vector3(2,0,-58),new Vector3(2,0,-81.5f),new Vector3(2,1,-71),new Vector3(-7,1,-77),new Vector3(-7,1,-70),new Vector3(-.15f,-.08f,-18.04f),new Vector3(2.61f,1,-20.93f)};
        int[,] pairs={{0,1},{1,2},{2,3},{4,5},{4,6},{6,7},{8,9}};
        for(int i=0;i<pairs.GetLength(0);i++)
        {
            var route=new Route{era=era,name=pairs[i,0]==8?"Pavilion steps":"Route "+pairs[i,0]+" to "+pairs[i,1]};route.startFound=NavMesh.SamplePosition(points[pairs[i,0]],out var a,2,NavMesh.AllAreas);route.endFound=NavMesh.SamplePosition(points[pairs[i,1]],out var b,2,NavMesh.AllAreas);route.start=a.position;route.end=b.position;
            if(pairs[i,0]==8&&(a.position.y>.1f||b.position.y<.9f))errors.Add(era+" stairs sampled wrong surface.");
            var path=new NavMeshPath();if(route.startFound&&route.endFound)NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path);route.status=path.status.ToString();route.corners=path.corners;routes.Add(route);
        }
        var mesh=NavMesh.CalculateTriangulation();File.WriteAllText(GardenTerrainSurvey.Output("nav-"+era+".json"),JsonUtility.ToJson(new MeshDump{vertices=mesh.vertices,indices=mesh.indices}));
    }
    private static void CheckWalking()
    {
        var obj=new GameObject("Terrain walking verification");obj.layer=2;
        var bank=GameObject.Find("LakeWindow_Terrain").GetComponent<MeshCollider>();
        var ray=new Ray(new Vector3(2,8,-82),Vector3.down);if(!bank.Raycast(ray,out var hit,15))throw new Exception("Bank walk start has no surface");
        obj.transform.position=hit.point+Vector3.up*.04f;var controller=obj.AddComponent<CharacterController>();controller.radius=.22f;controller.height=1.46f;controller.center=new Vector3(0,.73f,0);controller.skinWidth=.025f;controller.slopeLimit=45;controller.stepOffset=.3f;controller.minMoveDistance=0;
        int penetrations=0;
        for(int i=0;i<220;i++)
        {
            controller.Move(new Vector3(0,-.08f,.04f));
            var point=obj.transform.position;if(bank.Raycast(new Ray(new Vector3(point.x,8,point.z),Vector3.down),out hit,15)&&point.y<hit.point.y-.12f)penetrations++;
        }
        report.walkSteps=220;report.walkEndZ=obj.transform.position.z;report.walkAcrossSlope=penetrations==0&&obj.transform.position.z>-73.5f;UnityEngine.Object.DestroyImmediate(obj);
    }
    private static void CheckCamera(UniversalCamera camera)
    {
        var original=camera.target;var obj=new GameObject("Camera terrain verification");obj.transform.position=new Vector3(2,1.5f,-81);
        camera.target=obj.transform;var safe=camera.ResolveObstruction(new Vector3(2,-1,-83));
        var bank=GameObject.Find("LakeWindow_Terrain").GetComponent<MeshCollider>();bank.Raycast(new Ray(new Vector3(safe.x,8,safe.z),Vector3.down),out var floor,15);report.cameraAboveGround=safe.y>=floor.point.y+.10f;
        camera.target=original;UnityEngine.Object.DestroyImmediate(obj);
    }
    private static void Finish()
    {
        report.routes=routes.ToArray();report.errors=errors.ToArray();File.WriteAllText(GardenTerrainSurvey.Output("verification.json"),JsonUtility.ToJson(report,true));
        bool ok=report.menuWhiteOutlinedHupo&&report.groundMatchesMesh&&report.cameraAboveGround&&report.walkAcrossSlope&&report.agentReachedTarget&&report.agentOnMeshAfterSwitch&&report.eraDataSwitched&&routes.Count==14&&routes.All(r=>r.startFound&&r.endFound&&r.status=="PathComplete")&&errors.Count==0;
        Debug.Log(ok?"GARDEN_ROUTES_OK":"GARDEN_ROUTES_FAILED");
        SessionState.SetInt("GardenTerrainPreview.Exit",ok?0:2);Next(99,999);EditorApplication.isPlaying=false;
    }
}
