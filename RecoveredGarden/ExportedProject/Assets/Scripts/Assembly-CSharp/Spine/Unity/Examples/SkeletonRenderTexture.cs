using System.Collections.Generic;
using UnityEngine;

namespace Spine.Unity.Examples
{
	[RequireComponent(typeof(SkeletonRenderer))]
	public class SkeletonRenderTexture : SkeletonRenderTextureBase
	{
		protected SkeletonRenderer skeletonRenderer;

		protected MeshRenderer meshRenderer;

		protected MeshFilter meshFilter;

		protected MeshRenderer quadMeshRenderer;

		protected MeshFilter quadMeshFilter;

		private MaterialPropertyBlock propertyBlock;

		private readonly List<Material> materials = new List<Material>();

		protected override void Awake()
		{
			base.Awake();
			meshRenderer = GetComponent<MeshRenderer>();
			meshFilter = GetComponent<MeshFilter>();
			skeletonRenderer = GetComponent<SkeletonRenderer>();
			if (targetCamera == null)
			{
				targetCamera = Camera.main;
			}
			propertyBlock = new MaterialPropertyBlock();
			CreateQuadChild();
		}

		private void CreateQuadChild()
		{
			quad = new GameObject(base.name + " RenderTexture", typeof(MeshRenderer), typeof(MeshFilter));
			quad.transform.SetParent(base.transform.parent, worldPositionStays: false);
			quad.layer = meshRenderer.gameObject.layer;
			quadMeshRenderer = quad.GetComponent<MeshRenderer>();
			quadMeshFilter = quad.GetComponent<MeshFilter>();
			quadMeshRenderer.sortingOrder = meshRenderer.sortingOrder;
			quadMeshRenderer.sortingLayerID = meshRenderer.sortingLayerID;
			quadMesh = new Mesh();
			quadMesh.MarkDynamic();
			quadMesh.name = "RenderTexture Quad";
			quadMesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
			if (quadMaterial != null)
			{
				quadMeshRenderer.material = new Material(quadMaterial);
			}
			else
			{
				quadMeshRenderer.material = new Material(Shader.Find("Spine/RenderQuad"));
			}
		}

		private void OnEnable()
		{
			skeletonRenderer.OnMeshAndMaterialsUpdated += RenderOntoQuad;
			meshRenderer.forceRenderingOff = true;
			if ((bool)quadMeshRenderer)
			{
				quadMeshRenderer.gameObject.SetActive(value: true);
			}
		}

		private void OnDisable()
		{
			skeletonRenderer.OnMeshAndMaterialsUpdated -= RenderOntoQuad;
			meshRenderer.forceRenderingOff = false;
			if ((bool)quadMeshRenderer)
			{
				quadMeshRenderer.gameObject.SetActive(value: false);
			}
			if ((bool)renderTexture)
			{
				RenderTexture.ReleaseTemporary(renderTexture);
			}
			allocatedRenderTextureSize = Vector2Int.zero;
		}

		private void RenderOntoQuad(SkeletonRenderer skeletonRenderer)
		{
			if (meshFilter == null)
			{
				meshFilter = GetComponent<MeshFilter>();
			}
			Vector3 size = meshFilter.sharedMesh.bounds.size;
			if (size.x == 0f || size.y == 0f)
			{
				AssignNullMeshAtQuad();
				return;
			}
			PrepareForMesh();
			RenderToRenderTexture();
			AssignAtQuad();
		}

		protected void PrepareForMesh()
		{
			Bounds bounds = meshFilter.sharedMesh.bounds;
			Vector3 min = bounds.min;
			Vector3 max = bounds.max;
			Vector3 position = new Vector3(min.x, max.y, min.z);
			Vector3 position2 = new Vector3(max.x, min.y, max.z);
			Vector3 position3 = base.transform.TransformPoint(min);
			Vector3 position4 = base.transform.TransformPoint(position);
			Vector3 position5 = base.transform.TransformPoint(position2);
			Vector3 position6 = base.transform.TransformPoint(max);
			Vector3 vector = targetCamera.WorldToScreenPoint(position3);
			Vector3 vector2 = targetCamera.WorldToScreenPoint(position4);
			Vector3 vector3 = targetCamera.WorldToScreenPoint(position5);
			Vector3 vector4 = targetCamera.WorldToScreenPoint(position6);
			float z = (vector.z + vector2.z + vector3.z + vector4.z) / 4f;
			vector.z = (vector2.z = (vector3.z = (vector4.z = z)));
			worldCornerNoDistortion0 = targetCamera.ScreenToWorldPoint(vector);
			worldCornerNoDistortion1 = targetCamera.ScreenToWorldPoint(vector2);
			worldCornerNoDistortion2 = targetCamera.ScreenToWorldPoint(vector3);
			worldCornerNoDistortion3 = targetCamera.ScreenToWorldPoint(vector4);
			PrepareTextureMapping(out var screenSpaceMin, out var screenSpaceMax, vector, vector2, vector3, vector4);
			PrepareCommandBuffer(targetCamera, screenSpaceMin, screenSpaceMax);
		}

		protected void PrepareCommandBuffer(Camera targetCamera, Vector3 screenSpaceMin, Vector3 screenSpaceMax)
		{
			commandBuffer.Clear();
			commandBuffer.SetRenderTarget(renderTexture);
			commandBuffer.ClearRenderTarget(clearDepth: true, clearColor: true, Color.clear);
			commandBuffer.SetViewMatrix(targetCamera.worldToCameraMatrix);
			Matrix4x4 projectionMatrix = CalculateProjectionMatrix(targetCamera, screenSpaceMin, screenSpaceMax, targetCamera.pixelRect.size);
			commandBuffer.SetProjectionMatrix(projectionMatrix);
			Rect viewport = new Rect(size: new Vector2(screenSpaceMax.x - screenSpaceMin.x, screenSpaceMax.y - screenSpaceMin.y) * downScaleFactor, position: Vector2.zero);
			commandBuffer.SetViewport(viewport);
		}

		protected void RenderToRenderTexture()
		{
			meshRenderer.GetPropertyBlock(propertyBlock);
			meshRenderer.GetSharedMaterials(materials);
			for (int i = 0; i < materials.Count; i++)
			{
				int[] array = shaderPasses;
				foreach (int shaderPass in array)
				{
					commandBuffer.DrawMesh(meshFilter.sharedMesh, base.transform.localToWorldMatrix, materials[i], meshRenderer.subMeshStartIndex + i, shaderPass, propertyBlock);
				}
			}
			Graphics.ExecuteCommandBuffer(commandBuffer);
		}

		protected override void AssignMeshAtRenderer()
		{
			quadMeshFilter.mesh = quadMesh;
			quadMeshRenderer.sharedMaterial.mainTexture = renderTexture;
			quadMeshRenderer.sharedMaterial.color = color;
		}

		protected void AssignNullMeshAtQuad()
		{
			quadMeshFilter.mesh = null;
		}
	}
}
