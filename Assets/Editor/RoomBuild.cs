using System;
using System.Collections.Generic;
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
                directSampleCount = 32,
                indirectSampleCount = 192,
                environmentSampleCount = 64,
                lightmapPadding = 2,
                lightmapMaxSize = 2048,
                maxBounces = 3,
                ao = true,
                aoMaxDistance = .3f,
                prioritizeView = false
            };
            AssetDatabase.CreateAsset(s, Gen + "/RoomLight.lighting");
            Lightmapping.lightingSettings = s;
            Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "scene not saved");

            var clock = System.Diagnostics.Stopwatch.StartNew();
            var real = Plain();
            Debug.Log($"ROOM bake 1/3 plain materials {clock.Elapsed.TotalSeconds:0.0} s, {real.Count} parts");
            clock.Restart();
            bool baked;
            using (Watchdog(15)) baked = Lightmapping.Bake();
            Debug.Log($"ROOM bake 2/3 light and probes {clock.Elapsed.TotalSeconds:0.0} s");
            clock.Restart();
            foreach (var pair in real) pair.Key.sharedMaterials = pair.Value;
            Need(baked, "light bake failed");

            // lamps that stay on at run time: direct light in proportion to the baked light
            foreach (var l in GameObject.Find("Lamps").GetComponentsInChildren<Light>()) if (l.lightmapBakeType == LightmapBakeType.Mixed) l.intensity = (l.shadows == LightShadows.None ? 1.5f : 4.5f) * Target;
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
            Debug.Log($"ROOM bake 3/3 exposure and saving {clock.Elapsed.TotalSeconds:0.0} s");
            Debug.Log($"ROOM {maps.Length} lightmaps, {probes.count} probes");
        }

        /// <summary>Wanted mean baked light at eye height; white cloth under a lamp then stays below 85% on screen.</summary>
        const float Target = .42f;

        /// <summary>The baker gets one flat colour per material, no textures: large ones made it run for 40 minutes.</summary>
        static Dictionary<MeshRenderer, Material[]> Plain()
        {
            var real = new Dictionary<MeshRenderer, Material[]>();
            var flat = new Dictionary<Material, Material>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if ((GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) == 0) continue;
                real[r] = r.sharedMaterials;
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                {
                    if (flat.TryGetValue(m, out var f)) return f;
                    f = new Material(m.shader) { name = "Flat_" + m.name };
                    var c = m.GetColor("_BaseColor").linear * Mean(m.GetTexture("_BaseMap"));
                    c.a = 1;
                    f.SetColor("_BaseColor", c.gamma);
                    AssetDatabase.CreateAsset(f, $"{Gen}/{f.name}.mat");
                    return flat[m] = f;
                }).ToArray();
            }
            return real;
        }

        static Color Mean(Texture t)
        {
            var path = t ? AssetDatabase.GetAssetPath(t) : "";
            if (!File.Exists(path)) return Color.white;
            var copy = new Texture2D(2, 2);
            Need(copy.LoadImage(File.ReadAllBytes(path)), "cannot read " + path);
            var p = copy.GetPixels32();
            var sum = Color.clear;
            int n = 0;
            for (int i = 0; i < p.Length; i += 211, n++) sum += ((Color)p[i]).linear;
            UnityEngine.Object.DestroyImmediate(copy);
            return sum / n;
        }

        /// <summary>The bake blocks the main thread, so a second thread ends the editor when it hangs (batch mode only).</summary>
        static IDisposable Watchdog(int minutes)
        {
            bool batch = Application.isBatchMode;
            return new System.Threading.Timer(_ =>
            {
                if (!batch) return;
                Console.WriteLine($"ROOM BUILD FAILED: light bake ran over {minutes} min");
                Console.Out.Flush();
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }, null, minutes * 60000, System.Threading.Timeout.Infinite);
        }

        static float Level()
        {
            LightProbes.Tetrahedralize();
            Need(LightmapSettings.lightProbes, "no light probes");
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
            Need(light > .002f, "the room is dark: baked light " + light);
            return light;
        }

        /// <summary>Small correction for what the scaling missed.</summary>
        static void Expose()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Gen + "/RoomLook.asset");
            Need(profile, "no look profile");
            Need(profile.TryGet(out ColorAdjustments exposure), "no exposure in the look profile");
            float light = Level(), ev = Mathf.Clamp(Mathf.Log(Target / light, 2), -5, 3);
            exposure.postExposure.Override(ev);
            EditorUtility.SetDirty(exposure);
            Debug.Log($"ROOM baked light {light:0.000}, exposure {ev:+0.00;-0.00} EV");
        }
    }
}
