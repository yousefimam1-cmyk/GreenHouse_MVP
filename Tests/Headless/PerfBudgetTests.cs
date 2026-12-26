// Performance budgets (docs/ROADMAP.md W2-13): what the game allocates and costs per frame while nothing special happens.
// The numbers come from mono and the fake engine, so they are for catching regressions, not real frame times.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class PerfBudgetTests
{
    // 24 Dec 2026, whole suite: 317184 B and 2.2 ms per frame before the fixes, 9387 B and 1.4 ms after (the fake engine makes some of it itself).
    // Raise a budget only with a reason in the commit: a breach means a system started to allocate or work every frame.
    const double IdleBytes = 12000, IdleMs = 5, OneBytes = 1800, DayWorstMs = 60;

    static Dictionary<string, double[]> Measure(int frames, float dt, Action each = null)
    {
        var p = FakeEngine.Profile = new Dictionary<string, double[]>();
        for (int i = 0; i < frames; i++) { FakeEngine.Tick(dt); each?.Invoke(); }
        FakeEngine.Profile = null;
        return p;
    }

    static void Print(string title, Dictionary<string, double[]> p, int frames)
    {
        Console.WriteLine("  " + title + ": " + (p.Values.Sum(v => v[1]) / frames).ToString("F0") + " bytes, " + (p.Values.Sum(v => v[0]) / frames).ToString("F3") + " ms per frame");
        foreach (var k in p.OrderByDescending(k => k.Value[1]).Take(22)) Console.WriteLine("    " + k.Key.PadRight(38) + (k.Value[1] / frames).ToString("F0").PadLeft(8) + " B/frame, worst " + k.Value[4].ToString("F0").PadLeft(8) + ", " + (k.Value[0] / frames * 1000).ToString("F0").PadLeft(6) + " us, worst " + (k.Value[3]).ToString("F1") + " ms, x" + (k.Value[2] / frames).ToString("F1"));
        Console.WriteLine("    most time: " + string.Join(", ", p.OrderByDescending(k => k.Value[0]).Take(16).Select(k => k.Key + " " + (k.Value[0] / frames * 1000).ToString("F0") + " us")));
    }

    static double Bytes(Dictionary<string, double[]> p, int frames) => p.Values.Sum(v => v[1]) / frames;
    static double Ms(Dictionary<string, double[]> p, int frames) => p.Values.Sum(v => v[0]) / frames;

    public static void Run()
    {
        Console.WriteLine("Performance budgets");
        if (GameManager.Instance == null) { Program.BuildWorld(); FakeEngine.Run(2f); }
        FakeEngine.Run(10f, 0.05f);

        // ---- what a normal frame costs (mono + fake engine: only good for comparing with the budget, not real times)
        const int N = 600;
        var idle = Measure(N, 1f / 60f);
        Print("standing on the farm", idle, N);
        T.Check("Budget: garbage per frame while standing on the farm", Bytes(idle, N) < IdleBytes, Bytes(idle, N).ToString("F0") + " of " + IdleBytes);
        T.Check("Budget: script time per frame while standing on the farm", Ms(idle, N) < IdleMs, Ms(idle, N).ToString("F2") + " of " + IdleMs);
        T.Check("Budget: scheduled logic under 2 ms (ARCHITECTURE.md)", TickScheduler.Main.LastFrameMs < 2f, TickScheduler.Main.LastFrameMs.ToString("F2"));
        string off = string.Join(", ", idle.Where(k => k.Value[1] / N > OneBytes).Select(k => k.Key + " " + (k.Value[1] / N).ToString("F0")));
        T.Check("Budget: no single system makes more than " + OneBytes + " bytes per frame", off == "", off);

        // ---- days: the morning (autosave, market, events) must not freeze a frame
        const int D = 1200;
        var days = Measure(D, 0.05f, () => { if (Time.frameCount % 60 == 0) WorldClock.Instance.NextDay(); });
        Print("20 days", days, D);
        foreach (var k in days.OrderByDescending(k => k.Value[3]).Take(6)) Console.WriteLine("    worst " + k.Key + " " + k.Value[3].ToString("F1") + " ms");
        var slow = days.Where(k => k.Value[3] > DayWorstMs).Select(k => k.Key + " " + k.Value[3].ToString("F0") + " ms").ToArray();
        T.Check("Budget: no system freezes a frame during 20 mornings", slow.Length == 0, string.Join(", ", slow));

        // ---- counts
        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToArray();
        T.Check("Budget: at most 40 lights on, 8 with shadows", lights.Length <= 40 && lights.Count(l => l.shadows != LightShadows.None) <= 8, lights.Length + " / " + lights.Count(l => l.shadows != LightShadows.None));
        int cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c => c.enabled && c.gameObject.activeInHierarchy && c.targetTexture == null);
        T.Check("Budget: one camera draws the screen", cams <= 1, "" + cams);
        if (UIManager.Instance != null && UIManager.Instance.IsUIOpened) UIManager.Instance.SetExternalPanel(false);
        FakeEngine.Run(0.2f, 1f / 60f);
        T.Check("Minimap is on screen for the render count", Minimap.Instance != null && Minimap.Instance.MiniShown, "panel " + (UIManager.Instance != null && UIManager.Instance.IsUIOpened) + " menu " + GameMenu.IsOpen);
        if (Minimap.Instance != null && Minimap.Instance.MiniShown)
        {
            int before = Minimap.Instance.MapRenders; FakeEngine.Run(5f, 1f / 60f);
            int shots = Minimap.Instance.MapRenders - before;
            T.Check("Minimap camera renders about once a second while standing, not 30 times", shots >= 3 && shots <= 7, "" + shots);
            Vector3 at = Minimap.Instance.MapCamera.transform.position;
            T.Check("...north-up and wider than the circle, so the picture can turn and slide under it", Minimap.Instance.MapCamera.orthographicSize > 0f && Mathf.Abs(Mathf.DeltaAngle(Minimap.Instance.MapCamera.transform.eulerAngles.y, 0f)) < 0.5f && Minimap.MiniOversize - Minimap.MiniMoveShare >= 1.1f, at.ToString());
        }

        // ---- far things tick slower, but cover the same time
        T.Check("Far tick: every frame near, 4th in the middle, 12th far away", FarTick.Every(10f * 10f) == 1 && FarTick.Every(80f * 80f) == 4 && FarTick.Every(300f * 300f) == 12);
        float saved = 0f, sum = 0f; int steps = 0; var eyeCam = FoliageGrass.ViewCamera();
        Vector3 far = (eyeCam != null ? eyeCam.transform.position : Vector3.zero) + new Vector3(300f, 0f, 0f);
        for (int i = 0; i < 120; i++) { FakeEngine.Tick(1f / 60f); float dt = FarTick.Dt(ref saved, far, 7); if (dt > 0f) { sum += dt; steps++; } }
        T.Check("Far tick: 2 s in about 10 steps add up to 2 s", eyeCam == null || steps >= 9 && steps <= 11 && sum + saved > 1.95f && sum + saved < 2.05f, steps + " steps, " + sum);

        // ---- quality chosen for the PC
        T.Check("Preset guess from the graphics card's memory (2 GB Low, 4 GB Medium, 6 GB High), test renderers keep High",
            AutoQuality.Guess(2048, "x") == 0 && AutoQuality.Guess(4096, "x") == 1 && AutoQuality.Guess(6144, "x") == 2 && AutoQuality.Guess(2048, "llvmpipe (LLVM)") == 2 && AutoQuality.Guess(0, "x") == 2);
        T.Check("Measured 20 ms GPU on High -> Medium, 12 ms -> High, 5 ms -> Ultra, 40 ms -> Low", AutoQuality.Choose(2, 20f, true) == 1 && AutoQuality.Choose(2, 12f, true) == 2 && AutoQuality.Choose(2, 5f, true) == 3 && AutoQuality.Choose(2, 40f, true) == 0);
        T.Check("Without a GPU clock (vSync) it never goes up", AutoQuality.Choose(1, 5f, false) == 1 && AutoQuality.Choose(1, 40f, false) == 0);
        T.Check("Dynamic resolution aims at 60, at 30 on very slow PCs", AutoQuality.Target(1, 2, 20f) == 60 && AutoQuality.Target(0, 2, 90f) == 30);

        // ---- report and graph
        var rs = new List<PerfReport.Result> { new PerfReport.Result { preset = 0, avgFps = 140f, low = 100f, gpuMs = 6f, cpuMs = 4f }, new PerfReport.Result { preset = 1, avgFps = 90f, low = 62f, gpuMs = 11f, cpuMs = 4f }, new PerfReport.Result { preset = 2, avgFps = 58f, low = 41f, gpuMs = 17f, cpuMs = 4f, hitches = 2 } };
        string md = PerfReport.Build(rs, "- High: 80 ms", "GPU x", "Textures", new DateTime(2026, 12, 24));
        T.Check("Report: advice, one row per preset, hitches, memory", PerfReport.Advice(rs) == "Medium holds 60 FPS" && md.Contains("| High | 58.0 | 41.0 |") && md.Contains("80 ms") && md.Contains("## Memory"), PerfReport.Advice(rs));
        var g = new FrameGraph(8, 50); g.Add(16f); g.Add(60f);
        T.Check("Frame graph: bar height follows the time, colours at 60 / 30 FPS", g.BarHeight(16f) == 16 && g.BarHeight(60f) == 50 && FrameGraph.ColorFor(16f).g > FrameGraph.ColorFor(16f).r && FrameGraph.ColorFor(60f).r > FrameGraph.ColorFor(60f).g);
        T.Check("Memory estimate: 2048 DXT5 with mips = 5.3 MB", Math.Abs(MemoryReport.TextureMb(2048, 2048, TextureFormat.DXT5, true, false) - 5.33f) < 0.05f);

        // ---- autosave on the worker thread, slot included
        int slot0 = SaveSlots.ActiveSlot;
        SaveSlots.ActiveSlot = 3; SaveData.SetString("mazraa.perftest", "auto"); SaveSlots.Autosave();
        T.Check("Autosave writes the save and the slot in the background", SaveSlots.HasSlot(3) && SaveData.IsReadable(SaveSlots.SlotPath(3)) && System.IO.File.ReadAllText(SaveSlots.SlotPath(3)).Contains("auto") && System.IO.File.ReadAllText(SaveData.Path).Contains("auto"));
        int d; int m; string at3; T.Check("...with its day in the slot card", SaveSlots.Info(3, out d, out m, out at3) && d == WorldClock.Instance.Day);
        SaveSlots.Delete(3); SaveSlots.ActiveSlot = slot0;
    }
}
