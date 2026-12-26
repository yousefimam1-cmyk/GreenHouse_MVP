// Performance tools: frame statistics (avg / 1% low), dynamic resolution, F3 overlay text, benchmark log,
// shader prewarm hook, minimap render throttle, background save write.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

static class PerfTests
{
    static bool Near(float a, float b, float eps = 0.01f) => Math.Abs(a - b) <= eps;

    public static void Run()
    {
        Console.WriteLine("Performance tools");

        // ---- frame statistics
        var s = new FrameStats(100);
        T.Check("Empty stats read 0", s.AvgFps == 0f && s.OnePercentLowFps == 0f && s.AvgMs == 0f && s.WorstMs == 0f);
        for (int i = 0; i < 100; i++) s.Add(1f / 60f);
        T.Check("Steady 60 FPS: avg 60, 1% low 60, 16.7 ms", Near(s.AvgFps, 60f, 0.05f) && Near(s.OnePercentLowFps, 60f, 0.05f) && Near(s.AvgMs, 16.667f, 0.01f), s.AvgFps + " " + s.OnePercentLowFps);
        s.Clear();
        for (int i = 0; i < 99; i++) s.Add(0.010f);
        s.Add(0.100f);   // one 100 ms hitch in 100 frames
        T.Check("Average FPS = frames / total time (100 / 1.09 s)", Near(s.AvgFps, 100f / 1.09f, 0.01f), "" + s.AvgFps);
        T.Check("1% low of 100 frames = the single worst frame (10 FPS)", Near(s.OnePercentLowFps, 10f, 0.001f), "" + s.OnePercentLowFps);
        T.Check("Worst frame 100 ms, avg 10.9 ms", Near(s.WorstMs, 100f, 0.01f) && Near(s.AvgMs, 10.9f, 0.01f), s.WorstMs + " " + s.AvgMs);
        T.Check("5% low averages the 5 slowest frames", Near(s.LowFps(0.05f), 5f / (0.1f + 4 * 0.01f), 0.01f), "" + s.LowFps(0.05f));
        var r = new FrameStats(200);
        for (int i = 0; i < 200; i++) r.Add(i < 198 ? 0.01f : 0.05f);
        T.Check("1% low of 200 frames averages the 2 slowest", Near(r.OnePercentLowFps, 20f, 0.001f), "" + r.OnePercentLowFps);
        var ring = new FrameStats(10);
        for (int i = 0; i < 10; i++) ring.Add(0.1f);
        for (int i = 0; i < 10; i++) ring.Add(0.02f);
        T.Check("Ring buffer keeps only the last frames (old hitches age out)", ring.Count == 10 && Near(ring.AvgFps, 50f, 0.01f) && Near(ring.OnePercentLowFps, 50f, 0.01f), ring.AvgFps + " " + ring.OnePercentLowFps);
        int before = ring.Count; ring.Add(0f); ring.Add(-1f); ring.Add(float.PositiveInfinity);
        T.Check("Paused (0) and bad frame times are ignored", ring.Count == before && Near(ring.AvgFps, 50f, 0.01f));
        var odd = new FrameStats(3);
        odd.Add(0.01f);
        T.Check("1% low with fewer than 100 frames uses at least one frame", Near(odd.OnePercentLowFps, 100f, 0.01f));

        // ---- overlay text
        string txt = PerfOverlay.Format(s, 2048, 1234f, 80, false);
        T.Check("Overlay shows FPS, 1% low, ms, worst, GC KB/frame, RAM, scale", txt.Contains("92 FPS") && txt.Contains("1% low 10") && txt.Contains("10.9 ms") && txt.Contains("worst 100.0") && txt.Contains("GC 2.0 KB/frame") && txt.Contains("RAM 1234 MB") && txt.Contains("Scale 80%"), txt);
        T.Check("Overlay says n/a when the GC counter is unavailable", PerfOverlay.Format(s, -1, 1f, 100, true).Contains("GC n/a") && PerfOverlay.Format(s, -1, 1f, 100, true).Contains("BENCHMARK"));
        T.Check("Memory falls back to the managed heap", PerfOverlay.MemoryMb(-1) > 0f && Near(PerfOverlay.MemoryMb(1024L * 1024 * 512), 512f));
        PerfOverlay.Ensure();
        var ov = PerfOverlay.Instance;
        T.Check("Perf overlay object exists and starts hidden", ov != null && !PerfOverlay.Visible);
        FakeEngine.Run(0.5f);
        T.Check("Overlay records frames while hidden (ready the moment F3 is pressed)", ov.Stats.Count > 0);
        PerfOverlay.Visible = true; FakeEngine.Run(0.6f);
        T.Check("Visible overlay builds its text", ov.Text.Contains("FPS") && ov.Text.Contains("1% low"), ov.Text);
        PerfOverlay.Visible = false;

        // ---- dynamic resolution
        int oldTarget = GameSettings.DynamicResTarget;
        GameSettings.DynamicResTarget = 0;
        T.Check("Dynamic resolution off: scale = chosen render scale", Near(DynamicResolution.Scale(0.8f), 0.8f) && Near(DynamicResolution.Scale(1.5f), 1f) && Near(DynamicResolution.Scale(0.2f), 0.5f));
        T.Check("Slow frames (20 ms vs 16.7 target) step the scale down 5%", Near(DynamicResolution.Step(1f, 20f, 16.67f), 0.95f));
        T.Check("Frames near the target hold the scale", Near(DynamicResolution.Step(0.8f, 16f, 16.67f), 0.8f));
        T.Check("Headroom (<80% of target) steps back up 2.5%, never above 1", Near(DynamicResolution.Step(0.8f, 10f, 16.67f), 0.825f) && Near(DynamicResolution.Step(0.99f, 5f, 16.67f), 1f));
        T.Check("Never below 50%", Near(DynamicResolution.Step(0.52f, 50f, 16.67f), 0.5f));
        GameSettings.DynamicResTarget = 60;
        T.Check("Dynamic resolution target is a setting (0/30/45/60)", GameSettings.DynamicResTarget == 60);
        DynamicResolution.Factor = 1f;
        for (int i = 0; i < 40; i++) DynamicResolution.Tick(25f, 0.025f);   // 1 s of 40 FPS frames
        float f1 = DynamicResolution.Factor;
        T.Check("Sustained 40 FPS against a 60 target lowers the render scale", f1 < 1f && f1 >= 0.5f, "" + f1);
        T.Check("Scale never above the chosen render scale", DynamicResolution.Scale(0.7f) <= 0.7f + 1e-4f && DynamicResolution.Scale(0.7f) >= 0.5f);
        for (int i = 0; i < 400; i++) DynamicResolution.Tick(8f, 0.008f);
        T.Check("With headroom it climbs back to full scale", Near(DynamicResolution.Factor, 1f), "" + DynamicResolution.Factor);
        GameSettings.DynamicResTarget = 0; DynamicResolution.Tick(0f, 0.01f);
        T.Check("Turning it off resets the factor", Near(DynamicResolution.Factor, 1f));
        GameSettings.DynamicResTarget = oldTarget;
        GameSettings.DynamicResTarget = 45; GameSettings.ResetDisplayDefaults();
        T.Check("Display reset clears dynamic resolution", GameSettings.DynamicResTarget == 0);
        var scaler = UnityEngine.Rendering.DynamicResolutionHandler.Scaler;
        T.Check("HDRP dynamic-resolution scaler is installed", scaler == null || scaler() >= 50f && scaler() <= 100f);

        // ---- benchmark
        var pts = new List<Vector3> { new Vector3(0, 0, 0), new Vector3(100, 0, 0), new Vector3(100, 0, 100), new Vector3(0, 0, 100) };
        T.Check("Benchmark path passes through each landmark", (MazraaBenchmark.PathPoint(pts, 0f) - pts[0]).magnitude < 0.01f && (MazraaBenchmark.PathPoint(pts, 0.25f) - pts[1]).magnitude < 0.01f && (MazraaBenchmark.PathPoint(pts, 0.5f) - pts[2]).magnitude < 0.01f);
        T.Check("Benchmark path is a closed loop", (MazraaBenchmark.PathPoint(pts, 1f) - pts[0]).magnitude < 0.01f && (MazraaBenchmark.PathPoint(pts, 0.999f) - pts[0]).magnitude < 2f);
        var built = new List<Vector3>(); MazraaBenchmark.BuildPath(built);
        T.Check("Benchmark path has at least 3 points", built.Count >= 3, "" + built.Count);
        string row = MazraaBenchmark.Row(s, 777f, new DateTime(2026, 12, 8, 10, 30, 0));
        T.Check("Benchmark row: date, preset, avg FPS, 1% low, ms, RAM, GPU", row.StartsWith("| 2026-12-08 10:30 |") && row.Contains("| 91.7 |") && row.Contains("| 10.0 |") && row.Contains("| 10.90 |") && row.Contains("| 777 |") && row.Contains("Fake GPU") && row.EndsWith("|"), row);
        string log = Path.Combine(FakeEngine.PersistentPath, "bench_test.md");
        if (File.Exists(log)) File.Delete(log);
        MazraaBenchmark.Append(log, row); MazraaBenchmark.Append(log, row);
        string text = File.ReadAllText(log);
        T.Check("Benchmark log: one header, one row per run", text.Split(new[] { "| Date |" }, StringSplitOptions.None).Length == 2 && text.Split(new[] { "| 2026-12-08" }, StringSplitOptions.None).Length == 3 && text.StartsWith("# Mazraa benchmark"));
        if (File.Exists(MazraaBenchmark.LogPath)) File.Delete(MazraaBenchmark.LogPath);
        var b = MazraaBenchmark.Run(5f, 0f);
        T.Check("Benchmark starts (and a second start is ignored)", b != null && MazraaBenchmark.Running && MazraaBenchmark.Run(5f) == null);
        FakeEngine.Run(0.2f);
        var others = new List<Camera>(); foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c.gameObject != b.gameObject && c.targetTexture == null && c.enabled) others.Add(c);
        T.Check("Only the benchmark camera renders during the run", others.Count == 0, "" + others.Count);
        FakeEngine.Run(6f);
        T.Check("Benchmark finishes and writes BENCHMARK.md", !MazraaBenchmark.Running && File.Exists(MazraaBenchmark.LogPath) && File.ReadAllText(MazraaBenchmark.LogPath).Contains(MazraaBenchmark.LastReport ?? "#"), MazraaBenchmark.LastReport);
        T.Check("Player camera is back on after the run", Camera.main == null || Camera.main.enabled);

        // ---- shader prewarm
        T.Check("Shader prewarm without a recorded collection is a no-op", ShaderPrewarm.Step() && !ShaderPrewarm.HasCollection);

        // ---- minimap render throttle
        float next = 0f;
        T.Check("Minimap renders on the first frame", Minimap.RenderDue(ref next, 10f, 0.1f));
        T.Check("...not again inside the interval", !Minimap.RenderDue(ref next, 10.05f, 0.1f));
        T.Check("...and again after it", Minimap.RenderDue(ref next, 10.11f, 0.1f));
        T.Check("Interval 0 renders every frame", Minimap.RenderDue(ref next, 10.12f, 0f));
        next = 500f;
        T.Check("A clock jump back (new session) re-arms the minimap render", Minimap.RenderDue(ref next, 1f, 0.1f));

        // ---- background save write
        SaveData.SetString("mazraa.perftest", "hello");
        SaveData.Save();
        Time.unscaledTime += 10f;
        SaveData.Tick();
        SaveData.WaitForWrite();
        T.Check("Timed save flush writes the file (on a worker thread)", File.Exists(SaveData.Path) && File.ReadAllText(SaveData.Path).Contains("mazraa.perftest"));
        SaveData.SetString("mazraa.perftest", "world"); SaveData.Save();
        Time.unscaledTime += 10f;
        SaveData.Tick();
        SaveData.Flush(true);   // a forced flush right after waits for the background write (no interleaved file swap)
        T.Check("Forced flush after a background write leaves a readable save", SaveData.IsReadable(SaveData.Path) && File.ReadAllText(SaveData.Path).Contains("world") && SaveData.GetString("mazraa.perftest", "") == "world");
    }
}
