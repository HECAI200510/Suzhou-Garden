using System;
using System.IO;
using UnityEngine;
using UnityEditor.AssetImporters;

// One source file, stable subasset identifiers. No procedural generation runs on the device.
[ScriptedImporter(1, "g08mesh")]
public sealed class G08StudyImport : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        using (var input = new BinaryReader(File.OpenRead(ctx.assetPath)))
        {
            if (new string(input.ReadChars(4)) != "G081") throw new InvalidDataException(ctx.assetPath);
            int sections = input.ReadByte();
            var main = new TextAsset("Study | G081") {name="WangYuan"};
            ctx.AddObjectToAsset("Manifest",main);
            ctx.SetMainObject(main);
            for (int s = 0; s < sections; ++s)
            {
                string part = input.ReadString();
                int count = input.ReadInt32(), size = input.ReadInt32();
                if (count < 3 || count >= 65536 || size < 3 || size % 3 != 0 || size > 1000000)
                    throw new InvalidDataException(part);
                var positions = new Vector3[count];
                var normals = new Vector3[count];
                var colors = new Color32[count];
                var uv = new Vector2[count];
                var indices = new int[size];
                for (int i = 0; i < count; ++i)
                {
                    positions[i] = new Vector3(input.ReadInt16(),input.ReadInt16(),input.ReadInt16()) / 5000f;
                    normals[i] = new Vector3(input.ReadSByte(),input.ReadSByte(),input.ReadSByte()).normalized;
                    colors[i] = new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),input.ReadByte());
                    uv[i] = new Vector2(input.ReadUInt16(),input.ReadUInt16()) / 65535f;
                }
                for (int j = 0; j < size; ++j)
                {
                    indices[j] = input.ReadUInt16();
                    if (indices[j] >= count) throw new InvalidDataException(part);
                }
                var mesh = new Mesh {name = part, vertices = positions, normals = normals, colors32 = colors,
                    uv = uv, triangles = indices};
                mesh.RecalculateBounds();
                ctx.AddObjectToAsset(part,mesh);

            }
            if (input.BaseStream.Position != input.BaseStream.Length) throw new InvalidDataException(ctx.assetPath);
        }
    }
}
