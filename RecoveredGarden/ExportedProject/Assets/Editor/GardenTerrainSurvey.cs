using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class GardenTerrainSurvey
{
    [Serializable] public class MeshRow { public string path,id,mesh;public bool active;public int layer;public Vector3 center,size;public string[] materials;public Vector3[] vertices;public int[] triangles; }
    [Serializable] public class ColliderRow { public string path,type,mesh;public bool enabled,active,trigger,convex,rigidbody;public int layer;public Vector3 center,size; }
    [Serializable] public class ScriptRow { public string path,type,data;public Vector3 position; }
    [Serializable] public class Survey { public MeshRow[] meshes;public ColliderRow[] colliders;public ScriptRow[] navigation;public string[] surfaceMethods;public string camera,player;public int navVertices; }
    public static string Output(string file){var p=GardenRepairTools.Evidence("terrain-nav/"+file);Directory.CreateDirectory(Path.GetDirectoryName(p));return p;}
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var meshes=new List<MeshRow>();
        foreach(var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
        {
            var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;
            bool ground=r.sharedMaterials.Any(m=>m&&m.shader.name=="Garden/Grass Ground");
            var row=new MeshRow{path=GardenWallSurvey.PathOf(r.transform),id=GlobalObjectId.GetGlobalObjectIdSlow(r.gameObject).ToString(),active=r.gameObject.activeInHierarchy,layer=r.gameObject.layer,mesh=AssetDatabase.GetAssetPath(mf.sharedMesh),center=r.bounds.center,size=r.bounds.size,materials=r.sharedMaterials.Select(m=>m?AssetDatabase.GetAssetPath(m):"").ToArray()};
            if(ground){row.vertices=mf.sharedMesh.vertices.Select(v=>r.transform.TransformPoint(v)).ToArray();row.triangles=mf.sharedMesh.triangles;}
            meshes.Add(row);
        }
        var cols=UnityEngine.Object.FindObjectsOfType<Collider>(true).Select(c=>new ColliderRow{path=GardenWallSurvey.PathOf(c.transform),type=c.GetType().Name,mesh=c is MeshCollider&&((MeshCollider)c).sharedMesh?AssetDatabase.GetAssetPath(((MeshCollider)c).sharedMesh):"",enabled=c.enabled,active=c.gameObject.activeInHierarchy,trigger=c.isTrigger,convex=c is MeshCollider&&((MeshCollider)c).convex,rigidbody=c.attachedRigidbody,layer=c.gameObject.layer,center=c.bounds.center,size=c.bounds.size}).ToArray();
        var nav=UnityEngine.Object.FindObjectsOfType<Component>(true).Where(c=>c&&(c.GetType().Name.Contains("NavMesh")||c is Agent)).Select(c=>new ScriptRow{path=GardenWallSurvey.PathOf(c.transform),type=c.GetType().FullName,position=c.transform.position,data=EditorJsonUtility.ToJson(c)}).ToArray();
        var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Unity.AI.Navigation.NavMeshSurface")).FirstOrDefault(t=>t!=null);
        var methods=type==null?new string[0]:type.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Select(m=>m.Name+":"+(m.GetMethodBody()?.GetILAsByteArray()?.Length??0)).ToArray();
        var report=new Survey{meshes=meshes.ToArray(),colliders=cols,navigation=nav,surfaceMethods=methods,camera=EditorJsonUtility.ToJson(UnityEngine.Object.FindObjectOfType<UniversalCamera>()),player=EditorJsonUtility.ToJson(UnityEngine.Object.FindObjectOfType<CharacterController>()),navVertices=NavMesh.CalculateTriangulation().vertices.Length};
        File.WriteAllText(Output("survey.json"),JsonUtility.ToJson(report));Debug.Log("TERRAIN_SURVEY_OK meshes="+meshes.Count+" colliders="+cols.Length+" nav="+nav.Length);
    }
}
