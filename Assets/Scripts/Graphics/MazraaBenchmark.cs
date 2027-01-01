using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Repeatable performance run: a camera flies a smooth loop over the farm, the animal pen, the loading bay and the
/// market/town for 60 s while every frame time is recorded, then one row (average FPS, 1% low, frame ms, worst
/// frame, memory, preset, resolution, GPU) is appended to persistentDataPath/BENCHMARK.md.
/// Start: Shift+F3 in game, the editor menu Mazraa > Benchmark, or the command line -mazraa-benchmark (the player
/// quits when the run is written; -mazraa-benchmark-seconds N changes the length).
/// The player and vehicle cameras are switched off during the run (one camera renders) and restored afterwards.
/// </summary>
public class MazraaBenchmark : MonoBehaviour
{
    public const float DefaultSeconds = 60f, Height = 22f;
    public static bool Running => current != null;
    public static string LastReport { get; private set; }
    public static string LogPath => Path.Combine(Application.persistentDataPath, "BENCHMARK.md");

    /// <summary>Numbers of the last finished run and the frames over 50 ms in it, with the place (PerfReport).</summary>
    public static PerfReport.Result LastResult { get; private set; }
    public static readonly List<string> Hitches = new List<string>();
    internal bool log = true;   // false: PerfReport writes its own file
    private double cpuSum, gpuSum, gcSum, drawSum; private int cpuN, gpuN, frames, hitches; private long heap; private float drawLast = -1f;

    private static MazraaBenchmark current;
    private float duration, elapsed, startDelay;
    private bool quitWhenDone;
    private Camera cam;
    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<Camera> paused = new List<Camera>();
    private FrameStats stats;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { current = null; LastReport = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CommandLine()
    {
        string[] args;
        try { args = Environment.GetCommandLineArgs(); } catch (Exception) { return; }
        if (Array.IndexOf(args, "-mazraa-benchmark") < 0) return;
        float secs = DefaultSeconds;
        int i = Array.IndexOf(args, "-mazraa-benchmark-seconds");
        if (i >= 0 && i + 1 < args.Length) float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out secs);
        int pi = Array.IndexOf(args, "-mazraa-preset");   // 0 Low .. 3 Ultra, for unattended per-preset runs
        if (pi >= 0 && pi + 1 < args.Length && int.TryParse(args[pi + 1], out int preset)) GraphicsEnhancer.SetPreset(preset);
        var b = Run(secs, 10f);   // let the loading screen finish and the shaders compile first
        if (b != null) { b.quitWhenDone = true; b.shots = Array.IndexOf(args, "-mazraa-shots") >= 0; }
    }

    /// <summary>Start a run (ignored while one is running). delay: seconds before recording starts.</summary>
    public static MazraaBenchmark Run(float seconds, float delay = 1f)
    {
        if (current != null) return null;
        var go = new GameObject("Mazraa Benchmark");
        DontDestroyOnLoad(go);
        var b = go.AddComponent<MazraaBenchmark>();
        b.duration = Mathf.Max(5f, seconds);
        b.startDelay = Mathf.Max(0f, delay);
        b.stats = new FrameStats(Mathf.CeilToInt(b.duration * 360f));   // room for 360 FPS
        current = b;
        return b;
    }

    /// <summary>Stop a run without writing a result.</summary>
    public static void Cancel() { if (current != null) current.Finish(false); }

    private void Start()
    {
        BuildPath(path);
        cam = gameObject.AddComponent<Camera>();
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 1500f;
        cam.fieldOfView = 60f;
        cam.depth = 50f;
        GraphicsEnhancer.ConfigureCamera(cam);   // same post-processing / AA as the player camera
        foreach (var c in Camera.allCameras)
            if (c != cam && c.enabled && c.targetTexture == null) { c.enabled = false; paused.Add(c); }
        Place(0f);
    }

    /// <summary>Loop through the farm and town landmarks (the camera's own position when none exist).</summary>
    public static void BuildPath(List<Vector3> into)
    {
        into.Clear();
        if (FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0) into.Add(FarmFields.Instance.GridCenter);
        if (AnimalPen.Instance != null) into.Add(AnimalPen.Instance.transform.position);
        if (DeliveryZone.LoadingBay != null) into.Add(DeliveryZone.LoadingBay.transform.position);
        if (DeliveryZone.Market != null) into.Add(DeliveryZone.Market.transform.position);
        Vector3 c = Vector3.zero;
        if (into.Count > 0) { foreach (var p in into) c += p; c /= into.Count; }
        else if (Camera.main != null) c = Camera.main.transform.position;
        if (into.Count < 3)
        {
            // too few landmarks: a 90 m circle round them
            into.Clear();
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; into.Add(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 90f); }
        }
    }

    /// <summary>Closed Catmull-Rom loop through the points, t in 0..1.</summary>
    public static Vector3 PathPoint(List<Vector3> pts, float t)
    {
        int n = pts.Count;
        if (n == 0) return Vector3.zero;
        if (n == 1) return pts[0];
        t = Mathf.Repeat(t, 1f) * n;
        int i = Mathf.FloorToInt(t);
        float u = t - i;
        Vector3 p0 = pts[(i - 1 + n) % n], p1 = pts[i % n], p2 = pts[(i + 1) % n], p3 = pts[(i + 2) % n];
        float u2 = u * u, u3 = u2 * u;
        return 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (3f * p1 - p0 - 3f * p2 + p3) * u3);
    }

    private void Place(float t)
    {
        Vector3 p = PathPoint(path, t) + Vector3.up * Height;
        Vector3 ahead = PathPoint(path, t + 0.03f);
        transform.position = p;
        Vector3 look = ahead - p;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look.normalized);
    }

    private bool shots; private int shotsTaken;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (startDelay > 0f) { startDelay -= dt; Place(0f); return; }
        elapsed += dt;
        stats.Add(dt);
        frames++;
        if (PerfOverlay.CpuMs > 0f) { cpuSum += PerfOverlay.CpuMs; cpuN++; }
        if (PerfOverlay.GpuMsNow > 0f) { gpuSum += PerfOverlay.GpuMsNow; gpuN++; }
        long now = GC.GetTotalMemory(false); if (heap > 0 && now > heap) gcSum += now - heap; heap = now;
        drawLast = PerfOverlay.DrawCalls; if (drawLast >= 0f) drawSum += drawLast;
        if (dt > 0.05f) { hitches++; if (Hitches.Count < 40) Hitches.Add((dt * 1000f).ToString("0") + " ms after " + elapsed.ToString("0.0") + " s at " + transform.position.x.ToString("0") + ", " + transform.position.z.ToString("0")); }
        Place(elapsed / duration);
        if (shots && shotsTaken < 4 && elapsed >= duration * (shotsTaken + 0.5f) / 4f)
        {   // 4 screenshots along the path for the look audit (persistentDataPath/bench_<preset>_<n>.png)
            try { ScreenCapture.CaptureScreenshot(Path.Combine(Application.persistentDataPath, "bench_" + GraphicsEnhancer.Preset + "_" + shotsTaken + ".png")); } catch (Exception) { }
            shotsTaken++;
        }
        if (elapsed >= duration) Finish(true);
    }

    private void Finish(bool write)
    {
        foreach (var c in paused) if (c != null) c.enabled = true;
        paused.Clear();
        if (write)
        {
            LastResult = new PerfReport.Result { avgFps = stats.AvgFps, low = stats.OnePercentLowFps, avgMs = stats.AvgMs, worstMs = stats.WorstMs, cpuMs = cpuN > 0 ? (float)(cpuSum / cpuN) : 0f,
                gpuMs = gpuN > 0 ? (float)(gpuSum / gpuN) : 0f, gcKb = frames > 0 ? (float)(gcSum / frames / 1024.0) : 0f, draws = drawLast >= 0f ? (float)(drawSum / frames) : -1f, hitches = hitches };
            LastReport = Row(stats, PerfOverlay.MemoryMb(-1), DateTime.Now);
            if (log) try { Append(LogPath, LastReport); Debug.Log("[Benchmark] " + LastReport + " -> " + LogPath); }
            catch (Exception e) { Debug.LogWarning("[Benchmark] Could not write " + LogPath + ": " + e.Message); }
        }
        current = null;
        Destroy(gameObject);
        if (write && quitWhenDone) Application.Quit();
    }

    public const string Header = "| Date | Version | Preset | Resolution | Scale | Avg FPS | 1% low | Avg ms | Worst ms | RAM MB | GPU |\n|---|---|---|---|---|---|---|---|---|---|---|";

    /// <summary>One markdown table row for a finished run.</summary>
    public static string Row(FrameStats s, float memMb, DateTime when)
    {
        var inv = CultureInfo.InvariantCulture;
        string preset = QualitySettings.names != null && QualitySettings.GetQualityLevel() < QualitySettings.names.Length ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "?";
        string gpu;
        try { gpu = SystemInfo.graphicsDeviceName; } catch (Exception) { gpu = "?"; }
        return "| " + when.ToString("yyyy-MM-dd HH:mm", inv) + " | " + Application.version + " | " + preset + " | " + Screen.width + "x" + Screen.height
            + " | " + Mathf.RoundToInt(DynamicResolution.Scale(GraphicsEnhancer.EffectiveRenderScale) * 100f) + "% | " + s.AvgFps.ToString("0.0", inv)
            + " | " + s.OnePercentLowFps.ToString("0.0", inv) + " | " + s.AvgMs.ToString("0.00", inv) + " | " + s.WorstMs.ToString("0.0", inv)
            + " | " + memMb.ToString("0", inv) + " | " + (gpu ?? "?").Replace("|", "/") + " |";
    }

    /// <summary>Append a row, writing the title and table header when the file is new.</summary>
    public static void Append(string file, string row)
    {
        bool fresh = !File.Exists(file);
        using (var w = new StreamWriter(file, true))
        {
            if (fresh) { w.WriteLine("# Mazraa benchmark"); w.WriteLine(); w.WriteLine("60 s fly-over of the farm, pen, loading bay and market (Shift+F3 / -mazraa-benchmark). 1% low = average FPS of the slowest 1% of frames."); w.WriteLine(); w.WriteLine(Header); }
            w.WriteLine(row);
        }
    }
}
