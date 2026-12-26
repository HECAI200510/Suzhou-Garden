using System.Collections.Generic;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class CombinedSkin : MonoBehaviour
	{
		[SpineSkin("", "", false, false, false, false)]
		public List<string> skinsToCombine;

		private Skin combinedSkin;

		private void Start()
		{
			ISkeletonComponent component = GetComponent<ISkeletonComponent>();
			if (component == null)
			{
				return;
			}
			Skeleton skeleton = component.Skeleton;
			if (skeleton == null)
			{
				return;
			}
			combinedSkin = combinedSkin ?? new Skin("combined");
			combinedSkin.Clear();
			foreach (string item in skinsToCombine)
			{
				Skin skin = skeleton.Data.FindSkin(item);
				if (skin != null)
				{
					combinedSkin.AddSkin(skin);
				}
			}
			skeleton.SetSkin(combinedSkin);
			skeleton.SetToSetupPose();
			if (component is IAnimationStateComponent animationStateComponent)
			{
				animationStateComponent.AnimationState.Apply(skeleton);
			}
		}
	}
}
