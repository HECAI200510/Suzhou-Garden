using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

// Both eras are baked from their actual enabled physics colliders in the editor.
[DefaultExecutionOrder(-100)]
public sealed class GardenNavigationState : MonoBehaviour
{
    public NavMeshSurface surface;
    public NavMeshData decay;
    public NavMeshData prosperity;
    private TimeManager clock;
    private void Start()
    {
        clock = TimeManager.Instance;
        if (!clock) return;
        clock.OnTimeChanged += Apply;
        Apply(clock.CurrentState);
    }

    private void OnDestroy()
    {
        if (clock) clock.OnTimeChanged -= Apply;
    }

    public void Apply(TimeManager.TimeState state)
    {
        var data = state == TimeManager.TimeState.Decay ? decay : prosperity;
        if (!surface || !surface.isActiveAndEnabled || !data) return;
        if (surface.navMeshData != data)
        {
            surface.RemoveData();
            surface.navMeshData = data;
            surface.AddData();
        }
        foreach (var agent in FindObjectsOfType<NavMeshAgent>())
        {
            if (!agent.isActiveAndEnabled || agent.isOnNavMesh) continue;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (NavMesh.SamplePosition(agent.transform.position,out var hit,2f,filter)) agent.Warp(hit.position);
        }
    }
}
