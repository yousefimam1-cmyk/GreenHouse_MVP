using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The buildings and props of the 4 x 4 km map's places (DESIGN_NAJD.md / DESIGN_DELTA.md), written into one WorldMesh per
/// place at real scale (door 2.1 m, storey 3.2 m) with the look library's textured materials. Local frame: +z faces the
/// access road, +x to the right, metres, y = 0 on the levelled yard. Lamps are collected in Lamps for WorldLamps.
/// </summary>
public static partial class WorldPlaces
{
    public class Ctx
    {
        public bool roadside; public WorldMesh m; public List<WorldCollider> cols; public System.Random rnd; public bool delta; public float r;
        public readonly List<Vector3> lamps = new List<Vector3>();
        /// <summary>House doors: x, z, direction out of the house (degrees in y).</summary>
        public List<Vector3> doors = new List<Vector3>();
        /// <summary>Doors of homes only (no mosque, shop or shed): same form as doors.</summary>
        public List<Vector3> homes = new List<Vector3>();
        public float R => (float)rnd.NextDouble();
        public System.Func<Vector3, float> ground = p => 0f;
        /// <summary>Finished models to stand here; null = only generated shapes (tests of the shapes, base sites).</summary>
        public List<PlaceModel> models;
        /// <summary>Use a finished model at a spot. False when it is not in the build: then the shape is generated.</summary>
        public bool Model(string id, float x, float z, float yaw, float size = 0f, float y = 0f, Color tint = default)
        {
            if (models == null || !PlaceModel.Has(id)) return false;
            models.Add(new PlaceModel { id = id, x = x, y = y, z = z, yaw = yaw, size = size, tint = tint });
            return true;
        }
    }

    // ------------------------------------------------------------------ materials

    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => mats.Clear();

    /// <summary>A look material dyed so that its average becomes the wanted colour.</summary>
    public static Material Dye(LookMat m, float r, float g, float b, float smooth = -1f)
    {
        string k = m + "|" + r + "|" + g + "|" + b + "|" + smooth;
        if (mats.TryGetValue(k, out var v) && v != null) return v;
        var a = LookLibrary.AverageColor(m);
        return mats[k] = LookLibrary.Tinted(m, new Color(Mathf.Min(1.6f, r / a.r), Mathf.Min(1.6f, g / a.g), Mathf.Min(1.6f, b / a.b)), smooth);
    }
    public static Material Mud => Dye(LookMat.BuildMud, 0.71f, 0.54f, 0.37f);
    public static Material MudOld => Dye(LookMat.BuildMud, 0.6f, 0.44f, 0.31f);
    public static Material Gypsum => Dye(LookMat.BuildPlaster, 0.88f, 0.85f, 0.78f);
    public static Material Lime => Dye(LookMat.BuildPlaster, 0.86f, 0.86f, 0.82f);
    public static Material Limestone => Dye(LookMat.Rock, 0.78f, 0.68f, 0.54f);
    public static Material Stone => Dye(LookMat.Rock, 0.6f, 0.52f, 0.43f);
    public static Material Brick => Dye(LookMat.BuildBrick, 0.56f, 0.28f, 0.2f);
    public static Material BrickOld => Dye(LookMat.BuildBrick, 0.46f, 0.23f, 0.17f);
    public static Material BrickRaw => Dye(LookMat.BuildBrick, 0.5f, 0.42f, 0.33f);
    public static Material Concrete => LookLibrary.Tinted(LookMat.Concrete, Color.white);
    public static Material Sheet => LookLibrary.Tinted(LookMat.Corrugated, Color.white);
    public static Material SheetCream => Dye(LookMat.Corrugated, 0.8f, 0.75f, 0.62f);
    public static Material SheetRust => Dye(LookMat.Corrugated, 0.52f, 0.33f, 0.22f);
    public static Material SheetRed => Dye(LookMat.Corrugated, 0.55f, 0.2f, 0.15f);
    public static Material SheetBlue => Dye(LookMat.Corrugated, 0.22f, 0.4f, 0.6f);
    public static Material Steel => Dye(LookMat.Metal, 0.6f, 0.62f, 0.64f);
    public static Material SteelDark => Dye(LookMat.Metal, 0.25f, 0.26f, 0.28f);
    public static Material SteelGreen => Dye(LookMat.Metal, 0.18f, 0.42f, 0.36f);
    public static Material Wood => LookLibrary.Tinted(LookMat.Wood, Color.white);
    public static Material WoodPale => Dye(LookMat.Wood, 0.58f, 0.45f, 0.32f);
    public static Material Trunk => LookLibrary.Tinted(LookMat.PalmBark, Color.white);
    public static Material Mat => Dye(LookMat.Hessian, 0.62f, 0.52f, 0.34f);
    public static Material Sack => LookLibrary.Tinted(LookMat.Hessian, Color.white);
    public static Material Goat => Dye(LookMat.Wool, 0.13f, 0.11f, 0.1f);
    public static Material Cream => Dye(LookMat.Linen, 0.85f, 0.79f, 0.68f);
    public static Material Carpet => rug != null ? rug : (rug = Resources.Load<Material>("Models/Mazraa/Props/Materials/PH_rug")) != null ? rug : Dye(LookMat.Wool, 0.52f, 0.1f, 0.09f);   // woven stripes (WorldMesh gives it world UVs)
    private static Material rug;
    public static Material Cloth(int i) { switch (((i % 6) + 6) % 6) { case 0: return Dye(LookMat.Linen, 0.75f, 0.2f, 0.15f); case 1: return Dye(LookMat.Linen, 0.16f, 0.42f, 0.6f); case 2: return Dye(LookMat.Linen, 0.85f, 0.65f, 0.2f); case 3: return Dye(LookMat.Linen, 0.2f, 0.48f, 0.3f); case 4: return Cream; default: return Dye(LookMat.Linen, 0.5f, 0.2f, 0.42f); } }
    public static Material Door(int i) { switch (((i % 4) + 4) % 4) { case 0: return Dye(LookMat.Wood, 0.16f, 0.4f, 0.38f); case 1: return Dye(LookMat.Wood, 0.5f, 0.17f, 0.12f); case 2: return Dye(LookMat.Wood, 0.17f, 0.3f, 0.52f); default: return Dye(LookMat.Wood, 0.62f, 0.44f, 0.18f); } }
    public static Material Pastel(int i) { switch (((i % 4) + 4) % 4) { case 0: return Dye(LookMat.BuildPlaster, 0.82f, 0.72f, 0.5f); case 1: return Dye(LookMat.BuildPlaster, 0.46f, 0.68f, 0.65f); case 2: return Dye(LookMat.BuildPlaster, 0.8f, 0.52f, 0.4f); default: return Dye(LookMat.BuildPlaster, 0.85f, 0.82f, 0.72f); } }
    public static Material Gravel => LookLibrary.Tinted(LookMat.Gravel, Color.white);
    public static Material Yard(bool delta) => delta ? Dye(LookMat.Soil, 0.42f, 0.35f, 0.27f) : Dye(LookMat.Gravel, 0.7f, 0.59f, 0.44f);
    public static Material Asphalt => LookLibrary.Tinted(LookMat.Asphalt, Color.white, 0.12f);
    public static Material Hay => Dye(LookMat.Hessian, 0.76f, 0.62f, 0.32f);
    public static Material Dark => WorldMesh.Mat(new Color(0.07f, 0.065f, 0.06f), 0.05f);
    public static Material Glass => WorldMesh.Mat(new Color(0.16f, 0.22f, 0.26f), 0.85f);
    public static Material Rubber => WorldMesh.Mat(new Color(0.06f, 0.06f, 0.065f), 0.2f);
    public static Material Paint(float r, float g, float b, float s = 0.35f) => WorldMesh.Mat(new Color(r, g, b), s);
    public static Material Glow(float r, float g, float b) => global::Build.Mat(new Color(r, g, b), 0.3f, 0f, new Color(r, g, b) * 1.6f);

    // ------------------------------------------------------------------ parts

    private static Quaternion Y(float yaw) => Quaternion.Euler(0f, yaw, 0f);
    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    public static void Box(Ctx c, float x, float y, float z, float w, float h, float d, Material mat, float yaw = 0f) => c.m.Box(V(x, y, z), V(w, h, d), Y(yaw), mat);
    public static void Solid(Ctx c, float x, float z, float w, float h, float d, float yaw = 0f, float y = 0f) => c.cols.Add(new WorldCollider(V(x, y + h * 0.5f, z), V(w, h, d), yaw));
    private static void Cyl(Ctx c, float x, float y, float z, float r, float h, Material mat, int n = 10) => c.m.Cylinder(V(x, y, z), r, h, n, Quaternion.identity, mat);

    /// <summary>Box whose walls lean in (mud walls, towers): inset = how much each side comes in at the top.</summary>
    public static void Taper(WorldMesh m, Vector3 b, float w, float d, float h, float inset, Quaternion q, Material mat)
    {
        float x = w * 0.5f, z = d * 0.5f, X = x - inset, Z = z - inset;
        Vector3[] lo = { V(-x, 0, -z), V(x, 0, -z), V(x, 0, z), V(-x, 0, z) }, hi = { V(-X, h, -Z), V(X, h, -Z), V(X, h, Z), V(-X, h, Z) };
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; m.AddQuad(mat, b + q * lo[i], b + q * hi[i], b + q * hi[j], b + q * lo[j]); }
        m.AddQuad(mat, b + q * hi[0], b + q * hi[3], b + q * hi[2], b + q * hi[1]);
        m.Note(b, q, x, z, X, Z, h, mat);
    }

    /// <summary>Gable roof of a material with an overhang, ridge along local z.</summary>
    public static void Roof(WorldMesh m, Vector3 b, float w, float d, float h, Quaternion q, Material mat, Material gable)
    {
        float x = w * 0.5f, z = d * 0.5f; const float t = 0.12f;
        Vector3 L0 = b + q * V(-x, 0, -z), L1 = b + q * V(-x, 0, z), R0 = b + q * V(x, 0, -z), R1 = b + q * V(x, 0, z), T0 = b + q * V(0, h, -z), T1 = b + q * V(0, h, z), up = Vector3.up * t;
        m.AddQuad(mat, L1 + up, T1 + up, T0 + up, L0 + up); m.AddQuad(mat, R0 + up, T0 + up, T1 + up, R1 + up);
        m.AddQuad(mat, L0, T0, T1, L1); m.AddQuad(mat, R1, T1, T0, R0);                      // underside
        m.AddQuad(mat, L0, L0 + up, T0 + up, T0); m.AddQuad(mat, T0, T0 + up, R0 + up, R0);   // edges
        m.AddQuad(mat, R1, R1 + up, T1 + up, T1); m.AddQuad(mat, T1, T1 + up, L1 + up, L1);
        m.AddQuad(mat, L1, L1 + up, L0 + up, L0); m.AddQuad(mat, R0, R0 + up, R1 + up, R1);
        if (gable == null) return;
        Vector3 i = q * V(0, 0, 0.45f);
        m.AddTri(gable, L0 + i, T0 + i, R0 + i); m.AddTri(gable, R1 - i, T1 - i, L1 - i);
    }

    private static void Window(Ctx c, Vector3 o, Quaternion q, float u, float v, float d, float w, float h, Material frame, Material pane, bool bars = false)
    {
        Vector3 p = o + q * V(u, v, d);
        // house windows come from the building kit; sheds and shops keep their steel frames
        Vector3 k = p + q * V(0, 0, 0.035f);   // proud of the wall face, never in its plane
        if (bars && BuildingKit.Put(c.m, ((int)Mathf.Abs(p.x * 3f + p.z) % 5) == 0 ? "delta_window_shut" : ((int)Mathf.Abs(o.x + o.z) % 2) == 0 ? "delta_window" : "delta_window2", k, q, w / 1f, h / 1.25f)) return;
        if (!bars && frame == Gypsum && BuildingKit.Put(c.m, "najd_window", k, q, w / 0.6f, h / 0.75f)) return;
        c.m.Box(p + q * V(0, 0, 0.0f), V(w, h, 0.06f), q, pane);
        c.m.Box(p + q * V(0, -0.1f, 0.05f), V(w + 0.24f, 0.1f, 0.2f), q, frame); c.m.Box(p + q * V(0, h, 0.04f), V(w + 0.24f, 0.12f, 0.12f), q, frame);
        foreach (float s in new[] { -1f, 1f }) c.m.Box(p + q * V(s * (w * 0.5f + 0.06f), 0, 0.03f), V(0.12f, h, 0.1f), q, frame);
        c.m.Box(p + q * V(0, 0, 0.03f), V(0.05f, h, 0.05f), q, frame);
        if (bars) c.m.Box(p + q * V(0, h * 0.5f, 0.03f), V(w, 0.05f, 0.05f), q, frame);
    }

    private static void DoorAt(Ctx c, Vector3 o, Quaternion q, float u, float d, float w, float h, Material leaf, Material frame)
    {
        Vector3 p = o + q * V(u, 0, d); Vector3 face = q * Vector3.forward; c.doors.Add(new Vector3(p.x, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, p.z));
        if (BuildingKit.Put(c.m, !c.delta ? "najd_door" : ((int)Mathf.Abs(p.x + p.z) % 2) == 0 ? "delta_door" : "delta_door2", p, q, w / (c.delta ? 1.1f : 1.2f), h / (c.delta ? 2.15f : 2.1f))) return;
        c.m.Box(p, V(w, h, 0.09f), q, leaf);
        c.m.Box(p + q * V(0, h, 0.02f), V(w + 0.36f, 0.18f, 0.16f), q, frame);
        foreach (float s in new[] { -1f, 1f }) c.m.Box(p + q * V(s * (w * 0.5f + 0.09f), 0, 0.02f), V(0.18f, h, 0.14f), q, frame);
        for (int i = 0; i < 3; i++) c.m.Box(p + q * V(0, 0.25f + i * h * 0.3f, 0.05f), V(w * 0.86f, 0.06f, 0.05f), q, frame);
        c.m.Box(p + q * V(w * 0.32f, 1f, 0.07f), V(0.08f, 0.12f, 0.05f), q, SteelDark);
        c.m.Box(p + q * V(0, 0, 0.35f), V(w + 0.5f, 0.1f, 0.6f), q, Stone);
    }

    /// <summary>Najdi mud house: leaning plastered walls, stepped crenellations, triangle vents, white trim, painted door, roof spouts.</summary>
    public static void NajdHouse(Ctx c, float x, float z, float w, float d, float h, float yaw, int style = 0, bool door = true)
    {
        if (door && Houses.Place(c, false, x, z, w, d, h > 5f ? 2 : 1, yaw, style)) return;
        var q = Y(yaw); Vector3 o = V(x, 0, z); var wall = style % 3 == 2 ? MudOld : Mud;
        c.m.Box(o, V(w + 0.3f, 0.45f, d + 0.3f), q, Stone);
        Taper(c.m, o, w, d, h, 0.22f, q, wall);
        float W = w - 0.44f, D = d - 0.44f;
        foreach (float s in new[] { -1f, 1f })
        {
            c.m.Box(o + q * V(0, h, s * (D * 0.5f - 0.14f)), V(W, 0.55f, 0.28f), q, wall); c.m.Box(o + q * V(s * (W * 0.5f - 0.14f), h, 0), V(0.28f, 0.55f, D), q, wall);
            c.m.Box(o + q * V(0, h + 0.5f, s * (D * 0.5f - 0.14f)), V(W + 0.06f, 0.1f, 0.34f), q, Gypsum); c.m.Box(o + q * V(s * (W * 0.5f - 0.14f), h + 0.5f, 0), V(0.34f, 0.1f, D + 0.06f), q, Gypsum);
            foreach (float e in new[] { -1f, 1f }) { Vector3 k = o + q * V(s * (W * 0.5f - 0.3f), h + 0.6f, e * (D * 0.5f - 0.3f)); c.m.Box(k, V(0.75f, 0.4f, 0.75f), q, wall); c.m.Box(k + Vector3.up * 0.4f, V(0.45f, 0.35f, 0.45f), q, wall); c.m.Cone(k + Vector3.up * 0.75f, 0.2f, 0.35f, 4, Gypsum); }
        }
        for (float u = -W * 0.5f + 1.2f; u < W * 0.5f - 0.9f; u += 1.25f)
        {   // stepped teeth on the front, a row of triangle vents under them
            Vector3 k = o + q * V(u, h + 0.6f, D * 0.5f - 0.14f);
            c.m.Box(k, V(0.55f, 0.22f, 0.26f), q, wall); c.m.Box(k + Vector3.up * 0.22f, V(0.28f, 0.2f, 0.26f), q, Gypsum);
            Vector3 t = o + q * V(u, h - 0.75f, D * 0.5f + 0.055f);
            c.m.AddTri(Dark, t + q * V(0.2f, 0, 0), t + q * V(0, 0.36f, -0.01f), t + q * V(-0.2f, 0, 0));
        }
        c.m.Box(o + q * V(0, h - 0.98f, D * 0.5f + 0.02f), V(W * 0.96f, 0.08f, 0.08f), q, Gypsum);
        if (door) { DoorAt(c, o, q, style % 2 == 0 ? 0f : -w * 0.22f, d * 0.5f - 0.02f, 1.2f, 2.1f, Door(style), Gypsum); c.homes.Add(c.doors[c.doors.Count - 1]); }
        foreach (float u in new[] { w * 0.3f, style % 2 == 0 ? -w * 0.3f : w * 0.08f }) Window(c, o, q, u, h > 5f ? 1.3f : h * 0.45f, d * 0.5f - 0.08f, 0.6f, 0.75f, Gypsum, Dark);
        if (h > 5f) foreach (float u in new[] { -w * 0.28f, 0f, w * 0.28f }) Window(c, o, q, u, h - 2.6f, d * 0.5f - 0.17f, 0.65f, 0.9f, Gypsum, Dark);
        c.m.Grime(o, q, w, d, false);
        bool kit = BuildingKit.Put(c.m, "spout", o + q * V(-w * 0.31f, h - 0.12f, d * 0.5f - 0.1f), q);
        if (kit)
        {
            for (float u = -W * 0.5f + 0.7f; u < W * 0.5f - 0.5f; u += 0.85f) BuildingKit.Put(c.m, "beam", o + q * V(u, h - 0.42f, d * 0.5f - 0.09f), q);
            BuildingKit.Put(c.m, "spout", o + q * V(w * 0.5f - 0.1f, h - 0.12f, -d * 0.15f), q * Y(90f));
            if (style % 2 == 1) BuildingKit.Put(c.m, "tank", o + q * V(W * 0.18f, h, -D * 0.2f), q, 0.85f, 0.85f, 0.85f);
        }
        else for (float u = -w * 0.35f; u <= w * 0.36f; u += w * 0.35f) { c.m.Box(o + q * V(u, h - 0.3f, -d * 0.5f - 0.2f), V(0.14f, 0.12f, 0.9f), q, WoodPale); c.m.Box(o + q * V(w * 0.5f, h - 0.35f, u * d / w), V(0.8f, 0.12f, 0.12f), q, WoodPale); }
        Solid(c, x, z, w, h + 0.6f, d, yaw);
    }

    /// <summary>What the rain left of a mud house: broken walls and rubble.</summary>
    public static void Ruin(Ctx c, float x, float z, float w, float d, float yaw)
    {
        var q = Y(yaw); Vector3 o = V(x, 0, z);
        System.Action<float, float, float, float> wall = (ax, az, bx, bz) =>
        {
            Vector3 a = V(ax, 0, az), dir = V(bx - ax, 0, bz - az); float len = dir.magnitude; dir /= len; var wq = q * Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up));
            for (float s = 0.5f; s < len; s += 1f) { float hh = 0.6f + c.R * 2.3f; c.m.Box(o + q * (a + dir * s), V(1.02f, hh, 0.55f), wq, MudOld); }
        };
        bool model = c.Model("m:House/NR1", x, z, yaw, Mathf.Clamp(w / 9f, 0.86f, 1.12f));
        if (!model) { wall(-w / 2, -d / 2, w / 2, -d / 2); wall(-w / 2, -d / 2, -w / 2, d / 2); wall(w / 2, -d / 2, w / 2, d / 2); wall(-w / 2, d / 2, -0.8f, d / 2);
        for (int i = 0; i < 9; i++) c.m.Box(o + q * V((c.R - 0.5f) * w, -0.1f, (c.R - 0.5f) * d), V(0.4f + c.R * 0.7f, 0.25f + c.R * 0.3f, 0.4f + c.R * 0.5f), Y(c.R * 360f), MudOld);
        c.m.Box(o + q * V(0.4f, 0.1f, 0.3f), V(0.22f, 0.22f, d * 0.8f), q * Quaternion.Euler(9f, 24f, 0f), Trunk); }
        else
        {   // the model's own walls, rubble heaps and inner wall (ruin() in build_houses8.py), at its own size
            float k = Mathf.Clamp(w / 9f, 0.86f, 1.12f);
            System.Action<float, float, float, float, float> box = (bx, bz, sx, h, sz) => c.cols.Add(new WorldCollider(o + q * V(bx * k, h * 0.5f, bz * k), V(sx * k, h, sz * k), yaw));
            box(0f, -3.5f, 9f, 2f, 0.75f); box(4.2f, 0f, 0.75f, 2f, 7.6f); box(-4.2f, 0f, 0.75f, 2f, 7.6f); box(-2.65f, 3.5f, 3.7f, 1.6f, 0.75f); box(0.4f, -2.2f, 0.75f, 1.6f, 3.2f);
            box(2.6f, -2.2f, 2.4f, 0.35f, 2.4f); box(-2.4f, 1.6f, 2f, 0.35f, 2f); box(-2.6f, -2.6f, 2.2f, 0.35f, 2.2f);
            return;
        }
    }

    /// <summary>Delta house: concrete frame with brick infill, painted front, shutters, balcony, rebar waiting for the next floor, laundry.</summary>
    public static void DeltaHouse(Ctx c, float x, float z, float w, float d, int floors, float yaw, int style, bool painted)
    {
        if (Houses.Place(c, true, x, z, w, d, floors, yaw, style)) return;
        var q = Y(yaw); Vector3 o = V(x, 0, z); const float F = 3.2f; float h = floors * F;
        c.m.Box(o, V(w + 0.2f, 0.4f, d + 0.2f), q, Concrete);
        c.m.Box(o, V(w - 0.16f, h - 0.05f, d - 0.16f), q, Brick);   // under the roof slab, not in its plane
        if (painted) c.m.Box(o + q * V(0, 0.4f, d * 0.5f - 0.09f), V(w - 0.3f, h - 0.4f, 0.1f), q, Pastel(style));
        foreach (float sx in new[] { -1f, 0f, 1f }) foreach (float sz in new[] { -1f, 1f }) c.m.Box(o + q * V(sx * (w * 0.5f - 0.14f), 0, sz * (d * 0.5f - 0.14f)), V(0.3f, h, 0.3f), q, Concrete);
        for (int f = 1; f <= floors; f++) c.m.Box(o + q * V(0, f * F - 0.28f, 0), V(w + 0.14f, 0.28f, d + 0.14f), q, Concrete);
        DoorAt(c, o, q, -w * 0.24f, d * 0.5f + 0.02f, 1.1f, 2.15f, Door(style + 1), Concrete); c.homes.Add(c.doors[c.doors.Count - 1]);
        for (int f = 0; f < floors; f++)
            foreach (float u in f == 0 ? new[] { w * 0.24f } : new[] { -w * 0.26f, w * 0.26f })
            {
                Window(c, o, q, u, f * F + 1.05f, d * 0.5f - 0.02f, 1f, 1.25f, Door(style), Dark, true);
                if (BuildingKit.Get("delta_window") == null) foreach (float s in new[] { -1f, 1f }) c.m.Box(o + q * V(u + s * 0.82f, f * F + 1.05f, d * 0.5f + 0.06f), V(0.5f, 1.25f, 0.06f), q, Door(style));
                if (f == 1 && u < 0f && !BuildingKit.Put(c.m, "balcony", o + q * V(u, F + 0.04f, d * 0.5f - 0.02f), q)) { c.m.Box(o + q * V(u, F - 0.05f, d * 0.5f + 0.6f), V(2.2f, 0.14f, 1.2f), q, Concrete); for (float k = -1f; k <= 1.01f; k += 0.25f) c.m.Box(o + q * V(u + k, F + 0.08f, d * 0.5f + 1.15f), V(0.04f, 0.9f, 0.04f), q, SteelDark); c.m.Box(o + q * V(u, F + 0.95f, d * 0.5f + 1.15f), V(2.2f, 0.06f, 0.08f), q, SteelDark); c.m.Box(o + q * V(u + 0.3f, F + 0.2f, d * 0.5f + 1.22f), V(0.9f, 0.8f, 0.03f), q, Cloth(style)); }
            }
        for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2) for (int k = 0; k < 3; k++) c.m.Box(o + q * V(s * (w * 0.5f - 0.14f) + (k - 1) * 0.08f, h, e * (d * 0.5f - 0.14f)), V(0.025f, 0.9f + 0.15f * k, 0.025f), q * Quaternion.Euler(k * 4f, 0, s * 3f), SteelDark);
        foreach (float s in new[] { -1f, 1f }) { c.m.Box(o + q * V(0, h, s * (d * 0.5f - 0.1f)), V(w - 0.6f, 0.8f, 0.14f), q, Brick); c.m.Box(o + q * V(s * (w * 0.5f - 0.1f), h, 0), V(0.14f, 0.8f, d - 0.6f), q, Brick); }
        switch (style % 3)
        {
            case 0: for (int k = 0; k < 5; k++) c.m.Box(o + q * V(-w * 0.25f + k * 0.5f, h, -d * 0.2f), V(0.7f, 0.7f + c.R * 0.8f, 2f), q * Quaternion.Euler(0, c.R * 20f, 0), Hay); break;
            case 1: if (!BuildingKit.Put(c.m, "tank", o + q * V(w * 0.2f, h, -d * 0.2f), q)) c.m.Cylinder(o + q * V(w * 0.2f, h, -d * 0.2f), 0.7f, 1.5f, 10, Quaternion.identity, Sheet); break;
            default: foreach (float s in new[] { -1f, 1f }) c.m.Box(o + q * V(s * w * 0.3f, h, 0), V(0.07f, 1.9f, 0.07f), q, Wood); c.m.Box(o + q * V(0, h + 1.8f, 0), V(w * 0.6f, 0.02f, 0.02f), q, SteelDark); for (int k = 0; k < 5; k++) c.m.Box(o + q * V(-w * 0.24f + k * w * 0.12f, h + 1.05f, 0), V(0.55f, 0.75f, 0.03f), q, Cloth(k + style)); break;
        }
        c.m.Grime(o, q, w - 0.16f, d - 0.16f, true);
        BuildingKit.Put(c.m, "spout", o + q * V(w * 0.38f, h - 0.3f, d * 0.5f - 0.08f), q);
        if (style % 2 == 0) BuildingKit.Put(c.m, "ac", o + q * V(w * 0.5f - 0.08f, F - 0.95f, -d * 0.2f), q * Y(90f));
        if (floors == 1) BuildingKit.Put(c.m, "awning", o + q * V(w * 0.24f, 2.75f, d * 0.5f), q, 1.7f, 1f, 0.8f);
        Solid(c, x, z, w, h + 0.8f, d, yaw);
    }

    /// <summary>Industrial shed: plinth, sheet or block walls with posts, pitched roof with an overhang, sliding doors, windows, gutters, ridge vents, a sign board.</summary>
    public static void Shed(Ctx c, float x, float z, float w, float d, float h, float yaw, Material wall, Material roof, int doors, Material sign = null)
    {
        var q = Y(yaw); Vector3 o = V(x, 0, z);
        // the front 3 m are built round the door openings, so a door is a room you look into, not a black board
        float slot = w / Mathf.Max(1, doors), dw = Mathf.Min(4.2f, slot * 0.6f), dh = Mathf.Min(h - 0.8f, 4.2f), room = Mathf.Min(3f, d * 0.4f), front = d * 0.5f - room * 0.5f;
        if (doors < 1) { c.m.Box(o, V(w + 0.3f, 0.8f, d + 0.3f), q, Concrete); c.m.Box(o, V(w, h, d), q, wall); }
        else
        {
            c.m.Box(o + q * V(0, 0, -room * 0.5f - 0.08f), V(w + 0.3f, 0.8f, d - room + 0.14f), q, Concrete);   /* its front ends inside the wall behind the door */ c.m.Box(o + q * V(0, 0, -room * 0.5f), V(w, h, d - room), q, wall); c.m.Box(o + q * V(0, dh, front), V(w, h - dh, room), q, wall);
            for (int i = 0; i <= doors; i++)
            {
                float a = i == 0 ? -w * 0.5f : -w * 0.5f + slot * (i - 0.5f) + dw * 0.5f, b = i == doors ? w * 0.5f : -w * 0.5f + slot * (i + 0.5f) - dw * 0.5f; if (b - a < 0.05f) continue;
                c.m.Box(o + q * V((a + b) * 0.5f, 0, front), V(b - a, dh, room), q, wall); c.m.Box(o + q * V((a + b) * 0.5f, 0, front + 0.08f), V(b - a + 0.02f, 0.8f, room + 0.16f), q, Concrete); c.m.Box(o + q * V((a + b) * 0.5f, 0.8f, front + 0.01f), V(b - a + 0.015f, 0.5f, room + 0.01f), q, Grime(wall));
            }
        }
        bool bays = Houses.Bays(c, o, yaw, w, d, h, wall, doors, slot, dw);
        for (float u = -w * 0.5f; u <= w * 0.5f + 0.01f; u += Mathf.Max(3f, w / Mathf.Round(w / 5f))) foreach (float s in new[] { -1f, 1f }) if (!bays || s > 0f) c.m.Box(o + q * V(u, 0, s * (d * 0.5f + 0.06f)), V(0.24f, h, 0.2f), q, SteelDark);
        float pitch = Mathf.Min(3f, d * 0.2f);
        Roof(c.m, o + Vector3.up * h, d + 1f, w + 1.2f, pitch, q * Y(90f), roof, wall);
        foreach (float s in new[] { -1f, 1f }) { c.m.Box(o + q * V(0, h - 0.12f, s * (d * 0.5f + 0.52f)), V(w + 1.2f, 0.16f, 0.16f), q, Steel); c.m.Box(o + q * V(w * 0.5f - 0.2f, 0, s * (d * 0.5f + 0.25f)), V(0.12f, h, 0.12f), q, Steel); }
        for (float u = -w * 0.3f; u <= w * 0.31f; u += w * 0.3f) { c.m.Cylinder(o + q * V(u, h + pitch - 0.1f, 0), 0.35f, 0.7f, 8, Quaternion.identity, Steel); c.m.Cone(o + q * V(u, h + pitch + 0.65f, 0), 0.55f, 0.3f, 8, Steel); }
        for (int i = 0; i < doors; i++)
        {
            float u = -w * 0.5f + slot * (i + 0.5f);
            Interior(c, o, q, u, d * 0.5f - room, dw, dh, room, i);
            c.m.Box(o + q * V(u - dw * 0.62f, 0.05f, d * 0.5f + 0.14f), V(dw * 0.6f, dh, 0.09f), q, roof);   // the leaf, slid open along its rail
            for (int k = 0; k < 3; k++) c.m.Box(o + q * V(u - dw * 0.62f, 0.25f + k * (dh - 0.4f) * 0.5f, d * 0.5f + 0.2f), V(dw * 0.6f, 0.09f, 0.05f), q, SteelDark);
            c.m.Box(o + q * V(u - dw * 0.25f, dh, d * 0.5f + 0.16f), V(dw * 1.7f, 0.18f, 0.16f), q, SteelDark);
            c.m.Box(o + q * V(u, 0, d * 0.5f + 1.3f), V(dw + 1f, 0.06f, 2.6f), q, Concrete);
        }
        if (!bays) for (float v = -d * 0.5f + 2f; v < d * 0.5f - 1f; v += 3.4f) foreach (float s in new[] { -1f, 1f }) Window(c, o, q * Y(s * 90f), v * -s, h * 0.6f, w * 0.5f, 1.6f, 0.9f, SteelDark, Glass);
        if (sign != null) { c.m.Box(o + q * V(0, h - 1.15f, d * 0.5f + 0.2f), V(Mathf.Min(9f, w * 0.5f), 1f, 0.12f), q, sign); c.m.Box(o + q * V(0, h - 1.22f, d * 0.5f + 0.16f), V(Mathf.Min(9.3f, w * 0.52f), 1.14f, 0.1f), q, SteelDark); }
        c.m.Box(o + q * V(0, 0.8f, doors < 1 ? 0f : -room * 0.5f), V(w + 0.03f, 0.5f, d + 0.03f - (doors < 1 ? 0f : room)), q, Grime(wall)); WallKit(c, o, q, w, d, h); Foot(c, x, z, w, d, yaw);
        Solid(c, x, z, w + 0.3f, h + pitch, d + 0.3f, yaw);
        Lamp(c, o + q * V(sign != null ? Mathf.Min(9f, w * 0.5f) * 0.5f + 0.7f : 0f, h - 0.4f, d * 0.5f + 1f), q, false);   // beside the name board, not before it
    }

    /// <summary>Lamp: a post (or only a bracket) with a warm head; WorldLamps gives the nearest ones a real light at night.</summary>
    private static void Lamp(Ctx c, Vector3 head, Quaternion q, bool post)
    {
        c.lamps.Add(head + Vector3.down * 0.35f);
        bool ours = c.Model("m:Props/Lantern", head.x, head.z, q.eulerAngles.y, 0f, head.y - 0.34f);
        float top = ours ? head.y - 0.34f : head.y;   // the post carries the lantern, it does not run through it
        if (post)
        {
            Vector3 foot = V(head.x, 0, head.z);
            c.m.Cone(foot, 0.085f, top, 10, SteelDark, 0.05f); c.m.Cone(foot, 0.2f, 0.28f, 10, Concrete, 0.15f);
            foreach (float y in new[] { 0.5f, top - 0.16f }) c.m.Cylinder(foot + Vector3.up * y, 0.095f, 0.07f, 10, Quaternion.identity, SteelDark);
        }
        if (ours) { c.m.Box(head + Vector3.down * 0.27f, V(0.17f, 0.34f, 0.17f), q, Glow(1f, 0.78f, 0.45f)); return; }
        c.m.Box(head + Vector3.down * 0.12f, V(0.45f, 0.16f, 0.45f), q, Glow(1f, 0.78f, 0.45f)); c.m.Box(head + Vector3.up * 0.04f, V(0.6f, 0.06f, 0.6f), q, SteelDark);
    }
    public static void LampPost(Ctx c, float x, float z, float h = 4.5f) => Lamp(c, V(x, h, z), Quaternion.identity, true);

    public static void Minaret(Ctx c, float x, float z, float s, float h, bool round, Material mat, Material trim)
    {
        if (Houses.Put(c, round ? "MD1" : "MN1", x, z, 0f)) { Solid(c, x, z, s, h + 2f, s); c.lamps.Add(V(x, h + 1.2f, z)); return; }
        if (round) { c.m.Cone(V(x, 0, z), s * 0.5f, h, 12, mat, s * 0.36f); }
        else Taper(c.m, V(x, 0, z), s, s, h, s * 0.14f, Quaternion.identity, mat);
        for (int i = 1; i < 4; i++) if (round) c.m.Cylinder(V(x, h * i / 4f, z), s * 0.5f, 0.2f, 12, Quaternion.identity, trim); else Box(c, x, h * i / 4f, z, s * 1.0f, 0.18f, s * 1.0f, trim);
        float t = s * 0.95f;
        Box(c, x, h, z, t + 0.5f, 0.25f, t + 0.5f, trim);
        for (int k = 0; k < 4; k++) Box(c, x + (k % 2 == 0 ? -1 : 1) * t * 0.36f, h + 0.25f, z + (k < 2 ? -1 : 1) * t * 0.36f, 0.25f, 1.9f, 0.25f, mat);
        Box(c, x, h + 2.15f, z, t, 0.22f, t, trim); c.m.Dome(V(x, h + 2.35f, z), t * 0.42f, trim);
        c.m.Cylinder(V(x, h + 2.35f + t * 0.4f, z), 0.05f, 0.9f, 5, Quaternion.identity, Paint(0.75f, 0.6f, 0.2f, 0.6f));
        c.m.Box(V(x, h + 1.9f, z), V(t * 0.8f, 0.12f, t * 0.8f), Quaternion.identity, Glow(0.35f, 0.95f, 0.55f));
        Solid(c, x, z, s, h + 2f, s);
        c.lamps.Add(V(x, h + 1.2f, z));
    }

    public static void MosqueSmall(Ctx c, float x, float z, float w, float d, float h, float yaw, Material wall, Material trim, bool dome)
    {
        var q = Y(yaw); Vector3 o = V(x, 0, z);
        if (Houses.Put(c, dome ? "QD1" : "QN1", x, z, yaw))
        {   // the hall is solid, the gallery before it is open between its columns
            float g = dome ? 1.9f : 2.2f; int bays = dome ? 5 : 6; Vector3 hall = o + q * V(0, 0, -g * 0.5f); Solid(c, hall.x, hall.z, w, h + 0.7f, d - g, yaw);
            Vector3 floor = o + q * V(0, 0, d * 0.5f - 0.85f); Solid(c, floor.x, floor.z, w + 0.5f, 0.3f, 2.6f, yaw); Vector3 step = o + q * V(0, 0, d * 0.5f + 0.65f); Solid(c, step.x, step.z, 3.6f, 0.15f, 0.5f, yaw);
            for (int i = 0; i <= bays; i++) { Vector3 k = o + q * V(Mathf.Lerp(-w * 0.5f + 0.28f, w * 0.5f - 0.28f, i / (float)bays), 0, d * 0.5f - 0.28f); Solid(c, k.x, k.z, 0.6f, h * 0.8f, 0.5f, yaw); }
            Vector3 dr = o + q * V(0, 0, d * 0.5f - g); Vector3 to = q * Vector3.forward; c.doors.Add(new Vector3(dr.x, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, dr.z)); Lamp(c, o + q * V(0, h * 0.7f, d * 0.5f + 1.5f), q, false); return;
        }
        c.m.Box(o, V(w + 0.6f, 0.4f, d + 2.4f), q, Stone); c.m.Box(o, V(w, h, d), q, wall);
        foreach (float s in new[] { -1f, 1f }) { c.m.Box(o + q * V(0, h, s * (d * 0.5f - 0.15f)), V(w, 0.7f, 0.3f), q, wall); c.m.Box(o + q * V(s * (w * 0.5f - 0.15f), h, 0), V(0.3f, 0.7f, d), q, wall); c.m.Box(o + q * V(0, h + 0.65f, s * (d * 0.5f - 0.15f)), V(w + 0.1f, 0.12f, 0.4f), q, trim); }
        int n = Mathf.Max(3, Mathf.RoundToInt(w / 3f));
        for (int i = 0; i <= n; i++) c.m.Box(o + q * V(-w * 0.5f + i * w / n, 0.4f, d * 0.5f + 1f), V(0.4f, h * 0.72f, 0.4f), q, trim);   // arcade
        c.m.Box(o + q * V(0, 0.4f + h * 0.72f, d * 0.5f + 0.6f), V(w + 0.4f, 0.35f, 1.4f), q, trim);
        DoorAt(c, o + Vector3.up * 0.4f, q, 0f, d * 0.5f + 0.02f, 1.6f, 2.4f, Door(0), trim);
        for (int i = 0; i < n; i++) if (Mathf.Abs(i - (n - 1) * 0.5f) > 0.6f) Window(c, o, q, -w * 0.5f + (i + 0.5f) * w / n, 1.5f, d * 0.5f - 0.02f, 0.8f, 1.4f, trim, Glass);
        if (dome) { c.m.Cylinder(o + Vector3.up * h, Mathf.Min(w, d) * 0.3f, 0.8f, 16, Quaternion.identity, trim); c.m.Dome(o + Vector3.up * (h + 0.8f), Mathf.Min(w, d) * 0.3f, trim); }
        Solid(c, x, z, w, h + 0.7f, d, yaw);
        Lamp(c, o + q * V(0, h * 0.7f, d * 0.5f + 1.5f), q, false);
    }

    /// <summary>A straight wall from a to b with a cap.</summary>
    public static void Wall(Ctx c, float ax, float az, float bx, float bz, float h, float t, Material mat, Material cap)
    {
        Vector3 a = V(ax, 0, az), d = V(bx - ax, 0, bz - az); float len = d.magnitude, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Vector3 m = a + d * 0.5f;
        if (Houses.Wall(c, a, a + d, h, mat)) { Solid(c, m.x, m.z, t, h, len, yaw); return; }
        c.m.Box(m, V(t, h, len), Y(yaw), mat); if (h > 1f && t > 0.2f) c.m.Grime(m, Y(yaw), t, len, c.delta, 0.6f); if (cap != null) c.m.Box(m + Vector3.up * h, V(t + 0.14f, 0.12f, len + 0.1f), Y(yaw), cap);
        Solid(c, m.x, m.z, t, h, len, yaw);
    }

    /// <summary>Post and rail fence from a to b (rails = 2..4).</summary>
    public static void Rail(Ctx c, float ax, float az, float bx, float bz, float h, Material mat, int rails = 3, bool solid = true, float gap = 2.5f)
    {
        Vector3 a = V(ax, 0, az), d = V(bx - ax, 0, bz - az); float len = d.magnitude, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; int n = Mathf.Max(1, Mathf.RoundToInt(len / gap));
        if (c.models != null && (mat == WoodPale || mat == Wood) && h <= 1.5f && len >= 1.5f)
        {   // a weak wooden fence: separate pieces that a vehicle or a thrown thing can break (WorldBreak)
            int m = Mathf.Max(1, Mathf.RoundToInt(len / 1.9f));
            for (int i = 0; i < m; i++) { Vector3 mid = a + d * ((i + 0.5f) / m); c.Model("s:Fence", mid.x, mid.z, yaw + 90f, len / m, h); }
            return;
        }
        if (mat == Wood || mat == WoodPale) Poles(c.m, a, d, n, h, mat, rails);
        else
        {
            for (int i = 0; i <= n; i++) c.m.Box(a + d * (i / (float)n), V(0.09f, h, 0.09f), Y(yaw), mat);
            for (int i = 1; i <= rails; i++) c.m.Box(a + d * 0.5f + Vector3.up * (h * i / rails - 0.08f), V(0.05f, 0.06f, len), Y(yaw), mat);
        }
        if (solid) Solid(c, a.x + d.x * 0.5f, a.z + d.z * 0.5f, 0.12f, h, len, yaw);
    }

    /// <summary>A pole fence: posts of uneven height leaning a little, each rail its own branch tied a bit higher or lower.</summary>
    private static void Poles(WorldMesh m, Vector3 a, Vector3 d, int n, float h, Material mat, int rails)
    {
        System.Func<int, float> j = k => Mathf.Repeat(Mathf.Sin((a.x + a.z * 7f + k * 13.7f) * 12.9f) * 43758f, 1f) - 0.5f;   // the same every visit
        for (int i = 0; i <= n; i++) m.Cylinder(a + d * (i / (float)n), 0.055f + 0.012f * j(i), h + 0.14f * j(i + 50), 7, Quaternion.Euler(j(i + 9) * 7f, j(i) * 90f, j(i + 31) * 7f), mat);
        for (int r = 1; r <= rails; r++)
            for (int i = 0; i < n; i++)
            {
                Vector3 p = a + d * (i / (float)n) + Vector3.up * (h * r / rails - 0.09f + 0.07f * j(r * 100 + i)), q = a + d * ((i + 1f) / n) + Vector3.up * (h * r / rails - 0.09f + 0.07f * j(r * 100 + i + 1));
                Vector3 e = q - p; m.Cylinder(p - e * 0.04f, 0.032f + 0.01f * j(i + r), e.magnitude * 1.08f, 6, Quaternion.FromToRotation(Vector3.up, e.normalized), mat);
            }
    }

    /// <summary>A pen gate: a braced wooden leaf hung on its post, standing ajar across the gap from a to b.</summary>
    public static void Gate(Ctx c, float ax, float az, float bx, float bz, float h)
    {
        Vector3 a = V(ax, 0, az), b = V(bx, 0, bz); float len = (b - a).magnitude; Vector3 dir = Y(32f) * ((b - a) / len), end = a + dir * len;
        foreach (var p in new[] { a, b }) { c.m.Cylinder(p, 0.09f, h + 0.25f, 9, Quaternion.identity, Wood); c.m.Cone(p + Vector3.up * (h + 0.25f), 0.1f, 0.08f, 9, Wood); }
        var q = Quaternion.LookRotation(dir); Vector3 s = a + dir * 0.14f, e = end - dir * 0.08f, mid = (s + e) * 0.5f; float w = (e - s).magnitude;
        for (int i = 0; i < 4; i++) c.m.Box(mid + Vector3.up * (0.18f + i * (h - 0.3f) / 3f), V(0.035f, 0.1f, w), q, WoodPale);
        foreach (var p in new[] { s, mid, e }) c.m.Box(p + Vector3.up * 0.14f, V(0.06f, h - 0.1f, 0.09f), q, WoodPale);
        Beam(c.m, s + Vector3.up * 0.2f, e + Vector3.up * (h - 0.12f), 0.055f, WoodPale);
        foreach (float y in new[] { 0.28f, h - 0.24f }) c.m.Box(a + dir * 0.14f + Vector3.up * y, V(0.05f, 0.05f, 0.3f), q, SteelDark);   // hinge straps
        Solid(c, mid.x, mid.z, 0.1f, h, w, Quaternion.LookRotation(dir).eulerAngles.y);
    }

    /// <summary>Yard fence round a place (a wall or rails), open toward the road (+z) for the gate.</summary>
    public static void YardWall(Ctx c, float hw, float zf, float zb, float gate, float h, Material mat, Material cap, bool rail = false)
    {
        System.Action<float, float, float, float> f = (ax, az, bx, bz) => { if (rail) Rail(c, ax, az, bx, bz, h, mat); else Wall(c, ax, az, bx, bz, h, 0.3f, mat, cap); };
        f(-hw, zb, hw, zb); f(-hw, zb, -hw, zf); f(hw, zb, hw, zf); f(-hw, zf, -gate, zf); f(gate, zf, hw, zf);
        foreach (float s in new[] { -1f, 1f }) { Box(c, s * gate, 0, zf, 0.6f, h + 0.8f, 0.6f, mat); Box(c, s * gate, h + 0.8f, zf, 0.76f, 0.16f, 0.76f, cap ?? mat); }
    }

    // (a trodden yard is painted into the terrain itself, WorldShape.Weights: no hard edge; only paving is a mesh)
    public static void Ground(Ctx c, float r, Material mat) { if (mat == Yard(c.delta)) return; c.m.Disc(Vector3.up * 0.034f, r, 40, mat);   /* under the ribbon of the road that runs in (0.05) */ c.m.Edge(GroundEdge.Dust(c.delta)).Ring(Vector3.up * 0.065f, r - 1.2f, r + 2.6f); }
    public static void Slab(Ctx c, float x, float z, float w, float d, Material mat, float y = 0.07f, float yaw = 0f)
    {
        var q = Y(yaw); Vector3 o = V(x, y, z);
        if (y < 0.12f && Mathf.Min(w, d) > 2.5f) c.m.Edge(GroundEdge.Dust(c.delta)).Rect(V(x, y + 0.012f, z), q, w, d, 0.5f, 1.4f);   // no ruler-straight cut on the ground
        if (mat == Carpet) { Rug(c, o, q, w, d); return; }
        c.m.AddQuad(mat, o + q * V(-w / 2, 0, -d / 2), o + q * V(-w / 2, 0, d / 2), o + q * V(w / 2, 0, d / 2), o + q * V(w / 2, 0, -d / 2));
    }

    /// <summary>A rug with thickness, dark bound edges and a knotted fringe at both ends (low enough to walk over).</summary>
    private static void Rug(Ctx c, Vector3 o, Quaternion q, float w, float d)
    {
        c.m.Box(o + Vector3.down * 0.02f, V(w, 0.045f, d), q, Carpet);
        foreach (float s in new[] { -1f, 1f })
        {
            c.m.Box(o + q * V(s * (w / 2 - 0.03f), 0.026f, 0), V(0.06f, 0.008f, d), q, Dark);
            for (float x = -w / 2 + 0.03f; x < w / 2 - 0.02f; x += 0.07f)
            {
                float len = 0.1f + 0.05f * Mathf.Repeat(Mathf.Sin(x * 91f) * 437f, 1f);
                c.m.Box(o + q * V(x, -0.01f, s * (d / 2 + len / 2)), V(0.018f, 0.012f, len), q * Y(Mathf.Sin(x * 57f) * 9f), Cream);
            }
        }
    }

    // ------------------------------------------------------------------ props

    public static void Barrel(Ctx c, float x, float z, Material mat)
    {
        bool red = mat == SheetRed || mat == SheetRust;
        if (c.Model(red ? "m:Props/DrumRed" : "m:Props/Drum", x, z, Mathf.Repeat(x * 91f + z * 53f, 360f), 0f, 0f, mat == SteelGreen ? new Color(0.65f, 1f, 0.6f) : default)) return;
        Cyl(c, x, 0, z, 0.3f, 0.9f, mat, 12); Cyl(c, x, 0.28f, z, 0.32f, 0.05f, SteelDark, 12); Cyl(c, x, 0.6f, z, 0.32f, 0.05f, SteelDark, 12);
    }
    public static void Crates(Ctx c, float x, float z, int n, float yaw = 0f)
    {
        if (n > 2 && c.Model("m:Props/Crates", x, z, yaw)) return;
        for (int i = 0; i < n; i++)
        {
            int k = i % 3, l = i / 3; var q = Y(yaw + c.R * 6f); Vector3 p = V(x, 0, z) + Y(yaw) * V(k * 0.68f, l * 0.36f, 0);
            c.m.Box(p, V(0.6f, 0.04f, 0.42f), q, WoodPale);
            foreach (float s in new[] { -1f, 1f }) { c.m.Box(p + q * V(0, 0.02f, s * 0.2f), V(0.6f, 0.3f, 0.025f), q, WoodPale); c.m.Box(p + q * V(s * 0.29f, 0.02f, 0), V(0.025f, 0.3f, 0.4f), q, WoodPale); }
            c.m.Box(p + Vector3.up * 0.05f, V(0.54f, 0.2f, 0.36f), q, i % 2 == 0 ? Paint(0.45f, 0.2f, 0.08f, 0.2f) : Paint(0.75f, 0.45f, 0.12f, 0.2f));
        }
    }
    /// <summary>The board under a sponsor sign in the sponsor's colour, or the plain one.</summary>
    private static Material BoardMat(string slot, Material plain) { if (!SponsorSlots.On(slot)) return plain; var k = SponsorSlots.Colour(slot, Color.grey); return Paint(k.r, k.g, k.b); }
    /// <summary>A pallet of sacks; slot = the sponsor print on them (SponsorSlots), null = plain hessian.</summary>
    public static void Sacks(Ctx c, float x, float z, int n, float yaw = 0f, string slot = null)
    {
        if (slot == null && n > 2 && c.Model("m:Props/Sacks", x, z, yaw)) return;
        for (int i = 0; i < n; i++)
        {
            int l = i / 4, k = i % 4; Vector3 p = V(x, l * 0.26f, z) + Y(yaw) * V((k % 2 - 0.5f) * 0.95f, 0, (k / 2 - 0.5f) * 0.6f); var q = Y(yaw + (l % 2) * 6f + c.R * 5f);
            if (slot != null) SponsorWorld.Sack(slot, p, q * Y(90f), 0.29f); else c.m.Box(p, V(0.88f, 0.28f, 0.52f), q, Sack);
        }
        Box(c, x, -0.08f, z, 2.1f, 0.1f, 1.4f, WoodPale, yaw);
    }
    public static void Tyres(Ctx c, float x, float z, int n)
    {
        if (n > 1 && c.Model("m:Props/TyreStack", x, z, Mathf.Repeat(x * 47f + z * 11f, 360f))) return;
        for (int i = 0; i < n; i++) { float y = i * 0.24f; c.m.Cone(V(x + c.R * 0.08f, y, z + c.R * 0.08f), 0.42f, 0.11f, 14, Rubber, 0.46f); c.m.Cone(V(x, y + 0.11f, z), 0.46f, 0.11f, 14, Rubber, 0.4f); }
        Cyl(c, x, n * 0.24f - 0.03f, z, 0.24f, 0.02f, Dark, 12);
    }
    public static void Bench(Ctx c, float x, float z, float yaw, Material mat)
    {
        Color t = mat == SteelGreen ? new Color(0.55f, 0.82f, 0.6f) : mat == Trunk ? new Color(0.76f, 0.72f, 0.68f) : default;
        if (c.Model("m:Props/Bench", x, z, yaw, 0f, 0f, t)) return;
        var q = Y(yaw); foreach (float s in new[] { -0.75f, 0.75f }) c.m.Box(V(x, 0, z) + q * V(s, 0, 0), V(0.1f, 0.42f, 0.4f), q, mat); for (int i = 0; i < 3; i++) c.m.Box(V(x, 0.42f, z) + q * V(0, 0, (i - 1) * 0.15f), V(1.8f, 0.05f, 0.13f), q, mat); for (int i = 0; i < 2; i++) c.m.Box(V(x, 0.62f + i * 0.2f, z) + q * V(0, 0, -0.24f), V(1.8f, 0.13f, 0.04f), q, mat); }
    public static void TeaTable(Ctx c, float x, float z, int chairs)
    {
        if (c.Model("m:Props/TeaTable", x, z, Mathf.Repeat(x * 61f + z * 29f, 360f)))
        {
            for (int i = 0; i < chairs; i++) { float a = i * 360f / chairs + 20f; Vector3 p = V(x, 0, z) + Y(a) * V(0, 0, 0.95f); c.Model("m:Props/TeaChair", p.x, p.z, a + 180f); }
            return;
        }
        Cyl(c, x, 0, z, 0.05f, 0.7f, SteelDark, 6); Cyl(c, x, 0.7f, z, 0.42f, 0.04f, Steel, 14); Cyl(c, x, 0.74f, z, 0.1f, 0.18f, Paint(0.7f, 0.5f, 0.2f, 0.6f), 8);
        for (int i = 0; i < 2; i++) Cyl(c, x + 0.2f - i * 0.4f, 0.74f, z + 0.12f, 0.035f, 0.09f, Paint(0.55f, 0.2f, 0.06f, 0.6f), 6);
        for (int i = 0; i < chairs; i++)
        {
            float a = i * 360f / chairs + 20f; var q = Y(a + 180f); Vector3 p = V(x, 0, z) + Y(a) * V(0, 0, 0.95f);
            for (int k = 0; k < 4; k++) c.m.Box(p + q * V((k % 2 - 0.5f) * 0.36f, 0, (k / 2 - 0.5f) * 0.36f), V(0.045f, 0.45f, 0.045f), q, Wood);
            c.m.Box(p + Vector3.up * 0.45f, V(0.42f, 0.05f, 0.42f), q, Mat); foreach (float s in new[] { -0.18f, 0.18f }) c.m.Box(p + q * V(s, 0.45f, -0.19f), V(0.045f, 0.5f, 0.045f), q, Wood); c.m.Box(p + q * V(0, 0.75f, -0.19f), V(0.4f, 0.16f, 0.03f), q, Wood);
        }
    }
    public static void Trough(Ctx c, float x, float z, float len, float yaw, Material mat)
    {
        // the model is 3.6 m long along its x; very long troughs stay generated so they are not made twice as tall
        if (len >= 3f && len <= 4.2f && c.Model("m:Props/WaterTrough", x, z, yaw + 90f, 3.6f * len / 3.5f)) { Solid(c, x, z, 0.9f, 0.6f, len, yaw); return; }
        var q = Y(yaw); Vector3 o = V(x, 0, z); foreach (float s in new[] { -1f, 1f }) { c.m.Box(o + q * V(s * 0.38f, 0, 0), V(0.12f, 0.6f, len), q, mat); c.m.Box(o + q * V(0, 0, s * (len * 0.5f - 0.06f)), V(0.8f, 0.6f, 0.12f), q, mat); } c.m.Box(o, V(0.7f, 0.45f, len - 0.1f), q, WaterFlat); Solid(c, x, z, 0.9f, 0.6f, len, yaw); }
    public static Material WaterFlat => WorldMesh.Mat(new Color(0.16f, 0.28f, 0.3f), 0.9f);
    /// <summary>The zir on its stand; the generated clay pot where the model is not in the build. Row spacing allows width 0.6 to 0.72 m.</summary>
    public static void Jar(Ctx c, float x, float z, float s = 1f)
    {
        float k = Mathf.Clamp(0.82f + (s - 1.1f) * 0.6f, 0.82f, 1.05f);
        if (!c.Model("m:" + MazraaModels.Zir, x, z, Mathf.Repeat(x * 137f + z * 71f, 360f), 0.69f * k)) Pot(c, x, z, s);
    }
    private static void Pot(Ctx c, float x, float z, float s) { var m = Dye(LookMat.Plaster, 0.6f, 0.38f, 0.26f); c.m.Cone(V(x, 0, z), 0.14f * s, 0.35f * s, 10, m, 0.28f * s); c.m.Cone(V(x, 0.35f * s, z), 0.28f * s, 0.28f * s, 10, m, 0.12f * s); c.m.Cylinder(V(x, 0.63f * s, z), 0.14f * s, 0.07f * s, 10, Quaternion.identity, m); }
    public static void Bales(Ctx c, float x, float z, int nx, int nz, int ny, float yaw = 0f)
    {
        for (int y = 0; y < ny; y++) for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) if (y < ny - 1 || (i + k) % 3 != 0)
        {
            Vector3 p = V(x, y * 0.82f, z) + Y(yaw) * V((i - (nx - 1) * 0.5f) * 1.24f, 0, (k - (nz - 1) * 0.5f) * 2.46f); float turn = yaw + c.R * 1.5f;
            if (!c.Model("m:Props/Bale", p.x, p.z, turn, 0f, p.y)) c.m.Box(p, V(1.18f, 0.8f, 2.4f), Y(turn), Hay);
        }
        Solid(c, x, z, nx * 1.24f, ny * 0.82f, nz * 2.46f, yaw);
    }
    public static void Tank(Ctx c, float x, float z, float h, float r, float t, Material mat)
    {
        for (int i = 0; i < 4; i++) Box(c, x + (i % 2 - 0.5f) * r * 1.3f, 0, z + (i / 2 - 0.5f) * r * 1.3f, 0.16f, h, 0.16f, SteelDark);
        Box(c, x, h * 0.5f, z, r * 1.4f, 0.1f, 0.1f, SteelDark); Box(c, x, h * 0.5f, z, 0.1f, 0.1f, r * 1.4f, SteelDark); Box(c, x, h - 0.1f, z, r * 2f, 0.16f, r * 2f, SteelDark);
        Cyl(c, x, h, z, r, t, mat, 16); c.m.Cone(V(x, h + t, z), r + 0.1f, r * 0.35f, 16, mat); Cyl(c, x + r * 0.6f, 0, z, 0.06f, h, Steel, 6);
        for (float y = 0.4f; y < h + t; y += 0.4f) Box(c, x, y, z + r + 0.2f, 0.4f, 0.04f, 0.04f, SteelDark);
        foreach (float s in new[] { -0.2f, 0.2f }) Box(c, x + s, 0, z + r + 0.2f, 0.04f, h + t, 0.04f, SteelDark);
        Solid(c, x, z, r * 1.6f, h + t, r * 1.6f);
    }
    public static void Stall(Ctx c, float x, float z, float yaw, int k)
    {
        if (c.Model("m:Props/Stall", x, z, yaw)) { Solid(c, x, z, 3.1f, 1.1f, 1.3f, yaw); return; }
        var q = Y(yaw); Vector3 o = V(x, 0, z);
        c.m.Box(o, V(3f, 0.9f, 1.1f), q, WoodPale); c.m.Box(o + Vector3.up * 0.9f, V(3.15f, 0.06f, 1.25f), q, Wood); c.m.Box(o + q * V(0, 0.1f, 0.57f), V(3f, 0.75f, 0.03f), q, Cloth(k + 2));
        foreach (float sx in new[] { -1.5f, 1.5f }) foreach (float sz in new[] { -0.75f, 0.85f }) c.m.Box(o + q * V(sx, 0, sz), V(0.08f, sz > 0 ? 2.25f : 2.6f, 0.08f), q, Wood);
        for (int i = 0; i < 6; i++) c.m.Box(o + q * V(-1.4f + i * 0.56f, 2.35f, 0.15f), V(0.56f, 0.04f, 2.1f), q * Quaternion.Euler(11f, 0, 0), i % 2 == 0 ? Cloth(k) : Cream);
        for (int i = 0; i < 6; i++) c.m.Box(o + q * V(-1.4f + i * 0.56f, 1.88f, 1.17f), V(0.54f, 0.26f, 0.03f), q, i % 2 == 0 ? Cloth(k) : Cream);
        for (int i = 0; i < 4; i++) { Vector3 b = o + q * V(-1.1f + i * 0.74f, 0.96f, 0.1f); c.m.Cone(b, 0.24f, 0.18f, 9, Mat, 0.32f); c.m.Dome(b + Vector3.up * 0.16f, 0.27f, Goods((i + k) % 5)); }
        Solid(c, x, z, 3.1f, 1.1f, 1.3f, yaw);
    }
    private static Material Goods(int i) { switch (i) { case 0: return Paint(0.4f, 0.17f, 0.06f, 0.4f); case 1: return Paint(0.72f, 0.14f, 0.08f, 0.45f); case 2: return Paint(0.25f, 0.42f, 0.12f, 0.3f); case 3: return Paint(0.8f, 0.5f, 0.1f, 0.4f); default: return Paint(0.78f, 0.7f, 0.5f, 0.2f); } }

    /// <summary>Goat-hair tent, open to +z.</summary>
    public static void Tent(Ctx c, float x, float z, float w, float d, float h, float yaw, bool striped)
    {
        if (!striped && c.Model("m:Props/Tent", x, z, yaw, w)) { c.cols.Add(new WorldCollider(V(x, h * 0.4f, z) + Y(yaw) * V(0, 0, -d / 2), V(w, h * 0.8f, 0.4f), yaw)); return; }
        var q = Y(yaw); Vector3 o = V(x, 0, z); int n = Mathf.RoundToInt(w / 0.8f);
        for (int i = 0; i < n; i++)
        {
            float a = -w / 2 + i * w / n, b = a + w / n; var mat = striped ? (i % 2 == 0 ? Cloth(0) : Cream) : i % 5 == 2 ? Cream : Goat;
            float sa = Sag(a / w, h), sb = Sag(b / w, h);
            Vector3 f0 = o + q * V(a, sa * 0.86f, d / 2), f1 = o + q * V(b, sb * 0.86f, d / 2), t0 = o + q * V(a, sa, 0), t1 = o + q * V(b, sb, 0), k0 = o + q * V(a, 0.15f, -d / 2 - 0.4f), k1 = o + q * V(b, 0.15f, -d / 2 - 0.4f);
            c.m.AddQuad(mat, f1, t1, t0, f0); c.m.AddQuad(mat, f0, t0, t1, f1); c.m.AddQuad(mat, t1, k1, k0, t0); c.m.AddQuad(mat, t0, k0, k1, t1);
        }
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 a = o + q * V(s * w / 2, 0.1f, -d / 2 - 0.4f), b = o + q * V(s * w / 2, Sag(0.5f, h), 0), e = o + q * V(s * w / 2, Sag(0.5f, h) * 0.86f, d / 2), g = o + q * V(s * w / 2, 0.1f, d / 2);
            var m = striped ? Cream : Goat; c.m.AddTri(m, a, b, g); c.m.AddTri(m, g, b, a); c.m.AddTri(m, b, e, g); c.m.AddTri(m, g, e, b);
            c.m.Box(o + q * V(s * w * 0.48f, 0, d / 2), V(0.09f, h * 0.8f, 0.09f), q, Wood);
        }
        foreach (float u in new[] { -0.25f, 0f, 0.25f }) c.m.Box(o + q * V(u * w, 0, 0), V(0.1f, Sag(u, h), 0.1f), q, Wood);
        c.m.Box(o + Vector3.up * 0.06f, V(w * 0.86f, 0.03f, d * 0.8f), q, Carpet);
        for (int i = 0; i < Mathf.RoundToInt(w / 1.6f); i++) c.m.Box(o + q * V(-w * 0.4f + i * 1.6f, 0.09f, -d * 0.32f), V(1.2f, 0.28f, 0.5f), q, Cloth(i % 2 == 0 ? 0 : 2));
        c.cols.Add(new WorldCollider(o + q * V(0, h * 0.4f, -d / 2), V(w, h * 0.8f, 0.4f), yaw));
        // the cloth: the low back slope and both sides; the front stays open
        c.m.Note(o + q * V(0, 0, -d * 0.36f - 0.2f), q, w * 0.5f, d * 0.14f + 0.2f, w * 0.5f, d * 0.14f + 0.2f, h * 0.7f, null); foreach (float s in new[] { -1f, 1f }) c.m.Note(o + q * V(s * w * 0.5f, 0, -d * 0.1f), q, 0.1f, d * 0.55f, 0.1f, d * 0.55f, h * 0.7f, null);
    }
    private static float Sag(float u, float h) => h * (0.86f + 0.14f * Mathf.Abs(Mathf.Cos(u * Mathf.PI * 4f)));

    public static void Boat(Ctx c, float x, float y, float z, float len, float yaw, int col, bool sail)
    {
        var q = Y(yaw); Vector3 o = V(x, y, z); float w = len * 0.24f; var hull = Cloth(col); var inside = WoodPale; Vector3[] L = new Vector3[7], R = new Vector3[7], K = new Vector3[7];
        for (int i = 0; i < 7; i++) { float t = i / 6f * 2f - 1f, k = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(t), 2.6f))), up = 0.45f + 0.45f * t * t; L[i] = o + q * V(-w * k, up, t * len / 2); R[i] = o + q * V(w * k, up, t * len / 2); K[i] = o + q * V(0, -0.25f + 0.55f * Mathf.Pow(Mathf.Abs(t), 4f), t * len / 2 * 0.94f); }
        for (int i = 0; i < 6; i++) { c.m.AddQuad(hull, L[i], L[i + 1], K[i + 1], K[i]); c.m.AddQuad(hull, K[i], K[i + 1], R[i + 1], R[i]); c.m.AddQuad(inside, K[i], K[i + 1], L[i + 1], L[i]); c.m.AddQuad(inside, R[i], R[i + 1], K[i + 1], K[i]); }
        for (int i = 1; i < 6; i += 2) c.m.Box((L[i] + R[i]) * 0.5f + Vector3.down * 0.15f, V((R[i] - L[i]).magnitude, 0.05f, 0.25f), q, Wood);
        c.m.Note(o + V(0, -0.2f, 0), q, w * 0.8f, len * 0.42f, w * 0.95f, len * 0.48f, 0.8f, null);
        if (!sail) return;
        Vector3 mast = o + q * V(0, 0.2f, len * 0.12f); c.m.Cylinder(mast, 0.06f, len * 0.9f, 6, Quaternion.identity, Wood);
        Vector3 a = o + q * V(0, 0.9f, len * 0.45f), b = o + q * V(0.15f, len * 1.15f, -len * 0.12f), e = o + q * V(0.45f, 0.95f, -len * 0.4f); c.m.AddTri(Cream, a, b, e); c.m.AddTri(Cream, e, b, a);
    }

    public static void Pole(WorldMesh m, Vector3 o, Quaternion q)
    {
        m.Cylinder(o + Vector3.down * 0.3f, 0.13f, 8.2f, 6, Quaternion.identity, Wood, true);
        m.Box(o + Vector3.up * 7.2f, V(1.8f, 0.12f, 0.12f), q, Wood);
        foreach (float s in new[] { -0.55f, 0.55f }) { Vector3 a = o + Vector3.up * 6.65f, e = o + q * V(s, 7.22f, 0) - a; m.Box(a, V(0.05f, e.magnitude, 0.05f), Quaternion.FromToRotation(Vector3.up, e), SteelDark); }   // braces
        foreach (float s in new[] { -0.75f, 0.75f }) m.Cylinder(o + q * V(s, 7.3f, 0), 0.05f, 0.16f, 6, Quaternion.identity, Gypsum);
    }
    public static void Wire(WorldMesh m, Vector3 a, Vector3 b)
    {
        Vector3 p = a; const int n = 5; float sag = (b - a).magnitude * 0.018f;
        for (int i = 1; i <= n; i++) { float t = i / (float)n; Vector3 e = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)), d = e - p; m.Box(p, V(0.03f, d.magnitude, 0.03f), Quaternion.FromToRotation(Vector3.up, d), SteelDark); p = e; }
    }

    private static void Rocks(WorldMesh m, Vector3 o, float r, int n, System.Random rnd, Material mat, System.Func<Vector3, float> ground = null)
    {
        for (int i = 0; i < n; i++)
        {
            float a = (float)rnd.NextDouble() * 6.28f, d = r * Mathf.Sqrt((float)rnd.NextDouble()), s = 0.35f + (float)rnd.NextDouble() * 0.9f; Vector3 p = o + V(Mathf.Sin(a) * d, 0, Mathf.Cos(a) * d);
            if (ground != null) p.y = ground(p);
            Taper(m, p + Vector3.down * s * 0.2f, s * 1.3f, s, s * 0.8f, s * 0.2f, Quaternion.Euler((float)rnd.NextDouble() * 20f, a * 57f, (float)rnd.NextDouble() * 16f), mat);
        }
    }

    /// <summary>Something to see beside the road, every 250-350 m.</summary>
    public static void RoadsideProp(WorldMesh m, Vector3 o, Quaternion q, bool delta, System.Random rnd)
    {
        var c = new Ctx { m = new WorldMesh(), cols = new List<WorldCollider>(), rnd = rnd, delta = delta };
        System.Action<Vector3, Vector3, Material> B = (p, s, mat) => m.Box(o + q * p, s, q, mat);
        int k = rnd.Next(6);
        if (delta)
            switch (k)
            {
                case 0: B(V(0, 0, 0), V(2.6f, 2.3f, 2.6f), BrickRaw); B(V(0, 2.3f, 0), V(3f, 0.15f, 3f), Mat); B(V(0, 0, 1.31f), V(0.8f, 1.8f, 0.06f), Door(0)); m.Cylinder(o + q * V(2.2f, 0.3f, 0), 0.18f, 3f, 8, q * Quaternion.Euler(0, 0, -80f), SteelDark); B(V(2f, 0, -0.6f), V(0.9f, 0.8f, 0.6f), Paint(0.2f, 0.4f, 0.25f)); break;   // pump hut
                case 1: m.Crown(o, rnd, 7f, 4.4f, new Color(0.24f, 0.36f, 0.17f)); B(V(1.6f, 0, 0), V(2.4f, 0.45f, 0.7f), Dye(LookMat.Plaster, 0.55f, 0.43f, 0.32f)); foreach (float s in new[] { -0.4f, 0.3f }) m.Cone(o + q * V(-1.4f, 0, s), 0.18f, 0.7f, 9, Dye(LookMat.Plaster, 0.6f, 0.38f, 0.26f), 0.24f); break;   // shade tree, mastaba, water jars
                case 2: for (int i = 0; i < 4; i++) m.DatePalm(o + q * V((float)rnd.NextDouble() * 6f - 3f, 0, (float)rnd.NextDouble() * 6f - 3f), rnd); break;
                case 3: B(V(0, 0, 0), V(0.1f, 2f, 0.1f), Wood); B(V(0, 1.35f, 0), V(1.7f, 0.1f, 0.1f), Wood); B(V(0, 0.55f, 0), V(0.75f, 1f, 0.35f), Cloth(0)); B(V(0.6f, 1.15f, 0), V(0.5f, 0.3f, 0.2f), Cloth(0)); B(V(-0.6f, 1.15f, 0), V(0.5f, 0.3f, 0.2f), Cloth(0)); m.Dome(o + Vector3.up * 1.95f, 0.22f, Hay, false); m.Cone(o + Vector3.up * 2.05f, 0.4f, 0.25f, 10, Hay); break;   // scarecrow
                case 4: m.Cone(o, 1.6f, 4.5f, 12, Lime, 0.9f); m.Dome(o + Vector3.up * 4.5f, 0.9f, Lime); for (int r = 0; r < 4; r++) for (int i = 0; i < 9; i++) { float a = i * 40f + r * 20f, w = 1.5f - r * 0.13f; m.Box(o + Quaternion.Euler(0, a, 0) * V(0, 1.4f + r * 0.8f, w - 0.1f), V(0.18f, 0.2f, 0.18f), Quaternion.Euler(0, a, 0), Dark); } break;   // pigeon cote
                default: for (int y = 0; y < 3; y++) for (int i = 0; i < 4 - y; i++) B(V((i - (3 - y) * 0.5f) * 1.25f, y * 0.8f, 0), V(1.2f, 0.8f, 2.2f), Hay); break;
            }
        else
            switch (k)
            {
                case 0: for (int i = 0; i < 3; i++) m.Acacia(o + q * V(i * 6f - 6f, 0, (float)rnd.NextDouble() * 6f), rnd); Rocks(m, o, 4f, 4, rnd, Stone); break;
                case 1: for (int i = 0; i < 6; i++) { float s = 1f - i * 0.13f; Taper(m, o + Vector3.up * i * 0.3f, s, s * 0.85f, 0.32f, 0.08f, Quaternion.Euler(0, i * 47f, 0), Stone); } Rocks(m, o, 2f, 4, rnd, Stone); break;   // cairn
                case 2: { float x = -4f; for (int i = 0; i < 9; i++) { float h = 0.5f + (float)rnd.NextDouble() * 1.7f; B(V(x, 0, 0), V(1.05f, h, 0.5f), MudOld); if (i < 5) B(V(-4.3f, 0, 1f + i), V(0.5f, 0.4f + (float)rnd.NextDouble() * 1.5f, 1.05f), MudOld); x += 1f; } break; }   // ruined wall
                case 3: B(V(0, 0, 0), V(1.8f, 0.3f, 1.4f), Concrete); B(V(0, 0.3f, 0), V(1f, 0.8f, 0.6f), Paint(0.25f, 0.45f, 0.35f)); m.Cylinder(o + q * V(0.8f, 0.2f, 0), 0.12f, 2.4f, 8, q * Quaternion.Euler(0, 0, -78f), Steel); m.Disc(o + q * V(4.5f, 0.05f, 0), 2.6f, 14, Dye(LookMat.Grass, 0.25f, 0.4f, 0.15f)); m.DatePalm(o + q * V(5f, 0, 1f), rnd); m.DatePalm(o + q * V(3.6f, 0, -1.4f), rnd); break;   // well pump, green patch
                case 4: Tent(new Ctx { m = c.m, cols = c.cols, rnd = rnd }, 0, 0, 6f, 3.4f, 2.1f, 0, false); m.Merge(c.m, o, q); break;   // herder tent
                default: m.Cylinder(o + q * V(-2f, 1.35f, 0), 1.1f, 4.2f, 14, q * Quaternion.Euler(0, 0, -90f), SteelGreen); foreach (float s in new[] { -1.2f, 1.4f }) B(V(s, 0, 0), V(0.3f, 0.6f, 1.8f), Concrete); Trough(c, 0, 2.4f, 3.4f, 90f, Concrete); m.Merge(c.m, o, q); break;   // water tank with a trough
            }
    }

    // ------------------------------------------------------------------ places

    /// <summary>Is q (world, flat) clear of the place's own buildings? (the palms of the oasis)</summary>
    public static bool Clear(WorldPoi p, Vector3 q, float pad)
    {
        Vector3 l = Quaternion.Euler(0f, -p.yaw, 0f) * (new Vector3(q.x, 0f, q.z) - new Vector3(p.pos.x, 0f, p.pos.z));
        if (Mathf.Abs(l.x) < 6f + pad && l.z > 30f) return false;               // the way in
        foreach (var b in OasisClear) if (Mathf.Abs(l.x - b.x) < b.z + pad && Mathf.Abs(l.z - b.y) < b.w + pad) return false;
        return true;
    }
    private static readonly Vector4[] OasisClear = { new Vector4(-24f, 52f, 12f, 8f), new Vector4(26f, 48f, 12f, 8f), new Vector4(44f, -6f, 6f, 6f), new Vector4(-46f, 4f, 6f, 6f), new Vector4(0f, 8f, 9f, 9f) };

    public static List<Vector3> Build(WorldMesh m, List<WorldCollider> cols, WorldPoi p, bool delta, int seed, List<PlaceModel> models = null)
    {
        var c = new Ctx { m = m, cols = cols, rnd = new System.Random(seed), delta = delta, r = p.radius, models = models, roadside = p.roadside };
        if (p.mapGround != null) c.ground = p.mapGround;
        if (p.doors != null) c.doors = p.doors;
        if (p.homes != null) c.homes = p.homes;
        switch (p.kind)
        {
            case PoiKind.OldVillage: OldVillage(c); break;
            case PoiKind.Marqab: Marqab(c); break;
            case PoiKind.Oasis: Oasis(c, p); break;
            case PoiKind.Pivots: Pivots(c, p); break;
            case PoiKind.CamelMarket: CamelMarket(c, p); break;
            case PoiKind.DateFactory: DateFactory(c); break;
            case PoiKind.RestStop: RestStop(c); break;
            case PoiKind.WadiDam: WadiDam(c, p); break;
            case PoiKind.RedDunes: RedDunes(c); break;
            case PoiKind.Quarry: Quarry(c); break;
            case PoiKind.Barrage: Barrage(c, p); break;
            case PoiKind.BridgeCafe: BridgeCafe(c); break;
            case PoiKind.Ferry: Ferry(c, p); break;
            case PoiKind.Island: Island(c); break;
            case PoiKind.FishLake: FishLake(c, p); break;
            case PoiKind.Station: Station(c, p); break;
            case PoiKind.SugarFactory: SugarFactory(c); break;
            case PoiKind.BrickKiln: BrickKiln(c); break;
            case PoiKind.Ezba: Ezba(c); break;
            case PoiKind.Moulid: Moulid(c); break;
            case PoiKind.Silo: Silo(c); break;
            case PoiKind.Dairy: Dairy(c); break;
            case PoiKind.Fodder: Fodder(c); break;
            case PoiKind.Fuel: Fuel(c); break;
            case PoiKind.Dealer: Dealer(c); break;
            case PoiKind.Port: Port(c); break;
            case PoiKind.Gin: Gin(c); break;
            case PoiKind.RiceMill: RiceMill(c); break;
            case PoiKind.VillageSouq: VillageSouq(c); break;
            case PoiKind.Neighbour: Neighbour(c); break;
            default: return null;
        }
        return c.lamps;
    }

    /// <summary>Places whose buildings are made here (the town and the land for sale keep their own).</summary>
    public static bool Makes(PoiKind k) => k != PoiKind.Farm && k != PoiKind.Town && k != PoiKind.Land;

    /// <summary>Turns a point given in map metres into the place's local frame (things that must line up with a river or a cliff).</summary>
    private static Vector3 Local(WorldPoi p, float x, float z, Vector3 centre) => Quaternion.Euler(0f, -p.mapYaw, 0f) * new Vector3(x + centre.x - p.mapPos.x, 0f, z + centre.z - p.mapPos.z);

    private static void OldVillage(Ctx c)
    {
        Ground(c, 84f, Yard(false)); Slab(c, 0, 8f, 4.6f, 118f, Dye(LookMat.Soil, 0.6f, 0.45f, 0.32f), 0.08f);
        // houses either side of the lane, doors to the lane
        float[] zs = { 52f, 39f, 25f, 11f, -4f, -19f }; int k = 0;
        foreach (float z in zs)
            foreach (float s in new[] { -1f, 1f })
            {
                float w = 9f + c.R * 2f, d = 8f + c.R * 1.6f, x = s * (3.4f + d * 0.5f); k++;
                if (k == 4 || k == 9) { Ruin(c, x, z, w, d, s > 0 ? -90f : 90f); continue; }
                if (s < 0 && z == 11f) continue;                                    // the souq
                NajdHouse(c, x, z, w, d, k % 3 == 0 ? 6.6f : 4.1f, s > 0 ? -90f : 90f, k);
            }
        for (int i = 0; i < 5; i++) { float a = 200f + i * 32f; Vector3 p = Y(a) * V(0, 0, 44f + (i % 2) * 14f); if (i % 2 == 0) Ruin(c, p.x, p.z, 8f, 7f, a); else NajdHouse(c, p.x, p.z, 9f, 8f, 4.2f, a + 180f, i + 3); }
        // souq arcade on palm trunks
        for (int i = 0; i <= 6; i++) c.m.Cylinder(V(-3.6f, 0, 2f + i * 3.1f), 0.17f, 3f, 8, Quaternion.identity, Trunk);
        Box(c, -7.5f, 0, 11.3f, 0.5f, 3.6f, 19.4f, Mud); Box(c, -5.6f, 3f, 11.3f, 4.4f, 0.22f, 19.8f, Mat); Box(c, -3.6f, 2.85f, 11.3f, 0.24f, 0.24f, 19.6f, Trunk); Solid(c, -7.5f, 11.3f, 0.6f, 3.4f, 19.4f);
        for (int i = 0; i < 6; i++) Stall(c, -5.8f, 3.4f + i * 3.15f, 90f, i);
        // mosque with a tapering square minaret at the lane's end, whitewashed rim
        MosqueSmall(c, 0f, -46f, 15f, 11f, 5f, 0f, Mud, Gypsum, false); Minaret(c, 10.5f, -44f, 3.2f, 13f, false, Mud, Gypsum);
        // majlis with a coffee hearth, the well square
        NajdHouse(c, -17f, -34f, 13f, 9f, 4.6f, 90f, 6); Slab(c, -8.5f, -33.5f, 4f, 6f, Carpet, 0.1f);
        Cyl(c, -8.5f, 0, -33.5f, 0.55f, 0.25f, Stone, 12); for (int i = 0; i < 4; i++) { c.m.Cone(V(-9.1f + i * 0.4f, 0.25f, -33.5f), 0.12f, 0.3f, 8, Paint(0.7f, 0.5f, 0.18f, 0.65f), 0.05f); }
        Bench(c, -10.6f, -31.5f, 90f, Wood); Bench(c, -10.6f, -35.5f, 90f, Wood);
        if (!c.Model("m:Well/Well", 9f, -31f, 0f))
        {
        c.m.Cylinder(V(9f, 0, -31f), 1.2f, 0.85f, 14, Quaternion.identity, Stone, false); c.m.Disc(V(9f, 0.55f, -31f), 1.1f, 14, Dark); Solid(c, 9f, -31f, 2.3f, 0.9f, 2.3f);
        foreach (float s in new[] { -1.3f, 1.3f }) Box(c, 9f + s, 0, -31f, 0.16f, 2.6f, 0.16f, Trunk); Box(c, 9f, 2.5f, -31f, 3f, 0.14f, 0.14f, Trunk); Cyl(c, 9f, 1.9f, -31f, 0.16f, 0.24f, Wood, 8);
        }
        for (int i = 0; i < 5; i++) Jar(c, 12.4f, -29.4f - i * 0.6f, 1.1f);
        Trough(c, 13.6f, -34f, 6f, 0f, Stone); Crates(c, 4.2f, 31f, 6, 90f); Sacks(c, -4.6f, 45f, 7, 90f);
        for (int i = 0; i < 6; i++) { float z = 54f - i * 18f; Box(c, (i % 2 * 2 - 1) * 3.3f, 2.7f, z, 0.5f, 0.06f, 0.06f, Wood); Lamp(c, V((i % 2 * 2 - 1) * 2.9f, 2.78f, z), Quaternion.identity, false); }
        foreach (float s in new[] { -1f, 1f }) { Taper(c.m, V(s * 4.6f, 0, 64f), 2.6f, 2.6f, 6f, 0.4f, Quaternion.identity, Mud); c.m.Cone(V(s * 4.6f, 6f, 64f), 0.5f, 0.9f, 4, Gypsum); Solid(c, s * 4.6f, 64f, 2.6f, 6f, 2.6f); }   // gate towers
        Box(c, 0, 4.6f, 64f, 7f, 0.5f, 0.8f, Trunk);
    }

    private static void Marqab(Ctx c)
    {
        Ground(c, 20f, Dye(LookMat.Gravel, 0.62f, 0.5f, 0.38f));
        bool tower = c.Model("m:NajdKit/NajdTower", 0f, -6f, 0f, 5.8f);
        // round tower: rubble base, tapered mud shaft, white bands, parapet teeth
        if (!tower)
        {
        c.m.Cone(V(0, 0, -6f), 3.4f, 2.2f, 20, Stone, 3.2f); c.m.Cone(V(0, 2.2f, -6f), 3f, 11.4f, 20, Mud, 2.1f);
        foreach (float y in new[] { 5.2f, 9f }) c.m.Cone(V(0, y, -6f), 2.72f - (y - 5f) * 0.075f, 0.22f, 20, Gypsum, 2.7f - (y - 5f) * 0.075f);
        c.m.Cylinder(V(0, 13.6f, -6f), 2.5f, 0.35f, 20, Quaternion.identity, Gypsum);
        for (int i = 0; i < 10; i++) { var q = Y(i * 36f); c.m.Box(V(0, 13.95f, -6f) + q * V(0, 0, 2.3f), V(0.95f, 0.75f, 0.3f), q, Mud); c.m.Cone(V(0, 14.7f, -6f) + q * V(0, 0, 2.3f), 0.28f, 0.4f, 4, Gypsum); }
        for (int i = 0; i < 6; i++) { var q = Y(i * 60f); c.m.Box(V(0, 4f + i * 1.4f, -6f) + q * V(0, 0, 2.85f - i * 0.11f), V(0.3f, 0.8f, 0.12f), q, Dark); }
        DoorAt(c, V(0, 0, -6f), Quaternion.identity, 0f, 3.3f, 1.1f, 2f, Door(1), Gypsum);
        }
        Solid(c, 0, -6f, 5.6f, 14f, 5.6f);
        // stairs around the tower to the lookout platform
        for (int i = 0; i < 16; i++) { var q = Y(100f + i * 9f); Vector3 p = V(0, 0, -6f) + q * V(0, 0, 4.1f); c.m.Box(p, V(1.3f, 0.22f * (i + 1), 0.8f), q * Y(90f), Stone); c.cols.Add(new WorldCollider(p + Vector3.up * 0.11f * (i + 1), V(1.3f, 0.22f * (i + 1), 0.9f), 190f + i * 9f)); }
        Box(c, -4.4f, 0, -10.6f, 4f, 3.6f, 4f, Stone, 20f); Solid(c, -4.4f, -10.6f, 4f, 3.6f, 4f, 20f);
        // telescope, flag, beacon basket, bench, low wall
        Cyl(c, 7f, 0, 6f, 0.09f, 1.25f, SteelDark, 8); c.m.Cylinder(V(7f, 1.3f, 5.6f), 0.09f, 0.9f, 10, Quaternion.Euler(78f, 40f, 0f), Paint(0.72f, 0.52f, 0.2f, 0.7f));
        Cyl(c, -8f, 0, 2f, 0.06f, 7f, Steel, 8); c.m.AddTri(Cloth(3), V(-8f, 6.9f, 2f), V(-5.6f, 6.4f, 2.3f), V(-8f, 5.7f, 2f)); c.m.AddTri(Cloth(3), V(-8f, 5.7f, 2f), V(-5.6f, 6.4f, 2.3f), V(-8f, 6.9f, 2f));
        Cyl(c, 9f, 0, -3f, 0.1f, 1.5f, SteelDark, 8); c.m.Cone(V(9f, 1.5f, -3f), 0.35f, 0.6f, 10, SteelDark, 0.6f); for (int i = 0; i < 4; i++) c.m.Box(V(9f, 1.75f, -3f), V(0.12f, 0.12f, 1f), Quaternion.Euler(10f, i * 45f, 0), Trunk);
        c.lamps.Add(V(9f, 2.7f, -3f)); Bench(c, 4f, 10f, 180f, Wood); Jar(c, 2f, 10.4f, 1.2f);
        for (int i = 0; i < 26; i++) { float a = 60f + i * 9.2f; Vector3 p = Y(a) * V(0, 0, 17.5f); c.m.Box(p, V(2.9f, 0.55f + c.R * 0.35f, 0.6f), Y(a), Stone); }
        Rocks(c.m, V(0, 0, 0), 22f, 14, c.rnd, Stone);
    }

    private static void Oasis(Ctx c, WorldPoi p)
    {
        Slab(c, 0, 62f, 8f, 84f, Yard(false), 0.073f); Slab(c, 0, 88f, 26f, 14f, Gravel, 0.1f);
        NajdHouse(c, -24f, 52f, 8f, 7f, 3.7f, 70f, 1); NajdHouse(c, 26f, 48f, 8f, 7f, 3.7f, -70f, 3); NajdHouse(c, 44f, -6f, 7f, 6f, 3.5f, -90f, 0);
        // the spring's rock lip, falaj channels running out through the palms
        Vector3 pool = Local(p, -600f, 1668f, p.mapCentre); Rocks(c.m, pool + V(0, -0.3f, -0f) + (pool + V(0.01f, 0, 0)).normalized * 21f, 6f, 18, c.rnd, Limestone);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f + 40f; Vector3 d = Y(a) * Vector3.forward, s = pool + d * 23f; float len = 52f + (i % 2) * 24f; var q = Y(a);
            for (float t = 0; t < len; t += 4f) { Vector3 e = s + d * (t + 2f); if (e.magnitude > 108f || (Mathf.Abs(e.x) < 9f && e.z > 0f)) break; foreach (float w in new[] { -0.45f, 0.45f }) c.m.Box(e + q * V(w, -0.1f, 0), V(0.22f, 0.32f, 4.02f), q, Stone); c.m.Box(e + Vector3.down * 0.1f, V(0.7f, 0.2f, 4.02f), q, WaterFlat); }
        }
        // pump shed, tanker arm, hives, mats
        Shed(c, -46f, 4f, 4.4f, 3.6f, 2.6f, 90f, SheetRust, SheetRust, 1); Cyl(c, 14f, 0, 80f, 0.16f, 4f, SteelGreen, 8); c.m.Cylinder(V(14f, 3.9f, 80f), 0.12f, 3.4f, 8, Quaternion.Euler(0, 0, 90f), SteelGreen); Solid(c, 14f, 80f, 0.4f, 4f, 0.4f);
        Tank(c, 19f, 82f, 3f, 1.6f, 2.4f, Sheet);
        for (int i = 0; i < 4; i++) { Box(c, -14f - i * 1.2f, 0.35f, 40f, 0.6f, 0.55f, 0.5f, WoodPale); Box(c, -14f - i * 1.2f, 0.9f, 40f, 0.68f, 0.07f, 0.58f, Gypsum); }
        for (int i = 0; i < 3; i++) Slab(c, 9f, 20f + i * 4.5f, 3f, 2f, i % 2 == 0 ? Mat : Carpet, 0.09f, i * 14f);
        TeaTable(c, -9f, 30f, 3); Crates(c, 21f, 43f, 7); Sacks(c, 29f, 42.6f, 6); Bench(c, -21f, 46.5f, 0f, Trunk);
        for (int i = 0; i < 4; i++) { Vector3 h = V(i % 2 == 0 ? -5.5f : 5.5f, 2.6f, 34f + i * 14f); Lamp(c, h, Quaternion.identity, true); }
    }

    private static void Pivots(Ctx c, WorldPoi p)
    {
        Ground(c, 46f, Yard(false));
        Shed(c, -14f, -24f, 30f, 15f, 7f, 0f, Sheet, Sheet, 3, SheetRed); Shed(c, 24f, -20f, 7f, 4f, 2.8f, 0f, SheetCream, SheetCream, 1);
        Bales(c, 30f, 4f, 3, 4, 4); Bales(c, 38f, 0f, 2, 4, 3); Tank(c, -34f, 2f, 3f, 1.1f, 1.8f, SheetRed); Tyres(c, 16f, -12f, 4); Tyres(c, 17.2f, -12.4f, 2); Sacks(c, -30f, -8f, 11); Barrel(c, -31f, 5f, SheetBlue); Barrel(c, -30.2f, 5.4f, SteelGreen);
        foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 16f, 6f, 12f), Quaternion.identity, true);
        // the three circles: crop, hub, spans on wheel towers
        var circles = new[] { new Vector3(890f, 1530f, 98f), new Vector3(1100f, 1750f, 86f), new Vector3(1330f, 1560f, 98f) };
        Material[] crop = { Dye(LookMat.Grass, 0.28f, 0.46f, 0.18f), Dye(LookMat.Hessian, 0.72f, 0.58f, 0.27f), Dye(LookMat.Tilled, 0.5f, 0.38f, 0.27f) };
        for (int i = 0; i < 3; i++)
        {
            Vector3 o = Local(p, circles[i].x, circles[i].y, p.mapCentre); o.y = c.ground(o); float r = circles[i].z; var q = Y(40f + i * 95f);
            for (int k = 0; k < 7; k++) { float r0 = r * k / 7f + 0.6f, r1 = r * (k + 1) / 7f; RingFlat(c.m, o + Vector3.up * 0.07f, r0, r1, 56, crop[i]); RingFlat(c.m, o + Vector3.up * 0.075f, r1 - 0.7f, r1, 56, Dye(LookMat.Soil, 0.45f, 0.32f, 0.22f)); }
            c.m.Cylinder(o, 0.35f, 4.2f, 10, Quaternion.identity, Steel); c.m.Box(o, V(2.4f, 0.4f, 2.4f), q, Concrete); c.m.Box(o + V(0, 4.2f, 0), V(0.3f, 0.3f, 0.3f), q, Glow(1f, 0.15f, 0.1f));
            c.cols.Add(new WorldCollider(o + Vector3.up * 2f, V(1.2f, 4f, 1.2f)));
            int spans = 7; float sl = (r - 3f) / spans;
            for (int k = 0; k < spans; k++)
            {
                float a = k * sl, b = a + sl; Vector3 A = o + q * V(0, 3.7f, a), B = o + q * V(0, 3.7f, b);
                for (int s = 0; s < 4; s++) { float t0 = s / 4f, t1 = (s + 1) / 4f; Vector3 p0 = Vector3.Lerp(A, B, t0) + Vector3.up * 0.9f * Mathf.Sin(t0 * Mathf.PI), p1 = Vector3.Lerp(A, B, t1) + Vector3.up * 0.9f * Mathf.Sin(t1 * Mathf.PI); Beam(c.m, p0, p1, 0.17f, Steel); foreach (float w in new[] { -0.6f, 0.6f }) { Beam(c.m, Vector3.Lerp(A, B, t0) + q * V(w, -0.5f, 0), Vector3.Lerp(A, B, t1) + q * V(w, -0.5f, 0), 0.05f, Steel); Beam(c.m, p0, Vector3.Lerp(A, B, (t0 + t1) * 0.5f) + q * V(w, -0.5f, 0), 0.05f, Steel); } Beam(c.m, p0, V(p0.x, p0.y - 1.6f, p0.z), 0.03f, SteelDark); }
                foreach (float w in new[] { -1.7f, 1.7f }) { Beam(c.m, B, o + q * V(w, 0.6f, b), 0.1f, Steel); c.m.Cylinder(o + q * V(w - 0.13f, 0.55f, b), 0.55f, 0.26f, 14, q * Quaternion.Euler(0, 0, -90f), Rubber); }
                Beam(c.m, o + q * V(-1.7f, 0.65f, b), o + q * V(1.7f, 0.65f, b), 0.12f, Steel);
            }
        }
    }
    private static void Beam(WorldMesh m, Vector3 a, Vector3 b, float t, Material mat) { Vector3 d = b - a; if (d.sqrMagnitude > 1e-6f) m.Box(a, V(t, d.magnitude, t), Quaternion.FromToRotation(Vector3.up, d), mat); }
    private static void RingFlat(WorldMesh m, Vector3 o, float r0, float r1, int n, Material mat)
    {
        for (int i = 0; i < n; i++) { float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n; Vector3 d0 = V(Mathf.Sin(a0), 0, Mathf.Cos(a0)), d1 = V(Mathf.Sin(a1), 0, Mathf.Cos(a1)); m.AddQuad(mat, o + d0 * r0, o + d0 * r1, o + d1 * r1, o + d1 * r0); }
    }

    private static void CamelMarket(Ctx c, WorldPoi p)
    {
        Ground(c, 74f, Yard(false));
        for (int i = 0; i < 5; i++) foreach (float s in new[] { -1f, 1f })
            {   // pens either side of the alley
                float x = -46f + i * 13f, z = s * 11f - 14f;
                Rail(c, x - 6f, z - 6f, x + 6f, z - 6f, 1.6f, Steel); Rail(c, x - 6f, z + 6f, x + 6f, z + 6f, 1.6f, Steel); Rail(c, x - 6f, z - 6f, x - 6f, z + 6f, 1.6f, Steel); if (i == 4) Rail(c, x + 6f, z - 6f, x + 6f, z + 6f, 1.6f, Steel);
                Trough(c, x, z - s * -4.6f, 3.5f, 90f, Concrete);
            }
        // auction ring under a striped canvas roof
        float ax = 34f, az = -14f;
        for (int i = 0; i < 8; i++) { var q = Y(i * 45f); Vector3 e = V(ax, 0, az) + q * V(0, 0, 13f); c.m.Cylinder(e, 0.13f, 6f, 8, Quaternion.identity, Steel); if (i > 0) { var r = Y(i * 45f); Vector3 a = V(ax, 0, az) + Y(i * 45f - 22f) * V(0, 0, 9f), b = V(ax, 0, az) + Y(i * 45f + 22f) * V(0, 0, 9f); Rail(c, a.x, a.z, b.x, b.z, 1.3f, Steel); } }
        for (int i = 0; i < 16; i++) { Vector3 a = V(ax, 6f, az) + Y(i * 22.5f) * V(0, 0, 14.5f), b = V(ax, 6f, az) + Y((i + 1) * 22.5f) * V(0, 0, 14.5f), t = V(ax, 9.4f, az); var mat = i % 2 == 0 ? Cloth(0) : Cream; c.m.AddTri(mat, a, t, b); c.m.AddTri(mat, b, t, a); c.m.AddQuad(mat, a, b, b + Vector3.down * 0.6f, a + Vector3.down * 0.6f); c.m.AddQuad(mat, b, a, a + Vector3.down * 0.6f, b + Vector3.down * 0.6f); }
        Cyl(c, ax, 0, az, 0.16f, 9.6f, Steel, 8); for (int k = 0; k < 3; k++) for (int i = 0; i < 5; i++) { var q = Y(-60f + i * 30f); Bench(c, ax + (q * V(0, 0, 10.5f + k * 1.2f)).x, az + (q * V(0, 0, 10.5f + k * 1.2f)).z, -60f + i * 30f + 180f, Wood); }
        Tent(c, 6f, 24f, 9f, 5f, 3f, 180f, false); TeaTable(c, 2f, 17f, 3); TeaTable(c, 9f, 16.6f, 3);
        c.m.Box(V(-24f, 0, 26f), V(7f, 3.2f, 5f), Quaternion.identity, Pastel(3)); Window(c, V(-24f, 0, 26f), Quaternion.identity, 1.6f, 1.1f, 2.5f, 1.2f, 1f, SteelDark, Glass); DoorAt(c, V(-24f, 0, 26f), Quaternion.identity, -1.5f, 2.5f, 1f, 2.1f, Door(2), Concrete); Box(c, -24f, 3.2f, 26f, 7.6f, 0.2f, 5.8f, Concrete); Solid(c, -24f, 26f, 7f, 3.4f, 5f);
        Box(c, -36f, 0, 20f, 2.5f, 1.2f, 4.4f, Concrete); c.m.Box(V(-36f, 0, 23.8f), V(2.5f, 0.2f, 4f), Quaternion.Euler(17f, 0, 0), Concrete); Solid(c, -36f, 20f, 2.5f, 1.2f, 4.4f);
        Tank(c, -50f, 26f, 2.4f, 1.3f, 2f, SteelGreen); Bales(c, 52f, 14f, 3, 3, 3); Sacks(c, 46f, 20f, 8);
        for (int i = 0; i < 6; i++) Lamp(c, V(-46f + i * 18f, 5.5f, -14f + (i % 2) * 0.5f), Quaternion.identity, true);
        // the race track beside the market: white rails on an oval, finish arch
        Vector3 o = Local(p, 1500f, 235f, p.mapCentre); Vector3[] pr = new Vector3[2]; o.y = c.ground(o);
        for (int i = 0; i <= 56; i++)
        {
            float t = i / 56f * Mathf.PI * 2f; Vector3 e = V(Mathf.Cos(t) * 62f, 0, Mathf.Sin(t) * 38f), ic = V(Mathf.Cos(t) * 52f, 0, Mathf.Sin(t) * 28f);
            Vector3 A = o + e, B = o + ic; A.y = c.ground(A); B.y = c.ground(B);
            if (i > 0) { c.m.AddQuad(Dye(LookMat.Sand, 0.7f, 0.5f, 0.33f), pr[1] + Vector3.up * 0.08f, B + Vector3.up * 0.08f, A + Vector3.up * 0.08f, pr[0] + Vector3.up * 0.08f); Beam(c.m, pr[0] + Vector3.up * 1.05f, A + Vector3.up * 1.05f, 0.09f, Lime); Beam(c.m, pr[1] + Vector3.up * 1.05f, B + Vector3.up * 1.05f, 0.09f, Lime); }
            c.m.Box(A, V(0.09f, 1.1f, 0.09f), Quaternion.identity, Lime); c.m.Box(B, V(0.09f, 1.1f, 0.09f), Quaternion.identity, Lime); pr[0] = A; pr[1] = B;
        }
    }

    private static void DateFactory(Ctx c)
    {
        Ground(c, 42f, Concrete); YardWall(c, 38f, 24f, -36f, 5f, 2f, SheetCream, Steel);
        // saw-tooth roof over the hall
        c.m.Box(V(-4f, 0, -20f), V(48f, 6.4f, 18f), Quaternion.identity, SheetCream); c.m.Box(V(-4f, 0, -20f), V(48.3f, 1f, 18.3f), Quaternion.identity, Concrete); Solid(c, -4f, -20f, 48f, 8.6f, 18f);
        for (int i = 0; i < 8; i++) { float x = -28f + i * 6f; Vector3 a = V(x, 6.4f, -29f), b = V(x, 6.4f, -11f), t0 = V(x, 8.6f, -29f), t1 = V(x, 8.6f, -11f), e0 = V(x + 6f, 6.4f, -29f), e1 = V(x + 6f, 6.4f, -11f); c.m.AddQuad(Glass, b, t1, t0, a); c.m.AddQuad(SheetCream, e0, t0, t1, e1); c.m.AddTri(SheetCream, b, e1, t1); c.m.AddTri(SheetCream, a, t0, e0); c.m.AddTri(SheetCream, t1, e1, b); }
        for (int i = 0; i < 3; i++) { float x = -18f + i * 13f; Box(c, x, 1.1f, -10.95f, 3.4f, 3.4f, 0.1f, Dark); Box(c, x, 4.5f, -10.6f, 4.4f, 0.3f, 1.6f, SheetRed); Box(c, x, 0, -10f, 3.6f, 1.1f, 2f, Concrete); foreach (float s in new[] { -1.4f, 1.4f }) Box(c, x + s, 0.5f, -8.95f, 0.3f, 0.6f, 0.2f, Rubber); Lamp(c, V(x, 4.2f, -9.6f), Quaternion.identity, false); }
        Box(c, -4f, 5f, -10.9f, 13f, 1.3f, 0.14f, Paint(0.85f, 0.45f, 0.1f)); Box(c, -8.6f, 5.15f, -10.8f, 0.3f, 1f, 0.1f, Paint(0.9f, 0.88f, 0.8f)); c.m.Dome(V(-8.6f, 6.15f, -10.75f), 0.5f, Paint(0.2f, 0.45f, 0.2f), false);
        c.m.Box(V(28f, 0, -20f), V(12f, 6f, 10f), Quaternion.identity, Lime); Box(c, 28f, 6f, -20f, 12.4f, 0.3f, 10.4f, Steel); Box(c, 28f, 0, -14.95f, 3f, 3f, 0.12f, Steel); Solid(c, 28f, -20f, 12f, 6.3f, 10f);
        for (int i = 0; i < 3; i++) for (int k = 0; k < 4; k++) { float x = -28f + i * 6f, z = 2f + k * 4f; for (int l = 0; l < 4; l++) { Box(c, x, 0.35f + l * 0.42f, z, 2f, 0.05f, 1f, WoodPale); Box(c, x, 0.4f + l * 0.42f, z, 1.9f, 0.05f, 0.9f, Paint(0.4f, 0.18f, 0.07f, 0.35f)); } foreach (float s in new[] { -1f, 1f }) { Box(c, x + s, 0, z - 0.45f, 0.06f, 1.8f, 0.06f, Steel); Box(c, x + s, 0, z + 0.45f, 0.06f, 1.8f, 0.06f, Steel); } }
        Crates(c, 6f, -6f, 9); Crates(c, 9f, -6f, 12); Crates(c, 12.5f, -6.4f, 6); Box(c, 18f, 0.02f, 8f, 3.2f, 0.08f, 11f, Steel); Box(c, 22.5f, 0, 10f, 3f, 2.8f, 3f, SheetCream); Box(c, 22.5f, 1.2f, 11.52f, 2.2f, 1f, 0.05f, Glass); Solid(c, 22.5f, 10f, 3f, 2.8f, 3f);
        Forklift(c, 2f, 4f, 30f); foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 30f, 6f, 18f), Quaternion.identity, true);
    }
    private static void Forklift(Ctx c, float x, float z, float yaw)
    {
        var q = Y(yaw); Vector3 o = V(x, 0, z); var y = Paint(0.85f, 0.6f, 0.1f); c.m.Box(o + q * V(0, 0.35f, -0.4f), V(1.1f, 0.9f, 1.7f), q, y); c.m.Box(o + q * V(0, 0.4f, -1.2f), V(1.1f, 1.1f, 0.4f), q, SteelDark);
        foreach (float s in new[] { -0.5f, 0.5f }) { foreach (float d in new[] { -0.9f, 0.4f }) c.m.Box(o + q * V(s, 1.2f, d), V(0.07f, 1.1f, 0.07f), q, SteelDark); c.m.Box(o + q * V(s * 0.7f, 0, 0.75f), V(0.1f, 2.4f, 0.12f), q, SteelDark); c.m.Box(o + q * V(s * 0.6f, 0.12f, 1.4f), V(0.13f, 0.05f, 1.2f), q, Steel); foreach (float d in new[] { -0.9f, 0.3f }) c.m.Cylinder(o + q * V(s * 1.2f - 0.1f, 0.3f, d), 0.3f, 0.2f, 12, q * Quaternion.Euler(0, 0, -90f), Rubber); }
        c.m.Box(o + q * V(0, 2.3f, -0.25f), V(1.15f, 0.08f, 1.5f), q, y); c.m.Box(o + q * V(0, 1.25f, -0.4f), V(0.5f, 0.12f, 0.5f), q, Rubber); Solid(c, x, z, 1.3f, 2.3f, 2.6f, yaw);
    }

    private static void RestStop(Ctx c)
    {
        Slab(c, 0, 10f, 104f, 46f, Asphalt, 0.07f); Slab(c, 0, -26f, 104f, 28f, Yard(false), 0.05f);
        MosqueSmall(c, -38f, -22f, 11f, 9f, 5f, 0f, Lime, Gypsum, true); Minaret(c, -29.5f, -24f, 2.6f, 14f, true, Lime, Gypsum);
        // restaurant with a shaded front
        c.m.Box(V(-8f, 0, -24f), V(18f, 4.2f, 10f), Quaternion.identity, Pastel(0)); Box(c, -8f, 4.2f, -24f, 18.6f, 0.5f, 10.6f, Concrete); Box(c, -8f, 3f, -16.5f, 18f, 0.14f, 5f, SheetRed); for (int i = 0; i < 5; i++) Box(c, -16.6f + i * 4.3f, 0, -14.3f, 0.14f, 3f, 0.14f, SteelDark); Solid(c, -8f, -24f, 18f, 4.6f, 10f);
        for (int i = 0; i < 4; i++) Window(c, V(-8f, 0, -24f), Quaternion.identity, -6.6f + i * 4.4f, 1f, 5f, 2.4f, 1.7f, SteelDark, Glass); DoorAt(c, V(-8f, 0, -24f), Quaternion.identity, 0f, 5.02f, 1.6f, 2.3f, Door(1), Concrete);
        if (SponsorSlots.On("coffee.shop")) { Box(c, -8f, 4.7f, -18.9f, 5.4f, 1.44f, 0.14f, SteelDark); SponsorWorld.Face("coffee.shop", V(-8f, 5.42f, -18.82f), 0f, 5.2f, 1.3f); } else Box(c, -8f, 4.75f, -18.9f, 9f, 1.3f, 0.2f, Glow(0.95f, 0.45f, 0.12f)); for (int i = 0; i < 4; i++) TeaTable(c, -14.5f + i * 4.3f, -16.6f, 3); Cyl(c, -1f, 4.2f, -27f, 0.25f, 2.4f, SteelDark, 8);
        // tyre shop, small shop
        Shed(c, 14f, -24f, 9f, 7f, 4.2f, 0f, Sheet, SheetBlue, 1, SheetBlue); for (int i = 0; i < 4; i++) Tyres(c, 9.6f + i * 1.1f, -18.6f, 5 - i); Tyres(c, 19.6f, -18.4f, 3);
        c.m.Box(V(28f, 0, -24f), V(9f, 3.6f, 7f), Quaternion.identity, Pastel(1)); Box(c, 28f, 3.6f, -24f, 9.5f, 0.4f, 7.5f, Concrete); Window(c, V(28f, 0, -24f), Quaternion.identity, 2f, 0.9f, 3.5f, 3f, 1.8f, SteelDark, Glass); DoorAt(c, V(28f, 0, -24f), Quaternion.identity, -2.4f, 3.52f, 1.2f, 2.2f, Door(2), Concrete); Solid(c, 28f, -24f, 9f, 4f, 7f); Crates(c, 25f, -19f, 8); Barrel(c, 33.4f, -19.6f, SheetBlue); SponsorWorld.Face("market.shop", V(28f, 3.15f, -20.48f), 0f, 2.4f, 0.6f); SponsorWorld.Cooler(V(32.05f, 0f, -20.15f), 0f); SponsorWorld.WaterPacks(V(27.4f, 0f, -20.2f), 0f, 3, 2);
        Stall(c, 41f, -14f, 0f, 1); Stall(c, 46f, -14f, 0f, 2);
        for (int i = 0; i < 7; i++) Slab(c, -46f + i * 5f, 22f, 0.16f, 18f, Gypsum, 0.09f);
        for (int i = 0; i < 4; i++) Truck(c, -43.5f + i * 5f + (i > 1 ? 5f : 0f), 22f, 180f, i); c.Model("v:sedan_old", -23.5f, 24f, 180f); c.Model("v:pickup_double", -18.5f, 23f, 180f); c.Model("v:suv", 33f, 20f, 205f);
        Cyl(c, 44f, 0, 28f, 0.28f, 12f, Steel, 10); Box(c, 44f, 9.2f, 28f, 5.4f, 3.4f, 0.4f, Glow(0.2f, 0.75f, 0.55f)); if (!SponsorWorld.Face("market.shop", V(44f, 10.9f, 28.21f), 0f, 5.2f, 1.3f)) Box(c, 44f, 10.2f, 28.25f, 3.4f, 1.1f, 0.1f, Paint(0.95f, 0.92f, 0.85f)); Solid(c, 44f, 28f, 0.7f, 12f, 0.7f);
        for (int i = 0; i < 6; i++) Lamp(c, V(-48f + i * 19f, 6.5f, 2f), Quaternion.identity, true);
        Bench(c, -30f, -14f, 0f, Wood);
    }
    /// <summary>A parked road truck (box body on a cab, own simple shape) facing +z of yaw.</summary>
    public static void Truck(Ctx c, float x, float z, float yaw, int k)
    {
        if (c.Model(k % 4 == 2 ? "v:water_tanker" : "v:truck_half", x, z, yaw)) { Solid(c, x, z, 2f, 2.4f, k % 4 == 2 ? 6.6f : 5f, yaw); return; }
        var q = Y(yaw); Vector3 o = V(x, 0, z); var cab = k % 3 == 0 ? Paint(0.75f, 0.72f, 0.62f, 0.5f) : k % 3 == 1 ? Paint(0.16f, 0.32f, 0.5f, 0.5f) : Paint(0.6f, 0.2f, 0.12f, 0.5f);
        c.m.Box(o + q * V(0, 0.75f, -1f), V(1f, 0.3f, 9.4f), q, SteelDark); Taper(c.m, o + q * V(0, 0.8f, 3.6f), 2.4f, 2f, 2.3f, 0.12f, q, cab); c.m.Box(o + q * V(0, 1.9f, 4.55f), V(2.1f, 0.85f, 0.1f), q, Glass); foreach (float s in new[] { -1.17f, 1.17f }) c.m.Box(o + q * V(s, 1.9f, 3.8f), V(0.06f, 0.75f, 0.9f), q, Glass);
        c.m.Box(o + q * V(0, 0.6f, 4.65f), V(2.4f, 0.4f, 0.2f), q, Steel); c.m.Box(o + q * V(0, 1.1f, 4.6f), V(1.5f, 0.6f, 0.1f), q, SteelDark); foreach (float s in new[] { -0.95f, 0.95f }) { c.m.Box(o + q * V(s, 1.15f, 4.62f), V(0.32f, 0.3f, 0.1f), q, Paint(0.9f, 0.88f, 0.75f, 0.8f)); c.m.Box(o + q * V(s * 1.4f, 1.9f, 4.4f), V(0.12f, 0.6f, 0.2f), q, SteelDark); }
        if (k % 2 == 0) { c.m.Box(o + q * V(0, 1.1f, -1.9f), V(2.5f, 2.6f, 7.4f), q, k % 3 == 0 ? Sheet : SheetCream); } else { c.m.Box(o + q * V(0, 1.05f, -1.9f), V(2.5f, 0.15f, 7.4f), q, WoodPale); foreach (float s in new[] { -1.2f, 1.2f }) c.m.Box(o + q * V(s, 1.2f, -1.9f), V(0.08f, 0.9f, 7.4f), q, WoodPale); for (int i = 0; i < 6; i++) c.m.Box(o + q * V((i % 2 - 0.5f) * 1.15f, 1.2f, -4.6f + (i / 2) * 2.5f), V(1.1f, 1.5f, 2.4f), q, Hay); }
        foreach (float d in new[] { 3.4f, -3f, -4.3f }) foreach (float s in new[] { -1.2f, 0.9f }) c.m.Cylinder(o + q * V(s, 0.52f, d), 0.52f, 0.32f, 14, q * Quaternion.Euler(0, 0, -90f), Rubber);
        Solid(c, x + (q * V(0, 0, -0.6f)).x, z + (q * V(0, 0, -0.6f)).z, 2.6f, 3.6f, 10.4f, yaw);
    }

    private static void WadiDam(Ctx c, WorldPoi p)
    {
        Ground(c, 34f, Gravel);
        // the wall stands across the wadi west of the yard: straight crest, battered face, spillway steps, gate house
        Vector3 a = Local(p, -1729f, -530f, p.mapCentre), b = Local(p, -1729f, -680f, p.mapCentre), d = (b - a).normalized; float len = (b - a).magnitude; var q = Quaternion.LookRotation(d); Vector3 down = Local(p, -1700f, -600f, p.mapCentre) - Local(p, -1729f, -600f, p.mapCentre); down.Normalize();
        for (float s = 0; s < len - 0.1f; s += 6f)
        {
            Vector3 o = a + d * (s + 3f); float g = -7f, top = 9.5f; bool spill = Mathf.Abs(s + 3f - len * 0.5f) < 6f; if (spill) top = 7.4f;
            c.m.Box(o + Vector3.up * g, V(4.4f, top - g, 6.02f), q, Limestone);
            Vector3 f0 = o + down * 2.2f; float side = 3.02f; c.m.AddQuad(spill ? Concrete : Stone, f0 + d * side + Vector3.up * top, f0 - d * side + Vector3.up * top, f0 - d * side + down * 9f + Vector3.up * g, f0 + d * side + down * 9f + Vector3.up * g); c.m.AddQuad(spill ? Concrete : Stone, f0 - d * side + Vector3.up * top, f0 + d * side + Vector3.up * top, f0 + d * side + down * 9f + Vector3.up * g, f0 - d * side + down * 9f + Vector3.up * g);
            if (!spill) foreach (float w in new[] { -2f, 2f }) c.m.Box(o + down * w + Vector3.up * top, V(0.3f, 1f, 6.02f), q, Stone);
            c.cols.Add(new WorldCollider(o + Vector3.up * (g + top) * 0.5f, V(4.6f, top - g, 6.1f), q.eulerAngles.y));
            for (int k = 0; k < 4; k++) { float x0 = 2.2f + k * 1.6f, y = top - (x0 + 0.8f - 2.2f) / 9f * (top - g); c.cols.Add(new WorldCollider(o + down * (x0 + 0.8f) + Vector3.up * (g + y) * 0.5f, V(1.6f, y - g, 6.1f), q.eulerAngles.y)); }   // the battered face
        }
        Vector3 h = a + d * (len * 0.5f + 12f); h.y = 9.5f; c.m.Box(h, V(4f, 3.4f, 4f), q, Gypsum); c.m.Box(h + Vector3.up * 3.4f, V(4.8f, 0.3f, 4.8f), q, Concrete); c.m.Box(h + down * 2.02f + Vector3.up * 0.9f, V(0.08f, 1.2f, 1.6f), q, Glass); Lamp(c, h + down * 2.8f + Vector3.up * 2.6f, q, false);
        for (int i = 0; i < 5; i++) c.m.Box(Local(p, -1734f, -600f + i, p.mapCentre) + Vector3.up * (1f + i * 0f), V(0.1f, 0.1f, 0.1f), q, Lime);
        Vector3 gp = Local(p, -1733f, -590f, p.mapCentre); for (int i = 0; i < 9; i++) c.m.Box(gp + Vector3.up * i, V(0.3f, 1f, 0.3f), q, i % 2 == 0 ? Paint(0.8f, 0.15f, 0.1f) : Lime);
        // yard: gate wheel on its stand, keeper's hut, boat, bench
        NajdHouse(c, 16f, -14f, 6f, 5f, 3.5f, -60f, 1); Box(c, -6f, 0, -6f, 1f, 1f, 0.6f, Concrete); for (int i = 0; i < 12; i++) { float t = i * 30f * Mathf.Deg2Rad, t1 = (i + 1) * 30f * Mathf.Deg2Rad; Beam(c.m, V(-6f + Mathf.Cos(t) * 0.6f, 1.5f + Mathf.Sin(t) * 0.6f, -5.5f), V(-6f + Mathf.Cos(t1) * 0.6f, 1.5f + Mathf.Sin(t1) * 0.6f, -5.5f), 0.07f, SheetRed); if (i % 3 == 0) Beam(c.m, V(-6f, 1.5f, -5.5f), V(-6f + Mathf.Cos(t) * 0.6f, 1.5f + Mathf.Sin(t) * 0.6f, -5.5f), 0.05f, SheetRed); }
        Boat(c, 6f, 0.3f, -18f, 3.6f, 70f, 1, false); Bench(c, 10f, 8f, 200f, Wood); Crates(c, 18f, -8f, 4); Lamp(c, V(-2f, 4f, 10f), Quaternion.identity, true); Rocks(c.m, V(0, 0, -4f), 32f, 26, c.rnd, Limestone);
    }

    /// <summary>Middle of the fire ring of the Red Sands camp (place space).</summary>
    public static readonly Vector3 CampFireSpot = new Vector3(1f, 0.16f, 0f);

    private static void RedDunes(Ctx c)
    {
        Tent(c, -12f, -12f, 9f, 4.6f, 2.6f, 30f, false); Tent(c, 2f, -17f, 9f, 4.6f, 2.6f, 0f, false); Tent(c, 15f, -10f, 9f, 4.6f, 2.6f, -35f, false);
        for (int i = 0; i < 12; i++) { var q = Y(i * 30f); c.m.Box(V(1f, 0, 0) + q * V(0, 0, 0.95f), V(0.45f, 0.28f + c.R * 0.1f, 0.35f), q, Stone); } Cyl(c, 1f, 0, 0, 0.8f, 0.1f, Dark, 12); for (int i = 0; i < 5; i++) c.m.Box(V(1f, 0.12f, 0), V(0.13f, 0.13f, 1.2f), Quaternion.Euler(12f, i * 36f, 0), Trunk);
        c.lamps.Add(V(1f, 1.4f, 0));   // the fire itself: OpenWorld puts an FxSource at CampFireSpot
        Slab(c, 1f, -5f, 6f, 5f, Carpet, 0.08f); Slab(c, -5f, 1f, 4f, 5f, Carpet, 0.08f); for (int i = 0; i < 6; i++) c.m.Box(Y(130f + i * 20f) * V(0, 0.08f, 6f) + V(1f, 0, 0), V(1.1f, 0.3f, 0.5f), Y(130f + i * 20f), Cloth(i % 2 == 0 ? 0 : 2));
        Slab(c, 2.6f, 1.4f, 1f, 0.7f, Steel, 0.14f, 30f); for (int i = 0; i < 3; i++) c.m.Cone(V(2.3f + i * 0.3f, 0.14f, 1.3f), 0.1f, 0.28f, 8, Paint(0.72f, 0.52f, 0.2f, 0.65f), 0.04f);
        Cyl(c, 7f, 0, 3f, 0.05f, 1f, Wood, 6); c.m.Box(V(7f, 1f, 3f), V(0.5f, 0.1f, 0.12f), Quaternion.identity, Cloth(3)); Barrel(c, -8f, -5f, SheetBlue); Barrel(c, -7.3f, -5.4f, SheetBlue); for (int i = 0; i < 7; i++) c.m.Cylinder(V(9f + (i % 3) * 0.22f, 0.1f + i / 3 * 0.2f, -3f), 0.1f, 1.2f, 7, Quaternion.Euler(90f, 20f, 0), Trunk);
        for (int i = 0; i < 4; i++) { Vector3 h = Y(45f + i * 90f) * V(0, 0, 13f) + Vector3.up * 2.2f; Lamp(c, h, Quaternion.identity, true); }
        for (int i = 0; i < 8; i++) { var q = Y(100f + i * 14f); c.m.Box(q * V(0, 0, 25f), V(2.6f, 1.5f, 0.06f), q, Mat); c.m.Box(q * V(1.3f, 0, 25f), V(0.08f, 1.7f, 0.08f), q, Wood); }
        foreach (float s in new[] { -2f, 2f }) { Cyl(c, 24f + s, 0, 22f, 0.05f, 3f, Steel, 6); c.m.Box(V(24f + s + 0.35f, 2.4f, 22f), V(0.7f, 0.5f, 0.03f), Quaternion.identity, Cloth(0)); }
    }

    private static void Quarry(Ctx c)
    {
        Ground(c, 52f, Dye(LookMat.Gravel, 0.78f, 0.7f, 0.58f));
        // three cut benches along the back
        for (int k = 0; k < 3; k++) for (int i = 0; i < 9; i++) { float a = 118f + i * 15.5f; var q = Y(a); Vector3 o = q * V(0, 0, 47f + k * 7f); float h = (k + 1) * 6.2f + c.R * 1.2f; c.m.Box(o, V(14.5f + k * 2f, h, 8f), q, k == 1 ? Dye(LookMat.Rock, 0.72f, 0.6f, 0.46f) : Limestone); if (k == 0) c.cols.Add(new WorldCollider(o + Vector3.up * h * 0.5f, V(14.5f, h, 8f), a)); for (int d = 0; d < 4; d++) c.m.Box(o + q * V(-5f + d * 3.2f, h - 2.4f, -4.03f), V(0.1f, 2.2f, 0.05f), q, Dark); }
        // crusher with a conveyor and three piles
        Box(c, -8f, 0, -12f, 8f, 1f, 4.6f, Concrete); Box(c, -8f, 1f, -12f, 6f, 3f, 4f, Paint(0.8f, 0.58f, 0.12f)); c.m.Cone(V(-8f, 4f, -12f), 1.6f, 1.8f, 4, SteelDark, 3f); Solid(c, -8f, -12f, 8f, 5.6f, 4.6f);
        Beam(c.m, V(-4f, 1.6f, -12f), V(9f, 6f, -12f), 0.7f, SteelDark); foreach (float t in new[] { 0.35f, 0.7f, 0.95f }) { Vector3 e = Vector3.Lerp(V(-4f, 1.6f, -12f), V(9f, 6f, -12f), t); foreach (float s in new[] { -0.6f, 0.6f }) Box(c, e.x, 0, e.z + s, 0.14f, e.y, 0.14f, Steel); }
        c.m.Cone(V(10.4f, 0, -12f), 5.2f, 4.2f, 18, Gravel, 0.3f); c.m.Cone(V(22f, 0, -6f), 4.6f, 3.4f, 16, Limestone, 0.4f); c.m.Cone(V(24f, 0, -18f), 4.2f, 3f, 16, Dye(LookMat.Sand, 0.8f, 0.74f, 0.62f), 0.2f); Solid(c, 10.4f, -12f, 6.5f, 3f, 6.5f); Solid(c, 22f, -6f, 5.6f, 2.6f, 5.6f); Solid(c, 24f, -18f, 5f, 2.4f, 5f);
        Box(c, 0f, 0.02f, 16f, 3.4f, 0.1f, 11f, Steel); c.m.Box(V(7f, 0, 16f), V(4f, 2.8f, 3.2f), Quaternion.identity, SheetCream); Box(c, 7f, 2.8f, 16f, 4.6f, 0.15f, 3.8f, SheetRust); Window(c, V(7f, 0, 16f), Y(-90f), 0, 1f, 2f, 1.2f, 1f, SteelDark, Glass); Solid(c, 7f, 16f, 4f, 2.9f, 3.2f);
        for (int i = 0; i < 9; i++) c.m.Box(V(-24f + (i % 3) * 2.3f, (i / 6) * 1.2f, 2f + (i / 3 % 2) * 1.8f), V(2f, 1.15f, 1.5f), Y(c.R * 5f), Limestone); Solid(c, -21.7f, 2.9f, 7f, 2f, 3.6f);
        Tank(c, -30f, 14f, 2.6f, 1.2f, 1.8f, SheetRust); Truck(c, 16f, 18f, 200f, 1); foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 18f, 6f, 6f), Quaternion.identity, true); Rocks(c.m, V(0, 0, 0), 48f, 40, c.rnd, Limestone);
    }

    // ------------------------------------------------------------------ Delta

    private static void Arches(Ctx c, Vector3 a, Vector3 b, float deckY, float wide, float waterY, float bed, int n)
    {
        // a deck on n brick arches from a to b (local); piers with rounded cutwaters, limestone rings and string course
        Vector3 d = b - a; float len = d.magnitude; d /= len; var q = Quaternion.LookRotation(d); Vector3 side = q * Vector3.right; float span = len / n, pier = span * 0.24f, r = (span - pier) * 0.5f, crown = deckY - 0.9f, spring = crown - r;
        c.m.Box((a + b) * 0.5f + Vector3.up * (deckY - 0.5f), V(wide - 0.3f, 0.5f, len), q, Limestone); c.m.Box((a + b) * 0.5f + Vector3.up * deckY, V(wide - 1f, 0.06f, len), q, Asphalt);   // the slab ends behind the brick face: in one plane with it the two flickered
        c.cols.Add(new WorldCollider((a + b) * 0.5f + Vector3.up * (deckY - 0.45f), V(wide, 1f, len), q.eulerAngles.y));
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 f = side * (s * wide * 0.5f); c.m.Box((a + b) * 0.5f + f + Vector3.up * deckY, V(0.35f, 0.95f, len), q, BrickOld); c.m.Box((a + b) * 0.5f + f + Vector3.up * (deckY + 0.95f), V(0.55f, 0.14f, len), q, Limestone); c.cols.Add(new WorldCollider((a + b) * 0.5f + f + Vector3.up * (deckY + 0.5f), V(0.4f, 1f, len), q.eulerAngles.y));
            for (int i = 0; i < n; i++)
            {
                Vector3 m = a + d * (span * (i + 0.5f)) + f; const int seg = 10;
                for (int k = 0; k < seg; k++)
                {   // the wall above the arch, and the ring
                    float t0 = Mathf.PI * k / seg, t1 = Mathf.PI * (k + 1) / seg; Vector3 p0 = m + d * (-Mathf.Cos(t0) * r) + Vector3.up * (spring + Mathf.Sin(t0) * r), p1 = m + d * (-Mathf.Cos(t1) * r) + Vector3.up * (spring + Mathf.Sin(t1) * r), u0 = V(p0.x, deckY, p0.z), u1 = V(p1.x, deckY, p1.z);
                    if (s > 0) c.m.AddQuad(BrickOld, p0, u0, u1, p1); else c.m.AddQuad(BrickOld, p1, u1, u0, p0);
                    Vector3 e0 = m + d * (-Mathf.Cos(t0) * (r + 0.4f)) + Vector3.up * (spring + Mathf.Sin(t0) * (r + 0.4f)) + side * s * 0.06f, e1 = m + d * (-Mathf.Cos(t1) * (r + 0.4f)) + Vector3.up * (spring + Mathf.Sin(t1) * (r + 0.4f)) + side * s * 0.06f, i0 = p0 + side * s * 0.06f, i1 = p1 + side * s * 0.06f;
                    if (s > 0) c.m.AddQuad(Limestone, i0, e0, e1, i1); else c.m.AddQuad(Limestone, i1, e1, e0, i0);
                    c.m.Note((V(p0.x, 0, p0.z) + V(p1.x, 0, p1.z)) * 0.5f + Vector3.up * Mathf.Min(p0.y, p1.y), q, 0.2f, (p1 - p0).magnitude * 0.5f, 0.2f, (p1 - p0).magnitude * 0.5f, deckY - Mathf.Min(p0.y, p1.y), BrickOld);
                    if (s > 0) c.m.AddQuad(BrickOld, p1, p1 - f * 2f, p0 - f * 2f, p0);   // the vault
                }
            }
        }
        for (int i = 0; i <= n; i++)
        {
            Vector3 o = a + d * (span * i); c.m.Box(o + Vector3.up * bed, V(wide, spring - bed - 0.1f, pier), q, BrickOld); c.m.Box(o + Vector3.up * (spring - 0.3f), V(wide + 0.5f, 0.35f, pier + 0.4f), q, Limestone);
            foreach (float s in new[] { -1f, 1f }) { Vector3 e = o + side * (s * wide * 0.5f); c.m.Cylinder(e + Vector3.up * bed, pier * 0.5f, spring - bed + 0.1f, 10, Quaternion.identity, Limestone); c.m.Box(e + Vector3.up * (spring - 0.2f), V(0.4f, deckY - spring + 0.2f, pier * 0.8f), q, BrickOld);
                // the wall behind the pilaster closes the gap up to the arches on both sides
                Vector3 w0 = e - d * (pier * 0.5f + 0.02f) + Vector3.up * (spring - 0.15f), w1 = e + d * (pier * 0.5f + 0.02f) + Vector3.up * (spring - 0.15f), up = Vector3.up * (deckY - spring + 0.15f); if (s > 0) c.m.AddQuad(BrickOld, w0, w0 + up, w1 + up, w1); else c.m.AddQuad(BrickOld, w1, w1 + up, w0 + up, w0); }
            if (i < n && i % 2 == 0) foreach (float s in new[] { -1f, 1f }) { Vector3 e = o + d * span * 0.5f + side * (s * wide * 0.5f); Lamp(c, e + Vector3.up * (deckY + 4.2f), q, false); c.m.Box(e + Vector3.up * (deckY + 1f), V(0.14f, 3.1f, 0.14f), q, SteelDark); }
            if (i < n) { Vector3 g = o + d * span * 0.5f + side * (-wide * 0.5f + 0.7f); c.m.Box(g + Vector3.up * (waterY - 0.5f), V(0.2f, 2f, span - pier), q, SteelGreen); }
        }
    }

    private static void TowerSquare(Ctx c, Vector3 o, Quaternion q, float s, float h, Material wall, Material trim)
    {
        c.m.Box(o, V(s, h, s), q, wall);
        for (int i = 0; i < 4; i++) { var e = q * Y(45f + i * 90f); c.m.Box(o + e * V(0, 0, s * 0.7f), V(0.9f, h + 0.6f, 0.9f), q, trim); var f = q * Y(i * 90f); foreach (float y in new[] { h * 0.28f, h * 0.62f }) { c.m.Box(o + f * V(0, y, s * 0.5f + 0.02f), V(1.3f, 2f, 0.08f), f, Dark); c.m.AddTri(Dark, o + f * V(0.65f, y + 2f, s * 0.5f + 0.06f), o + f * V(0, y + 2.9f, s * 0.5f + 0.06f), o + f * V(-0.65f, y + 2f, s * 0.5f + 0.06f)); c.m.Box(o + f * V(0, y - 0.2f, s * 0.5f + 0.05f), V(1.8f, 0.2f, 0.3f), f, trim); } for (float u = -s * 0.5f + 0.5f; u < s * 0.5f; u += 1.15f) c.m.Box(o + f * V(u, h + 0.5f, s * 0.5f + 0.1f), V(0.62f, 0.9f, 0.4f), f, trim); }
        c.m.Box(o + Vector3.up * h, V(s + 0.7f, 0.5f, s + 0.7f), q, trim); c.m.Box(o + Vector3.up * h * 0.5f, V(s + 0.3f, 0.25f, s + 0.3f), q, trim); c.lamps.Add(o + Vector3.up * (h * 0.4f) + q * V(0, 0, s));
    }

    private static void Barrage(Ctx c, WorldPoi p)
    {
        Slab(c, 0, 0, 64f, 52f, Dye(LookMat.Grass, 0.32f, 0.44f, 0.2f), 0.06f); Slab(c, 0, 20f, 7f, 44f, Yard(true), 0.08f);
        float water = -1.2f - p.mapPos.y, bed = -3.4f - p.mapPos.y; Vector3 a = Local(p, -1566f, 200f, p.mapCentre), b = Local(p, -1738f, 200f, p.mapCentre); var q = Quaternion.LookRotation((b - a).normalized);
        Arches(c, a, b, 1.6f, 9f, water, bed, 12);
        foreach (float t in new[] { 0.0f, 1f / 3f, 2f / 3f }) TowerSquare(c, Vector3.Lerp(a, b, t) + q * V(7.4f, bed, 0), q, 6f, 13f - bed, BrickOld, Limestone);
        // the lawn on the east bank: keeper's house, figs, benches, railing, kiosk, winch wheels
        Slab(c, (a.x) * 0.55f, a.z * 0.55f, 8f, a.magnitude * 0.9f, Asphalt, 0.09f, Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg);
        DeltaHouse(c, 24f, -18f, 9f, 7f, 1, -30f, 0, true); for (int i = 0; i < 5; i++) Bench(c, -10f + i * 5f, 14f, 180f, SteelGreen);
        for (int i = 0; i < 4; i++) { float x = 14f + (i % 2) * 12f, z = -2f + (i / 2) * 16f; Fig(c, x, z, 7.5f, 4.2f); }
        Stall(c, 10f, 22f, 180f, 1); TeaTable(c, 5f, 24f, 3); foreach (float s in new[] { -4.5f, 4.5f }) for (int i = 0; i < 3; i++) Lamp(c, V(s, 4.2f, 6f + i * 12f), Quaternion.identity, true);
        for (int i = 0; i < 3; i++) Boat(c, Local(p, -1579f, 170f - i * 9f, p.mapCentre).x, water - 0.05f, Local(p, -1579f, 170f - i * 9f, p.mapCentre).z, 4.4f, 20f + i * 30f, i, false);
        Rail(c, -22f, -22f, 30f, -26f, 1f, SteelGreen);
    }
    /// <summary>A big round-crowned fig / sycamore of leaf blobs on a branching trunk.</summary>
    public static void Fig(Ctx c, float x, float z, float h, float r)
    {
        if (c.Model("t:Sidr", x, z, 0f, h)) return;
        c.m.Cone(V(x, 0, z), r * 0.16f, h * 0.45f, 9, LookLibrary.Tinted(LookMat.Bark, Color.white), r * 0.1f); Solid(c, x, z, r * 0.3f, h * 0.5f, r * 0.3f);
        for (int i = 0; i < 6; i++) { var q = Y(i * 60f + c.R * 25f); Vector3 e = V(x, h * 0.62f, z) + q * V(0, c.R * h * 0.12f, r * 0.62f); Beam(c.m, V(x, h * 0.36f, z), e, r * 0.07f, LookLibrary.Tinted(LookMat.Bark, Color.white)); c.m.Dome(e, r * (0.42f + c.R * 0.12f), Dye(LookMat.Grass, 0.2f + c.R * 0.03f, 0.33f, 0.13f), false); }
        c.m.Dome(V(x, h * 0.76f, z), r * 0.62f, Dye(LookMat.Grass, 0.23f, 0.37f, 0.15f), false);
    }

    private static void BridgeCafe(Ctx c)
    {
        Ground(c, 25f, Yard(true)); Fig(c, 0, -4f, 14f, 10.5f);
        c.m.Box(V(-13f, 0, -10f), V(9f, 3.3f, 5.4f), Y(55f), Pastel(1)); c.m.Box(V(-13f, 3.3f, -10f), V(9.6f, 0.25f, 6f), Y(55f), Concrete); Solid(c, -13f, -10f, 9f, 3.4f, 5.4f, 55f); DoorAt(c, V(-13f, 0, -10f), Y(55f), -2.4f, 2.7f, 1.2f, 2.2f, Door(2), Gypsum); Window(c, V(-13f, 0, -10f), Y(55f), 1.6f, 1f, 2.7f, 3f, 1.5f, Door(2), Dark);
        for (int i = 0; i < 10; i++) c.m.Box(V(-13f, 2.95f, -10f) + Y(55f) * V(-4f + i * 0.9f, 0, 4.1f), V(0.9f, 0.05f, 3f), Y(55f) * Quaternion.Euler(10f, 0, 0), i % 2 == 0 ? Cloth(0) : Cream);
        for (int i = 0; i < 4; i++) { Vector3 t = V(0, 0, -4f) + Y(300f + i * 45f) * V(0, 0, 6.5f + (i % 2)); TeaTable(c, t.x, t.z, 2 + i % 2); }
        for (int i = 0; i < 3; i++) { Jar(c, 5f + i * 0.7f, -8f, 1.3f); Cyl(c, 4.6f - i * 0.2f, 0, 3f + i * 1.6f, 0.12f, 0.35f, Glass, 8); c.m.Cone(V(4.6f - i * 0.2f, 0.35f, 3f + i * 1.6f), 0.06f, 0.5f, 6, Paint(0.7f, 0.5f, 0.2f, 0.6f), 0.03f); }
        for (int i = 0; i < 12; i++) { Vector3 e = V(0, 4.1f + 0.25f * Mathf.Cos(i * 1.4f), -4f) + Y(i * 30f) * V(0, 0, 7.6f); c.m.Dome(e, 0.1f, Glow(1f, 0.75f, 0.4f), false); if (i % 4 == 0) c.lamps.Add(e); }
        // arched footbridge over the ditch, microbus stand
        for (int i = 0; i < 9; i++) { float t = i / 8f, y = Mathf.Sin(t * Mathf.PI) * 1.1f; c.m.Box(V(16f, y - 0.35f, -8f + i * 1.05f), V(2.6f, 0.4f, 1.1f), Quaternion.identity, BrickOld); foreach (float s in new[] { -1.25f, 1.25f }) c.m.Box(V(16f + s, y, -8f + i * 1.05f), V(0.2f, 0.75f, 1.1f), Quaternion.identity, Limestone); } Slab(c, 16f, -3.8f, 12f, 3.4f, WaterFlat, 0.08f);
        Slab(c, 6f, 19f, 16f, 5f, Gravel, 0.09f); Cyl(c, 14.5f, 0, 21f, 0.06f, 2.6f, Steel, 6); Box(c, 14.5f, 1.8f, 21f, 1.2f, 0.8f, 0.06f, Paint(0.1f, 0.35f, 0.6f)); Bench(c, 10f, 16f, 0f, Wood);
    }

    private static void Ferry(Ctx c, WorldPoi p)
    {
        Ground(c, 24f, Yard(true)); Vector3 west = Local(p, -1530f, -1100f, p.mapCentre); var q = Quaternion.LookRotation(west.normalized); float water = -1.2f - p.mapPos.y;
        float dist = west.magnitude; for (int i = 0; i < 10; i++) { float t = i / 9f; c.m.Box(west.normalized * Mathf.Lerp(24f, dist + 6f, t) + Vector3.up * (Mathf.Lerp(0f, water - 0.3f, Mathf.Clamp01((t - 0.5f) * 2f)) - 0.3f), V(6f, 0.36f, (dist - 16f) / 9f + 0.6f), q, Concrete); }
        // raft on its cable
        Vector3 raft = west.normalized * (dist + 13f); raft.y = water; c.m.Box(raft + Vector3.down * 0.35f, V(5.4f, 0.7f, 12f), q, SteelGreen); c.m.Box(raft + Vector3.up * 0.35f, V(5f, 0.08f, 11.8f), q, WoodPale); foreach (float s in new[] { -2.6f, 2.6f }) { Vector3 a = raft + q * V(s, 0.4f, -5.8f), b = raft + q * V(s, 0.4f, 5.8f); for (int i = 0; i < 7; i++) c.m.Box(Vector3.Lerp(a, b, i / 6f), V(0.08f, 1f, 0.08f), q, Steel); Beam(c.m, a + Vector3.up, b + Vector3.up, 0.07f, Steel); Beam(c.m, a + Vector3.up * 0.5f, b + Vector3.up * 0.5f, 0.05f, Steel); for (int i = 0; i < 4; i++) c.m.Cylinder(raft + q * V(s * 1.06f - 0.1f, -0.1f, -4f + i * 2.6f), 0.4f, 0.2f, 12, q * Quaternion.Euler(0, 0, -90f), Rubber); }
        Vector3 post = west.normalized * 26f + q * V(4.4f, 0, 0); c.m.Cylinder(post, 0.18f, 5f, 8, Quaternion.identity, SteelDark); c.cols.Add(new WorldCollider(post + Vector3.up * 2.5f, V(0.4f, 5f, 0.4f))); Vector3 far = west.normalized * (dist + 190f) + q * V(4.4f, 5f, 0); Beam(c.m, post + Vector3.up * 4.8f, raft + q * V(2.9f, 2.4f, 0), 0.04f, SteelDark); Beam(c.m, raft + q * V(2.9f, 2.4f, 0), far, 0.04f, SteelDark);
        c.m.Box(V(10f, 0, -4f), V(3.4f, 2.5f, 3.4f), Y(-30f), BrickRaw); c.m.Box(V(10f, 2.5f, -4f), V(4.2f, 0.25f, 4.2f), Y(-30f), Mat); DoorAt(c, V(10f, 0, -4f), Y(-30f), 0, 1.7f, 0.9f, 1.9f, Door(0), Wood); Solid(c, 10f, -4f, 3.4f, 2.7f, 3.4f, -30f);
        Cyl(c, 5f, 0, 6f, 0.07f, 2.2f, Wood, 6); Box(c, 5.3f, 2.1f, 6f, 0.7f, 0.08f, 0.08f, Wood); c.m.Cone(V(5.55f, 1.6f, 6f), 0.2f, 0.36f, 10, Paint(0.72f, 0.52f, 0.2f, 0.7f), 0.08f); Lamp(c, V(-6f, 3f, 8f), Quaternion.identity, true); Barrel(c, 13f, 0f, SheetBlue); Crates(c, 12f, 3f, 5); Bench(c, -4f, 12f, 160f, Wood);
    }

    private static void Island(Ctx c)
    {
        Ground(c, 30f, Yard(true));
        foreach (float s in new[] { -1f, 1f }) { var q = Y(s * 25f); Vector3 o = V(s * 11f, 0, -10f); c.m.Box(o, V(5f, 2.6f, 4f), q, Mat); Roof(c.m, o + Vector3.up * 2.6f, 5f, 6f, 1.5f, q * Y(90f), Hay, Mat); DoorAt(c, o, q, 0, 2.02f, 0.9f, 1.9f, WoodPale, Wood); c.homes.Add(c.doors[c.doors.Count - 1]); Solid(c, o.x, o.z, 5f, 3.4f, 4f, s * 25f); }
        // the sakia: a wooden wheel with clay pots over a brick well
        Vector3 w = V(-20f, 0, 8f); c.m.Cylinder(w, 2f, 0.7f, 16, Quaternion.identity, BrickOld, false); c.m.Disc(w + Vector3.up * 0.3f, 1.9f, 16, WaterFlat); Solid(c, w.x, w.z, 3.8f, 0.8f, 3.8f);
        for (int i = 0; i < 16; i++) { float t = i * Mathf.PI / 8f, t1 = (i + 1) * Mathf.PI / 8f; foreach (float s in new[] { -0.25f, 0.25f }) { Beam(c.m, w + V(Mathf.Cos(t) * 2f, 2.1f + Mathf.Sin(t) * 2f, s), w + V(Mathf.Cos(t1) * 2f, 2.1f + Mathf.Sin(t1) * 2f, s), 0.12f, Wood); if (i % 2 == 0) Beam(c.m, w + V(0, 2.1f, s), w + V(Mathf.Cos(t) * 2f, 2.1f + Mathf.Sin(t) * 2f, s), 0.1f, Wood); } c.m.Dome(w + V(Mathf.Cos(t) * 2.1f, 2.1f + Mathf.Sin(t) * 2.1f, 0), 0.2f, Dye(LookMat.Plaster, 0.6f, 0.38f, 0.26f), false); }
        Beam(c.m, w + V(0, 2.1f, -1.6f), w + V(0, 2.1f, 4f), 0.22f, Wood); foreach (float s in new[] { -1.6f, 1.4f }) Box(c, w.x, 0, w.z + s, 0.3f, 2.2f, 0.3f, Wood); Beam(c.m, w + V(0, 0.9f, 4f), w + V(5f, 1f, 4f), 0.16f, Wood); Cyl(c, w.x, 0, w.z + 4f, 0.14f, 2.3f, Wood, 8);
        Crates(c, 6f, -4f, 8); Jar(c, 3f, -8f, 1.2f); Jar(c, 3.7f, -8.2f, 1f); c.m.Dome(V(17f, 0, 4f), 1.1f, BrickRaw); Box(c, 17f, 0.1f, 5.05f, 0.5f, 0.45f, 0.1f, Dark); TeaTable(c, 0, 2f, 3); Lamp(c, V(0, 2.8f, -6f), Quaternion.identity, true);
        for (int i = 0; i < 40; i++) { float a = 100f + i * 6.4f, r = 27f + (i % 4) * 4.5f; Vector3 p = Y(a) * V(0, 0, r); if (Mathf.Abs(p.x + 20f) < 7f && Mathf.Abs(p.z - 8f) < 8f) continue; Banana(c, p.x, p.z); }
    }
    private static void Banana(Ctx c, float x, float z)
    {
        if (c.Model(c.R < 0.5f ? "m:Trees/Banana_1" : "m:Trees/Banana_2", x, z, c.R * 360f)) return;   // our own model; the cone with leaves only without it
        float h = 2.2f + c.R * 1f; c.m.Cone(V(x, 0, z), 0.16f, h, 7, Dye(LookMat.Bark, 0.4f, 0.42f, 0.22f), 0.1f); var leaf = Dye(LookMat.Grass, 0.26f, 0.45f, 0.14f); float y0 = c.R * 360f;
        for (int i = 0; i < 7; i++) { var q = Y(y0 + i * 51f); Vector3 o = V(x, h, z), a = o + q * V(0, 0.6f, 0.9f), b = o + q * V(0, 0.15f, 2f); foreach (float s in new[] { -0.32f, 0.32f }) { Vector3 e = a + q * V(s, -0.1f, 0); if (s < 0) { c.m.AddTri(leaf, o, e, a); c.m.AddTri(leaf, a, e, b); c.m.AddTri(leaf, a, e, o); c.m.AddTri(leaf, b, e, a); } else { c.m.AddTri(leaf, o, a, e); c.m.AddTri(leaf, a, b, e); c.m.AddTri(leaf, e, a, o); c.m.AddTri(leaf, e, b, a); } } }
    }

    private static void FishLake(Ctx c, WorldPoi p)
    {
        Ground(c, 60f, Yard(true)); Vector3 n = Local(p, p.mapX, p.mapZ + 100f, p.mapCentre).normalized; var q = Quaternion.LookRotation(n); Vector3 side = q * Vector3.right; float water = WorldPlan.LagoonWater - p.mapPos.y;
        for (int i = 0; i < 9; i++) { Vector3 o = -n * 6f + side * ((i % 5 - 2) * 15f + (i / 5) * 7f) - n * (i / 5) * 18f; if (Mathf.Abs(o.x) < 7f && o.z > 0f) continue; DeltaHouse(c, o.x, o.z, 8f, 7.5f, 1 + (i % 3 == 0 ? 1 : 0), q.eulerAngles.y + (i / 5 == 0 ? 0f : 180f), i, i % 3 != 2); }
        // stilt fish market and jetty over the water
        Vector3 mk = n * 62f + side * 18f; for (int i = 0; i < 12; i++) c.m.Cylinder(mk + side * ((i % 4) * 4.4f - 6.6f) + n * ((i / 4) * 3.6f - 3.6f) + Vector3.down * 2.6f, 0.14f, 6.4f, 7, Quaternion.identity, Trunk); c.m.Box(mk + Vector3.up * 0.3f, V(15f, 0.18f, 9f), q, WoodPale); c.cols.Add(new WorldCollider(mk + Vector3.up * 0.3f, V(15f, 0.3f, 9f), q.eulerAngles.y)); Roof(c.m, mk + Vector3.up * 3.7f, 10.4f, 16f, 1.7f, q * Y(90f), SheetRust, null); for (int i = 0; i < 4; i++) { Vector3 s = mk + side * (-5.4f + i * 3.6f) + Vector3.up * 0.45f; c.m.Box(s, V(2.6f, 0.8f, 1.1f), q, WoodPale); c.m.Box(s + Vector3.up * 0.8f, V(2.4f, 0.12f, 0.9f), q, Paint(0.75f, 0.82f, 0.86f, 0.6f)); for (int k = 0; k < 6; k++) c.m.Box(s + q * V(-1f + k * 0.4f, 0.92f, 0), V(0.12f, 0.07f, 0.45f), q * Y(k * 9f), Steel); }
        Vector3 j0 = n * 46f - side * 10f; c.m.Box(j0 + n * 24f + Vector3.up * 0.15f, V(2.5f, 0.16f, 50f), q, WoodPale); c.cols.Add(new WorldCollider(j0 + n * 24f + Vector3.up * 0.1f, V(2.5f, 0.3f, 50f), q.eulerAngles.y)); for (int i = 0; i < 11; i++) foreach (float s in new[] { -1.1f, 1.1f }) c.m.Cylinder(j0 + n * (i * 5f - 1f) + side * s + Vector3.down * 2.4f, 0.12f, 3.4f, 7, Quaternion.identity, Trunk);
        for (int i = 0; i < 8; i++) { Vector3 b = j0 + n * (16f + (i / 2) * 9f) + side * (i % 2 == 0 ? -5f : 5f); Boat(c, b.x, water - 0.05f, b.z, 6f, q.eulerAngles.y + 80f + i * 7f, i % 4, i % 2 == 0); }
        for (int i = 0; i < 4; i++) { Vector3 a = n * 38f + side * (-34f + i * 13f); Vector3 b = a + side * 10f; foreach (var e in new[] { a, b }) c.m.Box(e, V(0.1f, 2.1f, 0.1f), q, Wood); Beam(c.m, a + Vector3.up * 2f, b + Vector3.up * 2f, 0.08f, Wood); for (int k = 0; k < 9; k++) c.m.Box(Vector3.Lerp(a, b, (k + 0.5f) / 9f) + Vector3.up * 0.4f, V(1f, 1.55f, 0.02f), q, Dye(LookMat.Hessian, 0.3f, 0.42f, 0.45f)); }
        Crates(c, 12f, 20f, 9); Barrel(c, 16f, 22f, SheetRust); Boat(c, -26f, 0.6f, 14f, 7f, 40f, 1, false); Box(c, -26f, 0, 12f, 0.4f, 0.6f, 1.6f, Wood); Box(c, -26f, 0, 16f, 0.4f, 0.6f, 1.6f, Wood); foreach (float s in new[] { -20f, 0f, 20f }) { Vector3 h = n * 34f + side * s; Lamp(c, V(h.x, 4.4f, h.z), Quaternion.identity, true); }
    }

    private static void Station(Ctx c, WorldPoi p)
    {
        Ground(c, 40f, Yard(true)); Vector3 near = Local(p, 1783f, 280f, p.mapCentre), n = near.normalized; var q = Quaternion.LookRotation(n); Vector3 side = q * Vector3.right; float d = near.magnitude;
        // platform along the track, canopy, station house with a clock gable
        Vector3 pl = n * (d - 2.6f); c.m.Box(pl, V(62f, 1.1f, 4.4f), q, Concrete); c.m.Box(pl + n * 2.1f + Vector3.up * 1.1f, V(62f, 0.05f, 0.4f), q, Paint(0.9f, 0.75f, 0.2f)); c.cols.Add(new WorldCollider(pl + Vector3.up * 0.55f, V(62f, 1.1f, 4.4f), q.eulerAngles.y)); for (int i = 0; i < 4; i++) c.m.Box(pl - n * (2.4f + i * 0.35f), V(4f, 1.1f - i * 0.28f, 0.4f), q, Concrete);
        for (int i = 0; i < 6; i++) { Vector3 e = pl + side * (-10f + i * 4f) + Vector3.up * 1.1f; c.m.Cylinder(e, 0.1f, 3.4f, 8, Quaternion.identity, SteelGreen); Beam(c.m, e + Vector3.up * 2.4f, e + Vector3.up * 3.4f + n * 1.2f, 0.08f, SteelGreen); } c.m.Box(pl + Vector3.up * 4.5f, V(22f, 0.16f, 4.6f), q, SheetRed);
        Vector3 h = n * (d - 12f); var f = q * Y(180f); c.cols.Add(new WorldCollider(h + Vector3.up * 3f, V(12.4f, 6f, 6f), q.eulerAngles.y)); bool built = Houses.Put(c, "ST1", h.x, h.z, f.eulerAngles.y); if (built) { Vector3 sd = h + f * V(0, 0, 3.02f), to = f * Vector3.forward; c.doors.Add(new Vector3(sd.x, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, sd.z)); }
        else
        {
        c.m.Box(h, V(12.4f, 5f, 6f), q, Pastel(0)); c.m.Box(h, V(12.6f, 1.3f, 6.2f), q, Dye(LookMat.Plaster, 0.45f, 0.28f, 0.2f)); Roof(c.m, h + Vector3.up * 5f, 7f, 13.4f, 1.8f, q * Y(90f), SheetRed, Pastel(0)); 
        c.m.Box(h + f * V(0, 5f, 2.6f), V(3f, 2.2f, 1f), f, Pastel(0)); c.m.Cylinder(h + f * V(0, 6.2f, 3.1f), 0.7f, 0.1f, 20, f * Quaternion.Euler(90f, 0, 0), Lime); c.m.Box(h + f * V(0, 6.2f, 3.24f), V(0.06f, 0.5f, 0.02f), f, Dark); DoorAt(c, h, f, 0, 3.02f, 1.5f, 2.4f, Door(0), Gypsum); foreach (float u in new[] { -4f, -2.2f, 2.2f, 4f }) Window(c, h, f, u, 1.4f, 2.98f, 1f, 1.7f, Gypsum, Glass, true);
        }
        foreach (float s in new[] { -26f, 26f }) { Vector3 b = pl + side * s + Vector3.up * 1.1f; foreach (float e in new[] { -1.1f, 1.1f }) c.m.Box(b + side * e, V(0.1f, 2.2f, 0.1f), q, SteelGreen); c.m.Box(b + Vector3.up * 1.4f, V(2.6f, 0.8f, 0.08f), q, Paint(0.08f, 0.28f, 0.5f)); Lamp(c, b + Vector3.up * 3.6f - n * 1.4f, q, false); c.m.Box(b - n * 1.4f, V(0.1f, 3.5f, 0.1f), q, SteelGreen); }
        // water tower, semaphore, wagons on the siding
        Vector3 w = n * (d - 14f) + side * 22f; c.m.Cylinder(w, 1.6f, 6f, 14, Quaternion.identity, BrickOld); c.m.Cylinder(w + Vector3.up * 6f, 2f, 2.8f, 16, Quaternion.identity, SteelGreen); c.m.Cone(w + Vector3.up * 8.8f, 2.2f, 0.8f, 16, SheetRed); c.cols.Add(new WorldCollider(w + Vector3.up * 4f, V(3f, 8f, 3f), 0f)); Vector3 sg = pl + side * 36f; c.m.Cylinder(sg, 0.12f, 8f, 8, Quaternion.identity, Steel); c.m.Box(sg + side * 0.8f + Vector3.up * 7f, V(1.6f, 0.3f, 0.06f), q * Quaternion.Euler(0, 0, 35f), Paint(0.8f, 0.12f, 0.08f)); c.m.Box(sg + Vector3.up * 6.4f, V(0.25f, 0.25f, 0.2f), q, Glow(0.1f, 0.9f, 0.3f));
        for (int i = 0; i < 3; i++) { Vector3 o = n * (d - 26f) + side * (-30f + i * 9.4f); if (Mathf.Abs(o.x) < 6f && o.z > 0) continue; c.m.Box(o + Vector3.up * 0.95f, V(8.6f, 0.2f, 2.6f), q, SteelDark); if (i == 2) { c.m.Box(o + Vector3.up * 1.15f, V(8.4f, 2.4f, 2.5f), q, SheetRust); } else foreach (float s in new[] { -1.2f, 1.2f }) c.m.Box(o + n * s + Vector3.up * 1.15f, V(8.4f, 1.1f, 0.1f), q, SheetRust); foreach (float u in new[] { -3f, -1.8f, 1.8f, 3f }) foreach (float s in new[] { -0.75f, 0.75f }) c.m.Cylinder(o + side * u + n * (s - 0.06f) + Vector3.up * 0.5f, 0.46f, 0.12f, 14, q * Quaternion.Euler(90f, 0, 0), SteelDark); c.cols.Add(new WorldCollider(o + Vector3.up * 1.6f, V(8.6f, 3.2f, 2.6f), q.eulerAngles.y)); }
        // the forecourt: a shade tree, tea, stalls, a truck being loaded, the crossing keeper's hut
        Fig(c, -20f, -8f, 9f, 5.4f); TeaTable(c, -15f, -3f, 3); TeaTable(c, -18f, -14f, 3); Stall(c, 14f, 8f, 230f, 1); Stall(c, 19f, 3f, 230f, 2); Truck(c, 16f, -16f, 60f, 1); Sacks(c, 9f, -14f, 13); Crates(c, 11f, -9f, 9); Cart(c, -8f, -20f, 120f, Hay); Bench(c, -12f, 6f, 40f, Wood);
        foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 9f, 4.4f, 16f), Quaternion.identity, true); Box(c, -24f, 0, 14f, 3f, 2.7f, 3f, Pastel(1)); Box(c, -24f, 2.7f, 14f, 3.6f, 0.16f, 3.6f, SheetRed); Solid(c, -24f, 14f, 3f, 2.8f, 3f);
        for (int i = 0; i < 3; i++) Bench(c, (pl + side * (-6f + i * 6f)).x, (pl + side * (-6f + i * 6f)).z, q.eulerAngles.y, Wood); Sacks(c, (h + side * 10f).x, (h + side * 10f).z, 9);
    }

    private static void SugarFactory(Ctx c)
    {
        Ground(c, 52f, Concrete); YardWall(c, 46f, 34f, -46f, 6f, 2.5f, Brick, Concrete);
        Shed(c, -10f, -26f, 40f, 19f, 13f, 0f, BrickOld, SheetRust, 3); Shed(c, 22f, -28f, 14f, 12f, 10f, 0f, BrickOld, SheetRust, 1);
        foreach (float x in new[] { 18f, 27f }) { c.m.Cone(V(x, 0, -40f), 1.5f, 30f, 16, Sheet, 1f); for (int i = 1; i < 5; i++) c.m.Cylinder(V(x, i * 6f, -40f), 1.55f - i * 0.09f, 0.3f, 16, Quaternion.identity, SteelDark); Box(c, x, 29f, -40f, 2f, 1.08f, 2f, SheetRed); Box(c, x, 30.08f, -38.8f, 0.3f, 0.3f, 0.3f, Glow(1f, 0.15f, 0.1f)); Solid(c, x, -40f, 3f, 30f, 3f); }
        for (int i = 0; i < 2; i++) { Cyl(c, 36f, 0, -24f + i * 9f, 3f, 7f, Steel, 18); c.m.Cone(V(36f, 7f, -24f + i * 9f), 3.1f, 1.2f, 18, Steel); Solid(c, 36f, -24f + i * 9f, 5.4f, 8f, 5.4f); }
        BeetHeap(c, -28f, 4f, 7.5f, 3.6f, 1.5f); Solid(c, -28f, 4f, 9f, 3f, 9f); BeetHeap(c, -14f, 6f, 5f, 2.6f, 1f); Solid(c, -14f, 6f, 6f, 2.2f, 6f); Beam(c.m, V(-16f, 1f, 0f), V(-12f, 9f, -16f), 1f, SteelDark);
        Box(c, 6f, 0.02f, 18f, 3.4f, 0.1f, 12f, Steel); Box(c, 12f, 0, 18f, 4f, 3f, 4f, Pastel(0)); Box(c, 12f, 3f, 18f, 4.6f, 0.2f, 4.6f, Concrete); Solid(c, 12f, 18f, 4f, 3.2f, 4f); Truck(c, 6f, 8f, 180f, 1); Truck(c, 24f, 22f, 180f, 3); Sacks(c, 30f, 4f, 15); Sacks(c, 33f, 4f, 11);
        for (int i = 0; i < 5; i++) Lamp(c, V(-40f + i * 20f, 7f, 30f), Quaternion.identity, true);
    }

    private static void BrickKiln(Ctx c)
    {
        Ground(c, 50f, Dye(LookMat.Soil, 0.5f, 0.33f, 0.25f));
        // oval kiln with firing doors, the tall chimney in its middle
        for (int i = 0; i < 28; i++)
        {
            float t = i / 28f * Mathf.PI * 2f, t1 = (i + 1) / 28f * Mathf.PI * 2f; Vector3 a = V(Mathf.Cos(t) * 19f, 0, -22f + Mathf.Sin(t) * 9f), b = V(Mathf.Cos(t1) * 19f, 0, -22f + Mathf.Sin(t1) * 9f), m = (a + b) * 0.5f, d = (b - a); float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Vector3 ctr = V(0, 0, -22f), up = Vector3.up * 4f, inA = Vector3.Lerp(a, ctr, 0.12f) + up, inB = Vector3.Lerp(b, ctr, 0.12f) + up;
            c.m.AddQuad(BrickOld, a, inA, inB, b); c.m.AddQuad(BrickOld, b, inB, inA, a); c.m.AddTri(Yard(true), inA, ctr + up, inB); c.m.AddTri(Yard(true), inB, ctr + up, inA); c.m.Note(Vector3.Lerp(m, ctr, 0.08f), Quaternion.LookRotation(d), 0.9f, d.magnitude * 0.5f, 0.9f, d.magnitude * 0.5f, 3.6f, BrickOld);
            if (i % 2 == 0) { Vector3 o = (m - ctr).normalized; var q = Quaternion.LookRotation(o); c.m.Box(m + o * 0.02f, V(1.5f, 1.9f, 0.3f), q, i % 6 == 0 ? Glow(0.9f, 0.32f, 0.08f) : Dark); c.m.Box(m + o * 0.05f + Vector3.up * 1.9f, V(2f, 0.3f, 0.4f), q, Brick); if (i % 6 == 0) c.lamps.Add(m + o * 1.2f + Vector3.up * 1.2f); }
        }
        Solid(c, 0, -22f, 30f, 4f, 15f); c.m.Cone(V(0, 3.5f, -22f), 1.9f, 33f, 16, Brick, 1f); for (int i = 0; i < 6; i++) c.m.Cylinder(V(0, 7f + i * 5f, -22f), 1.86f - i * 0.13f, 0.3f, 16, Quaternion.identity, SteelDark); c.m.Cylinder(V(0, 36.3f, -22f), 1.25f, 0.6f, 16, Quaternion.identity, BrickOld);
        // drying rows, fired stacks, straw, carts, clay pit
        for (int i = 0; i < 12; i++) for (int k = 0; k < 9; k++) { if (c.R < 0.12f) continue; Box(c, -36f + i * 2.2f, 0, 4f + k * 2.3f, 0.5f, 0.55f + (k % 2) * 0.12f, 2f, BrickRaw); }
        for (int i = 0; i < 9; i++) { float x = 14f + (i % 3) * 1.8f, z = -2f + (i / 3) * 1.8f; Box(c, x, 0, z, 1.4f, 1.2f + (i % 2) * 0.4f, 1.4f, Brick, c.R * 6f); } Solid(c, 15.8f, -0.2f, 5.4f, 1.6f, 5.4f);
        Bales(c, 30f, 6f, 4, 2, 4); c.m.Box(V(26f, 0, 24f), V(5f, 2.8f, 4f), Quaternion.identity, Brick); Box(c, 26f, 2.8f, 24f, 5.8f, 0.2f, 4.8f, SheetRust); DoorAt(c, V(26f, 0, 24f), Y(-90f), 0, 2.52f, 1f, 2f, Door(0), Concrete); Solid(c, 26f, 24f, 5f, 3f, 4f); Cart(c, 8f, 12f, 40f, Brick); Cart(c, 12f, 22f, 120f, BrickRaw); Truck(c, 16f, 34f, 160f, 1);
        foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 10f, 5f, 30f), Quaternion.identity, true);
    }
    private static void Cart(Ctx c, float x, float z, float yaw, Material load)
    {
        var q = Y(yaw); Vector3 o = V(x, 0, z), mid = o + q * V(0, 0, 1.05f);   // the model's middle: the shafts reach forward
        if (!c.Model("m:Props/Cart", mid.x, mid.z, yaw)) { c.m.Box(o + Vector3.up * 0.75f, V(1.4f, 0.1f, 2.4f), q, WoodPale); foreach (float s in new[] { -0.7f, 0.7f }) { c.m.Box(o + q * V(s, 0.85f, 0), V(0.06f, 0.35f, 2.4f), q, Wood); c.m.Box(o + q * V(s * 0.7f, 0.7f, 2.2f), V(0.08f, 0.08f, 2.2f), q, Wood); c.m.Cylinder(o + q * V(s * 1.15f - 0.05f, 0.6f, 0), 0.6f, 0.1f, 16, q * Quaternion.Euler(0, 0, -90f), Wood); } }
        if (load != null && !(load == Hay && c.Model("m:Props/Bale", x, z, yaw, 0f, 0.77f))) c.m.Box(o + Vector3.up * 0.77f, V(1.2f, 0.5f, 2f), q, load);
        Solid(c, x, z, 1.7f, 1.5f, 2.6f, yaw);
    }

    private static void PigeonTower(Ctx c, float x, float z, float r, float h)
    {
        if (c.Model("m:Delta/PigeonTower", x, z, x * 11f, h * 0.36f)) { Solid(c, x, z, r * 1.5f, h, r * 1.5f); return; }
        c.m.Cone(V(x, 0, z), r, h * 0.8f, 18, Lime, r * 0.55f); c.m.Dome(V(x, h * 0.8f, z), r * 0.56f, Lime); c.m.Cone(V(x, h * 0.8f + r * 0.5f, z), r * 0.18f, h * 0.12f, 8, Lime); c.m.Cylinder(V(x, 0, z), r * 1.06f, 0.8f, 18, Quaternion.identity, BrickRaw);
        for (int k = 0; k < 9; k++) for (int i = 0; i < 14; i++) { float y = h * (0.2f + k * 0.065f), w = Mathf.Lerp(r, r * 0.55f, y / (h * 0.8f)); var q = Y(i * 25.7f + k * 12f); c.m.Box(V(x, y, z) + q * V(0, 0, w - 0.06f), V(0.2f, 0.22f, 0.16f), q, Dark); if (k % 3 == 1 && i % 2 == 0) c.m.Box(V(x, y - 0.12f, z) + q * V(0, 0, w + 0.2f), V(0.05f, 0.05f, 0.6f), q, Wood); }
        Solid(c, x, z, r * 1.7f, h, r * 1.7f);
    }

    // A hamlet is a lane with houses on both sides, doors to the lane (LAYOUT.md): the oven court opens off it, the threshing
    // floor lies at the edge of the fields, the pigeon towers behind the last houses.
    private static void Ezba(Ctx c)
    {
        Ground(c, 62f, Yard(true)); Slab(c, 0, 4f, 5f, 76f, Dye(LookMat.Soil, 0.4f, 0.33f, 0.25f), 0.08f);
        c.m.Disc(V(30f, 0.08f, -22f), 10f, 32, Dye(LookMat.Hessian, 0.6f, 0.5f, 0.32f));
        int k = 0;
        foreach (float z in new[] { 32f, 22f, 12f, 2f, -8f, -18f }) { if (k % 3 == 0) DeltaHouse(c, -11f, z, 8f, 7.6f, 1, 90f, k, true); else MudHouse(c, -11f, z, 7f + c.R, 7.6f, 3.3f, 90f, k); k++; }
        foreach (float z in new[] { 32f, 22f, -8f, -18f }) { if (k % 3 == 0) DeltaHouse(c, 11f, z, 8f, 7.6f, 1, 270f, k, true); else MudHouse(c, 11f, z, 7f + c.R, 7.6f, 3.3f, 270f, k); k++; }
        PigeonTower(c, -34f, -34f, 2.6f, 12f); PigeonTower(c, -41f, -28f, 2.3f, 10.5f); PigeonTower(c, -40f, -38f, 2.8f, 13f); PigeonTower(c, 38f, -36f, 2.5f, 11.5f);
        // the oven court between the east houses: oven, bench, jars, the trough where the buffalo is sold
        c.m.Dome(V(12f, 0, 13f), 1.3f, BrickRaw); Box(c, 12f, 0.15f, 14.2f, 0.7f, 0.6f, 0.1f, Glow(0.8f, 0.3f, 0.08f)); c.lamps.Add(V(12f, 1.4f, 15.4f)); Solid(c, 12f, 13f, 2.2f, 1.2f, 2.2f);
        Box(c, 10f, 0, 3.2f, 7f, 0.45f, 0.7f, Dye(LookMat.Plaster, 0.55f, 0.43f, 0.32f)); for (int i = 0; i < 4; i++) { Jar(c, 14f + i * 0.7f, 9.5f, 1.3f); Cyl(c, -17.5f - i * 1.3f, 0, 7f, 0.5f, 1.6f, Dye(LookMat.Plaster, 0.55f, 0.43f, 0.32f), 10); }
        for (int i = 0; i < 5; i++) c.m.Cone(V(24f + i * 3f, 0, -25f + (i % 2) * 5f), 1.3f, 1.7f, 10, Hay, 0.2f); Cart(c, 27f, -15f, 70f, Hay); Trough(c, 22f, 4f, 4f, 20f, Concrete); Bales(c, -20f, -4f, 2, 2, 3, 0f); foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 3.4f, 3.4f, 38f), Quaternion.identity, true);
    }
    private static void MudHouse(Ctx c, float x, float z, float w, float d, float h, float yaw, int k)
    {
        if (Houses.Place(c, true, x, z, w, d, 0, yaw, k)) return;
        var q = Y(yaw); Vector3 o = V(x, 0, z); var wall = k % 2 == 0 ? BrickRaw : Dye(LookMat.Plaster, 0.55f, 0.43f, 0.32f); Taper(c.m, o, w, d, h, 0.1f, q, wall); c.m.Box(o + Vector3.up * h, V(w + 0.3f, 0.18f, d + 0.3f), q, Mat); for (float u = -w * 0.5f + 0.4f; u < w * 0.5f; u += 0.8f) c.m.Box(o + q * V(u, h - 0.15f, 0), V(0.14f, 0.14f, d + 0.9f), q, Trunk);
        for (int i = 0; i < 6; i++) c.m.Box(o + q * V((c.R - 0.5f) * w * 0.7f, h + 0.18f, (c.R - 0.5f) * d * 0.7f), V(1.4f, 0.4f + c.R * 0.6f, 1.2f), q * Y(c.R * 60f), Hay);
        DoorAt(c, o, q, -w * 0.15f, d * 0.5f, 1f, 2f, Door(k), Wood); c.homes.Add(c.doors[c.doors.Count - 1]); Window(c, o, q, w * 0.28f, 1.3f, d * 0.5f - 0.05f, 0.6f, 0.7f, Wood, Dark); c.m.Box(o + q * V(w * 0.25f, 0, d * 0.5f + 0.5f), V(2.2f, 0.45f, 0.7f), q, wall); Solid(c, x, z, w, h + 0.3f, d, yaw);
    }

    private static void Moulid(Ctx c)
    {
        Ground(c, 64f, Dye(LookMat.Grass, 0.4f, 0.4f, 0.24f));
        c.m.Box(V(0, 0, -34f), V(8f, 5f, 8f), Quaternion.identity, Lime); Box(c, 0, 5f, -34f, 8.6f, 0.4f, 8.6f, Gypsum); c.m.Cylinder(V(0, 5.4f, -34f), 2.9f, 1f, 18, Quaternion.identity, Lime); c.m.Dome(V(0, 6.4f, -34f), 2.9f, Lime); Cyl(c, 0, 9.2f, -34f, 0.06f, 1.4f, Paint(0.75f, 0.58f, 0.2f, 0.6f), 6); DoorAt(c, V(0, 0, -34f), Quaternion.identity, 0, 4.02f, 1.4f, 2.5f, Door(0), Gypsum); foreach (float s in new[] { -2.5f, 2.5f }) Window(c, V(0, 0, -34f), Quaternion.identity, s, 1.5f, 4f, 0.8f, 1.5f, Door(0), Dark); Solid(c, 0, -34f, 8f, 8f, 8f);
        Wall(c, -10f, -44f, 10f, -44f, 1.6f, 0.3f, Lime, Gypsum); Wall(c, -10f, -44f, -10f, -24f, 1.6f, 0.3f, Lime, Gypsum); Wall(c, 10f, -44f, 10f, -24f, 1.6f, 0.3f, Lime, Gypsum); Wall(c, -10f, -24f, -2.5f, -24f, 1.6f, 0.3f, Lime, Gypsum); Wall(c, 2.5f, -24f, 10f, -24f, 1.6f, 0.3f, Lime, Gypsum);
        for (int i = 0; i < 10; i++) { float s = i % 2 == 0 ? -1f : 1f; Stall(c, s * 17f, -14f + (i / 2) * 8f, s > 0 ? -90f : 90f, i); }
        // swing boats, carousel, lantern mast
        foreach (float x in new[] { -34f, -26f }) { foreach (float s in new[] { -1f, 1f }) { Beam(c.m, V(x - 1.8f, 0, s * 3f), V(x, 5f, s * 3f), 0.16f, Cloth(1)); Beam(c.m, V(x + 1.8f, 0, s * 3f), V(x, 5f, s * 3f), 0.16f, Cloth(1)); } Beam(c.m, V(x, 5f, -3f), V(x, 5f, 3f), 0.18f, Cloth(1)); foreach (float s in new[] { -1.4f, 1.4f }) { foreach (float e in new[] { -0.9f, 0.9f }) Beam(c.m, V(x, 5f, s), V(x + e, 1.2f, s), 0.05f, Steel); Boat(c, x, 1f, s, 2.6f, 90f, s > 0 ? 0 : 2, false); } }
        Cyl(c, 32f, 0, 2f, 0.2f, 4f, Cloth(2), 10); for (int i = 0; i < 12; i++) { Vector3 a = V(32f, 3.4f, 2f) + Y(i * 30f) * V(0, 0, 3.2f), b = V(32f, 3.4f, 2f) + Y(i * 30f + 30f) * V(0, 0, 3.2f), t = V(32f, 4.6f, 2f); c.m.AddTri(Cloth(i % 2 == 0 ? 0 : 4), a, t, b); c.m.AddTri(Cloth(i % 2 == 0 ? 0 : 4), b, t, a); if (i % 2 == 0) { Beam(c.m, a, a + Vector3.down * 2.6f, 0.05f, Steel); c.m.Box(a + Vector3.down * 2.7f, V(0.35f, 0.5f, 1f), Y(i * 30f + 90f), Cloth(i / 2)); } } Cyl(c, 32f, 0.1f, 2f, 3.2f, 0.25f, WoodPale, 16); Solid(c, 32f, 2f, 5.6f, 3.4f, 5.6f);
        Cyl(c, 0, 0, 4f, 0.14f, 9.4f, Wood, 8); Solid(c, 0, 4f, 0.5f, 9f, 0.5f); for (int i = 0; i < 6; i++) { Vector3 e = V(0, 0, 4f) + Y(i * 60f + 30f) * V(0, 2.6f, 15f); c.m.Box(V(e.x, 0, e.z), V(0.1f, 2.7f, 0.1f), Quaternion.identity, Wood); Wire(c.m, V(0, 9.1f, 4f), e); for (int k = 1; k < 8; k++) { float t = k / 8f; Vector3 g = Vector3.Lerp(V(0, 9.1f, 4f), e, t) + Vector3.down * (0.35f + 1.1f * t * (1f - t)); int col = (k + i) % 4; c.m.Dome(g, 0.17f, col == 0 ? Glow(1f, 0.25f, 0.15f) : col == 1 ? Glow(0.2f, 0.8f, 0.4f) : col == 2 ? Glow(1f, 0.75f, 0.2f) : Glow(0.25f, 0.5f, 1f), false); } if (i % 2 == 0) c.lamps.Add(Vector3.Lerp(V(0, 9.1f, 4f), e, 0.6f)); }
        Tent(c, -30f, 24f, 10f, 6f, 3.2f, 120f, true); TeaTable(c, -24f, 20f, 3); Fig(c, 34f, -22f, 10f, 6.5f);
    }

    // ------------------------------------------------------------------ the first map's work places

    // The place where a lorry stops to be weighed and unloaded: a long concrete deck with worn corner marks, sunk in the yard's dust.
    private static void Pad(Ctx c, float r)
    {
        float w = r * 0.62f, d = r * 1.75f; var line = Paint(0.72f, 0.58f, 0.24f, 0.1f); var dust = c.m.Edge(GroundEdge.Dust(c.delta));
        c.m.Box(V(0, -0.02f, 0), V(w, 0.1f, d), Quaternion.identity, Concrete); foreach (float z in new[] { -d / 6f, d / 6f }) Box(c, 0, 0.076f, z, w, 0.008f, 0.05f, SteelDark);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) { Box(c, sx * (w * 0.5f - 0.5f), 0.08f, sz * (d * 0.5f - 0.22f), 0.7f, 0.006f, 0.1f, line); Box(c, sx * (w * 0.5f - 0.2f), 0.08f, sz * (d * 0.5f - 0.55f), 0.1f, 0.006f, 0.7f, line); }
        dust.Rect(V(0, 0.092f, 0), Quaternion.identity, w, d, -0.02f, 1.9f); var worn = c.m.Edge(c.delta ? new Color(0.29f, 0.235f, 0.175f, 0.8f) : new Color(0.55f, 0.435f, 0.31f, 0.7f));
        foreach (float x in new[] { -0.9f, 0.9f }) foreach (float e in new[] { -0.45f, 0.45f }) for (int i = 0; i < 6; i++)
        {   // wheels have run on and off it all year
            float z0 = d * 0.5f + i * 1.6f, z1 = z0 + 1.6f, o0 = x * (1f + i * 0.08f), o1 = x * (1f + (i + 1) * 0.08f), y = 0.1f; worn.Quad(V(o0, y, z0), V(o0 + e, y, z0), V(o1, y, z1), V(o1 + e, y, z1), z0 + x, z1 + x, i * 0.14f);
        }
    }
    /// <summary>Sand and dust that has drifted against a wall.</summary>
    private static void Foot(Ctx c, float x, float z, float w, float d, float yaw) => c.m.Edge(GroundEdge.Dust(c.delta)).Rect(V(x, 0.1f, z), Y(yaw), w + 0.3f, d + 0.3f, -0.02f, 1.3f);

    private static void Silo(Ctx c)
    {
        Ground(c, 28f, Yard(false)); Pad(c, 7f); YardWall(c, 25f, 17f, -26f, 6f, 1.5f, Steel, null, true);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 9f; Cyl(c, x, 0, -18f, 4.3f, 0.5f, Concrete, 24); Cyl(c, x, 0.5f, -18f, 4f, 15f, Sheet, 24); c.m.Cone(V(x, 15.5f, -18f), 4.25f, 2.6f, 24, Sheet, 0.5f); Cyl(c, x, 18f, -18f, 0.55f, 0.7f, SteelDark, 10); for (int k = 1; k < 6; k++) Cyl(c, x, k * 2.7f, -18f, 4.06f, 0.12f, Steel, 24);
            for (float y = 0.5f; y < 15f; y += 0.45f) Box(c, x + 1.2f, y, -13.9f, 0.45f, 0.04f, 0.05f, SteelDark); foreach (float s in new[] { 0.95f, 1.45f }) Box(c, x + s, 0.5f, -13.9f, 0.05f, 15f, 0.05f, SteelDark); Solid(c, x, -18f, 7.4f, 18f, 7.4f); Solid(c, x, -18f, 5.7f, 18f, 5.7f, 45f); Solid(c, x + 1.2f, -13.95f, 0.7f, 4f, 0.3f); if (i < 1) { Box(c, x + 4.5f, 18.6f, -18f, 9f, 0.9f, 1f, Steel); Box(c, x + 4.5f, 19.5f, -18f, 9f, 0.05f, 1.6f, SteelDark); }
        }
        Box(c, 14.6f, 0, -18f, 1.4f, 21f, 1.4f, Steel); Box(c, 14.6f, 21f, -18f, 2f, 1.2f, 2f, SheetBlue); Solid(c, 14.6f, -18f, 1.6f, 21f, 1.6f); Beam(c.m, V(14.6f, 20f, -18f), V(9f, 18.4f, -18f), 0.5f, Steel);
        Shed(c, 17f, 1f, 9f, 13f, 5f, -90f, Sheet, SheetBlue, 1); Sacks(c, -14f, -8f, 15, 0f, "seeds.sack"); Sacks(c, -17f, -8f, 11, 0f, "fertiliser.sack"); c.m.Cone(V(-17f, 0, 4f), 3f, 1.6f, 14, Dye(LookMat.Sand, 0.8f, 0.62f, 0.3f), 0.3f); Box(c, -10f, 0.02f, 10f, 3.2f, 0.08f, 8f, Steel); Barrel(c, 10f, -9f, SheetBlue); Tyres(c, 11.4f, -8.4f, 2); Lamp(c, V(-9f, 6f, -6f), Quaternion.identity, true); Lamp(c, V(9f, 6f, 13f), Quaternion.identity, true);
    }

    private static void Dairy(Ctx c)
    {
        Ground(c, 28f, Yard(c.delta)); Pad(c, 7f); YardWall(c, 25f, 17f, -27f, 6f, 1.4f, WoodPale, null, true);
        Shed(c, 0, -19f, 30f, 11f, 4.6f, 0f, c.delta ? Pastel(0) : Lime, SheetRed, 3, BoardMat("dairy.sign", SheetBlue));
        SponsorWorld.Face("dairy.sign", V(0, 3.95f, -13.23f), 0f); SponsorWorld.MilkCrates(V(2.8f, 0.06f, -12.3f), 0f, 5, 5);
        c.m.Cylinder(V(12f, 2f, -4f), 1.5f, 6.4f, 18, Quaternion.Euler(0, 0, -90f), Steel); foreach (float x in new[] { 13.4f, 17f }) Box(c, x, 0, -4f, 0.4f, 1.1f, 2.4f, Concrete); Cyl(c, 15f, 3.4f, -4f, 0.3f, 0.4f, SteelDark, 10); Beam(c.m, V(12f, 3.3f, -4f), V(6f, 3.3f, -13f), 0.12f, Steel); Beam(c.m, V(12f, 1.2f, -4f), V(12f, 3.3f, -4f), 0.12f, Steel); Solid(c, 15.2f, -4f, 6.6f, 3.6f, 3.2f);
        for (int i = 0; i < 8; i++) { float x = -18f + (i % 4) * 0.62f, z = -10f + (i / 4) * 0.62f; Cyl(c, x, 0, z, 0.22f, 0.6f, Steel, 12); c.m.Cone(V(x, 0.6f, z), 0.22f, 0.16f, 12, Steel, 0.12f); Cyl(c, x, 0.76f, z, 0.14f, 0.07f, Steel, 12); }
        Rail(c, -23f, -6f, -11f, -6f, 1.3f, WoodPale); Rail(c, -11f, -6f, -11f, 8f, 1.3f, WoodPale); Rail(c, -23f, 8f, -11f, 8f, 1.3f, WoodPale); Rail(c, -23f, -6f, -23f, -0.5f, 1.3f, WoodPale); Rail(c, -23f, 2.5f, -23f, 8f, 1.3f, WoodPale); Gate(c, -23f, -0.5f, -23f, 2.5f, 1.3f); c.Model("m:Props/Manger", -17f, -4.6f, 0f); c.Model("m:Props/Manger", -14f, 6.6f, 0f); Trough(c, -17f, 5f, 4f, 90f, Concrete); Bales(c, 20f, 8f, 2, 3, 3); Lamp(c, V(8f, 5f, 12f), Quaternion.identity, true);
    }

    private static void Fodder(Ctx c)
    {
        Ground(c, 24f, Yard(c.delta)); Pad(c, 7f);
        for (int i = 0; i < 8; i++) Box(c, -10.5f + (i % 4) * 7f, 0, i < 4 ? -11.5f : -20.5f, 0.28f, 5.2f, 0.28f, SteelDark); Roof(c.m, V(0, 5.2f, -16f), 11f, 24f, 1.8f, Y(90f), Sheet, Sheet); Bales(c, -5f, -16f, 6, 3, 5); Bales(c, 6.5f, -16f, 5, 3, 4); Bales(c, 15f, -2f, 2, 4, 2); c.m.Cone(V(-14f, 0, -3f), 3.4f, 2.4f, 14, Dye(LookMat.Grass, 0.32f, 0.42f, 0.18f), 0.4f);
        Rail(c, -21f, -23f, 21f, -23f, 1.4f, WoodPale); Rail(c, -21f, -23f, -21f, 10f, 1.4f, WoodPale); Rail(c, 21f, -23f, 21f, 10f, 1.4f, WoodPale); Box(c, -13f, 0, 8f, 3.4f, 2.7f, 3f, SheetCream); Box(c, -13f, 2.7f, 8f, 4f, 0.14f, 3.6f, SheetRust); Box(c, -11.28f, 1f, 8f, 0.05f, 1f, 1.5f, Glass); Solid(c, -13f, 8f, 3.4f, 2.8f, 3f); Sacks(c, 11f, 8f, 9, 0f, "feed.sack"); SponsorWorld.Face("feed.shop", V(-13f, 2.1f, 9.52f), 0f); Cart(c, 12.5f, 3.4f, 100f, Hay); Lamp(c, V(9f, 5.5f, -9f), Quaternion.identity, true);
        Box(c, 0, 0.02f, 13f, 3.2f, 0.08f, 6f, Steel);
    }

    private static void Fuel(Ctx c)
    {
        var bc = SponsorSlots.Colour("fuel.canopy", new Color(0.12f, 0.42f, 0.36f)); var brand = Paint(bc.r, bc.g, bc.b); bool sign = SponsorSlots.On("fuel.pole");
        c.m.Disc(Vector3.up * 0.08f, c.roadside ? FuelStations.PadRadius : 19f, 32, Asphalt); if (!c.roadside) c.m.Edge(GroundEdge.Dust(c.delta)).Ring(Vector3.up * 0.095f, 19f - 1.2f, 19f + 2.6f);
        // beside a road the price pole and the lamp stand back, clear of the way along the front
        float poleX = c.roadside ? 15f : 13f, poleZ = c.roadside ? -5f : 10f, lampZ = c.roadside ? -6f : 9f;
        if (c.roadside) { Box(c, 0, 5.75f, 5f, 9f, 2f, 0.18f, brand); foreach (float s in new[] { -1f, 1f }) Box(c, s * 7.55f, 5.75f, 0, 0.18f, 2f, 9f, brand); }
        Box(c, 0, 5f, 0, 15f, 0.75f, 10f, Lime); Box(c, 0, 5.12f, 0, 15.3f, 0.35f, 10.3f, brand); Box(c, 0, 4.94f, 0, 14f, 0.06f, 9f, Lime);
        for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? -6f : 6f, z = i < 2 ? -3.2f : 3.2f; Box(c, x, 0, z, 0.45f, 5f, 0.45f, Lime); Box(c, x, 0, z, 0.6f, 1.1f, 0.6f, brand); }
        foreach (float s in new[] { -2.6f, 2.6f }) { Box(c, s, 0, 0, 1.4f, 0.22f, 4.6f, Concrete); foreach (float z in new[] { -1.1f, 1.1f }) { bool made = c.Model("m:Props/FuelPump", s, z, 0f, 0f, 0.22f); Box(c, s, 1.97f, z, 0.7f, 0.28f, 1f, brand); if (made) continue; Box(c, s, 0.22f, z, 0.62f, 1.75f, 0.9f, Lime); Box(c, s, 1.2f, z, 0.68f, 0.5f, 0.7f, Glass); foreach (float e in new[] { -0.36f, 0.36f }) { Box(c, s + e, 0.9f, z + 0.25f, 0.08f, 0.4f, 0.12f, SteelDark); Beam(c.m, V(s + e, 0.9f, z + 0.25f), V(s + e * 1.3f, 0.4f, z), 0.04f, Rubber); } } foreach (float z in new[] { -2.5f, 2.5f }) Cyl(c, s, 0, z, 0.1f, 1f, Paint(0.85f, 0.65f, 0.1f), 8); Solid(c, s, 0, 1.4f, 2.2f, 4.6f); c.m.Box(V(s, 4.88f, 0), V(1.6f, 0.06f, 0.4f), Quaternion.identity, Glow(1f, 0.95f, 0.85f)); c.lamps.Add(V(s, 4.3f, 0)); }
        c.m.Box(V(0, 0, -14f), V(13f, 3.8f, 6f), Quaternion.identity, Lime); Box(c, 0, 3.8f, -14f, 13.6f, 0.5f, 6.8f, brand); foreach (float x in new[] { -4.2f, 0.4f, 3.6f }) { Window(c, V(0, 0, -14f), Quaternion.identity, x, 0.7f, 3f, 2.6f, 2f, SteelDark, Glass); Shelves(c, x, 0.7f, -10.97f, 2.5f, 1.95f, (int)(x * 3f) + 20); } Foot(c, 0f, -14f, 13f, 6f, 0f); c.m.Box(V(0, 0, -14f), V(13.03f, 0.45f, 6.03f), Quaternion.identity, Grime(Lime)); DoorAt(c, V(0, 0, -14f), Quaternion.identity, -1.8f, 3.02f, 1.3f, 2.3f, Door(2), SteelDark); Solid(c, 0, -14f, 13f, 4.2f, 6f);
        Cyl(c, poleX, 0, poleZ, 0.2f, 7f, Steel, 12); Cyl(c, poleX, 0, poleZ, 0.5f, 0.35f, Concrete, 16); Cyl(c, poleX, 0.35f, poleZ, 0.3f, 0.12f, SteelDark, 12); PriceFrame(c, poleX, poleZ, sign ? 1.8f : 2.8f); Box(c, poleX, 5f, poleZ, sign ? 1.8f : 2.8f, 3.4f, sign ? 0.46f : 0.35f, brand); foreach (float s in new[] { 1f, -1f }) SponsorWorld.Face("fuel.pole", V(poleX, 6.7f, poleZ + s * 0.236f), s > 0f ? 0f : 180f, 1.65f, 3.3f); for (int i = 0; i < (sign ? 0 : 3); i++) Box(c, poleX, 5.3f + i * 0.95f, poleZ + 0.2f, 2.3f, 0.7f, 0.04f, Glow(0.95f, 0.8f, 0.35f)); Solid(c, poleX, poleZ, 0.5f, 7f, 0.5f); Tank(c, 14f, -12f, 2.6f, 1.2f, 1.8f, Sheet); Tyres(c, -8.4f, -10f, 4); Tyres(c, -9.5f, -10.2f, 3); Barrel(c, 8.2f, -9.9f, SheetRed); Barrel(c, 9f, -10.2f, SheetBlue); Crates(c, -5.8f, -10.3f, 5); Lamp(c, V(c.roadside ? -15f : -13f, 6f, lampZ), Quaternion.identity, true);
        foreach (float s in new[] { 1f, -1f }) SponsorWorld.Face("fuel.canopy", V(0, 5.38f, s * 5.16f), s > 0f ? 0f : 180f);
        foreach (float s in new[] { -2.6f, 2.6f }) foreach (float z in new[] { -1.1f, 1.1f }) foreach (float e in new[] { -1f, 1f }) SponsorWorld.Face("fuel.pump", V(s + e * 0.315f, 0.72f, z), e * 90f);
        SponsorWorld.Cooler(V(5.4f, 0f, -10.65f), 0f); SponsorWorld.WaterPacks(V(4.4f, 0f, -10.8f), 0f, 3, 2);
    }

    /// <summary>The steel frame and cap round the price board.</summary>
    private static void PriceFrame(Ctx c, float x, float z, float w)
    {
        foreach (float s in new[] { -1f, 1f }) Box(c, x + s * (w * 0.5f + 0.04f), 4.94f, z, 0.1f, 3.52f, 0.52f, SteelDark);
        Box(c, x, 4.92f, z, w + 0.2f, 0.09f, 0.52f, SteelDark); Box(c, x, 8.4f, z, w + 0.3f, 0.12f, 0.62f, SteelDark);
    }

    private static void Dealer(Ctx c)
    {
        c.m.Disc(Vector3.up * 0.08f, 27f, 36, Concrete); c.m.Edge(GroundEdge.Dust(c.delta)).Ring(Vector3.up * 0.095f, 27f - 1.2f, 27f + 2.6f); Shed(c, 14f, -15f, 12f, 13f, 6.2f, 0f, Sheet, SheetBlue, 1, BoardMat("machines.workshop", SheetRed));
        Showroom(c); Box(c, -7f, 6.2f, -17f, 20.8f, 0.7f, 11.8f, Paint(0.14f, 0.3f, 0.52f)); Solid(c, -7f, -17f, 20f, 7f, 11f); Foot(c, -7f, -17f, 20f, 11f, 0f); for (int i = 0; i < 7; i++) Box(c, -17f + i * 3.33f, 0, -11.4f, 0.14f, 5f, 0.18f, SteelDark); Box(c, -7f, 5f, -11.3f, 20f, 0.2f, 0.3f, SteelDark); if (SponsorSlots.On("cars.dealer")) { Box(c, -7f, 6.92f, -11.35f, 5.4f, 1.5f, 0.14f, SteelDark); SponsorWorld.Face("cars.dealer", V(-7f, 7.67f, -11.27f), 0f); foreach (float s in new[] { -2f, 2f }) Beam(c.m, V(-7f + s, 6.9f, -12.6f), V(-7f + s, 8f, -11.45f), 0.08f, SteelDark); } else Box(c, -7f, 5.3f, -11.2f, 10f, 0.8f, 0.14f, Glow(0.9f, 0.88f, 0.8f)); SponsorWorld.Face("machines.workshop", V(14f, 5.55f, -8.23f), 0f); DoorAt(c, V(-7f, 0, -11.5f), Quaternion.identity, 1.66f, 0.1f, 1.9f, 2.6f, ClearGlass, SteelDark);
        TractorSimple(c, -14f, 3f, 30f, 0); TractorSimple(c, -8f, 5.4f, 22f, 1); TractorSimple(c, -2f, 6.4f, 14f, 2); Tyres(c, 7f, -7.6f, 5); Tyres(c, 8.2f, -7.4f, 3); Barrel(c, 21f, -7f, SheetRed); Barrel(c, 21.8f, -7.5f, SheetBlue); Crates(c, 17f, -7.4f, 4); foreach (float x in new[] { -20f, 6f }) Lamp(c, V(x, 6f, 11f), Quaternion.identity, true);
        for (int i = 0; i < 5; i++) { float x = -20f + i * 6f; Cyl(c, x, 0, 15f, 0.05f, 5f, Steel, 6); c.m.Box(V(x + 0.5f, 3.4f, 15f), V(0.9f, 1.5f, 0.03f), Y(6f), Cloth(i)); }
    }
    private static Material ClearGlass => LookLibrary.Get(LookMat.Glass) ?? Glass;
    // The hall behind the dealer's glass: pale floor, lit ceiling, posters, a tractor and a pickup on show, a desk.
    private static void Showroom(Ctx c)
    {
        const float x = -7f, back = -17.2f, front = -11.5f; float mid = (back + front) * 0.5f, deep = front - back; var pale = LitWall(0.8f, 0.78f, 0.72f, 0.22f);
        c.m.Box(V(x, 0, back - 2.65f), V(20f, 6.2f, 5.3f), Quaternion.identity, Lime); foreach (float s in new[] { -1f, 1f }) Box(c, x + s * 9.85f, 0, mid, 0.3f, 6.2f, deep, Lime); Box(c, x, 5f, mid, 19.4f, 1.2f, deep, Lime);
        Box(c, x, 0.02f, mid, 19.4f, 0.1f, deep, Paint(0.62f, 0.6f, 0.56f, 0.75f)); Box(c, x, 0.1f, back + 0.03f, 19.4f, 4.9f, 0.04f, pale); foreach (float s in new[] { -1f, 1f }) Box(c, x + s * 9.68f, 0.1f, mid, 0.04f, 4.9f, deep, pale);
        for (int i = 0; i < 5; i++) Box(c, x - 7.6f + i * 3.8f, 4.93f, mid, 2.4f, 0.06f, 0.5f, Glow(1f, 0.96f, 0.86f));
        for (int i = 0; i < 4; i++) { Box(c, x - 7.4f + i * 4.7f, 2.1f, back + 0.07f, 2.6f, 1.6f, 0.04f, i % 2 == 0 ? LitWall(0.16f, 0.34f, 0.56f, 0.2f) : LitWall(0.78f, 0.5f, 0.16f, 0.2f)); Box(c, x - 7.4f + i * 4.7f, 2.3f, back + 0.1f, 1.9f, 0.18f, 0.03f, pale); Box(c, x - 7.4f + i * 4.7f, 2.65f, back + 0.1f, 1.4f, 0.6f, 0.03f, SteelDark); }
        if (c.Model("v:farm_tractor", x - 5.6f, mid - 0.2f, 62f, 0f, 0.12f)) { } c.Model("v:pickup_double", x + 4.6f, mid - 0.3f, -64f, 0f, 0.12f);
        Box(c, x - 0.4f, 0.12f, back + 1.4f, 2.2f, 1f, 0.7f, WoodPale); Box(c, x - 0.4f, 1.12f, back + 1.4f, 2.4f, 0.06f, 0.85f, Paint(0.9f, 0.88f, 0.82f)); Box(c, x - 0.9f, 1.18f, back + 1.4f, 0.5f, 0.36f, 0.05f, Dark);
        for (int i = 0; i < 6; i++) Box(c, x - 8.33f + i * 3.33f, 0.12f, front + 0.02f, 3.2f, 4.86f, 0.03f, ClearGlass);
        Box(c, x, 0f, front + 0.05f, 20f, 0.14f, 0.24f, SteelDark);
    }
    private static Material LitWall(float r, float g, float b, float glow) => global::Build.Mat(new Color(r, g, b), 0.1f, 0f, new Color(r, g, b) * glow);
    /// <summary>What a shop window shows by day and night: a lit back wall and three shelves of goods, just before the pane.</summary>
    private static void Shelves(Ctx c, float x, float y, float z, float w, float h, int seed)
    {
        if (c.Model("m:Props/ShopShelf", x, z + 0.075f, 0f, w, y)) { Box(c, x, y + h - 0.02f, z + 0.1f, w * 0.8f, 0.05f, 0.04f, Glow(1f, 0.93f, 0.78f)); return; }
        Box(c, x, y, z, w, h, 0.02f, LitWall(0.62f, 0.53f, 0.38f, 0.35f)); Box(c, x, y + h - 0.12f, z + 0.015f, w * 0.8f, 0.05f, 0.02f, Glow(1f, 0.93f, 0.78f)); var rnd = new System.Random(seed);
        for (int l = 0; l < 3; l++)
        {
            float sy = y + 0.12f + l * h * 0.29f; Box(c, x, sy - 0.05f, z + 0.02f, w, 0.05f, 0.03f, SteelDark);
            for (float u = -w * 0.5f + 0.12f; u < w * 0.5f - 0.12f;) { float bw = 0.1f + (float)rnd.NextDouble() * 0.16f, bh = h * (0.1f + (float)rnd.NextDouble() * 0.11f); int k = rnd.Next(6); if (k > 0) Box(c, x + u + bw * 0.5f, sy, z + 0.03f, bw * 0.88f, bh, 0.03f, k == 1 ? LitWall(0.6f, 0.16f, 0.1f, 0.12f) : k == 2 ? LitWall(0.75f, 0.56f, 0.14f, 0.12f) : k == 3 ? LitWall(0.14f, 0.34f, 0.5f, 0.12f) : k == 4 ? LitWall(0.75f, 0.73f, 0.66f, 0.12f) : LitWall(0.2f, 0.42f, 0.22f, 0.12f)); u += bw; }
        }
        foreach (float s in new[] { -0.25f, 0.25f }) Box(c, x + s * w, y, z + 0.05f, 0.05f, h, 0.03f, SteelDark);
    }
    /// <summary>A door opening in a solid front: jambs and lintel stand out round a view into a lit store.</summary>
    private static void Doorway(Ctx c, float x, float z, float w, float h, int k)
    {
        foreach (float s in new[] { -1f, 1f }) Box(c, x + s * (w * 0.5f + 0.12f), 0, z + 0.16f, 0.24f, h + 0.24f, 0.4f, Concrete); Box(c, x, h, z + 0.16f, w + 0.48f, 0.26f, 0.5f, Concrete); Box(c, x, 0, z + 0.5f, w + 0.6f, 0.08f, 1f, Concrete);
        Box(c, x, 0, z, w, h, 0.02f, LitWall(0.3f, 0.23f, 0.16f, 0.12f)); Box(c, x, h - 0.4f, z + 0.03f, w * 0.6f, 0.06f, 0.03f, Glow(0.95f, 0.88f, 0.7f));
        for (int l = 0; l < 3; l++) for (int i = 0; i < 4 - l; i++) Box(c, x - w * 0.32f + (i + l * 0.5f) * w * 0.21f, 0.05f + l * 0.42f, z + 0.03f, w * 0.2f, 0.4f, 0.05f, (i + l + k) % 2 == 0 ? Sack : Dye(LookMat.Hessian, 0.7f, 0.6f, 0.42f));
    }
    private static void TractorSimple(Ctx c, float x, float z, float yaw, int k)
    {
        if (c.Model(k == 1 ? "v:pickup_double" : "v:farm_tractor", x, z, yaw)) { Solid(c, x, z, 2.1f, 2.4f, 4.2f, yaw); return; }
        var q = Y(yaw); Vector3 o = V(x, 0, z); var body = k == 0 ? Paint(0.12f, 0.4f, 0.2f, 0.5f) : k == 1 ? Paint(0.68f, 0.17f, 0.1f, 0.5f) : Paint(0.14f, 0.28f, 0.55f, 0.5f);
        Taper(c.m, o + q * V(0, 0.85f, 1f), 0.95f, 2f, 0.85f, 0.08f, q, body); c.m.Box(o + q * V(0, 0.95f, 2.02f), V(0.75f, 0.6f, 0.06f), q, SteelDark); c.m.Box(o + q * V(0, 0.6f, 0.3f), V(0.6f, 0.5f, 3f), q, SteelDark); c.m.Box(o + q * V(0, 1f, -0.7f), V(1.3f, 0.5f, 1.4f), q, body); foreach (float s in new[] { -0.62f, 0.62f }) { foreach (float d in new[] { -1.3f, 0f }) c.m.Box(o + q * V(s, 1.4f, d), V(0.07f, 1.35f, 0.07f), q, SteelDark); c.m.Box(o + q * V(s * 1.45f, 1.5f, -0.75f), V(0.45f, 0.08f, 1.5f), q, body); c.m.Cylinder(o + q * V(s * 1.45f - 0.22f, 0.82f, -0.75f), 0.82f, 0.44f, 18, q * Quaternion.Euler(0, 0, -90f), Rubber); c.m.Cylinder(o + q * V(s * 1.45f - 0.24f, 0.82f, -0.75f), 0.42f, 0.48f, 12, q * Quaternion.Euler(0, 0, -90f), Paint(0.85f, 0.75f, 0.3f)); c.m.Cylinder(o + q * V(s * 1.15f - 0.14f, 0.45f, 1.45f), 0.45f, 0.28f, 14, q * Quaternion.Euler(0, 0, -90f), Rubber); }
        c.m.Box(o + q * V(0, 1.45f, -0.65f), V(1.2f, 1.1f, 1.25f), q, Glass); c.m.Box(o + q * V(0, 2.75f, -0.65f), V(1.5f, 0.12f, 1.6f), q, body); c.m.Cylinder(o + q * V(0.3f, 1.7f, 1f), 0.05f, 1f, 8, Quaternion.identity, SteelDark); c.m.Box(o + q * V(0, 1.45f, 0f), V(0.5f, 0.1f, 0.4f), q, SteelDark); Solid(c, x, z, 2.2f, 2.8f, 4f, yaw);
    }

    private static void Port(Ctx c)
    {
        c.m.Disc(Vector3.up * 0.034f, 43f, 40, Concrete); c.m.Edge(GroundEdge.Dust(c.delta)).Ring(Vector3.up * 0.065f, 41.8f, 45.6f); Pad(c, 7f); Shed(c, -17f, -26f, 30f, 15f, 9f, 0f, Sheet, SheetBlue, 4, SheetRed);
        Material[] box = { SheetRed, SheetBlue, Dye(LookMat.Corrugated, 0.2f, 0.42f, 0.28f), Dye(LookMat.Corrugated, 0.72f, 0.5f, 0.14f), Sheet };
        for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) { int stack = 1 + (i * 3 + j * 5) % 3; for (int k = 0; k < stack; k++) { Vector3 o = V(12f + j * 3.2f, k * 2.62f, -8f - i * 7f); var m = box[(i + j + k) % 5]; c.m.Box(o, V(2.44f, 2.58f, 6.06f), Quaternion.identity, m); foreach (float s in new[] { -0.6f, 0.6f }) Box(c, o.x + s, o.y + 0.15f, o.z + 3.05f, 1.1f, 2.3f, 0.05f, m); foreach (float s in new[] { -0.3f, 0.3f }) Box(c, o.x + s, o.y + 0.1f, o.z + 3.1f, 0.05f, 2.4f, 0.05f, Steel); } }
        Solid(c, 15.2f, -18.5f, 9.2f, 7.8f, 28f); var y = Paint(0.8f, 0.58f, 0.12f);
        foreach (float x in new[] { 8.5f, 23f }) { foreach (float z in new[] { -2f, -34f }) { Box(c, x, 0, z, 0.8f, 13f, 0.8f, y); Box(c, x, 0, z, 1.4f, 0.9f, 2f, SteelDark); } Box(c, x, 13f, -18f, 1f, 1.3f, 34f, y); Beam(c.m, V(x, 1f, -2f), V(x, 12f, -18f), 0.3f, y); Beam(c.m, V(x, 1f, -34f), V(x, 12f, -18f), 0.3f, y); } Box(c, 15.75f, 13.4f, -18f, 16f, 1f, 1.6f, y); Box(c, 14f, 11.9f, -18f, 2.4f, 1.5f, 2f, SheetCream); Beam(c.m, V(16f, 13.4f, -18f), V(16f, 9f, -18f), 0.06f, SteelDark);
        Truck(c, -26f, -4f, 150f, 0); Truck(c, -30f, 6f, 150f, 2); Forklift(c, -8f, -14f, 60f); Crates(c, -4f, -15.6f, 9); Sacks(c, -28f, -15f, 12, 0f, "building.sack"); Sacks(c, -31f, -15f, 9, 0f, "building.sack"); Box(c, 30f, 0, 10f, 3.4f, 2.8f, 3f, SheetCream); Box(c, 30f, 2.8f, 10f, 4f, 0.15f, 3.6f, Steel); Solid(c, 30f, 10f, 3.4f, 2.9f, 3f); YardWall(c, 38f, 20f, -39f, 7f, 2.2f, Steel, null, true); foreach (float s in new[] { -1f, 1f }) { Lamp(c, V(s * 32f, 9f, -8f), Quaternion.identity, true); Lamp(c, V(s * 9f, 7f, 19f), Quaternion.identity, true); }
    }

    private static void Gin(Ctx c)
    {
        Ground(c, 28f, Yard(true)); Pad(c, 7f); YardWall(c, 25f, 17f, -27f, 6f, 2f, Brick, Concrete); Shed(c, -2f, -18f, 26f, 13f, 7.4f, 0f, BrickOld, SheetRust, 3, SheetBlue); var cotton = Dye(LookMat.Wool, 0.86f, 0.84f, 0.79f);
        for (int i = 0; i < 6; i++) { float x = 17f + (i % 2) * 3.4f, z = -8f + (i / 2) * 3.4f; c.m.Dome(V(x, 0, z), 1.7f, cotton); c.m.Dome(V(x + 0.7f, 0.5f, z + 0.3f), 1.1f, cotton); } Solid(c, 18.7f, -4.6f, 6f, 1.8f, 9f); for (int i = 0; i < 10; i++) { Box(c, -20f + (i % 5) * 1.25f, (i / 5) * 1.05f, -7f, 1.15f, 1f, 1.7f, cotton); Box(c, -20f + (i % 5) * 1.25f, (i / 5) * 1.05f + 0.3f, -7f, 1.19f, 0.06f, 1.74f, SteelDark); } Solid(c, -17.5f, -7f, 6.4f, 2f, 1.8f); Cart(c, -14f, 6f, 60f, cotton); c.m.Cone(V(13.4f, 0, -20f), 0.8f, 16f, 12, Brick, 0.5f); Solid(c, 13.4f, -20f, 1.6f, 16f, 1.6f); Tank(c, 21f, 8f, 3f, 1.3f, 2f, SheetRust); Lamp(c, V(9f, 5.5f, 13f), Quaternion.identity, true);
    }

    private static void RiceMill(Ctx c)
    {
        Ground(c, 28f, Yard(true)); Pad(c, 7f); YardWall(c, 25f, 17f, -29f, 6f, 1.8f, Brick, Concrete);
        c.m.Box(V(-5f, 0, -18f), V(16f, 11f, 13f), Quaternion.identity, Brick); for (int f = 1; f <= 3; f++) Box(c, -5f, f * 3.6f - 0.3f, -18f, 16.3f, 0.35f, 13.3f, Concrete); for (int i = 0; i < 5; i++) Box(c, -12.9f + i * 3.95f, 0, -11.45f, 0.4f, 11f, 0.3f, Concrete); for (int f = 0; f < 3; f++) for (int i = 0; i < 4; i++) if (f > 0 || i != 1) Window(c, V(-5f, 0, -18f), Quaternion.identity, -5.9f + i * 3.95f, f * 3.6f + 1f, 6.5f, 1.8f, 1.5f, SteelDark, Glass, true); Doorway(c, -7f, -11.44f, 2.6f, 3f, 1); Foot(c, -5f, -18f, 16f, 13f, 0f); Solid(c, -5f, -18f, 16f, 11.4f, 13f);
        c.m.Cone(V(8f, 0, -22f), 1.3f, 24f, 14, Brick, 0.8f); for (int i = 1; i < 5; i++) Cyl(c, 8f, i * 5f, -22f, 1.32f - i * 0.1f, 0.25f, SteelDark, 14); Solid(c, 8f, -22f, 2.4f, 24f, 2.4f); Cyl(c, 13f, 0, -11f, 3.2f, 9.5f, Sheet, 20); c.m.Cone(V(13f, 9.5f, -11f), 3.4f, 2f, 20, Sheet); Solid(c, 13f, -11f, 5.8f, 11f, 5.8f); Beam(c.m, V(10f, 9f, -11f), V(3f, 10.4f, -14f), 0.5f, Steel);
        Sacks(c, -16f, -6f, 15); Sacks(c, -18.4f, -6f, 12); c.m.Cone(V(-17f, 0, 5f), 3.2f, 1.7f, 14, Dye(LookMat.Hessian, 0.78f, 0.66f, 0.38f), 0.3f); Cart(c, 14f, 4f, 30f, Sack); Barrel(c, 4f, -10.4f, SheetBlue); Lamp(c, V(9f, 5.5f, 13f), Quaternion.identity, true);
    }

    // A village is a street: houses in rows on both sides with their doors to it, and where it widens, the souq square with
    // stalls along its edges (LAYOUT.md). The buyer's lorry stops in the middle of the square.
    private static void VillageSouq(Ctx c)
    {
        Ground(c, 32f, Yard(true)); var street = Dye(LookMat.Soil, 0.4f, 0.33f, 0.25f);
        Slab(c, 0, 2f, 5f, 62f, street, 0.08f); Slab(c, 0, 2f, 22f, 18f, Dye(LookMat.Gravel, 0.5f, 0.45f, 0.38f), 0.105f);
        int k = 0;
        foreach (float z in new[] { 27f, 18f, -14f, -23f }) foreach (float s in new[] { -1f, 1f }) { if (k % 3 == 1) MudHouse(c, s * 9f, z, 7f, 6.4f, 3.3f, s < 0f ? 90f : 270f, k); else DeltaHouse(c, s * 9f, z, 7.4f, 6.6f, 1 + k % 2, s < 0f ? 90f : 270f, k, k % 2 == 0); k++; }
        Stall(c, -9.6f, -4f, 90f, 0); Stall(c, -9.6f, 1f, 90f, 1); Stall(c, 9.6f, -4f, 270f, 2); Stall(c, 9.6f, 1f, 270f, 3); Stall(c, 9.6f, 6f, 270f, 4);
        PigeonTower(c, -27f, 9f, 2.1f, 9.5f); Fig(c, 16f, -9f, 8f, 4.6f); Bench(c, -8.2f, 9.6f, 90f, Wood); for (int i = 0; i < 3; i++) Jar(c, 19f + i * 0.6f, 13.6f, 1.2f); Cart(c, -17f, 1f, 80f, Hay); TeaTable(c, -8f, 6.2f, 3); foreach (float s in new[] { -1f, 1f }) Lamp(c, V(s * 10.6f, 4.6f, -6.6f), Quaternion.identity, true);
    }

    private static void Neighbour(Ctx c)
    {
        if (!c.delta)
        {
            var hub = V(0, 0, -10f); for (int k = 0; k < 5; k++) { RingFlat(c.m, hub + Vector3.up * 0.08f, k * 8.6f + 0.4f, (k + 1) * 8.6f - 0.6f, 48, Dye(LookMat.Grass, 0.33f, 0.46f, 0.17f)); RingFlat(c.m, hub + Vector3.up * 0.085f, (k + 1) * 8.6f - 0.6f, (k + 1) * 8.6f + 0.4f, 48, Dye(LookMat.Soil, 0.45f, 0.32f, 0.22f)); }
            var q = Y(c.R * 360f); Cyl(c, 0, 0, -10f, 0.3f, 4f, Steel, 10); Solid(c, 0, -10f, 1f, 4f, 1f); for (int k = 0; k < 4; k++) { Vector3 A = hub + q * V(0, 3.6f, k * 10.4f), B = hub + q * V(0, 3.6f, (k + 1) * 10.4f), M = (A + B) * 0.5f + Vector3.up * 0.8f; Beam(c.m, A, M, 0.16f, Steel); Beam(c.m, M, B, 0.16f, Steel); foreach (float w in new[] { -0.6f, 0.6f }) { Beam(c.m, A + q * V(w, -0.5f, 0), B + q * V(w, -0.5f, 0), 0.05f, Steel); Beam(c.m, M, (A + B) * 0.5f + q * V(w, -0.5f, 0), 0.05f, Steel); } foreach (float w in new[] { -1.6f, 1.6f }) { Beam(c.m, B, V(0, 0.55f, 0) + V(B.x, 0, B.z) + q * V(w, 0, 0), 0.1f, Steel); c.m.Cylinder(V(B.x, 0.5f, B.z) + q * V(w - 0.12f, 0, 0), 0.5f, 0.24f, 12, q * Quaternion.Euler(0, 0, -90f), Rubber); } }
            NajdHouse(c, 46f, 32f, 11f, 9f, 4.4f, 0f, 2); Shed(c, -46f, 34f, 9f, 6f, 3.8f, 20f, Sheet, SheetRust, 1); Trough(c, 38f, 24f, 4f, 90f, Concrete); Tank(c, 56f, 24f, 2.6f, 1.2f, 1.8f, Sheet); TractorSimple(c, 34f, 42f, 140f, 0); Bales(c, -36f, 42f, 2, 3, 2); Wall(c, 37f, 44f, 58f, 44f, 1.1f, 0.35f, Mud, Gypsum); Lamp(c, V(43f, 4f, 40f), Quaternion.identity, true);
        }
        else
        {
            Ground(c, 0.1f, Yard(true)); c.m.Disc(V(38f, 0.06f, 32f), 22f, 28, Yard(true));
            DeltaHouse(c, 42f, 30f, 10f, 9f, 2, 0f, c.rnd.Next(4), true); PigeonTower(c, 55f, 24f, 2.2f, 9f); MudHouse(c, 28f, 26f, 6f, 6f, 3f, 0f, 1); TractorSimple(c, 32f, 42f, 160f, 2); Cart(c, 50f, 41f, 40f, Hay); Fig(c, 22f, 38f, 8f, 4.6f); Bench(c, 24f, 34f, 0f, Wood); Trough(c, 20f, 28f, 4f, 0f, Concrete); Bales(c, 52f, 34f, 1, 2, 3); Lamp(c, V(37f, 4f, 38f), Quaternion.identity, true);
        }
    }

    // ------------------------------------------------------------------ base sites and secrets

    /// <summary>The grandfather palm is our tallest palm model (OpenWorld stands it at the spot); generated only without it.</summary>
    public const string OldPalm = "DatePalm/DatePalm_Adult";
    public static void BuildSpot(WorldMesh m, List<WorldCollider> cols, string id, System.Func<Vector3, float> ground)
    {
        var c = new Ctx { m = m, cols = cols, rnd = new System.Random(id.Length * 31 + id[id.Length - 1]), ground = ground };
        System.Action stake = () => { Cyl(c, 3f, 0, 0, 0.06f, 2.6f, Wood, 6); c.m.AddTri(Cloth(3), V(3f, 2.5f, 0), V(4.2f, 2.2f, 0.1f), V(3f, 1.9f, 0)); c.m.AddTri(Cloth(3), V(3f, 1.9f, 0), V(4.2f, 2.2f, 0.1f), V(3f, 2.5f, 0)); for (int i = 0; i < 9; i++) { var q = Y(i * 40f); Box(c, (q * V(0, 0, 1.6f)).x, 0, (q * V(0, 0, 1.6f)).z, 0.4f, 0.3f, 0.3f, Stone, i * 40f); } };
        switch (id)
        {
            case "base_ruined_fort":
                foreach (var w in new[] { new Vector4(-11f, -11f, 4f, -11f), new Vector4(-11f, -11f, -11f, 11f), new Vector4(11f, -6f, 11f, 11f), new Vector4(-11f, 11f, -3f, 11f), new Vector4(4f, 11f, 11f, 11f) }) { Vector3 a = V(w.x, 0, w.y), d = V(w.z - w.x, 0, w.w - w.y); float len = d.magnitude; d /= len; for (float s = 0.6f; s < len; s += 1.2f) { float h = 1f + c.R * 3f; Box(c, (a + d * s).x, 0, (a + d * s).z, 1.24f, h, 0.9f, MudOld, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 90f); } Solid(c, w.x + (w.z - w.x) / 2f, w.y + (w.w - w.y) / 2f, Mathf.Max(0.9f, Mathf.Abs(w.z - w.x)), 1.8f, Mathf.Max(0.9f, Mathf.Abs(w.w - w.y))); }
                c.m.Cone(V(-11f, 0, -11f), 3f, 5.6f, 14, MudOld, 2.4f); Solid(c, -11f, -11f, 5f, 5.6f, 5f); Rocks(m, Vector3.zero, 12f, 14, c.rnd, MudOld); stake(); break;
            case "base_old_farmhouse": Ruin(c, 0, 0, 14f, 10f, 0f); Ruin(c, 14f, 6f, 6f, 5f, 90f); Cart(c, -10f, 6f, 30f, null); stake(); break;
            case "base_drain_grove": case "base_canal_fork": case "base_island_tip": case "base_river_bend": Fig(c, -7f, -5f, 9f, 5.5f); if (id == "base_river_bend") { Fig(c, 6f, -10f, 8f, 4.6f); Fig(c, -14f, 6f, 7f, 4f); } Bench(c, -3f, 2f, 30f, Wood); stake(); break;
            case "base_oasis_edge": case "base_wadi_bend": case "base_cliff_ledge": case "base_jebel_saddle": case "base_dune_hollow": case "base_lagoon_spit": Rocks(m, V(0, 0, 0), 9f, id == "base_dune_hollow" || id == "base_lagoon_spit" ? 3 : 16, c.rnd, Limestone, ground); stake(); break;
            case "najd_old_well": c.m.Cylinder(Vector3.zero, 1.1f, 0.6f, 14, Quaternion.identity, Stone, false); c.m.Disc(V(0, 0.2f, 0), 1f, 14, Dark); Beam(m, V(-1.4f, 0.2f, 0.4f), V(1.2f, 1f, -0.3f), 0.16f, Trunk); Box(c, 0.4f, 0.55f, 0.9f, 0.4f, 0.22f, 0.3f, SteelDark, 20f); Rocks(m, Vector3.zero, 3.4f, 7, c.rnd, Stone, ground); break;
            case "najd_cave": for (int i = 0; i < 9; i++) { float a = -80f + i * 20f; Vector3 p = Y(90f) * V(Mathf.Sin(a * Mathf.Deg2Rad) * 3.6f, 0, 0) + Vector3.up * (Mathf.Cos(a * Mathf.Deg2Rad) * 3.4f - 0.6f); Taper(m, p, 2.4f, 2.6f, 1.6f, 0.4f, Quaternion.Euler(0, i * 37f, a * 0.4f), Limestone); } Box(c, -1.6f, 0, 0, 0.2f, 3f, 5f, Dark); for (int k = 0; k < 3; k++) Camel(m, V(-1.45f, 1f + k * 0.55f, -1.4f + k * 1.1f), 0.32f); Rocks(m, V(3f, 0, 0), 5f, 10, c.rnd, Limestone, ground); break;
            case "najd_meteor": c.m.Dome(V(0, 0.2f, 0), 0.9f, WorldMesh.Mat(new Color(0.06f, 0.05f, 0.07f), 0.9f), false); for (int i = 0; i < 16; i++) { var q = Y(i * 22.5f); Taper(m, q * V(0, -0.2f, 3.6f), 1.7f, 1.2f, 0.8f, 0.35f, q, Dye(LookMat.Sand, 0.42f, 0.2f, 0.13f)); } break;
            case "najd_grandfather_palm": if (!MazraaModels.Has(OldPalm)) { c.m.Cylinder(V(0, 0, 0), 0.34f, 11f, 9, Quaternion.Euler(3f, 0, 0), Trunk); for (int i = 0; i < 12; i++) { var q = Y(i * 30f) * Quaternion.Euler(i % 2 == 0 ? 20f : -12f, 0, 0); m.Box(V(0, 11f, 0.55f) + q * V(0, 0, 1.9f), V(0.6f, 0.06f, 3.8f), q, Dye(LookMat.Grass, 0.26f, 0.4f, 0.16f)); } } Box(c, 0, 1.4f, 0.4f, 0.32f, 0.26f, 0.05f, WoodPale); Bench(c, 1.6f, 1.6f, 200f, Trunk); break;
            case "najd_truck_wreck": case "delta_sunk_boat": if (id == "delta_sunk_boat") { Boat(c, 0, 0.5f, 0, 8f, 25f, 1, false); m.Cylinder(V(0.4f, 0.4f, 0.8f), 0.08f, 6f, 7, Quaternion.Euler(18f, 0, 12f), Wood); Box(c, 0.6f, 0.75f, -1.2f, 0.7f, 0.45f, 0.45f, Wood, 30f); } else { var q = Quaternion.Euler(4f, 35f, -6f); m.Box(q * V(0, 0.2f, 0), V(1.7f, 0.55f, 4.4f), q, SheetRust); m.Box(q * V(0, 0.75f, 0.5f), V(1.5f, 0.75f, 1.4f), q, SheetRust); m.Box(q * V(0, 0.85f, 1.22f), V(1.3f, 0.5f, 0.05f), q, Dark); m.Box(q * V(0, 0.75f, -1.2f), V(1.5f, 0.06f, 1.7f), q, Dark); foreach (float s in new[] { -0.82f, 0.82f }) m.Box(q * V(s, 0.75f, -1.2f), V(0.07f, 0.4f, 1.9f), q, SheetRust); Rocks(m, Vector3.zero, 4f, 6, c.rnd, Stone, ground); Solid(c, 0, 0, 2f, 1.5f, 4.4f, 35f); } break;
            case "delta_sakia": Box(c, 0, 0, 0, 0.9f, 0.35f, 0.9f, BrickOld); Solid(c, 0, 0, 0.9f, 0.34f, 0.9f); Pot(c, 0, 0, 1.6f); break;
            case "delta_grandma_tree": Box(c, 0, 0, 0, 0.5f, 0.5f, 0.12f, WoodPale, 20f); break;
            case "delta_kiln_cat": Box(c, 0, 0, 0, 0.8f, 0.25f, 0.6f, Mat); Pot(c, 0.8f, 0.2f, 0.6f); break;
            case "delta_lock_key": Box(c, 0, 0, 0, 0.5f, 0.3f, 0.35f, SteelGreen, 25f); break;
        }
    }
    // a small rock-drawing camel on a wall facing +x
    private static void Camel(WorldMesh m, Vector3 o, float s)
    {
        var ink = WorldMesh.Mat(new Color(0.35f, 0.12f, 0.07f), 0.02f); System.Action<float, float, float, float> b = (y, z, h, w) => m.Box(o + V(0, y * s, z * s), V(0.03f, h * s, w * s), Quaternion.identity, ink);
        b(1f, 0, 0.45f, 1.5f); b(1.4f, -0.1f, 0.35f, 0.5f); foreach (float z in new[] { -0.65f, -0.45f, 0.45f, 0.65f }) b(0, z, 1f, 0.12f); b(1.1f, 0.85f, 0.9f, 0.18f); b(1.85f, 1f, 0.2f, 0.45f);
    }
}
