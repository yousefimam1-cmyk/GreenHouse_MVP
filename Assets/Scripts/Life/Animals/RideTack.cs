using System.Collections.Generic;
using UnityEngine;

/// <summary>Smooth little meshes for tack: sheets laid on the animal's back and round straps, one sub-mesh per material.</summary>
public class TackMesh
{
    private class Part { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<int> t = new List<int>(); }
    private readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
    private Part P(Material m) { Part p; if (!parts.TryGetValue(m, out p)) parts[m] = p = new Part(); return p; }
    public int Vertices { get { int n = 0; foreach (var p in parts.Values) n += p.v.Count; return n; } }

    /// <summary>A sheet of points [row, column], front side away from "inside".</summary>
    public void Sheet(Material m, Vector3[,] g, Vector3 inside, bool loop = false)
    {
        var p = P(m); int a = g.GetLength(0), b = g.GetLength(1), s = p.v.Count;
        for (int i = 0; i < a; i++) for (int k = 0; k < b; k++)
        {
            Vector3 u = g[Mathf.Min(i + 1, a - 1), k] - g[Mathf.Max(i - 1, 0), k], w = g[i, loop ? (k + 1) % b : Mathf.Min(k + 1, b - 1)] - g[i, loop ? (k + b - 1) % b : Mathf.Max(k - 1, 0)], n = Vector3.Cross(u, w).normalized;
            if (Vector3.Dot(n, g[i, k] - inside) < 0f) n = -n; p.v.Add(g[i, k]); p.n.Add(n);
        }
        for (int i = 0; i + 1 < a; i++) for (int k = 0; k + (loop ? 0 : 1) < b; k++)
        {
            int q = s + i * b + k, r = s + i * b + (k + 1) % b, q1 = q + b, r1 = r + b; Vector3 n = Vector3.Cross(p.v[r] - p.v[q], p.v[q1] - p.v[q]); bool f = Vector3.Dot(n, p.n[q] + p.n[r1] + p.n[r]) > 0f;
            if (f) { p.t.Add(q); p.t.Add(r); p.t.Add(q1); p.t.Add(r); p.t.Add(r1); p.t.Add(q1); } else { p.t.Add(q); p.t.Add(q1); p.t.Add(r); p.t.Add(r); p.t.Add(q1); p.t.Add(r1); }
        }
    }
    /// <summary>A round strap or post through points; radius may change from start to end.</summary>
    public void Tube(Material m, IList<Vector3> c, float r0, float r1, int sides = 6, bool closed = false)
    {
        int n = c.Count; var p = P(m); int s = p.v.Count; Vector3 side = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = (c[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)] - c[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)]).normalized; if (i == 0) side = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized; else side = Vector3.ProjectOnPlane(side, d).normalized;
            Vector3 o = Vector3.Cross(d, side); float r = Mathf.Lerp(r0, r1, n > 1 ? i / (n - 1f) : 0f);
            for (int k = 0; k < sides; k++) { float a = k * Mathf.PI * 2f / sides; Vector3 q = side * Mathf.Cos(a) + o * Mathf.Sin(a); p.v.Add(c[i] + q * r); p.n.Add(q); }
        }
        for (int i = 0; i < (closed ? n : n - 1); i++) for (int k = 0; k < sides; k++) { int a = s + i * sides + k, b = s + i * sides + (k + 1) % sides, e = s + (i + 1) % n * sides + k, f = s + (i + 1) % n * sides + (k + 1) % sides; p.t.Add(a); p.t.Add(b); p.t.Add(e); p.t.Add(b); p.t.Add(f); p.t.Add(e); }
        if (!closed) for (int e = 0; e < 2; e++) { int at = e == 0 ? s : s + (n - 1) * sides, mid = p.v.Count; Vector3 d = (e == 0 ? c[0] - c[1] : c[n - 1] - c[n - 2]).normalized; p.v.Add(c[e == 0 ? 0 : n - 1] + d * (e == 0 ? r0 : r1) * 0.6f); p.n.Add(d); for (int k = 0; k < sides; k++) { p.t.Add(mid); p.t.Add(at + (e == 0 ? (k + 1) % sides : k)); p.t.Add(at + (e == 0 ? k : (k + 1) % sides)); } }
    }
    /// <summary>One renderer under parent, the point "origin" on the parent's own.</summary>
    public MeshRenderer Emit(Transform parent, Vector3 origin, string name)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var ms = new List<Material>(); var ts = new List<List<int>>();
        foreach (var kv in parts) { int s = v.Count; foreach (var q in kv.Value.v) v.Add(q - origin); n.AddRange(kv.Value.n); var t = new List<int>(); foreach (int i in kv.Value.t) t.Add(s + i); ts.Add(t); ms.Add(kv.Key); }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.subMeshCount = ts.Count; for (int i = 0; i < ts.Count; i++) m.SetTriangles(ts[i], i); m.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer; go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = ms.ToArray(); return r;
    }
}

/// <summary>
/// What a ridden animal wears. Horse: striped saddle cloth, leather saddle with pommel and cantle, girth, stirrups, bridle with bit rings.
/// Camel: woven Sadu cover with tassels and the shidad, the saddle with a post before and behind the rider. Donkey: the padded barda'a.
/// Reins: two straps from the bit to the fists that slide along the neck, and the slack between the fists; one mesh, rewritten in place.
/// </summary>
public class RideTack
{
    private readonly List<Renderer> still = new List<Renderer>(); private readonly List<GameObject> made = new List<GameObject>();
    private MeshRenderer reins; private Mesh reinMesh; private Transform reinT; private bool shown = true, reinsShown = true; private GameObject stirrup; private readonly Transform saddle; private readonly Vector3 bodyRest;
    private const int Along = 11, Slack = 7, Points = Along * 2 + Slack; private readonly Vector3[] path = new Vector3[Points]; private readonly List<Vector3> rv = new List<Vector3>(Points * 4), rn = new List<Vector3>(Points * 4);

    private static Material Leather => Build.Mat(new Color(0.30f, 0.155f, 0.075f), 0.42f);
    private static Material Dark => Build.Mat(new Color(0.13f, 0.075f, 0.045f), 0.38f);
    private static Material Steel => Build.Mat(new Color(0.62f, 0.62f, 0.60f), 0.6f, 0.85f);
    private static Material Wood => Build.Mat(new Color(0.40f, 0.25f, 0.13f), 0.25f);
    private static Material Red => Build.Mat(new Color(0.52f, 0.07f, 0.06f), 0.06f);
    private static Material Black => Build.Mat(new Color(0.06f, 0.05f, 0.05f), 0.06f);
    private static Material Cream => Build.Mat(new Color(0.82f, 0.76f, 0.64f), 0.06f);
    private static Material Ochre => Build.Mat(new Color(0.75f, 0.45f, 0.13f), 0.06f);
    private static Material Blue => Build.Mat(new Color(0.10f, 0.22f, 0.38f), 0.06f);
    private static Material Fleece => Build.Mat(new Color(0.24f, 0.15f, 0.10f), 0.03f);
    private static Material Rope => Build.Mat(new Color(0.63f, 0.50f, 0.32f), 0.05f);

    public RideTack(RideRig rig, Transform saddle, Vector3 bodyRest, Transform head, Vector3 headRest)
    {
        this.saddle = saddle; this.bodyRest = bodyRest; var s = rig.Shape; var m = new TackMesh(); string id = rig.Animal.Species.id; float z = s.seat;
        if (id == "horse")
        {
            Cloth(m, s, z - 0.37f, z + 0.27f, 74f, 0.004f, new[] { Red, Black, Red, Cream, Red, Red, Red, Red, Cream, Red, Black, Red });
            Lay(m, s, Leather, z - 0.31f, z + 0.25f, 14, 58f, 14, 0.012f, true); Lay(m, s, Leather, z - 0.02f, z + 0.20f, 6, 96f, 20, 0.007f, false);
            Band(m, s, Dark, z + 0.10f, z + 0.17f, 90f);
            for (int e = 0; e < 2; e++) { float at = z + (e == 0 ? 0.235f : -0.295f); m.Tube(Dark, Arc(s, at, 40f, 12, 0.012f), 0.011f, 0.011f, 6); }
        }
        else if (id == "camel")
        {
            var stripes = new[] { Black, Red, Cream, Red, Black, Ochre, Red, Red, Black, Red, Red, Ochre, Black, Red, Cream, Red, Black };
            Cloth(m, s, z - 0.36f, z + 0.29f, 92f, 0.006f, stripes); Lay(m, s, Fleece, z - 0.20f, z + 0.20f, 10, 44f, 12, 0.020f, true);
            for (int i = 0; i < 17; i++) for (int e = -1; e < 2; e += 2) { float at = z - 0.345f + i * 0.038f; Vector3 q = s.On(at, 92f * e, 0.022f); m.Tube(i % 3 == 0 ? Cream : i % 3 == 1 ? Red : Black, new[] { q, q + new Vector3(0.006f * e, -0.055f, 0f), q + new Vector3(0.008f * e, -0.125f, 0f) }, 0.006f, 0.013f, 5); }
            for (int e = -1; e < 2; e += 2)
            {   // the shidad: a wooden fork over the hump before and behind, tied by rails
                float at = z + 0.27f * e; m.Tube(Wood, Arc(s, at, 66f, 14, 0.030f), 0.019f, 0.019f, 8);
                Vector3 top = s.On(at, 0f, 0.030f + s.Thick(at, 0f)); m.Tube(Wood, new[] { top, top + new Vector3(0f, 0.09f, 0.012f * e), top + new Vector3(0f, 0.17f, 0.030f * e) }, 0.021f, 0.016f, 8); m.Tube(Dark, new[] { top + new Vector3(0f, 0.165f, 0.029f * e), top + new Vector3(0f, 0.205f, 0.034f * e) }, 0.026f, 0.020f, 8);
                m.Tube(Wood, new[] { s.On(z - 0.27f, 62f * e, 0.045f), s.On(z, 62f * e, 0.050f), s.On(z + 0.27f, 62f * e, 0.045f) }, 0.015f, 0.015f, 6); Band(m, s, Rope, z + 0.22f * e, z + 0.22f * e + 0.045f, 88f);
            }
        }
        else
        {
            Lay(m, s, Rope, z - 0.35f, z + 0.29f, 12, 70f, 16, 0.006f, true); Cloth(m, s, z - 0.30f, z + 0.24f, 84f, 0.018f, new[] { Blue, Cream, Red, Blue, Ochre, Blue, Blue, Ochre, Blue, Red, Cream, Blue }); Band(m, s, Rope, z + 0.08f, z + 0.12f, 80f);
            for (int e = -1; e < 2; e += 2) m.Tube(Rope, Arc(s, z + (e < 0 ? -0.34f : 0.28f), 68f, 12, 0.012f), 0.016f, 0.016f, 7);
        }
        still.Add(m.Emit(saddle, bodyRest, "Saddle"));
        // bridle: round the nose, behind the ears, a strap down each cheek, a ring where the rein starts
        var h = new TackMesh(); var strap = id == "horse" ? Dark : id == "camel" ? Red : Rope; h.Tube(strap, Away(s.nose, 0.006f), 0.0085f, 0.0085f, 6, true); h.Tube(strap, Away(s.poll, 0.006f), 0.0085f, 0.0085f, 6, true);
        for (int e = -1; e < 2; e += 2)
        {
            var c = new Vector3[s.cheek.Length]; for (int i = 0; i < c.Length; i++) c[i] = new Vector3((s.cheek[i].x + 0.007f) * e, s.cheek[i].y, s.cheek[i].z); h.Tube(strap, c, 0.008f, 0.008f, 6);
            var ring = new Vector3[10]; Vector3 at = new Vector3(s.bit.x * e, s.bit.y, s.bit.z); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI * 0.2f; ring[i] = at + new Vector3(0.003f * e, Mathf.Sin(a) * 0.026f, Mathf.Cos(a) * 0.026f); } h.Tube(Steel, ring, 0.0045f, 0.0045f, 5, true);
            h.Tube(strap, new[] { new Vector3((s.nose[4].x + 0.006f) * e, s.nose[4].y, s.nose[4].z), at }, 0.007f, 0.006f, 5);
        }
        still.Add(h.Emit(head, headRest, "Bridle"));
        foreach (var r in still) made.Add(r.gameObject);
        var go = new GameObject("Reins"); go.transform.SetParent(rig.transform, false); go.layer = rig.gameObject.layer; reinT = go.transform; reinMesh = new Mesh { name = "Reins" }; reinMesh.MarkDynamic();
        for (int i = 0; i < Points * 4; i++) { rv.Add(Vector3.zero); rn.Add(Vector3.up); }
        reinMesh.SetVertices(rv); reinMesh.SetNormals(rn); var t = new List<int>();
        for (int part = 0; part < 3; part++) { int from = part == 0 ? 0 : part == 1 ? Along : Along * 2, n = part == 2 ? Slack : Along; for (int i = 0; i < n - 1; i++) for (int k = 0; k < 4; k++) { int a = (from + i) * 4 + k, b = (from + i) * 4 + (k + 1) % 4; t.Add(a); t.Add(b); t.Add(a + 4); t.Add(b); t.Add(b + 4); t.Add(a + 4); } }
        reinMesh.SetTriangles(t, 0); reinMesh.bounds = new Bounds(new Vector3(0f, 1.4f, 0.6f), new Vector3(3f, 3f, 5f));
        go.AddComponent<MeshFilter>().sharedMesh = reinMesh; reins = go.AddComponent<MeshRenderer>(); reins.sharedMaterial = id == "horse" ? Dark : id == "camel" ? Red : Rope; made.Add(go);
    }

    private static Vector3[] Away(Vector3[] loop, float by) { Vector3 c = Vector3.zero; foreach (var q in loop) c += q; c /= loop.Length; var r = new Vector3[loop.Length]; for (int i = 0; i < r.Length; i++) r[i] = loop[i] + (loop[i] - c).normalized * by; return r; }
    private static Vector3[] Arc(RideShape s, float z, float angle, int n, float above) { var r = new Vector3[n + 1]; for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(-angle, angle, i / (float)n); r[i] = s.On(z, a, above + s.Thick(z, a)); } return r; }
    /// <summary>A sheet over the back with turned down rims. seat: as thick as the saddle there, otherwise lying flat.</summary>
    private static void Lay(TackMesh m, RideShape s, Material mat, float z0, float z1, int rows, float angle, int cols, float above, bool seat)
    {
        var g = new Vector3[rows + 3, cols + 3];
        for (int i = 0; i < rows + 3; i++) for (int k = 0; k < cols + 3; k++)
        {
            float z = Mathf.Lerp(z0, z1, Mathf.Clamp01((i - 1f) / rows)), a = Mathf.Lerp(-angle, angle, Mathf.Clamp01((k - 1f) / cols)); bool rim = i == 0 || i == rows + 2 || k == 0 || k == cols + 2;
            g[i, k] = s.On(z, a, rim ? 0.001f : (seat ? s.Thick(z, a) : Mathf.Min(0.018f, s.Thick(z, a))) + above * 0.5f);
        }
        m.Sheet(mat, g, new Vector3(0f, s.centre, (z0 + z1) * 0.5f));
    }
    private static void Cloth(TackMesh m, RideShape s, float z0, float z1, float angle, float above, Material[] stripes)
    {
        for (int b = 0; b < stripes.Length; b++)
        {
            float a0 = Mathf.Lerp(z0, z1, b / (float)stripes.Length), a1 = Mathf.Lerp(z0, z1, (b + 1f) / stripes.Length); var g = new Vector3[2, 27];
            for (int i = 0; i < 2; i++) for (int k = 0; k < 27; k++) { float a = Mathf.Lerp(-angle, angle, Mathf.Clamp01((k - 1f) / 24f)); g[i, k] = s.On(i == 0 ? a0 : a1, a, k == 0 || k == 26 ? 0.001f : 0.010f + above); }
            m.Sheet(stripes[b], g, new Vector3(0f, s.centre, (a0 + a1) * 0.5f));
        }
        for (int e = 0; e < 2; e++) { var c = new Vector3[25]; for (int k = 0; k < 25; k++) c[k] = s.On(e == 0 ? z0 : z1, Mathf.Lerp(-angle, angle, k / 24f), 0.006f); m.Tube(stripes[0], c, 0.009f + above * 0.5f, 0.009f + above * 0.5f, 5); }
    }
    private static void Band(TackMesh m, RideShape s, Material mat, float z0, float z1, float from)
    {
        var g = new Vector3[4, 25]; for (int i = 0; i < 4; i++) for (int k = 0; k < 25; k++) g[i, k] = s.On(i < 2 ? z0 : z1, Mathf.DeltaAngle(0f, Mathf.Lerp(from, 360f - from, k / 24f)), i == 0 || i == 3 ? 0f : 0.010f); m.Sheet(mat, g, new Vector3(0f, s.centre, (z0 + z1) * 0.5f));
    }

    /// <summary>Leathers and irons at the feet of this rider.</summary>
    public GameObject MakeStirrups(RideShape s, Vector3 ankle, float k)
    {
        var m = new TackMesh(); float sole = -0.076f * k, ball = 0.085f * k;
        for (int e = -1; e < 2; e += 2)
        {
            Vector3 tread = new Vector3((ankle.x + 0.008f * k) * e, ankle.y + sole, ankle.z + ball), top = tread + new Vector3(0f, 0.125f * k, 0f); var arch = new Vector3[9];
            for (int i = 0; i < 9; i++) { float a = i / 8f * Mathf.PI; arch[i] = tread + new Vector3(Mathf.Cos(a) * 0.062f * k, Mathf.Sin(a) * 0.125f * k, 0f); } m.Tube(Steel, arch, 0.007f, 0.007f, 6); m.Tube(Steel, new[] { arch[0], arch[8] }, 0.011f, 0.011f, 6);
            var c = new Vector3[8]; Vector3 from = s.On(s.seat + 0.10f, 60f * e, 0.030f); for (int i = 0; i < 8; i++) { Vector3 q = Vector3.Lerp(from, top, i / 7f); if (i < 7 && s.Distance(q, true) < 0.012f) q = s.PushOut(q, 0.012f); c[i] = q; } m.Tube(Dark, c, 0.010f, 0.010f, 5);
        }
        if (stirrup != null) { still.Remove(stirrup.GetComponent<Renderer>()); made.Remove(stirrup); }
        var r = m.Emit(saddle, bodyRest, "Stirrups"); r.enabled = shown; still.Add(r); made.Add(r.gameObject); stirrup = r.gameObject; return stirrup;
    }

    public void Show(bool on, bool near) { if (on != shown) { shown = on; foreach (var r in still) if (r != null) r.enabled = on; } if (near != reinsShown) { reinsShown = near; if (reins != null) reins.enabled = near; } }
    public void Remove() { foreach (var g in made) if (g != null) { var f = g.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) Object.Destroy(f.sharedMesh); Object.Destroy(g); } made.Clear(); still.Clear(); }

    private Vector3 end0, end1; public Vector3 ReinEnd(int side) => side == 0 ? end0 : end1;
    private readonly Vector3[] nk = new Vector3[4];

    /// <summary>Lay the reins from the bit to the fists: hanging a little, never through the neck.</summary>
    public void Reins(RideRig rig, Transform[] neck, float scale)
    {
        for (int i = 0; i < 4; i++) nk[i] = neck[i].position; var s = rig.Shape; Vector3 right = rig.transform.right, down = Vector3.down;
        for (int side = 0; side < 2; side++)
        {
            Vector3 a = rig.Bit(side), b = rig.Grip(side), o = side == 0 ? -right : right; if (side == 0) end0 = b; else end1 = b; float sag = (b - a).magnitude * 0.055f;
            for (int i = 0; i < Along; i++)
            {
                float t = i / (Along - 1f); Vector3 q = Vector3.Lerp(a, b, t) + down * (sag * 4f * t * (1f - t));
                if (i > 0 && i < Along - 1)
                    for (int n = 0; n < 3; n++)
                    {
                        Vector3 d = nk[n + 1] - nk[n]; float u = Mathf.Clamp01(Vector3.Dot(q - nk[n], d) / Mathf.Max(1e-5f, d.sqrMagnitude)); Vector3 off = q - (nk[n] + d * u); float wide = (Mathf.Lerp(s.neck[n], s.neck[n + 1], u) + 0.014f) * scale, x = Vector3.Dot(off, o), rest = (off - o * x).magnitude, tall = wide * 2.0f;
                        if (rest < tall) { float need = wide * Mathf.Sqrt(1f - rest * rest / (tall * tall)); if (x < need) q += o * (need - x); }
                    }
                path[side * Along + i] = q;
            }
        }
        for (int i = 0; i < Slack; i++) { float t = i / (Slack - 1f); path[Along * 2 + i] = Vector3.Lerp(end0, end1, t) + down * (0.13f * scale * 4f * t * (1f - t)) + rig.transform.forward * (0.05f * scale * Mathf.Sin(t * Mathf.PI)); }
        float h = 0.0095f * scale, w = 0.0032f * scale;
        for (int part = 0; part < 3; part++)
        {
            int from = part * Along, n = part == 2 ? Slack : Along;
            for (int i = 0; i < n; i++)
            {
                Vector3 q = path[from + i], d = (path[from + Mathf.Min(i + 1, n - 1)] - path[from + Mathf.Max(i - 1, 0)]).normalized, f = part == 2 ? rig.transform.forward : right, u = Vector3.Cross(d, f).normalized, v = Vector3.Cross(u, d); int at = (from + i) * 4;
                for (int c = 0; c < 4; c++) { Vector3 e = u * ((c == 0 || c == 3) ? h : -h) + v * (c < 2 ? w : -w); rv[at + c] = reinT.InverseTransformPoint(q + e); rn[at + c] = reinT.InverseTransformDirection(u * ((c == 0 || c == 3) ? 0.45f : -0.45f) + v * (c < 2 ? 0.89f : -0.89f)); }
            }
        }
        reinMesh.SetVertices(rv); reinMesh.SetNormals(rn);
    }
}
