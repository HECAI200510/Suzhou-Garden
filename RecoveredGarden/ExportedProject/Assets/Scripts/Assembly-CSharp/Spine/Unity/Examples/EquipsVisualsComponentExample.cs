using Spine.Unity.AttachmentTools;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class EquipsVisualsComponentExample : MonoBehaviour
	{
		public SkeletonAnimation skeletonAnimation;

		[SpineSkin("", "", false, false, false, false)]
		public string templateSkinName;

		private Skin equipsSkin;

		private Skin collectedSkin;

		public Material runtimeMaterial;

		public Texture2D runtimeAtlas;

		private void Start()
		{
			equipsSkin = new Skin("Equips");
			Skin skin = skeletonAnimation.Skeleton.Data.FindSkin(templateSkinName);
			if (skin != null)
			{
				equipsSkin.AddSkin(skin);
			}
			skeletonAnimation.Skeleton.Skin = equipsSkin;
			RefreshSkeletonAttachments();
		}

		public void Equip(int slotIndex, string attachmentName, Attachment attachment)
		{
			equipsSkin.SetAttachment(slotIndex, attachmentName, attachment);
			skeletonAnimation.Skeleton.SetSkin(equipsSkin);
			RefreshSkeletonAttachments();
		}

		public void OptimizeSkin()
		{
			collectedSkin = collectedSkin ?? new Skin("Collected skin");
			collectedSkin.Clear();
			collectedSkin.AddSkin(skeletonAnimation.Skeleton.Data.DefaultSkin);
			collectedSkin.AddSkin(equipsSkin);
			if ((bool)runtimeMaterial)
			{
				Object.Destroy(runtimeMaterial);
			}
			if ((bool)runtimeAtlas)
			{
				Object.Destroy(runtimeAtlas);
			}
			Skin repackedSkin = collectedSkin.GetRepackedSkin("Repacked skin", skeletonAnimation.SkeletonDataAsset.atlasAssets[0].PrimaryMaterial, out runtimeMaterial, out runtimeAtlas);
			collectedSkin.Clear();
			skeletonAnimation.Skeleton.Skin = repackedSkin;
			RefreshSkeletonAttachments();
		}

		private void RefreshSkeletonAttachments()
		{
			skeletonAnimation.Skeleton.SetSlotsToSetupPose();
			skeletonAnimation.AnimationState.Apply(skeletonAnimation.Skeleton);
		}
	}
}
