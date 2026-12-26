using UnityEngine;

namespace Spine.Unity.Examples
{
	[ExecuteInEditMode]
	[RequireComponent(typeof(SkeletonRenderer))]
	public class SpineGauge : MonoBehaviour
	{
		[Range(0f, 1f)]
		public float fillPercent;

		public AnimationReferenceAsset fillAnimation;

		private SkeletonRenderer skeletonRenderer;

		private void Awake()
		{
			skeletonRenderer = GetComponent<SkeletonRenderer>();
		}

		private void Update()
		{
			SetGaugePercent(fillPercent);
		}

		public void SetGaugePercent(float percent)
		{
			if (!(skeletonRenderer == null))
			{
				Skeleton skeleton = skeletonRenderer.skeleton;
				if (skeleton != null)
				{
					fillAnimation.Animation.Apply(skeleton, 0f, percent, loop: false, null, 1f, MixBlend.Setup, MixDirection.In);
					skeleton.UpdateWorldTransform(Skeleton.Physics.Update);
				}
			}
		}
	}
}
