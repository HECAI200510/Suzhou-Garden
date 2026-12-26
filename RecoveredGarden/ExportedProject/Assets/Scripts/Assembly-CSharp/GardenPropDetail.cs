using UnityEngine;

// Both meshes preserve the source UVs, tangent frames and pivot. Switching
// only the MeshFilter leaves interaction references and colliders unchanged.
[DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class GardenPropDetail : MonoBehaviour
{
    public Mesh nearMesh, farMesh;
    private MeshFilter filter;
    private MeshRenderer visual;
    private bool near;
    private int nextFrame;

    private void Awake()
    {
        filter = GetComponent<MeshFilter>();
        visual = GetComponent<MeshRenderer>();
    }

    private void OnEnable() => Refresh(Camera.main);

    private void LateUpdate()
    {
        if (Time.frameCount < nextFrame || !visual.isVisible) return;
        Refresh(Camera.main);
    }

    private void OnBecameVisible() => Refresh(Camera.main);

    private void Refresh(Camera view)
    {
        if (!view || !filter || !visual || !nearMesh || !farMesh) return;
        nextFrame = Time.frameCount + 6;
        var bounds = visual.bounds;
        float scale = bounds.extents.magnitude;
        float threshold = (near ? 12 : 10) * scale;
        near = (bounds.center - view.transform.position).sqrMagnitude < threshold * threshold;
        var requested = near ? nearMesh : farMesh;
        if (filter.sharedMesh != requested) filter.sharedMesh = requested;
    }
}
