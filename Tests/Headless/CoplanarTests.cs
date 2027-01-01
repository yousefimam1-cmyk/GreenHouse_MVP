// Flicker scan: faces of two materials that lie in one plane and overlap, in the built meshes round every place of both maps (houses, bridges,
// slabs, roads, town). MAZRAA_ONLY=Coplanar runs it alone; MAZRAA_COPLANAR=1 lists all of them, also the small ones.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class CoplanarTests
{
    public class Hit { public string a, b, what; public float area; public Vector3 at, n; }
    struct F { public Vector3 a, b, c, n; public float d; public Material m; public string name; public Vector3 lo, hi; }
    const float Gap = 0.004f, Big = 0.6f;

    public static void Run()
    {
        Console.WriteLine("Coplanar faces (flicker) round the places"); if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        // the scan itself: a slab whose side lies in the plane of a wall, and one that keeps clear
        var red = new Material(Shader.Find("Standard")) { name = "red" }; var blue = new Material(Shader.Find("Standard")) { name = "blue" };
        Func<float, float> probe = x => { var l = new List<F>(); foreach (var part in new[] { (red, 2f), (blue, x) }) { var m = part.Item1; float w = part.Item2; var o = new WorldMesh(); o.Box(Vector3.up * (m == red ? 0f : 0.5f), new Vector3(w, m == red ? 2f : 0.5f, 3f - w * 0.1f), Quaternion.identity, m); var g = new GameObject("probe"); o.Emit(g.transform, "p", false); foreach (var f in g.GetComponentsInChildren<MeshFilter>(true)) Add(l, f, Vector3.zero, 99f); UnityEngine.Object.Destroy(g); } return Scan(l, null).Sum(h => h.area); };
        T.Check("Coplanar: the scan sees two faces in one plane, and none 1 cm apart", probe(2f) > 1f && probe(2.02f) < 0.01f, probe(2f) + " / " + probe(2.02f));
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(0.5f); var w = OpenWorld.Instance; w.BuildWorld(); var all = new List<string>(); int small = 0;
            foreach (var p in w.Layout.Pois)
            {
                w.StreamNow(p.pos); var l = new List<F>(); float r = Mathf.Max(p.radius, 40f) + (p.kind == PoiKind.Barrage ? 200f : 30f);
                foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (f.gameObject.activeInHierarchy && f.name != "Crops" && f.sharedMesh != null) Add(l, f, p.pos, r);
                foreach (var h in Scan(l, w).OrderByDescending(h => h.area)) { if (h.area < Big || h.area < 5f && (h.a.StartsWith("Ground edge") || h.b.StartsWith("Ground edge"))) { small++; if (Environment.GetEnvironmentVariable("MAZRAA_COPLANAR") == null) continue; } all.Add(p.id + ": " + h.a + " / " + h.b + " " + h.area.ToString("F2") + " m2 at " + (Quaternion.Euler(0f, -p.yaw, 0f) * (h.at - p.pos)) + " facing " + h.n + " " + h.what); }
            }
            T.Check("Coplanar: " + region + ": no two materials share a visible plane (over " + Big + " m2)", all.Count == 0, all.Count + " (" + small + " small)\n    " + string.Join("\n    ", all.Take(150)));
        }
    }

    static void Add(List<F> l, MeshFilter f, Vector3 c, float r)
    {
        var mr = f.GetComponent<MeshRenderer>(); if (mr == null || mr.sharedMaterial == null) return; var v = f.sharedMesh.vertices; if (v == null || v.Length == 0) return; var t = f.transform; var q = v.Select(x => t.TransformPoint(x)).ToArray(); var tr = f.sharedMesh.triangles;
        for (int i = 0; i + 2 < tr.Length; i += 3)
        {
            Vector3 a = q[tr[i]], b = q[tr[i + 1]], d = q[tr[i + 2]]; if ((a - c).sqrMagnitude > r * r) continue; Vector3 n = Vector3.Cross(b - a, d - a); if (n.sqrMagnitude < 1e-6f) continue; n = n.normalized;
            l.Add(new F { a = a, b = b, c = d, n = n, d = Vector3.Dot(n, a - c), m = mr.sharedMaterial, name = f.name, lo = Vector3.Min(a, Vector3.Min(b, d)), hi = Vector3.Max(a, Vector3.Max(b, d)) });
        }
    }

    static List<Hit> Scan(List<F> l, OpenWorld w)
    {
        var cells = new Dictionary<(int, int, int, int), List<int>>(); var hits = new Dictionary<string, Hit>(); var grid = new Dictionary<(int, int, int), List<int>>();
        for (int i = 0; i < l.Count; i++)
        {
            var f = l[i]; var k = (Mathf.RoundToInt(f.n.x * 60f), Mathf.RoundToInt(f.n.y * 60f), Mathf.RoundToInt(f.n.z * 60f), Mathf.FloorToInt(f.d / 0.05f)); if (!cells.TryGetValue(k, out var g)) cells[k] = g = new List<int>(); g.Add(i);
            if ((f.hi - f.lo).magnitude < 80f) for (int x = Mathf.FloorToInt(f.lo.x / 8f); x <= Mathf.FloorToInt(f.hi.x / 8f); x++) for (int y = Mathf.FloorToInt(f.lo.y / 8f); y <= Mathf.FloorToInt(f.hi.y / 8f); y++) for (int z = Mathf.FloorToInt(f.lo.z / 8f); z <= Mathf.FloorToInt(f.hi.z / 8f); z++) { if (!grid.TryGetValue((x, y, z), out var h)) grid[(x, y, z)] = h = new List<int>(); h.Add(i); }
        }
        foreach (var kv in cells)
        {
            var g = kv.Value; cells.TryGetValue((kv.Key.Item1, kv.Key.Item2, kv.Key.Item3, kv.Key.Item4 + 1), out var next);
            for (int x = 0; x < g.Count; x++)
            {
                var f = l[g[x]]; for (int y = x + 1; y < g.Count + (next?.Count ?? 0); y++)
                {
                    var o = l[y < g.Count ? g[y] : next[y - g.Count]]; if (ReferenceEquals(o.m, f.m) || Mathf.Abs(o.d - f.d) > Gap || o.lo.x > f.hi.x || o.hi.x < f.lo.x || o.lo.y > f.hi.y + Gap || o.hi.y < f.lo.y - Gap || o.lo.z > f.hi.z || o.hi.z < f.lo.z || Vector3.Dot(o.n, f.n) < 0.9995f) continue;
                    if (Mathf.Abs(Vector3.Dot(f.n, o.a - f.a)) > Gap || Mathf.Abs(Vector3.Dot(f.n, o.b - f.a)) > Gap || Mathf.Abs(Vector3.Dot(f.n, o.c - f.a)) > Gap) continue;
                    float area = Overlap(f, o, out Vector3 mid); if (area < 0.002f || Hidden(l, grid, mid, f.n)) continue; if (w != null && w.TerrainY(mid) > mid.y + 0.01f) continue;
                    string key = string.CompareOrdinal(f.m.name, o.m.name) < 0 ? f.m.name + "|" + o.m.name : o.m.name + "|" + f.m.name; key += "|" + Mathf.RoundToInt(mid.x / 3f) + "|" + Mathf.RoundToInt(mid.y / 3f) + "|" + Mathf.RoundToInt(mid.z / 3f);
                    if (!hits.TryGetValue(key, out var h)) hits[key] = h = new Hit { a = f.m.name + " " + ColorUtility.ToHtmlStringRGB(f.m.color), b = o.m.name + " " + ColorUtility.ToHtmlStringRGB(o.m.color), at = mid, n = f.n, what = f.name + (o.name != f.name ? "/" + o.name : "") }; h.area += area;
                }
            }
        }
        return hits.Values.ToList();
    }

    /// <summary>Something right in front of the point (inside a wall, under a slab).</summary>
    static bool Hidden(List<F> l, Dictionary<(int, int, int), List<int>> grid, Vector3 p, Vector3 n)
    {
        // inside a solid: the ray outwards meets the back of a face first
        Vector3 o = p + n * 0.006f; float near = 60f; bool back = false; var seen = new HashSet<int>(); var last = (int.MinValue, 0, 0);
        for (float s = 0f; s < near && s < 24f; s += 2f)
        {
            Vector3 e = o + n * s; var k = (Mathf.FloorToInt(e.x / 8f), Mathf.FloorToInt(e.y / 8f), Mathf.FloorToInt(e.z / 8f)); if (k.Equals(last)) continue; last = k; if (!grid.TryGetValue(k, out var g)) continue;
            foreach (int i in g) { if (!seen.Add(i)) continue; var f = l[i]; float c = Vector3.Dot(n, f.n); if (Mathf.Abs(c) < 0.01f) continue; float t = Vector3.Dot(f.a - o, f.n) / c; if (t <= 0f || t >= near) continue; Vector3 q = o + n * t; if (Vector3.Dot(Vector3.Cross(f.b - f.a, q - f.a), f.n) < 0f || Vector3.Dot(Vector3.Cross(f.c - f.b, q - f.b), f.n) < 0f || Vector3.Dot(Vector3.Cross(f.a - f.c, q - f.c), f.n) < 0f) continue; near = t; back = c > 0f; }
        }
        return near < 60f && (back || near < 0.05f);
    }

    static float Overlap(F f, F o, out Vector3 mid)
    {
        Vector3 u = (f.b - f.a).normalized, v = Vector3.Cross(f.n, u); Func<Vector3, Vector2> P = p => new Vector2(Vector3.Dot(p - f.a, u), Vector3.Dot(p - f.a, v)); var poly = new List<Vector2> { P(o.a), P(o.b), P(o.c) }; var t = new[] { P(f.a), P(f.b), P(f.c) };
        for (int e = 0; e < 3 && poly.Count > 0; e++)
        {
            Vector2 a = t[e], d = t[(e + 1) % 3] + a * -1f; var r = new List<Vector2>(); Func<Vector2, float> S = p => d.x * (p.y - a.y) - d.y * (p.x - a.x);
            for (int i = 0; i < poly.Count; i++) { Vector2 p = poly[i], q = poly[(i + 1) % poly.Count]; float s0 = S(p), s1 = S(q); if (s0 >= 0f) r.Add(p); if (s0 >= 0f != s1 >= 0f) r.Add(p + (q + p * -1f) * (s0 / (s0 - s1))); } poly = r;
        }
        float area = 0f; Vector2 c = Vector2.zero; for (int i = 0; i < poly.Count; i++) { Vector2 p = poly[i], q = poly[(i + 1) % poly.Count]; area += p.x * q.y - p.y * q.x; c += p; } if (poly.Count > 0) c *= 1f / poly.Count; mid = f.a + u * c.x + v * c.y; return poly.Count < 3 ? 0f : Mathf.Abs(area) * 0.5f;
    }
}
