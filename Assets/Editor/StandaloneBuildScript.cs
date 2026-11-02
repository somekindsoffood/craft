using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 命令行独立 App 构建入口：
/// 通过 Unity 二进制 -executeMethod 调用，构建出 macOS 独立应用（.app）。
/// </summary>
public static class StandaloneBuildScript
{
    private static readonly string[] Scenes =
    {
        "Assets/Scenes/main_menu.unity",
        "Assets/Scenes/Game.unity"
    };

    public static void BuildMacApp()
    {
        string productName = PlayerSettings.productName;
        string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Mac");
        Directory.CreateDirectory(outputDir);
        string outputPath = Path.Combine(outputDir, productName + ".app");

        var options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = outputPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"独立应用构建成功：{outputPath}");
        }
        else
        {
            Debug.LogError($"独立应用构建失败：{report.summary.result}");
            EditorApplication.Exit(1);
        }
    }
}
