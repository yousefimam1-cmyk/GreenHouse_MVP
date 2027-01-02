using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// Pipeline values the game drives at runtime (they lived on the URP asset before the HDRP switch). GraphicsEnhancer and
/// AtmosphereLook write them; HdrpLook pushes them into HDRP every frame. Tests read them.
/// </summary>
public class HdrpSettings
{
    public float renderScale = 1f, shadowDistance = 90f;
    /// <summary>Kept for the Settings menu (MSAA choice); HDRP uses post AA (SMAA / TAA) instead, see GraphicsEnhancer.ConfigureCamera.</summary>
    public int msaaSampleCount = 1;
    public int mainLightShadowmapResolution = 2048, shadowCascadeCount = 4;
    /// <summary>High / Ultra grade in HDR (URP's colour grading mode); HDRP always grades in HDR, so this only gates the extra grade.</summary>
    public bool hdrGrading = true;

    public static HdrpSettings Current = new HdrpSettings();
}

/// <summary>
/// HDRP environment and per-preset rendering features (one global volume, priority 10, weight 1 on every preset):
/// - gradient sky coloured by DayNightCycle, dynamic sky ambient (VisualEnvironment), volumetric clouds (Medium+), height fog from RenderSettings.fog / density /
///   colour (the weather and events keep using RenderSettings; volumetric fog on High+);
/// - exposure matched to the sun (ExposureForSun, written as HDRP fixed exposure every frame, identical on every preset so
///   Ultra is never darker than High): Rp.ExposureEV (a 1-lux sun reads like the old URP sun 1) plus log2 of the scene's sun
///   scale (a physical 100 000 lux sun gets EV ~14.5), slightly brighter than the URP calibration, and a partial night /
///   bad-weather adaptation with a floor (moonlit nights stay playable, still darker than day); neutral tonemapping;
/// - indirect (sky) diffuse lift (IndirectLightingController): HDRP's physical sky ambient is much weaker than the old URP
///   flat ambient, so shadows and interiors went near black; a little more at night (moonlight);
/// - SSAO (Medium+, Settings > Ambient occlusion), contact shadows and SSR (High+), shadow distance / cascades from HdrpSettings.
/// The quality level (and its HDRP asset Assets/Settings/HDRP/MazraaHDRP_*) follows GraphicsEnhancer.Preset.
/// Brightness and the look grade stay in GraphicsEnhancer's volumes (higher priority, ColorAdjustments.postExposure).
/// </summary>
public class HdrpLook : MonoBehaviour
{
    public static HdrpLook Instance { get; private set; }
    public const float FogMaxHeight = 250f, MinFogDistance = 25f, MaxFogDistance = 6000f;
    /// <summary>Day exposure a touch brighter than the URP calibration (HDRP's sky ambient is darker than URP's flat ambient).</summary>
    public const float DayLiftEV = 0.25f;   // the gradient sky now lights the shadows (dynamic sky ambient), so the sun needs less
    /// <summary>Night / bad weather: exposure follows this fraction of the light drop, at most MaxNightLiftEV (the floor).</summary>
    public const float NightAdapt = 0.55f, MaxNightLiftEV = 1.9f;
    /// <summary>Hard range of the exposure (EV100) whatever the sun: covers the legacy 1-lux scale and a physical 100 000 lux sun.</summary>
    public const float MinExposureEV = -8f, MaxExposureEV = 16f;
    /// <summary>Indirect diffuse (sky ambient) multiplier at clear noon and at night.</summary>
    public const float AmbientDay = 1f, AmbientNight = 1.2f;   // 1.25 turned the whole frame white at full sun on the software renderer: keep 1

    /// <summary>The scene sun's intensity at clear noon (DayNightCycle / WorldClock record it): 1 on the legacy scale, ~100000 lux physical.</summary>
    public static float SunReference { get; private set; } = 1f;
    public static void SetSunReference(float intensity) { if (intensity > 0f && !float.IsNaN(intensity)) SunReference = intensity; }

    /// <summary>Exposure (EV100) for a sun intensity, given the scene's clear-noon sun intensity (same on every preset).</summary>
    public static float ExposureForSun(float sun, float reference)
    {
        reference = Mathf.Max(1e-4f, reference);
        float rel = Log2(Mathf.Max(1e-6f, sun) / reference);   // 0 clear noon, ~-2.2 moonlight, -1.2 rain, +0.26 heatwave
        float adapt = rel >= 0f ? rel * 0.5f : Mathf.Max(rel * NightAdapt, -MaxNightLiftEV);
        return Mathf.Clamp(Rp.ExposureEV - DayLiftEV + Log2(reference) + adapt, MinExposureEV, MaxExposureEV);
    }

    /// <summary>Indirect diffuse multiplier for a sun intensity (more at night so moonlit shadows are not black).</summary>
    public static float AmbientForSun(float sun, float reference) => Mathf.Lerp(AmbientNight, AmbientDay, Mathf.Clamp01(sun / Mathf.Max(1e-4f, reference)));

    private static float Log2(float v) => (float)System.Math.Log(v, 2.0);
    private static float CurrentSun() { if (LightLevel > 0f) return LightLevel; var s = RenderSettings.sun; return s != null && s.enabled ? s.intensity : SunReference; }

    /// <summary>Smooth light level of the scene (sun scale; DayNightCycle writes it). Exposure follows this instead of the light itself,
    /// so the sun -> moon hand-over at the horizon (light at zero) never swings the exposure. 0 = not set (use the sun).</summary>
    public static float LightLevel { get; private set; }
    public static void SetLightLevel(float level) { LightLevel = float.IsNaN(level) ? 0f : Mathf.Max(0f, level); }

    /// <summary>Sky colours as they should look on screen (linear): zenith, horizon, and the ground half that lights objects from below.</summary>
    public static Color SkyZenith { get; private set; } = new Color(0.04f, 0.19f, 0.7f);
    public static Color SkyHorizon { get; private set; } = new Color(0.27f, 0.5f, 0.85f);
    public static Color SkyGround { get; private set; } = new Color(0.16f, 0.12f, 0.08f);
    public static void SetSky(Color zenith, Color horizon, Color ground) { SkyZenith = zenith; SkyHorizon = horizon; SkyGround = ground; }
    /// <summary>Clear air sees further than the old fog numbers (they were tuned on a washed-out image).</summary>
    public const float FogReach = 2.4f;

    /// <summary>The exposure the game wants now (the sun as it is lit this frame).</summary>
    public static float TargetExposureEV => Mathf.Clamp(ExposureForSun(CurrentSun(), SunReference) - PhysicalSky.TwilightEV, MinExposureEV, MaxExposureEV);
    public static float TargetAmbient => PhysicalSky.On ? Mathf.Lerp(PhysicalSky.ShadeNight, PhysicalSky.ShadeDay, Mathf.Clamp01(CurrentSun() / Mathf.Max(1e-4f, SunReference) * 2f - 0.3f)) : AmbientForSun(CurrentSun(), SunReference);

    public Volume Environment { get; private set; }
    public float AppliedExposureEV => exposure != null ? exposure.fixedExposure.value : 0f;
    public bool CloudsOn => clouds != null && clouds.enable.value;
    public bool VolumetricFogOn => fog != null && fog.enableVolumetricFog.value;
    public bool SsaoOn => ssao != null && ssao.active;
    public bool ContactShadowsOn => contact != null && contact.enable.value;
    public bool SsrOn => ssr != null && ssr.enabled.value;
    public float AppliedAmbient => indirect != null ? indirect.indirectDiffuseLightingMultiplier.value : 1f;
    public float FogDistance => fog != null ? fog.meanFreePath.value : 0f;
    public bool FogOn => fog != null && fog.enabled.value;

    private Exposure exposure;
    private GradientSky sky;
    private Color skyTop, skyMid, skyLow;
    private IndirectLightingController indirect;
    private Fog fog;
    private VolumetricClouds clouds;
    private ScreenSpaceAmbientOcclusion ssao;
    private ContactShadows contact;
    private ScreenSpaceReflection ssr;
    private HDShadowSettings shadows;
    private VisualEnvironment env;
#if !MAZRAA_URP
    /// <summary>HDRP's physically based sky (PhysicalSky drives it), and light bounced between the surfaces on screen (High, Ultra).</summary>
    public PhysicallyBasedSky RealSky { get; private set; }
    public GlobalIllumination Bounce { get; private set; }
    /// <summary>First quality level with bounced light: it costs about as much as everything else this look added, so only Ultra.</summary>
    public static int BounceFrom = 3;
    public static bool BounceAllowed = true, CloudShadows = true;
#endif
    private bool realWas;
    private int lastPreset = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; HdrpSettings.Current = new HdrpSettings(); SunReference = 1f; LightLevel = 0f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Ensure();
        // the pipeline (and its default sky) is made just before the first picture: put ours in before anything is drawn
        RenderPipelineManager.activeRenderPipelineCreated -= OnPipeline; RenderPipelineManager.activeRenderPipelineCreated += OnPipeline;
    }
    private static void OnPipeline() { if (Instance != null) Instance.OwnDefaults(); }

    /// <summary>Create the environment once (survives scene loads; the menu gets the same sky and exposure).</summary>
    public static HdrpLook Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Mazraa HDRP Environment");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<HdrpLook>();
        Instance.Build();
        return Instance;
    }

    private void Awake() { if (Instance == null) Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Build()
    {
        if (Environment != null) return;
        Environment = gameObject.AddComponent<Volume>();
        Environment.isGlobal = true;
        Environment.priority = 10f;
        Environment.weight = 1f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Mazraa HDRP environment (runtime)";

        env = profile.Add<VisualEnvironment>(true);
        // A painted gradient sky the day / night cycle colours (dawn, noon, dusk, night): one coherent, stylised sky on every
        // preset. Dynamic ambient: the sky lights the shadows (the default, Static, read an empty baked probe = black shadows).
        env.skyType.Override((int)SkyType.Gradient);
        env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        env.cloudType.Override(0);   // volumetric clouds are their own override, not a cloud layer
        sky = profile.Add<GradientSky>(true);
        sky.gradientDiffusion.Override(2.2f);
        sky.multiplier.Override(1f);
        sky.exposure.Override(0f);

#if !MAZRAA_URP
        RealSky = profile.Add<PhysicallyBasedSky>(false);
        RealSky.type.Override(PhysicallyBasedSkyModel.EarthAdvanced);
        RealSky.atmosphericScattering.Override(true);   // aerial perspective: far things take the colour of the air
        RealSky.aerosolAnisotropy.Override(0.76f);
        RealSky.updateMode.Override(EnvironmentUpdateMode.Realtime); RealSky.updatePeriod.Override(0.4f);   // the sky's light on the land follows in small steps, not every frame
        Bounce = profile.Add<GlobalIllumination>(false);
        Bounce.enable.Override(false); Bounce.tracing.Override(RayCastingMode.RayMarching); Bounce.fullResolutionSS.Override(false);
#endif

        clouds = profile.Add<VolumetricClouds>(true);
        clouds.enable.Override(true);
        // Najd: a clear sky with a few clouds (the preset writes the values; they must also be marked as overrides)
        clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
        clouds.densityMultiplier.overrideState = true; clouds.shapeFactor.overrideState = true; clouds.erosionFactor.overrideState = true;
        clouds.shapeScale.overrideState = true; clouds.erosionScale.overrideState = true;
        // white by day: more sun on them, less of the (ground-brown) ambient from below; fewer and thinner
        clouds.sunLightDimmer.Override(2.2f); clouds.ambientLightProbeDimmer.Override(1f);
        clouds.densityMultiplier.Override(0.3f);
        // large and small clouds instead of one stamp repeated: a wider noise that drifts and starts elsewhere every day (SyncClouds)
        clouds.shapeScale.Override(8.4f); clouds.shapeFactor.Override(0.93f); clouds.erosionScale.Override(83f); clouds.erosionFactor.Override(0.76f);
        // the preset's height and curves are only used when marked too: high fair-weather clouds, not heavy ones at 1200 m
        clouds.bottomAltitude.overrideState = true; clouds.altitudeRange.overrideState = true;
        clouds.densityCurve.overrideState = true; clouds.erosionCurve.overrideState = true; clouds.ambientOcclusionCurve.overrideState = true;

        fog = profile.Add<Fog>(true);
        fog.enabled.Override(true);
        fog.meanFreePath.Override(800f);
        fog.baseHeight.Override(0f);
        fog.maximumHeight.Override(FogMaxHeight);
        // the haze takes the sky's own colour (the far ground melts into the horizon at any hour); weather only tints it
        fog.colorMode.Override(FogColorMode.SkyColor);
        fog.tint.Override(Color.white);
        fog.enableVolumetricFog.Override(false);

        exposure = profile.Add<Exposure>(true);
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(TargetExposureEV);

        indirect = profile.Add<IndirectLightingController>(true);
        indirect.indirectDiffuseLightingMultiplier.Override(TargetAmbient);
        indirect.reflectionLightingMultiplier.Override(1f);

        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.Neutral);   // keeps hues (ACES burnt the whites and browned the sand)

        ssao = profile.Add<ScreenSpaceAmbientOcclusion>(true);
        ssao.intensity.Override(1.1f);
        ssao.directLightingStrength.Override(0.2f);
        contact = profile.Add<ContactShadows>(true);
        contact.enable.Override(true);
        contact.length.Override(0.4f);
        ssr = profile.Add<ScreenSpaceReflection>(true);
        ssr.enabled.Override(true);
        shadows = profile.Add<HDShadowSettings>(true);
        shadows.maxShadowDistance.Override(90f);
        shadows.cascadeShadowSplitCount.Override(4);

        Environment.sharedProfile = profile;
        ApplyPreset(true);
        OwnDefaults();
    }

    /// <summary>
    /// HDRP's built-in default volume profile holds a photo sky in real lux. Any camera or frame that is not yet inside our
    /// volume (a new camera, a scene that is loading) was lit by it: an ambient probe of 429 to 493 instead of 0.07, a white
    /// picture. Our own environment is now the default as well, so there is nothing else to fall back to.
    /// </summary>
    private void OwnDefaults()
    {
        if (Environment == null || Environment.sharedProfile == null) return;
        try
        {
            var vm = VolumeManager.instance;
            if (vm == null || !vm.isInitialized) { defaultsAt = -1f; return; }
            vm.SetCustomDefaultProfiles(new System.Collections.Generic.List<VolumeProfile> { Environment.sharedProfile });
            defaultsAt = Time.unscaledTime; defaultsEV = TargetExposureEV;
        }
        catch (System.Exception e) { defaultsAt = Time.unscaledTime; Debug.LogWarning("[HdrpLook] default profile: " + e.Message); }
    }
    private float defaultsAt = -1f, defaultsEV;

    /// <summary>Feature switches for the current preset (cheap; called when the preset or Settings change).</summary>
    public void ApplyPreset(bool force = false)
    {
        int p = GraphicsEnhancer.Preset;
        if (p == lastPreset && !force && !settingsDirty) return;
        lastPreset = p; settingsDirty = false; defaultsAt = -1f;   // a quality change makes a new pipeline, with HDRP's defaults again
        if (clouds != null) clouds.enable.Override(p >= GraphicsEnhancer.PresetMedium);
        if (fog != null) fog.enableVolumetricFog.Override(p >= GraphicsEnhancer.PresetHigh);
        if (ssao != null) ssao.active = p >= GraphicsEnhancer.PresetMedium && GameSettings.AmbientOcclusion;
        if (contact != null) contact.enable.Override(p >= GraphicsEnhancer.PresetHigh);
        if (ssr != null) ssr.enabled.Override(p >= GraphicsEnhancer.PresetHigh);
#if !MAZRAA_URP
        if (Bounce != null) { Bounce.enable.Override(BounceAllowed && p >= BounceFrom); Bounce.fullResolutionSS.Override(p >= GraphicsEnhancer.PresetUltra); }
        if (clouds != null) clouds.shadows.Override(CloudShadows && PhysicalSky.On && p >= GraphicsEnhancer.PresetHigh);   // cloud shadows drift over the land
#endif
        SyncExposure();   // same on every preset
    }

    private bool settingsDirty;
    /// <summary>Settings changed (ambient occlusion, shadows): re-apply on the next frame.</summary>
    public void MarkDirty() => settingsDirty = true;

    private void LateUpdate()
    {
        if (settingsDirty || GraphicsEnhancer.Preset != lastPreset) ApplyPreset();
        var s = HdrpSettings.Current;
        if (shadows != null)
        {
            shadows.maxShadowDistance.Override(Mathf.Max(1f, s.shadowDistance));
            shadows.cascadeShadowSplitCount.Override(Mathf.Clamp(s.shadowCascadeCount, 1, 4));
        }
        if (PhysicalSky.On != realWas) SwitchSky();
        SyncFog();
        SyncExposure();
        if (bakedChecks < 5 || Time.frameCount % 240 == 0) { bakedChecks++; DropBakedLighting(); }   // the getter makes an array: not every frame
        // the defaults are a copy: made again when HDRP was not ready yet, and now and then as the light changes
        if (defaultsAt < 0f || (Time.unscaledTime - defaultsAt > 5f && Mathf.Abs(defaultsEV - TargetExposureEV) > 0.25f)) OwnDefaults();
        GuardAmbient();
        if (GoodFrames < 6 || (Time.frameCount & 3) == 0) GroundLook.SyncAmbient();   // sky light on the ground changes slowly: every 4th frame
    }

    private void SwitchSky()
    {
        realWas = PhysicalSky.On; settingsDirty = true; defaultsAt = -1f;
        if (GraphicsEnhancer.Instance != null) GraphicsEnhancer.Instance.ApplyRegionGrade();
        if (env != null) env.skyType.Override((int)(realWas ? SkyType.PhysicallyBased : SkyType.Gradient));
        if (fog == null) return;
#if !MAZRAA_URP
        fog.anisotropy.Override(realWas ? 0.55f : 0f);   // haze glows towards the sun
#endif
    }

    /// <summary>Baked light probes and lightmaps (from before HDRP, baked at noon) light meshes the same day and night. None are kept.</summary>
    private static void DropBakedLighting()
    {
        if (LightmapSettings.lightProbes != null) LightmapSettings.lightProbes = null;
        if (LightmapSettings.lightmaps != null && LightmapSettings.lightmaps.Length > 0) LightmapSettings.lightmaps = new LightmapData[0];
    }

    /// <summary>Pictures drawn in a row with a believable sky light. The loading screen stays up until there are a few (SkyReady):
    /// the first pictures of a session are lit by HDRP's own default sky and were flat grey-white on the title.</summary>
    public int GoodFrames { get; private set; }
    public static bool SkyReady => Instance == null || !Rp.IsHdrp || Instance.GoodFrames >= 6;
    /// <summary>A new picture is coming up behind the loading screen (start, scene load): count again.</summary>
    public static void WaitForSky() { if (Instance != null) Instance.GoodFrames = 0; }
    /// <summary>Times the ambient guard had to act (tests, diagnostics).</summary>
    public int AmbientHeals { get; private set; }
    /// <summary>Times the ambient probe read zero under a bright sky (diagnostics).</summary>
    public int AmbientDead { get; private set; }
    private int reEnableIn, guardQuiet, lowHeals, bakedChecks;
    /// <summary>Frames the guard waits after a repair before it looks again (HDRP needs a few frames to make the new probe; without
    /// the wait the guard re-registered the volume up to 27 times in the first second after loading).</summary>
    public const int GuardQuietFrames = 20;

    /// <summary>The sky's ambient light may never be many times brighter than the sky itself.</summary>
    public static bool AmbientIsBroken(float probeL0, float brightestSky) => probeL0 > brightestSky * 8f + 0.5f || float.IsNaN(probeL0) || float.IsInfinity(probeL0);

    /// <summary>
    /// After a scene reload (load game, language switch) HDRP sometimes keeps a wrong ambient probe for the new camera: about
    /// 7000 times too bright (0.07 -> 493), so the whole picture is white and stays white. Measured in the playtest: every
    /// number of this volume is unchanged, a forced sky update does not help, switching this volume off and on does. So the
    /// probe is checked against our own sky every frame and the volume is re-registered when it is impossible.
    /// </summary>
    private void GuardAmbient()
    {
        if (Environment == null) return;
        if (reEnableIn > 0) { if (--reEnableIn == 0) { Environment.enabled = true; guardQuiet = GuardQuietFrames; } return; }
        if (guardQuiet > 0) { guardQuiet--; return; }
        var sh = RenderSettings.ambientProbe;
        float l0 = Mathf.Max(sh[0, 0], Mathf.Max(sh[1, 0], sh[2, 0]));
        float sky = PhysicalSky.On ? 0.25f * Mathf.Max(0.03f, LightLevel / Mathf.Max(1e-4f, SunReference)) : Mathf.Max(skyTop.maxColorComponent, Mathf.Max(skyMid.maxColorComponent, skyLow.maxColorComponent));
        // The scene no longer carries baked lighting (its old bake put a day-bright ambient probe, light probes and a lightmap
        // under everything: that was the 493 after every scene load, and why pale meshes glowed at midnight). A probe of zero
        // under a bright sky means HDRP has not written its own yet: re-register too, a few times at most.
        bool dead = l0 < sky * 0.02f && sky > 0.01f;
        if (!dead) lowHeals = 0;
        if (dead && lowHeals < 3) { lowHeals++; AmbientDead++; }   // counted only: switching the volume off here showed HDRP's defaults for 2 frames (a suspect for the single black frames)
        bool drawn = OnDemandRendering.willCurrentFrameRender;
        if (!AmbientIsBroken(l0, sky)) { if (!drawn) return; GoodFrames = dead && lowHeals < 3 ? 0 : GoodFrames + 1; return; }
        GoodFrames = 0;
        Environment.enabled = false; reEnableIn = 2; AmbientHeals++;
        Debug.LogWarning("[HdrpLook] ambient probe " + l0.ToString("F1") + " for a sky of " + sky.ToString("F2") + ": environment volume re-registered (" + AmbientHeals + ")");
    }

    /// <summary>Exposure and sky ambient follow the sun (day / night / weather), inside MinExposureEV..MaxExposureEV.</summary>
    public void SyncExposure()
    {
        if (exposure != null) { exposure.mode.Override(ExposureMode.Fixed); exposure.fixedExposure.Override(TargetExposureEV); }
        if (indirect != null) indirect.indirectDiffuseLightingMultiplier.Override(TargetAmbient);
        if (clouds != null) clouds.sunLightDimmer.Override(PhysicalSky.On ? 1.9f : Mathf.Lerp(0.6f, 2.2f, Mathf.Clamp01(CurrentSun() / Mathf.Max(1e-4f, SunReference) * 1.4f - 0.15f)));   // white by day, dim grey under the moon
        SyncClouds(); SyncSky();
    }

    /// <summary>Which sky (robot scenario fieldlook photographs them): 0 many small, 1 fewer and wider, 2 fields of cloud with clear sky between (a coverage map), 3 sparse and tall.</summary>
    public static int CloudLook = 2;
    private int cloudWas = -1; private static Texture2D coverage;
    private void CloudShape(int day)
    {
        clouds.cloudControl.Override(CloudLook == 2 ? VolumetricClouds.CloudControl.Advanced : VolumetricClouds.CloudControl.Simple);
        if (CloudLook == 2)
        {
            if (coverage == null)
            {   // broad banks and small groups, tiled without a seam
                const int n = 128; coverage = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "Cloud coverage", wrapMode = TextureWrapMode.Repeat }; var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n, f = 0f; foreach (var o in new[] { new Vector2(3f, 0.6f), new Vector2(7f, 0.3f), new Vector2(17f, 0.2f) })
                    { System.Func<float, float, float> P = (a, b) => Mathf.PerlinNoise(a * o.x + 31.7f, b * o.x + 11.3f); f += o.y * (P(u, v) * (1f - u) * (1f - v) + P(u - 1f, v) * u * (1f - v) + P(u, v - 1f) * (1f - u) * v + P(u - 1f, v - 1f) * u * v); }
                    byte c = (byte)(255f * Mathf.Clamp01((f - 0.5f) * 3.4f)); px[y * n + x] = new Color32(c, c, c, 255);
                }
                coverage.SetPixels32(px); coverage.Apply(false, false);
            }
            clouds.cumulusMap.Override(coverage); clouds.cumulusMapMultiplier.Override(0.85f); clouds.cloudTiling.Override(new Vector2(2f, 2f)); clouds.cloudOffset.Override(new Vector2(FxRandom.Hash(day, 5, 91), FxRandom.Hash(day, 9, 93)));
            clouds.shapeScale.Override(6.5f); clouds.shapeFactor.Override(0.82f); clouds.erosionFactor.Override(0.75f); return;
        }
        clouds.shapeScale.Override(CloudLook == 1 ? 14f : CloudLook == 3 ? 10f : 8.4f); clouds.erosionFactor.Override(CloudLook == 1 ? 0.66f : 0.76f);
        if (CloudLook == 1) clouds.shapeFactor.Override(0.95f); if (CloudLook == 3) { clouds.shapeFactor.Override(0.975f); clouds.altitudeRange.Override(2300f); }
    }

    private int cloudDay = -1;
    /// <summary>Every day has its own sky: another part of the noise, a little more or less of it, one bank of tall ones now and then.</summary>
    private void SyncClouds()
    {
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 1; if (clouds == null || day == cloudDay && cloudWas == CloudLook) return; cloudDay = day; cloudWas = CloudLook;
        float a = FxRandom.Hash(day, 3, 41), b = FxRandom.Hash(day, 7, 43), full = FxRandom.Hash(day, 11, 47);
        clouds.shapeOffset.Override(new Vector3(a * 5200f, 0f, b * 5200f)); clouds.shapeFactor.Override(Mathf.Lerp(0.955f, 0.9f, full)); clouds.altitudeRange.Override(Mathf.Lerp(900f, 1700f, b)); CloudShape(day);
    }

    /// <summary>Sky radiance for the wanted on-screen colours at the current exposure. Written only when it changed by more than
    /// half a percent: the ambient probe is re-made on every change, and steps that small cannot be seen.</summary>
    private void SyncSky()
    {
        if (sky == null) return;
        float k = 1.2f * Mathf.Pow(2f, TargetExposureEV);   // inverse of HDRP's exposure multiplier
        Color top = SkyZenith * k, mid = SkyHorizon * k, low = SkyGround * k;
        if (Near(top, skyTop) && Near(mid, skyMid) && Near(low, skyLow)) return;
        skyTop = top; skyMid = mid; skyLow = low;
        sky.top.Override(top); sky.middle.Override(mid); sky.bottom.Override(low);
    }

    private static bool Near(Color a, Color b)
    {
        float d = Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
        return d <= 0.005f * Mathf.Max(0.02f, Mathf.Max(b.r, Mathf.Max(b.g, b.b)));
    }

    /// <summary>RenderSettings fog (weather, events, regions) -> HDRP height fog. Exponential density d -> mean free path 1/d.</summary>
    public void SyncFog()
    {
        if (fog == null) return;
        bool on = RenderSettings.fog;
        fog.enabled.Override(on);
        if (!on) return;
        float d = Mathf.Max(1e-5f, RenderSettings.fogDensity);
        fog.meanFreePath.Override(Mathf.Clamp(FogReach * (PhysicalSky.On ? Mathf.Lerp(PhysicalSky.HazeReach, 1f, Mathf.Clamp01(d / 0.01f)) : 1f) / d, MinFogDistance, MaxFogDistance));
        Color c = RenderSettings.fogColor; float mx = Mathf.Max(0.001f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
        fog.tint.Override(Color.Lerp(Color.white, new Color(c.r / mx, c.g / mx, c.b / mx), PhysicalSky.On ? 0.2f : 0.4f) * (PhysicalSky.On ? 1f : 1.2f));   // hue of the weather's fog, brightness of the sky
    }

    /// <summary>Directional shadow map resolution for the sun (Settings > Shadow quality); ignored when the HDRP API differs.</summary>
    public static void SetSunShadowResolution(Light sun, int resolution)
    {
        if (sun == null) return;
        var data = sun.GetComponent<HDAdditionalLightData>();
        if (data == null) return;
        try
        {
            var t = data.GetType();
            var ov = t.GetMethod("SetShadowResolutionOverride", new[] { typeof(bool) });
            var set = t.GetMethod("SetShadowResolution", new[] { typeof(int) });
            if (ov != null) ov.Invoke(data, new object[] { true });
            if (set != null) set.Invoke(data, new object[] { resolution });
        }
        catch (System.Exception) { }
    }
}
