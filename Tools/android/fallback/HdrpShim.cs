// CI-only (copied into Assets by Tools/android/urp_fallback.py when Tools/mobile/to_urp.py is not there): inert stand-ins for
// the HDRP types the game uses, so the game compiles in a project without the HDRP package. Never in the PC project.
#if MAZRAA_URP
namespace UnityEngine.Rendering.HighDefinition
{
    using UnityEngine;
    using UnityEngine.Rendering;
    using F = UnityEngine.Rendering.VolumeParameter<float>;
    using B = UnityEngine.Rendering.VolumeParameter<bool>;
    using C = UnityEngine.Rendering.VolumeParameter<UnityEngine.Color>;
    using V4 = UnityEngine.Rendering.VolumeParameter<UnityEngine.Vector4>;
    public enum SkyType { HDRI = 1, Procedural = 2, Gradient = 3, PhysicallyBased = 4 }
    public enum FogColorMode { ConstantColor, SkyColor }
    public enum ExposureMode { Fixed = 0, Automatic = 1, UsePhysicalCamera = 3, CurveMapping = 4, AutomaticHistogram = 5 }
    public enum SkyAmbientMode { Static, Dynamic }
    public enum TonemappingMode { None, Neutral, ACES }
    public enum DepthOfFieldMode { Off, UsePhysicalCamera, Manual }
    public class VisualEnvironment : VolumeComponent { public VolumeParameter<int> skyType = new(), cloudType = new(); public VolumeParameter<SkyAmbientMode> skyAmbientMode = new(); }
    public class GradientSky : VolumeComponent { public C top = new(), middle = new(), bottom = new(); public F gradientDiffusion = new(), multiplier = new(), exposure = new(); }
    public class PhysicallyBasedSky : VolumeComponent { }
    public class VolumetricClouds : VolumeComponent { public enum CloudPresets { Sparse, Cloudy, Overcast, Stormy, Custom } public CloudPresets cloudPreset; public F densityMultiplier = new(), shapeFactor = new(), erosionFactor = new(), shapeScale = new(), erosionScale = new(); public B enable = new(); }
    public class Fog : VolumeComponent { public B enabled = new(), enableVolumetricFog = new(); public F meanFreePath = new(), baseHeight = new(), maximumHeight = new(); public VolumeParameter<FogColorMode> colorMode = new(); public C color = new(), tint = new(); }
    public class Exposure : VolumeComponent { public VolumeParameter<ExposureMode> mode = new(); public F fixedExposure = new(), compensation = new(); }
    public class ScreenSpaceAmbientOcclusion : VolumeComponent { public F intensity = new(); }
    public class ContactShadows : VolumeComponent { public B enable = new(); public F length = new(); }
    public class ScreenSpaceReflection : VolumeComponent { public B enabled = new(); }
    public class IndirectLightingController : VolumeComponent { public F indirectDiffuseLightingMultiplier = new(), reflectionLightingMultiplier = new(); }
    public class HDShadowSettings : VolumeComponent { public F maxShadowDistance = new(); public VolumeParameter<int> cascadeShadowSplitCount = new(); }
    public class Tonemapping : VolumeComponent { public VolumeParameter<TonemappingMode> mode = new(); }
    public class Bloom : VolumeComponent { public F intensity = new(), scatter = new(), threshold = new(); }
    public class ColorAdjustments : VolumeComponent { public F postExposure = new(), contrast = new(), saturation = new(), hueShift = new(); public C colorFilter = new(); }
    public class WhiteBalance : VolumeComponent { public F temperature = new(), tint = new(); }
    public class Vignette : VolumeComponent { public F intensity = new(), smoothness = new(); public C color = new(); }
    public class MotionBlur : VolumeComponent { public F intensity = new(); }
    public class ChromaticAberration : VolumeComponent { public F intensity = new(); }
    public class LensDistortion : VolumeComponent { public F intensity = new(), scale = new(); }
    public class ShadowsMidtonesHighlights : VolumeComponent { public V4 shadows = new(), midtones = new(), highlights = new(); }
    public class DepthOfField : VolumeComponent { public VolumeParameter<DepthOfFieldMode> focusMode = new(); public F focusDistance = new(), nearFocusStart = new(), nearFocusEnd = new(), farFocusStart = new(), farFocusEnd = new(); }
    public enum FrameSettingsField { ShadowMaps = 20, SSR = 23, SSAO = 24, ContactShadows = 21, Volumetrics = 28, VolumetricClouds = 79, Postprocess = 15 }
    public class ShimBits { readonly System.Collections.Generic.HashSet<uint> on = new(); public bool this[uint i] { get => on.Contains(i); set { if (value) on.Add(i); else on.Remove(i); } } }
    public class FrameSettingsOverrideMask { public ShimBits mask = new(); }
    public class FrameSettings { public void SetEnabled(FrameSettingsField f, bool on) { } }
    public class HDAdditionalCameraData : MonoBehaviour
    {
        public enum AntialiasingMode { None, FastApproximateAntialiasing, TemporalAntialiasing, SubpixelMorphologicalAntiAliasing }
        public enum SMAAQualityLevel { Low, Medium, High }
        public enum ClearColorMode { Sky, Color, None }
        [System.NonSerialized] public AntialiasingMode antialiasing; [System.NonSerialized] public SMAAQualityLevel SMAAQuality; [System.NonSerialized] public bool allowDynamicResolution, customRenderingSettings;
        [System.NonSerialized] public ClearColorMode clearColorMode; [System.NonSerialized] public Color backgroundColorHDR;
        [System.NonSerialized] public FrameSettingsOverrideMask renderingPathCustomFrameSettingsOverrideMask = new();
        [System.NonSerialized] public FrameSettings renderingPathCustomFrameSettings = new();
    }
    public class HDAdditionalLightData : MonoBehaviour { [System.NonSerialized] public bool affectsVolumetric; [System.NonSerialized] public float volumetricDimmer; public void SetShadowResolution(int r) { } public void SetShadowResolutionOverride(bool o) { } }
}
#endif
