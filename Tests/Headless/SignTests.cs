// Scan of every painted sign on both maps (SignBoard.All): level, the words in the middle of the board with the board behind every
// part of them, nothing in front, readable side out, foot on the ground, clear of the roads, room to stand and read. MAZRAA_ONLY=Sign.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public static class SignTests
{
    struct Tri { public Vector3 a, b, c; public string name; }

    static readonly int[] CubeT = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };

    class Baked { public Mesh mesh; public Vector3 pos; public Vector3[] v; public Vector3 lo, hi; }
    static readonly Dictionary<MeshFilter, Baked> baked = new Dictionary<MeshFilter, Baked>();
    static Vector3[] Points(MeshFilter f, out Vector3 lo, out Vector3 hi)
    {
        lo = hi = default; if (f.sharedMesh == null) return null; var t = f.transform;
        if (!baked.TryGetValue(f, out var b) || b.mesh != f.sharedMesh || (b.pos - t.position).sqrMagnitude > 1e-6f)
        {
            b = new Baked { mesh = f.sharedMesh, pos = t.position, v = f.sharedMesh.vertices, lo = Vector3.one * 1e9f, hi = Vector3.one * -1e9f };
            if (b.v != null && b.v.Length > 0) { b.v = b.v.Select(t.TransformPoint).ToArray(); foreach (var p in b.v) { b.lo = Vector3.Min(b.lo, p); b.hi = Vector3.Max(b.hi, p); } }
            baked[f] = b;
        }
        lo = b.lo; hi = b.hi; return b.v;
    }

    static List<Tri> Near(Vector3 at, float r)
    {
        var l = new List<Tri>();
        foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (f == null || !f.gameObject.activeInHierarchy || f.name == "Crops") continue;
            var t = f.transform; Vector3[] v = Points(f, out Vector3 blo, out Vector3 bhi); int[] tr = null;
            if (v != null && v.Length > 0 && (blo.x > at.x + r || bhi.x < at.x - r || blo.z > at.z + r || bhi.z < at.z - r)) continue;
            var mr = f.GetComponent<MeshRenderer>(); if (mr == null || !mr.enabled) continue;
            if (v == null || v.Length == 0)
            {   // primitives have no vertices in the fake engine: their box
                if ((t.position - at).magnitude > r + t.lossyScale.magnitude) continue;
                v = new Vector3[8]; float h = f.sharedMesh != null && f.sharedMesh.name.Contains("Cylinder") ? 1f : 0.5f; for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) - 0.5f, ((i >> 1 & 1) - 0.5f) * 2f * h, (i >> 2) - 0.5f); for (int i = 0; i < 8; i++) v[i] = t.TransformPoint(v[i]); tr = CubeT;
            }
            else tr = f.sharedMesh.triangles;
            for (int i = 0; i + 2 < tr.Length; i += 3)
            {
                Vector3 a = v[tr[i]], b = v[tr[i + 1]], c = v[tr[i + 2]];
                Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c));
                if (lo.x > at.x + r || hi.x < at.x - r || lo.z > at.z + r || hi.z < at.z - r || lo.y > at.y + r || hi.y < at.y - r) continue;
                l.Add(new Tri { a = a, b = b, c = c, name = (f.transform.parent != null ? f.transform.parent.name + "/" : "") + f.name });
            }
        }
        return l;
    }

    static float Hit(List<Tri> l, Vector3 o, Vector3 d, float max, out string what)
    {
        float best = max; what = "";
        foreach (var t in l)
        {
            Vector3 e1 = t.b - t.a, e2 = t.c - t.a, p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p); if (Math.Abs(det) < 1e-9f) continue;
            float inv = 1f / det; Vector3 s = o - t.a; float u = Vector3.Dot(s, p) * inv; if (u < 0f || u > 1f) continue; Vector3 q = Vector3.Cross(s, e1); float w = Vector3.Dot(d, q) * inv; if (w < 0f || u + w > 1f) continue;
            float k = Vector3.Dot(e2, q) * inv; if (k > 0f && k < best) { best = k; what = t.name; }
        }
        return best;
    }

    static string Name(SignBoard s) { var l = new List<string>(); for (var t = s.transform.parent; t != null && l.Count < 2; t = t.parent) l.Add(t.name); l.Reverse(); return string.Join("/", l) + " \"" + (s.texts[0].text ?? "").Replace("\n", " / ") + "\""; }

    /// <summary>What is wrong with one sign ("" = nothing).</summary>
    public static string Faults(SignBoard s)
    {
        var bad = new List<string>(); var t = s.transform; Vector3 sc = t.lossyScale; float w = s.width * sc.x, h = s.height * sc.y;
        if (Vector3.Dot(t.up, Vector3.up) < 0.9995f) bad.Add("not level " + (Mathf.Acos(Mathf.Clamp(Vector3.Dot(t.up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg).ToString("0.0"));
        var near = Near(t.position, Mathf.Max(3f, w));
        bool modelled = t.parent != null && (t.parent.name == GreenhouseHouse.Name || t.parent.name.StartsWith("Sell Point"));   // its board is in the FBX, which has no triangles here: 1.1 x 0.34 m, middle at 3.55, face at 8.785 (measured in Blender); the sell points are merged into one mesh, which the fake engine leaves empty. The robot looks at both
        for (int side = 0; side < s.texts.Count; side++)
        {
            var words = s.texts[side].transform; Vector3 outward = s.Out(side), right = t.right;
            if (Vector3.Dot(words.forward, outward) > -0.999f) bad.Add("mirrored or turned words");
            Vector3 mid = words.position; string at;
            if (string.IsNullOrEmpty(s.texts[side].text)) bad.Add("no words");
            if (s.texts[side].alignment != (s.Sided ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline)) bad.Add("words not centred");
            var box = ((RectTransform)words).sizeDelta; if (box.x > s.width + 0.001f || box.y > s.height + 0.001f || !s.texts[side].enableAutoSizing) bad.Add("words may leave the board");
            foreach (float x in new[] { -0.44f, 0f, 0.44f }) foreach (float y in new[] { -0.38f, 0f, 0.38f })
            {
                Vector3 p = t.position + right * (x * w) + t.up * (y * h); p += outward * Vector3.Dot(mid - p, outward);
                float back = Hit(near, p, -outward, 1f, out at);
                if (!modelled && back > 0.045f) { bad.Add("no board behind the words at " + x + "," + y + " (side " + side + ", " + back.ToString("0.00") + " m " + at + ")"); break; }
                if (back < 0.003f) { bad.Add("flickers with " + at); break; }
                float front = Hit(near, p, outward, 0.7f, out at);
                if (front < 0.7f) { bad.Add("covered by " + at + " " + front.ToString("0.00") + " m in front (side " + side + ")"); break; }
            }
        }
        return string.Join("; ", bad.Distinct());
    }

    public static void Run()
    {
        Console.WriteLine("Signs: every painted board on both maps"); if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(1f); var w = OpenWorld.Instance; w.BuildWorld(); FakeEngine.Run(1.5f);
            SignBoard.All.RemoveAll(s => s == null); var all = SignBoard.All.ToList(); var bad = new List<string>();
            foreach (var on in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (on.GetComponent<TextMeshPro>() != null && on.GetComponent<Billboard>() == null && on.GetComponentInParent<SignBoard>() == null && on.name != "Bark" && on.name != "Screen")   /* the live screen of the water panel is no sign */ bad.Add("a text of its own way: " + on.parent?.name + "/" + on.name);
            baked.Clear(); Vector3 last = Vector3.one * 1e6f; all = all.OrderBy(s => Mathf.Round(s.transform.position.x / 80f)).ThenBy(s => s.transform.position.z).ToList();
            foreach (var s in all)
            {
                if ((s.transform.position - last).magnitude > 70f) { last = s.transform.position; w.StreamNow(last); }
                string f = Faults(s); if (f != "") { bad.Add(Name(s) + ": " + f); continue; }
                // free of the roads: the board's ends are off the asphalt (a gateway sign hangs high over it)
                if (s.transform.position.y - w.GroundY(s.transform.position) < 3f && !w.Layout.InCore(s.transform.position))
                    foreach (float e in new[] { -0.5f, 0.5f }) { Vector3 p = s.transform.position + s.transform.right * (e * s.width * s.transform.lossyScale.x); if (w.Shape.RoadDistance(p, out _, out float half) < half + 0.2f) { bad.Add(Name(s) + ": in the road"); break; } }
                // somebody can stand before it and see it
                float up = s.transform.position.y - w.GroundY(s.transform.position); if (up - s.height * 0.5f < 0.2f) bad.Add(Name(s) + ": in the ground (" + up.ToString("0.0") + " m)");
            }
            if (Environment.GetEnvironmentVariable("MAZRAA_SIGNS") == "1") foreach (var s in all) Console.WriteLine("    " + Name(s) + " " + s.transform.position + " " + s.width + " x " + s.height);
            T.Check("Signs: " + region + ": " + all.Count + " signs level, centred, on their boards, nothing before them", all.Count >= 45 && bad.Count == 0, bad.Count + "\n    " + string.Join("\n    ", bad.Take(60)));
        }
        // the scan sees faults: a board turned, and one without wood behind it
        var post = new GameObject("Probe").transform; post.position = new Vector3(0f, 500f, 0f); var good = SignBoard.Stand(post, Vector3.zero, 0f, "Fuel"); string ok = Faults(good); good.transform.localRotation = Quaternion.Euler(0f, 0f, 3f); string tilted = Faults(good);
        good.transform.localRotation = Quaternion.identity; good.transform.localPosition += Vector3.up; string floating = Faults(good); UnityEngine.Object.Destroy(post.gameObject);
        T.Check("Signs: the scan passes a good board and catches a tilted and a floating one", ok == "" && tilted.Contains("not level") && floating.Contains("no board"), ok + " | " + tilted + " | " + floating);
    }
}
