using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AtelierGardenPlayer
{
    [MenuItem("Garden/构建 Windows 演示版")]
    public static void Build()
    {
        const string entry = "Assets/Scenes/level0.unity";
        if (!File.Exists(entry)) throw new BuildFailedException("找不到主场景 " + entry);
        string target = null;
        if (!Application.isBatchMode)
        {
            target = EditorUtility.SaveFilePanel("选择空目录保存 Windows 演示", "", "GardenWalk", "exe");
            if (string.IsNullOrEmpty(target)) return;
        }
        else
        {
            target = Path.GetFullPath(Environment.GetEnvironmentVariable("GARDEN_PROJECT_BUILD")
                ?? Path.Combine("..", "Player", "GardenWalk.exe"));
        }
        string folder = Path.GetDirectoryName(target);
        if (!string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(folder) ||
            (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()))
            throw new BuildFailedException("请选择一个空目录与 .exe 文件名，已有文件保留不动。");
        Directory.CreateDirectory(folder);
        var scenes = new[]{entry}.Concat(EditorBuildSettings.scenes.Where(s=>s.enabled && s.path!=entry)
            .Select(s=>s.path)).Distinct().ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=scenes, target=BuildTarget.StandaloneWindows64,
            locationPathName=target, options=BuildOptions.None
        });
        if (report.summary.result!=BuildResult.Succeeded || !File.Exists(target))
            throw new BuildFailedException("未生成可运行文件，请检查控制台和编辑器日志。");
        Debug.Log("GARDEN_BUILD_PASS " + report.summary.totalSize + " bytes " + target);
    }
}
