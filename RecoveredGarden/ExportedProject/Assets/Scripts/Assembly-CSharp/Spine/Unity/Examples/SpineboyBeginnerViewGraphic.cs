using UnityEngine;

namespace Spine.Unity.Examples
{
	public class SpineboyBeginnerViewGraphic : MonoBehaviour
	{
		[Header("Components")]
		public SpineboyBeginnerModel model;

		public SkeletonGraphic skeletonGraphic;

		public AnimationReferenceAsset run;

		public AnimationReferenceAsset idle;

		public AnimationReferenceAsset aim;

		public AnimationReferenceAsset shoot;

		public AnimationReferenceAsset jump;

		public EventDataReferenceAsset footstepEvent;

		[Header("Audio")]
		public float footstepPitchOffset = 0.2f;

		public float gunsoundPitchOffset = 0.13f;

		public AudioSource footstepSource;

		public AudioSource gunSource;

		public AudioSource jumpSource;

		[Header("Effects")]
		public ParticleSystem gunParticles;

		private SpineBeginnerBodyState previousViewState;

		private void Start()
		{
			if (!(skeletonGraphic == null))
			{
				model.ShootEvent += PlayShoot;
				model.StartAimEvent += StartPlayingAim;
				model.StopAimEvent += StopPlayingAim;
				skeletonGraphic.AnimationState.Event += HandleEvent;
			}
		}

		private void HandleEvent(TrackEntry trackEntry, Event e)
		{
			if (e.Data == footstepEvent.EventData)
			{
				PlayFootstepSound();
			}
		}

		private void Update()
		{
			if (!(skeletonGraphic == null) && !(model == null))
			{
				if (skeletonGraphic.Skeleton.ScaleX < 0f != model.facingLeft)
				{
					Turn(model.facingLeft);
				}
				SpineBeginnerBodyState state = model.state;
				if (previousViewState != state)
				{
					PlayNewStableAnimation();
				}
				previousViewState = state;
			}
		}

		private void PlayNewStableAnimation()
		{
			SpineBeginnerBodyState state = model.state;
			if (previousViewState == SpineBeginnerBodyState.Jumping && state != SpineBeginnerBodyState.Jumping)
			{
				PlayFootstepSound();
			}
			Animation animation;
			switch (state)
			{
			case SpineBeginnerBodyState.Jumping:
				jumpSource.Play();
				animation = jump;
				break;
			case SpineBeginnerBodyState.Running:
				animation = run;
				break;
			default:
				animation = idle;
				break;
			}
			skeletonGraphic.AnimationState.SetAnimation(0, animation, loop: true);
		}

		private void PlayFootstepSound()
		{
			footstepSource.Play();
			footstepSource.pitch = GetRandomPitch(footstepPitchOffset);
		}

		[ContextMenu("Check Tracks")]
		private void CheckTracks()
		{
			AnimationState animationState = skeletonGraphic.AnimationState;
			Debug.Log(animationState.GetCurrent(0));
			Debug.Log(animationState.GetCurrent(1));
		}

		public void PlayShoot()
		{
			TrackEntry trackEntry = skeletonGraphic.AnimationState.SetAnimation(1, shoot, loop: false);
			trackEntry.MixAttachmentThreshold = 1f;
			trackEntry.SetMixDuration(0f, 0f);
			skeletonGraphic.AnimationState.AddEmptyAnimation(1, 0.5f, 0.1f);
			TrackEntry trackEntry2 = skeletonGraphic.AnimationState.SetAnimation(2, aim, loop: false);
			trackEntry2.MixAttachmentThreshold = 1f;
			trackEntry2.SetMixDuration(0f, 0f);
			skeletonGraphic.AnimationState.AddEmptyAnimation(2, 0.5f, 0.1f);
			gunSource.pitch = GetRandomPitch(gunsoundPitchOffset);
			gunSource.Play();
			gunParticles.Play();
		}

		public void StartPlayingAim()
		{
			TrackEntry trackEntry = skeletonGraphic.AnimationState.SetAnimation(2, aim, loop: true);
			trackEntry.MixAttachmentThreshold = 1f;
			trackEntry.SetMixDuration(0f, 0f);
		}

		public void StopPlayingAim()
		{
			skeletonGraphic.AnimationState.AddEmptyAnimation(2, 0.5f, 0.1f);
		}

		public void Turn(bool facingLeft)
		{
			skeletonGraphic.Skeleton.ScaleX = (facingLeft ? (-1f) : 1f);
		}

		public float GetRandomPitch(float maxPitchOffset)
		{
			return 1f + Random.Range(0f - maxPitchOffset, maxPitchOffset);
		}
	}
}
