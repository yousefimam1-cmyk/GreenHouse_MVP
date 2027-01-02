using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds merged meshes for the open world directly (boxes, cylinders, cones, gable roofs, discs, road strips), one mesh
/// per material, so a whole town is a handful of renderers and draw calls and no temporary GameObjects are created.
/// Materials are the shared cached ones from Build.Mat (same colour = same material across the game).
/// </summary>
public class WorldMesh
{
    private class Part { public readonly List<Vector3> v = new List<Vector3>(); public readonly List<int> t = new List<int>(); public List<Vector2> uv; /* only kit pieces bring their own */ }
    private readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
    public int Triangles { get; private set; }
    /// <summary>Soft borders of the ground slabs and yards in this mesh (GroundEdge), by colour.</summary>
    private readonly Dictionary<Color, GroundEdge.Strip> edges = new Dictionary<Color, GroundEdge.Strip>();
    public GroundEdge.Strip Edge(Color c) { if (!edges.TryGetValue(c, out var s)) edges[c] = s = new GroundEdge.Strip(); return s; }

    /// <summary>The solid shapes in this mesh (WorldSolids turns those at body height into colliders): foot, turn, half widths at foot and top, height.</summary>
    public struct Shape { public Vector3 at; public Quaternion rot; public float x, z, X, Z, h; public Material m; }
    public readonly List<Shape> Shapes = new List<Shape>();
    /// <summary>While above zero nothing is noted: bushes, crops, crowns.</summary>
    public int Soft;
    public void Note(Vector3 at, Quaternion rot, float x, float z, float topX, float topZ, float h, Material m) { if (Soft <= 0) Shapes.Add(new Shape { at = at, rot = rot, x = x, z = z, X = topX, Z = topZ, h = h, m = m }); }

    public static Material Mat(Color c, float smooth = 0.12f) => Build.Mat(c, smooth);

    private Part P(Material m)
    {
        if (!parts.TryGetValue(m, out var p)) parts[m] = p = new Part();
        return p;
    }

    private void Quad(Part p, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int i = p.v.Count;
        p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d);
        p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2); p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 3);
        Triangles += 2;
    }

    private void Tri(Part p, Vector3 a, Vector3 b, Vector3 c)
    {
        int i = p.v.Count;
        p.v.Add(a); p.v.Add(b); p.v.Add(c);
        p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2);
        Triangles++;
    }

    /// <summary>Add another mesh's geometry, moved and turned (the other mesh is emptied).</summary>
    public void Merge(WorldMesh o, Vector3 at, Quaternion rot)
    {
        foreach (var kv in o.parts)
        {
            var p = P(kv.Key); int n = p.v.Count;
            foreach (var v in kv.Value.v) p.v.Add(at + rot * v);
            foreach (int i in kv.Value.t) p.t.Add(n + i);
            if (kv.Value.uv != null) (p.uv ?? (p.uv = new List<Vector2>())).AddRange(kv.Value.uv);
        }
        foreach (var kv in o.edges) { var e = Edge(kv.Key); int n = e.v.Count; foreach (var v in kv.Value.v) e.v.Add(at + rot * v); e.uv.AddRange(kv.Value.uv); foreach (int i in kv.Value.t) e.t.Add(n + i); }
        foreach (var q in o.Shapes) { var k = q; k.at = at + rot * q.at; k.rot = rot * q.rot; Shapes.Add(k); }
        o.edges.Clear(); o.Shapes.Clear();
        Triangles += o.Triangles; o.parts.Clear(); o.Triangles = 0;
    }

    /// <summary>A building-kit piece with its own texture coordinates (BuildingKit). Never noted as solid.</summary>
    public void AddPiece(Material m, Vector3[] v, Vector2[] uv, int[] t, Vector3 at, Quaternion q, Vector3 scale)
    {
        var p = P(m); if (p.uv == null) p.uv = new List<Vector2>();
        int n = p.v.Count;
        foreach (var x in v) p.v.Add(at + q * Vector3.Scale(x, scale));
        p.uv.AddRange(uv);
        foreach (int i in t) p.t.Add(n + i);
        Triangles += t.Length / 3;
    }

    /// <summary>Splashed earth and damp climbing the foot of a building's four walls.</summary>
    public void Grime(Vector3 o, Quaternion q, float w, float d, bool delta, float high = 0.9f)
    {
        var s = Edge(delta ? new Color(0.25f, 0.18f, 0.12f, 0.75f) : new Color(0.42f, 0.28f, 0.17f, 0.7f));
        float x = w * 0.5f + 0.012f, z = d * 0.5f + 0.012f, run = Mathf.Repeat(o.x * 1.7f + o.z * 2.3f, 9f);
        Vector3[] c = { new Vector3(x, 0f, z), new Vector3(-x, 0f, z), new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z) };   // right to left seen from outside
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = o + q * c[i], b = o + q * c[(i + 1) % 4], up = Vector3.up * high; float len = (b - a).magnitude;
            s.Quad(a, a + up, b, b + up, run, run + len);
            run += len;
        }
    }

    /// <summary>One quad (a b c d counter-clockwise seen from its front) / triangle of a material (custom shapes: facades, roofs).</summary>
    public void AddQuad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Quad(P(m), a, b, c, d);
    public void AddTri(Material m, Vector3 a, Vector3 b, Vector3 c) => Tri(P(m), a, b, c);

    /// <summary>Every vertex written so far (tests: visual extents against colliders).</summary>
    public IEnumerable<Vector3> Vertices { get { foreach (var p in parts.Values) foreach (var v in p.v) yield return v; } }

    private static Vector3 C(Vector3 basePos, Quaternion rot, float a, float b, float d) => basePos + rot * new Vector3(a, b, d);
    private static Vector3 S(Vector3 center, float r, float a, float b) => center + new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Cos(b)) * r;

    /// <summary>Box with its base centre at basePos (y = bottom), turned by rot.</summary>
    public void Box(Vector3 basePos, Vector3 size, Quaternion rot, Color c, float smooth = 0.12f) => Box(basePos, size, rot, Mat(c, smooth));

    public void Box(Vector3 basePos, Vector3 size, Quaternion rot, Material m)
    {
        var p = P(m);
        float x = size.x * 0.5f, z = size.z * 0.5f, y = size.y; Note(basePos, rot, x, z, x, z, y, m);
        if (SoftBox.Worth(size.x, y, size.z))
        {
            float e = Mathf.Min(0.022f, Mathf.Min(size.x, Mathf.Min(y, size.z)) * 0.2f); Vector3 mid = C(basePos, rot, 0, y * 0.5f, 0);
            SoftBox.Facets(new Vector3(x, y * 0.5f, z), Vector3.one * e, (a, b, c, d) => Quad(p, mid + rot * a, mid + rot * b, mid + rot * c, mid + rot * d), (a, b, c) => Tri(p, mid + rot * a, mid + rot * b, mid + rot * c), false);
            return;
        }
        Vector3 p000 = C(basePos, rot, -x, 0, -z), p100 = C(basePos, rot, x, 0, -z), p010 = C(basePos, rot, -x, y, -z), p110 = C(basePos, rot, x, y, -z);
        Vector3 p001 = C(basePos, rot, -x, 0, z), p101 = C(basePos, rot, x, 0, z), p011 = C(basePos, rot, -x, y, z), p111 = C(basePos, rot, x, y, z);
        Quad(p, p000, p010, p110, p100);   // -z
        Quad(p, p101, p111, p011, p001);   // +z
        Quad(p, p001, p011, p010, p000);   // -x
        Quad(p, p100, p110, p111, p101);   // +x
        Quad(p, p010, p011, p111, p110);   // top
    }

    /// <summary>Gable roof (triangular prism) over a w x d footprint, ridge along the local z axis.</summary>
    public void Gable(Vector3 basePos, float w, float d, float h, Quaternion rot, Color c)
    {
        var p = P(Mat(c));
        float x = w * 0.5f, z = d * 0.5f;
        Vector3 l0 = C(basePos, rot, -x, 0, -z), r0 = C(basePos, rot, x, 0, -z), t0 = C(basePos, rot, 0, h, -z), l1 = C(basePos, rot, -x, 0, z), r1 = C(basePos, rot, x, 0, z), t1 = C(basePos, rot, 0, h, z);
        Tri(p, l0, t0, r0);
        Tri(p, r1, t1, l1);
        Quad(p, l1, t1, t0, l0);
        Quad(p, r0, t0, t1, r1);
    }

    /// <summary>Upright cylinder (n sides) from basePos up h; rot tilts it (e.g. a horizontal tank).</summary>
    public void Cylinder(Vector3 basePos, float r, float h, int n, Quaternion rot, Color c, bool cap = true, float smooth = 0.12f) => Cylinder(basePos, r, h, n, rot, Mat(c, smooth), cap);

    public void Cylinder(Vector3 basePos, float r, float h, int n, Quaternion rot, Material mat, bool cap = true)
    {
        var p = P(mat); Note(basePos, rot, r * 0.92f, r * 0.92f, r * 0.92f, r * 0.92f, h, mat);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            Vector3 d0 = new Vector3(Mathf.Sin(a0) * r, 0f, Mathf.Cos(a0) * r), d1 = new Vector3(Mathf.Sin(a1) * r, 0f, Mathf.Cos(a1) * r);
            Vector3 b0 = basePos + rot * d0, b1 = basePos + rot * d1, u0 = basePos + rot * (d0 + Vector3.up * h), u1 = basePos + rot * (d1 + Vector3.up * h);
            Quad(p, b1, u1, u0, b0);
            if (cap) Tri(p, u1, basePos + rot * (Vector3.up * h), u0);
        }
    }

    /// <summary>Cone (or a frustum when rTop > 0) from basePos up h.</summary>
    public void Cone(Vector3 basePos, float r, float h, int n, Color c, float rTop = 0f) => Cone(basePos, r, h, n, Mat(c), rTop);

    public void Cone(Vector3 basePos, float r, float h, int n, Material mat, float rTop = 0f)
    {
        var p = P(mat); Note(basePos, Quaternion.identity, r * 0.88f, r * 0.88f, rTop * 0.88f, rTop * 0.88f, h, mat);
        Vector3 top = basePos + Vector3.up * h;
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            Vector3 b0 = basePos + new Vector3(Mathf.Sin(a0) * r, 0f, Mathf.Cos(a0) * r), b1 = basePos + new Vector3(Mathf.Sin(a1) * r, 0f, Mathf.Cos(a1) * r);
            if (rTop <= 0f) Tri(p, b1, top, b0);
            else
            {
                Vector3 t0 = top + new Vector3(Mathf.Sin(a0) * rTop, 0f, Mathf.Cos(a0) * rTop), t1 = top + new Vector3(Mathf.Sin(a1) * rTop, 0f, Mathf.Cos(a1) * rTop);
                Quad(p, b1, t1, t0, b0);
                Tri(p, t1, top, t0);
            }
        }
    }

    /// <summary>Low-poly dome / ball (half = upper hemisphere only).</summary>
    public void Dome(Vector3 center, float r, Color c, bool half = true) => Dome(center, r, Mat(c), half);

    public void Dome(Vector3 center, float r, Material mat, bool half = true)
    {
        var p = P(mat); Note(half ? center : center + Vector3.down * r * 0.75f, Quaternion.identity, r * (half ? 0.88f : 0.66f), r * (half ? 0.88f : 0.66f), r * (half ? 0.5f : 0.66f), r * (half ? 0.5f : 0.66f), r * (half ? 0.85f : 1.5f), mat);
        int rings = 4, segs = 10;
        float start = half ? 0f : -Mathf.PI * 0.5f;
        for (int i = 0; i < rings; i++)
        {
            float a0 = start + (Mathf.PI * 0.5f - start) * i / rings, a1 = start + (Mathf.PI * 0.5f - start) * (i + 1) / rings;
            for (int j = 0; j < segs; j++)
            {
                float b0 = j * Mathf.PI * 2f / segs, b1 = (j + 1) * Mathf.PI * 2f / segs;
                Quad(p, S(center, r, a0, b1), S(center, r, a1, b1), S(center, r, a1, b0), S(center, r, a0, b0));
            }
        }
    }

    /// <summary>Flat disc lying on y = center.y.</summary>
    public void Disc(Vector3 center, float r, int n, Color c, float smooth = 0.1f) => Disc(center, r, n, Mat(c, smooth));

    public void Disc(Vector3 center, float r, int n, Material mat)
    {
        var p = P(mat);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            Tri(p, center, center + new Vector3(Mathf.Sin(a0) * r, 0f, Mathf.Cos(a0) * r), center + new Vector3(Mathf.Sin(a1) * r, 0f, Mathf.Cos(a1) * r));
        }
    }

    /// <summary>Flat ring (annulus) lying on y = center.y.</summary>
    public void Ring(Vector3 center, float r0, float r1, int n, Color c)
    {
        var p = P(Mat(c, 0.3f));
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
            Quad(p, center + d0 * r0, center + d0 * r1, center + d1 * r1, center + d1 * r0);
        }
    }

    /// <summary>Road strip along a polyline at the given surface heights (+lift). from..to = point range.</summary>
    public void Strip(IList<Vector3> path, IList<float> heights, float width, float lift, Material m, int from = 0, int to = -1)
    {
        if (to < 0) to = path.Count - 1;
        if (to - from < 1) return;
        var p = P(m);
        int start = p.v.Count;
        for (int i = from; i <= to; i++)
        {
            Vector3 dir = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (width * 0.5f);
            float y = heights[i] + lift;
            Vector3 c = new Vector3(path[i].x, y, path[i].z);
            p.v.Add(c - side); p.v.Add(c + side);
            if (i > from)
            {
                int a = p.v.Count - 4;
                p.t.Add(a); p.t.Add(a + 2); p.t.Add(a + 1);
                p.t.Add(a + 1); p.t.Add(a + 2); p.t.Add(a + 3);
                Triangles += 2;
            }
        }
    }

    /// <summary>Split a polyline into points no further apart than step (roads follow the ground between the layout points).</summary>
    public static List<Vector3> Densify(IList<Vector3> path, float step)
    {
        var o = new List<Vector3>();
        for (int i = 0; i < path.Count; i++)
        {
            if (i == 0) { o.Add(path[0]); continue; }
            Vector3 a = path[i - 1], b = path[i];
            float len = new Vector3(b.x - a.x, 0f, b.z - a.z).magnitude;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int k = 1; k <= n; k++) o.Add(Vector3.Lerp(a, b, k / (float)n));
        }
        return o;
    }

    /// <summary>Thin flat quad on the ground between a and b (centre-line dashes, field rows).</summary>
    public void FlatLine(Vector3 a, Vector3 b, float width, Material m)
    {
        Vector3 d = b - a; d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) return;
        Vector3 side = Vector3.Cross(Vector3.up, d.normalized) * (width * 0.5f);
        Quad(P(m), a - side, b - side, b + side, a + side);
    }

    public bool Empty => parts.Count == 0;

    /// <summary>Create one renderer per material under parent; returns them. Shadows only for solid things (shadows = false for roads and water).</summary>
    public List<MeshRenderer> Emit(Transform parent, string name, bool shadows)
    {
        var list = new List<MeshRenderer>();
        foreach (var kv in parts)
        {
            if (kv.Value.t.Count == 0) continue;
            var mesh = ProcMesh.Finish(name, kv.Value.v, kv.Value.t);
            // textured look materials (plaster, mud brick, concrete...): world-space box UVs, same texel density everywhere
            var look = LookLibrary.Classify(kv.Key);
<<<<<<< HEAD
            if (kv.Value.uv != null) mesh.uv = kv.Value.uv.ToArray();
            else if (look.HasValue) LookLibrary.BoxUV(mesh, Matrix4x4.TRS(parent.position, parent.rotation, parent.lossyScale), LookLibrary.TileSize(look.Value));
=======
            if (look.HasValue) LookLibrary.BoxUV(mesh, Matrix4x4.TRS(parent.position, parent.rotation, parent.lossyScale), LookLibrary.TileSize(look.Value));
            else if (kv.Key.name == "PH_rug") LookLibrary.BoxUV(mesh, Matrix4x4.TRS(parent.position, parent.rotation, parent.lossyScale), 2.2f);
>>>>>>> test/combined
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = kv.Key;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            list.Add(mr);
        }
        foreach (var kv in edges) { var r = kv.Value.Emit(parent, name + " edge", GroundEdge.Mat(kv.Key)); if (r != null) list.Add(r); }
        edges.Clear();
        parts.Clear(); Shapes.Clear();
        return list;
    }

    // ------------------------------------------------------------------ vegetation (cheap, merged)

    public void DatePalm(Vector3 pos, System.Random rnd)
    {
        float h = 5.5f + (float)rnd.NextDouble() * 3f;
        var trunk = new Color(0.45f, 0.34f, 0.22f);
        var leaf = new Color(0.27f + (float)rnd.NextDouble() * 0.06f, 0.42f, 0.16f);
        Cylinder(pos, 0.22f, h, 5, Quaternion.Euler(((float)rnd.NextDouble() - 0.5f) * 8f, 0f, 0f), trunk, false);
        Vector3 top = pos + Vector3.up * h;
        int fronds = 7; Soft++;
        float yaw0 = (float)rnd.NextDouble() * 360f;
        for (int i = 0; i < fronds; i++)
        {
            var fr = Quaternion.Euler(0f, yaw0 + i * 360f / fronds, 0f) * Quaternion.Euler(24f, 0f, 0f);
            Box(top + fr * new Vector3(0f, 0f, 1.5f), new Vector3(0.55f, 0.06f, 3.1f), fr, leaf);
        }
        Soft--;
    }

    public void Acacia(Vector3 pos, System.Random rnd)
    {
        float h = 2.6f + (float)rnd.NextDouble() * 1.4f, r = 2.4f + (float)rnd.NextDouble() * 1.4f;
        Cylinder(pos, 0.16f, h, 5, Quaternion.identity, new Color(0.38f, 0.29f, 0.2f), false);
        Soft++; Cylinder(pos + Vector3.up * h, r, 0.7f, 7, Quaternion.identity, new Color(0.38f, 0.45f, 0.22f)); Soft--;
    }

    public void Eucalyptus(Vector3 pos, System.Random rnd)
    {
        float h = 7f + (float)rnd.NextDouble() * 4f;
        Cylinder(pos, 0.2f, h * 0.55f, 5, Quaternion.identity, new Color(0.62f, 0.58f, 0.5f), false);
        Soft++; Cone(pos + Vector3.up * h * 0.35f, 1.9f, h * 0.75f, 6, new Color(0.3f, 0.42f, 0.28f), 0.6f); Soft--;
    }

    /// <summary>A round-crowned tree seen from afar (sidr, tamarisk, sycamore).</summary>
    public void Crown(Vector3 pos, System.Random rnd, float h, float r, Color leaf)
    {
        float k = 0.85f + (float)rnd.NextDouble() * 0.35f;
        Cylinder(pos, 0.18f * k, h * 0.5f * k, 5, Quaternion.identity, new Color(0.38f, 0.3f, 0.22f), false);
        Soft++; Cone(pos + Vector3.up * h * 0.32f * k, r * 0.7f * k, h * 0.25f * k, 7, leaf, r * k);
        Cone(pos + Vector3.up * h * 0.57f * k, r * k, h * 0.43f * k, 7, leaf * 1.08f, r * 0.35f * k); Soft--;
    }

    public void Shrub(Vector3 pos, System.Random rnd, Color c)
    {
        Soft++; Cone(pos, 0.7f + (float)rnd.NextDouble() * 0.6f, 0.6f + (float)rnd.NextDouble() * 0.5f, 5, c, 0.3f); Soft--;
    }
}
