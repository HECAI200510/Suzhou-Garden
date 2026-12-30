#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

// Optional, temporary Editor script for the garden player build. Unity supplies
// the in-memory scene copy. No save, prefab apply or asset database writes.
public sealed class GardenNavBuildProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 100;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || !BuildPipeline.isBuildingPlayer ||
            EditorApplication.isPlayingOrWillChangePlaymode ||
            !scene.IsValid() || scene.path != "Assets/Scenes/level0.unity") return;
        BuildTarget target = report.summary.platform;
        if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows &&
            target != BuildTarget.Android) return;
        var roots = scene.GetRootGameObjects();
        var surfaces = roots.SelectMany(r => r.GetComponentsInChildren<NavMeshSurface>(false))
            .Where(s => s && s.enabled && s.gameObject.activeInHierarchy && s.navMeshData).ToArray();
        var active = roots.SelectMany(r => r.GetComponentsInChildren<NavMeshAgent>(false))
            .Where(a => a && a.enabled && a.gameObject.activeInHierarchy).ToArray();

        // Validate the full selection before changing any object. A changed
        // scene requires review, not an inadvertently dormant companion.
        foreach (var agent in active)
        {
            if (agent.gameObject.scene != scene || EditorUtility.IsPersistent(agent) ||
                agent.GetComponent<GardenNavAfterSurface>() ||
                agent.GetComponents<NavMeshAgent>().Length != 1 ||
                !surfaces.Any(s => s.agentTypeID == agent.agentTypeID))
                throw new BuildFailedException("GARDEN_NAV unexpected agent setup or missing baked surface");
        }
        foreach (var agent in active)
        {
            var restore = agent.gameObject.AddComponent<GardenNavAfterSurface>();
            if (!restore || !restore.enabled)
                throw new BuildFailedException("GARDEN_NAV could not schedule agent restoration");
            agent.enabled = false;
        }
        Debug.Log("GARDEN_NAV_STAGED active=" + active.Length + " surfaces=" + surfaces.Length);
    }
}
#endif