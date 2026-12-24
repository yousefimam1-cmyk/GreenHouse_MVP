// Stand-ins for the phone compile check (Tools/mobile/compile_check.py): the URP / core members MobileOverlay uses, same names and types.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public enum CubemapFace { PositiveX, NegativeX, PositiveY, NegativeY, PositiveZ, NegativeZ }
    public class Cubemap : Texture { public Cubemap(int w, TextureFormat f, bool mips) { } public T[] GetPixelData<T>(int mip, CubemapFace face) where T : struct => new T[w0 * w0]; const int w0 = 16; public void Apply(bool a, bool b) { } }
    public class SerializableAttributeStub { }
    public partial class Material { public void SetVector(string n, Vector4 v) { } }
}
namespace UnityEngine.Rendering
{
    public struct ScriptableRenderContext { }
    public static class RenderPipelineManager
    {
        public static event Action<ScriptableRenderContext, List<Camera>> beginContextRendering, endContextRendering;
        static void Use() { beginContextRendering?.Invoke(default, null); endContextRendering?.Invoke(default, null); }
    }
    [AttributeUsage(AttributeTargets.Class)] public class SupportedOnRenderPipelineAttribute : Attribute { public SupportedOnRenderPipelineAttribute(params Type[] t) { } }
    public enum AmbientMode { Skybox = 0, Trilight = 1, Flat = 3, Custom = 4 }
    public enum DefaultReflectionMode { Skybox, Custom }
    public enum GraphicsDeviceType { Vulkan = 21, OpenGLES3 = 11 }
    public struct SphericalHarmonicsL2 { float[] v; public float this[int c, int k] { get => v == null ? 0f : v[c * 9 + k]; set { if (v == null) v = new float[27]; v[c * 9 + k] = value; } } }
}
namespace UnityEngine.Rendering.Universal
{
    public enum TonemappingMode { None, Neutral, ACES }
    public enum BloomDownscaleMode { Half, Quarter }
    public enum ColorGradingMode { LowDynamicRange, HighDynamicRange }
    public enum AntialiasingMode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntiAliasing, TemporalAntiAliasing }
    public enum CameraOverrideOption { Off, On, UsePipelineSettings }
    public class P<T> : VolumeParameter<T> { public P() { } }
    public sealed class Tonemapping : VolumeComponent { public P<TonemappingMode> mode = new P<TonemappingMode>(); }
    public sealed class ColorAdjustments : VolumeComponent { public P<float> postExposure = new P<float>(), contrast = new P<float>(), saturation = new P<float>(); public P<Color> colorFilter = new P<Color>(); }
    public sealed class WhiteBalance : VolumeComponent { public P<float> temperature = new P<float>(), tint = new P<float>(); }
    public sealed class Vignette : VolumeComponent { public P<float> intensity = new P<float>(), smoothness = new P<float>(); }
    public sealed class Bloom : VolumeComponent { public P<float> intensity = new P<float>(), threshold = new P<float>(), scatter = new P<float>(); public P<int> maxIterations = new P<int>(); public P<bool> highQualityFiltering = new P<bool>(); public P<BloomDownscaleMode> downscale = new P<BloomDownscaleMode>(); }
    public sealed class ShadowsMidtonesHighlights : VolumeComponent { public P<Vector4> shadows = new P<Vector4>(), midtones = new P<Vector4>(), highlights = new P<Vector4>(); }
    public class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        public override RenderPipeline CreatePipeline() => null;
        public int msaaSampleCount { get; set; } public float shadowDistance { get; set; } public int shadowCascadeCount { get; set; } public int mainLightShadowmapResolution { get; set; }
        public int maxAdditionalLightsCount { get; set; } public float renderScale { get; set; } public ColorGradingMode colorGradingMode { get; set; }
    }
    public class UniversalAdditionalCameraData : MonoBehaviour { public bool renderPostProcessing, renderShadows; public CameraOverrideOption requiresColorOption, requiresDepthOption; public AntialiasingMode antialiasing; }
    public static class CameraExtensions { public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera c) => c.gameObject.AddComponent<UniversalAdditionalCameraData>(); }
}
namespace Unity.Profiling
{
    public struct ProfilerCategory { public static ProfilerCategory Render, Memory; }
    public struct ProfilerRecorder : System.IDisposable { public long LastValue => 0; public static ProfilerRecorder StartNew(ProfilerCategory c, string n, int cap = 1) => default; public void Dispose() { } }
}
namespace UnityEngine { public partial class TerrainData { public void SetBaseMapDirty() { } } }
