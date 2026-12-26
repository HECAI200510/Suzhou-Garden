using System.Collections;
using UnityEngine;

namespace Spine.Unity.Examples
{
	public class RenderTextureFadeoutExample : MonoBehaviour
	{
		public SkeletonRenderTextureFadeout renderTextureFadeout;

		public SkeletonRenderTextureFadeout renderTextureFadeoutCanvas;

		public SkeletonRenderer normalSkeletonRenderer;

		private float fadeoutSeconds = 2f;

		private float fadeoutSecondsRemaining;

		private IEnumerator Start()
		{
			while (true)
			{
				StartFadeoutBad();
				StartFadeoutGood(renderTextureFadeout);
				StartFadeoutGood(renderTextureFadeoutCanvas);
				yield return new WaitForSeconds(fadeoutSeconds + 1f);
			}
		}

		private void Update()
		{
			UpdateBadFadeOutAlpha();
		}

		private void UpdateBadFadeOutAlpha()
		{
			if (fadeoutSecondsRemaining != 0f)
			{
				fadeoutSecondsRemaining -= Time.deltaTime;
				if (fadeoutSecondsRemaining <= 0f)
				{
					fadeoutSecondsRemaining = 0f;
					return;
				}
				float a = fadeoutSecondsRemaining / fadeoutSeconds;
				normalSkeletonRenderer.Skeleton.SetColor(new Color(1f, 1f, 1f, a));
			}
		}

		private void StartFadeoutBad()
		{
			fadeoutSecondsRemaining = fadeoutSeconds;
		}

		private void StartFadeoutGood(SkeletonRenderTextureFadeout fadeoutComponent)
		{
			fadeoutComponent.gameObject.SetActive(value: true);
			fadeoutComponent.enabled = true;
			fadeoutComponent.OnFadeoutComplete -= DisableGameObject;
			fadeoutComponent.OnFadeoutComplete += DisableGameObject;
		}

		private void DisableGameObject(SkeletonRenderTextureFadeout target)
		{
			target.gameObject.SetActive(value: false);
		}
	}
}
