using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Profiling;

/// <summary>
/// F3: frame-time overlay (graph of the last 4 seconds, average FPS, 1% low, CPU / GPU ms, worst frame, garbage, memory, draw calls,
/// lights, render scale). Shift+F3: run the 60 s fly-over benchmark (MazraaBenchmark). F10: test all four presets and write a report. Also drives DynamicResolution every frame.
/// One DontDestroyOnLoad object, created after the first scene loads; the overlay itself costs nothing while hidden.
/// </summary>
public class PerfOverlay : MonoBehaviour
{
    public static PerfOverlay Instance { get; private set; }
    public static bool Visible { get; set; }
    public readonly FrameStats Stats = new FrameStats(600);   // ~10 s at 60 FPS

    /// <summary>Main-thread CPU and GPU time of the last frame the platform reported, in ms (0 = not reported).</summary>
    public static float CpuMs { get; private set; }
    public static float GpuMsNow { get; private set; }

    private GuiHost gui;
    private FrameGraph graph;
    private ProfilerRecorder gcAlloc, sysMem, draws, setPass, tris;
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
        draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
    }

    private void OnDisable() { gcAlloc.Dispose(); sysMem.Dispose(); draws.Dispose(); setPass.Dispose(); tris.Dispose(); }
    public static float DrawCalls => Instance != null && Instance.draws.Valid ? Instance.draws.LastValue : -1f;

    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>GPU time of the last finished frame in ms, or 0 when the platform does not report it.</summary>
    private float GpuMs()
    {
        try
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                CpuMs = (float)timings[0].cpuMainThreadFrameTime;
                if (timings[0].gpuFrameTime > 0.0) return (float)timings[0].gpuFrameTime;
            }
        }
        catch (Exception) { }
        return 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Stats.Add(dt);
        GpuMsNow = GpuMs();
        if (GameSettings.DynamicResTarget > 0 && !MazraaBenchmark.Running) DynamicResolution.Tick(GpuMsNow > 0f ? GpuMsNow : dt * 1000f, dt);
        else DynamicResolution.Tick(0f, dt);

        var kb = Keyboard.current;
        if (kb != null && !NetSession.Typing && kb.f3Key.wasPressedThisFrame)
        {
            if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) MazraaBenchmark.Run(MazraaBenchmark.DefaultSeconds);
            else Visible = !Visible;
        }
        if (kb != null && !NetSession.Typing && kb.f10Key.wasPressedThisFrame) { if (PerfReport.Running) PerfReport.Cancel(); else PerfReport.Run(); }
        GuiHost.Show(ref gui, gameObject, Draw, Visible || PerfReport.Running);
        if (!Visible) return;
        if (graph == null) graph = new FrameGraph(240, 60);
        graph.Add(dt * 1000f);
        refresh -= dt;
        if (refresh > 0f) return;
        refresh = 0.25f;   // text (and its string) 4x a second, not every frame
        text = Format(Stats, gcAlloc.Valid ? gcAlloc.LastValue : -1, MemoryMb(sysMem.Valid ? sysMem.LastValue : -1),
            Mathf.RoundToInt(DynamicResolution.Scale(GraphicsEnhancer.EffectiveRenderScale) * 100f), MazraaBenchmark.Running) + Extra();
    }

    /// <summary>CPU / GPU split, draw calls and what is alive in the scene (4 times a second, only while the overlay is open).</summary>
    private string Extra()
    {
        int lights = 0, shadowed = 0;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) { lights++; if (l.shadows != LightShadows.None) shadowed++; }
        var sb = new System.Text.StringBuilder(160);
        sb.Append("\nCPU ").Append(CpuMs > 0f ? CpuMs.ToString("0.0") : "?").Append("  GPU ").Append(GpuMsNow > 0f ? GpuMsNow.ToString("0.0") : "?").Append(" ms   logic ").Append(TickScheduler.Main.LastFrameMs.ToString("0.00"));
        if (draws.Valid) sb.Append("\nDraws ").Append(draws.LastValue).Append("  SetPass ").Append(setPass.LastValue).Append("  Tris ").Append((tris.LastValue / 1000).ToString()).Append("k");
        sb.Append("\nLights ").Append(lights).Append(" (").Append(shadowed).Append(" with shadows)  ").Append(GraphicsEnhancer.PresetNames[GraphicsEnhancer.Preset]);
        return sb.ToString();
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

    private void Draw()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(12, Screen.height / 60), alignment = TextAnchor.UpperLeft };
            style.normal.textColor = Color.white;
        }
        if (PerfReport.Running) GUI.Box(new Rect(Screen.width * 0.5f - style.fontSize * 16f, 8f, style.fontSize * 32f, style.fontSize * 1.8f), PerfReport.Status, style);
        if (!Visible) return;
        float w = style.fontSize * 24f, h = style.fontSize * 10.5f;
        GUI.Box(new Rect(8f, 8f, w, h), text, style);
        if (graph != null) GUI.DrawTexture(new Rect(8f, 10f + h, w, w * 0.25f), graph.Texture);
    }
}
