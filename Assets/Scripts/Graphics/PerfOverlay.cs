using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Profiling;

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
