using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Pulse > Build > macOS / Windows
// Also supports CLI batchmode:
//   Unity -batchmode -projectPath . -executeMethod PulseBuildTools.BuildAll -quit
public static class PulseBuildTools
{
    static readonly string[] BuildScenes =
    {
        "Assets/Scenes/IntroScene.unity",       // 0: Starting Container-to-Showroom Intro Cinematic
        "Assets/Scenes/ShowroomScene.unity",    // 1: Main Showroom & Map Selector
        "Assets/Scenes/SampleScene.unity",      // 2: Grand Prix Circuit
        "Assets/Scenes/CliffStuntScene.unity",  // 3: Pulse Ridge
        "Assets/Scenes/PulseCityScene.unity",   // 4: Pulse City
        "Assets/Scenes/WorldTourScene.unity",   // 5: World Tour
    };

    [MenuItem("Pulse/Build/Build macOS (.app)", priority = 50)]
    public static void BuildMacOS()
    {
        PulseShaderBuildGuard.EnsureRuntimeShadersBundled();
        EnsureBuildSceneOrder();
        BuildForTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX, "Builds/macOS/Pulse.app", "macOS");
    }

    [MenuItem("Pulse/Build/Build Windows 64-bit (.exe)", priority = 51)]
    public static void BuildWindows()
    {
        PulseShaderBuildGuard.EnsureRuntimeShadersBundled();
        EnsureBuildSceneOrder();
        BuildForTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, "Builds/Windows/Pulse.exe", "Windows 64-bit");
    }

    [MenuItem("Pulse/Build/Build All (macOS + Windows)", priority = 52)]
    public static void BuildAll()
    {
        PulseShaderBuildGuard.EnsureRuntimeShadersBundled();
        EnsureBuildSceneOrder();
        bool macOk = BuildForTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX, "Builds/macOS/Pulse.app", "macOS");
        bool winOk = BuildForTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, "Builds/Windows/Pulse.exe", "Windows 64-bit");
        if (!macOk || !winOk)
            Debug.LogWarning("PulseBuildTools: One or more targets did not complete. Check the Console for details.");
    }

    static void EnsureBuildSceneOrder()
    {
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        foreach (string path in BuildScenes)
        {
            if (File.Exists(path))
                list.Add(new EditorBuildSettingsScene(path, true));
            else
                Debug.LogWarning($"PulseBuildTools: Scene missing at {path}");
        }
        EditorBuildSettings.scenes = list.ToArray();
    }

    static bool BuildForTarget(BuildTargetGroup group, BuildTarget target, string outputPath, string label)
    {
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
        {
            Debug.LogError($"PulseBuildTools: {label} build support is not installed in this Unity Editor. Install the '{label} Build Support' module in Unity Hub.");
            return false;
        }

        string dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var options = new BuildPlayerOptions
        {
            scenes = System.Array.FindAll(BuildScenes, File.Exists),
            locationPathName = outputPath,
            target = target,
            options = BuildOptions.None
        };

        Debug.Log($"PulseBuildTools: Building {label} -> {outputPath} ...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            double mb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"PulseBuildTools: {label} build SUCCEEDED ({mb:F1} MB in {summary.totalTime.TotalSeconds:F1}s) -> {Path.GetFullPath(outputPath)}");
            return true;
        }

        Debug.LogError($"PulseBuildTools: {label} build FAILED ({summary.result}) with {summary.totalErrors} error(s).");
        return false;
    }
}
