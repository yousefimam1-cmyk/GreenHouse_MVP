using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Clothes worn over each other. The head cloth lies on the bisht, and the robe under the bisht is left out where the bisht covers it: two
/// coarse sheets a finger apart cut through each other as soon as somebody moves. Done once per outfit when its mesh is made.
/// </summary>
public static class ClothLayers
{
    private const float Near = 0.07f, Over = 0.014f;

    /// <summary>First vertex and number of vertices of a part in a mesh of a set (-1: not in it).</summary>
    public static int Range(int body, int[] parts, int lod, System.Predicate<string> name, out int count)
    {
        int at = 0; count = 0;
        foreach (int pi in parts)
        {
            var sh = PeopleData.ShapeOf(body, pi); if (sh == null || lod >= PeopleData.Parts[pi].lods.Length) continue; int n = sh[lod].pos.Length;
            if (name(PeopleData.Parts[pi].name)) { count = n; return at; }
            at += n;
        }
        return -1;
    }
    public static bool Scarf(string n) => n == "shemagh" || n == "ghutra";
    public static bool Robe(string n) => n == "thobe" || n == "galabeya" || n == "abaya";
    public static bool Coat(string n) => n == "bisht";

    /// <summary>The standing mesh of an outfit with a bisht.</summary>
    public static void Settle(Mesh m, int body, int[] parts, int lod)
    {
        int nc, ns, nr, coat = Range(body, parts, lod, Coat, out nc), scarf = Range(body, parts, lod, Scarf, out ns), robe = Range(body, parts, lod, Robe, out nr); if (coat < 0) return;
        var v = m.vertices; var subs = new List<List<int>>(); for (int i = 0; i < m.subMeshCount; i++) subs.Add(new List<int>(m.GetTriangles(i)));
        var sheet = new Sheet(v, m.normals, subs, coat, nc);
        if (scarf >= 0) { for (int i = scarf; i < scarf + ns; i++) v[i] = sheet.Outside(v[i], Over); m.SetVertices(new List<Vector3>(v)); }
        if (robe >= 0) for (int s = 0; s < subs.Count; s++) if (Hide(sheet, v, subs[s], robe, nr)) m.SetTriangles(subs[s], s);
    }

    /// <summary>Takes the triangles of a part that lie wholly under the sheet out of the list.</summary>
    public static bool Hide(Sheet sheet, Vector3[] v, List<int> tris, int from, int count)
    {
        var under = new Dictionary<int, bool>(); System.Func<int, bool> covered = i => { bool u; if (!under.TryGetValue(i, out u)) under[i] = u = sheet.Covers(v[i]); return u; };
        int w = 0; for (int i = 0; i + 2 < tris.Count; i += 3) { int a = tris[i], b = tris[i + 1], c = tris[i + 2]; if (a >= from && a < from + count && covered(a) && covered(b) && covered(c)) continue; tris[w++] = a; tris[w++] = b; tris[w++] = c; }
        if (w == tris.Count) return false; tris.RemoveRange(w, tris.Count - w); return true;
    }

    /// <summary>The triangles of one part, to ask where a point lies against it.</summary>
    public sealed class Sheet
    {
        private readonly List<Vector3> a = new List<Vector3>(), b = new List<Vector3>(), c = new List<Vector3>(), n = new List<Vector3>(), lo = new List<Vector3>(), hi = new List<Vector3>();
        public Sheet(Vector3[] v, Vector3[] normals, List<List<int>> subs, int from, int count)
        {
            float agree = 0f;
            foreach (var t in subs) for (int i = 0; i + 2 < t.Count; i += 3)
            {
                if (t[i] < from || t[i] >= from + count) continue; Vector3 p = v[t[i]], q = v[t[i + 1]], r = v[t[i + 2]], f = Vector3.Cross(q - p, r - p); if (f.sqrMagnitude < 1e-14f) continue; f = f.normalized;
                if (normals != null) agree += Vector3.Dot(f, normals[t[i]]); a.Add(p); b.Add(q); c.Add(r); n.Add(f); lo.Add(Vector3.Min(p, Vector3.Min(q, r)) - Vector3.one * Near); hi.Add(Vector3.Max(p, Vector3.Max(q, r)) + Vector3.one * Near);
            }
            if (agree < 0f) for (int i = 0; i < n.Count; i++) n[i] = -n[i];
        }
        private int Closest(Vector3 p, out Vector3 at)
        {
            int best = -1; float d = Near * Near; at = p;
            for (int i = 0; i < a.Count; i++)
            {
                Vector3 l = lo[i], h = hi[i]; if (p.x < l.x || p.x > h.x || p.y < l.y || p.y > h.y || p.z < l.z || p.z > h.z) continue;
                Vector3 q = OnTriangle(p, a[i], b[i], c[i]); float e = (q - p).sqrMagnitude; if (e < d) { d = e; best = i; at = q; }
            }
            return best;
        }
        /// <summary>Is there cloth right over (or a little under) this point, not only its border beside it?</summary>
        public bool Covers(Vector3 p) { Vector3 q; int i = Closest(p, out q); if (i < 0) return false; Vector3 o = p - q; float m = o.magnitude; return m < 0.004f || Mathf.Abs(Vector3.Dot(o, n[i])) > m * 0.8f; }
        /// <summary>The point, or the next place outside the sheet with this much room.</summary>
        public Vector3 Outside(Vector3 p, float room) { Vector3 q; int i = Closest(p, out q); if (i < 0) return p; float s = Vector3.Dot(p - q, n[i]); if (s >= room || Mathf.Abs(s) < (p - q).magnitude * 0.5f) return p; return p + n[i] * (room - s); }
    }

    public static Vector3 OnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0f && d4 <= d3) return b; float vc = d1 * d4 - d3 * d2; if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0f && d5 <= d6) return c; float vb = d5 * d2 - d1 * d6; if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4; if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6)); float k = 1f / (va + vb + vc); return a + ab * (vb * k) + ac * (vc * k);
    }
}
