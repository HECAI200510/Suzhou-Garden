using System.Collections;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class SpawnSkeletonGraphicExample : MonoBehaviour
	{
		public SkeletonDataAsset skeletonDataAsset;

		[SpineAnimation("", "skeletonDataAsset", true, false, false)]
		public string startingAnimation;

		[SpineSkin("", "skeletonDataAsset", false, false, false, false)]
		public string startingSkin = "base";

		public Material skeletonGraphicMaterial;

		private IEnumerator Start()
		{
			if (!(skeletonDataAsset == null))
			{
				skeletonDataAsset.GetSkeletonData(quiet: false);
				yield return new WaitForSeconds(1f);
				SkeletonGraphic skeletonGraphic = SkeletonGraphic.NewSkeletonGraphicGameObject(skeletonDataAsset, base.transform, skeletonGraphicMaterial);
				skeletonGraphic.gameObject.name = "SkeletonGraphic Instance";
				skeletonGraphic.Initialize(overwrite: false);
				skeletonGraphic.Skeleton.SetSkin(startingSkin);
				skeletonGraphic.Skeleton.SetSlotsToSetupPose();
				skeletonGraphic.AnimationState.SetAnimation(0, startingAnimation, loop: true);
			}
		}
	}
}
