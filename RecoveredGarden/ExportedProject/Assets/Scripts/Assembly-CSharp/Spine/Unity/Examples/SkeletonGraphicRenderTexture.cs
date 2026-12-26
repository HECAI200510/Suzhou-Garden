using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spine.Unity.Examples
{
	[RequireComponent(typeof(SkeletonGraphic))]
	public class SkeletonGraphicRenderTexture : SkeletonRenderTextureBase
	{
		[Serializable]
		public struct TextureMaterialPair
		{
			public Texture texture;

			public Material material;

			public TextureMaterialPair(Texture texture, Material material)
			{
				this.texture = texture;
				this.material = material;
			}
		}

		public RectTransform customRenderRect;

		protected SkeletonGraphic skeletonGraphic;

		public List<TextureMaterialPair> meshRendererMaterialForTexture = new List<TextureMaterialPair>();

		protected CanvasRenderer quadCanvasRenderer;

		protected SkeletonSubmeshGraphic quadMaskableGraphic;

		protected readonly Vector3[] worldCorners = new Vector3[4];

		public void ResetMeshRendererMaterials()
		{
			meshRendererMaterialForTexture.Clear();
			AtlasAssetBase[] atlasAssets = skeletonGraphic.SkeletonDataAsset.atlasAssets;
			for (int i = 0; i < atlasAssets.Length; i++)
			{
				foreach (Material material in atlasAssets[i].Materials)
				{
					if (material.mainTexture != null)
					{
						meshRendererMaterialForTexture.Add(new TextureMaterialPair(material.mainTexture, material));
					}
				}
			}
		}

		protected override void Awake()
		{
			base.Awake();
			skeletonGraphic = GetComponent<SkeletonGraphic>();
			if (targetCamera == null)
			{
				targetCamera = skeletonGraphic.canvas.worldCamera;
				if (targetCamera == null)
				{
					targetCamera = Camera.main;
				}
			}
			CreateQuadChild();
		}

		private void CreateQuadChild()
		{
			quad = new GameObject(base.name + " RenderTexture", typeof(CanvasRenderer), typeof(SkeletonSubmeshGraphic));
			quad.transform.SetParent(base.transform.parent, worldPositionStays: false);
			quadCanvasRenderer = quad.GetComponent<CanvasRenderer>();
			quadMaskableGraphic = quad.GetComponent<SkeletonSubmeshGraphic>();
			quadMesh = new Mesh();
			quadMesh.MarkDynamic();
			quadMesh.name = "RenderTexture Quad";
			quadMesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
			if (quadMaterial == null)
			{
				quadMaterial = new Material(Shader.Find("Spine/SkeletonGraphic"));
				quadMaterial.EnableKeyword("_CANVAS_GROUP_COMPATIBLE");
			}
		}

		private void Reset()
		{
			skeletonGraphic = GetComponent<SkeletonGraphic>();
			ResetMeshRendererMaterials();
		}

		private void OnEnable()
		{
			skeletonGraphic.OnInstructionsPrepared += PrepareQuad;
			skeletonGraphic.AssignMeshOverrideSingleRenderer += RenderSingleMeshToRenderTexture;
			skeletonGraphic.AssignMeshOverrideMultipleRenderers += RenderMultipleMeshesToRenderTexture;
			skeletonGraphic.disableMeshAssignmentOnOverride = true;
			skeletonGraphic.OnMeshAndMaterialsUpdated += RenderOntoQuad;
			skeletonGraphic.OnAnimationRebuild += OnRebuild;
			List<CanvasRenderer> canvasRenderers = skeletonGraphic.canvasRenderers;
			for (int i = 0; i < canvasRenderers.Count; i++)
			{
				canvasRenderers[i].cull = true;
			}
			if ((bool)quadCanvasRenderer)
			{
				quadCanvasRenderer.gameObject.SetActive(value: true);
			}
		}

		private void OnDisable()
		{
			skeletonGraphic.OnInstructionsPrepared -= PrepareQuad;
			skeletonGraphic.AssignMeshOverrideSingleRenderer -= RenderSingleMeshToRenderTexture;
			skeletonGraphic.AssignMeshOverrideMultipleRenderers -= RenderMultipleMeshesToRenderTexture;
			skeletonGraphic.disableMeshAssignmentOnOverride = false;
			skeletonGraphic.OnMeshAndMaterialsUpdated -= RenderOntoQuad;
			skeletonGraphic.OnAnimationRebuild -= OnRebuild;
			List<CanvasRenderer> canvasRenderers = skeletonGraphic.canvasRenderers;
			for (int i = 0; i < canvasRenderers.Count; i++)
			{
				canvasRenderers[i].cull = false;
			}
			if ((bool)quadCanvasRenderer)
			{
				quadCanvasRenderer.gameObject.SetActive(value: false);
			}
			if ((bool)renderTexture)
			{
				RenderTexture.ReleaseTemporary(renderTexture);
			}
			allocatedRenderTextureSize = Vector2Int.zero;
		}

		private void PrepareQuad(SkeletonRendererInstruction instruction)
		{
			PrepareForMesh();
			SetupQuad();
		}

		private void RenderOntoQuad(SkeletonGraphic skeletonRenderer)
		{
			AssignAtQuad();
		}

		private void OnRebuild(ISkeletonAnimation skeletonGraphic)
		{
			ResetMeshRendererMaterials();
		}

		protected void PrepareForMesh()
		{
			(customRenderRect ? customRenderRect : skeletonGraphic.rectTransform).GetWorldCorners(worldCorners);
			RenderMode renderMode = skeletonGraphic.canvas.renderMode;
			Vector3 vector;
			Vector3 vector2;
			Vector3 vector3;
			Vector3 vector4;
			if (renderMode == RenderMode.ScreenSpaceOverlay)
			{
				vector = worldCorners[0];
				vector2 = worldCorners[3];
				vector3 = worldCorners[1];
				vector4 = worldCorners[2];
			}
			else
			{
				vector = targetCamera.WorldToScreenPoint(worldCorners[0]);
				vector2 = targetCamera.WorldToScreenPoint(worldCorners[3]);
				vector3 = targetCamera.WorldToScreenPoint(worldCorners[1]);
				vector4 = targetCamera.WorldToScreenPoint(worldCorners[2]);
			}
			float z = (vector.z + vector2.z + vector3.z + vector4.z) / 4f;
			vector.z = (vector2.z = (vector3.z = (vector4.z = z)));
			if (renderMode == RenderMode.ScreenSpaceOverlay)
			{
				worldCornerNoDistortion0 = vector;
				worldCornerNoDistortion1 = vector2;
				worldCornerNoDistortion2 = vector3;
				worldCornerNoDistortion3 = vector4;
			}
			else
			{
				worldCornerNoDistortion0 = targetCamera.ScreenToWorldPoint(vector);
				worldCornerNoDistortion1 = targetCamera.ScreenToWorldPoint(vector2);
				worldCornerNoDistortion2 = targetCamera.ScreenToWorldPoint(vector3);
				worldCornerNoDistortion3 = targetCamera.ScreenToWorldPoint(vector4);
			}
			PrepareTextureMapping(out var screenSpaceMin, out var screenSpaceMax, vector, vector2, vector3, vector4);
			PrepareCommandBuffer(targetCamera, screenSpaceMin, screenSpaceMax);
		}

		protected Material MeshRendererMaterialForTexture(Texture texture)
		{
			return meshRendererMaterialForTexture.Find((TextureMaterialPair x) => x.texture == texture).material;
		}

		protected void RenderSingleMeshToRenderTexture(Mesh mesh, Material graphicMaterial, Texture texture)
		{
			if (mesh.subMeshCount != 0)
			{
				Material material = MeshRendererMaterialForTexture(texture);
				int[] array = shaderPasses;
				foreach (int shaderPass in array)
				{
					commandBuffer.DrawMesh(mesh, base.transform.localToWorldMatrix, material, 0, shaderPass);
				}
				Graphics.ExecuteCommandBuffer(commandBuffer);
			}
		}

		protected void RenderMultipleMeshesToRenderTexture(int meshCount, Mesh[] meshes, Material[] graphicMaterials, Texture[] textures)
		{
			for (int i = 0; i < meshCount; i++)
			{
				Mesh mesh = meshes[i];
				if (mesh.subMeshCount != 0)
				{
					Material material = MeshRendererMaterialForTexture(textures[i]);
					int[] array = shaderPasses;
					foreach (int shaderPass in array)
					{
						commandBuffer.DrawMesh(mesh, base.transform.localToWorldMatrix, material, 0, shaderPass);
					}
				}
			}
			Graphics.ExecuteCommandBuffer(commandBuffer);
		}

		protected void SetupQuad()
		{
			quadCanvasRenderer.SetMaterial(quadMaterial, renderTexture);
			quadMaskableGraphic.color = color;
			quadCanvasRenderer.SetColor(color);
			RectTransform rectTransform = skeletonGraphic.rectTransform;
			RectTransform rectTransform2 = quadMaskableGraphic.rectTransform;
			rectTransform2.anchorMin = rectTransform.anchorMin;
			rectTransform2.anchorMax = rectTransform.anchorMax;
			rectTransform2.anchoredPosition = rectTransform.anchoredPosition;
			rectTransform2.pivot = rectTransform.pivot;
			rectTransform2.localScale = rectTransform.localScale;
			rectTransform2.sizeDelta = rectTransform.sizeDelta;
			rectTransform2.rotation = rectTransform.rotation;
		}

		protected void PrepareCommandBuffer(Camera targetCamera, Vector3 screenSpaceMin, Vector3 screenSpaceMax)
		{
			commandBuffer.Clear();
			commandBuffer.SetRenderTarget(renderTexture);
			commandBuffer.ClearRenderTarget(clearDepth: true, clearColor: true, Color.clear);
			Vector2 vector = new Vector2(screenSpaceMax.x - screenSpaceMin.x, screenSpaceMax.y - screenSpaceMin.y);
			if (skeletonGraphic.canvas.renderMode == RenderMode.ScreenSpaceOverlay)
			{
				Rect pixelRect = skeletonGraphic.canvas.pixelRect;
				pixelRect.x += screenSpaceMin.x;
				pixelRect.y += screenSpaceMin.y;
				pixelRect.width = vector.x;
				pixelRect.height = vector.y;
				Matrix4x4 projectionMatrix = Matrix4x4.Ortho(pixelRect.x, pixelRect.x + pixelRect.width, pixelRect.y, pixelRect.y + pixelRect.height, float.MinValue, float.MaxValue);
				commandBuffer.SetViewMatrix(Matrix4x4.identity);
				commandBuffer.SetProjectionMatrix(projectionMatrix);
			}
			else
			{
				commandBuffer.SetViewMatrix(targetCamera.worldToCameraMatrix);
				Matrix4x4 projectionMatrix2 = CalculateProjectionMatrix(targetCamera, screenSpaceMin, screenSpaceMax, skeletonGraphic.canvas.pixelRect.size);
				commandBuffer.SetProjectionMatrix(projectionMatrix2);
			}
			Rect viewport = new Rect(Vector2.zero, vector * downScaleFactor);
			commandBuffer.SetViewport(viewport);
		}

		protected override void AssignMeshAtRenderer()
		{
			quadCanvasRenderer.SetMesh(quadMesh);
		}
	}
}
