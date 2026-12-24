#if MAZRAA_URP
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Phone build setup, called by MazraaBuild.Android before BuildPlayer (and by LinuxCheck, a desktop player of the same URP
/// path for the robot). Tools/mobile/to_urp.py has already swapped the package, materials and settings; this assigns the
/// pipeline per quality level, completes the default volume profile (URP reads its component list from it at run time) and
/// fails the build when a shipped material would be pink.
/// </summary>
public static class MazraaMobileSetup
{
    private const string Folder = "Assets/Mobile/Settings/";
    private static readonly string[] PerLevel = { "Low", "Mid", "High", "High" };   // quality levels Low, Medium, High, Ultra

    [MenuItem("Mazraa/Mobile/Set up URP")]
    public static void Ensure()
    {
        var assets = PerLevel.Select(n => AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Folder + "MazraaURP_" + n + ".asset")).ToArray();
        for (int i = 0; i < assets.Length; i++) if (assets[i] == null) throw new BuildFailedException("[Mazraa URP] missing pipeline asset " + PerLevel[i]);
        GraphicsSettings.defaultRenderPipeline = assets[1];
        int now = QualitySettings.GetQualityLevel();
        for (int q = 0; q < QualitySettings.names.Length; q++)
        {
            QualitySettings.SetQualityLevel(q, false);
            QualitySettings.renderPipeline = assets[Mathf.Min(q, assets.Length - 1)];
        }
        QualitySettings.SetQualityLevel(now, false);

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Folder + "DefaultVolumeProfile.asset");
        if (profile != null) CompleteDefaults(profile);
        else Debug.LogWarning("[Mazraa URP] no default volume profile");
        AssetDatabase.SaveAssets();

        RepairImported();
        var bad = Pink();
        foreach (var b in bad) Debug.LogError("[Mazraa URP] pink: " + b);
        Debug.Log("[Mazraa URP] setup done: " + QualitySettings.names.Length + " levels, " + (profile != null ? profile.components.Count : 0) + " volume defaults, " + bad.Count + " pink shipped materials.");
        if (bad.Count > 0) throw new BuildFailedException(bad.Count + " shipped materials have no working URP shader, first: " + bad[0]);
    }

    /// <summary>Every URP volume type must be in the default profile, or a player has no such effect. (URP's own
    /// VolumeProfileUtils does this only once a pipeline exists, which is never the case in a batch build.)</summary>
    private static void CompleteDefaults(VolumeProfile profile)
    {
        profile.components.RemoveAll(c => c == null);
        foreach (var t in TypeCache.GetTypesDerivedFrom<VolumeComponent>())
        {
            string asm = t.Assembly.GetName().Name;
            if (t.IsAbstract || t.IsDefined(typeof(ObsoleteAttribute), false) || profile.Has(t)) continue;
            if (asm != "Unity.RenderPipelines.Universal.Runtime" && asm != "Unity.RenderPipelines.Core.Runtime") continue;
            if (!SupportedOnRenderPipelineAttribute.IsTypeSupportedOnRenderPipeline(t, typeof(UniversalRenderPipelineAsset))) continue;
            var c = profile.Add(t, true);
            c.name = t.Name;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        foreach (var need in new[] { typeof(Tonemapping), typeof(ColorAdjustments), typeof(Bloom), typeof(WhiteBalance), typeof(Vignette), typeof(ShadowsMidtonesHighlights) })
            if (!profile.Has(need)) throw new BuildFailedException("[Mazraa URP] default profile has no " + need.Name);
        EditorUtility.SetDirty(profile);
    }

    private static bool Broken(Material m) => m != null && (m.shader == null || m.shader.name == "Hidden/InternalErrorShader");

    /// <summary>
    /// On a first import Unity makes the models' own materials (inside the FBX, or a Materials folder beside it) and sometimes
    /// does so before URP's default shader exists: they come out with the error shader. Models are imported again; loose .mat
    /// files get URP/Lit with the texture and colour they still remember.
    /// </summary>
    private static void RepairImported()
    {
        int models = 0, mats = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Any(Broken)) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); models++;
        }
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat")) continue;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!Broken(m) || lit == null) continue;
            Texture tex = null; Color color = Color.white;
            var so = new SerializedObject(m);
            var envs = so.FindProperty("m_SavedProperties.m_TexEnvs");
            for (int i = 0; envs != null && i < envs.arraySize; i++)
            {
                var e = envs.GetArrayElementAtIndex(i);
                string n = e.FindPropertyRelative("first").stringValue;
                var t = e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                if (t != null && (n == "_BaseMap" || n == "_BaseColorMap" || n == "_MainTex")) tex = t;
            }
            var cols = so.FindProperty("m_SavedProperties.m_Colors");
            for (int i = 0; cols != null && i < cols.arraySize; i++)
            {
                var e = cols.GetArrayElementAtIndex(i);
                string n = e.FindPropertyRelative("first").stringValue;
                if (n == "_BaseColor" || n == "_Color") color = e.FindPropertyRelative("second").colorValue;
            }
            if (tex == null)   // a kit keeps its palette in ../Textures/<material name>.png
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Path.GetDirectoryName(Path.GetDirectoryName(path)).Replace('\\', '/') + "/Textures/" + Path.GetFileNameWithoutExtension(path) + ".png");
            m.shader = lit;
            m.SetColor("_BaseColor", color);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(m); mats++;
            Debug.Log("[Mazraa URP] repaired " + path + " (texture " + (tex != null ? tex.name : "none") + ")");
        }
        if (models + mats > 0) { AssetDatabase.SaveAssets(); Debug.Log("[Mazraa URP] repaired " + mats + " materials, imported " + models + " models again."); }
    }

    private static List<string> Pink()
    {
        var bad = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat")) continue;
            if (!path.Contains("/Resources/") && !path.StartsWith("Assets/Materials/") && !path.StartsWith("Assets/FarmCrops/Materials/")) continue;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var s = m != null ? m.shader : null;
            // (isSupported is false for every shader on a machine without a GPU, so only errors count here)
            if (s == null || s.name == "Hidden/InternalErrorShader" || s.name.StartsWith("HDRP/") || ShaderUtil.ShaderHasError(s)) bad.Add(path + " (" + (s != null ? s.name : "no shader") + ")");
        }
        return bad;
    }

    /// <summary>Linux desktop player with the phone's render path, for the robot playtest on GitHub. Not a release build.</summary>
    public static void LinuxCheck()
    {
        int code = 1;
        try
        {
            MazraaBuild.ApplyBranding();
            Ensure();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            Directory.CreateDirectory(MazraaPlaytestBuild.OutDir);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, MazraaPlaytestBuild.OutDir + "/Mazraa.x86_64", BuildTarget.StandaloneLinux64, BuildOptions.CompressWithLz4);
            Debug.Log("Mazraa Linux URP check build: " + report.summary.result + " in " + report.summary.totalTime.ToString(@"hh\:mm\:ss"));
            MazraaMobileStripper.Log();
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) code = 0;
        }
        catch (Exception e) { Debug.LogException(e); }
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }
}

/// <summary>Phone shader variants: drops passes and keywords no Mazraa phone tier uses, on top of URP's own prefiltering. A pass
/// the game does draw is never stripped to zero variants.</summary>
public class MazraaMobileStripper : IPreprocessShaders
{
    public int callbackOrder => 200;
    private static int removed, kept;
    /// <summary>Forward only, no SSAO, no motion vectors, no entities / 2D / XR.</summary>
    private static readonly HashSet<string> Passes = new HashSet<string> { "GBuffer", "TerrainGBuffer", "DepthNormals", "DepthNormalsOnly", "MotionVectors", "XRMotionVectors", "Universal2D", "Meta" };
    private static readonly HashSet<string> Keywords = new HashSet<string>
    {
        "_ADDITIONAL_LIGHT_SHADOWS", "_ADDITIONAL_LIGHTS_VERTEX", "_SCREEN_SPACE_OCCLUSION", "_SCREEN_SPACE_IRRADIANCE", "_MAIN_LIGHT_SHADOWS_SCREEN", "_DBUFFER_MRT1", "_DBUFFER_MRT2", "_DBUFFER_MRT3",
        "_LIGHT_COOKIES", "_LIGHT_LAYERS", "_WRITE_RENDERING_LAYERS", "_CLUSTER_LIGHT_LOOP", "_FORWARD_PLUS", "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "_REFLECTION_PROBE_ATLAS",
        "PROBE_VOLUMES_L1", "PROBE_VOLUMES_L2", "DOTS_INSTANCING_ON", "LOD_FADE_CROSSFADE", "DYNAMICLIGHTMAP_ON", "FOG_LINEAR", "FOG_EXP2", "DEBUG_DISPLAY", "EDITOR_VISUALIZATION",
        "_SHADOWS_SOFT_MEDIUM", "_SHADOWS_SOFT_HIGH",
    };

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        if (data == null || data.Count == 0 || shader == null) return;
        if (Passes.Contains(snippet.passName)) { removed += data.Count; data.Clear(); return; }
        int keep = 0;
        foreach (var d in data) if (!Unused(d)) keep++;
        if (keep == 0 || keep == data.Count) { kept += data.Count; return; }
        for (int i = data.Count - 1; i >= 0; i--) if (Unused(data[i])) { data.RemoveAt(i); removed++; }
        kept += data.Count;
    }

    private static bool Unused(ShaderCompilerData d)
    {
        foreach (var k in d.shaderKeywordSet.GetShaderKeywords()) if (Keywords.Contains(k.name)) return true;
        return false;
    }

    public static void Log() { Debug.Log("[Mazraa URP] shader stripping: removed " + removed + " variants, kept " + kept + "."); removed = kept = 0; }
}
#endif
