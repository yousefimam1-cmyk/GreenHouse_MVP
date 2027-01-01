using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Linux player (Mono, Vulkan) for the robot playtest on GitHub Actions (.github/workflows/playtest.yml). Not a release build.</summary>
public static class MazraaPlaytestBuild
{
    public const string OutDir = "build/Playtest/Mazraa";

    public static void Linux()
    {
        MazraaBuild.ApplyBranding();
        MazraaHdrpSetup.Ensure();
        // HDRP refuses OpenGL on Linux: Vulkan only (Mesa lavapipe on the runner).
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.runInBackground = true;
        PlayerSettings.SplashScreen.show = false;
        Directory.CreateDirectory(OutDir);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(scenes, OutDir + "/Mazraa.x86_64", BuildTarget.StandaloneLinux64, BuildOptions.CompressWithLz4);
        Debug.Log("Mazraa Linux playtest build: " + report.summary.result + " in " + report.summary.totalTime.ToString(@"hh\:mm\:ss"));
        MazraaShaderStripper.LogAndReset();
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
