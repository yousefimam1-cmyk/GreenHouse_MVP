#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Scenario "perf": which script costs what, in the real engine. Nothing is drawn; every component type with an Update,
/// LateUpdate, FixedUpdate or OnGUI is switched off for a moment and the frame without it is compared with the frame before
/// and after. Result in perf_scripts.txt, plus the loaded textures and meshes and the time to load the farm.
/// </summary>
public partial class SladePlaytest
{
    private struct Cost { public double ms, bytes; }
    private Cost cost;

    private IEnumerator Sample(int frames)
    {
        var sw = new System.Diagnostics.Stopwatch(); double bytes = 0; long heap = GC.GetTotalMemory(false);
        yield return null; sw.Start();
        for (int i = 0; i < frames; i++) { yield return null; long h = GC.GetTotalMemory(false); if (h > heap) bytes += h - heap; heap = h; }
        cost = new Cost { ms = sw.Elapsed.TotalMilliseconds / frames, bytes = bytes / frames };
    }

    private IEnumerator PerfBody()
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const int N = 120;
        Pace(1f / 60f, 100000); yield return Frames(120);
        var types = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m != null && m != this && m.isActiveAndEnabled).GroupBy(m => m.GetType())
            .Where(g => new[] { "Update", "LateUpdate", "FixedUpdate", "OnGUI" }.Any(n => g.Key.GetMethod(n, F, null, Type.EmptyTypes, null) != null)).ToList();
        yield return Sample(600); var whole = cost;
        var rows = new List<KeyValuePair<double, string>>(); double allMs = 0, allBytes = 0;
        foreach (var g in types)
        {
            var list = g.Where(m => m != null && m.enabled).ToList(); if (list.Count == 0) continue;
            yield return Sample(N); var a = cost;
            foreach (var m in list) if (m != null) m.enabled = false;
            yield return Sample(N); var off = cost;
            foreach (var m in list) if (m != null) m.enabled = true;
            yield return Sample(N); var b = cost;
            double ms = (a.ms + b.ms) * 0.5 - off.ms, by = (a.bytes + b.bytes) * 0.5 - off.bytes; allMs += ms; allBytes += by;
            rows.Add(new KeyValuePair<double, string>(ms * 1000 + by * 0.05, g.Key.Name.PadRight(30) + " x" + list.Count.ToString().PadRight(4) + ms.ToString("F3").PadLeft(8) + " ms " + by.ToString("F0").PadLeft(8) + " bytes per frame"));
        }
        rows.Sort((x, y) => y.Key.CompareTo(x.Key));
        var t = new StringBuilder("whole frame, nothing drawn: " + whole.ms.ToString("F2") + " ms, " + whole.bytes.ToString("F0") + " bytes\nall scripts below: " + allMs.ToString("F2") + " ms, " + allBytes.ToString("F0") + " bytes\n\n");
        foreach (var r in rows) t.Append(r.Value).Append('\n');
        var mem = typeof(GameManager).Assembly.GetType("MemoryReport");   // older players do not have it (before / after runs)
        if (mem != null) t.Append("\n").Append(mem.GetMethod("Text").Invoke(null, new object[] { 25 }));
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "perf_scripts.txt"), t.ToString());
        Debug.Log("[Perf]\n" + t);
        Note("whole frame without drawing " + whole.ms.ToString("F2") + " ms, " + whole.bytes.ToString("F0") + " bytes; top: " + string.Join(" | ", rows.Take(6).Select(r => string.Join(" ", r.Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)))));
        // a morning with the autosave, frame by frame
        float worst = 0f;
        for (int d = 0; d < 5; d++) { WorldClock.Instance.NextDay(); for (int i = 0; i < 90; i++) { float r0 = Time.realtimeSinceStartup; yield return null; worst = Mathf.Max(worst, (Time.realtimeSinceStartup - r0) * 1000f); } }
        Note("worst frame in 5 mornings " + worst.ToString("F1") + " ms");
        yield return Shot("after_perf");
    }
}
#endif
