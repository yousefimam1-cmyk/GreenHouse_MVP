using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boxes with cut edges: a plain cube has razor corners that catch no light and read as a placeholder. Used for the
/// world's generated boxes (WorldMesh.Box) and for Build.Part cubes. Faces stay flat; the chamfer is its own facet.
/// </summary>
public static class SoftBox
{
    /// <summary>Phones keep the plain 12-triangle cube.</summary>
    public static bool On => !Application.isMobilePlatform;

    /// <summary>Is a box of this size (metres) big enough to show an edge?</summary>
    public static bool Worth(float x, float y, float z) => On && Mathf.Min(x, Mathf.Min(y, z)) >= 0.06f && Mathf.Max(x, Mathf.Max(y, z)) >= 0.25f;

    /// <summary>The 26 facets of a box of half size h, centre at the origin, cut by r (per axis, same units as h).
    /// quad / tri get corners wound so that cross(b-a, c-a) points out.</summary>
    public static void Facets(Vector3 h, Vector3 r, Action<Vector3, Vector3, Vector3, Vector3> quad, Action<Vector3, Vector3, Vector3> tri, bool bottom = true)
    {
        // the point of corner (sx, sy, sz) that lies on the face of axis a
        Func<int, int, int, int, Vector3> P = (a, sx, sy, sz) => new Vector3(sx * (h.x - (a == 0 ? 0f : r.x)), sy * (h.y - (a == 1 ? 0f : r.y)), sz * (h.z - (a == 2 ? 0f : r.z)));
        Action<Vector3, Vector3, Vector3, Vector3> Q = (a, b, c, d) => { if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + c) < 0f) quad(d, c, b, a); else quad(a, b, c, d); };
        for (int s = -1; s <= 1; s += 2)
        {
            Q(P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1));
            if (s > 0 || bottom) Q(P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1));
            Q(P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s));
            for (int t = -1; t <= 1; t += 2)
            {
                Q(P(0, s, t, -1), P(0, s, t, 1), P(1, s, t, 1), P(1, s, t, -1));   // edges along z
                Q(P(0, s, -1, t), P(0, s, 1, t), P(2, s, 1, t), P(2, s, -1, t));   // along y
                Q(P(1, -1, s, t), P(1, 1, s, t), P(2, 1, s, t), P(2, -1, s, t));   // along x
                for (int u = -1; u <= 1; u += 2)
                {
                    Vector3 a = P(0, s, t, u), b = P(1, s, t, u), c = P(2, s, t, u);
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), a) < 0f) tri(a, c, b); else tri(a, b, c);
                }
            }
        }
    }

    private static readonly Dictionary<long, Mesh> cubes = new Dictionary<long, Mesh>();

    /// <summary>A unit cube (to be scaled to size, like the built-in one) whose edges are cut 2 cm wide at that size.</summary>
    public static Mesh Cube(Vector3 size)
    {
        Vector3 s = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        if (!Worth(s.x, s.y, s.z)) return null;
        long key = (long)Mathf.RoundToInt(s.x * 50f) * 1000000000L + (long)Mathf.RoundToInt(s.y * 50f) * 100000L + Mathf.RoundToInt(s.z * 50f);
        if (cubes.TryGetValue(key, out var m) && m != null) return m;
        float e = Mathf.Min(0.02f, Mathf.Min(s.x, Mathf.Min(s.y, s.z)) * 0.2f);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Action<Vector3> add = p =>
        {
            v.Add(p);
        };
        Action<int> face = from =>
        {
            Vector3 n = Vector3.Cross(v[from + 1] - v[from], v[from + 2] - v[from]);
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            for (int i = from; i < v.Count; i++) uv.Add(ax > ay && ax > az ? new Vector2(v[i].z + 0.5f, v[i].y + 0.5f) : ay > az ? new Vector2(v[i].x + 0.5f, v[i].z + 0.5f) : new Vector2(v[i].x + 0.5f, v[i].y + 0.5f));
        };
        Facets(Vector3.one * 0.5f, new Vector3(e / s.x, e / s.y, e / s.z),
            (a, b, c, d) => { int i = v.Count; add(a); add(b); add(c); add(d); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); face(i); },
            (a, b, c) => { int i = v.Count; add(a); add(b); add(c); t.AddRange(new[] { i, i + 1, i + 2 }); face(i); });
        m = new Mesh { name = "Cube (soft)" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return cubes[key] = m;
    }
}
