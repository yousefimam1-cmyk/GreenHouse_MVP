using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// Runtime graphics upgrade (HDRP 17): a global post-processing volume (bloom, warm grading, vignette; ACES and the sky /
/// exposure live in HdrpLook), SMAA / TAA, longer soft shadows. Each preset is also a quality level with its own HDRP asset
/// (Assets/Settings/HDRP/MazraaHDRP_Low..Ultra: volumetrics, SSR, shadow map size). Three quality presets (Low / Medium / High): shadow distance,
/// render scale, MSAA, post-processing on/off and how much desert dressing is placed. G cycles them; a settings
/// menu can call GraphicsEnhancer.SetPreset(0..3). Saved. Default: High on PC, Low on WebGL and phones.
/// Ultra (graphics makeover): longest shadows, sharpest shadow map, more LOD detail, 256 px reflection probe and the
/// longest grass distance (see AtmosphereLook / FoliageGrass).
/// Exposure budget: the final post-exposure is set in one place (the Brightness volume, highest priority, weight 1)
/// as the preset's small compensation plus Settings > Display > Brightness, clamped to MinExposure..MaxExposure, so
/// presets, bloom, the grade and the heat haze can never stack into a washed-out, over-exposed image. The grade is
/// gentle (contrast +6, bloom 0.4 above 1.1). Accessibility > High-contrast menus only changes menu panels (MenuKit),
/// never anything here.
/// </summary>
public class GraphicsEnhancer : MonoBehaviour
{
    public const int PresetLow = 0, PresetMedium = 1, PresetHigh = 2, PresetUltra = 3;
    public const int PresetCount = 4;
    public static readonly string[] PresetNames = { "Graphics: Low", "Graphics: Medium", "Graphics: High", "Graphics: Ultra" };

    private struct PresetData { public float shadow, scale, volume, dressing; public int msaa; public bool post, smaa; }
    private static readonly PresetData[] presets =
    {
        new PresetData { shadow = 35f, scale = 0.75f, msaa = 1, post = false, smaa = false, volume = 0f,   dressing = 0.35f },
        new PresetData { shadow = 60f, scale = 0.9f,  msaa = 2, post = true,  smaa = false, volume = 0.75f, dressing = 0.7f },
        new PresetData { shadow = 90f, scale = 1f,    msaa = 4, post = true,  smaa = true,  volume = 1f,   dressing = 1f },
        new PresetData { shadow = 150f, scale = 1f,   msaa = 4, post = true,  smaa = true,  volume = 1f,   dressing = 1f },   // Ultra
    };
    /// <summary>
    /// Camera far clip per preset when Settings > View distance is Auto (m). The scene camera's own 500 m cut the
    /// ground off in the middle of the 2.4 km world; Medium and up see past the world's rim onto the horizon ring.
    /// </summary>
    private static readonly float[] presetView = { 1200f, 2000f, 2600f, 3200f };
    /// <summary>Terrain LOD per preset: heightmap pixel error (lower = finer, fewer cracks / popping) and basemap distance.</summary>
    private static readonly float[] presetPixelError = { 8f, 5f, 3f, 2f };
    private static readonly float[] presetBasemap = { 150f, 220f, 280f, 300f };
    private static readonly float[] presetDetail = { 50f, 80f, 120f, 160f };

    public static float PresetViewDistance(int preset) => presetView[Mathf.Clamp(preset, 0, PresetCount - 1)];
    public static float PresetPixelError(int preset) => presetPixelError[Mathf.Clamp(preset, 0, PresetCount - 1)];
    public static float PresetBasemapDistance(int preset) => presetBasemap[Mathf.Clamp(preset, 0, PresetCount - 1)];
    /// <summary>Far clip game cameras get now (Settings > View distance, else the preset's; the open world may raise it).</summary>
    public static float EffectiveViewDistance => GameSettings.ViewDistance > 0 ? GameSettings.ViewDistance : PresetViewDistance(Preset);

    /// <summary>LOD bias per preset when Settings > Level of detail is Auto (multiplies the project's own bias).</summary>
    private static readonly float[] presetLodBias = { 0.7f, 1f, 1.3f, 1.8f };

    /// <summary>Final post-exposure (EV) is always kept inside this range, whatever preset, brightness or weather.</summary>
    public const float MinExposure = -0.5f, MaxExposure = 0.45f;
    /// <summary>Per-preset exposure compensation (EV): High / Ultra grade in HDR and add the reflection probe, so a touch less.</summary>
    private static readonly float[] presetExposure = { 0f, 0f, -0.05f, -0.05f };
    public const float LookContrast = 10f, BloomIntensity = 0.4f, BloomThreshold = 1.1f;

    /// <summary>Post-exposure (EV) for a preset and a Brightness setting (0.5..1.5): linear, +-0.45 EV at the ends, clamped.</summary>
    public static float ExposureFor(int preset, float brightness)
    {
        float ev = presetExposure[Mathf.Clamp(preset, 0, PresetCount - 1)] + (Mathf.Clamp(brightness, 0.5f, 1.5f) - 1f) * 0.9f;
        return Mathf.Clamp(ev, MinExposure, MaxExposure);
    }

    /// <summary>The post-exposure the game applies now (tests).</summary>
    public float AppliedExposure => brightness != null ? brightness.postExposure.value : 0f;
    /// <summary>Weight of the main look volume now (tests).</summary>
    public float LookWeight => volume != null ? volume.weight : 0f;
    public float AppliedContrast => grade != null ? grade.contrast.value : 0f;
    public float AppliedBloom => bloom != null && bloom.active ? bloom.intensity.value : 0f;

    public static GraphicsEnhancer Instance { get; private set; }
    /// <summary>Current preset: 0 Low, 1 Medium, 2 High, 3 Ultra.</summary>
    public static int Preset { get; private set; } = 2;
    /// <summary>Kept for older callers: true on the High preset.</summary>
    public static bool High => Preset >= 2;
    /// <summary>Post-processing enabled by the current preset.</summary>
    public static bool PostEnabled => presets[Preset].post;
    /// <summary>0..1 multiplier for decorative props (DesertDressing reads it when it builds); Settings > Graphics > Foliage overrides it.</summary>
    public static float DressingDensity => GameSettings.FoliageDensity >= 0 ? GameSettings.FoliageDensity / 100f : presets[Preset].dressing;
    /// <summary>Raised after the preset changes (other systems can rebuild or rescale).</summary>
    public static event System.Action<int> PresetChanged;

    private Volume volume, brightnessVolume;
    private Bloom bloom;
    private MotionBlur motionBlur;
    private DepthOfField depthOfField;
    private ColorAdjustments brightness;
    private ColorAdjustments grade;      // region colour grade (RegionLook)
    private WhiteBalance balance;
    private ShadowsMidtonesHighlights shade;
    // Pipeline values (HdrpSettings.Current) and the quality level at start, restored on exit.
    private HdrpSettings urpAsset;
    private int origShadowRes = -1, origQuality = -1;
    private int origMsaa; private float origScale, origShadow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { PresetChanged = null; Instance = null; Preset = 2; camOrig.Clear(); lastDensity = -1f; origLodBias = -1f; }

    /// <summary>Default preset for this device when nothing is saved.</summary>
    public static int DefaultPreset()
    {
        if (Application.isMobilePlatform) return PresetLow;
        if (Application.platform == RuntimePlatform.WebGLPlayer) return PresetLow;
        return AutoQuality.Guess();
    }

    private void Awake() => Instance = this;
    private void OnEnable() => GameEvents.RegionChanged += OnRegion;
    private void OnDisable() => GameEvents.RegionChanged -= OnRegion;
    private void OnRegion(string regionId) => ApplyRegionGrade();

    /// <summary>Colour grade of the current map: warm desert in Najd, greener and cooler on the Nile Delta (RegionLook).</summary>
    public void ApplyRegionGrade()
    {
        var look = Regions.Look;
        if (grade != null) { grade.saturation.Override(look.saturation); if (!PhysicalSky.On) grade.contrast.Override(LookContrast); }
        bool real = PhysicalSky.On;   // the real sky and the land below it already carry the warmth: a strong warm grade turned the blue sky grey
        if (balance != null) balance.temperature.Override(look.temperature * (real ? 0.3f : 1f));
        if (shade != null) shade.shadows.Override(real ? new Vector4(1.02f, 1f, 0.98f, 0f) : new Vector4(1.07f, 1f, 0.89f, 0.01f));
    }

    /// <summary>Hard light at noon, soft at dusk and at night (the real sky only; 0..1).</summary>
    public void DayContrast(float k)
    {
        float c = LookContrast - 4f * (1f - k); if (grade != null && Mathf.Abs(grade.contrast.value - c) > 0.2f) grade.contrast.Override(c);
    }

    /// <summary>Saturation of the post-processing grade now (tests).</summary>
    public float GradeSaturation => grade != null ? grade.saturation.value : 0f;

    private void Start()
    {
        Instance = this;
        HdrpLook.Ensure();
        urpAsset = HdrpSettings.Current;
        if (urpAsset != null) { origMsaa = urpAsset.msaaSampleCount; origScale = urpAsset.renderScale; origShadow = urpAsset.shadowDistance; }
        origQuality = QualitySettings.GetQualityLevel();
        // The Settings menu (GameSettings, PlayerPrefs) is the source of truth; the old save keys are only a fallback.
        int saved = PlayerPrefs.HasKey("mazraa.settings.graphics") ? PlayerPrefs.GetInt("mazraa.settings.graphics") : SaveData.GetInt("mazraa.gfxPreset", -1);
        if (saved < 0) saved = SaveData.GetInt("mazraa.gfxHigh", -1) == 0 ? PresetLow : (SaveData.GetInt("mazraa.gfxHigh", -1) == 1 ? PresetHigh : DefaultPreset());
        Preset = Mathf.Clamp(saved, 0, PresetCount - 1);
        BuildVolume();
        BuildSettingsVolumes();
        Apply();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (origQuality >= 0 && origQuality != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(origQuality, true);
        if (urpAsset == null) return;
        urpAsset.msaaSampleCount = origMsaa;
        urpAsset.renderScale = origScale;
        urpAsset.shadowDistance = origShadow;
        if (origShadowRes > 0) urpAsset.mainLightShadowmapResolution = origShadowRes;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !NetSession.Typing && kb.gKey.wasPressedThisFrame)
        {
            AutoQuality.PlayerChose();
            SetPreset((Preset + 1) % PresetCount);
            if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T(PresetNames[Preset]));
        }
    }

    /// <summary>Switch quality preset (0 Low, 1 Medium, 2 High, 3 Ultra). Saved; safe to call before the game has started.</summary>
    public static void SetPreset(int preset)
    {
        int next = Mathf.Clamp(preset, 0, PresetCount - 1);
        bool changed = next != Preset;
        Preset = next;
        SaveData.SetInt("mazraa.gfxPreset", Preset);
        SaveData.SetInt("mazraa.gfxHigh", Preset >= 2 ? 1 : 0);
        PlayerPrefs.SetInt("mazraa.settings.graphics", Preset);   // keep the Settings menu in step (G key)
        SaveData.Save();
        if (Instance != null) Instance.Apply();
        if (changed) PresetChanged?.Invoke(Preset);   // settings saves call this often: only rebuild on a real change
    }

    /// <summary>Show a preset without saving it (performance report); Preview(the old one) goes back.</summary>
    public static void Preview(int preset)
    {
        int next = Mathf.Clamp(preset, 0, PresetCount - 1); bool changed = next != Preset;
        Preset = next;
        if (Instance != null) Instance.Apply();
        if (changed) PresetChanged?.Invoke(Preset);
    }

    private void BuildVolume()
    {
        var go = new GameObject("Mazraa Post Processing");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Mazraa Look (runtime)";

        // ACES tonemapping is in HdrpLook's environment volume (weight 1 on every preset, so Low is tonemapped too)
        bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(BloomIntensity);
        bloom.threshold.Override(BloomThreshold);
        bloom.scatter.Override(0.6f);
        var color = profile.Add<ColorAdjustments>(true);
        // no exposure here: the Brightness volume owns the final exposure (ExposureFor); a gentle contrast
        color.contrast.Override(LookContrast);
        color.saturation.Override(18f);
        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(4f);   // the sun and sky carry the warmth now
        grade = color; balance = wb;
        ApplyRegionGrade();
        // shade is lit by a blue sky alone: give the dark end back the warmth that sand and walls would bounce into it
        shade = profile.Add<ShadowsMidtonesHighlights>(true);
        ApplyRegionGrade();
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.18f);
        vig.smoothness.Override(0.45f);
        volume.sharedProfile = profile;
    }

    private void Apply()
    {
        var p = presets[Preset];
        if (volume != null) volume.weight = p.volume;
        SelectQualityLevel(Preset);
        if (urpAsset == null)
        {
            urpAsset = HdrpSettings.Current;
            if (urpAsset != null) { origMsaa = urpAsset.msaaSampleCount; origScale = urpAsset.renderScale; origShadow = urpAsset.shadowDistance; }
        }
        if (urpAsset != null)
        {
            urpAsset.msaaSampleCount = EffectiveMsaa;
            urpAsset.renderScale = EffectiveRenderScale;
            urpAsset.shadowDistance = EffectiveShadowDistance;
        }
        ApplySettingsOverrides();
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) { ConfigureCamera(cam); ConfigureView(cam); }
        foreach (var t in Terrain.activeTerrains ?? new Terrain[0]) ConfigureTerrain(t);
        ApplyRenderScale();
        if (HdrpLook.Instance != null) HdrpLook.Instance.MarkDirty();
    }

    /// <summary>Quality level = preset (Low, Medium, High, Ultra), each with its own HDRP asset. No-op when the project has fewer levels.</summary>
    public static void SelectQualityLevel(int preset)
    {
        var names = QualitySettings.names;
        if (names == null || names.Length < PresetCount) return;
        int level = Mathf.Clamp(preset, 0, names.Length - 1);
        if (QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
    }

    private static bool scalerSet;
    /// <summary>Render scale through HDRP dynamic resolution (enabled in every MazraaHDRP asset, 50..100 %).</summary>
    private static void ApplyRenderScale()
    {
        if (scalerSet) return;
        scalerSet = true;
        DynamicResolutionHandler.SetDynamicResScaler(() => DynamicResolution.Scale(EffectiveRenderScale) * 100f, DynamicResScalePolicyType.ReturnsPercentage);   // + adaptive target FPS (Settings > Display)
    }

    /// <summary>Turn on post-processing and anti-aliasing for a camera (also used by the truck camera).</summary>
    public static void ConfigureCamera(Camera cam)
    {
        if (cam == null || cam.targetTexture != null) return;   // minimap / render-texture cameras stay plain
        var data = cam.GetComponent<HDAdditionalCameraData>();
        if (data == null) data = cam.gameObject.AddComponent<HDAdditionalCameraData>();
        if (data == null) return;
        // HDRP always runs post (exposure + tonemapping); Low turns the look volume off instead (weight 0).
        int aa = EffectiveAntialiasing;
        data.antialiasing = aa >= 3 ? HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing
            : aa == 2 ? HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing
            : aa == 1 ? HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing : HDAdditionalCameraData.AntialiasingMode.None;
        data.SMAAQuality = HDAdditionalCameraData.SMAAQualityLevel.High;
        data.allowDynamicResolution = true;
        data.stopNaNs = true;   // one broken pixel would spread through the bloom and blacken the whole picture for a frame
    }

    // ================================================================== Settings > Graphics / Display overrides
    // Each option is -1 / 0 = Auto (the preset's value) or the player's own choice (GameSettingsOptions.cs).

    /// <summary>Shadow distance in metres after Settings (0 = shadows off).</summary>
    public static float EffectiveShadowDistance
    {
        get
        {
            int q = GameSettings.ShadowQuality;
            if (q == 0) return 0f;
            if (GameSettings.ShadowDistance > 0) return GameSettings.ShadowDistance;
            return presets[Preset].shadow * (q == 1 ? 0.6f : q == 2 ? 0.85f : 1f);
        }
    }
    public static float EffectiveRenderScale => GameSettings.RenderScale > 0 ? GameSettings.RenderScale / 100f : presets[Preset].scale;
    public static int EffectiveMsaa => GameSettings.AntiAliasing < 0 ? presets[Preset].msaa : GameSettings.AntiAliasing == 3 ? 4 : 1;
    /// <summary>0 none, 1 FXAA, 2 SMAA (3 = MSAA + SMAA).</summary>
    public static int EffectiveAntialiasing
    {
        get
        {
            if (GameSettings.AntiAliasing >= 0) return GameSettings.AntiAliasing;
            var p = presets[Preset];
            return p.smaa ? 2 : p.post ? 1 : 0;
        }
    }
    public static bool BloomOn => GameSettings.Bloom;
    public static bool MotionBlurOn => GameSettings.MotionBlur && !GameSettings.ReduceMotion;
    public static bool DepthOfFieldOn => GameSettings.DepthOfField && !GameSettings.ReduceMotion;

    private static float lastDensity = -1f, origLodBias = -1f;
    private static readonly System.Collections.Generic.Dictionary<Camera, Vector2> camOrig = new System.Collections.Generic.Dictionary<Camera, Vector2>();

    /// <summary>Re-apply after a Settings change (also works before the enhancer exists, e.g. QualitySettings).</summary>
    public static void ApplyOverrides()
    {
        if (Instance != null) Instance.Apply();
        else ApplyQuality();
        float d = DressingDensity;
        if (lastDensity >= 0f && Mathf.Abs(d - lastDensity) > 0.001f) PresetChanged?.Invoke(Preset);   // DesertDressing rebuilds
        lastDensity = d;
    }

    private static void ApplyQuality()
    {
        int q = GameSettings.ShadowQuality < 0 ? Preset + 1 : GameSettings.ShadowQuality;   // Low preset = low shadows
        QualitySettings.shadows = q == 0 ? UnityEngine.ShadowQuality.Disable : q == 1 ? UnityEngine.ShadowQuality.HardOnly : UnityEngine.ShadowQuality.All;
        QualitySettings.shadowResolution = q <= 1 ? UnityEngine.ShadowResolution.Low : q == 2 ? UnityEngine.ShadowResolution.Medium : q == 3 ? UnityEngine.ShadowResolution.High : UnityEngine.ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = EffectiveShadowDistance;
        // HDRP ignores QualitySettings shadows: the shadow map size goes on the sun (HDAdditionalLightData), the distance
        // into HdrpLook's HDShadowSettings, and shadows off turns the sun's shadows off.
        var urp = Instance != null ? Instance.urpAsset : null;
        if (urp != null)
        {
            if (Instance.origShadowRes < 0) Instance.origShadowRes = urp.mainLightShadowmapResolution;
            urp.mainLightShadowmapResolution = q <= 1 ? 1024 : q == 2 ? 2048 : 4096;
            HdrpLook.SetSunShadowResolution(RenderSettings.sun, urp.mainLightShadowmapResolution);
        }
        if (q == 0 && RenderSettings.sun != null) RenderSettings.sun.shadows = LightShadows.None;
        if (origLodBias < 0f) origLodBias = QualitySettings.lodBias;
        QualitySettings.lodBias = GameSettings.LodBias > 0 ? GameSettings.LodBias / 100f : origLodBias * presetLodBias[Mathf.Clamp(Preset, 0, PresetCount - 1)];
    }

    private void BuildSettingsVolumes()
    {
        if (volume != null && volume.sharedProfile != null)
        {
            depthOfField = volume.sharedProfile.Add<DepthOfField>(true);
            depthOfField.focusMode.Override(DepthOfFieldMode.Manual);
            depthOfField.farFocusStart.Override(80f);
            depthOfField.farFocusEnd.Override(300f);
        }
        // Brightness works on every preset (its own volume, always weight 1).
        var go = new GameObject("Mazraa Brightness");
        go.transform.SetParent(transform, false);
        brightnessVolume = go.AddComponent<Volume>();
        brightnessVolume.isGlobal = true;
        brightnessVolume.priority = 60f;
        brightnessVolume.weight = 1f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Mazraa Brightness (runtime)";
        brightness = profile.Add<ColorAdjustments>(true);
        motionBlur = profile.Add<MotionBlur>(true); motionBlur.maximumVelocity.Override(60f); motionBlur.minimumVelocity.Override(4f);   // here, not in the look volume: that one weighs 0 on Low
        brightnessVolume.sharedProfile = profile;
    }

    private void ApplySettingsOverrides()
    {
        ApplyQuality();
        if (bloom != null) bloom.active = BloomOn;
        if (motionBlur != null) motionBlur.intensity.Override(MotionBlurOn ? 0.2f : 0f);   // switched off as a component, HDRP's own default of 0.5 came through: blur with the setting off
        if (depthOfField != null) depthOfField.active = DepthOfFieldOn;
        if (brightness != null) brightness.postExposure.Override(ExposureFor(Preset, GameSettings.Brightness));
        if (HdrpLook.Instance != null) HdrpLook.Instance.MarkDirty();   // SSAO follows Settings > Ambient occlusion there
    }

    /// <summary>Settings > Controls > Field of view and Graphics > View distance for perspective game cameras (minimap / menu cameras untouched).</summary>
    public static void ConfigureView(Camera cam)
    {
        if (cam == null || cam.targetTexture != null || cam.orthographic || cam.name.Contains("Menu")) return;
        Vector2 orig;
        if (!camOrig.TryGetValue(cam, out orig)) { orig = new Vector2(cam.fieldOfView, cam.farClipPlane); camOrig[cam] = orig; }
        cam.fieldOfView = GameSettings.CameraFov > 0 ? GameSettings.CameraFov : orig.x;
        float world = OpenWorld.Instance != null ? OpenWorld.Instance.ViewDistance : 0f;
        cam.farClipPlane = GameSettings.ViewDistance > 0 ? GameSettings.ViewDistance : Mathf.Max(orig.y, EffectiveViewDistance, world);
    }

    /// <summary>Terrain LOD of the current preset (scene terrain and open-world tiles).</summary>
    public static void ConfigureTerrain(Terrain t)
    {
        if (t == null) return;
        t.heightmapPixelError = PresetPixelError(Preset);
        t.basemapDistance = PresetBasemapDistance(Preset);
        t.detailObjectDistance = Mathf.Max(t.detailObjectDistance, presetDetail[Mathf.Clamp(Preset, 0, PresetCount - 1)]);
    }
}
