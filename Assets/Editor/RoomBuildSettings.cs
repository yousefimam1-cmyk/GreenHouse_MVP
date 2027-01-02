using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UnityRoom
{
    public static partial class RoomBuild
    {
        const string Textures = "Assets/Art/Textures/", Props = "Assets/Art/Props/";
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static SerializedObject Manager(string name)
        {
            var o = Unsupported.GetSerializedAssetInterfaceSingleton(name);
            if (!o)
            {
                string file = name == "NavMeshProjectSettings" ? "NavMeshAreas" : name == "PlayerSettings" ? "ProjectSettings" : name;
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath($"ProjectSettings/{file}.asset")) if (a) { o = a; break; }
            }
            Need(o, "no " + name);
            return new SerializedObject(o);
        }

        static SerializedProperty Prop(SerializedObject o, string path)
        {
            var p = o.FindProperty(path);
            Need(p != null, $"{o.targetObject.GetType().Name} has no {path}");
            return p;
        }

        static void Settings()
        {
            PlayerSettings.companyName = "Sample";
            PlayerSettings.productName = "Unity Room";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            Need(Prop(Manager("PlayerSettings"), "activeInputHandler").intValue == 1, "the new Input System is not active");

            // layer for the player's own body, seen only in mirrors
            var tags = Manager("TagManager");
            Prop(tags, "layers").GetArrayElementAtIndex(8).stringValue = "PlayerBody";
            tags.ApplyModifiedPropertiesWithoutUndo();
            Need(LayerMask.NameToLayer("PlayerBody") == 8, "layer PlayerBody not set");

            var nav = Manager("NavMeshProjectSettings");
            var agent = Prop(nav, "m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = .28f;
            agent.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            agent.FindPropertyRelative("agentClimb").floatValue = .1f;
            nav.ApplyModifiedPropertiesWithoutUndo();
            Need(Mathf.Abs(UnityEngine.AI.NavMesh.GetSettingsByID(0).agentRadius - .28f) < .001f, "agent radius not set");

            var normal = Pipeline("Normal", 2, 2048, true);
            var high = Pipeline("High", 4, 4096, false);
            GraphicsSettings.defaultRenderPipeline = high;

            var quality = Manager("QualitySettings");
            var levels = Prop(quality, "m_QualitySettings");
            levels.arraySize = 2;
            for (int i = 0; i < 2; i++) levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue = i == 0 ? "Normal" : "High";
            var first = quality.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; first != null && i < first.arraySize; i++) first.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 1;
            Prop(quality, "m_CurrentQuality").intValue = 1;
            quality.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < 2; i++)
            {
                QualitySettings.SetQualityLevel(i, true);
                QualitySettings.renderPipeline = i == 0 ? normal : high;
                QualitySettings.vSyncCount = 1;
                QualitySettings.lodBias = i == 0 ? 1.2f : 2;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.skinWeights = SkinWeights.FourBones;
                QualitySettings.realtimeReflectionProbes = false;
            }
            Need(string.Join(",", QualitySettings.names) == "Normal,High", "quality levels: " + string.Join(",", QualitySettings.names));

            // makes the URP global settings asset now, its shaders are needed by the bake and the build
            var global = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
            var ensure = global?.GetMethod("Ensure", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            Need(ensure != null, "URP global settings cannot be made");
            Need(ensure.Invoke(null, new object[] { true }) as UnityEngine.Object, "URP global settings missing");

            // runtime scripts find our shaders by name
            var graphics = Manager("GraphicsSettings");
            var always = Prop(graphics, "m_AlwaysIncludedShaders");
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (!shader || !shader.name.StartsWith("UnityRoom/")) continue;
                Need(!ShaderUtil.ShaderHasError(shader), "shader has errors: " + shader.name);
                bool have = false;
                for (int i = 0; i < always.arraySize; i++) have |= always.GetArrayElementAtIndex(i).objectReferenceValue == shader;
                if (have) continue;
                always.arraySize++;
                always.GetArrayElementAtIndex(always.arraySize - 1).objectReferenceValue = shader;
            }
            graphics.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static UniversalRenderPipelineAsset Pipeline(string name, int msaa, int atlas, bool light)
        {
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
            Need(data.postProcessData, "URP PostProcessData.asset not found");
            data.renderingMode = RenderingMode.ForwardPlus;
            AssetDatabase.CreateAsset(data, $"{Gen}/URP_{name}_Renderer.asset");
            ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath);

            var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ssao.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(ssao, data);
            var so = new SerializedObject(ssao);
            Prop(so, "m_Settings.Radius").floatValue = .07f;
            Prop(so, "m_Settings.Intensity").floatValue = .5f;
            Prop(so, "m_Settings.DirectLightingStrength").floatValue = .1f;
            Prop(so, "m_Settings.Falloff").floatValue = 30;
            Prop(so, "m_Settings.Downsample").boolValue = false;
            Prop(so, "m_Settings.Source").intValue = 0; // depth, after opaque: no second pass over every object
            Prop(so, "m_Settings.AfterOpaque").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.rendererFeatures.Add(ssao);
            Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long id), "no id for SSAO");
            var rd = new SerializedObject(data);
            var map = Prop(rd, "m_RendererFeatureMap");
            map.arraySize = 1;
            map.GetArrayElementAtIndex(0).longValue = id;
            rd.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);

            var asset = UniversalRenderPipelineAsset.Create(data);
            asset.supportsHDR = true;
            asset.msaaSampleCount = msaa;
            asset.shadowDistance = 30;
            asset.shadowCascadeCount = 2;
            asset.maxAdditionalLightsCount = 8;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange;
            var a = new SerializedObject(asset);
            Prop(a, "m_MainLightShadowmapResolution").intValue = 2048;
            Prop(a, "m_AdditionalLightShadowsSupported").boolValue = true;
            Prop(a, "m_AdditionalLightsShadowmapResolution").intValue = atlas;
            Prop(a, "m_SoftShadowsSupported").boolValue = true;
            Prop(a, "m_SoftShadowQuality").intValue = (int)SoftShadowQuality.Medium;
            Prop(a, "m_ReflectionProbeBlending").boolValue = true;
            Prop(a, "m_ReflectionProbeBoxProjection").boolValue = true;
            // not used here; every switch left on multiplies the shader variants, and the build time
            foreach (var off in new[] { "m_MainLightShadowsSupported", "m_SupportsLightCookies", "m_EnableLODCrossFade", "m_SupportsTerrainHoles", "m_SupportDataDrivenLensFlare", "m_SupportScreenSpaceLensFlare" })
                Prop(a, off).boolValue = false;
            a.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(asset, $"{Gen}/URP_{name}.asset");
            return asset;
        }

        // ------------------------------------------------------------ materials

        static void Materials()
        {
            foreach (var path in Directory.GetFiles(Textures).Concat(Directory.GetFiles(Props)).Where(f => f.EndsWith(".png") || f.EndsWith(".jpg")))
            {
                var t = AssetImporter.GetAtPath(path.Replace('\\', '/')) as TextureImporter;
                Need(t, "not a texture: " + path);
                var file = Path.GetFileNameWithoutExtension(path);
                t.textureType = file.EndsWith("_n") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.sRGBTexture = file.EndsWith("_c");
                t.alphaSource = file.EndsWith("_m") || file.EndsWith("_c") && path.EndsWith(".png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                t.wrapMode = TextureWrapMode.Repeat;
                t.anisoLevel = 8;
                t.maxTextureSize = 2048;
                t.mipmapEnabled = true;
                t.mipMapsPreserveCoverage = path.Contains("Props") && file.EndsWith("_c") && path.EndsWith(".png");
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.SaveAndReimport();
            }
            mats.Clear();
            Lit("oak", new Color(.9f, .86f, .8f), .8f, "veneer", 1.83f);
            Lit("offwhite", new Color(.86f, .855f, .84f), .4f);
            Lit("green", new Color(.045f, .14f, .1f), .5f);
            Lit("brass", new Color(.95f, .9f, .82f), .9f, "brass", .5f);
            Lit("fabric", new Color(.95f, .94f, .92f), 1, "fabric", .5f);
            Lit("dark", new Color(.05f, .052f, .055f), .5f, null, 1, .2f);
            Lit("tile", new Color(.84f, .85f, .86f), 1, "tile", 2.4f).SetFloat("_OcclusionStrength", .6f);
            mats["tile"].DisableKeyword("_METALLICSPECGLOSSMAP"); // polished: even, clear reflections
            mats["tile"].SetTexture("_MetallicGlossMap", null);
            mats["tile"].SetFloat("_Smoothness", .9f);
            Lit("wall", new Color(.88f, .88f, .88f), 1, "plaster", 1.5f);
            Lit("ceiling", new Color(.84f, .84f, .84f), .15f);
            foreach (var art in new[] { "art1", "art2" }) Lit(art, Color.white, .25f).SetTexture("_BaseMap", Tex(art + "_c"));

            var emit = Lit("emit", new Color(.9f, .88f, .84f), .3f);
            emit.EnableKeyword("_EMISSION");
            emit.SetColor("_EmissionColor", new Color(1f, .95f, .87f) * 2.4f);
            emit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; // light comes from baked lamps, without noise

            var glass = Lit("glass", new Color(.86f, .93f, .91f, .035f), .97f);
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_Blend", 0);
            glass.SetFloat("_SrcBlend", (float)BlendMode.One);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            glass.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.SetFloat("_BlendModePreserveSpecular", 1);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetShaderPassEnabled("DepthOnly", false);
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.renderQueue = (int)RenderQueue.Transparent;
            FurnitureKit.Materials = Mat;
        }

        static Material Mat(string slot)
        {
            Need(mats.TryGetValue(slot, out var m), "no material for slot " + slot);
            return m;
        }

        /// <param name="size">metres for one repeat of the texture (mesh UVs are metres)</param>
        static Material Lit(string name, Color tint, float smooth, string tex = null, float size = 1, float metal = 0)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Need(shader, "URP Lit not found");
            var m = new Material(shader) { name = "Room_" + name, enableInstancing = true };
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", Tex(tex + "_c"));
                m.SetTextureScale("_BaseMap", Vector2.one / size);
                m.SetTexture("_BumpMap", Tex(tex + "_n"));
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_MetallicGlossMap", Tex(tex + "_m"));
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", Tex(tex + "_m"));
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            AssetDatabase.CreateAsset(m, $"{Gen}/{m.name}.mat");
            return mats[name] = m;
        }

        static Texture2D Tex(string name)
        {
            Texture2D t = null;
            foreach (var at in new[] { Textures, Props })
                foreach (var end in new[] { ".png", ".jpg" })
                    if (!t && File.Exists(at + name + end)) t = AssetDatabase.LoadAssetAtPath<Texture2D>(at + name + end);
            Need(t, "texture missing: " + name);
            return t;
        }
    }
}
