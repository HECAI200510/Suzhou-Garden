using System;
using System.Linq;
using UnityEngine;

namespace Spine.Unity.Examples
{
	[ExecuteAlways]
	public class RenderCombinedMesh : MonoBehaviour
	{
		public SkeletonRenderer skeletonRenderer;

		public SkeletonRenderSeparator renderSeparator;

		public MeshRenderer[] referenceRenderers;

		private bool updateViaSkeletonCallback;

		private MeshFilter[] referenceMeshFilters;

		private MeshRenderer ownRenderer;

		private MeshFilter ownMeshFilter;

		protected DoubleBuffered<Mesh> doubleBufferedMesh;

		protected ExposedList<Vector3> positionBuffer;

		protected ExposedList<Color32> colorBuffer;

		protected ExposedList<Vector2> uvBuffer;

		protected ExposedList<int> indexBuffer;

		protected void GatherRenderers()
		{
			referenceRenderers = GetComponentsInChildren<MeshRenderer>();
			if (referenceRenderers.Length == 0 || (referenceRenderers.Length == 1 && referenceRenderers[0].gameObject == base.gameObject))
			{
				Transform parent = base.transform.parent;
				if ((bool)parent)
				{
					referenceRenderers = parent.GetComponentsInChildren<MeshRenderer>();
				}
			}
			referenceRenderers = referenceRenderers.Where((MeshRenderer val, int idx) => val.gameObject != base.gameObject && val.enabled).ToArray();
		}

		private void Awake()
		{
			if (skeletonRenderer == null)
			{
				skeletonRenderer = GetComponentInParent<SkeletonRenderer>();
			}
			if (referenceRenderers == null || referenceRenderers.Length == 0)
			{
				GatherRenderers();
			}
			if (renderSeparator == null)
			{
				if ((bool)skeletonRenderer)
				{
					renderSeparator = skeletonRenderer.GetComponent<SkeletonRenderSeparator>();
				}
				else
				{
					renderSeparator = GetComponentInParent<SkeletonRenderSeparator>();
				}
			}
			int num = referenceRenderers.Length;
			referenceMeshFilters = new MeshFilter[num];
			for (int i = 0; i < num; i++)
			{
				referenceMeshFilters[i] = referenceRenderers[i].GetComponent<MeshFilter>();
			}
			ownRenderer = GetComponent<MeshRenderer>();
			if (ownRenderer == null)
			{
				ownRenderer = base.gameObject.AddComponent<MeshRenderer>();
			}
			ownMeshFilter = GetComponent<MeshFilter>();
			if (ownMeshFilter == null)
			{
				ownMeshFilter = base.gameObject.AddComponent<MeshFilter>();
			}
		}

		private void OnEnable()
		{
			if ((bool)skeletonRenderer)
			{
				skeletonRenderer.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
				skeletonRenderer.OnMeshAndMaterialsUpdated += UpdateOnCallback;
				updateViaSkeletonCallback = true;
			}
			if ((bool)renderSeparator)
			{
				renderSeparator.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
				renderSeparator.OnMeshAndMaterialsUpdated += UpdateOnCallback;
				updateViaSkeletonCallback = true;
			}
		}

		private void OnDisable()
		{
			if ((bool)skeletonRenderer)
			{
				skeletonRenderer.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
			}
			if ((bool)renderSeparator)
			{
				renderSeparator.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
			}
		}

		private void OnDestroy()
		{
			for (int i = 0; i < 2; i++)
			{
				UnityEngine.Object.Destroy(doubleBufferedMesh.GetNext());
			}
		}

		private void LateUpdate()
		{
			if (!updateViaSkeletonCallback)
			{
				UpdateMesh();
			}
		}

		private void UpdateOnCallback(SkeletonRenderer r)
		{
			UpdateMesh();
		}

		protected void EnsureBufferSizes(int combinedVertexCount, int combinedIndexCount)
		{
			if (positionBuffer == null)
			{
				positionBuffer = new ExposedList<Vector3>(combinedVertexCount);
				uvBuffer = new ExposedList<Vector2>(combinedVertexCount);
				colorBuffer = new ExposedList<Color32>(combinedVertexCount);
				indexBuffer = new ExposedList<int>(combinedIndexCount);
			}
			if (positionBuffer.Count != combinedVertexCount)
			{
				positionBuffer.Resize(combinedVertexCount);
				uvBuffer.Resize(combinedVertexCount);
				colorBuffer.Resize(combinedVertexCount);
			}
			if (indexBuffer.Count != combinedIndexCount)
			{
				indexBuffer.Resize(combinedIndexCount);
			}
		}

		private void InitMesh()
		{
			if (doubleBufferedMesh == null)
			{
				doubleBufferedMesh = new DoubleBuffered<Mesh>();
				for (int i = 0; i < 2; i++)
				{
					Mesh next = doubleBufferedMesh.GetNext();
					next.MarkDynamic();
					next.name = "RenderCombinedMesh" + i;
					next.subMeshCount = 1;
				}
			}
		}

		private void UpdateMesh()
		{
			InitMesh();
			int vertexCount = 0;
			int indexCount = 0;
			GetCombinedMeshInfo(ref vertexCount, ref indexCount);
			EnsureBufferSizes(vertexCount, indexCount);
			int num = 0;
			int num2 = 0;
			int i = 0;
			for (int num3 = referenceMeshFilters.Length; i < num3; i++)
			{
				Mesh sharedMesh = referenceMeshFilters[i].sharedMesh;
				if (sharedMesh == null)
				{
					continue;
				}
				int vertexCount2 = sharedMesh.vertexCount;
				Vector3[] vertices = sharedMesh.vertices;
				Vector2[] uv = sharedMesh.uv;
				Color32[] colors = sharedMesh.colors32;
				Array.Copy(vertices, 0, positionBuffer.Items, num, vertexCount2);
				Array.Copy(uv, 0, uvBuffer.Items, num, vertexCount2);
				Array.Copy(colors, 0, colorBuffer.Items, num, vertexCount2);
				int j = 0;
				for (int subMeshCount = sharedMesh.subMeshCount; j < subMeshCount; j++)
				{
					int indexCount2 = (int)sharedMesh.GetIndexCount(j);
					int[] indices = sharedMesh.GetIndices(j);
					int[] items = indexBuffer.Items;
					for (int k = 0; k < indexCount2; k++)
					{
						items[k + num2] = indices[k] + num;
					}
					num2 += indexCount2;
				}
				num += vertexCount2;
			}
			Mesh next = doubleBufferedMesh.GetNext();
			next.Clear();
			next.SetVertices(positionBuffer.Items, 0, positionBuffer.Count);
			next.SetUVs(0, uvBuffer.Items, 0, uvBuffer.Count);
			next.SetColors(colorBuffer.Items, 0, colorBuffer.Count);
			next.SetTriangles(indexBuffer.Items, 0, indexBuffer.Count, 0);
			ownMeshFilter.sharedMesh = next;
		}

		private void GetCombinedMeshInfo(ref int vertexCount, ref int indexCount)
		{
			int i = 0;
			for (int num = referenceMeshFilters.Length; i < num; i++)
			{
				Mesh sharedMesh = referenceMeshFilters[i].sharedMesh;
				if (!(sharedMesh == null))
				{
					vertexCount += sharedMesh.vertexCount;
					int j = 0;
					for (int subMeshCount = sharedMesh.subMeshCount; j < subMeshCount; j++)
					{
						indexCount += (int)sharedMesh.GetIndexCount(j);
					}
				}
			}
		}
	}
}
