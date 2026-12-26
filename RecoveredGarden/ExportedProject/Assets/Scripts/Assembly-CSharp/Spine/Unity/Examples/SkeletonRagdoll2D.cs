using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Spine.Unity.Examples
{
	[RequireComponent(typeof(SkeletonRenderer))]
	public class SkeletonRagdoll2D : MonoBehaviour
	{
		private struct BoneFlipEntry
		{
			public bool flipX;

			public bool flipY;

			public BoneFlipEntry(bool flipX, bool flipY)
			{
				this.flipX = flipX;
				this.flipY = flipY;
			}
		}

		private static Transform parentSpaceHelper;

		[Header("Hierarchy")]
		[SpineBone("", "", true, false)]
		public string startingBoneName = "";

		[SpineBone("", "", true, false)]
		public List<string> stopBoneNames = new List<string>();

		[Header("Parameters")]
		public bool applyOnStart;

		[Tooltip("Warning! You will have to re-enable and tune mix values manually if attempting to remove the ragdoll system.")]
		public bool disableIK = true;

		public bool disableOtherConstraints;

		[Space]
		[Tooltip("Set RootRigidbody IsKinematic to true when Apply is called.")]
		public bool pinStartBone;

		public float gravityScale = 1f;

		[Tooltip("If no BoundingBox Attachment is attached to a bone, this becomes the default Width or Radius of a Bone's ragdoll Rigidbody")]
		public float thickness = 0.125f;

		[Tooltip("Default rotational limit value. Min is negative this value, Max is this value.")]
		public float rotationLimit = 20f;

		public float rootMass = 20f;

		[Tooltip("If your ragdoll seems unstable or uneffected by limits, try lowering this value.")]
		[Range(0.01f, 1f)]
		public float massFalloffFactor = 0.4f;

		[Tooltip("The layer assigned to all of the rigidbody parts.")]
		[SkeletonRagdoll.LayerField]
		public int colliderLayer;

		[Range(0f, 1f)]
		public float mix = 1f;

		public bool oldRagdollBehaviour;

		private ISkeletonAnimation targetSkeletonComponent;

		private Skeleton skeleton;

		private Dictionary<Bone, Transform> boneTable = new Dictionary<Bone, Transform>();

		private Dictionary<Bone, BoneFlipEntry> boneFlipTable = new Dictionary<Bone, BoneFlipEntry>();

		private Transform ragdollRoot;

		private Vector2 rootOffset;

		private bool isActive;

		public Rigidbody2D RootRigidbody { get; private set; }

		public Bone StartingBone { get; private set; }

		public Vector3 RootOffset => rootOffset;

		public bool IsActive => isActive;

		public Rigidbody2D[] RigidbodyArray
		{
			get
			{
				if (!isActive)
				{
					return new Rigidbody2D[0];
				}
				Rigidbody2D[] array = new Rigidbody2D[boneTable.Count];
				int num = 0;
				foreach (Transform value in boneTable.Values)
				{
					array[num] = value.GetComponent<Rigidbody2D>();
					num++;
				}
				return array;
			}
		}

		public Vector3 EstimatedSkeletonPosition => RootRigidbody.position - rootOffset;

		private IEnumerator Start()
		{
			if (parentSpaceHelper == null)
			{
				parentSpaceHelper = new GameObject("Parent Space Helper").transform;
			}
			targetSkeletonComponent = GetComponent<SkeletonRenderer>() as ISkeletonAnimation;
			if (targetSkeletonComponent == null)
			{
				Debug.LogError("Attached Spine component does not implement ISkeletonAnimation. This script is not compatible.");
			}
			skeleton = targetSkeletonComponent.Skeleton;
			if (applyOnStart)
			{
				yield return null;
				Apply();
			}
		}

		public void Apply()
		{
			isActive = true;
			mix = 1f;
			Bone bone = (StartingBone = skeleton.FindBone(startingBoneName));
			Bone bone3 = bone;
			RecursivelyCreateBoneProxies(bone3);
			RootRigidbody = boneTable[bone3].GetComponent<Rigidbody2D>();
			RootRigidbody.isKinematic = pinStartBone;
			RootRigidbody.mass = rootMass;
			List<Collider2D> list = new List<Collider2D>();
			foreach (KeyValuePair<Bone, Transform> item in boneTable)
			{
				Bone key = item.Key;
				Transform value = item.Value;
				list.Add(value.GetComponent<Collider2D>());
				Transform transform;
				if (key == bone3)
				{
					ragdollRoot = new GameObject("RagdollRoot").transform;
					ragdollRoot.SetParent(base.transform, worldPositionStays: false);
					if (key == skeleton.RootBone)
					{
						ragdollRoot.localPosition = new Vector3(skeleton.X, skeleton.Y, 0f);
						ragdollRoot.localRotation = ((skeleton.ScaleX < 0f) ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity);
					}
					else
					{
						ragdollRoot.localPosition = new Vector3(key.Parent.WorldX, key.Parent.WorldY, 0f);
						ragdollRoot.localRotation = Quaternion.Euler(0f, 0f, key.Parent.WorldRotationX - key.Parent.ShearX);
					}
					transform = ragdollRoot;
					rootOffset = value.position - base.transform.position;
				}
				else
				{
					transform = boneTable[key.Parent];
				}
				Rigidbody2D component = transform.GetComponent<Rigidbody2D>();
				if (component != null)
				{
					HingeJoint2D hingeJoint2D = value.gameObject.AddComponent<HingeJoint2D>();
					hingeJoint2D.connectedBody = component;
					Vector3 vector = transform.InverseTransformPoint(value.position);
					hingeJoint2D.connectedAnchor = vector;
					hingeJoint2D.GetComponent<Rigidbody2D>().mass = hingeJoint2D.connectedBody.mass * massFalloffFactor;
					float min = 0f - rotationLimit;
					float max = rotationLimit;
					hingeJoint2D.limits = new JointAngleLimits2D
					{
						min = min,
						max = max
					};
					hingeJoint2D.useLimits = true;
				}
			}
			for (int i = 0; i < list.Count; i++)
			{
				for (int j = 0; j < list.Count; j++)
				{
					if (i != j)
					{
						Physics2D.IgnoreCollision(list[i], list[j]);
					}
				}
			}
			SkeletonUtilityBone[] componentsInChildren = GetComponentsInChildren<SkeletonUtilityBone>();
			if (componentsInChildren.Length != 0)
			{
				List<string> list2 = new List<string>();
				SkeletonUtilityBone[] array = componentsInChildren;
				foreach (SkeletonUtilityBone skeletonUtilityBone in array)
				{
					if (skeletonUtilityBone.mode == SkeletonUtilityBone.Mode.Override)
					{
						list2.Add(skeletonUtilityBone.gameObject.name);
						Object.Destroy(skeletonUtilityBone.gameObject);
					}
				}
				if (list2.Count > 0)
				{
					string text = "Destroyed Utility Bones: ";
					for (int l = 0; l < list2.Count; l++)
					{
						text += list2[l];
						if (l != list2.Count - 1)
						{
							text += ",";
						}
					}
					Debug.LogWarning(text);
				}
			}
			if (disableIK)
			{
				ExposedList<IkConstraint> ikConstraints = skeleton.IkConstraints;
				int m = 0;
				for (int count = ikConstraints.Count; m < count; m++)
				{
					ikConstraints.Items[m].Mix = 0f;
				}
			}
			if (disableOtherConstraints)
			{
				ExposedList<TransformConstraint> transformConstraints = skeleton.TransformConstraints;
				int n = 0;
				for (int count2 = transformConstraints.Count; n < count2; n++)
				{
					transformConstraints.Items[n].MixRotate = 0f;
					transformConstraints.Items[n].MixScaleX = 0f;
					transformConstraints.Items[n].MixScaleY = 0f;
					transformConstraints.Items[n].MixShearY = 0f;
					transformConstraints.Items[n].MixX = 0f;
					transformConstraints.Items[n].MixY = 0f;
				}
				ExposedList<PathConstraint> pathConstraints = skeleton.PathConstraints;
				int num = 0;
				for (int count3 = pathConstraints.Count; num < count3; num++)
				{
					pathConstraints.Items[num].MixRotate = 0f;
					pathConstraints.Items[num].MixX = 0f;
					pathConstraints.Items[num].MixY = 0f;
				}
			}
			targetSkeletonComponent.UpdateWorld += UpdateSpineSkeleton;
		}

		public Coroutine SmoothMix(float target, float duration)
		{
			return StartCoroutine(SmoothMixCoroutine(target, duration));
		}

		private IEnumerator SmoothMixCoroutine(float target, float duration)
		{
			float startTime = Time.time;
			float startMix = mix;
			while (mix > 0f)
			{
				skeleton.SetBonesToSetupPose();
				mix = Mathf.SmoothStep(startMix, target, (Time.time - startTime) / duration);
				yield return null;
			}
		}

		public void SetSkeletonPosition(Vector3 worldPosition)
		{
			if (!isActive)
			{
				Debug.LogWarning("Can't call SetSkeletonPosition while Ragdoll is not active!");
				return;
			}
			Vector3 vector = worldPosition - base.transform.position;
			base.transform.position = worldPosition;
			foreach (Transform value in boneTable.Values)
			{
				value.position -= vector;
			}
			UpdateSpineSkeleton(null);
			skeleton.UpdateWorldTransform(Skeleton.Physics.Update);
		}

		public void Remove()
		{
			isActive = false;
			foreach (Transform value in boneTable.Values)
			{
				Object.Destroy(value.gameObject);
			}
			Object.Destroy(ragdollRoot.gameObject);
			boneTable.Clear();
			targetSkeletonComponent.UpdateWorld -= UpdateSpineSkeleton;
		}

		public Rigidbody2D GetRigidbody(string boneName)
		{
			Bone bone = skeleton.FindBone(boneName);
			if (bone == null || !boneTable.ContainsKey(bone))
			{
				return null;
			}
			return boneTable[bone].GetComponent<Rigidbody2D>();
		}

		private void RecursivelyCreateBoneProxies(Bone b)
		{
			string item = b.Data.Name;
			if (stopBoneNames.Contains(item))
			{
				return;
			}
			GameObject gameObject = new GameObject(item);
			gameObject.layer = colliderLayer;
			Transform transform = gameObject.transform;
			boneTable.Add(b, transform);
			transform.parent = base.transform;
			transform.localPosition = new Vector3(b.WorldX, b.WorldY, 0f);
			transform.localRotation = Quaternion.Euler(0f, 0f, b.WorldRotationX - b.ShearX);
			transform.localScale = new Vector3(b.WorldScaleX, b.WorldScaleY, 1f);
			if (AttachBoundingBoxRagdollColliders(b, gameObject, skeleton, gravityScale).Count == 0)
			{
				float length = b.Data.Length;
				if (length == 0f)
				{
					gameObject.AddComponent<CircleCollider2D>().radius = thickness * 0.5f;
				}
				else
				{
					BoxCollider2D boxCollider2D = gameObject.AddComponent<BoxCollider2D>();
					boxCollider2D.size = new Vector2(length, thickness);
					boxCollider2D.offset = new Vector2(length * 0.5f, 0f);
				}
			}
			Rigidbody2D rigidbody2D = gameObject.GetComponent<Rigidbody2D>();
			if (rigidbody2D == null)
			{
				rigidbody2D = gameObject.AddComponent<Rigidbody2D>();
			}
			rigidbody2D.gravityScale = gravityScale;
			foreach (Bone child in b.Children)
			{
				RecursivelyCreateBoneProxies(child);
			}
		}

		private void UpdateSpineSkeleton(ISkeletonAnimation animatedSkeleton)
		{
			Bone startingBone = StartingBone;
			GetStartBoneParentFlipState(out var parentFlipX, out var parentFlipY);
			foreach (KeyValuePair<Bone, Transform> item in boneTable)
			{
				Bone key = item.Key;
				Transform value = item.Value;
				bool flag = key == startingBone;
				Bone parent = key.Parent;
				Transform transform = (flag ? ragdollRoot : boneTable[parent]);
				if (!flag)
				{
					BoneFlipEntry boneFlipEntry = boneFlipTable[parent];
					parentFlipX = boneFlipEntry.flipX;
					parentFlipY = boneFlipEntry.flipY;
				}
				bool flag2 = parentFlipX ^ (key.ScaleX < 0f);
				bool flag3 = parentFlipY ^ (key.ScaleY < 0f);
				boneFlipTable.TryGetValue(key, out var value2);
				value2.flipX = flag2;
				value2.flipY = flag3;
				boneFlipTable[key] = value2;
				bool flag4 = flag2 ^ flag3;
				bool num = parentFlipX ^ parentFlipY;
				if ((!oldRagdollBehaviour & flag) && key != skeleton.RootBone)
				{
					ragdollRoot.localPosition = new Vector3(parent.WorldX, parent.WorldY, 0f);
					ragdollRoot.localRotation = Quaternion.Euler(0f, 0f, parent.WorldRotationX - parent.ShearX);
					ragdollRoot.localScale = new Vector3(parent.WorldScaleX, parent.WorldScaleY, 1f);
				}
				Vector3 position = transform.position;
				Quaternion rotation = transform.rotation;
				parentSpaceHelper.position = position;
				parentSpaceHelper.rotation = rotation;
				parentSpaceHelper.localScale = transform.lossyScale;
				if (oldRagdollBehaviour && flag && key != skeleton.RootBone)
				{
					Vector3 position2 = new Vector3(key.Parent.WorldX, key.Parent.WorldY, 0f);
					parentSpaceHelper.position = ragdollRoot.TransformPoint(position2);
					parentSpaceHelper.localRotation = Quaternion.Euler(0f, 0f, parent.WorldRotationX - parent.ShearX);
					parentSpaceHelper.localScale = new Vector3(parent.WorldScaleX, parent.WorldScaleY, 1f);
				}
				Vector3 position3 = value.position;
				Vector3 vector = parentSpaceHelper.InverseTransformDirection(value.right);
				Vector3 vector2 = parentSpaceHelper.InverseTransformPoint(position3);
				float num2 = Mathf.Atan2(vector.y, vector.x) * 57.29578f;
				if (flag4)
				{
					vector2.y *= -1f;
				}
				if (num != flag4)
				{
					vector2.y *= -1f;
				}
				if (num)
				{
					num2 *= -1f;
				}
				if (parentFlipX != flag2)
				{
					num2 += 180f;
				}
				key.X = Mathf.Lerp(key.X, vector2.x, mix);
				key.Y = Mathf.Lerp(key.Y, vector2.y, mix);
				key.Rotation = Mathf.Lerp(key.Rotation, num2, mix);
			}
		}

		private void GetStartBoneParentFlipState(out bool parentFlipX, out bool parentFlipY)
		{
			parentFlipX = skeleton.ScaleX < 0f;
			parentFlipY = skeleton.ScaleY < 0f;
			for (Bone bone = ((StartingBone == null) ? null : StartingBone.Parent); bone != null; bone = bone.Parent)
			{
				parentFlipX ^= bone.ScaleX < 0f;
				parentFlipY ^= bone.ScaleY < 0f;
			}
		}

		private static List<Collider2D> AttachBoundingBoxRagdollColliders(Bone b, GameObject go, Skeleton skeleton, float gravityScale)
		{
			List<Collider2D> list = new List<Collider2D>();
			Skin skin = skeleton.Skin ?? skeleton.Data.DefaultSkin;
			List<Skin.SkinEntry> list2 = new List<Skin.SkinEntry>();
			foreach (Slot slot in skeleton.Slots)
			{
				if (slot.Bone != b)
				{
					continue;
				}
				skin.GetAttachments(skeleton.Slots.IndexOf(slot), list2);
				bool flag = false;
				foreach (Skin.SkinEntry item2 in list2)
				{
					if (item2.Attachment is BoundingBoxAttachment box && item2.Name.ToLower().Contains("ragdoll"))
					{
						flag = true;
						PolygonCollider2D item = SkeletonUtility.AddBoundingBoxAsComponent(box, slot, go, isTrigger: false);
						list.Add(item);
					}
				}
				if (flag)
				{
					SkeletonUtility.AddBoneRigidbody2D(go, isKinematic: false, gravityScale);
				}
			}
			return list;
		}

		private static Vector3 FlipScale(bool flipX, bool flipY)
		{
			return new Vector3(flipX ? (-1f) : 1f, flipY ? (-1f) : 1f, 1f);
		}
	}
}
