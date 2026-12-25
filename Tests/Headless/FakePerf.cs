// Fakes for the performance tools (Graphics/PerfStats.cs, MazraaBenchmark.cs, ShaderPrewarm.cs).
using System;

namespace Unity.Profiling
{
    public enum ProfilerCategory { Memory, Render, Scripts }
    public struct ProfilerRecorder : IDisposable
    {
        public static long FakeValue = -1;   // tests set it; -1 = counter not available
        private bool on;
        public static ProfilerRecorder StartNew(ProfilerCategory c, string name, int capacity = 1) => new ProfilerRecorder { on = true };
        public bool Valid => on && FakeValue >= 0;
        public long LastValue => FakeValue;
        public void Dispose() { on = false; }
    }
}

namespace UnityEngine
{
    public struct FrameTiming { public double cpuFrameTime, cpuMainThreadFrameTime, gpuFrameTime; }
    public static class FrameTimingManager
    {
        public static double FakeGpuMs;   // 0 = not reported
        public static void CaptureFrameTimings() { }
        public static uint GetLatestTimings(uint n, FrameTiming[] into) { if (FakeGpuMs <= 0 || into == null || into.Length == 0) return 0; into[0].gpuFrameTime = FakeGpuMs; return 1; }
    }
    public static class SystemInfo { public static Rendering.GraphicsDeviceType graphicsDeviceType = Rendering.GraphicsDeviceType.Null; public static string graphicsDeviceName = "Fake GPU", processorType = "Fake CPU"; public static int systemMemorySize = 16384, graphicsMemorySize = 8192, processorCount = 8; public static float batteryLevel = -1f; public static BatteryStatus batteryStatus = BatteryStatus.Unknown; }
    public class ShaderVariantCollection : Object
    {
        public int variantCount = 20, warmedUpVariantCount;
        public bool isWarmedUp => warmedUpVariantCount >= variantCount;
        public void WarmUp() { warmedUpVariantCount = variantCount; }
        public bool WarmUpProgressively(int n) { warmedUpVariantCount = Math.Min(variantCount, warmedUpVariantCount + n); return isWarmedUp; }
    }
}
