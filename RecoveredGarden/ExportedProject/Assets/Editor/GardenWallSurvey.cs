using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class GardenWallSurvey
{
    [Serializable] public class Part { public string path, id, mesh; public Vector3 position, center, size; public string[] materials, scripts; public Vector3[] vertices; public Vector2[] uv; public int[] triangles, submeshCounts; }
    [Serializable] public class Anchor { public string path, repaired; public Vector3 position, center, size; }
    [Serializable] public class Survey { public Anchor[] interactions; public Part[] parts; }
    public static string PathOf(Transform t) => t.parent ? PathOf(t.parent)+"/"+t.name : t.name;
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var anchors=UnityEngine.Object.FindObjectsOfType<FragmentCombineInteract>(true);
        var all=UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true);
        var rows=new List<Part>();
        foreach(var r in all)
        {
            var path=PathOf(r.transform);
            bool wall=path.Contains("围墙") || path.Contains("墙体");
            bool nearby=anchors.Any(a=>Vector3.Distance(a.transform.position,r.bounds.center)<14);
            if(!wall && !nearby)continue;
            var mf=r.GetComponent<MeshFilter>();if(!mf || !mf.sharedMesh)continue;
            var mesh=mf.sharedMesh;
            var p=new Part{path=path,id=GlobalObjectId.GetGlobalObjectIdSlow(r.gameObject).ToString(),mesh=AssetDatabase.GetAssetPath(mesh),position=r.transform.position,center=r.bounds.center,size=r.bounds.size,materials=r.sharedMaterials.Select(m=>m?AssetDatabase.GetAssetPath(m):"").ToArray(),scripts=r.GetComponentsInParent<MonoBehaviour>(true).Select(m=>m?m.GetType().Name:"Missing").ToArray()};
            if(wall || anchors.Any(a=>r.transform.IsChildOf(a.transform) || (a.repairedModelPrefab && r.transform.IsChildOf(a.repairedModelPrefab.transform))))
            {
                p.vertices=mesh.vertices.Select(v=>r.transform.TransformPoint(v)).ToArray();p.uv=mesh.uv;
                p.triangles=mesh.triangles;p.submeshCounts=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).Length).ToArray();
            }
            rows.Add(p);
        }
        var report=new Survey{interactions=anchors.Select(a=>{var rs=a.GetComponentsInChildren<Renderer>(true);var b=new Bounds(a.transform.position,Vector3.zero);if(rs.Length>0){b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);}return new Anchor{path=PathOf(a.transform),repaired=a.repairedModelPrefab?PathOf(a.repairedModelPrefab.transform):"",position=a.transform.position,center=b.center,size=b.size};}).ToArray(),parts=rows.ToArray()};
        File.WriteAllText(GardenRepairTools.Evidence("wall-survey.json"),JsonUtility.ToJson(report));
        Debug.Log("WALL_SURVEY_OK anchors="+anchors.Length+" parts="+rows.Count);
    }
}
