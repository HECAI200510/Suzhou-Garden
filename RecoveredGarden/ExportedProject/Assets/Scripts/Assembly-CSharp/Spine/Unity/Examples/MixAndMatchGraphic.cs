using System.Collections;
using Spine.Unity.AttachmentTools;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class MixAndMatchGraphic : MonoBehaviour
	{
		[SpineSkin("", "", false, false, false, false)]
		public string baseSkinName = "base";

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

		[Header("Runtime Repack Required!!")]
		public bool repack = true;

		[Header("Do not assign")]
		public Texture2D runtimeAtlas;

		public Material runtimeMaterial;

		private Skin customSkin;

		private void OnValidate()
		{
			if (sourceMaterial == null)
			{
				SkeletonGraphic component = GetComponent<SkeletonGraphic>();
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

		[ContextMenu("Apply")]
		private void Apply()
		{
			SkeletonGraphic component = GetComponent<SkeletonGraphic>();
			Skeleton skeleton = component.Skeleton;
			customSkin = customSkin ?? new Skin("custom skin");
			Skin skin = skeleton.Data.FindSkin(baseSkinName);
			int index = skeleton.Data.FindSlot(visorSlot).Index;
			Attachment remappedClone = skin.GetAttachment(index, visorKey).GetRemappedClone(visorSprite, sourceMaterial);
			customSkin.SetAttachment(index, visorKey, remappedClone);
			int index2 = skeleton.Data.FindSlot(gunSlot).Index;
			Attachment remappedClone2 = skin.GetAttachment(index2, gunKey).GetRemappedClone(gunSprite, sourceMaterial);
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
			}
			else
			{
				skeleton.SetSkin(customSkin);
			}
			skeleton.SetToSetupPose();
			component.Update(0f);
			component.OverrideTexture = runtimeAtlas;
			AtlasUtilities.ClearCache();
			Resources.UnloadUnusedAssets();
		}
	}
}
