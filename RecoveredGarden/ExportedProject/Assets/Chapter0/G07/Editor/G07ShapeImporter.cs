using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Small, deterministic, single-submesh assets. No conversion in the player.
[ScriptedImporter(1, "g07shape")]
public sealed class G07ShapeImporter : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        using (var input = new BinaryReader(File.OpenRead(ctx.assetPath)))
        {
            if (input.ReadUInt32()!=0x37474d31) throw new InvalidDataException(ctx.assetPath);
            int n=input.ReadUInt16(), count=input.ReadInt32();
            if (n<3 || count<3 || count%3!=0 || input.BaseStream.Length != 10L+27L*n+count*2L)
                throw new InvalidDataException(ctx.assetPath);
            var pos=new Vector3[n]; var normal=new Vector3[n];
            var color=new Color32[n]; var uv=new Vector2[n];
            for (int i=0;i<n;i++)
            {
                pos[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                normal[i]=new Vector3(input.ReadSByte(),input.ReadSByte(),input.ReadSByte()).normalized;
                color[i]=new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),input.ReadByte());
                uv[i]=new Vector2(input.ReadSingle(),input.ReadSingle());
            }
            int[] indices=new int[count];
            for(int i=0;i<count;i++)
                if ((indices[i]=input.ReadUInt16())>=n) throw new InvalidDataException(ctx.assetPath);
            var mesh=new Mesh { name=Path.GetFileNameWithoutExtension(ctx.assetPath) };
            mesh.vertices=pos;
            mesh.normals=normal;
            mesh.colors32=color;
            mesh.uv=uv;
            mesh.triangles=indices;
            mesh.RecalculateBounds();
            ctx.AddObjectToAsset("G07Mesh",mesh);
            ctx.SetMainObject(mesh);
        }
    }
}
