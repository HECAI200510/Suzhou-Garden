using System;
using UnityEngine;

[Serializable]
public class PhotoData
{
    private const int FullLimit = 12 * 1024 * 1024, ThumbnailLimit = 1024 * 1024;
    public string photoID;
    public string title;
    public string annotation;
    [NonSerialized] private byte[] full;
    [NonSerialized] private byte[] thumbnail;
    public float Aspect { get; private set; }

    public PhotoData(string id, string name, string description, Texture2D capture)
    {
        photoID = id;
        title = name;
        annotation = description;
        Aspect = (float)capture.width / capture.height;
        ValidateHeader();
        // Only JPEGs stay in the album. Decoded thumbnails live on the visible page.
        full = capture.EncodeToJPG(92);
        ValidateImage(full,FullLimit);
        int width = Aspect >= 1 ? 400 : Mathf.Max(1, Mathf.RoundToInt(400 * Aspect));
        int height = Mathf.Max(1, Mathf.RoundToInt(width / Aspect));
        var active = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        Texture2D small = null;
        try
        {
            Graphics.Blit(capture, rt);
            RenderTexture.active = rt;
            small = new Texture2D(width, height, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0,0,width,height),0,0,false);
            thumbnail = small.EncodeToJPG(87);
            ValidateImage(thumbnail,ThumbnailLimit);
        }
        finally
        {
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            if (small) UnityEngine.Object.Destroy(small);
        }
    }

    // Keep the exact original JPEG and the small preview. Re-encoding would
    // lose detail on each save and require all photos to be decoded at once.
    internal void Write(System.IO.BinaryWriter writer)
    {
        // Reject records the v1 reader would refuse before committing the visit.
        ValidateHeader();
        ValidateImage(full,FullLimit);
        ValidateImage(thumbnail,ThumbnailLimit);
        writer.Write(photoID);
        writer.Write(title ?? "");
        writer.Write(Aspect);
        writer.Write(full.Length);
        writer.Write(full);
        writer.Write(thumbnail.Length);
        writer.Write(thumbnail);
    }

    private void ValidateHeader()
    {
        if (!(Aspect > 0 && Aspect <= 1600) || (title != null && title.Length > 128) ||
            PhotoTarget.Technique(photoID) == "园景") throw new System.IO.InvalidDataException();
    }

    private static void ValidateImage(byte[] b,int limit)
    {
        if (b == null || b.Length < 4 || b.Length > limit || b[0] != 0xff || b[1] != 0xd8 ||
            b[b.Length-2] != 0xff || b[b.Length-1] != 0xd9) throw new System.IO.InvalidDataException();
    }

    private static byte[] ReadImage(System.IO.BinaryReader reader,int limit,bool verifyOnly)
    {
        int n = reader.ReadInt32();
        if (n < 4 || n > limit) throw new System.IO.InvalidDataException();
        // GardenJournal already hashed all bytes. Check just the JPEG markers when
        // deciding whether to rotate a backup, without loading another album.
        byte[] b;
        if (verifyOnly)
        {
            b = new byte[4];
            b[0] = reader.ReadByte();
            b[1] = reader.ReadByte();
            reader.BaseStream.Seek(n-4,System.IO.SeekOrigin.Current);
            b[2] = reader.ReadByte();
            b[3] = reader.ReadByte();
        }
        else
        {
            b = reader.ReadBytes(n);
            if (b.Length != n) throw new System.IO.InvalidDataException();
        }
        ValidateImage(b,limit);
        return verifyOnly ? null : b;
    }

    internal static void Verify(System.IO.BinaryReader reader) => new PhotoData(reader,true);

    internal PhotoData(System.IO.BinaryReader reader) : this(reader,false) { }

    private PhotoData(System.IO.BinaryReader reader,bool verifyOnly)
    {
        photoID = reader.ReadString();
        title = reader.ReadString();
        Aspect = reader.ReadSingle();
        ValidateHeader();
        if (!verifyOnly) annotation = PhotoSystem.GetAnnotationByID(photoID);
        full = ReadImage(reader,FullLimit,verifyOnly);
        thumbnail = ReadImage(reader,ThumbnailLimit,verifyOnly);
    }

    public Texture2D Decode(bool large)
    {
        var bytes = large ? full : thumbnail;
        if (bytes == null || bytes.Length == 0) return null;
        var texture = new Texture2D(2,2,TextureFormat.RGB24,false) { name = title, wrapMode = TextureWrapMode.Clamp };
        if (texture.LoadImage(bytes,true)) return texture;
        UnityEngine.Object.Destroy(texture);
        return null;
    }
}
