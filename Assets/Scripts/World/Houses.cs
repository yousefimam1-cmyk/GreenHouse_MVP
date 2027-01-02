using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The finished houses (Tools/blender/build_houses8.py, Resources/Models/Mazraa/House): which one stands on a plot, where its
/// door is and what is solid on it. All are in real metres with the origin in the middle of the walls, face +Z.
/// Without the models (headless tests, stripped builds) Place says false and the caller builds its shape from boxes.
/// </summary>
public static class Houses
{
    public class Kind
    {
        public string id; public bool delta; public int floors; public float w, d, h, door;
        /// <summary>Solid things in front of the walls: x0, z0, x1, z1, height.</summary>
        public float[] more;
    }

    public static readonly Kind[] All =
    {
        new Kind { id = "House/NM1", floors = 1, w = 9.8f, d = 8.4f, h = 4.5f, more = new[] { 1.6f, 4.1f, 3.9f, 4.7f, 0.45f, -2.3f, 4.2f, -1.05f, 4.95f, 1.2f } },
        new Kind { id = "House/NM2", floors = 1, w = 9.6f, d = 8.2f, h = 3.9f, more = new[] { 2f, 4.1f, 3.9f, 4.7f, 0.45f, 0.9f, 4.1f, 1.5f, 4.75f, 1.2f } },
        new Kind { id = "House/NS1", floors = 1, w = 6.2f, d = 5.2f, h = 3.85f, more = new[] { 1.25f, 2.6f, 2.85f, 3.2f, 0.45f, -1.45f, 2.6f, -0.85f, 3.3f, 1.1f } },
        new Kind { id = "House/NL1", floors = 2, w = 9.6f, d = 8.2f, h = 7.5f, more = new[] { 1.8f, 4.1f, 4f, 4.7f, 0.45f, -3.85f, 4.1f, -2.05f, 4.7f, 0.45f, -1.72f, 4.1f, -1.12f, 4.85f, 1.2f } },
        new Kind { id = "House/NL2", floors = 2, w = 9.8f, d = 8.2f, h = 7.2f, more = new[] { -1.65f, 4.1f, -1.05f, 4.85f, 1.2f } },
        new Kind { id = "House/DT1", delta = true, floors = 2, w = 8.4f, d = 7.8f, h = 7.1f, door = -0.24f, more = new[] { 1.05f, 3.9f, 3f, 4.3f, 0.45f, 0.2f, 3.9f, 0.9f, 4.65f, 0.9f } },
        new Kind { id = "House/DT2", delta = true, floors = 2, w = 8.6f, d = 7.8f, h = 7.1f, door = -0.24f, more = new[] { 1.15f, 3.9f, 3.15f, 4.3f, 0.45f } },
        new Kind { id = "House/DT3", delta = true, floors = 2, w = 8.4f, d = 7.6f, h = 7.1f, door = -0.24f },
        new Kind { id = "House/DS1", delta = true, floors = 1, w = 8f, d = 7.6f, h = 3.9f, door = -0.24f, more = new[] { 1.2f, 3.8f, 3.3f, 4.2f, 0.45f } },
        new Kind { id = "House/DS2", delta = true, floors = 1, w = 8f, d = 7.6f, h = 3.9f, door = -0.24f, more = new[] { 1.2f, 3.8f, 3.3f, 4.2f, 0.45f, -0.35f, 3.8f, 0.25f, 4.5f, 0.9f } },
        new Kind { id = "House/DM1", delta = true, floors = 0, w = 7f, d = 6.6f, h = 3.2f, door = -0.15f, more = new[] { 1f, 3.3f, 2.9f, 3.9f, 0.45f, -0.3f, 3.3f, 0.3f, 3.85f, 1f, -3.35f, 3.1f, -2.75f, 3.55f, 2f } },   // mud
    };

    public static Kind Find(string id) { foreach (var k in All) if (k.id == id) return k; return null; }

    private static readonly List<Kind> fit = new List<Kind>();
    /// <summary>A house of the region for a plot of w x d metres: the same plot always gets the same one, neighbours get different ones.</summary>
    public static Kind Pick(bool delta, float w, float d, int floors, int style)
    {
        fit.Clear(); float best = float.MaxValue;
        foreach (var k in All)
        {
            if (k.delta != delta || !PlaceModel.Has("m:" + k.id)) continue;
            float off = (Mathf.Min(k.floors, 2) != Mathf.Min(floors, 2) ? 6f : 0f) + Mathf.Max(0f, k.w - w - 0.9f) * 4f + Mathf.Max(0f, k.d - d - 0.9f) * 4f + Mathf.Max(0f, w - k.w - 2.2f) * 1.5f;
            if (off < best - 0.01f) { best = off; fit.Clear(); }
            if (off <= best + 0.01f) fit.Add(k);
        }
        return fit.Count == 0 ? null : fit[((style % fit.Count) + fit.Count) % fit.Count];
    }

    /// <summary>Scale on a plot: real size, a little less or more where the plot asks for it.</summary>
    public static float Scale(Kind k, float w, float d) => Mathf.Clamp(Mathf.Min(w / k.w, (d + 0.6f) / k.d), 0.86f, 1.12f);

    public static bool Place(WorldPlaces.Ctx c, bool delta, float x, float z, float w, float d, int floors, float yaw, int style)
    {
        var k = Pick(delta, w, d, floors, style); if (k == null) return false;
        float s = Scale(k, w, d); Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, (d - k.d * s) * 0.5f); x += fwd.x; z += fwd.z;   // the front stays on the plot's front line
        if (!c.Model("m:" + k.id, x, z, yaw, s, 0f, Shade(x, z))) return false;
        WorldPlaces.Solid(c, x, z, k.w * s, k.h * s, k.d * s, yaw);
        Vector3 p = new Vector3(x, 0f, z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(k.door * k.w * s, 0f, k.d * s * 0.5f), at = new Vector3(p.x, yaw, p.z);
        c.doors.Add(at); c.homes.Add(at); return true;
    }

    // Sun, rain and another batch of plaster: four quiet shades, so two of a kind are never the same colour.
    private static readonly Color[] shades = { new Color(0f, 0f, 0f, 0f), new Color(0.9f, 0.88f, 0.86f, 1f), new Color(1f, 0.94f, 0.86f, 1f), new Color(0.86f, 0.9f, 0.92f, 1f) };
    public static Color Shade(float x, float z) => shades[(int)Mathf.Repeat(Mathf.Floor(x * 0.37f + z * 0.53f), 4f)];

    // ---- town: rows of houses, and street fronts of one storey (9 m wide, 0.9 m deep) stacked floor by floor

    /// <summary>Is there a street front of the region in this build?</summary>
    public static bool Fronts(bool delta) => PlaceModel.Has(delta ? "m:House/FDS" : "m:House/FNS") && PlaceModel.Has(delta ? "m:House/FDU" : "m:House/FNU");

    public static string Front(bool delta, bool shop, int floor, int style) => "m:House/" + (!delta ? (floor == 0 ? "FNS" : "FNU") : floor == 0 ? (shop || !PlaceModel.Has("m:House/FDG") ? "FDS" : "FDG") : ((style >> 3) + floor) % 2 == 0 && PlaceModel.Has("m:House/FDV") ? "FDV" : "FDU");

    /// <summary>A place's own building (mosque, minaret, station...) at a spot, by its own origin. False when it is not in this build.</summary>
    public static bool Put(WorldPlaces.Ctx c, string name, float x, float z, float yaw) => c.Model("m:House/" + name, x, z, yaw);

    /// <summary>A shed's walls dressed with 5 m bays (steel sheets or old brick): back, both ends and the piers between the doors.</summary>
    public static bool Bays(WorldPlaces.Ctx c, Vector3 o, float yaw, float w, float d, float h, Material wall, int doors, float slot, float dw)
    {
        bool brick = wall == WorldPlaces.Brick || wall == WorldPlaces.BrickOld, sheet = wall == WorldPlaces.Sheet || wall == WorldPlaces.SheetRust || wall == WorldPlaces.SheetCream || wall == WorldPlaces.SheetBlue;
        string id = brick ? "m:House/BB1" : "m:House/BS1"; if (c.models == null || (!brick && !sheet) || !PlaceModel.Has(id)) return false;
        Color tint = wall == WorldPlaces.SheetRust ? new Color(0.8f, 0.58f, 0.45f, 1f) : wall == WorldPlaces.SheetCream ? new Color(1f, 0.94f, 0.78f, 1f) : wall == WorldPlaces.SheetBlue ? new Color(0.5f, 0.68f, 0.85f, 1f) : default;
        int rows = h > 9.5f ? 2 : 1; var q = Quaternion.Euler(0f, yaw, 0f);
        System.Action<float, float, float, float> run = (x, z, len, turn) =>
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 5f)); var t = q * Quaternion.Euler(0f, turn, 0f);
            for (int i = 0; i < n; i++) for (int k = 0; k < rows; k++) { Vector3 p = o + q * new Vector3(x, 0f, z) + t * new Vector3((i + 0.5f) / n * len - len * 0.5f, k * h / rows, 0f); c.models.Add(new PlaceModel { id = id, x = p.x, y = p.y, z = p.z, yaw = yaw + turn, tint = tint, wide = len / n / 5f, high = h / rows / 5f }); }
        };
        const float e = 0.2f; run(0f, -d * 0.5f - e, w + 0.3f, 180f); run(w * 0.5f + e, 0f, d + 0.3f, 90f); run(-w * 0.5f - e, 0f, d + 0.3f, -90f);
        if (doors < 1) run(0f, d * 0.5f + e, w + 0.3f, 0f);
        return true;
    }

    /// <summary>A yard wall from a to b made of 4 m pieces, every other one turned round. False: not in this build, or a wall of another kind.</summary>
    public static bool Wall(WorldPlaces.Ctx c, Vector3 a, Vector3 b, float h, Material mat)
    {
        if (c.models == null || h < 1f || h > 3f) return false;
        string id = mat == WorldPlaces.Mud || mat == WorldPlaces.MudOld ? "m:House/WN1" : mat == WorldPlaces.Brick || mat == WorldPlaces.BrickOld ? "m:House/WD1" : ""; if (id == "" || !PlaceModel.Has(id)) return false;
        Run(c.models, id, a, b, h); return true;
    }

    /// <summary>The pieces of a wall from a to b.</summary>
    public static void Run(List<PlaceModel> models, string id, Vector3 a, Vector3 b, float h)
    {
        Vector3 d = b - a; float y = a.y, len = new Vector2(d.x, d.z).magnitude, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 90f; int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
        for (int i = 0; i < n; i++) { Vector3 p = a + d * ((i + 0.5f) / n); models.Add(new PlaceModel { id = id, x = p.x, y = y, z = p.z, yaw = yaw + (i % 2) * 180f, wide = len / n / 4f, high = h / 2f, tint = Shade(p.x, p.z) }); }
    }

    /// <summary>One detail level at a time, whatever the import made of the _LOD0-2 meshes.</summary>
    public static void Levels(GameObject go, float near = 0.55f, float mid = 0.16f, float far = 0.008f)
    {
        if (Application.isMobilePlatform) { near = 0.8f; mid = 0.24f; far = 0.012f; }   // phones: the full model only right at the wall
        var l = new List<Renderer>[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) for (int i = 0; i < 3; i++) if (r.name.EndsWith("_LOD" + i)) l[i].Add(r);
        if (l[0].Count == 0 || l[1].Count == 0 || l[2].Count == 0) return;
        // the shadow of every level is drawn by the next simpler one, a little smaller so that it never falls on its own wall
        for (int i = 0; i < 2; i++) { int n = l[i].Count; for (int k = 0; k < n; k++) l[i][k].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Shadow(l[i], l[i + 1]); }
        var g = go.GetComponentInChildren<LODGroup>(); if (g == null) g = go.AddComponent<LODGroup>();
        g.SetLODs(new[] { new LOD(near, l[0].ToArray()), new LOD(mid, l[1].ToArray()), new LOD(far, l[2].ToArray()) }); g.RecalculateBounds();
    }

    private static void Shadow(List<Renderer> into, List<Renderer> from)
    {
        foreach (var r in from)
        {
            if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue; var f = r.GetComponent<MeshFilter>(); if (f == null) continue;
            var t = new GameObject("Shadow").transform; t.SetParent(r.transform, false); bool front = r.name[0] == 'F' || r.name[0] == 'B', wall = r.name[0] == 'W'; t.localScale = front ? Vector3.one : wall ? new Vector3(1f, 0.99f, 0.85f) : new Vector3(0.985f, 0.995f, 0.985f); if (front) t.localPosition = new Vector3(0f, 0f, -0.06f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh; var s = t.gameObject.AddComponent<MeshRenderer>(); s.sharedMaterial = r.sharedMaterial; s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; into.Add(s);
        }
    }

    /// <summary>The bench, the jars...: boxes on the model itself (the walls are the caller's).</summary>
    public static void Extras(Transform root, Kind k)
    {
        if (k.more == null) return; var f = k.more;
        for (int i = 0; i + 4 < f.Length; i += 5) Box(root, new Vector3((f[i] + f[i + 2]) * 0.5f, f[i + 4] * 0.5f, (f[i + 1] + f[i + 3]) * 0.5f), new Vector3(f[i + 2] - f[i], f[i + 4], f[i + 3] - f[i + 1]));
    }
    private static void Box(Transform t, Vector3 at, Vector3 size) { var g = new GameObject("Collider") { layer = DesertProps.PropLayer }; g.transform.SetParent(t, false); g.transform.localPosition = at; g.AddComponent<BoxCollider>().size = size; }
}
