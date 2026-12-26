using System;
using UnityEngine;

namespace Spine.Unity.AttachmentTools
{
	public static class AttachmentRegionExtensions
	{
		public static RegionAttachment ToRegionAttachment(this Sprite sprite, Material material, float rotation = 0f)
		{
			return sprite.ToRegionAttachment(material.ToSpineAtlasPage(), rotation);
		}

		public static RegionAttachment ToRegionAttachment(this Sprite sprite, AtlasPage page, float rotation = 0f)
		{
			if (sprite == null)
			{
				throw new ArgumentNullException("sprite");
			}
			if (page == null)
			{
				throw new ArgumentNullException("page");
			}
			return sprite.ToAtlasRegion(page).ToRegionAttachment(scale: 1f / sprite.pixelsPerUnit, attachmentName: sprite.name, rotation: rotation);
		}

		public static RegionAttachment ToRegionAttachmentPMAClone(this Sprite sprite, Shader shader, TextureFormat textureFormat = TextureFormat.RGBA32, bool mipmaps = false, Material materialPropertySource = null, float rotation = 0f)
		{
			if (sprite == null)
			{
				throw new ArgumentNullException("sprite");
			}
			if (shader == null)
			{
				throw new ArgumentNullException("shader");
			}
			return sprite.ToAtlasRegionPMAClone(shader, textureFormat, mipmaps, materialPropertySource).ToRegionAttachment(scale: 1f / sprite.pixelsPerUnit, attachmentName: sprite.name, rotation: rotation);
		}

		public static RegionAttachment ToRegionAttachmentPMAClone(this Sprite sprite, Material materialPropertySource, TextureFormat textureFormat = TextureFormat.RGBA32, bool mipmaps = false, float rotation = 0f)
		{
			return sprite.ToRegionAttachmentPMAClone(materialPropertySource.shader, textureFormat, mipmaps, materialPropertySource, rotation);
		}

		public static RegionAttachment ToRegionAttachment(this AtlasRegion region, string attachmentName, float scale = 0.01f, float rotation = 0f)
		{
			if (string.IsNullOrEmpty(attachmentName))
			{
				throw new ArgumentException("attachmentName can't be null or empty.", "attachmentName");
			}
			if (region == null)
			{
				throw new ArgumentNullException("region");
			}
			RegionAttachment obj = new RegionAttachment(attachmentName)
			{
				Region = region,
				Path = region.name,
				ScaleX = 1f,
				ScaleY = 1f,
				Rotation = rotation,
				R = 1f,
				G = 1f,
				B = 1f,
				A = 1f
			};
			TextureRegion region2 = obj.Region;
			AtlasRegion atlasRegion = region2 as AtlasRegion;
			float num = atlasRegion?.originalWidth ?? region2.width;
			float num2 = atlasRegion?.originalHeight ?? region2.height;
			obj.Width = num * scale;
			obj.Height = num2 * scale;
			obj.SetColor(Color.white);
			obj.UpdateRegion();
			return obj;
		}

		public static void SetScale(this RegionAttachment regionAttachment, Vector2 scale)
		{
			regionAttachment.ScaleX = scale.x;
			regionAttachment.ScaleY = scale.y;
		}

		public static void SetScale(this RegionAttachment regionAttachment, float x, float y)
		{
			regionAttachment.ScaleX = x;
			regionAttachment.ScaleY = y;
		}

		public static void SetPositionOffset(this RegionAttachment regionAttachment, Vector2 offset)
		{
			regionAttachment.X = offset.x;
			regionAttachment.Y = offset.y;
		}

		public static void SetPositionOffset(this RegionAttachment regionAttachment, float x, float y)
		{
			regionAttachment.X = x;
			regionAttachment.Y = y;
		}

		public static void SetRotation(this RegionAttachment regionAttachment, float rotation)
		{
			regionAttachment.Rotation = rotation;
		}
	}
}
