using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// A static batch stores all vertices in world (or batch-root) space. Assigning
// its sharedMesh to one step applies the step transform to all neighbouring
// buildings as well. Keep the render batch and extract only this renderer's faces.
internal static class GardenCollisionMesh
{
    internal const string Folder = "Assets/ArtPass/Terrain/Collisions";

    internal static Mesh For(MeshRenderer renderer)
    {
        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        if (!mesh) throw new InvalidOperationException("Missing collision source on " + renderer.name);
        var info = new SerializedObject(renderer).FindProperty("m_StaticBatchInfo");
        int first = renderer.subMeshStartIndex;
        int count = info?.FindPropertyRelative("subMeshCount")?.intValue ?? 0;
        if (!renderer.isPartOfStaticBatch && count < 1 && !mesh.name.StartsWith("Combined Mesh", StringComparison.Ordinal))
            return mesh;
        first = info?.FindPropertyRelative("firstSubMesh")?.intValue ?? first;
        if (count == 0) count = renderer.sharedMaterials.Length;
        if (count < 1 || first < 0 || first + count > mesh.subMeshCount)
            throw new InvalidDataException("Invalid submesh range on " + GardenWallSurvey.PathOf(renderer.transform));

        Transform batchRoot = new SerializedObject(renderer).FindProperty("m_StaticBatchRoot")?.objectReferenceValue as Transform;
        Matrix4x4 local = renderer.transform.worldToLocalMatrix;
        if (batchRoot) local *= batchRoot.localToWorldMatrix;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var remap = new Dictionary<int, int>();
        var positions = mesh.vertices;
        for (int unit = first; unit < first + count; unit++)
        {
            if (mesh.GetTopology(unit) != MeshTopology.Triangles) continue;
            foreach (var vertex in mesh.GetTriangles(unit))
            {
                if (!remap.TryGetValue(vertex, out int next))
                {
                    next = vertices.Count;
                    remap.Add(vertex, next);
                    vertices.Add(local.MultiplyPoint3x4(positions[vertex]));
                }
                triangles.Add(next);
            }
        }
        if (vertices.Count < 3) throw new InvalidDataException("Empty collision mesh " + renderer.name);
        var bounds = new Bounds(renderer.transform.TransformPoint(vertices[0]), Vector3.zero);
        foreach (var v in vertices) bounds.Encapsulate(renderer.transform.TransformPoint(v));
        var visual = renderer.bounds;
        float pad = .2f + visual.extents.magnitude * .04f;
        visual.Expand(pad * 2);
        if (!visual.Contains(bounds.min) || !visual.Contains(bounds.max))
            throw new InvalidDataException($"Collision escaped {GardenWallSurvey.PathOf(renderer.transform)}, calculated {bounds}, expected {renderer.bounds}, parts {first}:{count}");

        string id = GlobalObjectId.GetGlobalObjectIdSlow(renderer).targetObjectId.ToString();
        string path = Folder + "/Surface_" + id + ".asset";
        var result = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = !result;
        if (create) result = new Mesh { name = "Surface_" + id };
        else result.Clear();
        if (vertices.Count > 65535) result.indexFormat = IndexFormat.UInt32;
        result.SetVertices(vertices);
        result.SetTriangles(triangles, 0);
        result.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(result, path);
        else EditorUtility.SetDirty(result);
        return result;
    }
}
