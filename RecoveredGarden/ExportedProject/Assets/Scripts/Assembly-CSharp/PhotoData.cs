using System;
using UnityEngine;

[Serializable]
public class PhotoData
{
    public string photoID;
    public string title;
    public string annotation;
    [NonSerialized] private byte[] full;
    [NonSerialized] private byte[] thumbnail;
    public float Aspect { get; private set; }

    // EncodeArrayToJPG is the thread-safe Unity array encoder. No Texture2D,
    // camera or scene object is accessed from this worker.
    internal PhotoData(string id, string name, string description, byte[] rgba, int width, int height)
    {
        photoID = id;
        title = name;
        annotation = description;
        Aspect = (float)width / height;
        if (rgba == null || rgba.Length != width * height * 4)
            throw new InvalidOperationException("Invalid photo readback");
        full = Encode(rgba,width,height,92);
        int w = Math.Min(width, Math.Max(1,(int)Math.Round(400f * Math.Min(1f,Aspect))));
        int h = Math.Max(1,(int)Math.Round(w / Aspect));
        // Box filter on the same readback. No second GPU copy or texture upload.
        var small = new byte[w*h*4];
        for (int y=0;y<h;y++)
        {
            int top=y*height/h, bottom=(y+1)*height/h;
            for (int x=0;x<w;x++)
            {
                int left=x*width/w, right=(x+1)*width/w;
                int r=0,g=0,b=0;
                for (int row=top;row<bottom;row++)
                    for (int p=(row*width+left)*4,end=(row*width+right)*4;p<end;p+=4)
                    {
                        r+=rgba[p];g+=rgba[p+1];b+=rgba[p+2];
                    }
                int count=(bottom-top)*(right-left), dst=(y*w+x)*4;
                small[dst]=(byte)(r/count);
                small[dst+1]=(byte)(g/count);
                small[dst+2]=(byte)(b/count);
                small[dst+3]=255;
            }
        }
        thumbnail=Encode(small,w,h,87);
    }

    private static byte[] Encode(byte[] rgba,int width,int height,int quality)
    {
        var bytes=ImageConversion.EncodeArrayToJPG(rgba,
            UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,
            (uint)width,(uint)height,0,quality);
        if (bytes == null || bytes.Length == 0) throw new InvalidOperationException("Empty photo");
        return bytes;
    }

    // Keep the exact original JPEG and the small preview. Re-encoding would
    // lose detail on each save and require all photos to be decoded at once.
    // A shallow copy freezes the mutable labels. Encoded bytes never change.
    internal PhotoData Snapshot() => (PhotoData)MemberwiseClone();

    internal void Write(System.IO.BinaryWriter writer)
    {
        writer.Write(photoID);
        writer.Write(title ?? "");
        writer.Write(Aspect);
        writer.Write(full.Length);
        writer.Write(full);
        writer.Write(thumbnail.Length);
        writer.Write(thumbnail);
    }

    private static byte[] ReadImage(System.IO.BinaryReader reader,int limit)
    {
        int n = reader.ReadInt32();
        if (n < 4 || n > limit) throw new System.IO.InvalidDataException();
        var b = reader.ReadBytes(n);
        if (b.Length != n || b[0] != 0xff || b[1] != 0xd8 || b[n-2] != 0xff || b[n-1] != 0xd9)
            throw new System.IO.InvalidDataException();
        return b;
    }

    internal PhotoData(System.IO.BinaryReader reader)
    {
        photoID = reader.ReadString();
        title = reader.ReadString();
        Aspect = reader.ReadSingle();
        if (!(Aspect > 0 && Aspect <= 1600) || title.Length > 128 || PhotoTarget.Technique(photoID) == "园景")
            throw new System.IO.InvalidDataException();
        annotation = PhotoSystem.GetAnnotationByID(photoID);
        full = ReadImage(reader, 12 * 1024 * 1024);
        thumbnail = ReadImage(reader, 1024 * 1024);
    }

    public Texture2D Decode(bool large)
    {
        var bytes = large ? full : thumbnail;
        if (bytes == null || bytes.Length == 0) return null;
        var texture = new Texture2D(2,2,TextureFormat.RGB24,false);
        bool loaded = false;
        try
        {
            texture.name = title;
            texture.wrapMode = TextureWrapMode.Clamp;
            loaded = texture.LoadImage(bytes,true);
            return loaded ? texture : null;
        }
        finally
        {
            if (!loaded) UnityEngine.Object.Destroy(texture);
        }
    }
}
