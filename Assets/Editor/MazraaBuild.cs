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
        RepairModelMaterials();
        ensure.Invoke(null, null);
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

    /// <summary>Models with external materials (Kenney kits) write their colormap.mat while they are imported. On a fresh checkout that
    /// can happen before the URP shaders exist, and the material keeps the error shader: write them again, now that the shaders are there.</summary>
    static void RepairModelMaterials()
    {
        System.Func<System.Collections.Generic.List<string>> broken = () => AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".mat") && p.Contains("/Materials/")).Distinct().Where(p =>
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                return m != null && (m.shader == null || m.shader.name == "Hidden/InternalErrorShader");
            }).ToList();
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var path in broken())
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            if (tex == null)   // the shader is gone, but the texture reference is still saved in the material
            {
                var envs = new SerializedObject(m).FindProperty("m_SavedProperties.m_TexEnvs");
                for (int i = 0; envs != null && i < envs.arraySize && tex == null; i++)
                {
                    string n = envs.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue;
                    if (n == "_MainTex" || n == "_BaseMap" || n == "_BaseColorMap") tex = envs.GetArrayElementAtIndex(i).FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                }
            }
            if (tex == null) tex = AssetDatabase.LoadAssetAtPath<Texture>(path.Replace("/Materials/", "/Textures/").Replace(".mat", ".png"));
            m.shader = lit;
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.2f); m.SetFloat("_Metallic", 0f);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            Debug.Log("[Mazraa Android] repaired model material " + path + " (texture " + (tex != null ? tex.name : "none") + ")");
        }
        AssetDatabase.SaveAssets();
    }
}
