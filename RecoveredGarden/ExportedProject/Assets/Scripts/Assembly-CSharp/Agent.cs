using UnityEngine;
using UnityEngine.AI;

public class Agent : MonoBehaviour
{
	public Transform targeter;

	public Animator animator;

	public NavMeshAgent agent;

	public RaycastHit hit;

	public Ray ray;

	public int frist;

	public GameObject but;

    private float nextUpdate;
    private int state = -1;
    private Vector3 goal;
    private bool hasGoal;

    private void Start()
    {
        if (!animator) animator = GetComponent<Animator>();
        if (!agent) agent = GetComponent<NavMeshAgent>();
        // RB5 follows the baked surface using its NavMeshAgent. Its old manual
        // controller is never moved and can push the visitor off a narrow step.
        // Keep its trigger, navigation and proximity conversation active.
        if (agent && agent.isActiveAndEnabled && TryGetComponent<Maomao>(out _) &&
            TryGetComponent<CharacterController>(out var unusedBody)) unusedBody.enabled = false;
        if (TimeManager.Instance) TimeManager.Instance.OnTimeChanged += OnEra;
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance) TimeManager.Instance.OnTimeChanged -= OnEra;
    }

    private void OnEra(TimeManager.TimeState _)
    {
        CancelSideStep();
        hasGoal = false;
        nextUpdate = 0;
    }

    // Boats, the summit and the study span separate navigation islands.
    // Move during the travel transition, not every time the visitor gets ahead.
    public static void Rejoin(Move3D visitor)
    {
        if (!visitor) return;
        foreach (var guide in FindObjectsOfType<Agent>())
            if (guide.targeter == visitor.transform) guide.PlaceBeside(visitor);
    }

    // The summit's seats are decorative, so the baked surface continues
    // underneath them. Keep RB5's landing and sidesteps on the open floor.
    private static bool OnPavilion(Vector3 p)
    {
        return p.y > 15.1f && p.y < 17.5f &&
               Mathf.Abs(p.x-3.55282f) < 2.7f && Mathf.Abs(p.z+121.98902f) < 2.7f;
    }

    private static bool ClearOfSeats(Vector3 p)
    {
        if (!OnPavilion(p)) return true;
        float x = p.x - 3.55282f, z = p.z + 121.98902f;
        float a = .993394f*x - .11475f*z, b = .596073f*x + .80293f*z;
        const float clearance = .39f;
        return Mathf.Max(Mathf.Abs(a),Mathf.Abs(b)) <= 1.49f - clearance &&
               Mathf.Abs(b-a) <= 1.97717f - clearance;
    }

    private void PlaceBeside(Move3D visitor)
    {
        CancelSideStep();
        if (!agent) agent = GetComponent<NavMeshAgent>();
        if (!agent || !agent.isActiveAndEnabled) return;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var root = visitor.transform;
        var body = visitor.controller;
        float offset = body ? (.5f * body.height - body.center.y) * Mathf.Abs(root.lossyScale.y) : .74f;
        var step = root.position - Vector3.up * offset;
        var f = Vector3.ProjectOnPlane(root.forward,Vector3.up).normalized;
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(step,out var ground,1.45f,filter)) return;
        float spacing = OnPavilion(ground.position) ? 1.08f : 1.68f;
        float best = float.PositiveInfinity;
        Vector3 spot = default;
        for (int i=0;i<16;i++)
        {
            var side = Quaternion.Euler(0, 80 + i*22.5f, 0) * f;
            if (!NavMesh.SamplePosition(ground.position + side*spacing,out var pad,1.12f,filter)) continue;
            if (!ClearOfSeats(pad.position)) continue;
            var delta = pad.position-step;
            float horizontal = Vector3.ProjectOnPlane(delta,Vector3.up).magnitude;
            if (horizontal < .91f || horizontal > 2.22f || Mathf.Abs(delta.y)>.84f ||
                GardenLakeSurface.Depth(pad.position) > Move3D.DeepWater) continue;
            if (Physics.Linecast(step+Vector3.up*.93f,pad.position+Vector3.up*.83f,out var hit,
                1<<0,QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(root) &&
                !hit.transform.IsChildOf(transform)) continue;
            if (!NavMesh.CalculatePath(pad.position,ground.position,filter,path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;
            float forward = Vector3.Dot(delta.normalized,f);
            float score = Mathf.Abs(horizontal-1.76f) + Mathf.Abs(delta.y)*2 + Mathf.Abs(forward+.19f);
            if (best<=score) continue;
            best=score;
            spot=pad.position;
        }
        if (float.IsInfinity(best)) return;
        if (agent.isOnNavMesh) agent.ResetPath();
        if (!agent.Warp(spot)) return;
        hasGoal = false;
        agent.velocity = Vector3.zero;
        nextUpdate = Time.time+.4f;
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.position-spot,Vector3.up));
    }

    private Vector3 previousVisitor, sideGoal;
    private float stepAsideUntil;
    private bool tracked;

    private void CancelSideStep()
    {
        tracked = false;
        stepAsideUntil = 0;
    }

    // Only step aside when the visitor is walking towards us. Sample both
    // shoulders on the same walkable surface so a thin bank or wall cannot
    // turn an avoidance manoeuvre into a jump across a gap.
    private bool YieldToVisitor()
    {
        if (!GardenUiInput.CanExplore || !agent.isOnNavMesh || agent.isOnOffMeshLink)
        {
            CancelSideStep();
            return false;
        }
        Vector3 here = transform.position;
        Vector3 visitor = targeter.position;
        Vector3 movement = Vector3.ProjectOnPlane(visitor-previousVisitor,Vector3.up);
        previousVisitor = visitor;
        if (!tracked || movement.sqrMagnitude>1.44f || Mathf.Abs(here.y-visitor.y)>1.45f)
        {
            tracked = true;
            stepAsideUntil = 0;
            return false;
        }
        if (stepAsideUntil<=Time.time)
        {
            Vector3 gap = Vector3.ProjectOnPlane(here-visitor,Vector3.up);
            if (gap.sqrMagnitude>5.76f || movement.sqrMagnitude<.000002f) return false;
            Vector3 direction = movement.normalized;
            float ahead = Vector3.Dot(gap,direction);
            if (ahead<.06f) return false;
            Vector3 right = Vector3.Cross(Vector3.up,direction);
            float current = Vector3.Dot(gap,right);
            if (Mathf.Abs(current)>.63f) return false;
            if (current<0) right=-right;
            var query = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(here,out var floor,.85f,query)) return false;
            float best = Mathf.Max(.44f, Mathf.Abs(current)+.10f);
            for (int sign=1; sign>=-1; sign-=2)
            {
                var wanted = floor.position + right*(sign*.84f-Mathf.Abs(current));
                if (!NavMesh.SamplePosition(wanted,out var pad,.57f,query) || !ClearOfSeats(pad.position) ||
                    Mathf.Abs(pad.position.y-floor.position.y)>.38f ||
                    NavMesh.Raycast(floor.position,pad.position,out _,query) ||
                    GardenLakeSurface.Depth(pad.position)>Move3D.DeepWater) continue;
                float clearance = Vector3.Dot(pad.position-visitor,right)*sign;
                if (clearance<=best) continue;
                best = clearance;
                sideGoal = pad.position;
                stepAsideUntil = Time.time+.72f;
                if (clearance>=.55f) break;
            }
            if (stepAsideUntil<=Time.time) return false;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            hasGoal = false;
        }
        var offset=Vector3.ProjectOnPlane(sideGoal-here,Vector3.up);
        nextUpdate = Time.time+.33f;
        if (offset.sqrMagnitude<.0009f)
        {
            stepAsideUntil = 0;
            return false;
        }
        agent.Move(Vector3.ClampMagnitude(offset,2.35f*Mathf.Min(Time.deltaTime,.09f)));
        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(offset),540f*Time.deltaTime);
        return true;
    }

    private void Update()
    {
        if (!agent || !agent.isActiveAndEnabled || !targeter) return;
        bool yielding = YieldToVisitor();
        if (!yielding && Time.time >= nextUpdate)
        {
            nextUpdate = Time.time + .25f;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!agent.isOnNavMesh)
            {
                if (!NavMesh.SamplePosition(transform.position,out var current,2,filter) || !agent.Warp(current.position)) return;
                hasGoal = false;
            }
            if (GardenUiInput.Playing && !GardenUiInput.HasOwner && !agent.pathPending &&
                NavMesh.SamplePosition(targeter.position,out var destination,1.5f,filter))
            {
                bool moved = !hasGoal || (destination.position-goal).sqrMagnitude > .09f;
                bool stranded = !agent.hasPath && (transform.position-destination.position).sqrMagnitude >
                    (agent.stoppingDistance+.4f)*(agent.stoppingDistance+.4f);
                if ((moved || stranded) && agent.SetDestination(destination.position))
                {
                    hasGoal = true;
                    goal = destination.position;
                }
            }
        }
        if (!agent.isOnNavMesh) return;
        int motion = yielding || agent.velocity.sqrMagnitude > .01f ? 1 : 0;
        if (motion != state && animator) { state = motion; animator.SetInteger("Int",state); }
        if (frist == 0 && !agent.isStopped) frist = 1;
        if (frist == 1 && !agent.pathPending && agent.hasPath && agent.remainingDistance < 11) frist = 2;
    }
}
