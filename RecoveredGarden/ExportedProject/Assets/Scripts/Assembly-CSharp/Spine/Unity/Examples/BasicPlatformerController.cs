using UnityEngine;
using UnityEngine.Events;

namespace Spine.Unity.Examples
{
	[RequireComponent(typeof(CharacterController))]
	public class BasicPlatformerController : MonoBehaviour
	{
		public enum CharacterState
		{
			None = 0,
			Idle = 1,
			Walk = 2,
			Run = 3,
			Crouch = 4,
			Rise = 5,
			Fall = 6,
			Attack = 7
		}

		[Header("Components")]
		public CharacterController controller;

		[Header("Controls")]
		public string XAxis = "Horizontal";

		public string YAxis = "Vertical";

		public string JumpButton = "Jump";

		[Header("Moving")]
		public float walkSpeed = 1.5f;

		public float runSpeed = 7f;

		public float gravityScale = 6.6f;

		[Header("Jumping")]
		public float jumpSpeed = 25f;

		public float minimumJumpDuration = 0.5f;

		public float jumpInterruptFactor = 0.5f;

		public float forceCrouchVelocity = 25f;

		public float forceCrouchDuration = 0.5f;

		[Header("Animation")]
		public SkeletonAnimationHandleExample animationHandle;

		private Vector2 input;

		private Vector3 velocity;

		private float minimumJumpEndTime;

		private float forceCrouchEndTime;

		private bool wasGrounded;

		private CharacterState previousState;

		private CharacterState currentState;

		public event UnityAction OnJump;

		public event UnityAction OnLand;

		public event UnityAction OnHardLand;

		private void Update()
		{
			float deltaTime = Time.deltaTime;
			bool isGrounded = controller.isGrounded;
			bool num = !wasGrounded & isGrounded;
			input.x = Input.GetAxis(XAxis);
			input.y = Input.GetAxis(YAxis);
			bool buttonUp = Input.GetButtonUp(JumpButton);
			bool buttonDown = Input.GetButtonDown(JumpButton);
			bool flag = (isGrounded && input.y < -0.5f) || forceCrouchEndTime > Time.time;
			bool flag2 = false;
			bool flag3 = false;
			bool flag4 = false;
			if (num && 0f - velocity.y > forceCrouchVelocity)
			{
				flag4 = true;
				flag = true;
				forceCrouchEndTime = Time.time + forceCrouchDuration;
			}
			if (!flag)
			{
				if (isGrounded)
				{
					if (buttonDown)
					{
						flag3 = true;
					}
				}
				else
				{
					flag2 = buttonUp && Time.time < minimumJumpEndTime;
				}
			}
			Vector3 vector = Physics.gravity * gravityScale * deltaTime;
			if (flag3)
			{
				velocity.y = jumpSpeed;
				minimumJumpEndTime = Time.time + minimumJumpDuration;
			}
			else if (flag2 && velocity.y > 0f)
			{
				velocity.y *= jumpInterruptFactor;
			}
			velocity.x = 0f;
			if (!flag && input.x != 0f)
			{
				velocity.x = ((Mathf.Abs(input.x) > 0.6f) ? runSpeed : walkSpeed);
				velocity.x *= Mathf.Sign(input.x);
			}
			if (!isGrounded)
			{
				if (wasGrounded)
				{
					if (velocity.y < 0f)
					{
						velocity.y = 0f;
					}
				}
				else
				{
					velocity += vector;
				}
			}
			controller.Move(velocity * deltaTime);
			wasGrounded = isGrounded;
			if (isGrounded)
			{
				if (flag)
				{
					currentState = CharacterState.Crouch;
				}
				else if (input.x == 0f)
				{
					currentState = CharacterState.Idle;
				}
				else
				{
					currentState = ((Mathf.Abs(input.x) > 0.6f) ? CharacterState.Run : CharacterState.Walk);
				}
			}
			else
			{
				currentState = ((velocity.y > 0f) ? CharacterState.Rise : CharacterState.Fall);
			}
			bool num2 = previousState != currentState;
			previousState = currentState;
			if (num2)
			{
				HandleStateChanged();
			}
			if (input.x != 0f)
			{
				animationHandle.SetFlip(input.x);
			}
			if (flag3)
			{
				OnJump();
			}
			if (num)
			{
				if (flag4)
				{
					OnHardLand();
				}
				else
				{
					OnLand();
				}
			}
		}

		private void HandleStateChanged()
		{
			string stateShortName = null;
			switch (currentState)
			{
			case CharacterState.Idle:
				stateShortName = "idle";
				break;
			case CharacterState.Walk:
				stateShortName = "walk";
				break;
			case CharacterState.Run:
				stateShortName = "run";
				break;
			case CharacterState.Crouch:
				stateShortName = "crouch";
				break;
			case CharacterState.Rise:
				stateShortName = "rise";
				break;
			case CharacterState.Fall:
				stateShortName = "fall";
				break;
			case CharacterState.Attack:
				stateShortName = "attack";
				break;
			}
			animationHandle.PlayAnimationForState(stateShortName, 0);
		}
	}
}
