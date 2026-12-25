using System.Collections.Generic;
using UnityEngine;

/// <summary>Materials of the building kits (BuildMaterials maps them to the look library).</summary>
public enum BMat { Mud, MudBrick, Stone, Limestone, RedBrick, White, PalmTrunk, PalmMat, Reed, Thatch, Wood, WoodDark, WoodBlue, Tile, ClothRed, ClothCream, ClothBlack, Brass, Iron, Glow, Ember, Clay, Water, Soil, Leaf, Bark, Gypsum, Salt, Sand }

/// <summary>
/// Vertex data of one part, kept as plain lists (no Unity mesh): hundreds are joined into one mesh per material and map
/// chunk. UVs are in metres and 3 m is always a whole number of texture repeats, so walls join without a seam.
/// </summary>
public class PartMesh
{
    public class Sub { public BMat mat; public bool detail; public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>(); }
    public readonly List<Sub> subs = new List<Sub>();
    /// <summary>Simple collision triangles (no material).</summary>
    public readonly List<Vector3> cv = new List<Vector3>();
    public readonly List<int> ct = new List<int>();
    public int Triangles { get { int n = 0; foreach (var s in subs) n += s.t.Count / 3; return n; } }

    /// <summary>True: what follows is small decoration, not drawn far away.</summary>
    public bool Detail;
    private Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one);
    public void At(Vector3 p, Quaternion q) => m = Matrix4x4.TRS(p, q, Vector3.one);
    public void At(Vector3 p, float yaw) => At(p, Quaternion.Euler(0f, yaw, 0f));
    public void Home() => At(Vector3.zero, Quaternion.identity);

    private Sub S(BMat mat)
    {
        foreach (var s in subs) if (s.mat == mat && s.detail == Detail) return s;
        var x = new Sub { mat = mat, detail = Detail };
        subs.Add(x);
        return x;
    }

    private static Vector2 UV(Vector3 p, Vector3 n)
    {
        float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
        return ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
    }

    /// <summary>Quad with its own normals per corner; the winding follows the average normal.</summary>
    public void Quad(BMat mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
    {
        var s = S(mat);
        int i = s.v.Count;
        Vector3 avg = na + nb + nc + nd;
        foreach (var p in new[] { a, b, c, d }) { s.v.Add(m.MultiplyPoint3x4(p)); s.uv.Add(UV(p, avg)); }
        s.n.Add(m.MultiplyVector(na).normalized); s.n.Add(m.MultiplyVector(nb).normalized); s.n.Add(m.MultiplyVector(nc).normalized); s.n.Add(m.MultiplyVector(nd).normalized);
        bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), avg) < 0f;
        if (!flip) { s.t.Add(i); s.t.Add(i + 1); s.t.Add(i + 2); s.t.Add(i); s.t.Add(i + 2); s.t.Add(i + 3); }
        else { s.t.Add(i); s.t.Add(i + 2); s.t.Add(i + 1); s.t.Add(i); s.t.Add(i + 3); s.t.Add(i + 2); }
    }
    public void Quad(BMat mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) => Quad(mat, a, b, c, d, n, n, n, n);

    public void Tri(BMat mat, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
    {
        var s = S(mat);
        int i = s.v.Count;
        foreach (var p in new[] { a, b, c }) { s.v.Add(m.MultiplyPoint3x4(p)); s.uv.Add(UV(p, n)); s.n.Add(m.MultiplyVector(n).normalized); }
        bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f;
        s.t.Add(i); s.t.Add(flip ? i + 2 : i + 1); s.t.Add(flip ? i + 1 : i + 2);
    }

    /// <summary>Plain box between two corners. skip: letters of faces left out (l r d u b f).</summary>
    public void Box(BMat mat, float x0, float y0, float z0, float x1, float y1, float z1, string skip = "")
    {
        if (!skip.Contains("l")) Quad(mat, new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.left);
        if (!skip.Contains("r")) Quad(mat, new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right);
        if (!skip.Contains("d")) Quad(mat, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.down);
        if (!skip.Contains("u")) Quad(mat, new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.up);
        if (!skip.Contains("b")) Quad(mat, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.back);
        if (!skip.Contains("f")) Quad(mat, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
    }

    /// <summary>Box with cut edges that catch the light (base centre, size, bevel).</summary>
    public void Bevel(BMat mat, Vector3 c, Vector3 size, float b)
    {
        float x = size.x * 0.5f, y = size.y * 0.5f, z = size.z * 0.5f; b = Mathf.Min(b, Mathf.Min(x, Mathf.Min(y, z)) * 0.9f);
        c.y += y;
        for (int s = -1; s <= 1; s += 2)
        {
            Quad(mat, c + new Vector3(s * x, -y + b, -z + b), c + new Vector3(s * x, y - b, -z + b), c + new Vector3(s * x, y - b, z - b), c + new Vector3(s * x, -y + b, z - b), new Vector3(s, 0, 0));
            Quad(mat, c + new Vector3(-x + b, s * y, -z + b), c + new Vector3(x - b, s * y, -z + b), c + new Vector3(x - b, s * y, z - b), c + new Vector3(-x + b, s * y, z - b), new Vector3(0, s, 0));
            Quad(mat, c + new Vector3(-x + b, -y + b, s * z), c + new Vector3(x - b, -y + b, s * z), c + new Vector3(x - b, y - b, s * z), c + new Vector3(-x + b, y - b, s * z), new Vector3(0, 0, s));
            for (int t = -1; t <= 1; t += 2)
            {
                Quad(mat, c + new Vector3(s * x, t * (y - b), -z + b), c + new Vector3(s * (x - b), t * y, -z + b), c + new Vector3(s * (x - b), t * y, z - b), c + new Vector3(s * x, t * (y - b), z - b), new Vector3(s, t, 0));
                Quad(mat, c + new Vector3(s * x, -y + b, t * (z - b)), c + new Vector3(s * (x - b), -y + b, t * z), c + new Vector3(s * (x - b), y - b, t * z), c + new Vector3(s * x, y - b, t * (z - b)), new Vector3(s, 0, t));
                Quad(mat, c + new Vector3(-x + b, s * y, t * (z - b)), c + new Vector3(-x + b, s * (y - b), t * z), c + new Vector3(x - b, s * (y - b), t * z), c + new Vector3(x - b, s * y, t * (z - b)), new Vector3(0, s, t));
                for (int u = -1; u <= 1; u += 2)
                    Tri(mat, c + new Vector3(s * x, t * (y - b), u * (z - b)), c + new Vector3(s * (x - b), t * y, u * (z - b)), c + new Vector3(s * (x - b), t * (y - b), u * z), new Vector3(s, t, u));
            }
        }
    }

    /// <summary>Round body around a line: radius/height pairs from a to a + dir * height. caps closes both ends.</summary>
    public void Lathe(BMat mat, Vector3 a, Vector3 dir, int sides, bool caps, params float[] rh)
    {
        dir = dir.normalized;
        Vector3 side = Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, dir).normalized, side2 = Vector3.Cross(dir, side).normalized;
        int rings = rh.Length / 2;
        for (int r = 0; r + 1 < rings; r++)
        {
            float r0 = rh[r * 2], h0 = rh[r * 2 + 1], r1 = rh[r * 2 + 2], h1 = rh[r * 2 + 3];
            float slope = (r0 - r1), len = Mathf.Sqrt(slope * slope + (h1 - h0) * (h1 - h0)); if (len < 1e-5f) continue;
            float nu = slope / len, ns = (h1 - h0) / len; if (ns < 0f) { ns = -ns; nu = -nu; }
            if (Mathf.Abs(h1 - h0) < 1e-4f) { ns = 0f; nu = r0 > r1 ? 1f : -1f; }
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = side * Mathf.Cos(a0) + side2 * Mathf.Sin(a0), d1 = side * Mathf.Cos(a1) + side2 * Mathf.Sin(a1);
                Vector3 n0 = d0 * ns + dir * nu, n1 = d1 * ns + dir * nu;
                if (r1 < 1e-4f) Tri(mat, a + dir * h0 + d0 * r0, a + dir * h1, a + dir * h0 + d1 * r0, n0 + n1);
                else if (r0 < 1e-4f) Tri(mat, a + dir * h0, a + dir * h1 + d0 * r1, a + dir * h1 + d1 * r1, n0 + n1);
                else Quad(mat, a + dir * h0 + d0 * r0, a + dir * h1 + d0 * r1, a + dir * h1 + d1 * r1, a + dir * h0 + d1 * r0, n0, n0, n1, n1);
            }
        }
        if (!caps) return;
        for (int e = 0; e < 2; e++)
        {
            float r = rh[e == 0 ? 0 : rh.Length - 2], h = rh[e == 0 ? 1 : rh.Length - 1]; if (r < 1e-4f) continue;
            for (int i = 1; i + 1 < sides; i++)
            {
                System.Func<int, Vector3> P = k => { float q = k * Mathf.PI * 2f / sides; return a + dir * h + (side * Mathf.Cos(q) + side2 * Mathf.Sin(q)) * r; };
                Tri(mat, P(0), P(i), P(i + 1), e == 0 ? -dir : dir);
            }
        }
    }
    public void Rod(BMat mat, Vector3 a, Vector3 b, float r, int sides = 6, bool caps = true, float r1 = -1f) => Lathe(mat, a, b - a, sides, caps, r, 0f, r1 < 0f ? r : r1, (b - a).magnitude);

    /// <summary>Collision box.</summary>
    public void Solid(float x0, float y0, float z0, float x1, float y1, float z1)
    {
        Vector3[] p = { new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1) };
        SolidHull(p);
    }
    /// <summary>Collision block from 8 corners (0-3 back face, 4-7 front face, both left-bottom, right-bottom, right-top, left-top).</summary>
    public void SolidHull(Vector3[] p)
    {
        int i = cv.Count;
        foreach (var x in p) cv.Add(m.MultiplyPoint3x4(x));
        foreach (int k in new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5, 3, 7, 6, 3, 6, 2, 0, 1, 5, 0, 5, 4 }) ct.Add(i + k);
    }
}

/// <summary>
/// The procedural models of every part, per kit and material tier. Najd: earth plaster, triangle vents and stepped
/// battlements, carved tamarisk doors. Delta: brick and whitewash, round arches, painted blue wood. Models with the name
/// "build_&lt;part&gt;_&lt;najd|delta&gt;_&lt;tier&gt;" (or without tier / kit) in Resources/Models replace them (BuildHero).
/// </summary>
public static class BuildModels
{
    public const float T = 0.17f;    // half a wall
    private static readonly Dictionary<long, PartMesh> cache = new Dictionary<long, PartMesh>();
    public static int Cached => cache.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache.Clear();

    /// <summary>shape: bit mask of what is next to it. Floors: bit k = edge k (0 front, 1 right, 2 back, 3 left) is free. Walls: 1 / 2 = close the corner at the left / right end.</summary>
    public static PartMesh Get(PartDef d, int kit, int tier, int shape, float ext)
    {
        int e = d.type == PartClass.Foundation || d.type == PartClass.Steps || d.type == PartClass.Tower ? Mathf.CeilToInt(ext * 4f) : d.type == PartClass.Fence ? Mathf.RoundToInt(ext * 20f) : 0;
        long key = ((long)d.index << 32) | ((long)(uint)(e + 512) << 12) | (long)(uint)((shape & 31) << 4) | (long)(uint)((tier & 3) << 1) | (long)(kit & 1);
        if (cache.TryGetValue(key, out var pm)) return pm;
        if (cache.Count > 3000) cache.Clear();
        pm = Make(d, kit & 1, tier & 3, shape, d.type == PartClass.Fence ? e / 20f : e / 4f);
        cache[key] = pm;
        return pm;
    }

    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // materials of a tier
    private static BMat WallM(int kit, int tier) => tier == 0 ? BMat.PalmMat : tier == 1 ? (kit == 0 ? BMat.Mud : BMat.MudBrick) : tier == 2 ? (kit == 0 ? BMat.Stone : BMat.Limestone) : BMat.RedBrick;
    private static BMat BaseM(int kit, int tier) => tier == 0 ? BMat.PalmTrunk : tier == 1 ? BMat.MudBrick : tier == 2 ? BMat.Stone : BMat.RedBrick;
    private static BMat TrimM(int kit, int tier) => kit == 0 ? BMat.White : tier == 1 ? BMat.Mud : BMat.White;
    private static BMat WoodM(int kit) => kit == 0 ? BMat.WoodDark : BMat.WoodBlue;

    private static PartMesh Make(PartDef d, int kit, int tier, int shape, float ext)
    {
        var m = new PartMesh();
        switch (d.id)
        {
            case "foundation": Foundation(m, kit, tier, shape, ext); break;
            case "steps": Steps(m, kit, tier, ext); break;
            case "column": Column(m, kit, tier); break;
            case "stairs": Stairs(m, kit, tier); break;
            case "wall": case "wall_door": case "wall_window": case "wall_arch": Wall(m, d.id, kit, tier, shape); break;
            case "parapet": Parapet(m, kit, tier, shape); break;
            case "gable": Gable(m, kit, tier); break;
            case "roof_palm": Floor(m, kit, tier, shape); break;
            case "roof_vault": Vault(m, kit, tier); break;
            case "roof_dome": Dome(m, kit, tier); break;
            case "roof_tile": Slope(m, kit, tier, shape); break;
            case "fence": Fence(m, kit, tier, ext); break;
            case "gate": Gate(m, kit, tier, ext); break;
            case "tower_base": case "tower_mid": case "tower_top": Tower(m, d.id, kit, ext); break;
            default: BuildFurniture.Make(m, d.id, kit); if (!d.flat && m.cv.Count == 0) m.Solid(-d.w * 0.5f, 0, -d.d * 0.5f, d.w * 0.5f, d.h, d.d * 0.5f); break;
        }
        return m;
    }

    // ------------------------------------------------------------------ base

    private static void Foundation(PartMesh m, int kit, int tier, int free, float leg)
    {
        float o = 0.24f;
        float x0 = -1.5f - ((free & 8) != 0 ? o : 0f), x1 = 1.5f + ((free & 2) != 0 ? o : 0f), z0 = -1.5f - ((free & 4) != 0 ? o : 0f), z1 = 1.5f + ((free & 1) != 0 ? o : 0f);
        string inner = ((free & 1) == 0 ? "f" : "") + ((free & 2) == 0 ? "r" : "") + ((free & 4) == 0 ? "b" : "") + ((free & 8) == 0 ? "l" : "");
        var b = BaseM(kit, tier);
        if (tier == 0)
        {   // a raised deck of split trunks on posts
            for (int i = 0; i < 8; i++) { float z = Mathf.Lerp(z0, z1, i / 8f), zz = Mathf.Lerp(z0, z1, (i + 1) / 8f) - 0.02f; m.Box(BMat.PalmTrunk, x0, -0.12f, z, x1, i % 2 == 0 ? 0f : -0.012f, zz, "d"); }
            for (int i = -1; i <= 1; i += 2)
            {
                m.Rod(BMat.PalmTrunk, V(x0, -0.24f, i * 1.1f), V(x1, -0.24f, i * 1.1f), 0.11f, 7);
                for (int k = -1; k <= 1; k += 2) m.Rod(BMat.PalmTrunk, V(k * 1.2f, -leg, i * 1.1f), V(k * 1.2f, -0.2f, i * 1.1f), 0.13f, 7, false);
            }
        }
        else
        {
            m.Box(b, x0, -leg, z0, x1, -0.1f, z1, "du" + inner);
            // the lip: a plastered or dressed top course that stands out a little
            float l = 0.04f; var top = tier == 1 ? BMat.Mud : tier == 2 ? BMat.Limestone : BMat.Limestone;
            m.Box(top, x0 - ((free & 8) != 0 ? l : 0f), -0.1f, z0 - ((free & 4) != 0 ? l : 0f), x1 + ((free & 2) != 0 ? l : 0f), 0f, z1 + ((free & 1) != 0 ? l : 0f), "d" + inner);
        }
        m.Solid(x0, -leg, z0, x1, 0f, z1);
    }

    private static void Steps(PartMesh m, int kit, int tier, float leg)
    {
        var b = BaseM(kit, tier); var top = tier == 0 ? BMat.PalmTrunk : BMat.Limestone;
        int n = Mathf.Clamp(Mathf.CeilToInt((leg - 0.3f) / 0.2f), 1, 7);   // as many steps as the height needs
        float deep = 1.5f / 7f * 1.2f, z = -0.75f + 0.24f;
        for (int i = 0; i < n; i++)
        {
            float y = -0.2f * (i + 1), z1 = z + deep;
            m.Box(b, -0.8f, -leg, z, 0.8f, y - 0.05f, z1, "dbu" + (i < n - 1 ? "" : ""));
            m.Box(top, -0.83f, y - 0.05f, z, 0.83f, y, z1 + 0.02f, "db");
            z = z1;
        }
        float end = z, y0 = 0f, y1 = -0.2f * (n + 0.4f);
        m.SolidHull(new[] { V(-0.8f, -leg - 0.5f, -0.75f), V(0.8f, -leg - 0.5f, -0.75f), V(0.8f, y0, -0.6f), V(-0.8f, y0, -0.6f), V(-0.8f, -leg - 0.6f, end), V(0.8f, -leg - 0.6f, end), V(0.8f, y1, end), V(-0.8f, y1, end) });
    }

    private static void Column(PartMesh m, int kit, int tier)
    {
        m.Solid(-0.17f, 0, -0.17f, 0.17f, 3f, 0.17f);
        if (tier == 0)
        {
            m.Lathe(BMat.PalmTrunk, Vector3.zero, Vector3.up, 9, false, 0.19f, 0f, 0.16f, 0.5f, 0.15f, 2.6f, 0.17f, 3f);
            m.Detail = true; m.Lathe(BMat.Thatch, V(0, 2.55f, 0), Vector3.up, 9, false, 0.19f, 0f, 0.2f, 0.08f, 0.19f, 0.16f);
            return;
        }
        var b = WallM(kit, tier); var t = tier == 1 && kit == 0 ? BMat.White : BMat.Limestone;
        m.Bevel(t, Vector3.zero, V(0.52f, 0.28f, 0.52f), 0.03f);
        if (kit == 0) m.Lathe(b, V(0, 0.28f, 0), Vector3.up, 12, false, 0.2f, 0f, 0.17f, 2.2f);   // round Najdi column, flared stepped capital
        else m.Bevel(tier == 3 ? BMat.White : b, V(0, 0.28f, 0), V(0.36f, 2.2f, 0.36f), 0.03f);
        for (int i = 0; i < 3; i++) m.Bevel(t, V(0, 2.48f + i * 0.17f, 0), V(0.4f + i * 0.09f, 0.18f, 0.4f + i * 0.09f), 0.02f);
    }

    private static void Stairs(PartMesh m, int kit, int tier)
    {
        const int n = 14; float rise = 3f / n, run = 2.9f / n;
        var b = tier == 0 ? BMat.PalmTrunk : WallM(kit, tier); var tread = tier == 0 ? BMat.Wood : tier == 1 ? BMat.Mud : BMat.Limestone;
        for (int i = 0; i < n; i++)
        {
            float z = -1.45f + i * run, y = (i + 1) * rise;
            if (tier == 0) m.Bevel(tread, V(0, y - 0.07f, z + run * 0.5f), V(1.3f, 0.07f, run + 0.06f), 0.015f);
            else
            {
                m.Box(b, -0.7f, Mathf.Max(0f, y - rise * 2.6f), z, 0.7f, y - 0.05f, z + run, "ufbd");
                m.Box(b, -0.7f, y - rise, z, 0.7f, y - 0.05f, z + run, "udlrf");
                m.Box(tread, -0.73f, y - 0.05f, z - 0.02f, 0.73f, y, z + run, "f");
            }
        }
        if (tier == 0)
        {
            for (int s = -1; s <= 1; s += 2) m.Rod(BMat.PalmTrunk, V(s * 0.6f, 0f, -1.5f), V(s * 0.6f, 2.85f, 1.4f), 0.09f, 7);
        }
        else
        {   // soffit
            Vector3 dn = V(0, -1, 1).normalized; float th = rise * 2.6f;
            float zs = -1.45f + (th / rise - 1f) * run;
            m.Quad(b, V(-0.7f, 0f, zs), V(0.7f, 0f, zs), V(0.7f, 3f - th, 1.45f), V(-0.7f, 3f - th, 1.45f), dn);
            m.Quad(b, V(-0.7f, 3f - th, 1.45f), V(0.7f, 3f - th, 1.45f), V(0.7f, 2.95f, 1.45f), V(-0.7f, 2.95f, 1.45f), Vector3.forward);
        }
        m.SolidHull(new[] { V(-0.7f, -0.05f, -1.65f), V(0.7f, -0.05f, -1.65f), V(0.7f, 0f, -1.62f), V(-0.7f, 0f, -1.62f), V(-0.7f, 2.4f, 1.5f), V(0.7f, 2.4f, 1.5f), V(0.7f, 3f, 1.4f), V(-0.7f, 3f, 1.4f) });
    }

    // ------------------------------------------------------------------ walls

    /// <summary>Wall slab with a rectangular or round-arched hole (hw half width, from y0 to y1; arch adds a half circle on top).</summary>
    private static void Slab(PartMesh m, BMat mat, float x0, float x1, float h, float t, float hw, float y0, float y1, bool arch, BMat reveal)
    {
        if (hw <= 0f) { m.Box(mat, x0, 0, -t, x1, h, t, "d"); m.Solid(x0, 0, -t, x1, h, t); return; }
        m.Box(mat, x0, 0, -t, -hw, h, t, "dru"); m.Box(mat, hw, 0, -t, x1, h, t, "dlu");
        m.Solid(x0, 0, -t, -hw, h, t); m.Solid(hw, 0, -t, x1, h, t);
        m.Quad(mat, V(x0, h, -t), V(x1, h, -t), V(x1, h, t), V(x0, h, t), Vector3.up);
        if (y0 > 0f) { m.Box(mat, -hw, 0, -t, hw, y0, t, "dlru"); m.Quad(reveal, V(-hw, y0, -t), V(hw, y0, -t), V(hw, y0, t), V(-hw, y0, t), Vector3.up); m.Solid(-hw, 0, -t, hw, y0, t); }
        m.Quad(reveal, V(-hw, y0, -t), V(-hw, y1, -t), V(-hw, y1, t), V(-hw, y0, t), Vector3.right);
        m.Quad(reveal, V(hw, y0, -t), V(hw, y1, -t), V(hw, y1, t), V(hw, y0, t), Vector3.left);
        float top = y1 + (arch ? hw : 0f);
        m.Solid(-hw, arch ? y1 + hw * 0.8f : y1, -t, hw, h, t);
        if (!arch)
        {
            m.Box(mat, -hw, y1, -t, hw, h, t, "dlru");
            m.Quad(reveal, V(-hw, y1, -t), V(hw, y1, -t), V(hw, y1, t), V(-hw, y1, t), Vector3.down);
            return;
        }
        const int seg = 12;
        for (int i = 0; i < seg; i++)
        {
            float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
            float xa = -Mathf.Cos(a0) * hw, ya = y1 + Mathf.Sin(a0) * hw, xb = -Mathf.Cos(a1) * hw, yb = y1 + Mathf.Sin(a1) * hw;
            m.Quad(mat, V(xa, ya, t), V(xa, h, t), V(xb, h, t), V(xb, yb, t), Vector3.forward);
            m.Quad(mat, V(xa, ya, -t), V(xa, h, -t), V(xb, h, -t), V(xb, yb, -t), Vector3.back);
            m.Quad(reveal, V(xa, ya, -t), V(xa, ya, t), V(xb, yb, t), V(xb, yb, -t), V(Mathf.Cos(a0), -Mathf.Sin(a0), 0), V(Mathf.Cos(a0), -Mathf.Sin(a0), 0), V(Mathf.Cos(a1), -Mathf.Sin(a1), 0), V(Mathf.Cos(a1), -Mathf.Sin(a1), 0));
        }
    }

    public const float DoorHalf = 0.55f, DoorTop = 2.15f;

    private static void Wall(PartMesh m, string id, int kit, int tier, int corner)
    {
        float t = T, x0 = -1.5f - ((corner & 1) != 0 ? t - 0.004f : 0f), x1 = 1.5f + ((corner & 2) != 0 ? t - 0.004f : 0f);
        bool door = id == "wall_door", win = id == "wall_window", arch = id == "wall_arch";
        if (tier == 0) { PalmWall(m, id, x0, x1); return; }
        var w = WallM(kit, tier); var trim = TrimM(kit, tier); var wood = WoodM(kit);
        bool round = kit == 1;
        float hw = door ? DoorHalf : win ? 0.45f : arch ? 1.05f : 0f, y0 = win ? 1f : 0f, y1 = door ? DoorTop : win ? (round ? 1.75f : 2.1f) : arch ? 1.55f : 0f;
        bool curve = arch || (win && round);
        Slab(m, w, x0, x1, 3f, t, hw, y0, y1, curve, arch || win ? trim : w);
        // base course: a little thicker, darker and rougher where the rain splashes
        var foot = tier == 1 ? BMat.MudBrick : tier == 3 && kit == 1 ? BMat.Limestone : tier == 3 ? BMat.Stone : w == BMat.Stone ? BMat.Limestone : BMat.Stone;
        float p = 0.035f;
        foreach (var s in new[] { 1f, -1f })
        {
            float za = s > 0 ? t : -t - p, zb = s > 0 ? t + p : -t; string hide = "d" + (s > 0 ? "b" : "f");
            if (door || arch) { m.Box(foot, x0, 0, za, -hw, 0.42f, zb, hide + "l"); m.Box(foot, hw, 0, za, x1, 0.42f, zb, hide + "r"); }
            else m.Box(foot, x0, 0, za, x1, 0.42f, zb, hide + "lr");
        }
        if (kit == 1 && tier == 3)
        {   // whitewashed panel above the brick base (the brick shows at the edges)
            float z = t + 0.012f;
            if (hw <= 0f) foreach (var s in new[] { 1f, -1f }) m.Box(BMat.White, x0, 0.42f, s > 0 ? t : -z, x1, 2.74f, s > 0 ? z : -t, "lr" + (s > 0 ? "b" : "f"));
        }
        m.Detail = true;
        if (kit == 0 && !arch)
        {   // Najdi triangle vents in the outer face and a white band under the roof line
            float vy = 2.55f;
            if (!door && !win) for (int i = -1; i <= 1; i++) Triangle(m, i * 0.75f, vy, 0.13f, t + 0.006f, BMat.WoodDark, trim);
            else for (int i = -1; i <= 1; i += 2) Triangle(m, i * 1.05f, vy, 0.13f, t + 0.006f, BMat.WoodDark, trim);
        }
        if (kit == 1) m.Box(trim, x0, 2.74f, t, x1, 2.84f, t + 0.05f, "b");
        if (door)
        {
            m.Box(wood, -hw, 0, -0.1f, -hw + 0.08f, y1, 0.1f, "dl"); m.Box(wood, hw - 0.08f, 0, -0.1f, hw, y1, 0.1f, "dr"); m.Box(wood, -hw, y1 - 0.08f, -0.1f, hw, y1, 0.1f, "u");
            m.Bevel(kit == 0 ? BMat.PalmTrunk : trim, V(0, y1, 0), V(hw * 2f + 0.5f, 0.17f, t * 2f + 0.07f), 0.02f);   // lintel
            m.Box(BMat.Limestone, -hw, 0, -t - 0.03f, hw, 0.035f, t + 0.06f, "d");
        }
        if (win)
        {
            if (kit == 0) { m.Bevel(BMat.PalmTrunk, V(0, y1, 0), V(1.3f, 0.13f, t * 2f + 0.06f), 0.02f); Lattice(m, wood, -hw, y0, hw, y1, 0.05f, 6, 7); Shutter(m, wood, -1, hw, y0, y1, t); Shutter(m, wood, 1, hw, y0, y1, t); }
            else { Lattice(m, wood, -hw, y0, hw, y1, 0.05f, 5, 5); Lattice(m, wood, -hw * 0.72f, y1, hw * 0.72f, y1 + hw * 0.66f, 0.05f, 3, 2); Shutter(m, wood, -1, hw, y0, y1, t); Shutter(m, wood, 1, hw, y0, y1, t); }
            m.Bevel(trim, V(0, y0 - 0.07f, t * 0.4f), V(hw * 2f + 0.24f, 0.07f, t * 1.2f + 0.16f), 0.015f);
        }
        if (arch) for (int s = -1; s <= 1; s += 2) m.Bevel(trim, V(s * (hw + 0.09f), y1 - 0.12f, 0), V(0.24f, 0.13f, t * 2f + 0.09f), 0.02f);   // springers
    }

    private static void Triangle(PartMesh m, float x, float y, float s, float z, BMat dark, BMat frame)
    {
        m.Tri(frame, V(x - s * 1.35f, y - s * 0.28f, z - 0.003f), V(x, y + s * 2.1f, z - 0.003f), V(x + s * 1.35f, y - s * 0.28f, z - 0.003f), Vector3.forward);
        m.Tri(dark, V(x - s, y, z), V(x, y + s * 1.6f, z), V(x + s, y, z), Vector3.forward);
    }

    private static void Lattice(PartMesh m, BMat mat, float x0, float y0, float x1, float y1, float r, int nx, int ny)
    {
        r *= 0.4f;
        for (int i = 0; i <= nx; i++) { float x = Mathf.Lerp(x0 + r, x1 - r, i / (float)nx); m.Box(mat, x - r, y0, -r, x + r, y1, r, "ud"); }
        for (int i = 0; i <= ny; i++) { float y = Mathf.Lerp(y0 + r, y1 - r, i / (float)ny); m.Box(mat, x0, y - r, -r * 0.8f, x1, y + r, r * 0.8f, "lr"); }
    }

    private static void Shutter(PartMesh m, BMat mat, int side, float hw, float y0, float y1, float t)
    {   // folded open against the wall
        float a = side * (hw + 0.03f), b = side * (hw * 1.9f + 0.03f), x0 = Mathf.Min(a, b), x1 = Mathf.Max(a, b);
        m.Bevel(mat, V((x0 + x1) * 0.5f, y0 + 0.02f, t + 0.03f), V(x1 - x0, y1 - y0 - 0.04f, 0.04f), 0.01f);
        for (int i = 0; i < 2; i++) m.Bevel(mat, V((x0 + x1) * 0.5f, Mathf.Lerp(y0, y1, 0.12f + i * 0.45f), t + 0.055f), V((x1 - x0) * 0.68f, (y1 - y0) * 0.33f, 0.02f), 0.008f);
    }

    private static void PalmWall(PartMesh m, string id, float x0, float x1)
    {
        bool door = id == "wall_door", win = id == "wall_window", arch = id == "wall_arch";
        float hw = door ? DoorHalf : win ? 0.45f : arch ? 1.05f : 0f, lo = win ? 1f : 0f, hi = door ? DoorTop : win ? 2f : arch ? 2.5f : 0f;
        System.Action<float, float, float, float> Panel = (a, b, c, d) =>
        {
            if (b - a < 0.05f || d - c < 0.05f) return;
            m.Box(BMat.PalmMat, a, c, -0.035f, b, d, 0.035f);
            m.Solid(a, c, -0.1f, b, d, 0.1f);
        };
        if (hw <= 0f) Panel(x0, x1, 0.06f, 2.95f);
        else { Panel(x0, -hw, 0.06f, 2.95f); Panel(hw, x1, 0.06f, 2.95f); Panel(-hw, hw, 0.06f, lo); Panel(-hw, hw, hi, 2.95f); }
        for (int i = -1; i <= 1; i += 2)
        {
            m.Rod(BMat.PalmTrunk, V(i * 1.42f, 0, 0), V(i * 1.42f, 3f, 0), 0.1f, 7, false);
            if (hw > 0f) m.Rod(BMat.PalmTrunk, V(i * hw, 0, 0), V(i * hw, hi, 0), 0.06f, 6, false);
        }
        m.Rod(BMat.PalmTrunk, V(-1.5f, 2.92f, 0), V(1.5f, 2.92f, 0), 0.08f, 7);
        if (hw > 0f) m.Rod(BMat.PalmTrunk, V(-hw - 0.15f, hi, 0), V(hw + 0.15f, hi, 0), 0.06f, 6);
        m.Detail = true;
        foreach (float y in new[] { 0.75f, 1.5f, 2.25f })
            for (int s = -1; s <= 1; s += 2)
            {
                if (hw <= 0f || y < lo || y > hi) m.Rod(BMat.Reed, V(-1.45f, y, s * 0.055f), V(1.45f, y, s * 0.055f), 0.025f, 5, false);
                else { m.Rod(BMat.Reed, V(-1.45f, y, s * 0.055f), V(-hw, y, s * 0.055f), 0.025f, 5, false); m.Rod(BMat.Reed, V(hw, y, s * 0.055f), V(1.45f, y, s * 0.055f), 0.025f, 5, false); }
            }
        if (hw <= 0f || win) for (int i = 0; i < 9; i++) { float x = -1.2f + i * 0.3f; if (win && Mathf.Abs(x) < hw + 0.05f) continue; m.Rod(BMat.Reed, V(x, 0.05f, 0.045f), V(x + 0.03f, 2.88f, 0.045f), 0.018f, 4, false); }
        if (win) Lattice(m, BMat.Reed, -hw, lo, hw, hi, 0.05f, 5, 5);
    }

    private static void Parapet(PartMesh m, int kit, int tier, int corner)
    {
        float t = T * 0.8f, x0 = -1.5f - ((corner & 1) != 0 ? t - 0.004f : 0f), x1 = 1.5f + ((corner & 2) != 0 ? t - 0.004f : 0f);
        m.Solid(x0, 0, -t, x1, 0.9f, t);
        if (tier == 0)
        {
            m.Box(BMat.PalmMat, x0, 0, -0.03f, x1, 0.8f, 0.03f);
            for (int i = -1; i <= 1; i++) m.Rod(BMat.PalmTrunk, V(i * 1.4f, 0, 0), V(i * 1.4f, 0.9f, 0), 0.06f, 6);
            m.Rod(BMat.Reed, V(-1.5f, 0.8f, 0), V(1.5f, 0.8f, 0), 0.04f, 6);
            return;
        }
        var w = WallM(kit, tier); var trim = TrimM(kit, tier);
        float h = kit == 0 ? 0.55f : 0.8f;
        m.Box(kit == 1 && tier == 3 ? BMat.White : w, x0, -0.02f, -t, x1, h, t, "d");
        if (kit == 0)
        {   // stepped triangles (shuraf), three to a module; white tips
            for (int i = -1; i <= 1; i++)
            {
                float y = h;
                for (int s = 0; s < 3; s++) { float hw = 0.34f - s * 0.12f; m.Box(s == 2 ? trim : w, i - hw, y, -t * 0.8f, i + hw, y + 0.15f, t * 0.8f, "d"); y += 0.15f; }
            }
            m.Detail = true;
            m.Rod(BMat.PalmTrunk, V(0.5f, 0.12f, 0), V(0.5f, 0.02f, 0.6f), 0.055f, 6);   // water spout (mizrab)
        }
        else
        {
            m.Box(trim, x0, h, -t - 0.04f, x1, h + 0.08f, t + 0.04f);
            m.Detail = true;
            for (int i = 0; i < 6; i++) { float x = -1.25f + i * 0.5f; Diamond(m, tier == 3 ? BMat.RedBrick : trim, x, h * 0.5f, 0.13f, t + 0.02f); }
        }
    }

    private static void Diamond(PartMesh m, BMat mat, float x, float y, float s, float z)
    {
        m.Quad(mat, V(x - s, y, z), V(x, y + s, z), V(x + s, y, z), V(x, y - s, z), Vector3.forward);
        Vector3[] c = { V(x - s, y, z), V(x, y + s, z), V(x + s, y, z), V(x, y - s, z) };
        for (int i = 0; i < 4; i++) { Vector3 a = c[i], b = c[(i + 1) % 4], n = (a + b) * 0.5f - V(x, y, z); m.Quad(mat, a, b, b - V(0, 0, 0.02f), a - V(0, 0, 0.02f), n); }
    }

    private static void Gable(PartMesh m, int kit, int tier)
    {
        var w = tier == 0 ? BMat.PalmMat : kit == 1 && tier == 3 ? BMat.White : WallM(kit, tier); float t = tier == 0 ? 0.04f : T * 0.9f, h = 1.47f;
        for (int s = -1; s <= 1; s += 2) m.Tri(w, V(-1.5f, 0, s * t), V(1.5f, 0, s * t), V(1.5f, h, s * t), V(0, 0, s));
        m.Quad(w, V(-1.5f, 0, -t), V(1.5f, h, -t), V(1.5f, h, t), V(-1.5f, 0, t), V(-1, 2, 0));
        m.Quad(w, V(1.5f, 0, -t), V(1.5f, h, -t), V(1.5f, h, t), V(1.5f, 0, t), Vector3.right);
        m.SolidHull(new[] { V(-1.5f, 0, -t), V(1.5f, 0, -t), V(1.5f, h, -t), V(-1.45f, 0.02f, -t), V(-1.5f, 0, t), V(1.5f, 0, t), V(1.5f, h, t), V(-1.45f, 0.02f, t) });
    }

    // ------------------------------------------------------------------ roofs

    private static void Floor(PartMesh m, int kit, int tier, int free)
    {
        var top = tier == 0 ? BMat.Thatch : tier == 1 ? BMat.Mud : tier == 2 ? BMat.Limestone : BMat.RedBrick;
        var under = tier == 0 ? BMat.PalmMat : tier <= 1 ? BMat.PalmMat : kit == 0 ? BMat.PalmMat : BMat.Wood;
        string inner = ((free & 1) == 0 ? "f" : "") + ((free & 2) == 0 ? "r" : "") + ((free & 4) == 0 ? "b" : "") + ((free & 8) == 0 ? "l" : "");
        m.Box(top, -1.5f, -0.1f, -1.5f, 1.5f, 0.02f, 1.5f, "d" + inner);
        m.Quad(under, V(-1.5f, -0.1f, -1.5f), V(1.5f, -0.1f, -1.5f), V(1.5f, -0.1f, 1.5f), V(-1.5f, -0.1f, 1.5f), Vector3.down);
        m.Solid(-1.5f, -0.12f, -1.5f, 1.5f, 0.02f, 1.5f);
        // trunks under it along x; their round ends show outside where the edge is free
        float r = tier <= 1 || kit == 0 ? 0.085f : 0.06f, l = (free & 8) != 0 ? 1.95f : 1.5f, rr = (free & 2) != 0 ? 1.95f : 1.5f;
        var beam = tier <= 1 || kit == 0 ? BMat.PalmTrunk : BMat.Wood;
        for (int i = 0; i < 5; i++)
        {
            float z = -1.2f + i * 0.6f;
            if (beam == BMat.PalmTrunk) m.Rod(beam, V(-l, -0.18f, z), V(rr, -0.18f, z), r, 7);
            else m.Box(beam, -Mathf.Min(l, 1.7f), -0.25f, z - r, Mathf.Min(rr, 1.7f), -0.1f, z + r, "u");
        }
        if (tier == 0) { m.Detail = true; for (int e = 0; e < 4; e++) if ((free & (1 << e)) != 0) { m.At(Vector3.zero, e * 90f); Fringe(m, 1.5f, 0f, 1.5f); } m.Home(); }
    }

    private static void Fringe(PartMesh m, float half, float y, float z)
    {   // ragged frond ends hanging over the edge
        for (int i = 0; i < 12; i++)
        {
            float x = Mathf.Lerp(-half, half, (i + 0.5f) / 12f), w = half / 12f * 1.15f, len = 0.22f + 0.09f * ((i * 7) % 4);
            m.Quad(BMat.Thatch, V(x - w, y + 0.015f, z - 0.03f), V(x + w, y + 0.015f, z - 0.03f), V(x + w * 0.5f, y - len, z + 0.16f), V(x - w * 0.5f, y - len, z + 0.16f), V(0, 0.3f, 1));
            m.Quad(BMat.Thatch, V(x - w, y + 0.01f, z - 0.03f), V(x + w, y + 0.01f, z - 0.03f), V(x + w * 0.5f, y - len, z + 0.155f), V(x - w * 0.5f, y - len, z + 0.155f), V(0, -0.3f, -1));
        }
    }

    private static void Vault(PartMesh m, int kit, int tier)
    {
        var o = tier == 0 ? BMat.Thatch : tier == 1 ? BMat.Mud : kit == 1 ? BMat.White : tier == 2 ? BMat.Limestone : BMat.RedBrick;
        var i0 = tier == 0 ? BMat.Reed : tier == 1 ? BMat.MudBrick : tier == 2 ? BMat.Stone : BMat.RedBrick;
        const int n = 14; float ro = 1.62f, ri = 1.42f, hs = 0.8f;
        for (int i = 0; i < n; i++)
        {
            float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
            Vector3 d0 = V(-Mathf.Cos(a0), Mathf.Sin(a0), 0), d1 = V(-Mathf.Cos(a1), Mathf.Sin(a1), 0);
            System.Func<Vector3, float, float, Vector3> P = (d, r, z) => V(d.x * r, d.y * r * hs, z);
            m.Quad(o, P(d0, ro, -1.5f), P(d1, ro, -1.5f), P(d1, ro, 1.5f), P(d0, ro, 1.5f), d0, d1, d1, d0);
            m.Quad(i0, P(d0, ri, -1.5f), P(d1, ri, -1.5f), P(d1, ri, 1.5f), P(d0, ri, 1.5f), -d0, -d1, -d1, -d0);
            for (int s = -1; s <= 1; s += 2) m.Quad(i0, P(d0, ri, s * 1.5f), P(d1, ri, s * 1.5f), P(d1, ro, s * 1.5f), P(d0, ro, s * 1.5f), V(0, 0, s));
            if (i % 2 == 0)
            {
                float am = Mathf.PI * (i + 2) / n; Vector3 d2 = V(-Mathf.Cos(am), Mathf.Sin(am), 0);
                m.SolidHull(new[] { P(d0, ri, -1.5f), P(d2, ri, -1.5f), P(d2, ro, -1.5f), P(d0, ro, -1.5f), P(d0, ri, 1.5f), P(d2, ri, 1.5f), P(d2, ro, 1.5f), P(d0, ro, 1.5f) });
            }
        }
        m.Detail = true;
        if (tier == 0) for (int k = 0; k < 4; k++) for (int i = 0; i < 7; i++) { float a0 = Mathf.PI * i / 7, a1 = Mathf.PI * (i + 1) / 7, z = -1.3f + k * 0.87f; m.Rod(BMat.PalmTrunk, V(-Mathf.Cos(a0) * 1.39f, Mathf.Sin(a0) * 1.39f * hs, z), V(-Mathf.Cos(a1) * 1.39f, Mathf.Sin(a1) * 1.39f * hs, z), 0.045f, 5, false); }
    }

    private static void Dome(PartMesh m, int kit, int tier)
    {
        var o = tier == 0 ? BMat.Thatch : tier == 1 ? BMat.Mud : kit == 1 || tier == 3 ? BMat.White : BMat.Limestone;
        var inner = tier == 0 ? BMat.Reed : tier == 1 ? BMat.MudBrick : BMat.White;
        // square drum, then the dome
        m.Box(o, -1.6f, -0.02f, -1.6f, 1.6f, 0.16f, 1.6f, "d");
        const int n = 16, k = 6; float r = 1.46f, y0 = 0.16f, h = 1.3f;
        var rh = new List<float>(); var ri = new List<float>();
        for (int i = 0; i <= k; i++) { float a = Mathf.PI * 0.5f * i / k; rh.Add(i == k ? 0f : Mathf.Cos(a) * r); rh.Add(Mathf.Sin(a) * h); }
        m.Lathe(o, V(0, y0, 0), Vector3.up, n, false, rh.ToArray());
        for (int i = 0; i < k; i++)
            for (int j = 0; j < n; j++)
            {   // inside
                float a0 = Mathf.PI * 0.5f * i / k, a1 = Mathf.PI * 0.5f * (i + 1) / k, b0 = j * Mathf.PI * 2f / n, b1 = (j + 1) * Mathf.PI * 2f / n;
                System.Func<float, float, Vector3> P = (a, b) => V(Mathf.Cos(a) * Mathf.Cos(b) * (r - 0.1f), Mathf.Sin(a) * (h - 0.1f), Mathf.Cos(a) * Mathf.Sin(b) * (r - 0.1f));
                Vector3 p00 = P(a0, b0), p01 = P(a0, b1), p10 = P(a1, b0), p11 = P(a1, b1);
                if (i == k - 1) m.Tri(inner, p00, p01, p10, -(p00 + p01 + p10)); else m.Quad(inner, p00, p01, p11, p10, -p00, -p01, -p11, -p10);
            }
        m.Quad(inner, V(-1.5f, 0f, -1.5f), V(1.5f, 0f, -1.5f), V(1.02f, 0.02f, -1.02f), V(-1.02f, 0.02f, -1.02f), Vector3.down);
        for (int e = 1; e < 4; e++) { m.At(Vector3.zero, e * 90f); m.Quad(inner, V(-1.5f, 0f, -1.5f), V(1.5f, 0f, -1.5f), V(1.02f, 0.02f, -1.02f), V(-1.02f, 0.02f, -1.02f), Vector3.down); }
        m.Home();
        m.Solid(-1.55f, 0f, -1.55f, 1.55f, 0.16f, 1.55f); m.Solid(-1.2f, 0.16f, -1.2f, 1.2f, 0.8f, 1.2f); m.Solid(-0.75f, 0.8f, -0.75f, 0.75f, 1.35f, 0.75f);
        m.Detail = true;
        m.Lathe(tier == 0 ? BMat.Reed : BMat.Brass, V(0, y0 + h - 0.03f, 0), Vector3.up, 8, false, 0.05f, 0f, 0.09f, 0.08f, 0.03f, 0.16f, 0.06f, 0.22f, 0f, 0.36f);
    }

    private static void Slope(PartMesh m, int kit, int tier, int free)
    {   // rises 1.5 m towards +x, a little overhang at the low end
        var o = tier == 0 ? BMat.Thatch : BMat.Tile; var under = tier <= 1 ? BMat.PalmMat : BMat.Wood;
        Vector3 up = V(-0.5f, 1f, 0f).normalized; float th = 0.1f;
        Vector3 a = V(-1.8f, -0.15f, 0), b = V(1.5f, 1.5f, 0); Vector3 lift = up * th;
        float zf = (free & 1) != 0 ? 1.68f : 1.5f, zb = (free & 4) != 0 ? -1.68f : -1.5f;
        System.Func<Vector3, float, Vector3> Z = (p, q) => V(p.x, p.y, q);
        m.Quad(under, Z(a, zb), Z(b, zb), Z(b, zf), Z(a, zf), -up);
        m.Quad(o, Z(a, zb) + lift, Z(b, zb) + lift, Z(b, zf) + lift, Z(a, zf) + lift, up);
        m.Quad(o, Z(a, zb), Z(a, zf), Z(a, zf) + lift, Z(a, zb) + lift, V(-1, -0.4f, 0));
        m.Quad(o, Z(b, zb), Z(b, zf), Z(b, zf) + lift, Z(b, zb) + lift, Vector3.right);
        m.Quad(o, Z(a, zf), Z(b, zf), Z(b, zf) + lift, Z(a, zf) + lift, Vector3.forward);
        m.Quad(o, Z(a, zb), Z(b, zb), Z(b, zb) + lift, Z(a, zb) + lift, Vector3.back);
        m.SolidHull(new[] { Z(a, -1.5f), Z(b, -1.5f), Z(b, -1.5f) + lift, Z(a, -1.5f) + lift, Z(a, 1.5f), Z(b, 1.5f), Z(b, 1.5f) + lift, Z(a, 1.5f) + lift });
        for (int i = 0; i < 4; i++) { float z = -1.2f + i * 0.8f; m.Rod(tier <= 1 ? BMat.PalmTrunk : BMat.Wood, V(-1.7f, -0.18f, z), V(1.48f, 1.41f, z), 0.06f, 6, true); }
        m.Detail = true;
        if (tier > 0)
        {   // rolls of the barrel tiles
            int n = 12; for (int i = 0; i < n; i++) { float z = Mathf.Lerp(zb + 0.1f, zf - 0.1f, i / (n - 1f)); m.Rod(BMat.Tile, Z(a, z) + lift, Z(b, z) + lift, 0.06f, 6, true); }
        }
        else for (int r = 0; r < 3; r++)
        {
            Vector3 c = Vector3.Lerp(a, b, r / 3f) + lift;
            m.At(V(c.x + 0.05f, c.y + 0.03f, 0), -90f); Fringe(m, 1.5f, 0f, 0f); m.Home();
        }
    }

    // ------------------------------------------------------------------ yard

    private static void Fence(PartMesh m, int kit, int tier, float rise)
    {   // sheared to the slope: posts stay upright, rails follow the ground
        float k = rise / 3f;
        System.Func<float, float> Y = q => q * k;
        m.SolidHull(new[] { V(-1.5f, Y(-1.5f) - 0.4f, -0.09f), V(1.5f, Y(1.5f) - 0.4f, -0.09f), V(1.5f, Y(1.5f) + 1.25f, -0.09f), V(-1.5f, Y(-1.5f) + 1.25f, -0.09f), V(-1.5f, Y(-1.5f) - 0.4f, 0.09f), V(1.5f, Y(1.5f) - 0.4f, 0.09f), V(1.5f, Y(1.5f) + 1.25f, 0.09f), V(-1.5f, Y(-1.5f) + 1.25f, 0.09f) });
        if (tier == 0)
        {
            for (int i = -1; i <= 1; i++) m.Rod(BMat.PalmTrunk, V(i * 1.45f, Y(i * 1.45f) - 0.4f, 0), V(i * 1.45f, Y(i * 1.45f) + 1.25f, 0), 0.07f, 7);
            foreach (float h in new[] { 0.35f, 0.95f }) m.Rod(BMat.Reed, V(-1.5f, Y(-1.5f) + h, 0.05f), V(1.5f, Y(1.5f) + h, 0.05f), 0.03f, 5, false);
            for (int i = 0; i < 20; i++)
            {
                float x = -1.42f + i * 0.149f, top = 1.15f + 0.07f * ((i * 5) % 4), w = 0.055f, lean = ((i * 3) % 5 - 2) * 0.012f, y = Y(x);
                m.Quad(BMat.PalmMat, V(x - w, y - 0.1f, 0.012f), V(x + w, y - 0.1f, 0.012f), V(x + w * 0.6f + lean, y + top, 0.02f), V(x - w * 0.6f + lean, y + top, 0.02f), Vector3.forward);
                m.Quad(BMat.PalmMat, V(x - w, y - 0.1f, 0.008f), V(x + w, y - 0.1f, 0.008f), V(x + w * 0.6f + lean, y + top, 0.014f), V(x - w * 0.6f + lean, y + top, 0.014f), Vector3.back);
            }
            return;
        }
        var w0 = WallM(kit, tier); var cap = tier == 1 ? BMat.Mud : tier == 2 ? BMat.Limestone : BMat.White; float t = 0.1f;
        System.Action<BMat, float, float, float> Run = (mat, h0, h1, tt) =>
        {
            Vector3 a = V(-1.5f, Y(-1.5f) + h0, 0), b = V(1.5f, Y(1.5f) + h0, 0), c = V(1.5f, Y(1.5f) + h1, 0), d = V(-1.5f, Y(-1.5f) + h1, 0), z = V(0, 0, tt);
            m.Quad(mat, a + z, b + z, c + z, d + z, Vector3.forward); m.Quad(mat, a - z, b - z, c - z, d - z, Vector3.back);
            m.Quad(mat, d - z, c - z, c + z, d + z, V(-k, 1, 0)); m.Quad(mat, a - z, a + z, d + z, d - z, Vector3.left); m.Quad(mat, b - z, b + z, c + z, c - z, Vector3.right);
        };
        Run(w0, -0.4f, 1f, t); Run(cap, 1f, 1.09f, t + 0.04f);
        m.Bevel(w0, V(-1.5f, Y(-1.5f) - 0.4f, 0), V(0.34f, 1.6f, 0.34f), 0.025f); m.Bevel(cap, V(-1.5f, Y(-1.5f) + 1.2f, 0), V(0.42f, 0.1f, 0.42f), 0.02f);
    }

    private static void Gate(PartMesh m, int kit, int tier, float rise)
    {
        float k = rise / 3f;
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * 1.34f, y = x * k;
            if (tier == 0) m.Rod(BMat.PalmTrunk, V(x, y - 0.4f, 0), V(x, y + 1.7f, 0), 0.12f, 8);
            else
            {
                m.Bevel(WallM(kit, tier), V(x, y - 0.4f, 0), V(0.36f, 2f, 0.36f), 0.03f);
                m.Bevel(BMat.Limestone, V(x, y + 1.6f, 0), V(0.46f, 0.12f, 0.46f), 0.025f);
            }
            m.Solid(x - 0.17f, y - 0.4f, -0.17f, x + 0.17f, y + 1.6f, 0.17f);
        }
    }

    /// <summary>The moving leaf of a door or gate, hinged at x = 0 and closing towards +x (Buildings turns it).</summary>
    public static PartMesh Leaf(PartDef d, int kit, int tier)
    {
        long key = (1L << 60) | ((long)d.index << 32) | (long)(uint)(tier << 1) | (long)kit;
        if (cache.TryGetValue(key, out var pm)) return pm;
        var m = new PartMesh(); var wood = tier == 0 ? BMat.Wood : WoodM(kit);
        if (d.use == "gate")
        {
            float w = 1.15f;
            for (int i = 0; i < 2; i++) m.Bevel(wood, V(w * 0.5f, 0.2f + i * 0.85f, 0), V(w, 0.1f, 0.06f), 0.012f);
            for (int i = 0; i < 7; i++) m.Bevel(wood, V(0.06f + i * (w - 0.12f) / 6f, 0.1f, 0.035f), V(0.11f, 1.2f + (kit == 1 ? 0.1f * Mathf.Sin(i / 6f * Mathf.PI) : 0f), 0.025f), 0.01f);
            m.At(V(w * 0.5f, 0.72f, -0.02f), Quaternion.Euler(0, 0, 37f)); m.Bevel(wood, V(0, -0.05f, 0), V(1.3f, 0.09f, 0.04f), 0.01f); m.Home();
        }
        else
        {
            float w = DoorHalf * 2f - 0.16f, h = DoorTop - 0.1f;
            m.Bevel(wood, V(w * 0.5f, 0.02f, 0), V(w, h - 0.02f, 0.05f), 0.01f);
            for (int s = -1; s <= 1; s += 2)
            {
                if (kit == 0)
                {   // Najdi door: three cross rails, painted triangles between them
                    for (int i = 0; i < 3; i++) m.Bevel(BMat.PalmTrunk, V(w * 0.5f, 0.25f + i * 0.75f, s * 0.035f), V(w - 0.04f, 0.13f, 0.03f), 0.01f);
                    for (int r = 0; r < 2; r++) for (int i = 0; i < 4; i++)
                    {
                        float x = w * (i + 0.5f) / 4f, y = 0.52f + r * 0.75f, z = s * 0.028f;
                        m.Tri(i % 2 == 0 ? BMat.White : BMat.ClothRed, V(x - 0.085f, y, z), V(x + 0.085f, y, z), V(x, y + 0.26f, z), V(0, 0, s));
                    }
                }
                else for (int r = 0; r < 3; r++) for (int i = 0; i < 2; i++) m.Bevel(wood, V(w * (0.27f + i * 0.46f), 0.14f + r * 0.64f, s * 0.03f), V(w * 0.36f, 0.54f, 0.025f), 0.012f);
                m.Lathe(BMat.Brass, V(w - 0.09f, 1.02f, s * 0.05f), V(0, 0, s), 8, true, 0.045f, 0f, 0.05f, 0.012f, 0.02f, 0.05f);
            }
        }
        cache[key] = m;
        return m;
    }

    private static void Tower(PartMesh m, string id, int kit, float leg)
    {
        const int n = 16; float r0, r1, h;
        if (id == "tower_base") { r0 = 1.5f; r1 = 1.3f; h = 3f; } else if (id == "tower_mid") { r0 = 1.3f; r1 = 1.1f; h = 2.4f; } else { r0 = 1.1f; r1 = 0.55f; h = 2.05f; }
        var b = kit == 0 ? BMat.Mud : BMat.White; float low = id == "tower_base" ? -Mathf.Max(0.3f, leg) : 0f;
        m.Lathe(b, Vector3.zero, Vector3.up, n, id == "tower_top", r0 + (low < 0f ? 0.05f : 0f), low, r0, 0f, r1, h);
        float c = r0 * 0.72f; m.Solid(-c, low, -c, c, h, c); m.At(Vector3.zero, 45f); m.Solid(-c, low, -c, c, h, c); m.Home();
        if (id == "tower_top")
        {
            m.Lathe(b, V(0, h, 0), Vector3.up, n, false, 0.55f, 0f, 0.42f, 0.28f, 0.2f, 0.46f, 0f, 0.55f);
            m.Rod(BMat.PalmTrunk, V(0, h + 0.4f, 0), V(0, h + 1f, 0), 0.03f, 5);
        }
        m.Detail = true;
        int rows = id == "tower_base" ? 2 : id == "tower_mid" ? 4 : 3; float y0 = id == "tower_base" ? 1.75f : 0.25f, dy = 0.5f;
        for (int r = 0; r < rows; r++)
        {
            float y = y0 + r * dy; if (y > h - 0.25f) break;
            float rad = Mathf.Lerp(r0, r1, y / h); int holes = 12;
            m.Lathe(kit == 0 ? BMat.White : BMat.RedBrick, V(0, y - 0.13f, 0), Vector3.up, n, false, rad + 0.012f, 0f, rad + 0.06f, 0.03f, rad + 0.055f, 0.06f, rad - 0.01f, 0.075f);
            for (int i = 0; i < holes; i++)
            {
                float a = (i + (r % 2) * 0.5f) * 360f / holes;
                m.At(Quaternion.Euler(0, a, 0) * V(0, 0, rad * 0.985f) + V(0, y, 0), a);
                m.Lathe(BMat.WoodDark, V(0, 0.08f, 0.012f), Vector3.forward, 8, true, 0.075f, 0f, 0.075f, 0.016f);
                if (i % 2 == 0) m.Rod(BMat.PalmTrunk, V(0, -0.02f, 0), V(0, -0.02f, 0.28f), 0.018f, 5);
            }
            m.Home();
        }
        if (id == "tower_base")
        {
            m.Box(BMat.WoodDark, -0.35f, 0f, r0 - 0.12f, 0.35f, 1.3f, r0 + 0.03f, "db");
            m.Bevel(BMat.PalmTrunk, V(0, 1.3f, r0 - 0.06f), V(0.95f, 0.13f, 0.24f), 0.02f);
        }
    }
}
