using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class GardenEnvironment
{
    [Serializable] private class Detail
    {
        public string path, source;
        public int original, near, far;
    }
    [Serializable] private class Report { public List<Detail> objects = new List<Detail>(); }

    public static void Rebuild()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
        GardenWallPCG.Apply();
        ApplyDetails();
        GardenTerrainRepair.Apply();
        GardenTraversalColliderRepair.AuditActiveScene();
        RecoveredGardenAudit.Run();
        Debug.Log("GARDEN_ENVIRONMENT_OK");
    }

    public static void ApplyDetails()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var report = new Report();
        foreach (var filter in UnityEngine.Object.FindObjectsOfType<MeshFilter>(true))
        {
            var source = filter.sharedMesh;
            if (!source) continue;
            string path = AssetDatabase.GetAssetPath(source);
            if (!path.StartsWith("Assets/Mesh/node_0",StringComparison.Ordinal)) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            string prefix = "Assets/ArtPass/Details/" + name;
            var near = AssetDatabase.LoadAssetAtPath<Mesh>(prefix + "_Near.asset");
            var far = AssetDatabase.LoadAssetAtPath<Mesh>(prefix + "_Far.asset");
            if (!near || !far) continue;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer || renderer.isPartOfStaticBatch || source.subMeshCount != 1) continue;
            if (source.bounds.size != near.bounds.size || source.bounds.size != far.bounds.size ||
                !near.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
                throw new InvalidDataException("Invalid LOD on " + path);
            var lod = filter.GetComponent<GardenPropDetail>();
            if (!lod) lod = filter.gameObject.AddComponent<GardenPropDetail>();
            lod.nearMesh = near;
            lod.farMesh = far;
            filter.sharedMesh = near;
            report.objects.Add(new Detail { path=GardenWallSurvey.PathOf(filter.transform), source=path,
                original=(int)source.GetIndexCount(0)/3, near=(int)near.GetIndexCount(0)/3, far=(int)far.GetIndexCount(0)/3 });
            EditorUtility.SetDirty(lod);
            EditorUtility.SetDirty(filter);
        }
        if (report.objects.Count != 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var catalog = GardenRepairTools.Evidence("prop-detail-applied.json");
            if (File.Exists(catalog))
            {
                var prior = JsonUtility.FromJson<Report>(File.ReadAllText(catalog));
                if (prior != null && prior.objects != null)
                {
                    foreach (var item in prior.objects)
                        if (!report.objects.Any(d=>d.path==item.path && d.source==item.source))
                            report.objects.Add(item);
                }
            }
            File.WriteAllText(catalog,JsonUtility.ToJson(report,true));
        }
        Debug.Log("PROP_DETAIL_OK count=" + report.objects.Count);
    }
}
