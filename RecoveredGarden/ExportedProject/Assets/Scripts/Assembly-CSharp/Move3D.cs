// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using UnityEngine;

public class Move3D : MonoBehaviour
{
	[Header("全局控制")]
	public bool isInputLocked;

	[Header("动画过渡设置")]
	public float layerLerpSpeed = 5f;

	[Header("移动设置")]
	public Transform targetPos;

	public float speed = 5f;

	public float rotSpeed = 10f;

	[Header("移动速度设置")]
	public float walkSpeed = 10f;

	public float runSpeed = 18f;

	public float crouchSpeed = 5f;

	public float speedLerpRate = 5f;

	[Header("状态与组件")]
	public Animator animator;

	public CharacterController controller;

	public E_Status nowStatu;

	[Header("IK 设置")]
	public Transform headPos;

	public Transform bodyPos;

	public Transform IkRotate;

	[Header("交互设置")]
	public float interactRadius = 2f;

	public LayerMask interactLayer;

	[Header("跳跃与重力设置")]
	public float jumpHeight = 1.5f;

	public float jumpForwardSpeed = 6f;

	public float gravity = -15f;

    public static Move3D Active { get; private set; }
    // Rising water reaches 0.51 m above the two stone pickups before the player
    // has necessarily found them. Wading stays possible there even at high water.
    public const float DeepWater = .61f;
    public float WaterDepth => GardenLakeSurface.Depth(transform.position - Vector3.up * FootOffset);
    public bool InAir => preparing || jumping || fallTime > .12f;

    private Transform camTransform;
    private Collider[] nearby = new Collider[16];
    private Vector3 jumpMomentum, moveDirection, lastSafe, spawn;
    private float verticalSpeed, preparationTime, fallTime, safeTime;
    private bool preparing, jumping;
    private Vector3 dryRest;
    private bool hasDryRest;
    private Quaternion entryRotation;
    private float shoreTimer;
    private readonly RaycastHit[] footingHits = new RaycastHit[32];
    private int runLayer = -1, lowLayer = -1, lastAnimation = -1;
    private static readonly int StateKey = Animator.StringToHash("Int");

    private void OnEnable() => Active = this;

    private void OnDisable()
    {
        if (Active == this) Active = null;
        if (UIManager.Instance) UIManager.Instance.HideInteractPrompt();
    }

    private void Awake()
    {
        nowStatu = E_Status.idle;
        controller = GetComponent<CharacterController>();
        // At high frame rates a resting gravity step can be shorter than
        // 1 mm. Let the controller resolve those contacts before pausing.
        if (controller) controller.minMoveDistance = 0f;
        animator = GetComponent<Animator>();
        if (animator)
        {
            runLayer = animator.GetLayerIndex("Layer1");
            lowLayer = animator.GetLayerIndex("Layer2");
        }
        lastSafe = dryRest = spawn = transform.position;
        entryRotation = transform.rotation;
        hasDryRest = true;
    }

    private void Update()
    {
        if (!controller || !controller.enabled) return;
        if (!camTransform && Camera.main) camTransform = Camera.main.transform;
        bool control = !isInputLocked && GardenUiInput.Exploring && !GardenUiInput.BlockWorldInput;
        if (control && !InAir)
        {
            if (Input.GetKeyDown(KeyCode.E)) Interact();
            else UpdateFocus();
            control = !isInputLocked && !GardenUiInput.BlockWorldInput;
        }
        else
        {
            CurrentAction = null;
            if (UIManager.Instance) UIManager.Instance.HideInteractPrompt();
        }

        if (!control)
        {
            StopMovement();
            // A modal must not move the controller against a boat seat, a new era or a warp.
            return;
        }

        var input = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"),
            Input.GetAxisRaw("Vertical")), 1f);
        var yaw = Quaternion.Euler(0, camTransform ? camTransform.eulerAngles.y : transform.eulerAngles.y, 0);
        moveDirection = yaw * new Vector3(input.x, 0, input.y);
        bool moving = moveDirection.sqrMagnitude > .01f;
        if (moving && !preparing)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDirection),
                1f - Mathf.Exp(-rotSpeed * Time.deltaTime));

        if (controller.isGrounded && verticalSpeed <= 0f && !preparing)
        {
            jumping = false;
            verticalSpeed = -2f;
            jumpMomentum = Vector3.zero;
            if (Input.GetKeyDown(KeyCode.Space))
            {
                jumping = preparing = true;
                preparationTime = 0f;
                PlayState(4);
            }
        }
        if (preparing)
        {
            preparationTime += Time.deltaTime;
            // The original clip fires at 0.249 s. Do not strand a player if the event is skipped.
            if (preparationTime > .4f) TriggerJumpForce();
        }
        if (!jumping)
        {
            nowStatu = moving ? E_Status.walk : E_Status.idle;
            PlayState(moving ? 1 : 0);
        }

        UpdateGait();
        verticalSpeed = Mathf.Max(-20, verticalSpeed + gravity * Time.deltaTime);
        Vector3 planar = preparing ? Vector3.zero : jumping
            ? jumpMomentum + moveDirection * (speed * .3f)
            : moveDirection * speed;
        // Preserve access to the original sunken stones in the shallows.
        if (!jumping && moving && WaterDepth > .16f) planar *= .66f;
        var flags = controller.Move(GuardSummitStep(controller, (planar + Vector3.up * verticalSpeed) * Time.deltaTime));
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0;
        CheckFooting((flags & CollisionFlags.Below) != 0);
    }

    // Keep the avatar on the Mesh960 platform. The four side seats sit inside the outer rim.
    // 山亭的栏座并不与世界轴平行。这里修正本次移动量，保留沿栏滑动的分量，玩家才有空间走到剪刀旁。
    private static Vector3 GuardSummitStep(CharacterController body, Vector3 step)
    {
        if (step.x == 0f && step.z == 0f) return step;
        Transform actor = body.transform;
        Vector3 p = actor.position;
        if (p.y < 16f || p.y > 18.25f) return step;
        float x = p.x - 3.552820f, z = p.z + 121.989017f;
        if (Mathf.Abs(x) > 2.6f || Mathf.Abs(z) > 2.6f) return step;

        // Local U is normal to the open sides (1/4), T parallel to them.
        const float cx = -.3973166f, sz = -.9176816f, sin60 = .8660254f;
        float u = cx*x - sz*z, t = sz*x + cx*z;
        float a = Mathf.Abs(u), b = .5f*a + sin60*Mathf.Abs(t);
        Vector3 scale = actor.lossyScale;
        float radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        const float rim = 1.97717f;
        if (Mathf.Max(a,b) > rim + radius) return step;
        float side = Mathf.Max(rim - radius, a);
        float slope = Mathf.Max(1.49f - radius, b);

        // Mirror into a single quadrant. The four wooden seats sit inside
        // the stone rim. The current pose is always a legal endpoint.
        u += cx*step.x - sz*step.z;
        t += sz*step.x + cx*step.z;
        a = Mathf.Abs(u);
        float h = Mathf.Abs(t), beyond = .5f*a + sin60*h - slope;
        if (a <= side && beyond <= 0f) return step;
        float to = Mathf.Clamp(a - .5f*Mathf.Max(0f,beyond),0f,side);
        float du = Mathf.Sign(u)*(a-to);
        float dt = Mathf.Sign(t)*Mathf.Max(0f,h-(slope-.5f*to)/sin60);
        step.x -= cx*du + sz*dt;
        step.z -= cx*dt - sz*du;
        return step;
    }

    private void CheckFooting(bool grounded)
    {
        if (WaterDepth > DeepWater)
        {
            shoreTimer += Time.deltaTime;
            if (shoreTimer >= .13f && verticalSpeed <= 0)
            {
                Vector3 safe = hasDryRest ? dryRest : spawn;
                if (GardenLakeSurface.Depth(safe - Vector3.up * FootOffset) > .12f) safe = spawn;
                WarpToSurface(safe, transform.rotation);
                lastSafe = transform.position;
                if (UIManager.Instance) UIManager.Instance.Notify("水太深，已送你回岸边");
            }
            return;
        }
        shoreTimer = 0;
        if (grounded && !preparing && !jumping)
        {
            fallTime = 0;
            safeTime += Time.deltaTime;
            if (safeTime > .4f)
            {
                safeTime = 0;
                lastSafe = transform.position;
                var foot = transform.position - Vector3.up * FootOffset;
                if (GardenLakeSurface.Depth(foot, true) <= .035f)
                {
                    dryRest = transform.position;
                    hasDryRest = true;
                }
            }
        }
        else
        {
            safeTime = 0;
            fallTime += Time.deltaTime;
        }
        if (fallTime > 2f || transform.position.y < -6f)
        {
            Vector3 goal = lastSafe;
            lastSafe = spawn;
            Warp(goal + Vector3.up * .06f, transform.rotation);
            if (UIManager.Instance) UIManager.Instance.Notify("已回到安全处");
        }
    }

    private float FootOffset => controller ?
        (controller.height * .5f - controller.center.y) * Mathf.Abs(transform.lossyScale.y) : .72f;

    // Warp markers in the recovered scene mix floor and pivot coordinates.
    // Find the support closest to the intended feet, avoiding the level below a pavilion.
    public void WarpToSurface(Vector3 marker, Quaternion rotation)
    {
        if (!controller) { Warp(marker,rotation); return; }
        float expected = marker.y - FootOffset;
        int count = Physics.RaycastNonAlloc(marker + Vector3.up * 1.45f,Vector3.down,footingHits,
            3.7f,(1<<0)|(1<<3),QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity, y = marker.y;
        for(int i=0;i<count;i++)
        {
            var hit=footingHits[i];
            if (hit.normal.y < .64f || hit.collider is CharacterController ||
                hit.collider.GetComponentInParent<Agent>() || hit.collider.GetComponentInParent<Move3D>()) continue;
            float delta=Mathf.Abs(expected-hit.point.y);
            if (delta>1.35f || delta>=best) continue;
            float radius=controller.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x),Mathf.Abs(transform.lossyScale.z));
            var bottom=hit.point+Vector3.up*(radius+.05f);
            var top=bottom+Vector3.up*Mathf.Max(.01f,controller.height*Mathf.Abs(transform.lossyScale.y)-radius*2);
            if (Physics.CheckCapsule(bottom,top,.95f*radius,(1<<0)|(1<<3),QueryTriggerInteraction.Ignore)) continue;
            best=delta;
            y=hit.point.y+FootOffset+.125f;
        }
        marker.y=y;
        Warp(marker,rotation);
    }

    // 移动前先暂时关闭角色控制器，清掉起跳和下落的残量。落点确定后再让第三人称镜头跟上。
    public void Warp(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = controller && controller.enabled;
        if (wasEnabled) controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
        jumping = preparing = false;
        verticalSpeed = safeTime = fallTime = shoreTimer = 0;
        jumpMomentum = Vector3.zero;
        StopMovement();
        if (wasEnabled) controller.enabled = true;
        if (UniversalCamera.Instance) UniversalCamera.Instance.SnapToPlayer();
    }

    // 返门沿用初始出生点。读完书或坐过船仍应能回来补拍之前漏掉的景。
    public void ReturnToGate()
    {
        // A missed photograph must remain reachable after boarding or reading.
        // Use the authored scene start, including when continuing an old save.
        WarpToSurface(spawn, entryRotation);
        lastSafe = dryRest = spawn;
        hasDryRest = true;
        Agent.Rejoin(this);
    }

    public void TriggerJumpForce()
    {
        if (!preparing) return;
        verticalSpeed = Mathf.Sqrt(Mathf.Max(0, jumpHeight * -2f * gravity));
        jumpMomentum = moveDirection.sqrMagnitude > .01f ? moveDirection.normalized * jumpForwardSpeed : Vector3.zero;
        preparing = false;
    }

    private void UpdateGait()
    {
        bool low = Input.GetKey(KeyCode.Z);
        bool fast = !low && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        float goal = low ? crouchSpeed : fast ? runSpeed : walkSpeed;
        speed = Mathf.Lerp(speed, goal, 1f - Mathf.Exp(-speedLerpRate * Time.deltaTime));
        float weight = 1f - Mathf.Exp(-layerLerpSpeed * Time.deltaTime);
        if (animator && runLayer >= 0) animator.SetLayerWeight(runLayer, Mathf.Lerp(animator.GetLayerWeight(runLayer), fast ? 1 : 0, weight));
        if (animator && lowLayer >= 0) animator.SetLayerWeight(lowLayer, Mathf.Lerp(animator.GetLayerWeight(lowLayer), low ? 1 : 0, weight));
    }

    private void PlayState(int value)
    {
        if (!animator || lastAnimation == value) return;
        lastAnimation = value;
        animator.SetInteger(StateKey, value);
    }

    public void StopMovement()
    {
        moveDirection = Vector3.zero;
        if (jumping) return;
        nowStatu = E_Status.idle;
        PlayState(0);
        if (animator && runLayer >= 0 && animator.GetLayerWeight(runLayer) > 0) animator.SetLayerWeight(runLayer, 0);
        if (animator && lowLayer >= 0 && animator.GetLayerWeight(lowLayer) > 0) animator.SetLayerWeight(lowLayer, 0);
    }

    public IInteractable CurrentAction { get; private set; }

    public bool Interact()
    {
        if (!GardenUiInput.CanExplore || !controller || !controller.enabled) return false;
        UpdateFocus();
        var action = CurrentAction;
        if (action == null) return false;
        CurrentAction = null;
        if (UIManager.Instance) UIManager.Instance.HideInteractPrompt();
        action.OnInteract();
        return true;
    }

    // 焦点同时决定底部提示和按键对象。连续清除两道藤时，上一条成功通知不应遮住下一次可用动作。
    private void UpdateFocus()
    {
        // One query supplies both the visible prompt and the action for this frame.
        var center = controller.bounds.center;
        var extent = Vector3.up * Mathf.Max(0, controller.bounds.extents.y - interactRadius * .7f);
        int count;
        while (true)
        {
            count = Physics.OverlapCapsuleNonAlloc(center - extent, center + extent, interactRadius,
                nearby, interactLayer, QueryTriggerInteraction.Collide);
            if (count < nearby.Length) break;
            System.Array.Resize(ref nearby, nearby.Length * 2);
        }
        IInteractable focus = null;
        float best = float.PositiveInfinity;
        int bestId = int.MaxValue;
        string prompt = null;
        for (int i = 0; i < count; i++)
        {
            var col = nearby[i];
            if (!col.TryGetComponent<IInteractable>(out var action) ||
                !(action is Behaviour behaviour) || !behaviour.isActiveAndEnabled) continue;
            var delta = col.bounds.ClosestPoint(center) - center;
            float score = delta.sqrMagnitude;
            int id = col.GetInstanceID();
            if (score > best || (score == best && id >= bestId)) continue;
            string candidate = action.GetPrompt();
            if (string.IsNullOrEmpty(candidate)) continue;
            // An adjacent room cannot be looted through a solid wall.
            if (delta.sqrMagnitude > .0025f && Physics.Linecast(center, center + delta, out var obstacle,
                1 << 0, QueryTriggerInteraction.Ignore) && !obstacle.transform.IsChildOf(col.transform)
                && !col.transform.IsChildOf(obstacle.transform) && !obstacle.collider.GetComponentInParent<Agent>()) continue;
            best = score;
            bestId = id;
            focus = action;
            prompt = candidate;
        }
        if (UIManager.Instance)
        {
            if (focus != null) UIManager.Instance.ShowInteractPrompt(prompt);
            else if (Maomao.IsPlayerNearAnyRobot) UIManager.Instance.ShowInteractPrompt("B 交谈    I 行囊", true);
            else UIManager.Instance.HideInteractPrompt();
        }
        CurrentAction = focus;
    }

	public void Match()
	{
		if (targetPos != null)
		{
			animator.MatchTarget(targetPos.position, targetPos.rotation, AvatarTarget.RightFoot, new MatchTargetWeightMask(Vector3.one, 1f), 0.3f, 0.7f);
		}
	}

	private void OnAnimatorIK(int layerIndex)
	{
		if (headPos != null && bodyPos != null)
		{
			animator.SetLookAtWeight(1f, 1f, 1f);
			animator.SetLookAtPosition(headPos.position);
		}
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(base.transform.position, interactRadius);
	}

}
