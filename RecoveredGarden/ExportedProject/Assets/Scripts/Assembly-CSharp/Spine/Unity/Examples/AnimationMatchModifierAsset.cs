using System;
using System.Collections.Generic;

namespace Spine.Unity.Examples
{
	public class AnimationMatchModifierAsset : SkeletonDataModifierAsset
	{
		public static class AnimationTools
		{
			public static void MatchAnimationTimelines(IEnumerable<Animation> animations, SkeletonData skeletonData)
			{
				if (animations == null)
				{
					return;
				}
				if (skeletonData == null)
				{
					throw new ArgumentNullException("skeletonData", "Timelines can't be matched without a SkeletonData source.");
				}
				Dictionary<string, Timeline> dictionary = new Dictionary<string, Timeline>();
				foreach (Animation animation in animations)
				{
					foreach (Timeline timeline in animation.Timelines)
					{
						if (timeline is EventTimeline)
						{
							continue;
						}
						string[] propertyIds = timeline.PropertyIds;
						foreach (string key in propertyIds)
						{
							if (!dictionary.ContainsKey(key))
							{
								dictionary.Add(key, GetFillerTimeline(timeline, skeletonData));
							}
						}
					}
				}
				List<string> list = new List<string>(dictionary.Keys);
				HashSet<string> hashSet = new HashSet<string>();
				foreach (Animation animation2 in animations)
				{
					hashSet.Clear();
					foreach (Timeline timeline2 in animation2.Timelines)
					{
						if (!(timeline2 is EventTimeline))
						{
							string[] propertyIds = timeline2.PropertyIds;
							foreach (string item in propertyIds)
							{
								hashSet.Add(item);
							}
						}
					}
					ExposedList<Timeline> timelines = animation2.Timelines;
					foreach (string item2 in list)
					{
						if (!hashSet.Contains(item2))
						{
							timelines.Add(dictionary[item2]);
						}
					}
				}
				dictionary.Clear();
				dictionary = null;
				list.Clear();
				list = null;
				hashSet.Clear();
				hashSet = null;
			}

			private static Timeline GetFillerTimeline(Timeline timeline, SkeletonData skeletonData)
			{
				if (timeline is RotateTimeline)
				{
					return GetFillerTimeline((RotateTimeline)timeline, skeletonData);
				}
				if (timeline is TranslateTimeline)
				{
					return GetFillerTimeline((TranslateTimeline)timeline, skeletonData);
				}
				if (timeline is ScaleTimeline)
				{
					return GetFillerTimeline((ScaleTimeline)timeline, skeletonData);
				}
				if (timeline is ShearTimeline)
				{
					return GetFillerTimeline((ShearTimeline)timeline, skeletonData);
				}
				if (timeline is AttachmentTimeline)
				{
					return GetFillerTimeline((AttachmentTimeline)timeline, skeletonData);
				}
				if (timeline is RGBATimeline)
				{
					return GetFillerTimeline((RGBATimeline)timeline, skeletonData);
				}
				if (timeline is RGBA2Timeline)
				{
					return GetFillerTimeline((RGBA2Timeline)timeline, skeletonData);
				}
				if (timeline is DeformTimeline)
				{
					return GetFillerTimeline((DeformTimeline)timeline, skeletonData);
				}
				if (timeline is DrawOrderTimeline)
				{
					return GetFillerTimeline((DrawOrderTimeline)timeline, skeletonData);
				}
				if (timeline is IkConstraintTimeline)
				{
					return GetFillerTimeline((IkConstraintTimeline)timeline, skeletonData);
				}
				if (timeline is TransformConstraintTimeline)
				{
					return GetFillerTimeline((TransformConstraintTimeline)timeline, skeletonData);
				}
				if (timeline is PathConstraintPositionTimeline)
				{
					return GetFillerTimeline((PathConstraintPositionTimeline)timeline, skeletonData);
				}
				if (timeline is PathConstraintSpacingTimeline)
				{
					return GetFillerTimeline((PathConstraintSpacingTimeline)timeline, skeletonData);
				}
				if (timeline is PathConstraintMixTimeline)
				{
					return GetFillerTimeline((PathConstraintMixTimeline)timeline, skeletonData);
				}
				return null;
			}

			private static RotateTimeline GetFillerTimeline(RotateTimeline timeline, SkeletonData skeletonData)
			{
				RotateTimeline rotateTimeline = new RotateTimeline(1, 0, timeline.BoneIndex);
				rotateTimeline.SetFrame(0, 0f, 0f);
				return rotateTimeline;
			}

			private static TranslateTimeline GetFillerTimeline(TranslateTimeline timeline, SkeletonData skeletonData)
			{
				TranslateTimeline translateTimeline = new TranslateTimeline(1, 0, timeline.BoneIndex);
				translateTimeline.SetFrame(0, 0f, 0f, 0f);
				return translateTimeline;
			}

			private static ScaleTimeline GetFillerTimeline(ScaleTimeline timeline, SkeletonData skeletonData)
			{
				ScaleTimeline scaleTimeline = new ScaleTimeline(1, 0, timeline.BoneIndex);
				scaleTimeline.SetFrame(0, 0f, 0f, 0f);
				return scaleTimeline;
			}

			private static ShearTimeline GetFillerTimeline(ShearTimeline timeline, SkeletonData skeletonData)
			{
				ShearTimeline shearTimeline = new ShearTimeline(1, 0, timeline.BoneIndex);
				shearTimeline.SetFrame(0, 0f, 0f, 0f);
				return shearTimeline;
			}

			private static AttachmentTimeline GetFillerTimeline(AttachmentTimeline timeline, SkeletonData skeletonData)
			{
				AttachmentTimeline attachmentTimeline = new AttachmentTimeline(1, timeline.SlotIndex);
				SlotData slotData = skeletonData.Slots.Items[attachmentTimeline.SlotIndex];
				attachmentTimeline.SetFrame(0, 0f, slotData.AttachmentName);
				return attachmentTimeline;
			}

			private static RGBATimeline GetFillerTimeline(RGBATimeline timeline, SkeletonData skeletonData)
			{
				RGBATimeline rGBATimeline = new RGBATimeline(1, 0, timeline.SlotIndex);
				SlotData slotData = skeletonData.Slots.Items[rGBATimeline.SlotIndex];
				rGBATimeline.SetFrame(0, 0f, slotData.R, slotData.G, slotData.B, slotData.A);
				return rGBATimeline;
			}

			private static RGBA2Timeline GetFillerTimeline(RGBA2Timeline timeline, SkeletonData skeletonData)
			{
				RGBA2Timeline rGBA2Timeline = new RGBA2Timeline(1, 0, timeline.SlotIndex);
				SlotData slotData = skeletonData.Slots.Items[rGBA2Timeline.SlotIndex];
				rGBA2Timeline.SetFrame(0, 0f, slotData.R, slotData.G, slotData.B, slotData.A, slotData.R2, slotData.G2, slotData.B2);
				return rGBA2Timeline;
			}

			private static DeformTimeline GetFillerTimeline(DeformTimeline timeline, SkeletonData skeletonData)
			{
				DeformTimeline deformTimeline = new DeformTimeline(1, 0, timeline.SlotIndex, timeline.Attachment);
				if (deformTimeline.Attachment.IsWeighted())
				{
					deformTimeline.SetFrame(0, 0f, new float[deformTimeline.Attachment.Vertices.Length]);
				}
				else
				{
					deformTimeline.SetFrame(0, 0f, deformTimeline.Attachment.Vertices.Clone() as float[]);
				}
				return deformTimeline;
			}

			private static DrawOrderTimeline GetFillerTimeline(DrawOrderTimeline timeline, SkeletonData skeletonData)
			{
				DrawOrderTimeline drawOrderTimeline = new DrawOrderTimeline(1);
				drawOrderTimeline.SetFrame(0, 0f, null);
				return drawOrderTimeline;
			}

			private static IkConstraintTimeline GetFillerTimeline(IkConstraintTimeline timeline, SkeletonData skeletonData)
			{
				IkConstraintTimeline ikConstraintTimeline = new IkConstraintTimeline(1, 0, timeline.IkConstraintIndex);
				IkConstraintData ikConstraintData = skeletonData.IkConstraints.Items[timeline.IkConstraintIndex];
				ikConstraintTimeline.SetFrame(0, 0f, ikConstraintData.Mix, ikConstraintData.Softness, ikConstraintData.BendDirection, ikConstraintData.Compress, ikConstraintData.Stretch);
				return ikConstraintTimeline;
			}

			private static TransformConstraintTimeline GetFillerTimeline(TransformConstraintTimeline timeline, SkeletonData skeletonData)
			{
				TransformConstraintTimeline transformConstraintTimeline = new TransformConstraintTimeline(1, 0, timeline.TransformConstraintIndex);
				TransformConstraintData transformConstraintData = skeletonData.TransformConstraints.Items[timeline.TransformConstraintIndex];
				transformConstraintTimeline.SetFrame(0, 0f, transformConstraintData.MixRotate, transformConstraintData.MixX, transformConstraintData.MixY, transformConstraintData.MixScaleX, transformConstraintData.MixScaleY, transformConstraintData.MixShearY);
				return transformConstraintTimeline;
			}

			private static PathConstraintPositionTimeline GetFillerTimeline(PathConstraintPositionTimeline timeline, SkeletonData skeletonData)
			{
				PathConstraintPositionTimeline pathConstraintPositionTimeline = new PathConstraintPositionTimeline(1, 0, timeline.PathConstraintIndex);
				PathConstraintData pathConstraintData = skeletonData.PathConstraints.Items[timeline.PathConstraintIndex];
				pathConstraintPositionTimeline.SetFrame(0, 0f, pathConstraintData.Position);
				return pathConstraintPositionTimeline;
			}

			private static PathConstraintSpacingTimeline GetFillerTimeline(PathConstraintSpacingTimeline timeline, SkeletonData skeletonData)
			{
				PathConstraintSpacingTimeline pathConstraintSpacingTimeline = new PathConstraintSpacingTimeline(1, 0, timeline.PathConstraintIndex);
				PathConstraintData pathConstraintData = skeletonData.PathConstraints.Items[timeline.PathConstraintIndex];
				pathConstraintSpacingTimeline.SetFrame(0, 0f, pathConstraintData.Spacing);
				return pathConstraintSpacingTimeline;
			}

			private static PathConstraintMixTimeline GetFillerTimeline(PathConstraintMixTimeline timeline, SkeletonData skeletonData)
			{
				PathConstraintMixTimeline pathConstraintMixTimeline = new PathConstraintMixTimeline(1, 0, timeline.PathConstraintIndex);
				PathConstraintData pathConstraintData = skeletonData.PathConstraints.Items[timeline.PathConstraintIndex];
				pathConstraintMixTimeline.SetFrame(0, 0f, pathConstraintData.RotateMix, pathConstraintData.MixX, pathConstraintData.MixY);
				return pathConstraintMixTimeline;
			}
		}

		public bool matchAllAnimations = true;

		public override void Apply(SkeletonData skeletonData)
		{
			if (matchAllAnimations)
			{
				AnimationTools.MatchAnimationTimelines(skeletonData.Animations, skeletonData);
			}
		}
	}
}
