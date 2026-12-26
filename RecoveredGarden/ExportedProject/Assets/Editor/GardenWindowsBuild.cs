using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using UnityEditor.Build;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Build the recovered level without running the one-off recovery pipeline.</summary>
public static class GardenWindowsBuild
{
    const string Scene = "Assets/Scenes/level0.unity";
    public const string Version = "0.1.1";

    // Alembic 2.3.4 rewrites scene references at build time. Its post-build copy list
    // can be empty on cached builds. Mirror the package's path convention each time.
    static void VerifyStreams(string directory)
    {
        string streaming = Path.Combine(directory, "Garden_Data", "StreamingAssets");
        string[] inputs = Directory.GetFiles("Assets/StreamingAssets", "*.abc", SearchOption.AllDirectories);
        if (inputs.Length == 0) throw new FileNotFoundException("未找到修缮动画的 Alembic 原件。");
        foreach (var input in inputs)
        {
            var source = input.Replace('\\','/');
            string output;
            using (var nameHash = SHA1.Create())
                output = BitConverter.ToString(nameHash.ComputeHash(Encoding.ASCII.GetBytes(source))).Replace("-","") + ".abc";
            string target = Path.Combine(streaming, output);
            if (!File.Exists(target)) File.Copy(source, target, false);
            using (var hash = SHA256.Create())
            using (var left = File.OpenRead(source))
            using (var right = File.OpenRead(target))
            {
                if (left.Length == 0 || !hash.ComputeHash(left).SequenceEqual(hash.ComputeHash(right)))
                    throw new InvalidDataException("打包的动画与原件不一致。");
            }
            Debug.Log("GARDEN_ALEMBIC " + output);
        }
    }

    [MenuItem("Garden/Build Windows player")]
    public static void Build()
    {
        string directory = Environment.GetEnvironmentVariable("GARDEN_BUILD_DIR");
        if (string.IsNullOrWhiteSpace(directory))
            directory = Path.Combine("Builds", "Windows-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        directory = Path.GetFullPath(directory);
        if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
            throw new IOException("请选择新的空目录。已保留该目录中的文件。");
        string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
        if ((directory + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
            throw new IOException("请将构建目录放在 Assets 之外。");
        if (!File.Exists(Scene) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene))
            throw new FileNotFoundException("请检查入口场景。", Scene);
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            throw new InvalidOperationException("当前编辑器缺少 Windows x64 构建模块。");
        Directory.CreateDirectory(directory);
        string previous = PlayerSettings.bundleVersion;
        try
        {
            PlayerSettings.bundleVersion = Version;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] {Scene},
                locationPathName = Path.Combine(directory, "Garden.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC | BuildOptions.StrictMode
            });
            var r = report.summary;
            Debug.LogFormat("GARDEN_BUILD version={0} result={1} errors={2} warnings={3} bytes={4} seconds={5:0.0}",
                Version, r.result, r.totalErrors, r.totalWarnings, r.totalSize, r.totalTime.TotalSeconds);
            if (r.result != BuildResult.Succeeded || r.totalErrors > 0)
                throw new InvalidOperationException("Windows build failed. Inspect the first error in the Unity log.");
            VerifyStreams(directory);
        }
        finally
        {
            PlayerSettings.bundleVersion = previous;
        }
    }
}

// Defer only the garden companion in the build copy. Its surface is installed in OnEnable.
// A serialized active agent can otherwise initialize before any NavMesh exists.
public sealed class GardenCompanionBuildOrder : IProcessSceneWithReport
{
    public int callbackOrder => 10;
    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report==null || scene.path!="Assets/Scenes/level0.unity") return;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var follower in root.GetComponentsInChildren<Agent>(true))
        {
            if (!follower.enabled || !follower.GetComponent<Maomao>()) continue;
            var agent=follower.GetComponent<NavMeshAgent>();
            if (!agent || !agent.enabled) continue;
            agent.enabled=false;
            follower.enableOnBakedSurface=true;
        }
    }
}
