using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>Menu Mazraa > Build WebGL / Windows / Android, also used by the GitHub Actions builds.</summary>
public static class MazraaBuild
{
    [MenuItem("Mazraa/Build WebGL")]
    public static void WebGL()
    {
        // GitHub Pages does not send Brotli/Gzip headers, so build uncompressed (or gzip with the JS fallback).
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        string outDir = "build/WebGL/Mazraa";
        Directory.CreateDirectory(outDir);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(scenes, outDir, BuildTarget.WebGL, BuildOptions.None);
        Debug.Log("Mazraa WebGL build: " + report.summary.result + " -> " + outDir);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    /// <summary>Game icon (Assets/Branding/MazraaIcon.png) for every platform.</summary>
    public static void ApplyBranding()
    {
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/MazraaIcon.png");
        if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        PlayerSettings.companyName = "Almadarek Games";
        PlayerSettings.productName = "Mazraa";
    }

    [MenuItem("Mazraa/Build Windows (.exe)")]
    public static void Windows()
    {
        bool ok = WindowsNoExit();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    /// <summary>Windows build without quitting the editor in batch mode (used by MazraaRelease.BuildAllBatch).</summary>
    public static bool WindowsNoExit()
    {
        ApplyBranding();
        MazraaHdrpSetup.Ensure();   // HDRP assets on every quality level, HDRP materials validated, pink materials logged
        string outDir = "build/Windows/Mazraa";
        Directory.CreateDirectory(outDir);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(scenes, outDir + "/Mazraa.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log("Mazraa Windows build: " + report.summary.result + " -> " + outDir + " in " + report.summary.totalTime.ToString(@"hh\:mm\:ss"));
        MazraaShaderStripper.LogAndReset();
        return report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
    }

    /// <summary>Android APK: IL2CPP, ARM64 only, debug-signed by Unity (no keystore in the project). Output build/Android/Mazraa.apk.
    /// Needs the URP version of the project: Tools/mobile/to_urp.py on a throw-away checkout (HDRP does not run on Android).
    /// Command line (CI): -mazraaVersionCode N.</summary>
    [MenuItem("Mazraa/Build Android (.apk)")]
    public static void Android()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        ApplyBranding();
        AndroidPlayerSettings();
        // The phone graphics (URP assets, materials, quality tiers) are set up by MazraaMobileSetup.Ensure() when it is there.
        var setup = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MazraaMobileSetup")).FirstOrDefault(x => x != null);
        var ensure = setup != null ? setup.GetMethod("Ensure", System.Type.EmptyTypes) : null;
        if (ensure == null) throw new BuildFailedException("Not a phone project: run Tools/mobile/to_urp.py on a throw-away checkout first (HDRP does not run on Android).");
        ensure.Invoke(null, null);
        CompressForPhone();
        AssetDatabase.SaveAssets();
        string outDir = "build/Android";
        Directory.CreateDirectory(outDir);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(scenes, outDir + "/Mazraa.apk", BuildTarget.Android, BuildOptions.CompressWithLz4HC);
        Debug.Log("Mazraa Android build: " + report.summary.result + " -> " + outDir + "/Mazraa.apk in " + report.summary.totalTime.ToString(@"hh\:mm\:ss"));
        MazraaShaderStripper.LogAndReset();
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    static void AndroidPlayerSettings()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
        PlayerSettings.SetIl2CppCodeGeneration(android, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetApplicationIdentifier(android, "com.almadarek.mazraa");
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)28;                    // Android 9: every 64-bit phone that can run the game
        PlayerSettings.openGLRequireES31 = true;                                          // ES 3.0 draws instanced models wrong
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.useCustomKeystore = false;                                 // Unity makes a debug key on the build machine
        PlayerSettings.Android.forceSDCardPermission = false;
        PlayerSettings.Android.forceInternetPermission = true;                            // co-op
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        EditorUserBuildSettings.buildAppBundle = false;
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-mazraaVersionCode");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int code) && code > 0) PlayerSettings.Android.bundleVersionCode = code;
    }

    /// <summary>Textures whose .meta has no platform settings (vehicles, machines: Tools/mobile/to_urp.py cannot give them an Android rule)
    /// would go into the APK uncompressed at 2K. ASTC here: 1K, and 512 for the "_1K" copies that phones of the low tiers load.</summary>
    static void CompressForPhone()
    {
        int n = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources", "Assets/ThirdParty", "Assets/Artwork" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null || imp.isReadable || imp.textureCompression != TextureImporterCompression.Uncompressed && !path.StartsWith("Assets/Resources/Models/")) continue;
                var s = imp.GetPlatformTextureSettings("Android");
                if (s.overridden || File.ReadAllText(path + ".meta").Contains("platformSettings:")) continue;   // has its own rule, or uncompressed on purpose
                string name = Path.GetFileNameWithoutExtension(path);
                s.overridden = true;
                s.maxTextureSize = name.EndsWith("_1K") ? 512 : 1024;
                s.format = imp.textureType == TextureImporterType.NormalMap ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(s);
                imp.SaveAndReimport();
                n++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log("[Mazraa Android] compressed " + n + " textures that had no Android rule");
    }
}
