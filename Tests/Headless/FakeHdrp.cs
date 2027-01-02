// Fake HDRP 17 types used by the game (Assets/Scripts after the HDRP switch). Every member mirrors a real
// UnityEngine.Rendering.HighDefinition / core API with the same name; volume parameters are the generic fake VolumeParameter<T>
// (real HDRP uses BoolParameter, MinFloatParameter... which all have .value and .Override). Rendering is inert.
namespace UnityEngine
{
    public enum CubemapFace { PositiveX, NegativeX, PositiveY, NegativeY, PositiveZ, NegativeZ }
    public class Cubemap : Texture { public Cubemap(int n, TextureFormat f, bool mips) { } public void SetPixelData<T>(T[] d, int mip, CubemapFace face, int start = 0) { } public void Apply(bool mips = true, bool end = false) { } }
    public partial struct Color { public float maxColorComponent => Mathf.Max(r, Mathf.Max(g, b)); public Color linear => this; public Color gamma => this; }
    public partial class Material
    {
        public readonly System.Collections.Generic.Dictionary<string, string> tags = new System.Collections.Generic.Dictionary<string, string>();
        public void SetOverrideTag(string tag, string val) => tags[tag] = val;
    }
}
namespace UnityEngine.Rendering
{
    public enum DynamicResScalePolicyType { ReturnsPercentage, ReturnsMinMaxLerpFactor }
    public delegate float PerformDynamicRes();
    public static class DynamicResolutionHandler
    {
        public static PerformDynamicRes Scaler;
        public static void SetDynamicResScaler(PerformDynamicRes scaler, DynamicResScalePolicyType type = DynamicResScalePolicyType.ReturnsMinMaxLerpFactor) => Scaler = scaler;
    }
}
namespace UnityEngine.Rendering.HighDefinition
{
    using UnityEngine.Rendering;
    public enum SkyType { HDRI = 1, Procedural = 2, Gradient = 3, PhysicallyBased = 4 }
    public enum FogColorMode { ConstantColor, SkyColor }
    public enum ExposureMode { Fixed = 0, Automatic = 1, UsePhysicalCamera = 3, CurveMapping = 4, AutomaticHistogram = 5 }
    public enum SkyAmbientMode { Static, Dynamic }
    public class VisualEnvironment : VolumeComponent { public VolumeParameter<int> skyType, cloudType; public VolumeParameter<SkyAmbientMode> skyAmbientMode; }
    public class GradientSky : VolumeComponent { public VolumeParameter<Color> top, middle, bottom; public VolumeParameter<float> gradientDiffusion, multiplier, exposure; }
    public enum PhysicallyBasedSkyModel { EarthSimple, EarthAdvanced, Custom }
    public enum EnvironmentUpdateMode { OnChanged, OnDemand, Realtime }
    public enum SkyIntensityMode { Exposure, Lux, Multiplier }
    public enum RayCastingMode { None, RayMarching, RayTracing, Mixed }
    public class PhysicallyBasedSky : VolumeComponent { public VolumeParameter<SkyIntensityMode> skyIntensityMode = new VolumeParameter<SkyIntensityMode>(); public VolumeParameter<float> multiplier = new VolumeParameter<float>(); public VolumeParameter<PhysicallyBasedSkyModel> type = new VolumeParameter<PhysicallyBasedSkyModel>(); public VolumeParameter<bool> atmosphericScattering = new VolumeParameter<bool>(); public VolumeParameter<float> aerosolAnisotropy = new VolumeParameter<float>(), aerosolDensity = new VolumeParameter<float>(), colorSaturation = new VolumeParameter<float>(), spaceEmissionMultiplier = new VolumeParameter<float>(), updatePeriod = new VolumeParameter<float>(); public VolumeParameter<Color> aerosolTint = new VolumeParameter<Color>(), groundTint = new VolumeParameter<Color>(), horizonTint = new VolumeParameter<Color>(), zenithTint = new VolumeParameter<Color>(); public VolumeParameter<Texture> spaceEmissionTexture = new VolumeParameter<Texture>(); public VolumeParameter<EnvironmentUpdateMode> updateMode = new VolumeParameter<EnvironmentUpdateMode>(); }
    public class GlobalIllumination : VolumeComponent { public VolumeParameter<bool> enable = new VolumeParameter<bool>(), fullResolutionSS = new VolumeParameter<bool>(); public VolumeParameter<RayCastingMode> tracing = new VolumeParameter<RayCastingMode>(); }
    public class DiffusionProfileSettings : ScriptableObject { }
    public class DiffusionProfileList : VolumeComponent { public VolumeParameter<DiffusionProfileSettings[]> diffusionProfiles = new VolumeParameter<DiffusionProfileSettings[]>(); }
    public class VolumetricClouds : VolumeComponent { public VolumeParameter<bool> shadows = new VolumeParameter<bool>(); public enum CloudControl { Simple, Advanced, Manual } public VolumeParameter<CloudControl> cloudControl = new VolumeParameter<CloudControl>(); public VolumeParameter<Texture> cumulusMap = new VolumeParameter<Texture>(); public VolumeParameter<float> cumulusMapMultiplier = new VolumeParameter<float>(); public VolumeParameter<Vector2> cloudTiling = new VolumeParameter<Vector2>(), cloudOffset = new VolumeParameter<Vector2>(); public VolumeParameter<Vector3> shapeOffset = new VolumeParameter<Vector3>(); public enum CloudPresets { Sparse, Cloudy, Overcast, Stormy, Custom } public CloudPresets cloudPreset; public VolumeParameter<float> ambientLightProbeDimmer = new VolumeParameter<float>(); public VolumeParameter<float> sunLightDimmer = new VolumeParameter<float>(); public VolumeParameter<float> densityMultiplier, shapeFactor, erosionFactor, shapeScale, erosionScale; public VolumeParameter<bool> enable; public VolumeParameter<float> bottomAltitude = new VolumeParameter<float>(), altitudeRange = new VolumeParameter<float>(); public VolumeParameter<AnimationCurve> densityCurve = new VolumeParameter<AnimationCurve>(), erosionCurve = new VolumeParameter<AnimationCurve>(), ambientOcclusionCurve = new VolumeParameter<AnimationCurve>(); }
    public class Fog : VolumeComponent
    {
        public VolumeParameter<bool> enabled, enableVolumetricFog; public VolumeParameter<float> anisotropy = new VolumeParameter<float>(); public VolumeParameter<float> meanFreePath, baseHeight, maximumHeight;
        public VolumeParameter<FogColorMode> colorMode; public VolumeParameter<Color> color, tint;
    }
    public class Exposure : VolumeComponent { public VolumeParameter<ExposureMode> mode; public VolumeParameter<float> fixedExposure, compensation; }
    public class ScreenSpaceAmbientOcclusion : VolumeComponent { public VolumeParameter<float> intensity, directLightingStrength; }
    public class ContactShadows : VolumeComponent { public VolumeParameter<bool> enable; public VolumeParameter<float> length; }
    public class ScreenSpaceReflection : VolumeComponent { public VolumeParameter<bool> enabled; }
    public class IndirectLightingController : VolumeComponent { public VolumeParameter<float> indirectDiffuseLightingMultiplier, reflectionLightingMultiplier; }
    public class HDShadowSettings : VolumeComponent { public VolumeParameter<float> maxShadowDistance; public VolumeParameter<int> cascadeShadowSplitCount; }

    public enum FrameSettingsField { ShadowMaps = 20, SSR = 23, SSAO = 24, ContactShadows = 21, Volumetrics = 28, VolumetricClouds = 79, Postprocess = 15, Refraction = 13, Distortion = 14, MotionVectors = 12 }
    public class BitArray128 { readonly System.Collections.Generic.HashSet<uint> on = new System.Collections.Generic.HashSet<uint>(); public bool this[uint i] { get => on.Contains(i); set { if (value) on.Add(i); else on.Remove(i); } } }
    public struct FrameSettingsOverrideMask { private BitArray128 m; public BitArray128 mask => m ?? (m = new BitArray128()); }
    public class FrameSettings
    {
        public readonly System.Collections.Generic.Dictionary<FrameSettingsField, bool> enabled = new System.Collections.Generic.Dictionary<FrameSettingsField, bool>();
        public void SetEnabled(FrameSettingsField f, bool on) => enabled[f] = on; public bool IsEnabled(FrameSettingsField f) => !enabled.TryGetValue(f, out var v) || v;
    }
    public class HDAdditionalCameraData : MonoBehaviour
    {
        public enum AntialiasingMode { None, FastApproximateAntialiasing, TemporalAntialiasing, SubpixelMorphologicalAntiAliasing }
        public enum SMAAQualityLevel { Low, Medium, High }
        public enum ClearColorMode { Sky, Color, None }
        public AntialiasingMode antialiasing; public SMAAQualityLevel SMAAQuality; public bool allowDynamicResolution, customRenderingSettings, hasPersistentHistory, stopNaNs;
        public ClearColorMode clearColorMode; public Color backgroundColorHDR;
        public FrameSettingsOverrideMask renderingPathCustomFrameSettingsOverrideMask;
        public FrameSettings renderingPathCustomFrameSettings = new FrameSettings();
    }
    public class HDAdditionalLightData : MonoBehaviour { public bool interactsWithSky = true, diameterMultiplerMode; public float diameterMultiplier = 1f, flareSize = 2f, flareFalloff = 4f, flareMultiplier = 1f; public Color surfaceTint, flareTint; public bool affectsVolumetric = true; public float volumetricDimmer = 1f; public int shadowResolution; public void SetShadowResolution(int r) => shadowResolution = r; public void SetShadowResolutionOverride(bool o) { } }
}
