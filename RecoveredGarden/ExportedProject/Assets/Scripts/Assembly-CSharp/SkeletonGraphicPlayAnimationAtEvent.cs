using Spine.Unity;
using UnityEngine;

public class SkeletonGraphicPlayAnimationAtEvent : MonoBehaviour
{
	public SkeletonGraphic skeletonGraphic;

	public int trackIndex;

	public float playbackSpeed = 1f;

	public void PlayAnimationLooping(string animation)
	{
		skeletonGraphic.AnimationState.SetAnimation(trackIndex, animation, loop: true).TimeScale = playbackSpeed;
	}

	public void PlayAnimationOnce(string animation)
	{
		skeletonGraphic.AnimationState.SetAnimation(trackIndex, animation, loop: false).TimeScale = playbackSpeed;
	}

	public void ClearTrack()
	{
		skeletonGraphic.AnimationState.ClearTrack(trackIndex);
	}
}
