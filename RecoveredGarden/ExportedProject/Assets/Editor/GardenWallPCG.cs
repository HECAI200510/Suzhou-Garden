using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GardenWallPCG
{
    private const string Folder="Assets/ArtPass/Walls",Scene="Assets/Scenes/level0.unity";

    [Serializable] private class Report {public string[] replacedRoots; public bool boundsMatch,solidAtJoints,interactionsPreserved;public int renderers,triangles;public Vector3 center,size;public string scene,prefab;}
    [MenuItem("Tools/游园修缮志/墙体/应用 Blender 生成墙体")]
    public static void ApplyFromMenu(){if (!Application.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Apply();}
    [MenuItem("Tools/游园修缮志/墙体/定位新墙体")]
    public static void Locate(){var go=GameObject.Find("WestWall_PCG");if(go){Selection.activeGameObject=go;if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.FrameSelected();}}
    private static Material MaterialFor(string name)
    {
        string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat){if(name.Contains("Plaster") && !mat.GetTexture("_BaseMap")){mat.SetColor("_BaseColor",Color.white);mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture2D/texture_pbr_20250901_8.png"));EditorUtility.SetDirty(mat);}return mat;}
        mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
        mat.SetColor("_BaseColor",name.Contains("Plaster")?new Color(.89f,.88f,.83f):name.Contains("Stone")?new Color(.30f,.34f,.35f):new Color(.18f,.23f,.25f));
        mat.SetFloat("_Smoothness",name.Contains("Tile")?.16f:.04f);mat.SetFloat("_Metallic",0);mat.enableInstancing=true;
        if(name.Contains("Plaster")){mat.SetColor("_BaseColor",Color.white);mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture2D/texture_pbr_20250901_8.png"));}
        AssetDatabase.CreateAsset(mat,path);return mat;
    }
    private static string Interactions()
    {
        return string.Join("\n",UnityEngine.Object.FindObjectsOfType<FragmentCombineInteract>(true).OrderBy(a=>GardenWallSurvey.PathOf(a.transform)).Select(a=>GardenWallSurvey.PathOf(a.transform)+"|"+(a.repairedModelPrefab?GardenWallSurvey.PathOf(a.repairedModelPrefab.transform):"")+"|"+a.requiredFragments.Count+"|"+a.transform.position));
    }
    public static void Apply()
    {
        ShaderUtil.allowAsyncCompilation=false;
        EditorSceneManager.OpenScene(Scene);
        string backup=GardenRepairTools.Evidence("../recovery-backups/wall-pcg-20260925/level0.unity");
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        if (!File.Exists(backup)) File.Copy(Scene, backup);
        ApplyRoute("WestWall_PCG", new[] { "新场景/地形/围墙/围墙 (15)", "新场景/地形/围墙/围墙 (14)", "新场景/地形/围墙/围墙 (13)", "新场景/地形/围墙/围墙 (16)" },
            new[] { new Vector3(-9.62602f, 1.5f, 3.29983f), new Vector3(-10.93373f, 1.5f, -3.53005f), new Vector3(-17.95087f, 1.5f, -15.61911f), new Vector3(-19.70961f, 1.5f, -31.38700f), new Vector3(-17.70500f, 1.5f, -45.96615f) },
            new Vector3(-14.1f, 2.9f, -15f), new Vector3(-18.35f, 2.75f, -16.6f));
        ApplyRoute("EastWall_PCG", new[] { "新场景/地形/围墙/围墙 (10)", "新场景/地形/围墙/围墙 (11)" },
            new[] { new Vector3(7.03000f, 1.5f, -10.43000f), new Vector3(7.46000f, 1.5f, -18.81000f), new Vector3(8.17000f, 1.5f, -34.12000f), new Vector3(8.86000f, 1.5f, -41.95000f) },
            new Vector3(2f, 2.7f, -18f), new Vector3(7.2f, 2.75f, -21f));
        ApplyRoute("SouthWall_PCG", new[] { "新场景/地形/围墙/围墙 (31)", "新场景/地形/围墙/围墙 (32)", "新场景/地形/围墙/围墙 (27)" },
            new[] { new Vector3(-23.90000f, 1.5f, -103.40000f), new Vector3(-23.50000f, 1.5f, -150.90000f), new Vector3(15.20000f, 1.5f, -150.90000f) },
            new Vector3(-18f, 3f, -143f), new Vector3(-23f, 2.3f, -149f));
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("WALL_PCG_APPLIED_OK");
    }

    private static void ApplyRoute(string wallName, string[] Roots, Vector3[] route, Vector3 eye, Vector3 look)
    {
        string PrefabPath = Folder + "/" + wallName + ".prefab";
        string modelPath = Folder + "/" + wallName + ".fbx";
        var all=UnityEngine.Object.FindObjectsOfType<Transform>(true);
        var original=Roots.Select(path=>all.Single(t=>GardenWallSurvey.PathOf(t)==path).gameObject).ToArray();
        if(original.Any(o=>o.GetComponentsInChildren<MonoBehaviour>(true).Length!=0))throw new Exception("Wall has gameplay scripts; review before replacing");
        string interactions=Interactions();
        var camera=new GameObject("Wall inspection camera").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.fieldOfView=62;camera.nearClipPlane=.08f;camera.farClipPlane=300;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true; camera.enabled=false;
        camera.transform.position=eye;camera.transform.LookAt(look);
        var existing=GameObject.Find(wallName);if(existing)UnityEngine.Object.DestroyImmediate(existing);
        foreach(var go in original)go.SetActive(true);
        Capture(camera,wallName+"-before.png");
        var importer=(ModelImporter)AssetImporter.GetAtPath(modelPath);
        importer.globalScale=1;importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;importer.importAnimation=false;importer.isReadable=true;importer.SaveAndReimport();
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var wall=(GameObject)PrefabUtility.InstantiatePrefab(model);wall.name=wallName;
        PrefabUtility.UnpackPrefabInstance(wall,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        var report=new Report{replacedRoots=Roots,scene=Scene,prefab=PrefabPath};
        var renderers=wall.GetComponentsInChildren<MeshRenderer>();var bounds=renderers[0].bounds;
        foreach(var r in renderers)
        {
            r.sharedMaterials=r.sharedMaterials.Select(m=>MaterialFor(m.name.Replace(" (Instance)",""))).ToArray();bounds.Encapsulate(r.bounds);
            if(r.name=="Wall_Plaster" || r.name.StartsWith("Wall_Termination")){var collider=r.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;collider.convex=false;}
            r.gameObject.isStatic=true;
        }
        report.center=bounds.center;report.size=bounds.size;
        report.boundsMatch = route.All(p => bounds.SqrDistance(p) < .15f) &&
            bounds.min.y > -3.6f && bounds.min.y < -3.4f && bounds.max.y > 3.8f && bounds.max.y < 4.2f;
        if(!report.boundsMatch){UnityEngine.Object.DestroyImmediate(wall);throw new Exception("FBX coordinate conversion failed: "+bounds);}
        foreach(var go in original)go.SetActive(false);
        Physics.SyncTransforms();
        var body=wall.GetComponentsInChildren<MeshCollider>().Single(c=>c.name=="Wall_Plaster");
        report.solidAtJoints = true;
        for (int i = 1; i < route.Length; i++)
        {
            var side = Vector3.Cross(Vector3.up,(route[i]-route[i-1]).normalized);
            foreach (float t in new[] { .05f, .5f, .95f })
            {
                var p = Vector3.Lerp(route[i-1], route[i], t);
                report.solidAtJoints &= body.Raycast(new Ray(p + side * 2, -side), out _, 4)
                    && body.Raycast(new Ray(p - side * 2, side), out _, 4);
            }
        }
        report.interactionsPreserved=interactions==Interactions();report.renderers=renderers.Length;
        report.triangles=wall.GetComponentsInChildren<MeshFilter>().Sum(m=>m.sharedMesh.triangles.Length/3);
        if(!report.solidAtJoints || !report.interactionsPreserved)throw new Exception(wallName + " failed collision or interaction check");
        PrefabUtility.SaveAsPrefabAssetAndConnect(wall,PrefabPath,InteractionMode.AutomatedAction);
        Capture(camera,wallName+"-after.png");
        UnityEngine.Object.DestroyImmediate(camera.gameObject);
        File.WriteAllText(GardenRepairTools.Evidence("wall-pcg/"+wallName+"-applied.json"), JsonUtility.ToJson(report,true));
        Debug.Log("WALL_SECTION_OK " + wallName);
    }
    private static void Capture(Camera camera,string file)
    {
        var target=new RenderTexture(1600,1000,24,RenderTextureFormat.ARGB32);target.Create();camera.aspect=1.6f;
        // A warm-up render completes resource uploads before capturing the frame.
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
        var previous=RenderTexture.active;RenderTexture.active=target;var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();
        string path=GardenRepairTools.Evidence("wall-pcg/"+file);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllBytes(path,texture.EncodeToPNG());
        RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(texture);target.Release();UnityEngine.Object.DestroyImmediate(target);
    }
}
