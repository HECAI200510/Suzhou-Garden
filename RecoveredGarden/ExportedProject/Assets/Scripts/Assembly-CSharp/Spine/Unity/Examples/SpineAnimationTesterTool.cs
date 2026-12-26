using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Spine.Unity.Examples
{
	public class SpineAnimationTesterTool : MonoBehaviour, IHasSkeletonDataAsset, ISpineComponent, IHasSkeletonComponent
	{
		[Serializable]
		public struct AnimationControl
		{
			[SpineAnimation("", "", true, false, false)]
			public string animationName;

			public bool loop;

			public KeyCode key;

			[Space]
			public bool useCustomMixDuration;

			public float mixDuration;
		}

		[Serializable]
		public class ControlledTrack
		{
			public List<AnimationControl> controls = new List<AnimationControl>();
		}

		public SkeletonAnimation skeletonAnimation;

		public bool useOverrideMixDuration;

		public float overrideMixDuration = 0.2f;

		public bool useOverrideAttachmentThreshold = true;

		[Range(0f, 1f)]
		public float attachmentThreshold = 0.5f;

		public bool useOverrideDrawOrderThreshold;

		[Range(0f, 1f)]
		public float drawOrderThreshold = 0.5f;

		[Space]
		public List<ControlledTrack> trackControls = new List<ControlledTrack>();

		[Header("UI")]
		public Text boundAnimationsText;

		public Text skeletonNameText;

		public SkeletonDataAsset SkeletonDataAsset => skeletonAnimation.SkeletonDataAsset;

		public ISkeletonComponent SkeletonComponent => skeletonAnimation;

		private void OnValidate()
		{
			if (skeletonNameText != null && skeletonAnimation != null && skeletonAnimation.skeletonDataAsset != null)
			{
				skeletonNameText.text = SkeletonDataAsset.name.Replace("_SkeletonData", "");
			}
			if (!(boundAnimationsText != null))
			{
				return;
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("Animation Controls:");
			for (int i = 0; i < trackControls.Count; i++)
			{
				if (i > 0)
				{
					stringBuilder.AppendLine();
				}
				stringBuilder.AppendFormat("---- Track {0} ---- \n", i);
				foreach (AnimationControl control in trackControls[i].controls)
				{
					string text = control.animationName;
					if (string.IsNullOrEmpty(text))
					{
						text = "SetEmptyAnimation";
					}
					stringBuilder.AppendFormat("[{0}]  {1}\n", control.key.ToString(), text);
				}
			}
			boundAnimationsText.text = stringBuilder.ToString();
		}

		private void Start()
		{
			if (useOverrideMixDuration)
			{
				skeletonAnimation.AnimationState.Data.DefaultMix = overrideMixDuration;
			}
		}

		private void Update()
		{
			AnimationState animationState = skeletonAnimation.AnimationState;
			for (int i = 0; i < trackControls.Count; i++)
			{
				foreach (AnimationControl control in trackControls[i].controls)
				{
					if (!Input.GetKeyDown(control.key))
					{
						continue;
					}
					TrackEntry trackEntry;
					if (!string.IsNullOrEmpty(control.animationName))
					{
						trackEntry = animationState.SetAnimation(i, control.animationName, control.loop);
					}
					else
					{
						float mixDuration = (control.useCustomMixDuration ? control.mixDuration : animationState.Data.DefaultMix);
						trackEntry = animationState.SetEmptyAnimation(i, mixDuration);
					}
					if (trackEntry != null)
					{
						if (control.useCustomMixDuration)
						{
							trackEntry.SetMixDuration(control.mixDuration, 0f);
						}
						if (useOverrideAttachmentThreshold)
						{
							trackEntry.MixAttachmentThreshold = attachmentThreshold;
						}
						if (useOverrideDrawOrderThreshold)
						{
							trackEntry.MixDrawOrderThreshold = drawOrderThreshold;
						}
					}
					break;
				}
			}
		}
	}
}
