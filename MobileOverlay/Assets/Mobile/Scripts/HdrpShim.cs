#if MAZRAA_URP
// Phone build only (see /MobileOverlay and Tools/mobile/to_urp.py). HDRP is not installed there, so this file declares the
// HDRP types the game's C# uses, with the same names. They hold values and draw nothing: MobileLook blends the volumes
// made with them and drives URP. Missing a member another system needs? Add it here with HDRP's name and default value.
using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Never created. Marks the shim volume types as "not URP", so URP's own volume system leaves them alone.</summary>
public abstract class MazraaHdrpOnly : RenderPipelineAsset { }

namespace UnityEngine.Rendering.HighDefinition
{
    // HDRP custom passes do not exist on phones: the robot's pixel spy compiles and never runs.
    public class HdCameraShim { public Camera camera; public int actualWidth, actualHeight; }
    public struct CustomPassContext { public HdCameraShim hdCamera; public RTHandle cameraColorBuffer; public CommandBuffer cmd; }
    public enum CustomPassInjectionPoint { BeforePostProcess, BeforePreRefraction }
    public abstract class CustomPass { public string name; public bool enabled = true; protected virtual void Execute(CustomPassContext ctx) { } }
    public static class CustomPassVolume { public static void RegisterGlobalCustomPass(CustomPassInjectionPoint p, CustomPass c) { } public static void UnregisterGlobalCustomPass(CustomPassInjectionPoint p, CustomPass c) { } }

    [Serializable]
    public sealed class HdParam<T> : VolumeParameter<T>
    {
        public HdParam() : base() { }
        public HdParam(T v) : base(v, false) { }
    }

    public enum SkyType { HDRI = 1, Procedural = 2, Gradient = 3, PhysicallyBased = 4 }
    public enum FogColorMode { ConstantColor, SkyColor }
    public enum ExposureMode { Fixed = 0, Automatic = 1, UsePhysicalCamera = 3, CurveMapping = 4, AutomaticHistogram = 5 }
    public enum SkyAmbientMode { Static, Dynamic }
    public enum TonemappingMode { None = 0, Neutral = 1, ACES = 2, Custom = 3, External = 4 }
    public enum DepthOfFieldMode { Off, UsePhysicalCamera, Manual }
    public enum LitShaderMode { Forward, Deferred }

    // ---- environment
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class VisualEnvironment : VolumeComponent
    {
        public HdParam<int> skyType = new HdParam<int>(0), cloudType = new HdParam<int>(0);
        public HdParam<SkyAmbientMode> skyAmbientMode = new HdParam<SkyAmbientMode>(SkyAmbientMode.Dynamic);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class GradientSky : VolumeComponent
    {
        public HdParam<Color> top = new HdParam<Color>(new Color(0f, 0f, 1f)), middle = new HdParam<Color>(new Color(0.3f, 0.7f, 1f)), bottom = new HdParam<Color>(Color.white);
        public HdParam<float> gradientDiffusion = new HdParam<float>(1f), multiplier = new HdParam<float>(1f), exposure = new HdParam<float>(0f);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class PhysicallyBasedSky : VolumeComponent { }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class VolumetricClouds : VolumeComponent
    {
        public enum CloudPresets { Sparse, Cloudy, Overcast, Stormy, Custom }
        public enum CloudControl { Simple, Advanced, Manual }
        public CloudPresets cloudPreset;
        public HdParam<CloudControl> cloudControl = new HdParam<CloudControl>(CloudControl.Simple);
        public HdParam<Texture> cumulusMap = new HdParam<Texture>(null);
        public HdParam<float> cumulusMapMultiplier = new HdParam<float>(1f);
        public HdParam<Vector2> cloudTiling = new HdParam<Vector2>(Vector2.one), cloudOffset = new HdParam<Vector2>(Vector2.zero);
        public HdParam<Vector3> shapeOffset = new HdParam<Vector3>(Vector3.zero);
        public HdParam<bool> enable = new HdParam<bool>(false);
        public HdParam<float> densityMultiplier = new HdParam<float>(0.4f), shapeFactor = new HdParam<float>(0.9f), erosionFactor = new HdParam<float>(0.8f),
            shapeScale = new HdParam<float>(5f), erosionScale = new HdParam<float>(107f),
            sunLightDimmer = new HdParam<float>(1f), ambientLightProbeDimmer = new HdParam<float>(1f), bottomAltitude = new HdParam<float>(1200f), altitudeRange = new HdParam<float>(2000f),
            densityCurve = new HdParam<float>(0f), erosionCurve = new HdParam<float>(0f), ambientOcclusionCurve = new HdParam<float>(0f);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class Fog : VolumeComponent
    {
        public HdParam<bool> enabled = new HdParam<bool>(false), enableVolumetricFog = new HdParam<bool>(false);
        public HdParam<float> meanFreePath = new HdParam<float>(400f), baseHeight = new HdParam<float>(0f), maximumHeight = new HdParam<float>(50f);
        public HdParam<FogColorMode> colorMode = new HdParam<FogColorMode>(FogColorMode.SkyColor);
        public HdParam<Color> color = new HdParam<Color>(Color.grey), tint = new HdParam<Color>(Color.white), albedo = new HdParam<Color>(Color.white);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class Exposure : VolumeComponent
    {
        public HdParam<ExposureMode> mode = new HdParam<ExposureMode>(ExposureMode.Fixed);
        public HdParam<float> fixedExposure = new HdParam<float>(0f), compensation = new HdParam<float>(0f);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class IndirectLightingController : VolumeComponent
    {
        public HdParam<float> indirectDiffuseLightingMultiplier = new HdParam<float>(1f), reflectionLightingMultiplier = new HdParam<float>(1f);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class HDShadowSettings : VolumeComponent
    {
        public HdParam<float> maxShadowDistance = new HdParam<float>(500f);
        public HdParam<int> cascadeShadowSplitCount = new HdParam<int>(4);
    }

    // ---- screen-space effects phones do not run
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class ScreenSpaceAmbientOcclusion : VolumeComponent { public HdParam<float> intensity = new HdParam<float>(0f), radius = new HdParam<float>(2f), directLightingStrength = new HdParam<float>(0f); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class ContactShadows : VolumeComponent { public HdParam<bool> enable = new HdParam<bool>(false); public HdParam<float> length = new HdParam<float>(0.15f); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class ScreenSpaceReflection : VolumeComponent { public HdParam<bool> enabled = new HdParam<bool>(true); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class MotionBlur : VolumeComponent { public HdParam<float> intensity = new HdParam<float>(0f), minimumVelocity = new HdParam<float>(2f), maximumVelocity = new HdParam<float>(200f); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class DepthOfField : VolumeComponent
    {
        public HdParam<DepthOfFieldMode> focusMode = new HdParam<DepthOfFieldMode>(DepthOfFieldMode.Off);
        public HdParam<float> focusDistance = new HdParam<float>(10f), nearFocusStart = new HdParam<float>(0f), nearFocusEnd = new HdParam<float>(4f),
            farFocusStart = new HdParam<float>(10f), farFocusEnd = new HdParam<float>(20f);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class ChromaticAberration : VolumeComponent { public HdParam<float> intensity = new HdParam<float>(0f); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class LensDistortion : VolumeComponent { public HdParam<float> intensity = new HdParam<float>(0f), scale = new HdParam<float>(1f); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class FilmGrain : VolumeComponent { public HdParam<float> intensity = new HdParam<float>(0f), response = new HdParam<float>(0.8f); }

    // ---- grade (MobileLook copies the blended values to URP)
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class Tonemapping : VolumeComponent { public HdParam<TonemappingMode> mode = new HdParam<TonemappingMode>(TonemappingMode.None); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class Bloom : VolumeComponent
    {
        public HdParam<float> intensity = new HdParam<float>(0f), threshold = new HdParam<float>(0f), scatter = new HdParam<float>(0.7f);
        public HdParam<Color> tint = new HdParam<Color>(Color.white);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class ColorAdjustments : VolumeComponent
    {
        public HdParam<float> postExposure = new HdParam<float>(0f), contrast = new HdParam<float>(0f), hueShift = new HdParam<float>(0f), saturation = new HdParam<float>(0f);
        public HdParam<Color> colorFilter = new HdParam<Color>(Color.white);
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class WhiteBalance : VolumeComponent { public HdParam<float> temperature = new HdParam<float>(0f), tint = new HdParam<float>(0f); }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class Vignette : VolumeComponent
    {
        public HdParam<float> intensity = new HdParam<float>(0f), smoothness = new HdParam<float>(0.2f), roundness = new HdParam<float>(1f);
        public HdParam<Color> color = new HdParam<Color>(Color.black);
        public HdParam<Vector2> center = new HdParam<Vector2>(new Vector2(0.5f, 0.5f));
    }
    [SupportedOnRenderPipeline(typeof(MazraaHdrpOnly))]
    public class ShadowsMidtonesHighlights : VolumeComponent
    {
        public HdParam<Vector4> shadows = new HdParam<Vector4>(new Vector4(1f, 1f, 1f, 0f)), midtones = new HdParam<Vector4>(new Vector4(1f, 1f, 1f, 0f)), highlights = new HdParam<Vector4>(new Vector4(1f, 1f, 1f, 0f));
    }

    /// <summary>Never the current pipeline on a phone: `currentPipeline as HDRenderPipeline` is null there.</summary>
    public abstract class HDRenderPipeline : RenderPipeline { public void RequestSkyEnvironmentUpdate() { } }

    // ---- per-camera and per-light data
    public enum FrameSettingsField
    {
        LitShaderMode = 0, DepthPrepassWithDeferredRendering = 1, Postprocess = 15, ShadowMaps = 20, ContactShadows = 21, ScreenSpaceShadows = 34, SSR = 23, SSAO = 24,
        SubsurfaceScattering = 46, Transmission = 26, AtmosphericScattering = 27, Volumetrics = 28, ExposureControl = 32, VolumetricClouds = 79, TransparentObjects = 3,
        Refraction = 13, Distortion = 14, MotionVectors = 10
    }
    public class HdBits { private readonly System.Collections.Generic.HashSet<uint> on = new System.Collections.Generic.HashSet<uint>(); public bool this[uint i] { get => on.Contains(i); set { if (value) on.Add(i); else on.Remove(i); } } }
    public class FrameSettingsOverrideMask { public readonly HdBits mask = new HdBits(); }
    public class FrameSettings
    {
        private readonly HdBits off = new HdBits();
        public LitShaderMode litShaderMode;
        public void SetEnabled(FrameSettingsField f, bool v) => off[(uint)f] = !v;
        public bool IsEnabled(FrameSettingsField f) => !off[(uint)f];
    }
    [DisallowMultipleComponent]
    public class HDAdditionalCameraData : MonoBehaviour
    {
        public enum AntialiasingMode { None, FastApproximateAntialiasing, TemporalAntialiasing, SubpixelMorphologicalAntiAliasing }
        public enum SMAAQualityLevel { Low, Medium, High }
        public enum ClearColorMode { Sky, Color, None }
        [NonSerialized] public bool stopNaNs;
        [NonSerialized] public AntialiasingMode antialiasing;
        [NonSerialized] public SMAAQualityLevel SMAAQuality;
        [NonSerialized] public bool allowDynamicResolution, customRenderingSettings, hasPersistentHistory;
        [NonSerialized] public ClearColorMode clearColorMode;
        [NonSerialized] public Color backgroundColorHDR;
        [NonSerialized] public LayerMask volumeLayerMask;
        [NonSerialized] public FrameSettingsOverrideMask renderingPathCustomFrameSettingsOverrideMask = new FrameSettingsOverrideMask();
        [NonSerialized] public FrameSettings renderingPathCustomFrameSettings = new FrameSettings();
    }
    [DisallowMultipleComponent]
    public class HDAdditionalLightData : MonoBehaviour
    {
        [NonSerialized] public bool affectsVolumetric = true;
        [NonSerialized] public float volumetricDimmer = 1f, shadowDimmer = 1f, lightDimmer = 1f, fadeDistance = 10000f, shadowFadeDistance = 10000f;
        public void SetShadowResolution(int r) { }
        public void SetShadowResolutionOverride(bool o) { }
        public void EnableShadows(bool on) { var l = GetComponent<Light>(); if (l != null) l.shadows = on ? LightShadows.Soft : LightShadows.None; }
    }
}
#endif
