using System.Collections.Generic;
using UnityEngine;

/// <summary>Small meshes that carry a sponsor picture with its own UVs (WorldMesh has none): flat signs, sacks, bottles, badges. One mesh per material.</summary>
public class SponsorMesh
{
    private class Part { public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>(); }
    private readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
    public int Triangles { get; private set; }
    private static readonly Vector2 U00 = new Vector2(0f, 0f), U01 = new Vector2(0f, 1f), U11 = new Vector2(1f, 1f), U10 = new Vector2(1f, 0f);

    private Part P(Material m) { if (!parts.TryGetValue(m, out var p)) parts[m] = p = new Part(); return p; }

    /// <summary>Seen from its front: bottom left, top left, top right, bottom right.</summary>
    public void Quad(Material m, Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, Vector2 ubl, Vector2 utl, Vector2 utr, Vector2 ubr)
    {
        var p = P(m); int i = p.v.Count;
        p.v.Add(bl); p.v.Add(tl); p.v.Add(tr); p.v.Add(br); p.uv.Add(ubl); p.uv.Add(utl); p.uv.Add(utr); p.uv.Add(ubr);
        p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2); p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 3);
        Triangles += 2;
    }

    /// <summary>The whole picture on a flat w x h face, centre c, looking along rot's +z. The reader stands in front of it, so the picture's left edge is at +x.</summary>
    public void Face(Material m, Vector3 c, Quaternion rot, float w, float h)
    {
        Vector3 x = rot * Vector3.right * (w * 0.5f), y = rot * Vector3.up * (h * 0.5f);
        Quad(m, c + x - y, c + x + y, c - x + y, c - x - y, U00, U01, U11, U10);
    }

    /// <summary>A plain box (base centre at b).</summary>
    public void Box(Material m, Vector3 b, Vector3 s, Quaternion rot)
    {
        Vector3 c = b + rot * new Vector3(0f, s.y * 0.5f, 0f);
        for (int i = 0; i < 4; i++) { var q = rot * Quaternion.Euler(0f, i * 90f, 0f); Face(m, c + q * new Vector3(0f, 0f, (i % 2 == 0 ? s.z : s.x) * 0.5f), q, i % 2 == 0 ? s.x : s.z, s.y); }
        Face(m, c + rot * new Vector3(0f, s.y * 0.5f, 0f), rot * Quaternion.Euler(-90f, 0f, 0f), s.x, s.z);
        Face(m, c - rot * new Vector3(0f, s.y * 0.5f, 0f), rot * Quaternion.Euler(90f, 0f, 0f), s.x, s.z);
    }

    /// <summary>
    /// A filled sack lying flat: w x l x h, base centre at b, the head of the print toward rot's +z, print on top and below.
    /// Belly and pinched seams from a grid, so it does not look like a box.
    /// </summary>
    public void Sack(Material m, Vector3 b, Quaternion rot, float w, float l, float h)
    {
        const int nx = 6, nz = 7;
        System.Func<int, int, Vector2> T = (i, k) => new Vector2((float)i / nx, (float)k / nz);
        System.Func<int, int, int, Vector3> S = (i, k, side) =>
        {
            float u = 2f * i / nx - 1f, v = 2f * k / nz - 1f;
            float belly = Mathf.Pow(Mathf.Max(0f, (1f - Mathf.Pow(Mathf.Abs(u), 3.2f)) * (1f - Mathf.Pow(Mathf.Abs(v), 4.5f))), 0.5f);
            float pinch = 1f - 0.05f * Mathf.Abs(v) * Mathf.Abs(v);
            return b + rot * new Vector3(u * w * 0.5f * pinch, h * 0.5f * (1f + side * (0.06f + 0.94f * belly)), v * l * 0.5f);
        };
        for (int side = 1; side >= -1; side -= 2)
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    Vector3 a = S(i, k, side), bb = S(i, k + 1, side), c = S(i + 1, k + 1, side), d = S(i + 1, k, side);
                    if (side > 0) Quad(m, a, bb, c, d, T(i, k), T(i, k + 1), T(i + 1, k + 1), T(i + 1, k));
                    else Quad(m, d, c, bb, a, T(nx - i - 1, k), T(nx - i - 1, k + 1), T(nx - i, k + 1), T(nx - i, k));
                }
    }

    /// <summary>A round body from rings (radius, height) round +y; the picture goes once round it from v0 to v1.</summary>
    public void Round(Material m, Vector3 b, Quaternion rot, int n, params Vector2[] rings)
    {
        System.Func<Vector2, float, Vector3> R = (q, a) => b + rot * new Vector3(Mathf.Sin(a) * q.x, q.y, Mathf.Cos(a) * q.x);
        float y0 = rings[0].y, y1 = rings[rings.Length - 1].y;
        for (int r = 0; r + 1 < rings.Length; r++)
            for (int i = 0; i < n; i++)
            {   // seen from outside the angle grows to the right with -a
                float a0 = -i * Mathf.PI * 2f / n, a1 = -(i + 1) * Mathf.PI * 2f / n;
                float u0 = (float)i / n, u1 = (float)(i + 1) / n, v0 = (rings[r].y - y0) / Mathf.Max(1e-4f, y1 - y0), v1 = (rings[r + 1].y - y0) / Mathf.Max(1e-4f, y1 - y0);
                Quad(m, R(rings[r], a0), R(rings[r + 1], a0), R(rings[r + 1], a1), R(rings[r], a1), new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
            }
    }

    /// <summary>A badge: rounded square plate, d thick, back on the surface at c, looking along rot's +z.</summary>
    public void Badge(Material m, Vector3 c, Quaternion rot, float s, float d)
    {
        var p = P(m); const int seg = 4; float r = 0.25f, hs = 0.5f;
        var ring = new List<Vector2>();
        for (int q = 0; q < 4; q++)
            for (int i = 0; i <= seg; i++)
            {
                float a = (q + (float)i / seg) * Mathf.PI * 0.5f; float cx = q == 0 || q == 3 ? hs - r : r - hs, cy = q < 2 ? hs - r : r - hs;
                ring.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
        System.Func<Vector2, float, Vector3> W = (q, z) => c + rot * new Vector3(-q.x * s, q.y * s, z);
        for (int i = 0; i < ring.Count; i++)
        {
            Vector2 a = ring[i], b2 = ring[(i + 1) % ring.Count];
            int n = p.v.Count;
            p.v.Add(W(Vector2.zero, d)); p.v.Add(W(b2, d)); p.v.Add(W(a, d));
            p.uv.Add(new Vector2(0.5f, 0.5f)); p.uv.Add(b2 + new Vector2(0.5f, 0.5f)); p.uv.Add(a + new Vector2(0.5f, 0.5f));
            p.t.Add(n); p.t.Add(n + 1); p.t.Add(n + 2); Triangles++;
            Vector2 ua = a * 0.98f + new Vector2(0.5f, 0.5f), ub = b2 * 0.98f + new Vector2(0.5f, 0.5f);
            Quad(m, W(a, 0f), W(a, d), W(b2, d), W(b2, 0f), ua, ua, ub, ub);
        }
    }

    public List<MeshRenderer> Emit(Transform parent, string name, bool shadows = true)
    {
        var list = new List<MeshRenderer>();
        foreach (var kv in parts)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = kv.Value.v.ToArray(); mesh.uv = kv.Value.uv.ToArray(); mesh.triangles = kv.Value.t.ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = kv.Key; mr.receiveShadows = true;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            list.Add(mr);
        }
        parts.Clear();
        return list;
    }
}
