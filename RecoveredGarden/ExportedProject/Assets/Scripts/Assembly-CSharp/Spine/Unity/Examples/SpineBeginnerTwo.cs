using System.Collections;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class SpineBeginnerTwo : MonoBehaviour
	{
		[SpineAnimation("", "", true, false, false)]
		public string runAnimationName;

		[SpineAnimation("", "", true, false, false)]
		public string idleAnimationName;

		[SpineAnimation("", "", true, false, false)]
		public string walkAnimationName;

		[SpineAnimation("", "", true, false, false)]
		public string shootAnimationName;

		[Header("Transitions")]
		[SpineAnimation("", "", true, false, false)]
		public string idleTurnAnimationName;

		[SpineAnimation("", "", true, false, false)]
		public string runToIdleAnimationName;

		public float runWalkDuration = 1.5f;

		private SkeletonAnimation skeletonAnimation;

		public AnimationState spineAnimationState;

		public Skeleton skeleton;

		private void Start()
		{
			skeletonAnimation = GetComponent<SkeletonAnimation>();
			spineAnimationState = skeletonAnimation.AnimationState;
			skeleton = skeletonAnimation.Skeleton;
			StartCoroutine(DoDemoRoutine());
		}

		private IEnumerator DoDemoRoutine()
		{
			while (true)
			{
				spineAnimationState.SetAnimation(0, walkAnimationName, loop: true);
				yield return new WaitForSeconds(runWalkDuration);
				spineAnimationState.SetAnimation(0, runAnimationName, loop: true);
				yield return new WaitForSeconds(runWalkDuration);
				spineAnimationState.SetAnimation(0, runToIdleAnimationName, loop: false);
				spineAnimationState.AddAnimation(0, idleAnimationName, loop: true, 0f);
				yield return new WaitForSeconds(1f);
				skeleton.ScaleX = -1f;
				spineAnimationState.SetAnimation(0, idleTurnAnimationName, loop: false);
				spineAnimationState.AddAnimation(0, idleAnimationName, loop: true, 0f);
				yield return new WaitForSeconds(0.5f);
				skeleton.ScaleX = 1f;
				spineAnimationState.SetAnimation(0, idleTurnAnimationName, loop: false);
				spineAnimationState.AddAnimation(0, idleAnimationName, loop: true, 0f);
				yield return new WaitForSeconds(0.5f);
			}
		}
	}
}
