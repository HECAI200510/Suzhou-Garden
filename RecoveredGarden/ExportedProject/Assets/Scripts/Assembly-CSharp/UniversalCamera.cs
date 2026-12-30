// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System.Collections;
using UnityEngine;

public class UniversalCamera : MonoBehaviour
{
	public enum CameraMode
	{
		ThirdPerson = 0,
		Photo = 1,
		Transition = 2
	}

	[Header("核心设置")]
	public Transform target;

	public Transform cameraObj;

	public Move3D playerScript;

	[Header("第三人称模式参数")]
	public float orbitSpeed = 3f;

	public float followSpeed = 10f;

	public float defaultDistance = 5f;

	public float minDistance = 1.5f;

	public float maxDistance = 10f;

	public LayerMask wallLayer;

	[Header("拍照模式参数")]
	public float flySpeed = 5f;

	public float flyRotateSpeed = 2f;

	public float maxFlyRadius = 15f;

	[Header("过渡设置")]
	public float transitionTime = 0.8f;

	public AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

	public CameraMode currentMode;

	public float currentX;

	public float currentY = 20f;

	public float currentDistance;

	public bool isInputLocked;

    public static UniversalCamera Instance { get; private set; }
    private RaycastHit[] hits = new RaycastHit[16];
    private const float Clearance = .105f;
    private Vector3 photoOrigin;
    private float photoPitch, photoYaw;
    private Renderer[] subjects;
    private bool[] wasHidden;
    private bool inViewfinder;

    // Hide the visitor and the small guide during close-ups. Do not change
    // GameObject state, animation, navigation or the colliders an interaction uses.
    internal void ShowViewfinder(bool active)
    {
        if (inViewfinder == active) return;
        if (active)
        {
            var list = new System.Collections.Generic.List<Renderer>();
            if (playerScript) list.AddRange(playerScript.GetComponentsInChildren<Renderer>(true));
            foreach (var guide in FindObjectsOfType<Agent>())
                list.AddRange(guide.GetComponentsInChildren<Renderer>(true));
            subjects = list.ToArray();
            wasHidden = new bool[subjects.Length];
        }
        for (int i = 0; i < subjects.Length; i++)
        {
            var r = subjects[i];
            if (!r) continue;
            if (active) wasHidden[i] = r.forceRenderingOff;
            r.forceRenderingOff = active || wasHidden[i];
        }
        inViewfinder = active;
        if (!active) { subjects = null; wasHidden = null; }
    }

    private void Awake() => Instance = this;

    private void Start()
    {
        currentDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
        if (!cameraObj && Camera.main) cameraObj = Camera.main.transform;
        if (!cameraObj) return;
        currentX = cameraObj.eulerAngles.y;
        currentY = Mathf.Clamp(Mathf.DeltaAngle(0, cameraObj.eulerAngles.x), -30, 80);
        if (!playerScript || !playerScript.gameObject.activeInHierarchy) playerScript = Move3D.Active;
    }

    private void LateUpdate()
    {
        if (!target || !cameraObj || isInputLocked || GardenUiInput.BlockWorldInput) return;
        if ((Input.GetKeyDown(KeyCode.R) ||
             (currentMode == CameraMode.Photo && Input.GetKeyDown(KeyCode.Escape))) &&
             (currentMode == CameraMode.Photo || GardenUiInput.CanExplore))
        {
            SwitchMode();
            return;
        }
        if (currentMode == CameraMode.ThirdPerson) HandleThirdPerson();
        else if (currentMode == CameraMode.Photo) HandlePhotoMode();
    }

    public void EnterGarden()
    {
        if (!cameraObj || !target) return;
        cameraObj.SetPositionAndRotation(CalculateThirdPersonPos(), Quaternion.Euler(currentY, currentX, 0));
    }

    private void HandleThirdPerson()
    {
        if(!GardenTutorialHud.LookingAtHelp){
            currentX += Input.GetAxis("Mouse X") * orbitSpeed;
            currentY = Mathf.Clamp(currentY - Input.GetAxis("Mouse Y") * orbitSpeed, -30f, 80f);
        }
        currentDistance = Mathf.Clamp(currentDistance - Input.GetAxis("Mouse ScrollWheel") * 2,
            minDistance, maxDistance);
        float blend = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        var rotation = Quaternion.Slerp(cameraObj.rotation, Quaternion.Euler(currentY, currentX, 0), blend);
        var desired = target.position - rotation * Vector3.forward * currentDistance;
        UpdateFollowMotion(rotation);
        var anchor = (lastEye - cameraObj.position).sqrMagnitude < .000001f ? lastArm : cameraObj.position;
        Vector3 proposed = Vector3.Lerp(anchor, desired, blend);
        cameraObj.SetPositionAndRotation(ClearHead(FollowClearance(proposed)), rotation);
    }

    // The follow pivot is just behind the visitor's head. Raise only the
    // third-person eye near this pivot, keeping the player's aim unchanged.
    // Lerp continues to follow the unraised arm, avoiding feedback on turns.
    private Vector3 lastEye, lastArm;
    private Vector3 ClearHead(Vector3 arm)
    {
        lastArm = arm;
        float distance = Vector3.Distance(target.position,arm);
        if (distance >= .48f) return lastEye = arm;
        float blend = Mathf.SmoothStep(1f,0f,Mathf.InverseLerp(.11f,.48f,distance));
        float lift = blend * Mathf.Clamp(target.position.y + .14f - arm.y,0f,.14f);
        if (lift <= .0001f) return lastEye = arm;
        var raised = Sweep(arm,arm + Vector3.up * lift,out _);
        var safe = ResolveObstruction(raised);
        return lastEye = (safe-raised).sqrMagnitude < .000001f ? raised : arm;
    }


    // A wider probe starts retracting the third-person arm before the
    // real camera sphere grazes a corner. Its result can only shorten the
    // original, collision-tested segment. The viewfinder never uses this.
    // Only anticipate a corner while the player approaches or turns.
    // The hard sweep stays active even with a completely stationary target.
    private Vector3 lastPivot;
    private Quaternion lastRotation;
    private float movingClearance;
    private void UpdateFollowMotion(Quaternion rotation)
    {
        var position = target.position;
        float dt = Mathf.Max(Time.deltaTime, .0001f);
        float delta = Vector3.Distance(position, lastPivot);
        bool moving = delta > Mathf.Max(.0008f, dt*.15f) ||
                      Quaternion.Angle(lastRotation, rotation) > Mathf.Max(.08f,dt*6f);
        if (delta > 1.5f || lastRotation.Equals(default(Quaternion))) movingClearance = 0f;
        else movingClearance = Mathf.MoveTowards(movingClearance, moving ? 1f : 0f, dt * (moving ? 9f : 3f));
        lastPivot = position;
        lastRotation = rotation;
    }

    private Vector3 FollowClearance(Vector3 proposed)
    {
        var pivot = target.position;
        var arm = proposed - pivot;
        float extent = arm.magnitude;
        if (extent < .04f) return ResolveObstruction(proposed);
        Vector3 axis = arm / extent;
        float full = Mathf.Max(currentDistance, extent);
        var end = pivot + axis * full;
        var hard = ResolveObstruction(proposed);
        float length = Vector3.Distance(pivot, hard);
        const float shoulder = .28f;
        if (length <= shoulder) return hard;
        if (movingClearance <= .001f) return hard;
        float buffer = .31f * movingClearance;
        var wide = Sweep(pivot, end, out _, Clearance + buffer);
        if ((wide-end).sqrMagnitude < .000001f) return hard;

        // As clearance increases, the permitted length decreases. Find the
        // longest arm that fits, without using camera rotation or moving
        // either endpoint through the obstacle.
        float lo = 0f, hi = 1f;
        for (int sample=0;sample<5;sample++)
        {
            float fraction = (lo+hi)*.5f;
            var free = Sweep(pivot, end, out _, Clearance + buffer * fraction);
            float need = Mathf.Lerp(shoulder, full, fraction);
            if ((free-pivot).sqrMagnitude < need * need) hi = fraction;
            else lo = fraction;
        }
        float soft = Mathf.Lerp(shoulder, full, (lo+hi)*.5f);
        if (movingClearance < 1f)
          {
              // A turn from rest can bring the larger sweep into contact
              // immediately. Rate-limit only the extra shoulder margin, never
              // the collision-safe endpoint computed by the normal sweep.
              float previous = Vector3.Distance(cameraObj.position, pivot);
              soft = Mathf.Max(soft, previous - 6.5f * Time.deltaTime);
          }
          return soft >= length ? hard : pivot + axis * soft;
    }


    public void SnapToPlayer()
    {
        if (!target || !cameraObj || currentMode != CameraMode.ThirdPerson) return;
        movingClearance = 0f;
        lastRotation = default;
        if (playerScript) currentX = playerScript.transform.eulerAngles.y;
        cameraObj.SetPositionAndRotation(CalculateThirdPersonPos(), Quaternion.Euler(currentY, currentX, 0));
    }

    private Vector3 CalculateThirdPersonPos()
    {
        return ResolveObstruction(target.position - Quaternion.Euler(currentY, currentX, 0) * Vector3.forward * currentDistance);
    }

    public Vector3 ResolveObstruction(Vector3 desired)
    {
        return !target ? desired : Sweep(target.position, desired, out _);
    }

    private Vector3 Sweep(Vector3 from, Vector3 to, out Vector3 normal, float radius = Clearance)
    {
        normal = Vector3.zero;
        Vector3 offset = to - from;
        float distance = offset.magnitude;
        if (distance < .0001f) return to;
        Vector3 direction = offset / distance;
        int count;
        while (true)
        {
            count = Physics.SphereCastNonAlloc(from, radius, direction, hits, distance,
                wallLayer, QueryTriggerInteraction.Ignore);
            if (count < hits.Length) break;
            System.Array.Resize(ref hits, hits.Length * 2);
        }
        float allowed = distance;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.distance >= allowed || hit.collider is CharacterController ||
                hit.collider.GetComponentInParent<Move3D>() ||
                hit.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>()) continue;
            // Initial contacts must allow the camera to back out.
            if (radius <= Clearance && hit.distance < .0001f && Vector3.Dot(to - hit.collider.bounds.center, direction) > 0) continue;
            normal = hit.normal;
            allowed = Mathf.Max(0f, hit.distance - .025f);
        }
        return from + direction * allowed;
    }

    private void HandlePhotoMode()
    {
        photoYaw += Input.GetAxis("Mouse X") * flyRotateSpeed;
        photoPitch = Mathf.Clamp(photoPitch - Input.GetAxis("Mouse Y") * flyRotateSpeed, -86, 86);
        cameraObj.rotation = Quaternion.Euler(photoPitch, photoYaw, 0);
        float lift = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0);
        Vector3 movement = cameraObj.forward * Input.GetAxisRaw("Vertical") +
            cameraObj.right * Input.GetAxisRaw("Horizontal") + Vector3.up * lift;
        if (movement.sqrMagnitude < .0001f) return;
        Vector3 start = cameraObj.position;
        Vector3 goal = start + Vector3.ClampMagnitude(movement, 1) * (flySpeed * Time.deltaTime);
        goal = photoOrigin + Vector3.ClampMagnitude(goal - photoOrigin, maxFlyRadius);
        var end = Sweep(start, goal, out var normal);
        if (normal.sqrMagnitude > .01f)
        {
            var slide = end + Vector3.ProjectOnPlane(goal - end, normal);
            slide = photoOrigin + Vector3.ClampMagnitude(slide - photoOrigin, maxFlyRadius);
            end = Sweep(end, slide, out _);
        }
        cameraObj.position = end;
    }

    private void SwitchMode()
    {
        if (currentMode == CameraMode.Transition) return;
        StartCoroutine(TransitionRoutine(currentMode == CameraMode.ThirdPerson ? CameraMode.Photo : CameraMode.ThirdPerson));
    }

    private IEnumerator TransitionRoutine(CameraMode nextMode)
    {
        currentMode = CameraMode.Transition;
        if (playerScript) playerScript.StopMovement();
        if (UIManager.Instance) UIManager.Instance.HideInteractPrompt();
        var startPos = cameraObj.position;
        var startRot = cameraObj.rotation;
        bool returning = nextMode == CameraMode.ThirdPerson;
        if (!returning) ShowViewfinder(true);
        photoOrigin = target.position;
        // Preserve the view the player aimed before pressing R.
        Vector3 endPos = returning ? CalculateThirdPersonPos() : Sweep(photoOrigin,
            photoOrigin + startRot * Vector3.forward * .24f, out _);
        Quaternion endRot = returning ? Quaternion.Euler(currentY, currentX, 0) : startRot;
        float t = 0;
        while (t < 1f)
        {
            t = Mathf.Clamp01(t + Time.unscaledDeltaTime / Mathf.Max(.05f, transitionTime));
            float f = transitionCurve != null ? transitionCurve.Evaluate(t) : Mathf.SmoothStep(0, 1, t);
            if (returning && (startPos - endPos).sqrMagnitude > 9f)
            {
                // Don't sweep a distant roaming lens through a building on the way back.
                cameraObj.SetPositionAndRotation(endPos, endRot);
                break;
            }
            var next = Vector3.Lerp(startPos, endPos, f);
            cameraObj.SetPositionAndRotation(ResolveObstruction(next), Quaternion.Slerp(startRot, endRot, f));
            yield return null;
        }
        cameraObj.SetPositionAndRotation(endPos, endRot);
        photoPitch = Mathf.DeltaAngle(0, endRot.eulerAngles.x);
        photoYaw = endRot.eulerAngles.y;
        if (returning) ShowViewfinder(false);
        currentMode = nextMode;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ShowViewfinder(false);
        currentMode = CameraMode.ThirdPerson;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
