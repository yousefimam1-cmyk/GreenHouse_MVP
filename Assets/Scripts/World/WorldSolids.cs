using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What looks solid is solid: every box, drum, cone and dome of a merged world mesh that stands between knee and head height and is
/// not inside one of the place's own colliders gets a box as well (barrels, posts, rocks, troughs, benches, carts, columns...).
/// Free stay: leaves and crops, hanging cloth, ramps, decks and other floors, what hangs over the head, the step before a door and the roads.
/// Finished models that bring no collider get one from their size (PlaceModel). Boxes only: a phone does not feel them.
/// </summary>
public static class WorldSolids
{
    public const float Knee = 0.5f, Head = 1.75f, Wide = 0.25f, Grown = 0.2f;
    /// <summary>Boxes added since the map was built (tests, log).</summary>
    public static int Added;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => Added = 0;

    private static readonly Dictionary<Material, bool> soft = new Dictionary<Material, bool>(), cloth = new Dictionary<Material, bool>();
    private static void Look(Material m, out bool leaf, out bool hung)
    {
        leaf = hung = false; if (m == null) return; if (soft.TryGetValue(m, out leaf)) { hung = cloth[m]; return; }
        var k = LookLibrary.Classify(m); if (k.HasValue) { var l = k.Value; leaf = l == LookMat.Grass || l == LookMat.Tilled || (l >= LookMat.LeavesAcacia && l <= LookMat.GrassDry); hung = l == LookMat.Linen; }
        soft[m] = leaf; cloth[m] = hung;
    }

    /// <summary>Add the missing boxes to cols. ground: height at a local point; doors: x, direction (degrees), z; free: must stay open (a road), may be null.</summary>
    public static int Fill(WorldMesh m, List<WorldCollider> cols, System.Func<Vector3, float> ground, List<Vector3> doors = null, System.Func<Vector3, bool> free = null)
    {
        soft.Clear(); cloth.Clear(); var found = new List<KeyValuePair<float, WorldCollider>>();
        foreach (var s in m.Shapes)
        {
            WorldCollider c; float g = 0f, up = 0f; if (ground != null) { g = up = ground(s.at); float a = Mathf.Max(s.x, s.z); if (a > 0.6f) for (int i = 0; i < 4; i++) { float q = ground(s.at + new Vector3(i == 0 ? a : i == 1 ? -a : 0f, 0f, i == 2 ? a : i == 3 ? -a : 0f)); g = Mathf.Min(g, q); up = Mathf.Max(up, q); } }
            if (!Box(s, g, Mathf.Min(up, g + 3f), out c)) continue;
            found.Add(new KeyValuePair<float, WorldCollider>(-c.size.x * c.size.z * Mathf.Min(c.size.y, 2f), c));
        }
        found.Sort((a, b) => a.Key.CompareTo(b.Key)); int n = 0;
        foreach (var f in found)
        {
            var c = f.Value; if (Covered(c, cols) || (doors != null && AtDoor(c, doors)) || (free != null && Any(c, free))) continue;
            cols.Add(c); n++;
        }
        Added += n; return n;
    }

    /// <summary>The upright box round the part of a shape at body height. False when nothing of it stops anybody.</summary>
    public static bool Box(WorldMesh.Shape s, float ground, float high, out WorldCollider c)
    {
        c = new WorldCollider(); bool leaf, hung; Look(s.m, out leaf, out hung); if (leaf) return false;
        float lo = ground + Knee, hi = high + Head, reach = Mathf.Max(s.x, s.z) + s.h; if (s.at.y - reach > hi || s.at.y + reach < lo) return false;
        float thin = Mathf.Min(Mathf.Max(s.x, s.X), Mathf.Max(s.z, s.Z)) * 2f; if (hung && Mathf.Min(thin, s.h) < 0.05f) return false;   // laundry, flags, awnings
        Vector3 up = s.rot * Vector3.up, side = s.rot * Vector3.right, face = s.rot * Vector3.forward;
        // a board that lies at a slant is a ramp, a roof or a deck; a level one low down is a floor to step on
        float flat = s.h <= Mathf.Min(s.x, s.z) * 2f ? up.y : s.x <= s.z ? side.y : face.y, thick = Mathf.Min(s.h, thin); flat = Mathf.Abs(flat);
        float wide = s.h <= Mathf.Min(s.x, s.z) * 2f ? Mathf.Min(s.x, s.z) * 2f : Mathf.Min(s.h, Mathf.Max(s.x, s.z) * 2f), low = s.at.y; for (int i = 0; i < 4; i++) low = Mathf.Min(low, (s.at + s.rot * new Vector3((i % 2 == 0 ? -1f : 1f) * s.x, 0f, (i < 2 ? -1f : 1f) * s.z)).y);
        if (thick < 0.45f && wide > 0.6f && flat > 0.7f && flat < 0.9986f && (low < ground + 0.25f || s.x * s.z * s.h > 0.8f)) return false;
        if (s.x * s.z > 40f && s.h < 1.3f && flat > 0.99f) return false;                          // platforms and quays carry their own
        Vector3 f = Mathf.Abs(up.y) > 0.9f ? face : Mathf.Abs(side.y) < Mathf.Abs(face.y) ? Vector3.Cross(side, Vector3.up) : face; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
        Vector3 r = Vector3.Cross(Vector3.up, f); bool straight = up.y > 0.985f && s.X >= s.x * 0.8f && s.Z >= s.z * 0.8f && s.X <= s.x * 1.05f && s.Z <= s.z * 1.05f;
        var p = new Vector3[8]; for (int i = 0; i < 8; i++) { bool top = i > 3; p[i] = s.at + s.rot * new Vector3((i % 2 == 0 ? -1f : 1f) * (top ? s.X : s.x), top ? s.h : 0f, (i / 2 % 2 == 0 ? -1f : 1f) * (top ? s.Z : s.z)); }
        float bottom = straight ? float.MinValue : ground - 0.3f, roof = straight ? float.MaxValue : high + 2f, x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
        if (!straight) bottom = ground + 0.25f;
        System.Action<Vector3> take = q => { float a = Vector3.Dot(q, r), b = Vector3.Dot(q, f); x0 = Mathf.Min(x0, a); x1 = Mathf.Max(x1, a); z0 = Mathf.Min(z0, b); z1 = Mathf.Max(z1, b); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y); };
        for (int i = 0; i < 8; i++)
        {
            if (p[i].y >= bottom && p[i].y <= roof) take(p[i]);
            for (int b = 1; b < 8; b <<= 1) { int j = i ^ b; if (j < i) continue; foreach (float y in new[] { bottom, roof }) if ((p[i].y - y) * (p[j].y - y) < 0f) take(Vector3.Lerp(p[i], p[j], (y - p[i].y) / (p[j].y - p[i].y))); }
        }
        if (x1 < x0 || y1 < lo || y0 > hi) return false;
        float w = x1 - x0, d = z1 - z0, h = y1 - y0; if (Mathf.Max(w, d) < Wide && (Mathf.Max(w, d) < 0.03f || y0 > ground + 0.7f || y1 < ground + 1f)) return false;   // a post counts, a handle does not
        bool rail = h < 0.1f && Mathf.Min(w, d) < 0.16f; if (rail && (Mathf.Max(w, d) < 0.9f || h < 0.035f || y0 > ground + 1.4f)) return false;   // a handle, a rope; a rail of a fence stops you
        if (!straight || rail) { h += Mathf.Max(0f, y0 - ground); y0 = Mathf.Min(y0, ground); }            // down to the ground: no gap to slip under
        c = new WorldCollider(r * ((x0 + x1) * 0.5f) + f * ((z0 + z1) * 0.5f) + Vector3.up * (y0 + h * 0.5f), new Vector3(Mathf.Max(0.12f, w), h, Mathf.Max(0.12f, d)), Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
        return true;
    }

    /// <summary>Middle, corners and edges of the box all lie in (or within a hand of) one that is there.</summary>
    private static bool Covered(WorldCollider c, List<WorldCollider> cols)
    {
        float lo = c.center.y - c.size.y * 0.5f, hi = Mathf.Min(c.center.y + c.size.y * 0.5f, lo + 1.4f); var q = Quaternion.Euler(0f, c.yaw, 0f);
        for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
        {
            Vector3 p = c.center + q * new Vector3(x * c.size.x * 0.5f, 0f, z * c.size.z * 0.5f); bool inside = false;
            foreach (var o in cols)
            {
                if (o.center.y + o.size.y * 0.5f < Mathf.Min(hi, lo + 0.6f) || o.center.y - o.size.y * 0.5f > hi) continue; float dx = p.x - o.center.x, dz = p.z - o.center.z, far = o.size.x + o.size.z; if (Mathf.Abs(dx) > far || Mathf.Abs(dz) > far) continue;
                Vector3 l = Quaternion.Euler(0f, -o.yaw, 0f) * new Vector3(dx, 0f, dz); if (Mathf.Abs(l.x) <= o.size.x * 0.5f + Grown && Mathf.Abs(l.z) <= o.size.z * 0.5f + Grown) { inside = true; break; }
            }
            if (!inside) return false;
        }
        return true;
    }

    private static bool AtDoor(WorldCollider c, List<Vector3> doors)
    {
        foreach (var d in doors)
        {
            if (Mathf.Abs(d.x - c.center.x) + Mathf.Abs(d.z - c.center.z) > 4f + c.size.x + c.size.z) continue; var f = Quaternion.Euler(0f, d.y, 0f);
            for (int i = -1; i <= 1; i++) for (int k = 0; k < 4; k++) if (Inside(c, new Vector3(d.x, 0f, d.z) + f * new Vector3(i * 0.45f, 0f, 0.3f + k * 0.4f), 0.1f)) return true;
        }
        return false;
    }
    public static bool Inside(WorldCollider c, Vector3 p, float room) { Vector3 l = Quaternion.Euler(0f, -c.yaw, 0f) * new Vector3(p.x - c.center.x, 0f, p.z - c.center.z); return Mathf.Abs(l.x) < c.size.x * 0.5f + room && Mathf.Abs(l.z) < c.size.z * 0.5f + room; }
    private static bool Any(WorldCollider c, System.Func<Vector3, bool> free)
    {
        var q = Quaternion.Euler(0f, c.yaw, 0f); int nx = Mathf.Clamp(Mathf.CeilToInt(c.size.x / 2f), 1, 20), nz = Mathf.Clamp(Mathf.CeilToInt(c.size.z / 2f), 1, 20);
        for (int x = 0; x <= nx; x++) for (int z = 0; z <= nz; z++) if (free(c.center + q * new Vector3((x / (float)nx - 0.5f) * c.size.x, 0f, (z / (float)nz - 0.5f) * c.size.z))) return true;
        return false;
    }

    // ------------------------------------------------------------------ boxes that follow the model itself (leaning and many-stemmed trunks, tents)
    public static readonly System.Func<Material, bool> Wood = m => m != null && (m.name.StartsWith("Bark") || m.name.StartsWith("Palm"));
    private static readonly Dictionary<int, List<Rect>> shapes = new Dictionary<int, List<Rect>>();

    /// <summary>Boxes on root round everything of its nearest meshes (of the wanted materials, null: all) between knee and head. False when no mesh can be read.</summary>
    public static bool Shape(GameObject root, System.Func<Material, bool> wanted = null)
    {
        const float cell = 0.2f; float low = wanted != null ? 0.25f : 0.5f, high = wanted != null ? 2.1f : 1.6f;   // limbs lean over ground that slopes
        Vector3 k = root.transform.lossyScale; float sy = Mathf.Max(0.1f, k.y), c = cell / Mathf.Max(0.1f, k.x);
        var filters = root.GetComponentsInChildren<MeshFilter>(true); int key = 0;
        foreach (var f in filters) if (f.sharedMesh != null && Nearest(f.name)) { key = f.sharedMesh.GetInstanceID(); break; }
        if (key == 0) return false;
        List<Rect> rects;
        if (!shapes.TryGetValue(key, out rects))
        {
            var cells = new HashSet<long>();
            foreach (var f in filters)
            {
                var m = f.sharedMesh; var r = f.GetComponent<MeshRenderer>(); if (m == null || r == null || !m.isReadable || !Nearest(f.name)) continue;
                var v = m.vertices; var mx = root.transform.worldToLocalMatrix * f.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) v[i] = mx.MultiplyPoint3x4(v[i]);
                var mats = r.sharedMaterials;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    if (wanted != null && (s >= mats.Length || !wanted(mats[s]))) continue;
                    var t = m.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], d = v[t[i + 2]];
                        if (Mathf.Max(a.y, Mathf.Max(b.y, d.y)) * sy < low || Mathf.Min(a.y, Mathf.Min(b.y, d.y)) * sy > high) continue;
                        int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((b - a).magnitude, Mathf.Max((d - a).magnitude, (d - b).magnitude)) / (c * 0.6f)), 1, 120);
                        for (int p = 0; p <= n; p++) for (int q = 0; q <= n - p; q++)
                        {
                            Vector3 at = a + (b - a) * (p / (float)n) + (d - a) * (q / (float)n); if (at.y * sy < low || at.y * sy > high) continue;
                            cells.Add(((long)Mathf.FloorToInt(at.x / c) << 32) ^ (uint)Mathf.FloorToInt(at.z / c));
                        }
                    }
                }
            }
            rects = shapes[key] = Join(cells, c);
        }
        if (rects.Count == 0) return false;
        float h = 1.8f / sy;
        foreach (var q in rects) { var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(q.x + q.width * 0.5f, h * 0.5f, q.y + q.height * 0.5f); box.size = new Vector3(q.width, h, q.height); }
        root.layer = DesertProps.PropLayer; Added += rects.Count; return true;
    }
    private static bool Nearest(string name) { int i = name.LastIndexOf("_LOD", System.StringComparison.Ordinal); return i < 0 || name.EndsWith("_LOD0"); }

    /// <summary>Filled cells as few rectangles: a row as far as it goes, then as many equal rows as follow.</summary>
    public static List<Rect> Join(HashSet<long> cells, float size)
    {
        var list = new List<Rect>(); var left = new HashSet<long>(cells); var order = new List<long>(cells);
        order.Sort((a, b) => { int z = ((int)(uint)a).CompareTo((int)(uint)b); return z != 0 ? z : ((int)(a >> 32)).CompareTo((int)(b >> 32)); });
        foreach (var first in order)
        {
            if (!left.Contains(first)) continue; int x = (int)(first >> 32), z = (int)(uint)first, w = 0, d = 1;
            while (left.Contains(((long)(x + w) << 32) ^ (uint)z)) w++;
            for (bool full = true; full; )
            {
                for (int i = 0; i < w && full; i++) full = left.Contains(((long)(x + i) << 32) ^ (uint)(z + d));
                if (full) d++;
            }
            for (int i = 0; i < w; i++) for (int j = 0; j < d; j++) left.Remove(((long)(x + i) << 32) ^ (uint)(z + j));
            list.Add(new Rect(x * size, z * size, w * size, d * size));
        }
        return list;
    }

    // x0, z0, x1, z1, height in the model's own metres, read off its shape between knee and head (robot scenario solid_dump)
    private static readonly Dictionary<string, float[]> models = new Dictionary<string, float[]>
    {
        { "Delta/DeltaHouse_Brick", new[] { -3.8f, -3.8f, 3.8f, 3.9f, 8f } },
        { "Delta/DeltaHouse_Wash", new[] { -3.4f, -2.4f, 3.4f, 2.4f, 5f, -5.6f, -0.2f, -3.6f, 1.5f, 1.4f, 2.2f, 2.6f, 3f, 3.2f, 1.4f, -3.2f, 4.2f, -2.8f, 4.6f, 2.4f, -0.2f, 4.2f, 0.2f, 4.6f, 2.4f } },
        { "Delta/PigeonTower", new[] { -1.8f, -1.8f, 1.8f, 1.8f, 10f } },
        { "NajdKit/NajdTower", new[] { -1.8f, -0.9f, 1.8f, 0.9f, 9f, -0.9f, -1.8f, 0.9f, 1.8f, 9f, -1.4f, -1.4f, 1.4f, 1.4f, 9f } },
        { "Props/Stall", new[] { -1.6f, -0.8f, 1.6f, 0.8f, 1.1f, 1.6f, -0.4f, 2.2f, 0.2f, 1.2f, -1.6f, 0.75f, -1.4f, 1f, 2.6f, 1.4f, 0.75f, 1.6f, 1f, 2.6f } },
        // the back, both sides and the flaps beside the way in
        { "Props/Tent", new[] { -2.8f, -1.9f, 2.8f, -1f, 1.6f, -2.8f, -1f, -2.5f, 1.6f, 1.7f, 2.5f, -1f, 2.8f, 1.6f, 1.7f, -2.8f, 1.1f, -1f, 1.8f, 1.7f, 1f, 1.1f, 2.8f, 1.8f, 1.7f } },
        { "Props/WaterJar", new[] { -0.32f, -0.32f, 0.32f, 0.32f, 1f } },
        { "Props/Lantern", new float[0] }, { "Props/ShopShelf", new float[0] }, { "Props/Pallet", new float[0] }, { "Props/Coop", new float[0] }, { "Props/WashLine", new float[0] }, { "Props/Feeder", new float[0] }, { "Props/Bale", new float[0] }, { "Props/Cart", new float[0] }, { "Props/FuelPump", new float[0] }, { "Props/WaterTrough", new float[0] },   // out of reach; the place has the box
        { "Well/Well", new[] { -1.15f, -0.85f, 1.15f, 0.85f, 1f, -0.75f, -1.2f, 0.75f, 1.2f, 1f, -1.6f, -0.2f, 1.6f, 0.2f, 2.4f } },
        { "Greenhouse/Greenhouse", new[] { -3.2f, -3.2f, -2.8f, -2.8f, 1.6f, -1.4f, -3.2f, -1.2f, -2.8f, 1.6f, 1f, -3.2f, 1.2f, -2.8f, 1.6f, 2.6f, -3.2f, 3f, -2.8f, 1.6f } },
    };

    /// <summary>The boxes of a finished model under its root. shift: where the model's origin went. False when it has no entry.</summary>
    public static bool Fit(Transform root, string name, Vector3 shift)
    {
        float[] f; if (!models.TryGetValue(name, out f)) return false;
        if ((name == "Props/Tent" || name == "Props/Stall") && Shape(root.gameObject)) return true;   // poles, ropes and flaps as drawn
        for (int i = 0; i + 4 < f.Length; i += 5) Put(root, shift + new Vector3((f[i] + f[i + 2]) * 0.5f, f[i + 4] * 0.5f, (f[i + 1] + f[i + 3]) * 0.5f), new Vector3(f[i + 2] - f[i], f[i + 4], f[i + 3] - f[i + 1]));
        return true;
    }
    private static void Put(Transform root, Vector3 at, Vector3 size) { var g = new GameObject("Collider") { layer = DesertProps.PropLayer }; g.transform.SetParent(root, false); g.transform.localPosition = at; g.AddComponent<BoxCollider>().size = size; Added++; }

    /// <summary>A finished model without a collider of its own: its boxes from the table, a trunk for trees, else its size. The Najd houses have theirs from the place.</summary>
    public static void Dress(GameObject go, string name, Bounds b)
    {
        if (go == null || go.GetComponentInChildren<Collider>() != null || name.StartsWith("NajdHouse/") || Fit(go.transform, name, new Vector3(-b.center.x, 0f, -b.center.z))) return;
        if (name.StartsWith("DatePalm") || name.StartsWith("Trees/")) { float r = name.Contains("Banana") ? 0.35f : 0.6f; Put(go.transform, new Vector3(0f, 1.5f, 0f), new Vector3(r, 3f, r)); return; }
        if (b.size.y >= Knee) Put(go.transform, new Vector3(0f, b.center.y, 0f), b.size);
    }
}
