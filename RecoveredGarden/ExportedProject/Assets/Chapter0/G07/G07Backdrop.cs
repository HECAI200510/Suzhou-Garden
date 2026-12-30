using UnityEngine;
using UnityEngine.SceneManagement;

// The recovered rocks share static batches with interactive garden objects.
// Clip only the ten outer renderers, never the shared meshes or their parents.
[DisallowMultipleComponent]
public sealed class G07Backdrop : MonoBehaviour
{
    [HideInInspector] public MeshRenderer[] outer;
    [HideInInspector] public MeshRenderer ranges;
    [HideInInspector] public MeshRenderer cliff, stairs, footing;
    [HideInInspector] public Material limestone;
    Material oldCliff, oldStairs, oldFooting;
    bool[] changed;

    void OnEnable() { if (Application.isPlaying) Replace(true); }
    void OnDisable() { Replace(false); }

    void Replace(bool show)
    {
        if (!show)
        {
            if (changed == null) return;
            for (int i=0; i<changed.Length; ++i)
                if (changed[i] && outer[i]) outer[i].forceRenderingOff = false;
            if (cliff && oldCliff && cliff.sharedMaterial==limestone) cliff.sharedMaterial=oldCliff;
            if (stairs && oldStairs && stairs.sharedMaterial==limestone) stairs.sharedMaterial=oldStairs;
            if (footing && oldFooting && footing.sharedMaterial==limestone) footing.sharedMaterial=oldFooting;
            changed = null;
            return;
        }
        if (changed != null || gameObject.scene.path != "Assets/Scenes/level0.unity" ||
            !ranges || !ranges.enabled || !ranges.sharedMaterial || !ranges.sharedMaterial.shader ||
            !ranges.sharedMaterial.shader.isSupported || outer == null) return;

        changed = new bool[outer.Length];
        if(limestone && limestone.shader && limestone.shader.isSupported)
        {
            if(cliff){oldCliff=cliff.sharedMaterial;cliff.sharedMaterial=limestone;}
            if(footing){oldFooting=footing.sharedMaterial;footing.sharedMaterial=limestone;}
            if(stairs){oldStairs=stairs.sharedMaterial;stairs.sharedMaterial=limestone;}
        }
        for (int i=0; i<outer.Length; ++i)
        {
            MeshRenderer r = outer[i];
            if (!r || r.gameObject.scene != gameObject.scene || r.forceRenderingOff) continue;
            r.forceRenderingOff = true;
            changed[i] = true;
        }
    }
#if UNITY_EDITOR
    public static void Preview(bool show)
    {
        if (Application.isPlaying) return;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name=="C0_G07" && root.TryGetComponent<G07Backdrop>(out var layer))
                layer.Replace(show);
    }
#endif
}
