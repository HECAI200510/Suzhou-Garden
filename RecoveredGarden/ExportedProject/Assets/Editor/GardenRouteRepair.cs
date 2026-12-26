using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class GardenRouteRepair
{
    [Serializable]
    private sealed class Report
    {
        public int foliageRemoved, duplicateTreesHidden, gatePieces, summitPieces;
        public Vector3 summit, book, boatExit, surveyLens;
        public string[] photoSpots;
        public string[] interactions;
    }

    public static void Rebuild()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run the recovery step in batch mode");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var report = new Report();
        RefineTrees(report);
        AddMasonry(report);
        LinkSummit(report);
        var camera = Camera.main;
        if (camera)
        {
            camera.nearClipPlane = .05f;
            report.surveyLens = camera.transform.position;
        }
        // Two image slots used to start visible before AlbumManager.Start.
        var album = Object.FindObjectOfType<AlbumManager>(true);
        if (album && album.fullScreenPanel) album.fullScreenPanel.SetActive(false);
        var wipe = Object.FindObjectOfType<WipeMiniGameUI>(true);
        if (wipe && wipe.wipePanel) wipe.wipePanel.SetActive(false);
        var video = Object.FindObjectOfType<VideoReadInteract>(true);
        if (video)
        {
            report.book = video.transform.position;
            if (video.nextUIPanel) video.nextUIPanel.SetActive(false);
        }
        var boat = Object.FindObjectOfType<BoatTimelineInteract>(true);
        if (boat && boat.disembarkPoint) report.boatExit = boat.disembarkPoint.position;

        Physics.SyncTransforms();
        report.photoSpots = Object.FindObjectsOfType<PhotoTarget>(true).Select(p =>
            p.displayName + " | " + p.transform.position + " | " + p.GetComponent<Collider>().bounds).ToArray();
        report.interactions = Object.FindObjectsOfType<MonoBehaviour>(true).Where(c => c is IInteractable).Select(c =>
            c.GetType().Name + " | " + GardenWallSurvey.PathOf(c.transform) + " | " + c.transform.position +
            " | " + (c.GetComponent<Collider>() ? c.GetComponent<Collider>().bounds.ToString() : "-")).ToArray();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        File.WriteAllText(GardenTerrainSurvey.Output("route-repairs.json"),JsonUtility.ToJson(report,true));
        Debug.Log("ROUTE_REPAIRS_OK trees=" + report.foliageRemoved + " duplicates=" + report.duplicateTreesHidden +
            " gate=" + report.gatePieces + " top=" + report.summitPieces);
        GardenTerrainRepair.Apply();
        GardenTraversalColliderRepair.AuditActiveScene();
        RecoveredGardenAudit.Run();
    }

    public static void RebuildAndPreview()
    {
        Rebuild();
        GardenTerrainPreview.Begin();
    }

    private static void LinkSummit(Report report)
    {
        var puzzle = Object.FindObjectsOfType<RotatePuzzleInteraction>(true)
            .Single(p => p.isSequential && p.GetComponent<PhotoTarget>() && p.GetComponent<PhotoTarget>().id == "loujing");
        var exit = Object.FindObjectsOfType<TeleportInteract>(true).Single(p => p.destinationPoint && p.destinationPoint.name == "w");
        var marker = GameObject.Find("Garden_SummitArrival");
        if (!marker) marker = new GameObject("Garden_SummitArrival");
        marker.transform.SetPositionAndRotation(new Vector3(3.48f,16.30f,-122.1f),Quaternion.Euler(0,-162f,0));
        puzzle.summit = marker.transform;
        puzzle.fade = exit.fadeImage;
        exit.destinationName = "前往书斋";
        EditorUtility.SetDirty(exit);
        EditorUtility.SetDirty(puzzle);
        report.summit = marker.transform.position;
    }

    private static void AddMasonry(Report report)
    {
        foreach (var renderer in Object.FindObjectsOfType<MeshRenderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            var path = GardenWallSurvey.PathOf(renderer.transform);
            bool gate = path.StartsWith("大门/", StringComparison.Ordinal) && renderer.bounds.min.y < 1.85f &&
                renderer.bounds.size.y > .3f;
            bool platform = path.Contains("自动爬山CG/mountain/") && path.EndsWith("Group452/Mesh960",StringComparison.Ordinal);
            if (!gate && !platform) continue;
            if (renderer.GetComponentsInParent<Collider>(true).Any(c => c.enabled && !c.isTrigger)) continue;
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
            var c = renderer.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = GardenCollisionMesh.For(renderer);
            c.convex = false;
            if (gate) report.gatePieces++;
            else report.summitPieces++;
        }
    }

    private static void RefineTrees(Report report)
    {
        const string folder = "Assets/ArtPass/Terrain/Collisions";
        var roots = new List<MeshRenderer>();
        var proxies = new Dictionary<Mesh, Mesh>();
        var trees = Object.FindObjectsOfType<MeshRenderer>(true).Where(r =>
            r.name.StartsWith("SM_tree_",StringComparison.Ordinal) && r.transform.parent &&
            (r.transform.parent.name == "tree" || r.transform.parent.name == "tree (1)"))
            .OrderByDescending(r => r.transform.position.y).ToArray();
        foreach (var r in trees)
        {
            if (!r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                r.GetComponentInParent<DualStateObject>(true) || r.GetComponentInParent<Rigidbody>(true) ||
                r.GetComponentsInChildren<MonoBehaviour>(true).Length > 0) continue;
            var mesh = filter.sharedMesh;
            var materials = r.sharedMaterials;
            if (mesh.subMeshCount != 2 || materials.Length != 2 || !materials[0] || !materials[1] ||
                !materials[0].name.StartsWith("M_tree_base") || !materials[1].name.StartsWith("M_leaves")) continue;
            if (roots.Any(other => other.GetComponent<MeshFilter>().sharedMesh == mesh &&
                other.sharedMaterials.SequenceEqual(materials) &&
                Vector2.Distance(new Vector2(r.transform.position.x,r.transform.position.z),
                                 new Vector2(other.transform.position.x,other.transform.position.z)) < .03f &&
                Mathf.Abs(r.transform.position.y-other.transform.position.y) < .4f &&
                Quaternion.Angle(r.transform.rotation, other.transform.rotation) < .1f &&
                (r.transform.lossyScale-other.transform.lossyScale).sqrMagnitude < .0001f))
            {
                r.enabled = false;
                foreach (var c in r.GetComponents<MeshCollider>()) if (!c.isTrigger) c.enabled = false;
                report.duplicateTreesHidden++;
                continue;
            }
            roots.Add(r);
            var body = r.GetComponents<MeshCollider>().FirstOrDefault(c => !c.isTrigger);
            if (!body || !body.enabled) continue;
            if (!proxies.TryGetValue(mesh,out var proxy))
            {
                string path = folder + "/" + Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh)) + "_Trunk.asset";
                proxy = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!proxy)
                {
                    var points = mesh.vertices;
                    var triangles = mesh.GetTriangles(0);
                    var vertices = new List<Vector3>();
                    var indices = new List<int>();
                    var remap = new Dictionary<int,int>();
                    for (int i=0;i<triangles.Length;i+=3)
                    {
                        float bottom = Mathf.Min(points[triangles[i]].y,points[triangles[i+1]].y,points[triangles[i+2]].y);
                        if (bottom > mesh.bounds.min.y + 3.6f) continue;
                        for (int j=0;j<3;j++)
                        {
                            int old = triangles[i+j];
                            if (!remap.TryGetValue(old,out int v))
                            {
                                v = vertices.Count;
                                vertices.Add(points[old]);
                                remap[old] = v;
                            }
                            indices.Add(v);
                        }
                    }
                    if (vertices.Count < 3) throw new InvalidDataException("Missing trunk geometry " + mesh.name);
                    proxy = new Mesh {name = mesh.name + "_Trunk"};
                    proxy.SetVertices(vertices);
                    proxy.SetTriangles(indices,0);
                    proxy.RecalculateBounds();
                    AssetDatabase.CreateAsset(proxy,path);
                }
                proxies[mesh] = proxy;
            }
            body.sharedMesh = proxy;
            body.convex = false;
            report.foliageRemoved++;
        }
    }
}
