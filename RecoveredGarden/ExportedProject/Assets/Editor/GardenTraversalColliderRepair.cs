using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class GardenTraversalColliderRepair
{
    [Serializable] public sealed class SurfaceRow
    {
        public string path, mesh;
        [NonSerialized] public MeshRenderer renderer;
        public bool active, hasWalkCollider, hasOwnCollider;
        public int layer;
        public Vector3 center, size;
    }
    [Serializable] private sealed class AuditReport { public SurfaceRow[] surfaces; }

    private static readonly string[] WalkWords = {
        "地面", "台阶", "阶梯", "平台", "园路", "道路", "路面", "码头", "岸坡",
        "石桥", "桥面", "栈道", "石板", "踏步", "船坞", "廊道", "廊桥",
        "ground", "platform", "walkway", "stair", "step", "dock", "bridge", "floor"
    };
    private static readonly string[] FoliageWords = { "树冠", "枝叶", "叶片", "树叶", "foliage", "leaves", "crown" };

    [MenuItem("Tools/Garden/Audit walkable terrain collisions")]
    public static void AuditActiveScene()
    {
        var rows = FindWalkableSurfaces().ToArray();
        var path = GardenRepairTools.Evidence("terrain-nav/walkable-collider-audit.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, JsonUtility.ToJson(new AuditReport { surfaces = rows }, true));
        int missing = rows.Count(r => !r.hasWalkCollider);
        Debug.Log("WALKABLE_COLLIDER_AUDIT surfaces=" + rows.Length + " missing=" + missing + " report=" + path);
    }

    [MenuItem("Tools/Garden/Repair walkable colliders and rebake")]
    public static void ApplyRepair()
    {
        if (!Application.isPlaying && UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            GardenTerrainRepair.Apply();
    }

    internal static string[] AddMissing()
    {
        var added = new List<string>();
        foreach (var row in FindWalkableSurfaces().Where(r => !r.hasWalkCollider))
        {
            var renderer = row.renderer;
            if (!renderer) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh || renderer.GetComponentInParent<Rigidbody>(true)) continue;
            var collider = renderer.GetComponents<MeshCollider>().FirstOrDefault(c => !c.isTrigger);
            if (!collider) collider = renderer.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = GardenCollisionMesh.For(renderer);
            collider.convex = false;
            collider.isTrigger = false;
            collider.enabled = true;
            added.Add(row.path);
        }
        Physics.SyncTransforms();
        return added.ToArray();
    }

    private static IEnumerable<SurfaceRow> FindWalkableSurfaces()
    {
        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
        {
            var filter = renderer.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) continue;
            var path = GardenWallSurvey.PathOf(renderer.transform);
            // A generic ancestor named 地形 often contains walls, rocks and decorative mesh
            // fragments. Match only actual named walking surfaces, not broad folder names.
            var segments = path.Split('/');
            if (!segments.Any(segment => WalkWords.Any(word => segment.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0))) continue;
            if (segments.Any(segment => FoliageWords.Any(word => segment.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0))) continue;

            var bounds = renderer.bounds;
            float horizontal = Mathf.Max(bounds.size.x, bounds.size.z);
            if (horizontal < .55f || bounds.size.y > 3.2f) continue;
            bool walkCollider = renderer.GetComponentsInParent<Collider>(true)
                .Any(c => c && c.enabled && !c.isTrigger);
            yield return new SurfaceRow {
                path = path,
                renderer = renderer,
                mesh = AssetDatabase.GetAssetPath(filter.sharedMesh),
                active = renderer.gameObject.activeInHierarchy,
                hasWalkCollider = walkCollider,
                hasOwnCollider = renderer.GetComponent<Collider>() != null,
                layer = renderer.gameObject.layer,
                center = bounds.center,
                size = bounds.size
            };
        }
    }
}
