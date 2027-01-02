using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace UnityRoom
{
    /// <summary>Makes the whole project from code and builds the player. Batch: -executeMethod UnityRoom.RoomBuild.Linux</summary>
    public static partial class RoomBuild
    {
        const string ScenePath = "Assets/Room.unity", Gen = "Assets/Generated";

        public static void Windows() => Run(BuildTarget.StandaloneWindows64, "build/Windows/UnityRoom.exe");
        public static void Linux() => Run(BuildTarget.StandaloneLinux64, "build/Linux/UnityRoom");

        [MenuItem("Unity Room/Make scene")]
        public static void Make()
        {
            AssetDatabase.DeleteAsset(Gen);
            AssetDatabase.CreateFolder("Assets", "Generated");
            Step("settings", Settings);
            Step("materials", Materials);
            Step("scene", Build);
            Step("navmesh", Walk);
            Step("light", Bake);
        }

        static void Run(BuildTarget target, string path)
        {
            try
            {
                Make();
                Step("player", () => Player(target, path));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogError("ROOM BUILD FAILED: " + e.Message);
                if (!Application.isBatchMode) throw;
                EditorApplication.Exit(1);
            }
        }

        static void Step(string name, Action work)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Debug.Log($"ROOM {name} ...");
            work();
            Debug.Log($"ROOM {name} done in {clock.Elapsed.TotalSeconds:0} s");
        }

        static void Need(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException(what);
        }

        static void Player(BuildTarget target, string path)
        {
            Need(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target), target + " module is missing");
            var folder = Path.GetDirectoryName(path);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.StrictMode
            });
            Need(report.summary.result == BuildResult.Succeeded, $"player: {report.summary.result}, {report.summary.totalErrors} errors");
            Need(File.Exists(path), "player file is missing: " + path);
            Debug.Log($"ROOM player {report.summary.totalSize / 1048576} MB");
        }

        // ------------------------------------------------------------ bake

        static void Bake()
        {
            Need(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "no graphics device: do not run with -nographics, probes and lightmaps need it");
            var s = new LightingSettings
            {
                name = "RoomLight",
                bakedGI = true,
                realtimeGI = false,
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                mixedBakeMode = MixedLightingMode.IndirectOnly,
                directionalityMode = LightmapsMode.NonDirectional,
                lightmapResolution = 20,
                lightmapPadding = 2,
                lightmapMaxSize = 2048,
                directSampleCount = 32,
                indirectSampleCount = 256,
                environmentSampleCount = 64,
                maxBounces = 3,
                ao = true,
                aoMaxDistance = .4f,
                prioritizeView = false
            };
            AssetDatabase.CreateAsset(s, Gen + "/RoomLight.lighting");
            Lightmapping.lightingSettings = s;
            Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "scene not saved");

            Need(Lightmapping.Bake(), "light bake failed");
            var maps = LightmapSettings.lightmaps;
            Need(maps.Length > 0 && maps.All(m => m.lightmapColor), "no lightmaps");
            var probes = LightmapSettings.lightProbes;
            Need(probes && probes.count > 0, "no light probes");
            foreach (var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                Need(p.bakedTexture, "reflection probe not baked: " + p.name);

            Expose();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "scene not saved after the bake");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"ROOM {maps.Length} lightmaps, {probes.count} probes");
        }

        /// <summary>Sets the exposure from the baked light at eye height, so the room is always bright but never burnt.</summary>
        static void Expose()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Gen + "/RoomLook.asset");
            Need(profile, "no look profile");
            Need(profile.TryGet(out ColorAdjustments exposure), "no exposure in the look profile");
            LightProbes.Tetrahedralize();
            var dirs = new[] { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            var got = new Color[dirs.Length];
            float sum = 0;
            int n = 0;
            for (float x = -2.5f; x <= 2.5f; x += 2.5f)
                for (float z = 2; z <= 6; z += 2)
                {
                    LightProbes.GetInterpolatedProbe(new Vector3(x, 1.5f, z), null, out SphericalHarmonicsL2 sh);
                    sh.Evaluate(dirs, got);
                    foreach (var c in got) { sum += Mathf.Max(0, c.grayscale); n++; }
                }
            float light = sum / n;
            Need(light > .005f, "the room is dark: baked light " + light);
            float ev = Mathf.Clamp(Mathf.Log(.75f / light, 2), -5, 3);
            exposure.postExposure.Override(ev);
            EditorUtility.SetDirty(exposure);
            Debug.Log($"ROOM baked light {light:0.000}, exposure {ev:+0.00;-0.00} EV");
        }
    }
}
