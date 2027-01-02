using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The home of the farm (DESIGN_NAJD section 8, DESIGN_DELTA section 8): a walled yard with the farmhouse, a store room,
/// shade trees and benches, a tool lean-to, a washing line, chickens, water jars, a gate with the first palms of the farm
/// road. The house is a model that grows with the farmhouse project (SetStage). DesertDressing picks the spot (free ground
/// near the fields) and rebuilds it with the map; a new farmer starts at its gate, looking in (View).
/// Yard frame: +z = out of the gate, toward the fields.
/// </summary>
public class FarmYard : MonoBehaviour
{
    public static FarmYard Instance { get; private set; }
    public const float HalfWidth = 15f, HalfDepth = 12f, Radius = 17.5f;
    private Transform house, extra; private int stage = -1; private bool delta;
    /// <summary>Where the house stands, door toward the gate.</summary>
    public Vector3 HousePosition => house != null ? house.position : transform.position;
    public int Stage => stage;
    public int Models { get; private set; }

    /// <summary>Where a new farmer stands: on the farm road before the gate, the whole home in front.</summary>
    public Vector3 View => transform.TransformPoint(new Vector3(3.5f, 0f, HalfDepth + 11f));
    public Vector3 LookAt => transform.TransformPoint(new Vector3(-2f, 1.5f, -2f));

    public static FarmYard Create(Transform parent, Vector3 at, Quaternion facing, bool delta)
    {
        var go = new GameObject("Farm Yard"); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(at, facing);
        var y = go.AddComponent<FarmYard>(); Instance = y; y.delta = delta;
        try { y.Build(); } catch (System.Exception e) { Debug.LogWarning("[FarmYard] " + e.Message); }
        y.SetStage(FarmProjects.Instance != null ? FarmProjects.Instance.Ready("house") : 0);
        return y;
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private Vector3 G(float x, float z) { Vector3 p = transform.TransformPoint(new Vector3(x, 0f, z)); p.y = GroundSnap.GroundY(p); return p; }

    private void Build()
    {
        var c = new WorldPlaces.Ctx { m = new WorldMesh(), cols = new List<WorldCollider>(), rnd = new System.Random(77), delta = delta, r = Radius, models = new List<PlaceModel>(), ground = p => G(p.x, p.z).y - transform.position.y };
        Floor(c);
        if (delta) Delta(c); else Najd(c);
        Shared(c);
        var visual = new GameObject("Visual"); visual.transform.SetParent(transform, false);
        WorldSolids.Fill(c.m, c.cols, c.ground, c.doors);
        c.m.Emit(visual.transform, "Yard", true);
        foreach (var q in c.cols)
        {
            var h = new GameObject("Collider") { layer = DesertProps.PropLayer }; h.transform.SetParent(visual.transform, false); h.transform.localPosition = q.center; h.transform.localRotation = Quaternion.Euler(0f, q.yaw, 0f);
            h.AddComponent<BoxCollider>().size = q.size;
        }
        Models = PlaceModel.SpawnAll(visual.transform, c.models, false);   // the player's own yard: nothing here breaks
        foreach (var l in c.lamps) WorldLamps.Home.Add(transform.TransformPoint(l));
        // life of the yard: oven smoke at meal times, the evening fire, hens
        FarmFx.BuildOven(transform, G(10.5f, 1.5f), transform.rotation * Quaternion.Euler(0f, -110f, 0f));
        FarmFx.BuildCampFire(transform, G(2.5f, 3.2f));
        for (int i = 0; i < 4; i++) { var hen = Actor.Spawn("chicken", 0.4f, false, ActorMode.Wander, G(11f + (i % 2) * 1.2f, 6.4f + (i / 2) * 1.2f), transform); if (hen != null) { hen.home = G(11.4f, 7f); hen.radius = 1.7f; hen.speed = 0.4f; } }
        // palms along the way to the gate, grown ones over the yard
        // grown: a young crown hangs at eye height, right where the new farmer walks; one side only, the arrival film looks in over the other
        for (int i = 0; i < 3; i++) Palm(i == 0 ? -10.5f : -9.5f, HalfDepth + 3.5f + i * 5f, "Adult"); Palm(12.4f, HalfDepth + 3.5f, "Adult");
        Palm(-13f, 9.2f, "Adult"); Palm(-10.4f, 10.2f, "Mid"); Palm(13.2f, -9.6f, "Adult"); Palm(-17.2f, -4f, "Adult"); Palm(17f, 3f, "Adult");
    }

    // Trodden earth with a ragged edge that follows the ground.
    private void Floor(WorldPlaces.Ctx c)
    {
        const int n = 40, rings = 4; var mat = WorldPlaces.Yard(delta); var rnd = new System.Random(5); var edge = new float[n]; for (int i = 0; i < n; i++) edge[i] = 0.93f + 0.12f * (float)rnd.NextDouble();
        System.Func<int, int, Vector3> at = (k, i) =>
        {
            i = (i + n) % n; float a = i * Mathf.PI * 2f / n, t = k / (float)rings, x = Mathf.Sin(a), z = Mathf.Cos(a), box = 1f / Mathf.Max(Mathf.Abs(x) / (HalfWidth + 0.6f), Mathf.Abs(z) / (HalfDepth + 2.4f));
            var p = new Vector3(x * box * t * (k == rings ? edge[i] : 1f), 0f, z * box * t * (k == rings ? edge[i] : 1f)); p.y = c.ground(p) + (k == rings ? 0.02f : 0.09f); return p;
        };
        for (int k = 0; k < rings; k++) for (int i = 0; i < n; i++) { if (k == 0) c.m.AddTri(mat, at(0, 0), at(1, i), at(1, i + 1)); else c.m.AddQuad(mat, at(k, i), at(k + 1, i), at(k + 1, i + 1), at(k, i + 1)); }
    }

    // One stretch of yard wall: the model where there is one, else a generated wall.
    private static void WallRun(WorldPlaces.Ctx c, float ax, float az, float bx, float bz)
    {
        float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f)); bool alongX = Mathf.Abs(bx - ax) > Mathf.Abs(bz - az);
        if (!PlaceModel.Has("m:NajdKit/NajdWall_4m")) { WorldPlaces.Wall(c, ax, az, bx, bz, 1.9f, 0.4f, WorldPlaces.Mud, WorldPlaces.Gypsum); return; }
        for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n; c.Model("m:NajdKit/NajdWall_4m", Mathf.Lerp(ax, bx, t), Mathf.Lerp(az, bz, t), alongX ? 0f : 90f, len / n * 1.09f); }
        WorldPlaces.Solid(c, (ax + bx) * 0.5f, (az + bz) * 0.5f, alongX ? len : 0.45f, 2.3f, alongX ? 0.45f : len);
    }

    private void Najd(WorldPlaces.Ctx c)
    {
        float w = HalfWidth, f = HalfDepth;
        WallRun(c, -w, -f, w, -f); WallRun(c, -w, -f, -w, f); WallRun(c, w, -f, w, -2f);          // the right side stays open for the truck
        WallRun(c, -w, f, -3f, f); WallRun(c, 3f, f, 9f, f);
        foreach (var p in new[] { new Vector2(-w, -f), new Vector2(w, -f), new Vector2(-w, f), new Vector2(w, -2f), new Vector2(9f, f) }) c.Model("m:NajdKit/NajdWall_Corner", p.x, p.y, 0f);
        // the farm gate: two mud piers with white caps, both leaves of the painted gate standing open
        foreach (float s in new[] { -1f, 1f })
        {
            WorldPlaces.Taper(c.m, new Vector3(s * 3.1f, 0f, f), 0.95f, 0.95f, 3.1f, 0.08f, Quaternion.identity, WorldPlaces.Mud); c.m.Box(new Vector3(s * 3.1f, 3.1f, f), new Vector3(1.05f, 0.18f, 1.05f), Quaternion.identity, WorldPlaces.Gypsum); c.m.Cone(new Vector3(s * 3.1f, 3.28f, f), 0.5f, 0.55f, 4, WorldPlaces.Gypsum);
            WorldPlaces.Solid(c, s * 3.1f, f, 0.95f, 3.2f, 0.95f); Leaf(c, s, f, WorldPlaces.Door(0));
        }
        c.m.Box(new Vector3(0f, 3.25f, f), new Vector3(5.6f, 0.2f, 0.24f), Quaternion.identity, WorldPlaces.Trunk);
        if (!c.Model("m:NajdKit/NajdRoom", 10.6f, -8.6f, -20f)) WorldPlaces.NajdHouse(c, 10.6f, -8.6f, 5f, 4.4f, 3.4f, -20f, 1); else WorldPlaces.Solid(c, 10.6f, -8.6f, 4.4f, 3.6f, 3.7f, -20f);
        c.Model("m:NajdKit/NajdBench", -11.9f, 1.4f, 90f); c.Model("m:NajdKit/NajdBench", 6.4f, 8.4f, 200f);
    }

    private void Delta(WorldPlaces.Ctx c)
    {
        float w = HalfWidth, f = HalfDepth; var mud = WorldPlaces.Dye(LookMat.Plaster, 0.62f, 0.48f, 0.34f);
        System.Action<float, float, float, float> reed = (ax, az, bx, bz) =>
        {   // reed fence bound with rope
            bool x = Mathf.Abs(bx - ax) > Mathf.Abs(bz - az); float len = Mathf.Abs(x ? bx - ax : bz - az); var q = Quaternion.Euler(0f, x ? 0f : 90f, 0f); Vector3 m = new Vector3((ax + bx) * 0.5f, 0f, (az + bz) * 0.5f);
            for (float s = -len * 0.5f + 0.5f; s < len * 0.5f; s += 1f) c.m.Box(m + q * new Vector3(s, 0f, 0f), new Vector3(1.02f, 1.8f + 0.22f * Mathf.PerlinNoise(s * 0.9f + ax, az), 0.09f), q, WorldPlaces.Mat);
            foreach (float y in new[] { 0.5f, 1.35f }) c.m.Box(m + Vector3.up * y, new Vector3(len, 0.07f, 0.14f), q, WorldPlaces.WoodPale);
            WorldPlaces.Solid(c, m.x, m.z, x ? len : 0.25f, 2f, x ? 0.25f : len);
        };
        reed(-w, -f, w, -f); reed(-w, -f, -w, f); reed(w, -f, w, -2f);
        WorldPlaces.Wall(c, -w, f, -3f, f, 1.15f, 0.4f, mud, WorldPlaces.Lime); WorldPlaces.Wall(c, 3f, f, 9f, f, 1.15f, 0.4f, mud, WorldPlaces.Lime);
        foreach (float s in new[] { -1f, 1f }) { c.m.Box(new Vector3(s * 3.1f, 0f, f), new Vector3(0.75f, 2.6f, 0.75f), Quaternion.identity, WorldPlaces.Brick); c.m.Box(new Vector3(s * 3.1f, 2.6f, f), new Vector3(0.95f, 0.16f, 0.95f), Quaternion.identity, WorldPlaces.Lime); WorldPlaces.Solid(c, s * 3.1f, f, 0.75f, 2.7f, 0.75f); Leaf(c, s, f, WorldPlaces.Paint(0.16f, 0.52f, 0.52f, 0.4f)); }
        if (c.Model("m:Delta/PigeonTower", 11.2f, -8.4f, -30f, 3.9f)) WorldPlaces.Solid(c, 11.2f, -8.4f, 3f, 10f, 3f);
        c.m.Box(new Vector3(-12.6f, 0f, 1.5f), new Vector3(0.8f, 0.48f, 6f), Quaternion.identity, mud); WorldPlaces.Solid(c, -12.6f, 1.5f, 0.8f, 0.5f, 6f);   // the mastaba
        bool sheaves = c.Model("m:Props/Sheaf", 8.3f, -11.2f, 0f) | c.Model("m:Props/Sheaf", 10.1f, -11.15f, 180f);
        if (!sheaves) for (int i = 0; i < 6; i++) c.m.Box(new Vector3(7.6f + i * 0.55f, 0f, -11.2f), new Vector3(0.5f, 1.6f + 0.3f * (i % 3), 0.7f), Quaternion.Euler(-6f, 0f, (i % 2) * 5f), WorldPlaces.Hay);   // maize stalks
    }

    private static void Leaf(WorldPlaces.Ctx c, float s, float f, Material mat)
    {
        var q = Quaternion.Euler(0f, s * 90f, 0f); Vector3 o = new Vector3(s * 2.6f, 0.12f, f + 0.1f), d = q * Vector3.right * -s * 1.25f;
        c.m.Box(o + d, new Vector3(2.5f, 0.1f, 0.07f), q, mat); c.m.Box(o + d + Vector3.up * 1.9f, new Vector3(2.5f, 0.1f, 0.07f), q, mat); c.m.Box(o + d + Vector3.up * 0.1f, new Vector3(2.4f, 0.85f, 0.03f), q, mat);
        for (int i = 0; i <= 8; i++) c.m.Box(o + q * Vector3.right * -s * (i * 0.312f), new Vector3(0.05f, 2f, 0.05f), q, mat);
    }

    // What both homes have.
    private void Shared(WorldPlaces.Ctx c)
    {
        c.Model("t:Sidr", 5.4f, 5.4f, 0f, 5.4f); c.Model("t:Sidr", -9.5f, 6.4f, 0f, 4.6f);
        WorldPlaces.Bench(c, 3.4f, 6.6f, 140f, WorldPlaces.Wood); WorldPlaces.TeaTable(c, 3.6f, 0.4f, 3); WorldPlaces.Slab(c, 0.6f, 3.6f, 2.6f, 3.4f, WorldPlaces.Carpet, 0.12f, 20f);
        for (int i = 0; i < 3; i++) WorldPlaces.Jar(c, -11.6f + i * 0.62f, 4.8f, 1.2f);
        // tool lean-to along the back wall: posts, sheet roof, tools on the wall, crates and sacks
        for (int i = 0; i < 3; i++) c.m.Box(new Vector3(2.6f + i * 2.4f, 0f, -8.4f), new Vector3(0.14f, 2.5f, 0.14f), Quaternion.identity, WorldPlaces.Trunk);
        c.m.Box(new Vector3(5f, 2.55f, -9.9f), new Vector3(5.6f, 0.08f, 3.6f), Quaternion.Euler(-6f, 0f, 0f), WorldPlaces.SheetRust);
        if (!c.Model("m:Props/ToolRack", 4.9f, -11.35f, 0f))
        for (int i = 0; i < 5; i++) { c.m.Box(new Vector3(3.2f + i * 0.8f, 0.5f, -11.55f), new Vector3(0.05f, 1.5f, 0.05f), Quaternion.Euler(0f, 0f, i % 2 * 4f - 2f), WorldPlaces.WoodPale); c.m.Box(new Vector3(3.2f + i * 0.8f, 1.9f, -11.5f), new Vector3(i % 2 == 0 ? 0.32f : 0.2f, 0.1f, 0.12f), Quaternion.identity, WorldPlaces.SteelDark); }
        WorldPlaces.Crates(c, 3.2f, -9.6f, 6); WorldPlaces.Sacks(c, 6.6f, -10f, 7); WorldPlaces.Barrel(c, 7.9f, -8.8f, WorldPlaces.SheetBlue); WorldPlaces.Tyres(c, 12.8f, -4.4f, 3);
        // washing line
        if (!c.Model("m:Props/WashLine", -13.6f, -5.8f, 0f))
        {
            foreach (float s in new[] { 0f, 4.4f }) c.m.Box(new Vector3(-13.6f, 0f, -3.6f - s), new Vector3(0.09f, 2f, 0.09f), Quaternion.identity, WorldPlaces.Wood);
            c.m.Box(new Vector3(-13.6f, 1.92f, -5.8f), new Vector3(0.02f, 0.02f, 4.4f), Quaternion.identity, WorldPlaces.SteelDark); for (int i = 0; i < 5; i++) c.m.Box(new Vector3(-13.6f, 1.05f - (i % 2) * 0.2f, -4.2f - i * 0.8f), new Vector3(0.03f, 0.85f + (i % 2) * 0.2f, 0.6f), Quaternion.identity, WorldPlaces.Cloth(i + 3));
        }
        // chicken run
        WorldPlaces.Rail(c, 9.4f, 5f, 13.6f, 5f, 1f, WorldPlaces.WoodPale, 4, true, 1.2f); WorldPlaces.Rail(c, 9.4f, 9f, 13.6f, 9f, 1f, WorldPlaces.WoodPale, 4, true, 1.2f); WorldPlaces.Rail(c, 13.6f, 5f, 13.6f, 9f, 1f, WorldPlaces.WoodPale, 4, true, 1.2f); WorldPlaces.Rail(c, 9.4f, 5f, 9.4f, 9f, 1f, WorldPlaces.WoodPale, 4, true, 1.2f);
        if (!c.Model("m:Props/Coop", 12.8f, 8.2f, 180f))
        { c.m.Box(new Vector3(12.8f, 0.35f, 8.2f), new Vector3(1.3f, 0.8f, 1.1f), Quaternion.identity, WorldPlaces.WoodPale); c.m.Box(new Vector3(12.8f, 1.15f, 8.2f), new Vector3(1.6f, 0.08f, 1.4f), Quaternion.Euler(8f, 0f, 0f), WorldPlaces.SheetRust); }
        else WorldPlaces.Solid(c, 12.8f, 8.2f, 1.4f, 1.3f, 1.2f);
        c.Model("m:Props/Feeder", 10.6f, 6.3f, 0f);
        // three pools of light: door, yard tree, gate
        c.lamps.Add(new Vector3(-5.5f, 2.6f, -2.2f)); c.lamps.Add(new Vector3(4.6f, 2.7f, 4.4f)); c.lamps.Add(new Vector3(3.1f, 3.5f, HalfDepth + 0.6f));
        foreach (var l in new[] { new Vector3(4.6f, 2.7f, 4.4f), new Vector3(3.1f, 3.5f, HalfDepth + 0.6f), new Vector3(-3.1f, 3.5f, HalfDepth + 0.6f) }) c.m.Box(l, new Vector3(0.24f, 0.32f, 0.24f), Quaternion.identity, WorldPlaces.Glow(1f, 0.74f, 0.4f));
    }

    private void Palm(float x, float z, string age)
    {
        Vector3 p = G(x, z); if (OpenWorld.Instance != null && OpenWorld.Instance.RoadNear(p, 1.6f)) return;
        if ((Mathf.Abs(x) > HalfWidth || Mathf.Abs(z) > HalfDepth) && DesertDressing.Instance != null && !DesertDressing.Instance.OpenGround(p, 1f)) return;   // not inside a greenhouse
        var go = MazraaModels.Spawn("DatePalm/DatePalm_" + age, transform);
        if (go == null) { Vegetation.PlaceTree(p, TreeType.DatePalm, Mathf.RoundToInt(x * 13f + z) + 500, transform, false); return; }
        go.transform.position = p - Vector3.up * 0.05f; go.transform.rotation = Quaternion.Euler(0f, x * 53f + z * 17f, 0f); TreeSway.Add(go.transform);
        var col = new GameObject("Collider") { layer = DesertProps.PropLayer }; col.transform.SetParent(transform, false); col.transform.position = p + Vector3.up * 1.2f; col.AddComponent<BoxCollider>().size = new Vector3(0.5f, 2.4f, 0.5f);
        Models++;
    }

    // ------------------------------------------------------------------ the house grows

    /// <summary>Show the farmhouse with this many finished stages of the project "house" (0 = the grandfather's one room).</summary>
    public void SetStage(int ready)
    {
        if (ready == stage && house != null) return;
        stage = ready;
        if (house != null) Destroy(house.gameObject);
        if (extra != null) Destroy(extra.gameObject);
        house = new GameObject("Farmhouse").transform; house.SetParent(transform, false); house.localPosition = new Vector3(-5.6f, 0f, -5.6f);
        extra = new GameObject("Farmhouse additions").transform; extra.SetParent(transform, false);
        string id = delta ? (ready <= 1 ? "Delta/DeltaHouse_Wash" : "Delta/DeltaHouse_Brick") : "NajdHouse/NajdHouse_" + Mathf.Clamp(ready <= 1 ? 1 : ready, 1, 4);
        if (MazraaModels.Has(id))
        {
            // Najd: the stages share the first room, so the model is put down by its own origin and only grows
            var m = MazraaModels.Spawn(id, house); Bounds b = PlaceModel.LocalBounds(house);
            if (delta) m.transform.localPosition -= new Vector3(b.center.x, 0f, b.center.z); else Fit(b);
            b = PlaceModel.LocalBounds(house); if (b.size.y < 1f) b = new Bounds(new Vector3(0f, 2f, 0f), new Vector3(6f + ready, 4.4f + ready * 1.2f, 5f + ready));   // a model without readable meshes
            Box(house, new Vector3(b.center.x, b.size.y * 0.5f, b.center.z), new Vector3(b.size.x * 0.92f, b.size.y, b.size.z * 0.9f));
        }
        else
        {
            var c = new WorldPlaces.Ctx { m = new WorldMesh(), cols = new List<WorldCollider>(), rnd = new System.Random(3), delta = delta };
            if (delta) WorldPlaces.DeltaHouse(c, 0f, 0f, 8.6f, 7.4f, ready <= 1 ? 1 : 2, 0f, 0, true); else WorldPlaces.NajdHouse(c, 0f, 0f, 7f + Mathf.Min(ready, 4) * 1.4f, 6.5f + Mathf.Min(ready, 4) * 0.6f, ready >= 3 ? 6.8f : 4.2f, 0f, 0);
            c.m.Emit(house, "Farmhouse", true); foreach (var q in c.cols) Box(house, q.center, q.size);
        }
        // what a stage adds beside the main house
        var add = new List<PlaceModel>();
        if (!delta && ready == 1) add.Add(new PlaceModel { id = "m:NajdKit/NajdRoom", x = -11.4f, z = -8.8f, yaw = 90f });
        if (!delta && ready >= 5) add.Add(new PlaceModel { id = "m:NajdKit/NajdTower", x = 13f, z = -5.2f, yaw = 0f });
        if (delta && ready >= 3) add.Add(new PlaceModel { id = "m:Delta/DeltaHouse_Wash", x = 3.4f, z = -8.4f, yaw = 0f, size = 7.4f });
        foreach (var a in add) if (PlaceModel.Has(a.id)) { a.Spawn(extra); Box(extra, new Vector3(a.x, 1.6f, a.z), a.id.Contains("Tower") ? new Vector3(3.2f, 9f, 3.2f) : a.id.Contains("Wash") ? new Vector3(6.6f, 4.6f, 5.6f) : new Vector3(3.6f, 3.4f, 4.2f)); }
        GroundSnap.Invalidate();
    }

    // The bigger stages reach sideways and back from the first room: move the origin so nothing leaves the yard.
    private void Fit(Bounds b)
    {
        Vector3 p = house.localPosition; float x0 = -HalfWidth + 1f, x1 = 2f, z0 = -HalfDepth + 1f;
        if (p.x + b.max.x > x1 + 1.6f) p.x = x1 + 1.6f - b.max.x;
        if (p.x + b.min.x < x0) p.x = x0 - b.min.x;
        if (p.z + b.min.z < z0) p.z = z0 - b.min.z;
        house.localPosition = p;
    }

    private static void Box(Transform t, Vector3 c, Vector3 s) { var g = new GameObject("Collider") { layer = DesertProps.PropLayer }; g.transform.SetParent(t, false); g.transform.localPosition = c; g.AddComponent<BoxCollider>().size = s; }
}
