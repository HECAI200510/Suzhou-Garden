using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RecoveredGardenAudit
{
    [Serializable] public class Count { public string name; public int count; }
    [Serializable] public class Candidate { public string path; public long bytes; }
    [Serializable] public class SceneReport
    {
        public string path;
        public string[] rootObjects;
        public int gameObjects, activeGameObjects, missingScripts, missingMeshes;
        public int renderers, colliders, cameras, lights;
        public long instantiatedMeshTriangles;
        public long uniqueMeshTriangles;
        public Count[] scripts, shaders;
        public string[] missingScriptObjects;
        public string[] emptyMeshComponents;
    }
    [Serializable] public class Report
    {
        public string unityVersion, generatedUtc, renderPipeline;
        public SceneReport[] scenes;
        public int assetCount;
        public Count[] restoredDynamicAtlases;
        public string[] buildScenes;
        public string limitation = "Editor load and reference audit only; not a gameplay playthrough. Triangle count includes repeated mesh instances and inactive objects, not actual frame rendering cost.";
    }

    public static void Run()
    {
        var reports = new List<SceneReport>();
        foreach (var path in AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath).Where(p => p.StartsWith("Assets/")).OrderBy(p => p))
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var objects = roots.SelectMany(o => o.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
            var components = objects.SelectMany(o => o.GetComponents<Component>()).Where(c => c != null).ToArray();
            var renderers = components.OfType<Renderer>().ToArray();
            var meshes = components.OfType<MeshFilter>().Select(c => c.sharedMesh).Concat(components.OfType<SkinnedMeshRenderer>().Select(c => c.sharedMesh)).ToArray();
            var bad = objects.Where(o => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(o) > 0).ToArray();
            long triangles = 0;
            foreach (var mesh in meshes.Where(m => m != null))
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    if (mesh.GetTopology(sub) == MeshTopology.Triangles) triangles += (long)mesh.GetIndexCount(sub) / 3;
            long uniqueTriangles = 0;
            foreach (var mesh in meshes.Where(m => m != null).Distinct())
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    if (mesh.GetTopology(sub) == MeshTopology.Triangles) uniqueTriangles += (long)mesh.GetIndexCount(sub) / 3;
            reports.Add(new SceneReport {
                path = path, rootObjects = roots.Select(o => o.name).ToArray(),
                gameObjects = objects.Length, activeGameObjects = objects.Count(o => o.activeInHierarchy),
                missingScripts = bad.Sum(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount),
                missingScriptObjects = bad.Select(o => o.name).ToArray(), missingMeshes = meshes.Count(m => m == null),
                renderers = renderers.Length, colliders = components.OfType<Collider>().Count(),
                cameras = components.OfType<Camera>().Count(), lights = components.OfType<Light>().Count(),
                instantiatedMeshTriangles = triangles,
                uniqueMeshTriangles = uniqueTriangles,
                emptyMeshComponents = components.Where(c => (c is MeshFilter && !((MeshFilter)c).sharedMesh) || (c is SkinnedMeshRenderer && !((SkinnedMeshRenderer)c).sharedMesh)).Select(c => HierarchyPath(c.transform)).ToArray(),
                scripts = components.OfType<MonoBehaviour>().GroupBy(c => c.GetType().FullName).Select(g => new Count { name = g.Key, count = g.Count() }).OrderByDescending(c => c.count).ToArray(),
                shaders = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).GroupBy(m => m.shader ? m.shader.name : "MISSING").Select(g => new Count { name = g.Key, count = g.Count() }).OrderByDescending(c => c.count).ToArray()
            });
        }
        if (reports.Count == 0) throw new InvalidOperationException("No recovered scenes found.");
        var report = new Report {
            unityVersion = Application.unityVersion, generatedUtc = DateTime.UtcNow.ToString("o"),
            renderPipeline = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline ? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.name : "Built-in",
            scenes = reports.ToArray(), assetCount = AssetDatabase.GetAllAssetPaths().Count(p => p.StartsWith("Assets/") && File.Exists(p)),
            restoredDynamicAtlases = AssetDatabase.FindAssets("t:Texture2D", new[] {"Assets/Texture2D"}).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith("Atlas.asset")).Select(p => new Count { name = p, count = AssetDatabase.LoadAssetAtPath<Texture2D>(p) ? 1 : 0 }).ToArray(),
            buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray()
        };
        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Review2026/evidence/recovered-unity-audit.json"));
        File.WriteAllText(output, JsonUtility.ToJson(report, true));
        Debug.Log("RECOVERY_AUDIT_OK " + output);
    }

    private static string HierarchyPath(Transform transform)
    {
        return transform.parent ? HierarchyPath(transform.parent) + "/" + transform.name : transform.name;
    }
}
