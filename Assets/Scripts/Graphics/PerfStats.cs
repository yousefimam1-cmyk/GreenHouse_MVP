using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Profiling;

/// <summary>
/// Rolling frame-time statistics (no allocation per frame): average FPS, "1% low" FPS (the average of the slowest
/// 1% of frames, at least one frame), average and worst frame time. Used by the F3 overlay and the benchmark.
/// </summary>
public sealed class FrameStats
{
    private readonly float[] ring, scratch;
    private int count, head;
    private double sum;

    public FrameStats(int capacity)
    {
        capacity = Mathf.Max(1, capacity);
        ring = new float[capacity];
        scratch = new float[capacity];
    }

    public int Capacity => ring.Length;
    public int Count => count;

    /// <summary>Add one frame (seconds). Zero / negative times (paused frames) are ignored.</summary>
    public void Add(float dt)
    {
        if (!(dt > 0f) || float.IsInfinity(dt)) return;
        if (count == ring.Length) sum -= ring[head]; else count++;
        ring[head] = dt;
        sum += dt;
        head = (head + 1) % ring.Length;
        if (head == 0) Resum();   // keep the running sum exact over long sessions
    }

    private void Resum() { double s = 0; for (int i = 0; i < count; i++) s += ring[i]; sum = s; }

    public void Clear() { count = 0; head = 0; sum = 0; }

    public float AvgMs => count > 0 ? (float)(sum / count * 1000.0) : 0f;
    public float AvgFps => sum > 0 ? (float)(count / sum) : 0f;
    public float OnePercentLowFps => LowFps(0.01f);

    public float WorstMs
    {
        get { float w = 0f; for (int i = 0; i < count; i++) if (ring[i] > w) w = ring[i]; return w * 1000f; }
    }

    /// <summary>FPS of the slowest fraction of frames (0.01 = 1% low, 0.001 = 0.1% low).</summary>
    public float LowFps(float fraction)
    {
        if (count == 0) return 0f;
        int n = Mathf.Clamp(Mathf.CeilToInt(count * Mathf.Clamp01(fraction)), 1, count);
        Array.Copy(ring, scratch, count);
        Array.Sort(scratch, 0, count);   // ascending frame time: the slowest frames are at the end
        double s = 0;
        for (int i = count - n; i < count; i++) s += scratch[i];
        return s > 0 ? (float)(n / s) : 0f;
    }
}

/// <summary>
/// Adaptive render scale (Settings > Display > Dynamic resolution: target FPS). Lowers the HDRP dynamic-resolution
/// percentage when frames are slower than the target and raises it again when there is headroom; never above the
/// chosen render scale, never below 50%. GraphicsEnhancer's DynamicResolutionHandler scaler reads Scale().
/// </summary>
public static class DynamicResolution
{
    public const float MinScale = 0.5f;
    public const float DownStep = 0.05f, UpStep = 0.025f;
    /// <summary>Multiplier on the chosen render scale (1 = no reduction).</summary>
    public static float Factor = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Factor = 1f; windowMs = 0f; windowFrames = 0; }

    /// <summary>Render scale to use (0.5..1) for a base scale; the base when dynamic resolution is off.</summary>
    public static float Scale(float baseScale)
    {
        float b = Mathf.Clamp(baseScale, MinScale, 1f);
        return GameSettings.DynamicResTarget > 0 ? Mathf.Clamp(b * Factor, MinScale, b) : b;
    }

    /// <summary>One control step: frame ms against the target ms. Slow -> 5% down, comfortable (&lt;80%) -> 2.5% up.</summary>
    public static float Step(float factor, float frameMs, float targetMs)
    {
        if (targetMs <= 0f || frameMs <= 0f) return 1f;
        if (frameMs > targetMs * 1.08f) factor -= DownStep;
        else if (frameMs < targetMs * 0.8f) factor += UpStep;
        return Mathf.Clamp(factor, MinScale, 1f);
    }

    private static float windowMs;
    private static int windowFrames;

    /// <summary>Feed one frame (GPU ms when the platform reports it, otherwise the frame time); steps every 0.5 s.</summary>
    public static void Tick(float frameMs, float dt)
    {
        int target = GameSettings.DynamicResTarget;
        if (target <= 0) { Factor = 1f; windowMs = 0f; windowFrames = 0; return; }
        if (frameMs <= 0f) return;
        windowMs += frameMs; windowFrames++;
        if (windowFrames < 2 || windowMs < 500f) return;
        Factor = Step(Factor, windowMs / windowFrames, 1000f / target);
        windowMs = 0f; windowFrames = 0;
    }
}

/// <summary>
/// F3: frame-time overlay (average FPS, 1% low, frame ms, worst frame, GC allocated this frame, memory, render scale).
/// Shift+F3: run the 60 s fly-over benchmark (MazraaBenchmark). Also drives DynamicResolution every frame.
/// One DontDestroyOnLoad object, created after the first scene loads; the overlay itself costs nothing while hidden.
/// </summary>
public class PerfOverlay : MonoBehaviour
{
    public static PerfOverlay Instance { get; private set; }
    public static bool Visible { get; set; }
    public readonly FrameStats Stats = new FrameStats(600);   // ~10 s at 60 FPS

    private ProfilerRecorder gcAlloc, sysMem;
    private float refresh;
    private string text = "";
    private GUIStyle style;
    private readonly FrameTiming[] timings = new FrameTiming[1];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; Visible = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Ensure()
    {
        if (Instance != null) return;
        var go = new GameObject("Mazraa Perf Overlay");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<PerfOverlay>();
    }

    private void OnEnable()
    {
        gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        sysMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
    }

    private void OnDisable() { gcAlloc.Dispose(); sysMem.Dispose(); }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>GPU time of the last finished frame in ms, or 0 when the platform does not report it.</summary>
    private float GpuMs()
    {
        try
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0.0) return (float)timings[0].gpuFrameTime;
        }
        catch (Exception) { }
        return 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Stats.Add(dt);
        if (GameSettings.DynamicResTarget > 0) { float gpu = GpuMs(); DynamicResolution.Tick(gpu > 0f ? gpu : dt * 1000f, dt); }
        else DynamicResolution.Tick(0f, dt);

        var kb = Keyboard.current;
        if (kb != null && !NetSession.Typing && kb.f3Key.wasPressedThisFrame)
        {
            if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) MazraaBenchmark.Run(MazraaBenchmark.DefaultSeconds);
            else Visible = !Visible;
        }
        if (!Visible) return;
        refresh -= dt;
        if (refresh > 0f) return;
        refresh = 0.25f;   // text (and its string) 4x a second, not every frame
        text = Format(Stats, gcAlloc.Valid ? gcAlloc.LastValue : -1, MemoryMb(sysMem.Valid ? sysMem.LastValue : -1),
            Mathf.RoundToInt(DynamicResolution.Scale(GraphicsEnhancer.EffectiveRenderScale) * 100f), MazraaBenchmark.Running);
    }

    /// <summary>Process memory in MB: the profiler counter, otherwise the managed heap.</summary>
    public static float MemoryMb(long systemBytes)
    {
        long b = systemBytes > 0 ? systemBytes : GC.GetTotalMemory(false);
        return b / (1024f * 1024f);
    }

    /// <summary>Overlay text (tests read it).</summary>
    public static string Format(FrameStats s, long gcBytes, float memMb, int scalePct, bool bench)
    {
        var sb = new System.Text.StringBuilder(160);
        sb.Append(s.AvgFps.ToString("0")).Append(" FPS   1% low ").Append(s.OnePercentLowFps.ToString("0"));
        sb.Append("\n").Append(s.AvgMs.ToString("0.0")).Append(" ms   worst ").Append(s.WorstMs.ToString("0.0")).Append(" ms");
        sb.Append("\nGC ").Append(gcBytes >= 0 ? (gcBytes / 1024f).ToString("0.0") + " KB/frame" : "n/a");
        sb.Append("   RAM ").Append(memMb.ToString("0")).Append(" MB");
        sb.Append("\nScale ").Append(scalePct).Append("%");
        if (bench) sb.Append("   BENCHMARK");
        return sb.ToString();
    }

    public string Text => text;

    private void OnGUI()
    {
        if (!Visible) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(12, Screen.height / 60), alignment = TextAnchor.UpperLeft };
            style.normal.textColor = Color.white;
        }
        GUI.Box(new Rect(8f, 8f, style.fontSize * 17f, style.fontSize * 6.2f), text, style);
    }
}
