#if MAZRAA_URP
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using H = UnityEngine.Rendering.HighDefinition;

/// <summary>
/// The phone picture (URP). The game keeps writing the PC look into HDRP-named volumes (HdrpShim); this blends them the
/// way HDRP would and turns the result into URP: exposure and grade, gradient sky, ambient light, reflections and fog.
/// So a change to the art direction (HdrpLook, DayNightCycle, GraphicsEnhancer) shows on phones without a second copy.
/// It also holds every tier's limits (MobileTier) and lowers the 3D resolution when frames run late.
/// Fog is changed only while cameras draw and put back after: game code always reads its own RenderSettings values.
/// </summary>
[DefaultExecutionOrder(5000)]
public class MobileLook : MonoBehaviour
{
    public static MobileLook Instance { get; private set; }
    /// <summary>HDRP sky radiance -> URP scene colour: 1 / (1.2 x 2^ExposureEV), a constant because URP has the exposure in the grade.</summary>
    public static readonly float SkyScale = 1f / (1.2f * Mathf.Pow(2f, Rp.ExposureEV));
    private const string PresetKey = "mazraa.settings.graphics";

    private struct Frame
    {
        public float ev, comp, postEv, contrast, saturation, temperature, wbTint, bloom, bloomThreshold, bloomScatter, vignette, vignetteSmooth, fogPath, ambient, reflect;
        public Color filter, top, mid, low, fogTint;
        public Vector4 shadows, midtones, highlights;
        public bool fog, clouds;
        public float cloudCover;
    }

    private readonly List<Volume> volumes = new List<Volume>();
    private Frame f;
    private Volume output;
    private ColorAdjustments grade;
    private WhiteBalance balance;
    private Bloom bloom;
    private Vignette vignette;
    private ShadowsMidtonesHighlights smh;
    private Material sky;
    private Cubemap reflection;
    private Color cubeTop, cubeMid, cubeLow;
    private float slowTimer, governorTimer, frameSum;
    private int frameCount;
    private float governor = 1f;   // 0 = minLines .. 1 = lines
    private Material terrainLow, terrainDetail;
    private bool fogHeld, heldFog; private Color heldColor; private float heldDensity;

    /// <summary>Picture height the 3D scene is drawn at now (tests, overlay).</summary>
    public int SceneLines { get; private set; }
    public float PostEV => f.ev;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!PlayerPrefs.HasKey(PresetKey))
        {
            bool vulkan = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan;
            PlayerPrefs.SetInt(PresetKey, MobileTier.Detect(SystemInfo.systemMemorySize, SystemInfo.graphicsDeviceName, vulkan));
        }
        // robot / bug reports: -mazraa-tier 0|1|2 forces a phone tier
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-mazraa-tier" && int.TryParse(args[i + 1], out int t)) PlayerPrefs.SetInt(PresetKey, Mathf.Clamp(t, 0, 2));
        Debug.Log("[Mazraa mobile] " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.systemMemorySize + " MB, " + SystemInfo.graphicsDeviceType + " -> tier " + PlayerPrefs.GetInt(PresetKey));
        if (Instance != null) return;
        var go = new GameObject("Mazraa Mobile Look");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<MobileLook>();
        go.AddComponent<MobileCuller>();
        go.AddComponent<MobileBlobShadows>();
    }

    private ProfilerRecorder draws, passes, triangles, memory;
    private float logTimer = 15f;

    private void OnEnable()
    {
        draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
        RenderPipelineManager.beginContextRendering += BeginDraw;
        RenderPipelineManager.endContextRendering += EndDraw;
        Application.lowMemory += OnLowMemory;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= BeginDraw;
        RenderPipelineManager.endContextRendering -= EndDraw;
        Application.lowMemory -= OnLowMemory;
        RestoreFog();
        draws.Dispose(); passes.Dispose(); triangles.Dispose(); memory.Dispose();
    }

    /// <summary>One line every 30 s in the player log / logcat: what the budgets in MobileTier are checked against.</summary>
    private void LogStats()
    {
        logTimer -= Time.unscaledDeltaTime;
        if (logTimer > 0f) return;
        logTimer = 30f;
        var cull = GetComponent<MobileCuller>();
        Debug.Log("[Mazraa mobile] tier " + MobileTier.Current + " lines " + SceneLines + " draws " + draws.LastValue + " setpass " + passes.LastValue + " tris " + triangles.LastValue
            + " memory " + memory.LastValue / 1048576 + " MB culled " + (cull != null ? cull.Culled : 0));
    }

    private void OnDestroy() { if (Instance == this) Instance = null; if (sky != null) Destroy(sky); if (reflection != null) Destroy(reflection); }

    private static void OnLowMemory()
    {
        QualitySettings.globalTextureMipmapLimit = Mathf.Min(2, QualitySettings.globalTextureMipmapLimit + 1);
        Resources.UnloadUnusedAssets();
    }

    private void Start() { BuildOutput(); BuildSky(); }

    private void BuildOutput()
    {
        var go = new GameObject("Mobile Grade (URP)");
        go.transform.SetParent(transform, false);
        output = go.AddComponent<Volume>();
        output.isGlobal = true; output.priority = 1000f; output.weight = 1f;
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        p.name = "Mobile grade (runtime)";
        p.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
        grade = p.Add<ColorAdjustments>(true);
        balance = p.Add<WhiteBalance>(true);
        vignette = p.Add<Vignette>(true);
        bloom = p.Add<Bloom>(true);
        bloom.maxIterations.Override(4); bloom.downscale.Override(BloomDownscaleMode.Quarter); bloom.highQualityFiltering.Override(false);
        smh = p.Add<ShadowsMidtonesHighlights>(true);
        output.sharedProfile = p;
    }

    private void BuildSky()
    {
        var src = Resources.Load<Material>("Mobile/MobileSky");
        if (src == null || src.shader == null || !src.shader.isSupported) { Debug.LogWarning("[Mazraa mobile] sky material missing"); return; }
        sky = new Material(src) { name = "Mobile Sky (runtime)" };
    }

    // ------------------------------------------------------------------ blending the game's volumes
    private static float L(VolumeParameter<float> p, float from, float w) => p.overrideState ? Mathf.Lerp(from, p.value, w) : from;
    private static Color L(VolumeParameter<Color> p, Color from, float w) => p.overrideState ? Color.Lerp(from, p.value, w) : from;
    private static Vector4 L(VolumeParameter<Vector4> p, Vector4 from, float w) => p.overrideState ? Vector4.Lerp(from, p.value, w) : from;

    private static Frame Defaults() => new Frame
    {
        ev = Rp.ExposureEV, filter = Color.white, bloomScatter = 0.7f, bloomThreshold = 1f, vignetteSmooth = 0.2f, fogPath = 1000f, fogTint = Color.white, ambient = 1f, reflect = 1f,
        top = HdrpLook.SkyZenith / SkyScale, mid = HdrpLook.SkyHorizon / SkyScale, low = HdrpLook.SkyGround / SkyScale,
        shadows = new Vector4(1f, 1f, 1f, 0f), midtones = new Vector4(1f, 1f, 1f, 0f), highlights = new Vector4(1f, 1f, 1f, 0f),
    };

    private void Blend()
    {
        f = Defaults();
        for (int v = 0; v < volumes.Count; v++)
        {
            var vol = volumes[v];
            if (vol == null || !vol.isActiveAndEnabled || !vol.isGlobal || vol == output) continue;
            float w = Mathf.Clamp01(vol.weight);
            var p = vol.sharedProfile;
            if (w <= 0f || p == null) continue;
            var list = p.components;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || !c.active) continue;
                if (c is H.Exposure ex) { f.ev = L(ex.fixedExposure, f.ev, w); f.comp = L(ex.compensation, f.comp, w); }
                else if (c is H.ColorAdjustments ca) { f.postEv = L(ca.postExposure, f.postEv, w); f.contrast = L(ca.contrast, f.contrast, w); f.saturation = L(ca.saturation, f.saturation, w); f.filter = L(ca.colorFilter, f.filter, w); }
                else if (c is H.WhiteBalance wb) { f.temperature = L(wb.temperature, f.temperature, w); f.wbTint = L(wb.tint, f.wbTint, w); }
                else if (c is H.Bloom bl) { f.bloom = L(bl.intensity, f.bloom, w); f.bloomThreshold = L(bl.threshold, f.bloomThreshold, w); f.bloomScatter = L(bl.scatter, f.bloomScatter, w); }
                else if (c is H.Vignette vi) { f.vignette = L(vi.intensity, f.vignette, w); f.vignetteSmooth = L(vi.smoothness, f.vignetteSmooth, w); }
                else if (c is H.ShadowsMidtonesHighlights sm) { f.shadows = L(sm.shadows, f.shadows, w); f.midtones = L(sm.midtones, f.midtones, w); f.highlights = L(sm.highlights, f.highlights, w); }
                else if (c is H.GradientSky gs) { f.top = L(gs.top, f.top, w); f.mid = L(gs.middle, f.mid, w); f.low = L(gs.bottom, f.low, w); }
                else if (c is H.Fog fo) { if (fo.enabled.overrideState) f.fog = fo.enabled.value; f.fogPath = L(fo.meanFreePath, f.fogPath, w); f.fogTint = L(fo.tint, f.fogTint, w); }
                else if (c is H.IndirectLightingController il) { f.ambient = L(il.indirectDiffuseLightingMultiplier, f.ambient, w); f.reflect = L(il.reflectionLightingMultiplier, f.reflect, w); }
                else if (c is H.VolumetricClouds vc)
                {
                    f.clouds = vc.enable.value;
                    f.cloudCover = vc.cloudPreset == H.VolumetricClouds.CloudPresets.Sparse ? 0.35f : vc.cloudPreset == H.VolumetricClouds.CloudPresets.Cloudy ? 0.6f : 0.95f;
                }
            }
        }
    }

    private void RefreshVolumes()
    {
        volumes.Clear();
        foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (v != output) volumes.Add(v);
        volumes.Sort((a, b) => a.priority.CompareTo(b.priority));
    }

    // ------------------------------------------------------------------ per frame
    private void LateUpdate()
    {
        slowTimer -= Time.unscaledDeltaTime;
        bool slow = slowTimer <= 0f;
        if (slow) { slowTimer = 0.5f; RefreshVolumes(); }
        Blend();
        ApplyGrade();
        ApplySkyAndLight();
        Govern();
        LogStats();
        if (slow) { ApplyLimits(); ApplyCameras(); ApplyTerrains(); }
    }

    private void ApplyGrade()
    {
        if (grade == null) return;
        var lim = MobileTier.Limits;
        grade.postExposure.Override(Rp.ExposureEV - f.ev + f.comp + f.postEv);
        grade.contrast.Override(f.contrast); grade.saturation.Override(f.saturation); grade.colorFilter.Override(f.filter);
        balance.temperature.Override(f.temperature); balance.tint.Override(f.wbTint);
        vignette.intensity.Override(f.vignette); vignette.smoothness.Override(Mathf.Max(0.01f, f.vignetteSmooth));
        bloom.active = lim.bloom && f.bloom > 0.001f;
        // the threshold is on scene colour before exposure in URP
        bloom.intensity.Override(f.bloom); bloom.threshold.Override(Mathf.Max(0f, f.bloomThreshold * Mathf.Pow(2f, f.ev - Rp.ExposureEV))); bloom.scatter.Override(Mathf.Clamp01(f.bloomScatter));
        smh.active = lim.hdrGrade;
        smh.shadows.Override(f.shadows); smh.midtones.Override(f.midtones); smh.highlights.Override(f.highlights);
    }

    private void ApplySkyAndLight()
    {
        Color top = Opaque(f.top * SkyScale), mid = Opaque(f.mid * SkyScale), low = Opaque(f.low * SkyScale);
        if (sky != null)
        {
            if (RenderSettings.skybox != sky) RenderSettings.skybox = sky;
            var sun = RenderSettings.sun;
            Vector3 dir = sun != null ? -sun.transform.forward : Vector3.up;
            Color sc = sun != null ? sun.color * sun.intensity : Color.black;
            sky.SetColor("_MzSkyTop", top); sky.SetColor("_MzSkyMid", mid); sky.SetColor("_MzSkyLow", low);
            sky.SetColor("_MzSunColor", new Color(sc.r, sc.g, sc.b, 1f));
            sky.SetVector("_MzSunDir", new Vector4(dir.x, dir.y, dir.z, MobileTier.Limits.clouds && f.clouds ? f.cloudCover : 0f));
        }
        Shader.SetGlobalFloat("_MzInvExposure", Mathf.Pow(2f, f.ev - Rp.ExposureEV));
        RenderSettings.ambientMode = AmbientMode.Custom;
        RenderSettings.ambientProbe = GradientProbe(top * f.ambient, mid * f.ambient, low * f.ambient);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = Mathf.Clamp01(f.reflect);
        if (reflection == null || Far(top, cubeTop) || Far(mid, cubeMid) || Far(low, cubeLow)) PaintReflection(top, mid, low);
    }

    private static Color Opaque(Color c) { c.a = 1f; return c; }
    private static bool Far(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 0.03f * (0.02f + b.r + b.g + b.b);

    /// <summary>Ambient light of the gradient sky as spherical harmonics. The weights are the cosine-weighted share of zenith, horizon and
    /// ground seen by a surface facing up, sideways and down (gradient diffusion 2.2, integrated numerically).</summary>
    public static SphericalHarmonicsL2 GradientProbe(Color top, Color mid, Color low)
    {
        var sh = new SphericalHarmonicsL2();
        for (int c = 0; c < 3; c++)
        {
            float up = 0.07f * mid[c] + 0.93f * top[c], down = 0.07f * mid[c] + 0.93f * low[c], side = 0.28f * mid[c] + 0.36f * (top[c] + low[c]);
            // E(y) = side + b y + k y^2; written in Unity's packing (see GradientProbe test)
            float b = (up - down) * 0.5f, k = (up + down) * 0.5f - side;
            sh[c, 0] = side + k / 3f; sh[c, 1] = b; sh[c, 6] = -k / 6f; sh[c, 8] = -k / 2f;
        }
        return sh;
    }

    private void PaintReflection(Color top, Color mid, Color low)
    {
        const int S = 16;
        if (reflection == null) reflection = new Cubemap(S, TextureFormat.RGBAHalf, true) { name = "Mobile sky reflection", filterMode = FilterMode.Trilinear };
        cubeTop = top; cubeMid = mid; cubeLow = low;
        for (int face = 0; face < 6; face++)
        {
            var px = reflection.GetPixelData<Vector4Half>(0, (CubemapFace)face);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                    float dy = face == 2 ? 1f : face == 3 ? -1f : -v;
                    float up = dy / Mathf.Sqrt(1f + u * u + v * v) * 2.2f;
                    Color c = up < 0f ? Color.Lerp(mid, low, -up) : Color.Lerp(mid, top, up);
                    px[y * S + x] = new Vector4Half(c);
                }
        }
        reflection.Apply(true, false);
        RenderSettings.customReflectionTexture = reflection;
    }

    private struct Vector4Half
    {
        public ushort r, g, b, a;
        public Vector4Half(Color c) { r = Mathf.FloatToHalf(c.r); g = Mathf.FloatToHalf(c.g); b = Mathf.FloatToHalf(c.b); a = Mathf.FloatToHalf(1f); }
    }

    // ------------------------------------------------------------------ fog: only while cameras draw
    private void BeginDraw(ScriptableRenderContext ctx, List<Camera> cams)
    {
        if (fogHeld) return;
        fogHeld = true; heldFog = RenderSettings.fog; heldColor = RenderSettings.fogColor; heldDensity = RenderSettings.fogDensity;
        float farHide = 1.9f / MobileTier.Limits.farClip;   // ~85 % haze at the far clip: the cut-off is not a hard line
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = f.fog ? Mathf.Max(farHide, 1f / Mathf.Max(1f, f.fogPath)) : farHide * 0.6f;
        RenderSettings.fogColor = Opaque(f.mid * SkyScale * f.fogTint);
    }

    private void EndDraw(ScriptableRenderContext ctx, List<Camera> cams) => RestoreFog();

    private void RestoreFog()
    {
        if (!fogHeld) return;
        fogHeld = false; RenderSettings.fog = heldFog; RenderSettings.fogColor = heldColor; RenderSettings.fogDensity = heldDensity;
    }

    // ------------------------------------------------------------------ limits
    public static bool ShadowsOn => MobileShadowDistance > 0f;
    /// <summary>Low draws blobs unless the player turns shadows on by hand.</summary>
    public static float MobileShadowDistance
    {
        get
        {
            float want = GraphicsEnhancer.EffectiveShadowDistance, cap = MobileTier.Limits.shadowDistance;
            if (cap <= 0f) return GameSettings.ShadowQuality > 0 ? Mathf.Min(want, 25f) : 0f;
            return Mathf.Min(want, cap);
        }
    }

    private void ApplyLimits()
    {
        var lim = MobileTier.Limits;
        if (QualitySettings.globalTextureMipmapLimit < lim.mipLimit || Time.frameCount < 5) QualitySettings.globalTextureMipmapLimit = lim.mipLimit;
        if (GameSettings.LodBias <= 0) QualitySettings.lodBias = lim.lodBias;
        if (GameSettings.FpsLimit <= 0) Application.targetFrameRate = lim.fps;
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
        Set(urp.msaaSampleCount, Mathf.Min(lim.msaa, Mathf.Max(1, HdrpSettings.Current.msaaSampleCount)), v => urp.msaaSampleCount = v);
        Set(urp.shadowDistance, MobileShadowDistance, v => urp.shadowDistance = v);
        Set(urp.shadowCascadeCount, Mathf.Clamp(HdrpSettings.Current.shadowCascadeCount, 1, lim.cascades), v => urp.shadowCascadeCount = v);
        Set(urp.mainLightShadowmapResolution, lim.shadowRes, v => urp.mainLightShadowmapResolution = v);
        Set(urp.maxAdditionalLightsCount, lim.lights, v => urp.maxAdditionalLightsCount = v);
        var mode = lim.hdrGrade ? ColorGradingMode.HighDynamicRange : ColorGradingMode.LowDynamicRange;
        if (urp.colorGradingMode != mode) urp.colorGradingMode = mode;
        // the realtime probe AtmosphereLook makes when HDRP is absent re-renders the scene six times: never on a phone
        foreach (var p in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) if (p.mode == ReflectionProbeMode.Realtime && p.enabled) p.enabled = false;
    }

    private static void Set<T>(T now, T want, System.Action<T> write) { if (!EqualityComparer<T>.Default.Equals(now, want)) write(want); }

    private void ApplyCameras()
    {
        var lim = MobileTier.Limits;
        foreach (var cam in Camera.allCameras)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            var hd = cam.GetComponent<H.HDAdditionalCameraData>();
            bool map = cam.targetTexture != null;
            data.renderPostProcessing = !map;
            data.renderShadows = !map;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            bool fxaa = !map && lim.msaa <= 2 && hd != null && hd.antialiasing != H.HDAdditionalCameraData.AntialiasingMode.None;
            data.antialiasing = fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            if (!map && !cam.orthographic) cam.farClipPlane = Mathf.Min(cam.farClipPlane, lim.farClip);
        }
    }

    private void ApplyTerrains()
    {
        var lim = MobileTier.Limits;
        if (terrainLow == null) terrainLow = Resources.Load<Material>("Mobile/TerrainLow");
        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null) continue;
            if (t.heightmapPixelError < lim.pixelError) t.heightmapPixelError = lim.pixelError;
            if (t.basemapDistance > lim.basemap) t.basemapDistance = lim.basemap;
            RefreshBasemap(t);
            // Low: albedo only. The others get their own copy of the game's material, set after RefreshBasemap has taken the mask maps
            // off: a new material is what makes Unity bake the far ground again (SetBaseMapDirty alone left the scene terrain black).
            var want = lim.terrainDetail ? DetailMaterial(t.materialTemplate) : terrainLow;
            if (want != null && t.materialTemplate != want) t.materialTemplate = want;
            if (groundTest) GroundTest(t);
        }
    }

    // "-mazraa-groundtest": the ground drawn in six ways, 20 s each, to see on a device which one takes the sky's light (log: [ground])
    private static readonly bool groundTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mazraa-groundtest") >= 0;
    private int groundWay = -1; private MaterialPropertyBlock groundLight;
    private void GroundTest(Terrain t)
    {
        int way = (int)(Time.unscaledTime / 20f) % 6; bool split = way == 1 || way == 3;
        if (t.drawInstanced == split) t.drawInstanced = !split;
        if (way == 2 || way == 3)
        {
            var v = new Vector4[7]; GroundLook.PackProbe(RenderSettings.ambientProbe, v); if (groundLight == null) groundLight = new MaterialPropertyBlock();
            string[] n = { "unity_SHAr", "unity_SHAg", "unity_SHAb", "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" }; for (int i = 0; i < 7; i++) groundLight.SetVector(n[i], v[i]); t.SetSplatMaterialPropertyBlock(groundLight);
        }
        else t.SetSplatMaterialPropertyBlock(null);
        if (way == 4) { var d = DetailMaterial(t.materialTemplate); if (d != null) t.materialTemplate = d; }
        t.reflectionProbeUsage = way == 5 ? ReflectionProbeUsage.Off : ReflectionProbeUsage.BlendProbes;
        if (way == groundWay) return; groundWay = way; var p = RenderSettings.ambientProbe;
        Debug.Log("[ground] way " + way + " (0 as is, 1 not instanced, 2 fed, 3 fed and not instanced, 4 detail material, 5 no reflections) at " + Time.unscaledTime.ToString("F0") + " s, ambient " + p[0, 0].ToString("F3") + " " + p[1, 0].ToString("F3") + " " + p[2, 0].ToString("F3") + ", sun " + (RenderSettings.sun != null ? RenderSettings.sun.color * RenderSettings.sun.intensity : Color.black) + ", instanced " + t.drawInstanced + ", material " + t.materialTemplate.name + ", layers " + string.Join(" ", System.Array.ConvertAll(t.terrainData.terrainLayers, l => l == null ? "none" : l.name + ":" + (l.diffuseTexture != null ? l.diffuseTexture.name + "/" + l.diffuseTexture.format + "/srgb " + l.diffuseTexture.isDataSRGB : "no picture") + ":" + l.diffuseRemapMax)));
    }

    private Material DetailMaterial(Material now)
    {
        if (terrainDetail == null)
        {
            var src = Resources.Load<Material>(GroundLook.TerrainMaterial);
            if (src == null || src.shader == null || !src.shader.isSupported) return now;
            terrainDetail = new Material(src) { name = "Terrain (phone)" };
        }
        return terrainDetail;
    }

    private struct Dressed { public TerrainLayer layer; public Material material; public int again; }
    private readonly Dictionary<Terrain, Dressed> dressed = new Dictionary<Terrain, Dressed>();

    /// <summary>The far ground is one baked picture per terrain, baked again when the layers change. Phones use the layers without their
    /// mask maps: URP bakes "has a mask, but the mask keyword is off" as fully metallic and smooth (dark, mirror-like far ground),
    /// and four texture reads per pixel are saved.</summary>
    private void RefreshBasemap(Terrain t)
    {
        var data = t.terrainData;
        if (data == null) return;
        dressed.TryGetValue(t, out var d);
        var ls = data.terrainLayers;
        var first = ls != null && ls.Length > 0 ? ls[0] : null;
        if (first != d.layer || t.materialTemplate != d.material) d = new Dressed { layer = first, material = t.materialTemplate, again = 3 };   // textures may still be loading: twice more
        if (ls != null) foreach (var l in ls) if (l != null && l.maskMapTexture != null) { l.maskMapTexture = null; d.again = 3; }
        if (d.again > 0) { data.SetBaseMapDirty(); d.again--; }
        dressed[t] = d;
    }

    /// <summary>Resolution governor: average frame over a second, one small step at a time (a new size reallocates the targets, so at
    /// most every 2 s). The interface is always drawn at full resolution.</summary>
    private void Govern()
    {
        var lim = MobileTier.Limits;
        float dt = Time.unscaledDeltaTime;
        if (dt < 0.25f) { frameSum += dt; frameCount++; }   // loading hitches do not count
        governorTimer += dt;
        if (governorTimer >= 2f && frameCount > 10)
        {
            int target = GameSettings.FpsLimit > 0 ? Mathf.Min(GameSettings.FpsLimit, 60) : lim.fps;
            float ms = frameSum / frameCount * 1000f, goal = 1000f / target;
            if (ms > goal * 1.08f) governor = Mathf.Max(0f, governor - (ms > goal * 1.35f ? 0.4f : 0.2f));
            else if (ms < goal * 1.02f && governor < 1f) governor = Mathf.Min(1f, governor + 0.1f);
            governorTimer = 0f; frameSum = 0f; frameCount = 0;
        }
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
        int shortSide = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
        float lines = Mathf.Lerp(lim.minLines, lim.lines, governor);
        if (GameSettings.RenderScale > 0) lines *= GameSettings.RenderScale / 100f;
        float scale = Mathf.Clamp(Mathf.Round(lines / shortSide * 40f) / 40f, 0.3f, 1f);
        if (Mathf.Abs(urp.renderScale - scale) > 0.001f) urp.renderScale = scale;
        SceneLines = Mathf.RoundToInt(shortSide * scale);
    }
}
#endif
