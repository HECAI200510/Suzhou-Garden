using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Scripting;

// Added only to the built copy, only if the agent initially ran. The surface
// registers its baked data during OnEnable. Restore this flag in Start before
// GardenNavigationState (-100) and before Agent/Maomao (0), even on reload.
[Preserve, DisallowMultipleComponent, DefaultExecutionOrder(-101)]
public sealed class GardenNavAfterSurface : MonoBehaviour
{
    [Preserve]
    private void Start()
    {
        var agent = GetComponent<NavMeshAgent>();
        if (agent && !agent.enabled) agent.enabled = true;
    }
}