using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spine.Unity.Examples
{
	[ExecuteAlways]
	public class RenderExistingMeshGraphic : MonoBehaviour
	{
		public SkeletonGraphic referenceSkeletonGraphic;

		public Material replacementMaterial;

		public RenderExistingMesh.MaterialReplacement[] replacementMaterials = new RenderExistingMesh.MaterialReplacement[0];

		private SkeletonSubmeshGraphic ownGraphic;

		public List<SkeletonSubmeshGraphic> ownSubmeshGraphics;

		private void Awake()
		{
			if ((bool)referenceSkeletonGraphic)
			{
				referenceSkeletonGraphic.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
				referenceSkeletonGraphic.OnMeshAndMaterialsUpdated += UpdateOnCallback;
			}
			ownGraphic = GetComponent<SkeletonSubmeshGraphic>();
			if ((bool)referenceSkeletonGraphic)
			{
				if (referenceSkeletonGraphic.allowMultipleCanvasRenderers)
				{
					EnsureCanvasRendererCount(referenceSkeletonGraphic.canvasRenderers.Count);
				}
				else
				{
					SetupSubmeshGraphic();
				}
			}
		}

		protected void OnDisable()
		{
			if ((bool)referenceSkeletonGraphic)
			{
				referenceSkeletonGraphic.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
			}
		}

		protected void OnEnable()
		{
			if ((bool)referenceSkeletonGraphic)
			{
				referenceSkeletonGraphic.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
				referenceSkeletonGraphic.OnMeshAndMaterialsUpdated += UpdateOnCallback;
			}
		}

		private void SetupSubmeshGraphic()
		{
			if (ownGraphic == null)
			{
				ownGraphic = base.gameObject.AddComponent<SkeletonSubmeshGraphic>();
			}
			ownGraphic.maskable = referenceSkeletonGraphic.maskable;
			ownGraphic.canvasRenderer.cullTransparentMesh = referenceSkeletonGraphic.canvasRenderer.cullTransparentMesh;
			ownGraphic.canvasRenderer.SetMaterial(replacementMaterial, referenceSkeletonGraphic.mainTexture);
		}

		protected void EnsureCanvasRendererCount(int targetCount)
		{
			if (ownSubmeshGraphics == null)
			{
				ownSubmeshGraphics = new List<SkeletonSubmeshGraphic>();
			}
			bool cullTransparentMesh = referenceSkeletonGraphic.canvasRenderer.cullTransparentMesh;
			Vector2 pivot = referenceSkeletonGraphic.rectTransform.pivot;
			for (int i = ownSubmeshGraphics.Count; i < targetCount; i++)
			{
				GameObject obj = new GameObject($"Renderer{i}", typeof(RectTransform));
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.localPosition = Vector3.zero;
				obj.AddComponent<CanvasRenderer>().cullTransparentMesh = cullTransparentMesh;
				SkeletonSubmeshGraphic skeletonSubmeshGraphic = obj.AddComponent<SkeletonSubmeshGraphic>();
				ownSubmeshGraphics.Add(skeletonSubmeshGraphic);
				skeletonSubmeshGraphic.maskable = referenceSkeletonGraphic.maskable;
				skeletonSubmeshGraphic.raycastTarget = false;
				skeletonSubmeshGraphic.rectTransform.pivot = pivot;
				skeletonSubmeshGraphic.rectTransform.anchorMin = Vector2.zero;
				skeletonSubmeshGraphic.rectTransform.anchorMax = Vector2.one;
				skeletonSubmeshGraphic.rectTransform.sizeDelta = Vector2.zero;
			}
		}

		protected void UpdateCanvasRenderers()
		{
			Mesh[] items = referenceSkeletonGraphic.MeshesMultipleCanvasRenderers.Items;
			Material[] items2 = referenceSkeletonGraphic.MaterialsMultipleCanvasRenderers.Items;
			Texture[] items3 = referenceSkeletonGraphic.TexturesMultipleCanvasRenderers.Items;
			int num = Math.Min(ownSubmeshGraphics.Count, referenceSkeletonGraphic.TexturesMultipleCanvasRenderers.Count);
			for (int i = 0; i < num; i++)
			{
				SkeletonSubmeshGraphic skeletonSubmeshGraphic = ownSubmeshGraphics[i];
				if (referenceSkeletonGraphic.canvasRenderers[i].gameObject.activeInHierarchy)
				{
					Material material = ((replacementMaterial != null) ? replacementMaterial : GetReplacementMaterialFor(items2[i]));
					if (material == null)
					{
						material = items2[i];
					}
					material = referenceSkeletonGraphic.GetModifiedMaterial(material);
					skeletonSubmeshGraphic.canvasRenderer.SetMaterial(material, items3[i]);
					skeletonSubmeshGraphic.canvasRenderer.SetMesh(items[i]);
					skeletonSubmeshGraphic.gameObject.SetActive(value: true);
				}
				else
				{
					skeletonSubmeshGraphic.canvasRenderer.Clear();
					skeletonSubmeshGraphic.gameObject.SetActive(value: false);
				}
			}
		}

		protected void DisableCanvasRenderers()
		{
			for (int i = 0; i < ownSubmeshGraphics.Count; i++)
			{
				SkeletonSubmeshGraphic skeletonSubmeshGraphic = ownSubmeshGraphics[i];
				skeletonSubmeshGraphic.canvasRenderer.Clear();
				skeletonSubmeshGraphic.gameObject.SetActive(value: false);
			}
		}

		protected Material GetReplacementMaterialFor(Material originalMaterial)
		{
			for (int i = 0; i < replacementMaterials.Length; i++)
			{
				RenderExistingMesh.MaterialReplacement materialReplacement = replacementMaterials[i];
				if (materialReplacement.originalMaterial != null && materialReplacement.originalMaterial.shader == originalMaterial.shader)
				{
					return materialReplacement.replacementMaterial;
				}
			}
			return null;
		}

		private void UpdateOnCallback(SkeletonGraphic g)
		{
			UpdateMesh();
		}

		private void UpdateMesh()
		{
			if (!referenceSkeletonGraphic)
			{
				return;
			}
			if (referenceSkeletonGraphic.allowMultipleCanvasRenderers)
			{
				EnsureCanvasRendererCount(referenceSkeletonGraphic.canvasRenderers.Count);
				UpdateCanvasRenderers();
				if ((bool)ownGraphic)
				{
					ownGraphic.canvasRenderer.Clear();
				}
				return;
			}
			if (ownGraphic == null)
			{
				ownGraphic = base.gameObject.AddComponent<SkeletonSubmeshGraphic>();
			}
			DisableCanvasRenderers();
			Material materialForRendering = referenceSkeletonGraphic.materialForRendering;
			Material material = ((replacementMaterial != null) ? replacementMaterial : GetReplacementMaterialFor(materialForRendering));
			if (material == null)
			{
				material = materialForRendering;
			}
			material = referenceSkeletonGraphic.GetModifiedMaterial(material);
			ownGraphic.canvasRenderer.SetMaterial(material, referenceSkeletonGraphic.mainTexture);
			Mesh lastMesh = referenceSkeletonGraphic.GetLastMesh();
			ownGraphic.canvasRenderer.SetMesh(lastMesh);
		}
	}
}
