using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Spine.Unity
{
	[ExecuteAlways]
	[RequireComponent(typeof(CanvasRenderer), typeof(RectTransform))]
	[DisallowMultipleComponent]
	[AddComponentMenu("Spine/SkeletonGraphic (Unity UI Canvas)")]
	[HelpURL("http://esotericsoftware.com/spine-unity#SkeletonGraphic-Component")]
	public class SkeletonGraphic : MaskableGraphic, ISkeletonComponent, ISpineComponent, IAnimationStateComponent, ISkeletonAnimation, IHasSkeletonDataAsset
	{
		public enum LayoutMode
		{
			None = 0,
			WidthControlsHeight = 1,
			HeightControlsWidth = 2,
			FitInParent = 3,
			EnvelopeParent = 4
		}

		public delegate void MeshAssignmentDelegateSingle(Mesh mesh, Material graphicMaterial, Texture texture);

		public delegate void MeshAssignmentDelegateMultiple(int meshCount, Mesh[] meshes, Material[] graphicMaterials, Texture[] textures);

		public delegate void SkeletonRendererDelegate(SkeletonGraphic skeletonGraphic);

		public delegate void InstructionDelegate(SkeletonRendererInstruction instruction);

		public SkeletonDataAsset skeletonDataAsset;

		public Material additiveMaterial;

		public Material multiplyMaterial;

		public Material screenMaterial;

		[FormerlySerializedAs("m_Color")]
		[SerializeField]
		protected Color m_SkeletonColor = Color.white;

		[SpineSkin("", "skeletonDataAsset", false, false, true, false)]
		public string initialSkinName;

		public bool initialFlipX;

		public bool initialFlipY;

		[SpineAnimation("", "skeletonDataAsset", true, false, false)]
		public string startingAnimation;

		public bool startingLoop;

		public float timeScale = 1f;

		public bool freeze;

		protected float meshScale = 1f;

		protected Vector2 meshOffset = Vector2.zero;

		public LayoutMode layoutScaleMode;

		[SerializeField]
		protected Vector2 referenceSize = Vector2.one;

		[SerializeField]
		protected Vector2 pivotOffset = Vector2.zero;

		[SerializeField]
		protected float referenceScale = 1f;

		[SerializeField]
		protected float layoutScale = 1f;

		protected const bool EditReferenceRect = false;

		protected UpdateMode updateMode = UpdateMode.FullUpdate;

		public UpdateMode updateWhenInvisible = UpdateMode.FullUpdate;

		public bool allowMultipleCanvasRenderers;

		public List<CanvasRenderer> canvasRenderers = new List<CanvasRenderer>();

		protected List<SkeletonSubmeshGraphic> submeshGraphics = new List<SkeletonSubmeshGraphic>();

		protected int usedRenderersCount;

		public const string SeparatorPartGameObjectName = "Part";

		[SerializeField]
		[SpineSlot("", "", false, true, false)]
		protected string[] separatorSlotNames = new string[0];

		[NonSerialized]
		public readonly List<Slot> separatorSlots = new List<Slot>();

		public bool enableSeparatorSlots;

		[SerializeField]
		protected List<Transform> separatorParts = new List<Transform>();

		public bool updateSeparatorPartLocation = true;

		public bool updateSeparatorPartScale;

		private bool wasUpdatedAfterInit = true;

		private Texture baseTexture;

		public bool disableMeshAssignmentOnOverride = true;

		[NonSerialized]
		private readonly Dictionary<Texture, Texture> customTextureOverride = new Dictionary<Texture, Texture>();

		[NonSerialized]
		private readonly Dictionary<Texture, Material> customMaterialOverride = new Dictionary<Texture, Material>();

		private Texture overrideTexture;

		protected Skeleton skeleton;

		protected AnimationState state;

		[SerializeField]
		protected Vector2 physicsPositionInheritanceFactor = Vector2.one;

		[SerializeField]
		protected float physicsRotationInheritanceFactor = 1f;

		[SerializeField]
		protected Transform physicsMovementRelativeTo;

		protected Vector2 lastPosition;

		protected float lastRotation;

		[SerializeField]
		protected MeshGenerator meshGenerator = new MeshGenerator();

		private DoubleBuffered<MeshRendererBuffers.SmartMesh> meshBuffers;

		private SkeletonRendererInstruction currentInstructions = new SkeletonRendererInstruction();

		private readonly ExposedList<Mesh> meshes = new ExposedList<Mesh>();

		private readonly ExposedList<Material> usedMaterials = new ExposedList<Material>();

		private readonly ExposedList<Texture> usedTextures = new ExposedList<Texture>();

		[SerializeField]
		protected UpdateTiming updateTiming = UpdateTiming.InUpdate;

		[SerializeField]
		protected bool unscaledTime;

		public SkeletonDataAsset SkeletonDataAsset => skeletonDataAsset;

		public override Color color
		{
			get
			{
				return m_SkeletonColor;
			}
			set
			{
				m_SkeletonColor = value;
			}
		}

		public float MeshScale => meshScale;

		public Vector2 MeshOffset => meshOffset;

		public UpdateMode UpdateMode
		{
			get
			{
				return updateMode;
			}
			set
			{
				updateMode = value;
			}
		}

		public List<Transform> SeparatorParts => separatorParts;

		public Dictionary<Texture, Texture> CustomTextureOverride => customTextureOverride;

		public Dictionary<Texture, Material> CustomMaterialOverride => customMaterialOverride;

		public Texture OverrideTexture
		{
			get
			{
				return overrideTexture;
			}
			set
			{
				overrideTexture = value;
				base.canvasRenderer.SetTexture(mainTexture);
			}
		}

		public override Texture mainTexture
		{
			get
			{
				if (overrideTexture != null)
				{
					return overrideTexture;
				}
				return baseTexture;
			}
		}

		public Skeleton Skeleton
		{
			get
			{
				Initialize(overwrite: false);
				return skeleton;
			}
			set
			{
				skeleton = value;
			}
		}

		public SkeletonData SkeletonData
		{
			get
			{
				Initialize(overwrite: false);
				if (skeleton != null)
				{
					return skeleton.Data;
				}
				return null;
			}
		}

		public bool IsValid => skeleton != null;

		public AnimationState AnimationState
		{
			get
			{
				Initialize(overwrite: false);
				return state;
			}
		}

		public Vector2 PhysicsPositionInheritanceFactor
		{
			get
			{
				return physicsPositionInheritanceFactor;
			}
			set
			{
				if (physicsPositionInheritanceFactor == Vector2.zero && value != Vector2.zero)
				{
					ResetLastPosition();
				}
				physicsPositionInheritanceFactor = value;
			}
		}

		public float PhysicsRotationInheritanceFactor
		{
			get
			{
				return physicsRotationInheritanceFactor;
			}
			set
			{
				if (physicsRotationInheritanceFactor == 0f && value != 0f)
				{
					ResetLastRotation();
				}
				physicsRotationInheritanceFactor = value;
			}
		}

		public Transform PhysicsMovementRelativeTo
		{
			get
			{
				return physicsMovementRelativeTo;
			}
			set
			{
				physicsMovementRelativeTo = value;
				if (physicsPositionInheritanceFactor != Vector2.zero)
				{
					ResetLastPosition();
				}
				if (physicsRotationInheritanceFactor != 0f)
				{
					ResetLastRotation();
				}
			}
		}

		public MeshGenerator MeshGenerator => meshGenerator;

		public SkeletonClipping SkeletonClipping => meshGenerator.SkeletonClipping;

		public ExposedList<Mesh> MeshesMultipleCanvasRenderers => meshes;

		public ExposedList<Material> MaterialsMultipleCanvasRenderers => usedMaterials;

		public ExposedList<Texture> TexturesMultipleCanvasRenderers => usedTextures;

		public UpdateTiming UpdateTiming
		{
			get
			{
				return updateTiming;
			}
			set
			{
				updateTiming = value;
			}
		}

		public bool UnscaledTime
		{
			get
			{
				return unscaledTime;
			}
			set
			{
				unscaledTime = value;
			}
		}

		private event MeshAssignmentDelegateSingle assignMeshOverrideSingle;

		private event MeshAssignmentDelegateMultiple assignMeshOverrideMultiple;

		public event MeshAssignmentDelegateSingle AssignMeshOverrideSingleRenderer
		{
			add
			{
				assignMeshOverrideSingle += value;
				if (disableMeshAssignmentOnOverride && assignMeshOverrideSingle != null)
				{
					Initialize(overwrite: false);
				}
			}
			remove
			{
				assignMeshOverrideSingle -= value;
				if (disableMeshAssignmentOnOverride && assignMeshOverrideSingle == null)
				{
					Initialize(overwrite: false);
				}
			}
		}

		public event MeshAssignmentDelegateMultiple AssignMeshOverrideMultipleRenderers
		{
			add
			{
				assignMeshOverrideMultiple += value;
				if (disableMeshAssignmentOnOverride && assignMeshOverrideMultiple != null)
				{
					Initialize(overwrite: false);
				}
			}
			remove
			{
				assignMeshOverrideMultiple -= value;
				if (disableMeshAssignmentOnOverride && assignMeshOverrideMultiple == null)
				{
					Initialize(overwrite: false);
				}
			}
		}

		public event SkeletonRendererDelegate OnRebuild;

		public event InstructionDelegate OnInstructionsPrepared;

		public event SkeletonRendererDelegate OnMeshAndMaterialsUpdated;

		public event ISkeletonAnimationDelegate OnAnimationRebuild;

		public event UpdateBonesDelegate BeforeApply;

		public event UpdateBonesDelegate UpdateLocal;

		public event UpdateBonesDelegate UpdateWorld;

		public event UpdateBonesDelegate UpdateComplete;

		public event MeshGeneratorDelegate OnPostProcessVertices;

		public static SkeletonGraphic NewSkeletonGraphicGameObject(SkeletonDataAsset skeletonDataAsset, Transform parent, Material material)
		{
			SkeletonGraphic skeletonGraphic = AddSkeletonGraphicComponent(new GameObject("New Spine GameObject"), skeletonDataAsset, material);
			if (parent != null)
			{
				skeletonGraphic.transform.SetParent(parent, worldPositionStays: false);
			}
			return skeletonGraphic;
		}

		public static SkeletonGraphic AddSkeletonGraphicComponent(GameObject gameObject, SkeletonDataAsset skeletonDataAsset, Material material)
		{
			SkeletonGraphic skeletonGraphic = gameObject.AddComponent<SkeletonGraphic>();
			if (skeletonDataAsset != null)
			{
				skeletonGraphic.material = material;
				skeletonGraphic.skeletonDataAsset = skeletonDataAsset;
				skeletonGraphic.Initialize(overwrite: false);
			}
			CanvasRenderer component = gameObject.GetComponent<CanvasRenderer>();
			if ((bool)component)
			{
				component.cullTransparentMesh = false;
			}
			return skeletonGraphic;
		}

		protected override void Awake()
		{
			base.Awake();
			base.onCullStateChanged.AddListener(OnCullStateChanged);
			SyncSubmeshGraphicsWithCanvasRenderers();
			if (!IsValid)
			{
				Initialize(overwrite: false);
				if (IsValid)
				{
					Rebuild(CanvasUpdate.PreRender);
				}
			}
		}

		protected override void OnDestroy()
		{
			Clear();
			base.OnDestroy();
		}

		public override void Rebuild(CanvasUpdate update)
		{
			base.Rebuild(update);
			if (IsValid && !base.canvasRenderer.cull)
			{
				if (update == CanvasUpdate.PreRender)
				{
					PrepareInstructionsAndRenderers(isInRebuild: true);
					UpdateMeshToInstructions();
				}
				if (allowMultipleCanvasRenderers)
				{
					base.canvasRenderer.Clear();
				}
			}
		}

		protected override void OnDisable()
		{
			base.OnDisable();
			foreach (CanvasRenderer canvasRenderer in canvasRenderers)
			{
				canvasRenderer.Clear();
			}
		}

		public virtual void Update()
		{
			if (!freeze && updateTiming == UpdateTiming.InUpdate)
			{
				Update(unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
			}
		}

		protected virtual void FixedUpdate()
		{
			if (!freeze && updateTiming == UpdateTiming.InFixedUpdate)
			{
				Update(unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
			}
		}

		public virtual void Update(float deltaTime)
		{
			if (!IsValid)
			{
				return;
			}
			wasUpdatedAfterInit = true;
			if (updateMode >= UpdateMode.OnlyAnimationStatus)
			{
				UpdateAnimationStatus(deltaTime);
				if (updateMode != UpdateMode.OnlyAnimationStatus)
				{
					ApplyAnimation();
				}
			}
		}

		protected void SyncSubmeshGraphicsWithCanvasRenderers()
		{
			submeshGraphics.Clear();
			foreach (CanvasRenderer canvasRenderer in canvasRenderers)
			{
				SkeletonSubmeshGraphic skeletonSubmeshGraphic = canvasRenderer.GetComponent<SkeletonSubmeshGraphic>();
				if (skeletonSubmeshGraphic == null)
				{
					skeletonSubmeshGraphic = canvasRenderer.gameObject.AddComponent<SkeletonSubmeshGraphic>();
					skeletonSubmeshGraphic.maskable = base.maskable;
					skeletonSubmeshGraphic.raycastTarget = false;
				}
				submeshGraphics.Add(skeletonSubmeshGraphic);
			}
		}

		protected void UpdateAnimationStatus(float deltaTime)
		{
			deltaTime *= timeScale;
			state.Update(deltaTime);
			skeleton.Update(deltaTime);
			ApplyTransformMovementToPhysics();
			if (updateMode == UpdateMode.OnlyAnimationStatus)
			{
				state.ApplyEventTimelinesOnly(skeleton, issueEvents: false);
			}
		}

		public virtual void ApplyTransformMovementToPhysics()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			if (physicsPositionInheritanceFactor != Vector2.zero)
			{
				Vector2 physicsTransformPosition = GetPhysicsTransformPosition();
				Vector2 vector = (physicsTransformPosition - lastPosition) / meshScale;
				vector = base.transform.InverseTransformVector(vector);
				if (physicsMovementRelativeTo != null)
				{
					vector = physicsMovementRelativeTo.TransformVector(vector);
				}
				vector.x *= physicsPositionInheritanceFactor.x;
				vector.y *= physicsPositionInheritanceFactor.y;
				skeleton.PhysicsTranslate(vector.x, vector.y);
				lastPosition = physicsTransformPosition;
			}
			if (physicsRotationInheritanceFactor != 0f)
			{
				float physicsTransformRotation = GetPhysicsTransformRotation();
				skeleton.PhysicsRotate(0f, 0f, physicsRotationInheritanceFactor * (physicsTransformRotation - lastRotation));
				lastRotation = physicsTransformRotation;
			}
		}

		protected Vector2 GetPhysicsTransformPosition()
		{
			if (physicsMovementRelativeTo == null)
			{
				return base.transform.position;
			}
			if (physicsMovementRelativeTo == base.transform.parent)
			{
				return base.transform.localPosition;
			}
			return physicsMovementRelativeTo.InverseTransformPoint(base.transform.position);
		}

		protected float GetPhysicsTransformRotation()
		{
			if (physicsMovementRelativeTo == null)
			{
				return base.transform.rotation.eulerAngles.z;
			}
			if (physicsMovementRelativeTo == base.transform.parent)
			{
				return base.transform.localRotation.eulerAngles.z;
			}
			return (Quaternion.Inverse(physicsMovementRelativeTo.rotation) * base.transform.rotation).eulerAngles.z;
		}

		public virtual void ApplyAnimation()
		{
			if (BeforeApply != null)
			{
				BeforeApply(this);
			}
			if (updateMode != UpdateMode.OnlyEventTimelines)
			{
				state.Apply(skeleton);
			}
			else
			{
				state.ApplyEventTimelinesOnly(skeleton);
			}
			AfterAnimationApplied();
		}

		public virtual void AfterAnimationApplied()
		{
			if (UpdateLocal != null)
			{
				UpdateLocal(this);
			}
			if (UpdateWorld == null)
			{
				UpdateWorldTransform(Skeleton.Physics.Update);
			}
			else
			{
				UpdateWorldTransform(Skeleton.Physics.Pose);
				UpdateWorld(this);
				UpdateWorldTransform(Skeleton.Physics.Update);
			}
			if (UpdateComplete != null)
			{
				UpdateComplete(this);
			}
		}

		protected void UpdateWorldTransform(Skeleton.Physics physics)
		{
			skeleton.UpdateWorldTransform(physics);
		}

		public void LateUpdate()
		{
			if (!IsValid)
			{
				return;
			}
			if (!wasUpdatedAfterInit)
			{
				Update(0f);
			}
			if (!freeze && updateMode == UpdateMode.FullUpdate)
			{
				if (updateTiming == UpdateTiming.InLateUpdate)
				{
					Update(unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
				}
				UpdateMesh();
			}
		}

		protected void OnCullStateChanged(bool culled)
		{
			if (culled)
			{
				OnBecameInvisible();
			}
			else
			{
				OnBecameVisible();
			}
		}

		public void OnBecameVisible()
		{
			updateMode = UpdateMode.FullUpdate;
		}

		public void OnBecameInvisible()
		{
			updateMode = updateWhenInvisible;
		}

		public void ReapplySeparatorSlotNames()
		{
			if (!IsValid)
			{
				return;
			}
			separatorSlots.Clear();
			int i = 0;
			for (int num = separatorSlotNames.Length; i < num; i++)
			{
				string text = separatorSlotNames[i];
				if (!(text == ""))
				{
					Slot slot = skeleton.FindSlot(text);
					if (slot != null)
					{
						separatorSlots.Add(slot);
					}
				}
			}
			UpdateSeparatorPartParents();
		}

		public void ResetLastPosition()
		{
			lastPosition = GetPhysicsTransformPosition();
		}

		public void ResetLastRotation()
		{
			lastRotation = GetPhysicsTransformRotation();
		}

		public void ResetLastPositionAndRotation()
		{
			lastPosition = GetPhysicsTransformPosition();
			lastRotation = GetPhysicsTransformRotation();
		}

		public Mesh GetLastMesh()
		{
			return meshBuffers.GetCurrent().mesh;
		}

		public bool MatchRectTransformWithBounds()
		{
			if (!wasUpdatedAfterInit)
			{
				Update(0f);
			}
			UpdateMesh();
			if (!allowMultipleCanvasRenderers)
			{
				return MatchRectTransformSingleRenderer();
			}
			return MatchRectTransformMultipleRenderers();
		}

		protected bool MatchRectTransformSingleRenderer()
		{
			Mesh lastMesh = GetLastMesh();
			if (lastMesh == null)
			{
				return false;
			}
			if (lastMesh.vertexCount == 0 || lastMesh.bounds.size == Vector3.zero)
			{
				base.rectTransform.sizeDelta = new Vector2(50f, 50f);
				base.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				return false;
			}
			lastMesh.RecalculateBounds();
			SetRectTransformBounds(lastMesh.bounds);
			return true;
		}

		protected bool MatchRectTransformMultipleRenderers()
		{
			bool flag = false;
			Bounds rectTransformBounds = default;
			for (int i = 0; i < canvasRenderers.Count; i++)
			{
				if (!canvasRenderers[i].gameObject.activeSelf)
				{
					continue;
				}
				Mesh mesh = meshes.Items[i];
				if (!(mesh == null) && mesh.vertexCount != 0)
				{
					mesh.RecalculateBounds();
					Bounds bounds = mesh.bounds;
					if (flag)
					{
						rectTransformBounds.Encapsulate(bounds);
						continue;
					}
					flag = true;
					rectTransformBounds = bounds;
				}
			}
			if (!flag || rectTransformBounds.size == Vector3.zero)
			{
				base.rectTransform.sizeDelta = new Vector2(50f, 50f);
				base.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				return false;
			}
			SetRectTransformBounds(rectTransformBounds);
			return true;
		}

		private void SetRectTransformBounds(Bounds combinedBounds)
		{
			Vector3 size = combinedBounds.size;
			Vector3 center = combinedBounds.center;
			Vector2 pivot = new Vector2(0.5f - center.x / size.x, 0.5f - center.y / size.y);
			SetRectTransformSize(this, size);
			base.rectTransform.pivot = pivot;
			foreach (Transform separatorPart in separatorParts)
			{
				RectTransform component = separatorPart.GetComponent<RectTransform>();
				if ((bool)component)
				{
					SetRectTransformSize(component, size);
					component.pivot = pivot;
				}
			}
			foreach (SkeletonSubmeshGraphic submeshGraphic in submeshGraphics)
			{
				SetRectTransformSize(submeshGraphic, size);
				submeshGraphic.rectTransform.pivot = pivot;
			}
			referenceSize = size;
			referenceScale *= layoutScale;
			layoutScale = 1f;
		}

		public static void SetRectTransformSize(Graphic target, Vector2 size)
		{
			SetRectTransformSize(target.rectTransform, size);
		}

		public static void SetRectTransformSize(RectTransform targetRectTransform, Vector2 size)
		{
			Vector2 b = Vector2.zero;
			if (targetRectTransform.parent != null)
			{
				RectTransform component = targetRectTransform.parent.GetComponent<RectTransform>();
				if ((bool)component)
				{
					b = component.rect.size;
				}
			}
			Vector2 vector = Vector2.Scale(targetRectTransform.anchorMax - targetRectTransform.anchorMin, b);
			targetRectTransform.sizeDelta = size - vector;
		}

		public void Clear()
		{
			skeleton = null;
			base.canvasRenderer.Clear();
			for (int i = 0; i < canvasRenderers.Count; i++)
			{
				canvasRenderers[i].Clear();
			}
			DestroyMeshes();
			usedMaterials.Clear();
			usedTextures.Clear();
			DisposeMeshBuffers();
		}

		public void TrimRenderers()
		{
			List<CanvasRenderer> list = new List<CanvasRenderer>();
			foreach (CanvasRenderer canvasRenderer in canvasRenderers)
			{
				if (canvasRenderer.gameObject.activeSelf)
				{
					list.Add(canvasRenderer);
				}
				else if (Application.isEditor && !Application.isPlaying)
				{
					UnityEngine.Object.DestroyImmediate(canvasRenderer.gameObject);
				}
				else
				{
					UnityEngine.Object.Destroy(canvasRenderer.gameObject);
				}
			}
			canvasRenderers = list;
			SyncSubmeshGraphicsWithCanvasRenderers();
		}

		public void Initialize(bool overwrite)
		{
			if ((IsValid && !overwrite) || skeletonDataAsset == null)
			{
				return;
			}
			SkeletonData skeletonData = skeletonDataAsset.GetSkeletonData(quiet: false);
			if (skeletonData == null || skeletonDataAsset.atlasAssets.Length == 0 || skeletonDataAsset.atlasAssets[0].MaterialCount <= 0)
			{
				return;
			}
			skeleton = new Skeleton(skeletonData)
			{
				ScaleX = ((!initialFlipX) ? 1 : (-1)),
				ScaleY = ((!initialFlipY) ? 1 : (-1))
			};
			InitMeshBuffers();
			baseTexture = skeletonDataAsset.atlasAssets[0].PrimaryMaterial.mainTexture;
			base.canvasRenderer.SetTexture(mainTexture);
			ResetLastPositionAndRotation();
			if (!string.IsNullOrEmpty(initialSkinName))
			{
				skeleton.SetSkin(initialSkinName);
			}
			separatorSlots.Clear();
			for (int i = 0; i < separatorSlotNames.Length; i++)
			{
				separatorSlots.Add(skeleton.FindSlot(separatorSlotNames[i]));
			}
			if (OnRebuild != null)
			{
				OnRebuild(this);
			}
			wasUpdatedAfterInit = false;
			state = new AnimationState(skeletonDataAsset.GetAnimationStateData());
			if (state == null)
			{
				Clear();
				return;
			}
			if (!string.IsNullOrEmpty(startingAnimation))
			{
				Animation animation = skeletonDataAsset.GetSkeletonData(quiet: false).FindAnimation(startingAnimation);
				if (animation != null)
				{
					state.SetAnimation(0, animation, startingLoop);
				}
			}
			if (OnAnimationRebuild != null)
			{
				OnAnimationRebuild(this);
			}
		}

		public void PrepareInstructionsAndRenderers(bool isInRebuild = false)
		{
			if (!allowMultipleCanvasRenderers)
			{
				MeshGenerator.GenerateSingleSubmeshInstruction(currentInstructions, skeleton, null);
				if (canvasRenderers.Count > 0)
				{
					DisableUnusedCanvasRenderers(0, isInRebuild);
				}
				usedRenderersCount = 0;
			}
			else
			{
				MeshGenerator.GenerateSkeletonRendererInstruction(currentInstructions, skeleton, null, enableSeparatorSlots ? separatorSlots : null, enableSeparatorSlots && separatorSlots.Count > 0);
				int count = currentInstructions.submeshInstructions.Count;
				EnsureCanvasRendererCount(count);
				EnsureMeshesCount(count);
				EnsureUsedTexturesAndMaterialsCount(count);
				EnsureSeparatorPartCount();
				PrepareRendererGameObjects(currentInstructions, isInRebuild);
			}
			if (OnInstructionsPrepared != null)
			{
				OnInstructionsPrepared(currentInstructions);
			}
		}

		public void UpdateMesh()
		{
			PrepareInstructionsAndRenderers();
			UpdateMeshToInstructions();
		}

		public void UpdateMeshToInstructions()
		{
			if (IsValid && currentInstructions.rawVertexCount >= 0)
			{
				skeleton.SetColor(color);
				if (!allowMultipleCanvasRenderers)
				{
					UpdateMeshSingleCanvasRenderer(currentInstructions);
				}
				else
				{
					UpdateMaterialsMultipleCanvasRenderers(currentInstructions);
					UpdateMeshMultipleCanvasRenderers(currentInstructions);
				}
				if (OnMeshAndMaterialsUpdated != null)
				{
					OnMeshAndMaterialsUpdated(this);
				}
			}
		}

		public bool HasMultipleSubmeshInstructions()
		{
			if (!IsValid)
			{
				return false;
			}
			return MeshGenerator.RequiresMultipleSubmeshesByDrawOrder(skeleton);
		}

		protected void InitMeshBuffers()
		{
			if (meshBuffers != null)
			{
				meshBuffers.GetNext().Clear();
				meshBuffers.GetNext().Clear();
			}
			else
			{
				meshBuffers = new DoubleBuffered<MeshRendererBuffers.SmartMesh>();
			}
		}

		protected void DisposeMeshBuffers()
		{
			if (meshBuffers != null)
			{
				meshBuffers.GetNext().Dispose();
				meshBuffers.GetNext().Dispose();
				meshBuffers = null;
			}
		}

		protected void UpdateMeshSingleCanvasRenderer(SkeletonRendererInstruction currentInstructions)
		{
			MeshRendererBuffers.SmartMesh next = meshBuffers.GetNext();
			bool flag = SkeletonRendererInstruction.GeometryNotEqual(currentInstructions, next.instructionUsed);
			meshGenerator.Begin();
			if (currentInstructions.hasActiveClipping && currentInstructions.submeshInstructions.Count > 0)
			{
				meshGenerator.AddSubmesh(currentInstructions.submeshInstructions.Items[0], flag);
			}
			else
			{
				meshGenerator.BuildMeshWithArrays(currentInstructions, flag);
			}
			meshScale = ((base.canvas == null) ? 100f : base.canvas.referencePixelsPerUnit);
			if (layoutScaleMode != LayoutMode.None)
			{
				meshScale *= referenceScale;
				layoutScale = GetLayoutScale(layoutScaleMode);
				meshScale *= layoutScale;
				meshOffset = pivotOffset * layoutScale;
			}
			else
			{
				meshOffset = pivotOffset;
			}
			if (meshOffset == Vector2.zero)
			{
				meshGenerator.ScaleVertexData(meshScale);
			}
			else
			{
				meshGenerator.ScaleAndOffsetVertexData(meshScale, meshOffset);
			}
			if (OnPostProcessVertices != null)
			{
				OnPostProcessVertices(meshGenerator.Buffers);
			}
			Mesh mesh = next.mesh;
			meshGenerator.FillVertexData(mesh);
			if (flag)
			{
				meshGenerator.FillTriangles(mesh);
			}
			meshGenerator.FillLateVertexData(mesh);
			next.instructionUsed.Set(currentInstructions);
			if (assignMeshOverrideSingle != null)
			{
				assignMeshOverrideSingle(mesh, base.canvasRenderer.GetMaterial(), mainTexture);
			}
			bool flag2 = assignMeshOverrideSingle == null || !disableMeshAssignmentOnOverride;
			if (flag2)
			{
				base.canvasRenderer.SetMesh(mesh);
			}
			else
			{
				base.canvasRenderer.SetMesh(null);
			}
			bool flag3 = false;
			if (currentInstructions.submeshInstructions.Count > 0)
			{
				Material material = currentInstructions.submeshInstructions.Items[0].material;
				if (material != null && baseTexture != material.mainTexture)
				{
					baseTexture = material.mainTexture;
					if ((overrideTexture == null) & flag2)
					{
						flag3 = true;
					}
				}
			}
			if (Application.isPlaying)
			{
				HandleOnDemandLoading();
			}
			if (flag3)
			{
				base.canvasRenderer.SetTexture(mainTexture);
			}
		}

		protected void UpdateMaterialsMultipleCanvasRenderers(SkeletonRendererInstruction currentInstructions)
		{
			int count = currentInstructions.submeshInstructions.Count;
			bool flag = customMaterialOverride.Count == 0 && customTextureOverride.Count == 0;
			BlendModeMaterials blendModeMaterials = skeletonDataAsset.blendModeMaterials;
			bool requiresBlendModeMaterials = blendModeMaterials.RequiresBlendModeMaterials;
			bool pmaVertexColors = meshGenerator.settings.pmaVertexColors;
			Material[] items = usedMaterials.Items;
			Texture[] items2 = usedTextures.Items;
			for (int i = 0; i < count; i++)
			{
				Material material = currentInstructions.submeshInstructions.Items[i].material;
				if (flag)
				{
					if (material == null)
					{
						items[i] = null;
						items2[i] = null;
						continue;
					}
					items2[i] = material.mainTexture;
					if (!requiresBlendModeMaterials)
					{
						items[i] = materialForRendering;
						continue;
					}
					BlendMode blendMode = blendModeMaterials.BlendModeForMaterial(material);
					Material baseMaterial = materialForRendering;
					if (blendMode == BlendMode.Additive && !pmaVertexColors && (bool)additiveMaterial)
					{
						baseMaterial = additiveMaterial;
					}
					else if (blendMode == BlendMode.Multiply && (bool)multiplyMaterial)
					{
						baseMaterial = multiplyMaterial;
					}
					else if (blendMode == BlendMode.Screen && (bool)screenMaterial)
					{
						baseMaterial = screenMaterial;
					}
					items[i] = submeshGraphics[i].GetModifiedMaterial(baseMaterial);
				}
				else
				{
					Texture texture = material.mainTexture;
					if (!customMaterialOverride.TryGetValue(texture, out var value))
					{
						value = this.material;
					}
					if (!customTextureOverride.TryGetValue(texture, out var value2))
					{
						value2 = texture;
					}
					items[i] = submeshGraphics[i].GetModifiedMaterial(value);
					items2[i] = value2;
				}
			}
		}

		protected void UpdateMeshMultipleCanvasRenderers(SkeletonRendererInstruction currentInstructions)
		{
			meshScale = ((base.canvas == null) ? 100f : base.canvas.referencePixelsPerUnit);
			if (layoutScaleMode != LayoutMode.None)
			{
				meshScale *= referenceScale;
				layoutScale = GetLayoutScale(layoutScaleMode);
				meshScale *= layoutScale;
				meshOffset = pivotOffset * layoutScale;
			}
			else
			{
				meshOffset = pivotOffset;
			}
			int count = currentInstructions.submeshInstructions.Count;
			Mesh[] items = meshes.Items;
			bool flag = customMaterialOverride.Count == 0 && customTextureOverride.Count == 0;
			BlendModeMaterials blendModeMaterials = skeletonDataAsset.blendModeMaterials;
			bool requiresBlendModeMaterials = blendModeMaterials.RequiresBlendModeMaterials;
			bool cullTransparentMesh = base.canvasRenderer.cullTransparentMesh;
			bool pmaVertexColors = meshGenerator.settings.pmaVertexColors;
			Material[] items2 = usedMaterials.Items;
			Texture[] items3 = usedTextures.Items;
			for (int i = 0; i < count; i++)
			{
				SubmeshInstruction instruction = currentInstructions.submeshInstructions.Items[i];
				meshGenerator.Begin();
				meshGenerator.AddSubmesh(instruction);
				Mesh mesh = items[i];
				if (meshOffset == Vector2.zero)
				{
					meshGenerator.ScaleVertexData(meshScale);
				}
				else
				{
					meshGenerator.ScaleAndOffsetVertexData(meshScale, meshOffset);
				}
				if (OnPostProcessVertices != null)
				{
					OnPostProcessVertices(meshGenerator.Buffers);
				}
				meshGenerator.FillVertexData(mesh);
				meshGenerator.FillTriangles(mesh);
				meshGenerator.FillLateVertexData(mesh);
				CanvasRenderer canvasRenderer = canvasRenderers[i];
				if (assignMeshOverrideSingle == null || !disableMeshAssignmentOnOverride)
				{
					canvasRenderer.SetMesh(mesh);
				}
				else
				{
					canvasRenderer.SetMesh(null);
				}
				_ = submeshGraphics[i];
				if (flag & requiresBlendModeMaterials)
				{
					bool flag2 = true;
					BlendMode blendMode = blendModeMaterials.BlendModeForMaterial(items2[i]);
					if ((blendMode == BlendMode.Normal && instruction.hasPMAAdditiveSlot) || ((blendMode == BlendMode.Additive) & pmaVertexColors))
					{
						flag2 = false;
					}
					canvasRenderer.cullTransparentMesh = flag2 && cullTransparentMesh;
				}
				canvasRenderer.materialCount = 1;
			}
			if (Application.isPlaying)
			{
				HandleOnDemandLoading();
			}
			if (assignMeshOverrideSingle == null || !disableMeshAssignmentOnOverride)
			{
				for (int j = 0; j < count; j++)
				{
					canvasRenderers[j].SetMaterial(items2[j], items3[j]);
				}
			}
			if (assignMeshOverrideMultiple != null)
			{
				assignMeshOverrideMultiple(count, items, items2, items3);
			}
		}

		private void HandleOnDemandLoading()
		{
			AtlasAssetBase[] atlasAssets = skeletonDataAsset.atlasAssets;
			foreach (AtlasAssetBase atlasAssetBase in atlasAssets)
			{
				if (atlasAssetBase.TextureLoadingMode == AtlasAssetBase.LoadingMode.Normal)
				{
					continue;
				}
				atlasAssetBase.BeginCustomTextureLoading();
				if (!allowMultipleCanvasRenderers)
				{
					Texture replacementTexture = null;
					atlasAssetBase.RequireTextureLoaded(mainTexture, ref replacementTexture, null);
					if ((bool)replacementTexture)
					{
						baseTexture = replacementTexture;
					}
				}
				else
				{
					Texture[] items = usedTextures.Items;
					int j = 0;
					for (int count = usedTextures.Count; j < count; j++)
					{
						Texture replacementTexture2 = null;
						atlasAssetBase.RequireTextureLoaded(items[j], ref replacementTexture2, null);
						if ((bool)replacementTexture2)
						{
							usedTextures.Items[j] = replacementTexture2;
						}
					}
				}
				atlasAssetBase.EndCustomTextureLoading();
			}
		}

		protected void EnsureCanvasRendererCount(int targetCount)
		{
			for (int i = canvasRenderers.Count; i < targetCount; i++)
			{
				GameObject obj = new GameObject($"Renderer{i}", typeof(RectTransform));
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.localPosition = Vector3.zero;
				CanvasRenderer item = obj.AddComponent<CanvasRenderer>();
				canvasRenderers.Add(item);
				SkeletonSubmeshGraphic skeletonSubmeshGraphic = obj.AddComponent<SkeletonSubmeshGraphic>();
				skeletonSubmeshGraphic.maskable = base.maskable;
				skeletonSubmeshGraphic.raycastTarget = false;
				skeletonSubmeshGraphic.rectTransform.pivot = base.rectTransform.pivot;
				skeletonSubmeshGraphic.rectTransform.anchorMin = Vector2.zero;
				skeletonSubmeshGraphic.rectTransform.anchorMax = Vector2.one;
				skeletonSubmeshGraphic.rectTransform.sizeDelta = Vector2.zero;
				submeshGraphics.Add(skeletonSubmeshGraphic);
			}
		}

		protected void PrepareRendererGameObjects(SkeletonRendererInstruction currentInstructions, bool isInRebuild = false)
		{
			int count = currentInstructions.submeshInstructions.Count;
			DisableUnusedCanvasRenderers(count, isInRebuild);
			Transform transform = ((separatorParts.Count == 0) ? base.transform : separatorParts[0]);
			if (updateSeparatorPartLocation)
			{
				for (int i = 0; i < separatorParts.Count; i++)
				{
					Transform transform2 = separatorParts[i];
					if (!(transform2 == null))
					{
						transform2.position = base.transform.position;
						transform2.rotation = base.transform.rotation;
					}
				}
			}
			if (updateSeparatorPartScale)
			{
				Vector3 lossyScale = base.transform.lossyScale;
				for (int j = 0; j < separatorParts.Count; j++)
				{
					Transform transform3 = separatorParts[j];
					if (!(transform3 == null))
					{
						Transform parent = transform3.parent;
						Vector3 vector = ((parent == null) ? Vector3.one : parent.lossyScale);
						transform3.localScale = new Vector3((vector.x == 0f) ? 1f : (lossyScale.x / vector.x), (vector.y == 0f) ? 1f : (lossyScale.y / vector.y), (vector.z == 0f) ? 1f : (lossyScale.z / vector.z));
					}
				}
			}
			int num = 0;
			int num2 = 0;
			for (int k = 0; k < count; k++)
			{
				CanvasRenderer canvasRenderer = canvasRenderers[k];
				if (canvasRenderer != null)
				{
					if (k >= usedRenderersCount)
					{
						canvasRenderer.gameObject.SetActive(value: true);
					}
					if (canvasRenderer.transform.parent != transform.transform && !isInRebuild)
					{
						canvasRenderer.transform.SetParent(transform.transform, worldPositionStays: false);
					}
					canvasRenderer.transform.SetSiblingIndex(num2++);
				}
				SkeletonSubmeshGraphic skeletonSubmeshGraphic = submeshGraphics[k];
				if (skeletonSubmeshGraphic != null)
				{
					RectTransform obj = skeletonSubmeshGraphic.rectTransform;
					obj.localPosition = Vector3.zero;
					obj.pivot = base.rectTransform.pivot;
					obj.anchorMin = Vector2.zero;
					obj.anchorMax = Vector2.one;
					obj.sizeDelta = Vector2.zero;
				}
				if (currentInstructions.submeshInstructions.Items[k].forceSeparate)
				{
					num2 = 0;
					transform = separatorParts[++num];
				}
			}
			usedRenderersCount = count;
		}

		protected void DisableUnusedCanvasRenderers(int usedCount, bool isInRebuild = false)
		{
			for (int i = usedCount; i < canvasRenderers.Count; i++)
			{
				canvasRenderers[i].Clear();
				if (!isInRebuild)
				{
					canvasRenderers[i].gameObject.SetActive(value: false);
				}
			}
		}

		protected void EnsureMeshesCount(int targetCount)
		{
			int count = meshes.Count;
			meshes.EnsureCapacity(targetCount);
			for (int i = count; i < targetCount; i++)
			{
				meshes.Add(SpineMesh.NewSkeletonMesh());
			}
		}

		protected void EnsureUsedTexturesAndMaterialsCount(int targetCount)
		{
			int count = usedMaterials.Count;
			usedMaterials.EnsureCapacity(targetCount);
			usedTextures.EnsureCapacity(targetCount);
			for (int i = count; i < targetCount; i++)
			{
				usedMaterials.Add(null);
				usedTextures.Add(null);
			}
		}

		protected void DestroyMeshes()
		{
			foreach (Mesh mesh in meshes)
			{
				UnityEngine.Object.Destroy(mesh);
			}
			meshes.Clear();
		}

		protected void EnsureSeparatorPartCount()
		{
			int num = separatorSlots.Count + 1;
			if (num != 1)
			{
				for (int i = separatorParts.Count; i < num; i++)
				{
					GameObject gameObject = new GameObject(string.Format("{0}[{1}]", "Part", i), typeof(RectTransform));
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
					RectTransform component = gameObject.transform.GetComponent<RectTransform>();
					component.localPosition = Vector3.zero;
					component.pivot = base.rectTransform.pivot;
					component.anchorMin = Vector2.zero;
					component.anchorMax = Vector2.one;
					component.sizeDelta = Vector2.zero;
					separatorParts.Add(gameObject.transform);
				}
			}
		}

		protected void UpdateSeparatorPartParents()
		{
			int num = separatorSlots.Count + 1;
			if (num == 1)
			{
				num = 0;
				for (int i = 0; i < canvasRenderers.Count; i++)
				{
					CanvasRenderer canvasRenderer = canvasRenderers[i];
					if (canvasRenderer.transform.parent.name.Contains("Part"))
					{
						canvasRenderer.transform.SetParent(base.transform, worldPositionStays: false);
						canvasRenderer.transform.localPosition = Vector3.zero;
					}
				}
			}
			for (int j = 0; j < separatorParts.Count; j++)
			{
				bool active = j < num;
				separatorParts[j].gameObject.SetActive(active);
			}
		}

		public void SetScaledPivotOffset(Vector2 pivotOffsetScaled)
		{
			pivotOffset = pivotOffsetScaled / GetLayoutScale(layoutScaleMode);
		}

		protected float GetLayoutScale(LayoutMode mode)
		{
			Vector2 currentRectSize = GetCurrentRectSize();
			mode = GetEffectiveLayoutMode(mode);
			return mode switch
			{
				LayoutMode.WidthControlsHeight => currentRectSize.x / referenceSize.x, 
				LayoutMode.HeightControlsWidth => currentRectSize.y / referenceSize.y, 
				_ => 1f, 
			};
		}

		protected LayoutMode GetEffectiveLayoutMode(LayoutMode mode)
		{
			Vector2 currentRectSize = GetCurrentRectSize();
			float num = referenceSize.x / referenceSize.y;
			float num2 = currentRectSize.x / currentRectSize.y;
			switch (mode)
			{
			case LayoutMode.FitInParent:
				mode = ((!(num2 > num)) ? LayoutMode.WidthControlsHeight : LayoutMode.HeightControlsWidth);
				break;
			case LayoutMode.EnvelopeParent:
				mode = ((num2 > num) ? LayoutMode.WidthControlsHeight : LayoutMode.HeightControlsWidth);
				break;
			}
			return mode;
		}

		private Vector2 GetCurrentRectSize()
		{
			return base.rectTransform.rect.size;
		}
	}
}
