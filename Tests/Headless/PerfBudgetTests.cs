// Performance budgets (docs/ROADMAP.md W2-13): what the game allocates and costs per frame while nothing special happens.
// The numbers come from mono and the fake engine, so they are for catching regressions, not real frame times.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class PerfBudgetTests
{
    // Raise a budget only with a reason in the commit: a breach means a system started to allocate or work every frame.
    const double IdleBytes = 6000, IdleMs = 4, OneBytes = 1200, DayWorstMs = 60;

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
        // ---- days: the morning (autosave, market, events) must not freeze a frame
        const int D = 1200;
        var days = Measure(D, 0.05f, () => { if (Time.frameCount % 60 == 0) WorldClock.Instance.NextDay(); });
        Print("20 days", days, D);
    }
}
