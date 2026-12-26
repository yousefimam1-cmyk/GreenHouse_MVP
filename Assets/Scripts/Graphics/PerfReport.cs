using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// One key (F10, or -mazraa-perf-report on the command line): flies the benchmark route on Low, Medium, High and Ultra and
/// writes MAZRAA_PERF_REPORT.md next to the save files: this PC, FPS, CPU / GPU ms, hitches with their place, the biggest
/// textures and meshes, and which preset holds 60. F10 again stops it. The player's own settings come back afterwards.
/// </summary>
public class PerfReport : MonoBehaviour
{
    public const float SecondsPerPreset = 20f, Settle = 3f;
    public static bool Running => current != null;
    public static string Status { get; private set; } = "";
    public static string LogPath => Path.Combine(Application.persistentDataPath, "MAZRAA_PERF_REPORT.md");
    private static PerfReport current;

    public struct Result
    {
        public int preset; public float avgFps, low, avgMs, worstMs, cpuMs, gpuMs, gcKb, draws; public int hitches;
        public float LoadMs => Mathf.Max(gpuMs, cpuMs) > 0f ? Mathf.Max(gpuMs, cpuMs) : avgMs;
    }

    private readonly List<Result> results = new List<Result>();
    private readonly StringBuilder hitchLog = new StringBuilder();
    private int oldVsync, oldFps, oldPreset;
    private bool quit, restored, oldBackground;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { current = null; Status = ""; SaveData.ReadOnly = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CommandLine()
    {
        try { if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mazraa-perf-report") < 0) return; } catch (Exception) { return; }
        Run(); if (current != null) { current.quit = true; SaveData.ReadOnly = true; }
    }

    public static void Run()
    {
        if (current != null || MazraaBenchmark.Running) return;
        var go = new GameObject("Mazraa Perf Report");
        DontDestroyOnLoad(go);
        current = go.AddComponent<PerfReport>();
    }

    public static void Cancel() { if (current == null) return; MazraaBenchmark.Cancel(); current.Restore(); Destroy(current.gameObject); current = null; }

    private IEnumerator Start()
    {
        oldVsync = QualitySettings.vSyncCount; oldFps = Application.targetFrameRate; oldPreset = GraphicsEnhancer.Preset;
        oldBackground = Application.runInBackground; Application.runInBackground = true;   // clicking another window must not count as one very long frame
        if (quit) for (float t = 0f; t < 10f; t += Time.unscaledDeltaTime) yield return null;   // unattended: let the loading screen finish first
        for (int p = 0; p < GraphicsEnhancer.PresetCount; p++)
        {
            Status = "Performance test " + (p + 1) + " / " + GraphicsEnhancer.PresetCount + "  -  F10: stop";
            GraphicsEnhancer.Preview(p);
            DynamicResolution.Factor = 1f;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;   // after the preset: a quality level brings its own vSync
            MazraaBenchmark.Hitches.Clear();
            var b = MazraaBenchmark.Run(SecondsPerPreset, Settle);
            if (b == null) break;
            b.log = false;
            while (MazraaBenchmark.Running) yield return null;
            var r = MazraaBenchmark.LastResult; r.preset = p; results.Add(r);
            foreach (var h in MazraaBenchmark.Hitches) hitchLog.Append("- ").Append(Name(p)).Append(": ").Append(h).Append('\n');
        }
        Restore();
        string text = Build(results, hitchLog.ToString(), Hardware(), MemoryReport.Text(15), DateTime.Now);
        try { File.WriteAllText(LogPath, text); Debug.Log("[PerfReport] " + LogPath + "\n" + text); } catch (Exception e) { Debug.LogWarning("[PerfReport] Could not write " + LogPath + ": " + e.Message); }
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T("Performance report saved"));
        bool close = quit;
        current = null; Status = "";
        Destroy(gameObject);
        if (close) Application.Quit();
        else if (!Application.isEditor) Application.OpenURL("file:///" + Application.persistentDataPath.Replace('\\', '/').Replace(" ", "%20"));   // shows the file
    }

    private void Restore()
    {
        if (restored) return;
        restored = true;
        GraphicsEnhancer.Preview(oldPreset);
        QualitySettings.vSyncCount = oldVsync; Application.targetFrameRate = oldFps; Application.runInBackground = oldBackground;
    }

    private void OnDestroy() { Restore(); if (current == this) current = null; }

    private static string Name(int p) => GameSettings.PresetName(p);

    /// <summary>The best preset that holds 60 with room to spare, or 30 on Low when none does.</summary>
    public static string Advice(List<Result> rs)
    {
        for (int i = rs.Count - 1; i >= 0; i--) if (rs[i].low >= 55f && rs[i].LoadMs <= 15.5f) return Name(rs[i].preset) + " holds 60 FPS";
        for (int i = rs.Count - 1; i >= 0; i--) if (rs[i].avgFps >= 60f) return Name(rs[i].preset) + " averages 60 FPS, with drops: turn on dynamic resolution (60)";
        return rs.Count > 0 && rs[0].low >= 28f ? "Low holds 30 FPS" : "Below 30 FPS even on Low";
    }

    public static string Build(List<Result> rs, string hitches, string hardware, string memory, DateTime when)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("# Mazraa performance report\n\n");
        sb.Append(when.ToString("yyyy-MM-dd HH:mm", inv)).Append(", game ").Append(Application.version).Append(", ").Append(Screen.width).Append('x').Append(Screen.height).Append('\n').Append(hardware).Append("\n\n**").Append(Advice(rs)).Append("**\n\n");
        sb.Append("| Preset | Avg FPS | 1% low | Avg ms | Worst ms | CPU ms | GPU ms | Garbage KB/frame | Draw calls | Hitches > 50 ms |\n|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in rs)
            sb.Append("| ").Append(Name(r.preset)).Append(" | ").Append(r.avgFps.ToString("0.0", inv)).Append(" | ").Append(r.low.ToString("0.0", inv)).Append(" | ").Append(r.avgMs.ToString("0.00", inv)).Append(" | ").Append(r.worstMs.ToString("0.0", inv))
              .Append(" | ").Append(r.cpuMs > 0f ? r.cpuMs.ToString("0.00", inv) : "n/a").Append(" | ").Append(r.gpuMs > 0f ? r.gpuMs.ToString("0.00", inv) : "n/a").Append(" | ").Append(r.gcKb.ToString("0.0", inv)).Append(" | ").Append(r.draws >= 0f ? r.draws.ToString("0", inv) : "n/a").Append(" | ").Append(r.hitches).Append(" |\n");
        if (!string.IsNullOrEmpty(hitches)) sb.Append("\n## Hitches\n").Append(hitches);
        return sb.Append("\n## Memory\n").Append(memory).ToString();
    }

    private static string Hardware()
    {
        try { return SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " MB), " + SystemInfo.processorType + " x" + SystemInfo.processorCount + ", " + SystemInfo.systemMemorySize + " MB RAM"; }
        catch (Exception) { return "?"; }
    }
}
