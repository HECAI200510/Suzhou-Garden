// G13. Explicit calls by the integration driver only. No automatic imports or scene writes.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public static class Chapter0G13
{
    const string Scene = "Assets/Scenes/level0.unity";
    const string Wipe = "53563f85811a0db43a44b0c201685c71";
    static bool Tight => Environment.GetEnvironmentVariable("G13_TIGHT") == "1";
    static bool Contains(string s, string key) => s.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;
    static bool IsMask(string s) => Contains(s,"metallic") || Contains(s,"roughness") ||
        Contains(s,"maskmap") || Contains(s,"_properties") || Contains(s,"_emissive");
    static string Hash(string path)
    {
        using(var f=File.OpenRead(path))
        using(var h=SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    static void Guard()
    {
        if (!Application.isBatchMode || !File.Exists(Scene)) throw new BuildFailedException("G13 requires the chapter batch driver");
        if (File.Exists(@"D:\Tripo\第零章协作\全停.flag")) throw new BuildFailedException("G13 stop requested");
    }
    public static void Apply()
    {
        Guard();
        var inputs = new HashSet<string>(AssetDatabase.GetDependencies(Scene, true),StringComparer.Ordinal);
        var resources = AssetDatabase.GetAllAssetPaths().Where(path=>path.StartsWith("Assets/",StringComparison.Ordinal)
            && Contains(path,"/Resources/") && !Contains(path,"/Editor/") && File.Exists(path)).ToArray();
        inputs.UnionWith(resources);
        if (resources.Length>0) inputs.UnionWith(AssetDatabase.GetDependencies(resources,true));
        int textures=0,audios=0,meshes=0,skips=0;
        var changed = new List<string>();
        string log = Path.GetFullPath("Library/G13-apply.tsv");
        string wipe = AssetDatabase.GUIDToAssetPath(Wipe);
        if (String.IsNullOrEmpty(wipe) || !inputs.Contains(wipe)) throw new BuildFailedException("G13 missing wipe map");
        var pending=new List<string>();
        // Save changes in one import transaction, preserving meta GUIDs and all sprite rects.
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var path in inputs.OrderBy(x=>x,StringComparer.Ordinal))
            {
                if (!path.StartsWith("Assets/",StringComparison.Ordinal) || !File.Exists(path) || Contains(path,"/Editor/")) continue;
                string ext=Path.GetExtension(path).ToLowerInvariant();
                bool update=false;
                if (ext==".png" || ext==".tga" || ext==".jpg" || ext==".jpeg" || ext==".psd")
                {
                    var ti=AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti==null) continue;
                    update=Texture(ti,path,path==wipe);
                    if (update) textures++; else skips++;
                }
                else if (ext==".wav" || ext==".ogg" || ext==".mp3" || ext==".aiff")
                {
                    if (path.StartsWith("Assets/Chapter0/G12/")) continue;
                    var ai=AssetImporter.GetAtPath(path) as AudioImporter;
                    if (ai==null) continue;
                    update=Audio(ai,path);
                    if (update) audios++;
                }
                else if ((ext==".fbx" || ext==".obj") && Contains(path,"/Chapter0/"))
                {
                    var model=AssetImporter.GetAtPath(path) as ModelImporter;
                    if (model!=null && model.meshCompression==ModelImporterMeshCompression.Off)
                    {
                        model.meshCompression=ModelImporterMeshCompression.Medium;
                        update=true;
                    }
                }
                else if (ext==".asset" && (path.StartsWith("Assets/Mesh/") || path.StartsWith("Assets/ArtPass/Details/") || path.StartsWith("Assets/Chapter0/")))
                {
                    if (new FileInfo(path).Length>=8192 && AssetDatabase.GetMainAssetTypeAtPath(path)==typeof(Mesh))
                        pending.Add(path);
                }
                if (!update) continue;
                changed.Add("meta\t"+path+".meta");
                AssetDatabase.WriteImportSettingsIfDirty(path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            File.WriteAllLines(log,changed);
        }
        Guard();
        foreach (string path in pending)
        {
            var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!m || m.vertexCount<128 || m.blendShapeCount!=0 || m.bindposeCount!=0) continue;
            // Preserve index/vertex order. Recovered static batches reference specific submeshes.
            bool careful=Contains(path,"dixing")||Contains(path,"Object324")||Contains(path,"pCube72")||
                Contains(path,"Combined Mesh")||Contains(path,"collision")||Contains(path,"collider");
            var level=careful || path.StartsWith("Assets/Chapter0/") ? ModelImporterMeshCompression.Medium : ModelImporterMeshCompression.High;
            if (MeshUtility.GetMeshCompression(m)!=ModelImporterMeshCompression.Off) continue;
            string original=Hash(path);
            MeshUtility.SetMeshCompression(m,level);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            changed.Add("mesh\t"+path);
            File.AppendAllText(Path.GetFullPath("Library/G13-staged-hashes.tsv"),original+"\t"+Hash(path)+"\t"+path+"\n");
            meshes++;
        }
        File.WriteAllLines(log,changed);
        var map=AssetDatabase.LoadAssetAtPath<Texture2D>(wipe);
        if (!map || map.width!=525 || map.height!=247 || !map.isReadable || (map.format!=TextureFormat.RGBA32 && map.format!=TextureFormat.RGB24) || map.GetPixels32().Any(px=>px.a!=255))
            throw new BuildFailedException("G13 cannot preserve wipe save bitmap. Check texture import.");
        Debug.Log($"[G13] paths={inputs.Count} texture={textures} unchanged={skips} audio={audios} meshes={meshes}/{pending.Count} mask={map.width}x{map.height} tight={Tight} log={log}");
    }
    static bool Texture(TextureImporter t,string path,bool wipe)
    {
        string name=Path.GetFileNameWithoutExtension(path);
        bool atlas=Contains(name,"SDF") && Contains(name,"Atlas");
        bool sky=t.textureShape==TextureImporterShape.TextureCube;
        bool frame=name.StartsWith("合成 1_",StringComparison.Ordinal);
        bool normal=t.textureType==TextureImporterType.NormalMap || Contains(name,"normal");
        bool mask=IsMask(name);
        bool sprite=t.textureType==TextureImporterType.Sprite;
        bool ui=sprite || Contains(path,"/UI/") || Contains(name,"题字") || Contains(name,"匾额");
        bool small=Contains(path,"/Implements/") || Contains(name,"Ethan") || Contains(name,"texture_pbr") || Contains(name,"standardSurface");
        bool alpha=t.DoesSourceTextureHaveAlpha() && t.alphaSource!=TextureImporterAlphaSource.None;
        if (!wipe && (t.isReadable || t.textureType==TextureImporterType.Lightmap || t.textureType==TextureImporterType.SingleChannel ||
            (t.textureShape!=TextureImporterShape.Texture2D && !sky))) return false;
        t.GetSourceTextureWidthAndHeight(out int w,out int h);
        if (w<=0 || h<=0) return false;
        if (!wipe && !sky && Math.Max(w,h)<=128) return false;
        int max=wipe?1024:atlas?2048:sky?512:frame?512:ui?(Tight?512:1024):
            mask?128:normal?(Tight?128:256):small?256:(Tight?256:512);
        bool dirty=false;
        if (wipe)
        {
            if (w!=525 || h!=247) throw new BuildFailedException("G13 unexpected wipe input");
            if (!t.isReadable) {t.isReadable=true;dirty=true;}
            if (t.npotScale!=TextureImporterNPOTScale.None) {t.npotScale=TextureImporterNPOTScale.None;dirty=true;}
            if (t.mipmapEnabled) {t.mipmapEnabled=false;dirty=true;}
        }
        foreach (string target in new[]{"Android","Standalone"})
        {
            bool mobile=target=="Android";
            int limit=Math.Min(max,t.maxTextureSize);
            if (wipe) limit=1024;
            if (!mobile && !ui && !normal && !sky && !mask && !atlas && !wipe && Tight) limit=Math.Min(limit,256);
            var fmt = wipe?TextureImporterFormat.RGBA32:
                mobile?(atlas?TextureImporterFormat.ASTC_4x4:ui&&!frame?TextureImporterFormat.ASTC_6x6:
                    (mask || (Tight&&!normal&&!ui))?TextureImporterFormat.ASTC_10x10:TextureImporterFormat.ASTC_8x8):
                atlas?TextureImporterFormat.DXT5:sky?TextureImporterFormat.DXT1:
                    normal || alpha?TextureImporterFormat.DXT5Crunched:TextureImporterFormat.DXT1Crunched;
            bool crunch=fmt==TextureImporterFormat.DXT1Crunched || fmt==TextureImporterFormat.DXT5Crunched;
            // Unity's DXT importer may auto-expand NPOT sprites. Preserve UI aspect and alpha.
            if (!mobile && !wipe && !sky && t.npotScale==TextureImporterNPOTScale.None &&
                (w%4!=0 || h%4!=0) && !sprite && !atlas)
            {
                fmt=alpha?TextureImporterFormat.RGBA32:TextureImporterFormat.RGB24;
                limit=Math.Min(512,limit);crunch=false;
            }
            var ps=t.GetPlatformTextureSettings(target);
            int quality=crunch?(Tight?31:43):50;
            if (ps.overridden && ps.maxTextureSize==limit && ps.format==fmt && ps.crunchedCompression==crunch &&
                ps.compressionQuality==quality && !ps.allowsAlphaSplitting) continue;
            ps.name=target;ps.overridden=true;ps.maxTextureSize=limit;ps.format=fmt;
            ps.textureCompression=wipe?TextureImporterCompression.Uncompressed:TextureImporterCompression.Compressed;
            ps.crunchedCompression=crunch;ps.compressionQuality=quality;ps.allowsAlphaSplitting=false;
            t.SetPlatformTextureSettings(ps);dirty=true;
        }
        return dirty;
    }
    static bool Audio(AudioImporter a,string path)
    {
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (!clip || clip.length<3 || a.ambisonic) return false;
        bool music=clip.length>25;
        bool dirty=false;
        if (music && path=="Assets/AudioClip/园林小步叙.ogg" && !a.forceToMono) {a.forceToMono=true; dirty=true;}
        foreach(string target in new[]{"Android","Standalone"})
        {
            var prev=a.GetOverrideSampleSettings(target);
            var settings=a.defaultSampleSettings;
            settings.loadType=music?AudioClipLoadType.Streaming:AudioClipLoadType.CompressedInMemory;
            settings.preloadAudioData=!music;
            settings.compressionFormat=AudioCompressionFormat.Vorbis;
            settings.quality=Mathf.Min(settings.quality, target=="Android"?0.32f:0.41f);
            settings.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride=(uint)Math.Min(clip.frequency,32000);
            if (a.ContainsSampleSettingsOverride(target) && prev.Equals(settings)) continue;
            if (!a.SetOverrideSampleSettings(target,settings)) throw new BuildFailedException("G13 invalid audio override "+path);
            dirty=true;
        }
        return dirty;
    }
    public static void Configure(BuildTarget target)
    {
        Guard();
        bool mobile=target==BuildTarget.Android;
        if (!mobile && target!=BuildTarget.StandaloneWindows64) throw new BuildFailedException("Unsupported G13 target "+target);
        var named=mobile?NamedBuildTarget.Android:NamedBuildTarget.Standalone;
        PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.Medium);
        if (mobile)
        {
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.Android.buildApkPerCpuArchitecture=false;
            PlayerSettings.Android.useAPKExpansionFiles=false;
            PlayerSettings.SetScriptingBackend(named,ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(named,Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.stripEngineCode=true;
            EditorUserBuildSettings.buildAppBundle=false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
            PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.OpenGLES3});
        }
        Debug.Log("[G13] "+target+" stripping=Medium "+(mobile?"ARM64 IL2CPP size GLES3 offline":"Win64 Mono"));
    }
}
