using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GardenRepairTools
{
    [Serializable] public class ScriptEntry { public string path, guid, type, assembly; public long fileID; }
    [Serializable] public class ScriptMap { public ScriptEntry[] scripts; }
    [Serializable] public class ShaderEntry { public string path, guid, name; public long fileID; }
    [Serializable] public class ShaderMap { public ShaderEntry[] shaders; }
    [Serializable] public class RenderReport { public string[] shaderErrors; public string[] badColliders; public string[] missingMaterials; public string mainCamera; }
    public static string Evidence(string name) { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Review2026/evidence/" + name)); }
    public static void DumpScripts()
    {
        var rows = new List<ScriptEntry>();
        foreach (var path in AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".cs") || p.EndsWith(".dll")))
            foreach (var script in AssetDatabase.LoadAllAssetsAtPath(path).OfType<MonoScript>())
            {
                var type = script.GetClass();
                string guid; long fileID;
                if (type != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out guid, out fileID))
                    rows.Add(new ScriptEntry { path = path, guid = guid, fileID = fileID, type = type.FullName, assembly = type.Assembly.GetName().Name });
            }
        var args = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(args, "-repairLabel");
        var label = index >= 0 ? args[index + 1] : "current";
        File.WriteAllText(Evidence("repair-" + label + "-script-map.json"), JsonUtility.ToJson(new ScriptMap { scripts = rows.ToArray() }, true));
        Debug.Log("SCRIPT_MAP_OK " + rows.Count);
    }
    public static void DumpShaders()
    {
        var rows = new List<ShaderEntry>();
        foreach (var path in AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".shader") || p.EndsWith(".shadergraph")))
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            string guid; long fileID;
            if (shader != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shader, out guid, out fileID))
                rows.Add(new ShaderEntry { path = path, guid = guid, fileID = fileID, name = shader.name });
        }
        File.WriteAllText(Evidence("repair-shader-map.json"), JsonUtility.ToJson(new ShaderMap { shaders = rows.ToArray() }, true));
        Debug.Log("SHADER_MAP_OK " + rows.Count);
    }
    private static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
    private static void Capture(Camera camera, string name)
    {
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        target.Create();
        camera.aspect = 1280f / 720;
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        RenderPipeline.SubmitRenderRequest(camera, request);
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        image.Apply();
        File.WriteAllBytes(Evidence(name), image.EncodeToPNG());
        RenderTexture.active = previous;
        UnityEngine.Object.DestroyImmediate(image);
        target.Release(); UnityEngine.Object.DestroyImmediate(target);
    }
    public static void ValidateAndRender()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/AN_Broadleaf_Leaves_2.mat");
        Debug.Log("MATERIAL_DIAGNOSTIC shader="+material.shader.name+" color="+material.GetColor("_Color1")+" texture="+material.GetTexture("_Texture00"));
        var deng = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/MonoBehaviour/DENG SDF.asset");
        Debug.Log("FONT_DIAGNOSTIC name="+deng.name+" material="+deng.material+" atlases="+(deng.atlasTextures==null ? -1 : deng.atlasTextures.Length));
        RecoveredGardenAudit.Run();
        var camera = Camera.main;
        if (!camera) throw new Exception("Main camera missing");
        var extra = camera.GetUniversalAdditionalCameraData();
        var post = extra.renderPostProcessing;
        extra.renderPostProcessing = false;
        Capture(camera, "restored-static-no-post.png");
        extra.renderPostProcessing = post;
        Capture(camera, "restored-static-main.png");
        var overview = new GameObject("Recovery overview camera").AddComponent<Camera>();
        overview.CopyFrom(camera);
        var player = UnityEngine.Object.FindObjectOfType<Move3D>();
        var focus = player ? player.transform.position : camera.transform.position;
        overview.transform.position = focus + new Vector3(0,45,-45);
        overview.transform.LookAt(focus + Vector3.forward * 10);
        overview.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        Capture(overview, "restored-static-overview.png");
        UnityEngine.Object.DestroyImmediate(overview.gameObject);
        var renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        var shaders = renderers.SelectMany(r => r.sharedMaterials).Where(m => m && m.shader).Select(m => m.shader)
            .Concat(AssetDatabase.FindAssets("t:Shader",new[]{"Assets/Shader"}).Select(g=>AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(g)))).Where(s=>s).Distinct();
        var errors = shaders.SelectMany(s => ShaderUtil.GetShaderMessages(s).Where(m => m.severity.ToString() == "Error").Select(m => s.name + ": " + m.message)).ToArray();
        var colliders = UnityEngine.Object.FindObjectsOfType<MeshCollider>(true).Where(c => c.sharedMesh && c.sharedMesh.name == "Mesh6878")
            .Select(c => PathOf(c.transform) + "; convex="+c.convex+"; bounds="+c.sharedMesh.bounds+"; trigger="+c.isTrigger+"; rigidbody="+(c.attachedRigidbody ? c.attachedRigidbody.name : "none")).ToArray();
        var missing = renderers.Where(r => r.sharedMaterials.Any(m=>!m)).Select(r=>PathOf(r.transform)).ToArray();
        File.WriteAllText(Evidence("repair-render-check.json"),JsonUtility.ToJson(new RenderReport {shaderErrors=errors,badColliders=colliders,missingMaterials=missing,mainCamera=PathOf(camera.transform)},true));
        Debug.Log("RENDER_CHECK_OK shaderErrors="+errors.Length);
    }
    public static void RepairStaticCollider()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var targets=UnityEngine.Object.FindObjectsOfType<MeshCollider>(true).Where(c=>c.sharedMesh && c.sharedMesh.name=="Mesh6878").ToArray();
        if(targets.Length!=1 || targets[0].attachedRigidbody || targets[0].isTrigger) throw new Exception("Unexpected collider target");
        var rig = UnityEngine.Object.FindObjectOfType<UniversalCamera>();
        var clock = UnityEngine.Object.FindObjectOfType<TimeManager>();
        if (!rig || !rig.playerScript || !rig.playerScript.isActiveAndEnabled || !clock)
            throw new Exception("Active player/camera not found");
        clock.playerScript = rig.playerScript;
        EditorUtility.SetDirty(clock);
        targets[0].convex=false;
        EditorUtility.SetDirty(targets[0]);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("STATIC_COLLIDER_REPAIRED "+PathOf(targets[0].transform));
        ValidateAndRender();
    }
    public static void RestoreGarden()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use batch mode to restore the garden.");
        GardenArtPass.Apply();
        GardenWallSurvey.Run();
        GardenTerrainSurvey.Run();
        RepairStaticCollider();
    }
}
