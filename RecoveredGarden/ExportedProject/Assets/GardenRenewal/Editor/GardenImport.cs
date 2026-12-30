using UnityEditor;
using UnityEngine;
public class GardenImport : AssetPostprocessor {
    void OnPreprocessTexture(){
        if(!assetPath.StartsWith("Assets/GardenRenewal/Resources/"))return;
        var t=(TextureImporter)assetImporter;
        t.textureType=TextureImporterType.Default;
        t.sRGBTexture=assetPath.EndsWith("_color.jpg");
        t.textureCompression=TextureImporterCompression.CompressedHQ;
        t.mipmapEnabled=true;t.filterMode=FilterMode.Trilinear;
        t.maxTextureSize=assetPath.EndsWith("_color.jpg")?2048:1024;
        t.alphaIsTransparency=false;
        t.isReadable=false;
        t.wrapMode=TextureWrapMode.Repeat;
    }
}