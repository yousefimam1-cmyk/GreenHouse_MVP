using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Models of the things you gather by hand, with the game's textured materials: chiselled rocks, a gypsum seam with
/// crystal blades, a cracked salt crust, a dead acacia, a heap of twigs, a felled palm. Four variants of each, made once
/// and shared. Every piece is a child of its own, so pieces go as the work goes on (GatherNodes.Chunks).
/// </summary>
public static class GatherLooks
{
    private class Look { public Vector3 size; public readonly List<PartMesh> pieces = new List<PartMesh>(); }
    private static readonly Dictionary<string, Look> made = new Dictionary<string, Look>();
    /// <summary>Pieces of the model made last (the gold mark is put on their surface).</summary>
    public static List<PartMesh> Last { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { made.Clear(); Last = null; }

    public static void Clear() => Last = null;

    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    /// <summary>Build the spot under root; false = this kind has no model here.</summary>
    public static bool Make(GatherNodeDef d, Transform root, int variant, out Vector3 size)
    {
        Last = null; size = default;
        string key = d.id + ":" + (variant & 3);
        if (!made.TryGetValue(key, out var l))
        {
            l = Create(d.id, new System.Random((variant & 3) * 977 + d.id.Length * 31 + d.id[0]));
            made[key] = l;
        }
        if (l == null) return false;
        for (int i = 0; i < l.pieces.Count; i++) BuildView.Object3D(l.pieces[i], root, "Piece " + i);
        size = l.size; Last = l.pieces;
        return true;
    }

    private static Look Create(string id, System.Random rnd)
    {
        var l = new Look();
        Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);
        switch (id)
        {
            case "rock":
                Rock(l, rnd, BMat.Stone, V(0f, 0.3f, 0f), V(1.15f, 0.95f, 0.95f)); Rock(l, rnd, BMat.Stone, V(0.85f, 0.12f, 0.35f), V(0.6f, 0.5f, 0.62f)); Rock(l, rnd, BMat.Stone, V(-0.75f, 0.08f, 0.5f), V(0.45f, 0.38f, 0.42f)); Rock(l, rnd, BMat.Stone, V(0.25f, 0.05f, 0.95f), V(0.3f, 0.24f, 0.26f));
                l.size = V(2.2f, 1.4f, 1.9f); return l;
            case "loose_stone":
                for (int i = 0; i < 6; i++) { float a = i * 1.05f + R(-0.3f, 0.3f), r = i == 0 ? 0f : R(0.24f, 0.46f), s = i == 0 ? 0.2f : R(0.08f, 0.16f); Rock(l, rnd, i % 3 == 1 ? BMat.Limestone : BMat.Stone, V(Mathf.Cos(a) * r, s * 0.35f, Mathf.Sin(a) * r), V(s * 1.25f, s * 0.85f, s)); }
                l.size = V(1.1f, 0.6f, 1.1f); return l;
            case "gypsum_seam":
                Rock(l, rnd, BMat.Stone, V(0f, 0.16f, -0.1f), V(1f, 0.62f, 0.75f)); Rock(l, rnd, BMat.Stone, V(0.7f, 0.05f, 0.35f), V(0.45f, 0.34f, 0.4f));
                // the white vein: flat crystal blades fanning out of the rock
                for (int c = 0; c < 4; c++)
                {
                    var m = new PartMesh(); float x = -0.55f + c * 0.36f;
                    for (int i = 0; i < 6; i++)
                    {
                        m.At(V(x + R(-0.1f, 0.1f), 0.3f + R(-0.05f, 0.12f), 0.3f + R(-0.12f, 0.12f)), Quaternion.Euler(R(-8f, 58f), R(-50f, 50f), R(-38f, 38f)));
                        m.Bevel(BMat.Gypsum, Vector3.zero, V(R(0.07f, 0.13f), R(0.24f, 0.5f), R(0.03f, 0.05f)), 0.012f);
                    }
                    l.pieces.Add(m);
                }
                l.size = V(2f, 1.2f, 1.6f); return l;
            case "salt_crust":
                for (int i = 0; i < 9; i++)
                {   // dried plates with curled, broken rims
                    var m = new PartMesh(); float a = i * 0.785f, r = i == 0 ? 0f : 0.62f + R(-0.05f, 0.08f), w = i == 0 ? 0.42f : R(0.31f, 0.38f), h = R(0.014f, 0.03f); int n = 7;
                    Vector3 c = V(Mathf.Cos(a) * r * 1.15f, 0f, Mathf.Sin(a) * r); var rim = new Vector3[n]; var foot = new Vector3[n];
                    for (int k = 0; k < n; k++) { float b = k * Mathf.PI * 2f / n + 0.3f, q = w * R(0.78f, 1.08f); rim[k] = c + V(Mathf.Cos(b) * q * 0.9f, h + R(0f, 0.022f), Mathf.Sin(b) * q * 0.9f); foot[k] = c + V(Mathf.Cos(b) * q, -0.03f, Mathf.Sin(b) * q); }
                    for (int k = 0; k < n; k++)
                    {
                        int j = (k + 1) % n; Vector3 top = c + Vector3.up * h * 0.7f, nn = Vector3.Cross(rim[j] - top, rim[k] - top); if (nn.y < 0f) nn = -nn;
                        m.Tri(BMat.Salt, top, rim[k], rim[j], nn); m.Quad(BMat.Salt, foot[k], foot[j], rim[j], rim[k], (rim[k] + rim[j]) * 0.5f - c - Vector3.up * h * 0.5f);
                    }
                    l.pieces.Add(m);
                }
                l.size = V(2.2f, 0.5f, 2f); return l;
            case "sand_drift":
                Drift(l, R(0f, 6f), V(0f, 0f, 0f), V(1.05f, 0.3f, 0.8f)); Drift(l, R(0f, 6f), V(0.75f, 0f, 0.4f), V(0.75f, 0.2f, 0.6f)); Drift(l, R(0f, 6f), V(-0.7f, 0f, 0.35f), V(0.6f, 0.15f, 0.5f));
                l.size = V(2.4f, 0.7f, 1.9f); return l;
            case "twigs":
                for (int i = 0; i < 9; i++)
                {
                    var m = new PartMesh(); float a = R(0f, Mathf.PI * 2f), len = R(0.35f, 0.62f), y = 0.025f + i * 0.009f; Vector3 d = V(Mathf.Cos(a), R(-0.02f, 0.05f), Mathf.Sin(a)), c = V(R(-0.24f, 0.24f), y, R(-0.24f, 0.24f)), s = V(-d.z, 0.12f, d.x);
                    m.Rod(BMat.Bark, c - d * len * 0.5f, c + d * len * 0.5f, 0.026f, 6, true, 0.012f);
                    m.Rod(BMat.Bark, c + d * len * 0.05f, c + d * len * 0.38f + s * len * 0.2f, 0.014f, 5, true, 0.006f); m.Rod(BMat.Bark, c - d * len * 0.12f, c + d * len * 0.12f - s * len * 0.18f + Vector3.up * len * 0.12f, 0.012f, 5, true, 0.005f);
                    l.pieces.Add(m);
                }
                l.size = V(1.1f, 0.6f, 1.1f); return l;
            case "deadwood":
            {
                var t = new PartMesh(); Vector3 a = V(0f, -0.1f, 0f), b = V(0.12f, 0.75f, 0.05f), c = V(-0.05f, 1.45f, 0.14f);
                t.Rod(BMat.Bark, a, b, 0.17f, 9, false, 0.125f); t.Rod(BMat.Bark, b - V(0f, 0.04f, 0f), c, 0.128f, 9, true, 0.09f);
                for (int i = 0; i < 5; i++) { float q = i * 1.256f + R(-0.2f, 0.2f); t.Rod(BMat.Bark, V(0f, 0.12f, 0f), V(Mathf.Cos(q) * 0.42f, -0.06f, Mathf.Sin(q) * 0.42f), 0.08f, 6, true, 0.02f); }
                l.pieces.Add(t);
                for (int i = 0; i < 5; i++)
                {   // crooked limbs, each forking into thin dry twigs
                    var m = new PartMesh(); float q = i * 1.256f + R(-0.25f, 0.25f); Vector3 from = Vector3.Lerp(b, c, 0.25f + i * 0.17f), dir = V(Mathf.Cos(q), R(0.35f, 0.75f), Mathf.Sin(q)), mid = from + dir * R(0.4f, 0.55f), end = mid + V(dir.x * 0.6f, R(0.15f, 0.5f), dir.z * 0.6f) * R(0.6f, 0.9f);
                    m.Rod(BMat.Bark, from, mid, 0.062f, 7, true, 0.042f); m.Rod(BMat.Bark, mid, end, 0.043f, 6, true, 0.016f);
                    for (int k = 0; k < 3; k++) { Vector3 p = Vector3.Lerp(mid, end, 0.2f + k * 0.35f); m.Rod(BMat.Bark, p, p + V(R(-0.32f, 0.32f), R(0.06f, 0.3f), R(-0.32f, 0.32f)), 0.018f, 5, true, 0.005f); }
                    l.pieces.Add(m);
                }
                l.size = V(1.5f, 2.3f, 1.5f); return l;
            }
            case "clay_bank":
                Rock(l, rnd, BMat.Clay, V(0f, 0.02f, 0f), V(1.05f, 0.42f, 0.85f)); Rock(l, rnd, BMat.Clay, V(0.75f, 0f, 0.4f), V(0.55f, 0.3f, 0.5f)); Rock(l, rnd, BMat.Clay, V(-0.6f, 0.02f, 0.55f), V(0.3f, 0.2f, 0.28f));
                l.size = V(2f, 0.7f, 1.8f); return l;
            case "fallen_palm":
                for (int i = 0; i < 6; i++) { var m = new PartMesh(); float x = -2.2f + i * 0.72f, r = 0.2f - i * 0.009f; m.Lathe(BMat.PalmTrunk, V(x, 0.17f, Mathf.Sin(i * 0.6f) * 0.05f), Vector3.right, 10, true, r, 0f, r * 1.08f, 0.1f, r * 0.96f, 0.34f, r * 1.05f, 0.46f, r * 0.95f, 0.735f); l.pieces.Add(m); }
                var crown = new PartMesh();
                for (int i = 0; i < 12; i++) { float q = i * 0.52f; Vector3 d = V(0.75f + 0.25f * Mathf.Cos(q * 3f), 0.12f + 0.4f * Mathf.Abs(Mathf.Sin(q)), Mathf.Cos(q)).normalized, s = Vector3.Cross(d, Vector3.up).normalized * 0.13f, p = V(2.1f, 0.24f, 0f), e = p + d * 0.75f, f = e + V(d.x, -0.35f, d.z) * 0.55f; f.y = Mathf.Max(0.03f, f.y); for (int k = -1; k <= 1; k += 2) { crown.Quad(BMat.Thatch, p, e, e + s * k, p + s * k * 0.2f, Vector3.up); crown.Quad(BMat.Thatch, e, f, f + s * k * 0.15f, e + s * k, Vector3.up); crown.Quad(BMat.Thatch, p, e, e + s * k, p + s * k * 0.2f, Vector3.down); crown.Quad(BMat.Thatch, e, f, f + s * k * 0.15f, e + s * k, Vector3.down); } }
                l.pieces.Add(crown);
                l.size = V(4.8f, 0.9f, 1.1f); return l;
        }
        return null;
    }

    /// <summary>Blown sand: a smooth low heap, steep on the lee side, with wind ripples; its rim runs out under the ground.</summary>
    private static void Drift(Look l, float seed, Vector3 at, Vector3 half)
    {
        Func<float, float, Vector3> P = (x, z) =>
        {
            float r = x * x + z * z, k = Mathf.Max(0f, 1f - r), lee = x + 0.25f * k;
            float h = k * k * (3f - 2f * k) + 0.035f * k * Mathf.Sin((x * 1.1f + z * 0.25f) * 26f + seed + Mathf.Sin(z * 5f + seed) * 0.8f);
            return at + new Vector3(lee * half.x, h * half.y - 0.02f, z * half.z);
        };
        Func<float, float, Vector3> N = (x, z) => { const float e = 0.012f; Vector3 n = Vector3.Cross(P(x, z + e) - P(x, z - e), P(x + e, z) - P(x - e, z)); return n.y < 0f ? -n.normalized : n.normalized; };
        var m = new PartMesh(); const int U = 28, W = 20;
        for (int j = 0; j < W; j++) for (int i = 0; i < U; i++)
        {
            float r0 = j / (float)W, r1 = (j + 1) / (float)W, a0 = i * Mathf.PI * 2f / U, a1 = (i + 1) * Mathf.PI * 2f / U;
            float ax = Mathf.Cos(a0) * r0, az = Mathf.Sin(a0) * r0, bx = Mathf.Cos(a1) * r0, bz = Mathf.Sin(a1) * r0, cx = Mathf.Cos(a1) * r1, cz = Mathf.Sin(a1) * r1, dx = Mathf.Cos(a0) * r1, dz = Mathf.Sin(a0) * r1;
            m.Quad(BMat.Sand, P(ax, az), P(bx, bz), P(cx, cz), P(dx, dz), N(ax, az), N(bx, bz), N(cx, cz), N(dx, dz));
        }
        l.pieces.Add(m);
    }

    /// <summary>A natural stone: a ball cut by random planes, so it has broad worn faces and hard edges; its foot is in the ground.</summary>
    private static void Rock(Look l, System.Random rnd, BMat mat, Vector3 at, Vector3 half)
    {
        Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);
        var cuts = new Vector4[13];
        for (int i = 0; i < cuts.Length; i++) { float y = 1f - 2f * (i + 0.5f) / cuts.Length + R(-0.12f, 0.12f), q = i * 2.39996f + R(-0.4f, 0.4f), r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)); Vector3 n = new Vector3(Mathf.Cos(q) * r, y, Mathf.Sin(q) * r).normalized; cuts[i] = new Vector4(n.x, n.y, n.z, R(0.66f, 0.9f)); }
        Func<float, float, Vector3> P = (u, v) =>
        {
            float a = v * Mathf.PI, b = u * Mathf.PI * 2f; Vector3 p = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
            foreach (var c in cuts) { float o = p.x * c.x + p.y * c.y + p.z * c.z - c.w; if (o > 0f) p -= new Vector3(c.x, c.y, c.z) * o; }
            return at + new Vector3(p.x * half.x, p.y * half.y, p.z * half.z);
        };
        var m = new PartMesh(); const int U = 16, W = 9;
        for (int j = 0; j < W; j++) for (int i = 0; i < U; i++)
        {
            Vector3 a = P(i / (float)U, j / (float)W), b = P((i + 1) / (float)U, j / (float)W), c = P((i + 1) / (float)U, (j + 1) / (float)W), d = P(i / (float)U, (j + 1) / (float)W);
            if (Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y)) < -0.06f) continue;   // under the ground
            Face(m, mat, a, b, c, at); Face(m, mat, a, c, d, at);
        }
        l.pieces.Add(m);
    }
    private static void Face(PartMesh m, BMat mat, Vector3 a, Vector3 b, Vector3 c, Vector3 from)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-12f) return;
        if (Vector3.Dot(n, a + b + c - from * 3f) < 0f) n = -n;
        m.Tri(mat, a, b, c, n.normalized);
    }

    /// <summary>Where a line meets the pieces still standing (all in the spot's own space). False = it misses them.</summary>
    public static bool Surface(List<PartMesh> pieces, int standing, Vector3 from, Vector3 dir, out Vector3 at, out Vector3 normal)
    {
        at = normal = default; float best = float.MaxValue;
        for (int k = 0; k < Mathf.Min(standing, pieces.Count); k++)
            foreach (var s in pieces[k].subs)
                for (int i = 0; i + 2 < s.t.Count; i += 3)
                {
                    Vector3 a = s.v[s.t[i]], e1 = s.v[s.t[i + 1]] - a, e2 = s.v[s.t[i + 2]] - a, p = Vector3.Cross(dir, e2); float det = Vector3.Dot(e1, p);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    Vector3 o = from - a, q = Vector3.Cross(o, e1); float u = Vector3.Dot(o, p) / det, v = Vector3.Dot(dir, q) / det, t = Vector3.Dot(e2, q) / det;
                    if (u < 0f || v < 0f || u + v > 1f || t < 0.05f || t >= best) continue;
                    best = t; at = from + dir * t; normal = s.n[s.t[i]];
                }
        if (best == float.MaxValue) return false;
        if (Vector3.Dot(normal, dir) > 0f) normal = -normal;
        return true;
    }
}
