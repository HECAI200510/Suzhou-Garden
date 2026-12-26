using UnityEngine;
using UnityEngine.UI;

namespace Spine.Unity.Examples
{
	public class MixAndMatchSkinsButtonExample : MonoBehaviour
	{
		public SkeletonDataAsset skeletonDataAsset;

		public MixAndMatchSkinsExample skinsSystem;

		[SpineSkin("", "skeletonDataAsset", false, false, false, false)]
		public string itemSkin;

		public MixAndMatchSkinsExample.ItemType itemType;

		private void Start()
		{
			GetComponent<Button>().onClick.AddListener(() =>
			{
				skinsSystem.Equip(itemSkin, itemType);
			});
		}
	}
}
