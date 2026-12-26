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
        currentX += Input.GetAxis("Mouse X") * orbitSpeed;
        currentY = Mathf.Clamp(currentY - Input.GetAxis("Mouse Y") * orbitSpeed, -30f, 80f);
        currentDistance = Mathf.Clamp(currentDistance - Input.GetAxis("Mouse ScrollWheel") * 2,
            minDistance, maxDistance);
        float blend = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        var rotation = Quaternion.Slerp(cameraObj.rotation, Quaternion.Euler(currentY, currentX, 0), blend);
        var desired = target.position - rotation * Vector3.forward * currentDistance;
        Vector3 proposed = Vector3.Lerp(cameraObj.position, desired, blend);
        cameraObj.SetPositionAndRotation(ResolveObstruction(proposed), rotation);
    }

    public void SnapToPlayer()
    {
        if (!target || !cameraObj || currentMode != CameraMode.ThirdPerson) return;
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

    private Vector3 Sweep(Vector3 from, Vector3 to, out Vector3 normal)
    {
        normal = Vector3.zero;
        Vector3 offset = to - from;
        float distance = offset.magnitude;
        if (distance < .0001f) return to;
        Vector3 direction = offset / distance;
        int count;
        while (true)
        {
            count = Physics.SphereCastNonAlloc(from, Clearance, direction, hits, distance,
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
            if (hit.distance < .0001f && Vector3.Dot(to - hit.collider.bounds.center, direction) > 0) continue;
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
