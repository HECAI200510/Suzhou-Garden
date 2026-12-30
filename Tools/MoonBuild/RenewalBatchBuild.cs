// Staged in Assets/Editor only during a non-interactive build of the original level.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public static class RenewalBatchBuild
{
    public static void Run()
    {
        try
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch builds only");
            string output = Environment.GetEnvironmentVariable("GARDEN_BIN");
            if (String.IsNullOrEmpty(output) || !Path.IsPathRooted(output) || File.Exists(output))
                throw new InvalidOperationException("An unused absolute artifact path is required.");
            bool mobile = output.EndsWith(".apk",StringComparison.OrdinalIgnoreCase);
            BuildTarget target = mobile ? BuildTarget.Android : BuildTarget.StandaloneWindows64;
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new InvalidOperationException("Expected active platform " + target);
            const string scene = "Assets/Scenes/level0.unity";
            if (!File.Exists(scene) || !BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
                throw new InvalidOperationException("Scene or platform unavailable");
            // Keep player prefs, logs and saves in a separate namespace from all past demos.
            PlayerSettings.companyName = "GardenRenewal";
            PlayerSettings.productName = "SuzhouGardenRenewed";
            PlayerSettings.bundleVersion = "1.1.1";
            if (mobile)
            {
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ETC2;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "org.gardenrenewal.suzhou.demo");
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                if (Environment.GetEnvironmentVariable("GARDEN_EMULATOR")=="1")
                    PlayerSettings.Android.targetArchitectures |= AndroidArchitecture.X86_64;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
                PlayerSettings.Android.bundleVersionCode = int.Parse(Environment.GetEnvironmentVariable("GARDEN_CODE") ?? "1");
                PlayerSettings.Android.androidIsGame = true;
                PlayerSettings.Android.useCustomKeystore = false;
                PlayerSettings.Android.useAPKExpansionFiles = false;
                PlayerSettings.Android.buildApkPerCpuArchitecture = false;
                PlayerSettings.Android.minifyRelease = false;
                PlayerSettings.Android.renderOutsideSafeArea = false;
                PlayerSettings.Android.startInFullscreen = true;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                PlayerSettings.allowedAutorotateToPortrait = false;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.OpenGLES3 });
                Debug.Log("RENEWAL Android ABIs=" + PlayerSettings.Android.targetArchitectures + ", local preview signing, ETC2, SDK24-35");
            } else
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"org.gardenrenewal.suzhou.demo");
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.resizableWindow = true;
            }
            Chapter0Integration.VerifyRun();
            Chapter0G13.Configure(target);
            var buildGroup = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
            var args = new System.Collections.Generic.List<string>(PlayerSettings.GetAdditionalCompilerArguments(buildGroup) ?? new string[0]);
            var sourceRoot = new DirectoryInfo(Application.dataPath).Parent.FullName;
            args.Add("-pathmap:" + sourceRoot + "=.");
            PlayerSettings.SetAdditionalCompilerArguments(buildGroup, args.ToArray());
            var unused = AssetImporter.GetAtPath("Assets/Plugins/FbxBuildTestAssets.dll") as PluginImporter;
            if (unused && (unused.GetCompatibleWithAnyPlatform() || unused.GetCompatibleWithPlatform(target)))
                throw new BuildFailedException("FbxBuildTestAssets is still enabled");
            if(mobile && (PlayerSettings.Android.targetArchitectures!=AndroidArchitecture.ARM64 || PlayerSettings.Android.useAPKExpansionFiles))
                throw new BuildFailedException("Only local ARM64 content may ship");
            Debug.Log("RENEWAL BEGIN "+target+" / "+scene+" / "+PlayerSettings.productName);
            BuildReport report;
            try {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[]{scene,"Assets/Scenes/GardenPortico.unity"},
                target = target, locationPathName = output,
                options = mobile ? BuildOptions.CompressWithLz4HC : BuildOptions.None
            });
            } finally { OriginGradleLocation.Restore(); }
            var s = report.summary;
            Debug.Log("RENEWAL END "+s.result+" bytes="+s.totalSize+" warnings="+s.totalWarnings+" errors="+s.totalErrors+" seconds="+s.totalTime.TotalSeconds.ToString("F1"));
            if (s.result != BuildResult.Succeeded || !File.Exists(output))
                throw new InvalidOperationException("Player build did not succeed");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("RENEWAL FAILED "+ex);
            EditorApplication.Exit(2);
        }
    }
}

// Only the build's temporary scene loses the unsupported, desktop-only Alembic components.
// The Android runtime drives the same 5 renderers with the baked vertex sequence.
public sealed class RenewalMobileScene : IProcessSceneWithReport
{
    public int callbackOrder { get { return -50; } }
    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.Android ||
            !BuildPipeline.isBuildingPlayer || scene.name != "level0") return;
        int removed = 0, walls = 0;
        foreach(var root in scene.GetRootGameObjects())
        {
            foreach(var item in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!item) continue;
                Type t = item.GetType();
                if (t.Name=="AlembicPhotoEventListener") walls++;
                if (t.Assembly.GetName().Name != "Unity.Formats.Alembic.Runtime") continue;
                UnityEngine.Object.DestroyImmediate(item);
                removed++;
            }
        }
        if (walls==0 || !File.Exists("Assets/Resources/GardenWallFrames.bytes"))
            throw new BuildFailedException("Required Android screen-wall playback unavailable.");
        Debug.Log("RENEWAL WALL owners="+walls+" stripped desktop-only components="+removed);
    }
}
// Local Gradle settings for this run only. Preserve the Unity generated
// project and inputs, while keeping large intermediate Android files on D.
public sealed class OriginGradleLocation : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 990; } }
    static string generated;
    static byte[] originalBytes;
    static string staged;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string root=Directory.GetParent(path.TrimEnd('/','\\')).FullName;
        if(File.Exists(Path.Combine(path,"settings.gradle"))) root=path;
        generated=Path.GetFullPath(Path.Combine(root,"settings.gradle"));
        if(!File.Exists(generated) || !generated.Replace('\\','/').EndsWith("/Library/Bee/Android/Prj/IL2CPP/Gradle/settings.gradle",StringComparison.OrdinalIgnoreCase))
            throw new BuildFailedException("Unexpected generated Android settings location");
        var copy=Path.Combine(root,"unityLibrary/src/main/assets/4DE62A7FE5F58380C506D749D734277565110694.abc");
        // Omit only the redundant desktop Alembic source from the transient Android staging tree.
        // The 5 pieces and 200 animation frames are verified by the build wrapper and scene processor.
        var baked=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/GardenWallFrames.bytes");
        if(!baked || baked.bytes.Length!=2383604 || System.BitConverter.ToInt32(baked.bytes,4)!=5 || System.BitConverter.ToInt32(baked.bytes,8)!=200 || System.BitConverter.ToInt32(baked.bytes,12)!=24)
            throw new BuildFailedException("Unverified screen wall");
        if(File.Exists(copy) && !new FileInfo(copy).Attributes.HasFlag(FileAttributes.ReparsePoint)) {
            if(new FileInfo(copy).Length!=3567312)throw new BuildFailedException("Unexpected Alembic stage");
            File.Delete(copy);
            Debug.Log("C0_ANDROID_WALL duplicate desktop stream omitted");
        }
        originalBytes=File.ReadAllBytes(generated);
        staged=File.ReadAllText(generated)+@"
// ORIGIN_GRADLE_D
// 网络开关交由 Gradle 配置决定。构建输出只写到当前工程的 Library 内。
def gardenStaging = new File(settingsDir, 'MoonBuild')
gradle.beforeProject { p ->
  if (p.path == ':unityLibrary' || p.path == ':launcher') {
    p.buildDir = new File(gardenStaging, p.name)
  }
}
def localReleaseDir = new File(settingsDir,'launcher/build/outputs/apk/release')
gradle.buildFinished { result ->
   if (!result.failure) {
     def releaseFiles = new File(gardenStaging, 'launcher/outputs/apk/release')
     if (releaseFiles.isDirectory()) {
       localReleaseDir.mkdirs()
       releaseFiles.eachFile { f ->
         if (f.name.endsWith('.apk') || f.name == 'output-metadata.json') {
           java.nio.file.Files.copy(f.toPath(),new File(localReleaseDir,f.name).toPath(),java.nio.file.StandardCopyOption.REPLACE_EXISTING)
         }
       }
     }
   }
}
";
        File.WriteAllText(generated,staged,new System.Text.UTF8Encoding(false));
        Debug.Log("MOON_GRADLE local=1");
    }
    public static void Restore()
    {
        if(originalBytes==null || generated==null) return;
        if(!File.Exists(generated) || File.ReadAllText(generated)!=staged)
            throw new BuildFailedException("Generated Gradle settings changed during build");
        File.WriteAllBytes(generated,originalBytes);
        Debug.Log("ORIGIN_GRADLE_D restored");
    }
}
