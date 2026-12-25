// Layout: the placed objects of the farm core, judged like a site plan (LAYOUT.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

static class LayoutTests
{
    public static void Run()
    {
        Console.WriteLine("Layout");
        if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        string outDir = Environment.GetEnvironmentVariable("MAZRAA_LAYOUT_OUT");
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(4f, 0.05f);
            DesertDressing.Instance.BuildAll(); FakeEngine.Run(0.5f);
            if (!string.IsNullOrEmpty(outDir)) Tree(Path.Combine(outDir, "tree_" + region + ".txt"));
        }
    }
    static void Tree(string path)
    {
        var sb = new System.Text.StringBuilder(); Vector3 c = DesertDressing.Instance.FarmCenter;
        sb.AppendLine("FarmCenter " + c);
        foreach (var go in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.parent == null).OrderBy(t => t.name)) Walk(go, 0, sb, c);
        File.WriteAllText(path, sb.ToString());
    }
    static void Walk(Transform t, int depth, System.Text.StringBuilder sb, Vector3 c)
    {
        if (depth > 2) return; Vector3 p = t.position; float d = new Vector2(p.x - c.x, p.z - c.z).magnitude;
        if (depth > 0 && d > 220f) return;
        int kids = t.childCount; var cols = t.GetComponentsInChildren<Collider>(true); Bounds b = new Bounds(p, Vector3.zero); foreach (var k in cols) b.Encapsulate(k.bounds);
        string comps = string.Join(",", t.GetComponents<Component>().Select(x => x.GetType().Name).Where(n => n != "Transform").Take(5));
        sb.AppendLine($"{new string(' ', depth * 2)}{t.name} | p {p.x:0.0} {p.y:0.00} {p.z:0.0} yaw {t.eulerAngles.y:0} | kids {kids} cols {cols.Length} box {b.size.x:0.0}x{b.size.z:0.0} @ {b.center.x:0.0},{b.center.z:0.0} | {(t.gameObject.activeInHierarchy ? "" : "OFF ")}{comps}");
        var seen = new Dictionary<string, int>();
        for (int i = 0; i < kids; i++) { var k = t.GetChild(i); string n = System.Text.RegularExpressions.Regex.Replace(k.name, @"[\d\s\-_()]+$", ""); seen.TryGetValue(n, out int m); seen[n] = m + 1; if (m < 3) Walk(k, depth + 1, sb, c); }
    }
}
