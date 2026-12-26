using System.Collections;
using Spine.Unity.AttachmentTools;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class MixAndMatch : MonoBehaviour
	{
		[SpineSkin("", "", false, false, false, false)]
		public string templateAttachmentsSkin = "base";

		public Material sourceMaterial;

		[Header("Visor")]
		public Sprite visorSprite;

		[SpineSlot("", "", false, true, false)]
		public string visorSlot;

		[SpineAttachment(true, false, false, "visorSlot", "", "baseSkinName", true, false)]
		public string visorKey = "goggles";

		[Header("Gun")]
		public Sprite gunSprite;

		[SpineSlot("", "", false, true, false)]
		public string gunSlot;

		[SpineAttachment(true, false, false, "gunSlot", "", "baseSkinName", true, false)]
		public string gunKey = "gun";

		[Header("Runtime Repack")]
		public bool repack = true;

		public BoundingBoxFollower bbFollower;

		[Header("Do not assign")]
		public Texture2D runtimeAtlas;

		public Material runtimeMaterial;

		private Skin customSkin;

		private void OnValidate()
		{
			if (sourceMaterial == null)
			{
				SkeletonAnimation component = GetComponent<SkeletonAnimation>();
				if (component != null)
				{
					sourceMaterial = component.SkeletonDataAsset.atlasAssets[0].PrimaryMaterial;
				}
			}
		}

		private IEnumerator Start()
		{
			yield return new WaitForSeconds(1f);
			Apply();
		}

		private void Apply()
		{
			SkeletonAnimation component = GetComponent<SkeletonAnimation>();
			Skeleton skeleton = component.Skeleton;
			customSkin = customSkin ?? new Skin("custom skin");
			Skin skin = skeleton.Data.FindSkin(templateAttachmentsSkin);
			int index = skeleton.Data.FindSlot(visorSlot).Index;
			Attachment remappedClone = skin.GetAttachment(index, visorKey).GetRemappedClone(visorSprite, sourceMaterial, premultiplyAlpha: true, cloneMeshAsLinked: true, useOriginalRegionSize: false, pivotShiftsMeshUVCoords: false);
			customSkin.SetAttachment(index, visorKey, remappedClone);
			int index2 = skeleton.Data.FindSlot(gunSlot).Index;
			Attachment remappedClone2 = skin.GetAttachment(index2, gunKey).GetRemappedClone(gunSprite, sourceMaterial, premultiplyAlpha: true, cloneMeshAsLinked: true, useOriginalRegionSize: false, pivotShiftsMeshUVCoords: false);
			if (remappedClone2 != null)
			{
				customSkin.SetAttachment(index2, gunKey, remappedClone2);
			}
			if (repack)
			{
				Skin skin2 = new Skin("repacked skin");
				skin2.AddSkin(skeleton.Data.DefaultSkin);
				skin2.AddSkin(customSkin);
				if ((bool)runtimeMaterial)
				{
					Object.Destroy(runtimeMaterial);
				}
				if ((bool)runtimeAtlas)
				{
					Object.Destroy(runtimeAtlas);
				}
				skin2 = skin2.GetRepackedSkin("repacked skin", sourceMaterial, out runtimeMaterial, out runtimeAtlas);
				skeleton.SetSkin(skin2);
				if (bbFollower != null)
				{
					bbFollower.Initialize(overwrite: true);
				}
			}
			else
			{
				skeleton.SetSkin(customSkin);
			}
			skeleton.SetSlotsToSetupPose();
			component.Update(0f);
			AtlasUtilities.ClearCache();
			Resources.UnloadUnusedAssets();
		}
	}
}
