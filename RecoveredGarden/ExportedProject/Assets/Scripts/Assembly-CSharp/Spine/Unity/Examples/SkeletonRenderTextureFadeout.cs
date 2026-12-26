using UnityEngine;

namespace Spine.Unity.Examples
{
	[RequireComponent(typeof(SkeletonRenderTextureBase))]
	public class SkeletonRenderTextureFadeout : MonoBehaviour
	{
		public delegate void FadeoutCallback(SkeletonRenderTextureFadeout skeleton);

		private SkeletonRenderTextureBase skeletonRenderTexture;

		public float fadeoutSeconds = 2f;

		protected float fadeoutSecondsRemaining;

		public event FadeoutCallback OnFadeoutComplete;

		protected void Awake()
		{
			skeletonRenderTexture = GetComponent<SkeletonRenderTextureBase>();
		}

		protected void OnEnable()
		{
			fadeoutSecondsRemaining = fadeoutSeconds;
			skeletonRenderTexture.enabled = true;
		}

		protected void Update()
		{
			if (fadeoutSecondsRemaining == 0f)
			{
				return;
			}
			fadeoutSecondsRemaining -= Time.deltaTime;
			if (fadeoutSecondsRemaining <= 0f)
			{
				fadeoutSecondsRemaining = 0f;
				if (OnFadeoutComplete != null)
				{
					OnFadeoutComplete(this);
				}
			}
			else
			{
				float a = fadeoutSecondsRemaining / fadeoutSeconds;
				skeletonRenderTexture.color.a = a;
			}
		}
	}
}
