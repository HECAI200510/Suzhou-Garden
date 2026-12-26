using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spine.Unity.Examples
{
	[ExecuteAlways]
	[RequireComponent(typeof(MeshRenderer))]
	[RequireComponent(typeof(MeshFilter))]
	public class RenderExistingMesh : MonoBehaviour
	{
		[Serializable]
		public struct MaterialReplacement
		{
			public Material originalMaterial;

			public Material replacementMaterial;
		}

		public MeshRenderer referenceRenderer;

		private bool updateViaSkeletonCallback;

		private MeshFilter referenceMeshFilter;

		private MeshRenderer ownRenderer;

		private MeshFilter ownMeshFilter;

		public MaterialReplacement[] replacementMaterials = new MaterialReplacement[0];

		private Dictionary<Material, Material> replacementMaterialDict = new Dictionary<Material, Material>();

		private Material[] sharedMaterials = new Material[0];

		private List<Material> parentMaterials = new List<Material>();

		private void Awake()
		{
			ownRenderer = GetComponent<MeshRenderer>();
			ownMeshFilter = GetComponent<MeshFilter>();
			if (referenceRenderer == null)
			{
				if (base.transform.parent != null)
				{
					referenceRenderer = base.transform.parent.GetComponentInParent<MeshRenderer>();
				}
				if (referenceRenderer == null)
				{
					return;
				}
			}
			referenceMeshFilter = referenceRenderer.GetComponent<MeshFilter>();
			SkeletonAnimation component = referenceRenderer.GetComponent<SkeletonAnimation>();
			if ((bool)component)
			{
				component.OnMeshAndMaterialsUpdated -= UpdateOnCallback;
				component.OnMeshAndMaterialsUpdated += UpdateOnCallback;
				updateViaSkeletonCallback = true;
			}
			InitializeDict();
		}

		private void LateUpdate()
		{
			if (!updateViaSkeletonCallback)
			{
				UpdateMaterials();
			}
		}

		private void UpdateOnCallback(SkeletonRenderer r)
		{
			UpdateMaterials();
		}

		private void UpdateMaterials()
		{
			ownMeshFilter.sharedMesh = referenceMeshFilter.sharedMesh;
			referenceRenderer.GetSharedMaterials(parentMaterials);
			int count = parentMaterials.Count;
			if (sharedMaterials.Length != count)
			{
				sharedMaterials = new Material[count];
			}
			for (int i = 0; i < count; i++)
			{
				Material key = parentMaterials[i];
				if (replacementMaterialDict.ContainsKey(key))
				{
					sharedMaterials[i] = replacementMaterialDict[key];
				}
			}
			ownRenderer.sharedMaterials = sharedMaterials;
		}

		private void InitializeDict()
		{
			replacementMaterialDict.Clear();
			for (int i = 0; i < replacementMaterials.Length; i++)
			{
				MaterialReplacement materialReplacement = replacementMaterials[i];
				replacementMaterialDict[materialReplacement.originalMaterial] = materialReplacement.replacementMaterial;
			}
		}
	}
}
