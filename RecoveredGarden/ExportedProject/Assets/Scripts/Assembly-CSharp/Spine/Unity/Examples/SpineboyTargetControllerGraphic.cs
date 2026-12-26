using UnityEngine;

namespace Spine.Unity.Examples
{
	public class SpineboyTargetControllerGraphic : MonoBehaviour
	{
		public SkeletonGraphic skeletonGraphic;

		[SpineBone("", "skeletonGraphic", true, false)]
		public string boneName;

		public Camera cam;

		public Canvas canvas;

		private Bone bone;

		private void OnValidate()
		{
			if (skeletonGraphic == null)
			{
				skeletonGraphic = GetComponent<SkeletonGraphic>();
			}
		}

		private void Start()
		{
			bone = skeletonGraphic.Skeleton.FindBone(boneName);
		}

		private void Update()
		{
			Vector3 mousePosition = Input.mousePosition;
			RectTransformUtility.ScreenPointToLocalPointInRectangle(skeletonGraphic.rectTransform, mousePosition, null, out var localPoint);
			Vector3 position = localPoint / skeletonGraphic.MeshScale;
			position.x *= skeletonGraphic.Skeleton.ScaleX;
			position.y *= skeletonGraphic.Skeleton.ScaleY;
			bone.SetLocalPosition(position);
		}
	}
}
