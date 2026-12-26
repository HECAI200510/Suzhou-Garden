using System.Collections;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class RuntimeLoadFromExportsExample : MonoBehaviour
	{
		public TextAsset skeletonJson;

		public TextAsset atlasText;

		public Texture2D[] textures;

		public Material materialPropertySource;

		public float delay;

		public string skinName;

		public string animationName;

		private SpineAtlasAsset runtimeAtlasAsset;

		private SkeletonDataAsset runtimeSkeletonDataAsset;

		private SkeletonAnimation runtimeSkeletonAnimation;

		private SkeletonGraphic runtimeSkeletonGraphic;

		public bool blendModeMaterials;

		public bool applyAdditiveMaterial;

		public BlendModeMaterials.TemplateMaterials blendModeTemplateMaterials;

		public BlendModeMaterials.TemplateMaterials graphicBlendModeMaterials;

		public Material skeletonGraphicMaterial;

		private void CreateRuntimeAssetsAndGameObject()
		{
			runtimeAtlasAsset = SpineAtlasAsset.CreateRuntimeInstance(atlasText, textures, materialPropertySource, initialize: true, null, renameMaterial: true);
			runtimeSkeletonDataAsset = SkeletonDataAsset.CreateRuntimeInstance(skeletonJson, runtimeAtlasAsset, initialize: true);
			if (blendModeMaterials)
			{
				runtimeSkeletonDataAsset.SetupRuntimeBlendModeMaterials(applyAdditiveMaterial, blendModeTemplateMaterials);
			}
		}

		private IEnumerator Start()
		{
			CreateRuntimeAssetsAndGameObject();
			if (delay > 0f)
			{
				runtimeSkeletonDataAsset.GetSkeletonData(quiet: false);
				yield return new WaitForSeconds(delay);
			}
			InstantiateSkeletonAnimation();
			InstantiateSkeletonGraphic();
		}

		private void InstantiateSkeletonAnimation()
		{
			runtimeSkeletonAnimation = SkeletonAnimation.NewSkeletonAnimationGameObject(runtimeSkeletonDataAsset);
			runtimeSkeletonAnimation.transform.parent = base.transform;
			runtimeSkeletonAnimation.name = "SkeletonAnimation Instance";
			runtimeSkeletonAnimation.Initialize(overwrite: false);
			if (skinName != "")
			{
				runtimeSkeletonAnimation.Skeleton.SetSkin(skinName);
			}
			runtimeSkeletonAnimation.Skeleton.SetSlotsToSetupPose();
			if (animationName != "")
			{
				runtimeSkeletonAnimation.AnimationState.SetAnimation(0, animationName, loop: true);
			}
		}

		private void InstantiateSkeletonGraphic()
		{
			Transform parent = GetComponentInChildren<Canvas>().transform;
			runtimeSkeletonGraphic = SkeletonGraphic.NewSkeletonGraphicGameObject(runtimeSkeletonDataAsset, parent, skeletonGraphicMaterial);
			runtimeSkeletonGraphic.name = "SkeletonGraphic Instance";
			if (blendModeMaterials)
			{
				runtimeSkeletonGraphic.allowMultipleCanvasRenderers = true;
				runtimeSkeletonGraphic.additiveMaterial = graphicBlendModeMaterials.additiveTemplate;
				runtimeSkeletonGraphic.multiplyMaterial = graphicBlendModeMaterials.multiplyTemplate;
				runtimeSkeletonGraphic.screenMaterial = graphicBlendModeMaterials.screenTemplate;
			}
			runtimeSkeletonGraphic.Initialize(overwrite: false);
			if (skinName != "")
			{
				runtimeSkeletonGraphic.Skeleton.SetSkin(skinName);
			}
			runtimeSkeletonGraphic.Skeleton.SetSlotsToSetupPose();
			if (animationName != "")
			{
				runtimeSkeletonGraphic.AnimationState.SetAnimation(0, animationName, loop: true);
			}
		}
	}
}
