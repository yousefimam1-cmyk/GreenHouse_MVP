using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The part of the open world that comes and goes with the player, so a 4 x 4 km map costs the frame what a small one did:
/// - chunks (trees with LODs, animals, props) are built a little every frame (StreamBudgetMs) when the player gets near,
///   switched off further away and thrown away far away; until then a merged far mesh stands in;
/// - open water: one ribbon per river / canal / drain, the lagoon as one sheet;
/// - the plain, roadside and dyke scenery, the base sites and secrets (WorldPlan);
/// - arrival at places (WorldEvents.PlaceReached), secrets, and pulling a sunk vehicle out of deep water.
/// </summary>
public partial class OpenWorld
{
    /// <summary>A piece of the world that exists only near the player.</summary>
    public class Chunk
    {
        public string name; public Vector3 c; public float near;            // built within this distance
        public System.Func<Transform, IEnumerator> build;                   // yields between small steps
        public GameObject far;                                              // stands in for it when it is not there
        internal GameObject go; internal IEnumerator run; internal bool ready;
    }
    public const float StreamBudgetMs = 1.2f;
    private readonly List<Chunk> chunks = new List<Chunk>();
    private Chunk building;
    private readonly System.Diagnostics.Stopwatch streamWatch = new System.Diagnostics.Stopwatch();
    private Transform streamRoot;
    /// <summary>Longest time one frame spent on streaming (ms), chunks alive (tests, overlay).</summary>
    public float StreamWorstMs { get; private set; }
    public int ChunksReady { get { int n = 0; foreach (var c in chunks) if (c.ready) n++; return n; } }
    public int ChunkCount => chunks.Count;

    public void AddChunk(Chunk c) => chunks.Add(c);

    private void ClearStream()
    {
        foreach (var c in chunks) if (c.go != null) Destroy(c.go);
        chunks.Clear(); building = null; streamRoot = null; away.Clear(); Water.Clear();
    }

    private float NearScale => GraphicsEnhancer.Preset <= GraphicsEnhancer.PresetLow ? 0.6f : GraphicsEnhancer.Preset == GraphicsEnhancer.PresetMedium ? 0.8f : 1f;

    // 4 times a second: what should exist around the player.
    private void Stream(Vector3 a)
    {
        float k = NearScale; Chunk want = null; float bd = float.MaxValue;
        foreach (var c in chunks)
        {
            float d = Mathf.Min(Flat(c.c - a).magnitude, Flat(c.c - eye).magnitude), near = c.near * k;
            if (c.ready)
            {
                bool on = d < near * 1.15f;
                if (c.go != null && c.go.activeSelf != on) c.go.SetActive(on);
                if (d > near * 2.2f) { Destroy(c.go); c.go = null; c.ready = false; }
            }
            else if (d < near && d < bd && c.run == null) { bd = d; want = c; }
            else if (c.run != null && c != building && d > near * 1.5f) Drop(c);
            // the stand-in: hidden only while the real thing is shown (and out of sight beyond the scenery distance)
            if (c.far != null) { bool f = !(c.ready && c.go != null && c.go.activeSelf) && d < 900f; if (c.far.activeSelf != f) c.far.SetActive(f); }
        }
        if (building == null && want != null) Begin(want);
    }

    private void Begin(Chunk c)
    {
        if (streamRoot == null) { streamRoot = new GameObject("Streamed").transform; streamRoot.SetParent(root, false); }
        c.go = new GameObject(c.name); c.go.transform.SetParent(streamRoot, false); c.go.transform.position = c.c; c.go.SetActive(false);
        c.run = c.build(c.go.transform); building = c;
    }

    private static void Drop(Chunk c) { if (c.go != null) Destroy(c.go); c.go = null; c.run = null; c.ready = false; }

    // Every frame: a little of the chunk under construction.
    private void PumpStream()
    {
        if (building == null) return;
        streamWatch.Restart();
        var c = building;
        try { while (streamWatch.Elapsed.TotalMilliseconds < StreamBudgetMs) if (!c.run.MoveNext()) { Finish(c); break; } }
        catch (System.Exception e) { Debug.LogWarning("[OpenWorld] chunk " + c.name + ": " + e.Message); Finish(c); }
        StreamWorstMs = Mathf.Max(StreamWorstMs, (float)streamWatch.Elapsed.TotalMilliseconds);
    }

    private void Finish(Chunk c) { c.run = null; c.ready = true; building = null; if (c.go != null) c.go.SetActive(true); if (c.far != null) c.far.SetActive(false); }

    /// <summary>Build every chunk around p right now (after a teleport behind a fade, robot pictures, tests).</summary>
    public void StreamNow(Vector3 p)
    {
        if (Layout == null) return;
        if (building != null) { while (building != null && building.run.MoveNext()) { } if (building != null) Finish(building); }
        foreach (var c in chunks)
            if (!c.ready && Flat(c.c - p).magnitude < c.near * NearScale) { Begin(c); while (c.run.MoveNext()) { } Finish(c); }
        eye = p; Stream(p); Cull(p); RaiseRoads(p);
        GroundCover.Refresh(p);
    }

    private void LateUpdate() { if (Layout != null) PumpStream(); }

    // ------------------------------------------------------------------ water

    /// <summary>Names of the water sheets that were built (tests).</summary>
    public readonly List<string> Water = new List<string>();

    /// <summary>World height of the open water at p, NaN = none.</summary>
    public float WaterY(Vector3 p) => Shape == null ? float.NaN : BaseY + Shape.WaterAt(p.x, p.z);
    /// <summary>Metres of water over the ground at p (0 = dry).</summary>
    public float WaterDepth(Vector3 p) { float y = WaterY(p); return float.IsNaN(y) ? 0f : Mathf.Max(0f, y - GroundY(p)); }

    private void BuildWater()
    {
        var holder = new GameObject("Water").transform;
        holder.SetParent(root, false);
        var mat = MaxLook.WaterMaterial();
        Material nile = null;
        if (Shape.Delta && mat != null && WaterLook.Channel() != null)
        {   // the Nile carries silt: green-brown and deep, not pool blue
            nile = new Material(mat) { name = "Water river" }; Rp.SetColor(nile, new Color(0.24f, 0.33f, 0.22f, 0.92f)); nile.SetColor("_Deep", new Color(0.11f, 0.17f, 0.125f, 1f)); owned.Add(nile);
        }
        foreach (var l in Shape.Lines)
        {
            if (float.IsNaN(l.def.water)) continue;
            // ribbons of about 500 m, so far ones are culled; the water runs (foam at the banks, ripples with the flow)
            float width = (l.def.half + l.def.bank * 0.85f) * 2f, speed = l.def.name == "river" ? 0.7f : l.def.name == "arm" ? 0.35f : l.def.name.Contains("drain") ? 0.06f : 0.4f;
            for (int i = 0; i + 1 < l.pts.Count; i += 25)
            {
                var pts = l.pts.GetRange(i, Mathf.Min(26, l.pts.Count - i));
                if (pts.Count < 2) break;
                var hs = new List<float>(); foreach (var p in pts) hs.Add(BaseY + l.def.water);
                WaterLook.Strip(holder, pts, hs, width, speed, nile != null ? nile : mat, "Water " + l.def.name);
            }
            Water.Add(l.def.name);
        }
        // still water (pools, lagoon): the same material without flow and bank foam
        if (WaterLook.Channel() != null && mat != null) { mat = new Material(mat); WaterLook.Still(mat); owned.Add(mat); }
        foreach (var q in Shape.Pools)
        {
            var m = new WorldMesh(); m.Disc(new Vector3(q.c.x, BaseY + q.c.y, q.c.z), q.r + 5f, 32, mat); m.Emit(holder, "Water pool", false); Water.Add("pool");
        }
        if (Shape.Delta)
        {
            var m = new WorldMesh(); float y = BaseY + WorldPlan.LagoonWater; const float step = 60f; float cx = Layout.Center.x, cz = Layout.Center.z;
            for (float x = 200f; x < Layout.Half + 900f; x += step)
            {
                float z0 = WorldPlan.Along(WorldPlan.LagoonShore, x) - 14f, z1 = WorldPlan.Along(WorldPlan.LagoonShore, x + step) - 14f, far = Layout.Half + 1100f;
                for (int k = 0; k < 4; k++)
                {
                    float a = k / 4f, b = (k + 1) / 4f; a *= a; b *= b;
                    m.AddQuad(mat, new Vector3(cx + x, y, cz + Mathf.Lerp(z0, far, a)), new Vector3(cx + x, y, cz + Mathf.Lerp(z0, far, b)), new Vector3(cx + x + step, y, cz + Mathf.Lerp(z1, far, b)), new Vector3(cx + x + step, y, cz + Mathf.Lerp(z1, far, a)));
                }
            }
            m.Emit(holder, "Water lagoon", false); Water.Add("lagoon");
        }
    }

    // ------------------------------------------------------------------ trees and roadside

    /// <summary>Orchards of the Delta (no field crop under the trees).</summary>
    public readonly List<Vector3> Orchards = new List<Vector3>();
    public bool InOrchard(Vector3 q) { foreach (var o in Orchards) if (Flat(o - q).sqrMagnitude < 26f * 26f) return true; return false; }
    private struct TreeSpot { public Vector3 p; public TreeType type; }

    private void BuildScenery()
    {
        var rnd = new System.Random(BuiltRegion.Length * 977 + 31);
        var L = Layout; var S = Shape;
        Trees = 0; Orchards.Clear();
        float density = Mathf.Clamp(GraphicsEnhancer.DressingDensity, 0f, 1.5f);
        var spots = new List<TreeSpot>();
        System.Action<Vector3, TreeType, float> plant = (p, t, clear) => { if (FreeSpot(p, clear)) spots.Add(new TreeSpot { p = p, type = t }); };
        System.Func<float> R = () => (float)rnd.NextDouble();
        if (L.Delta)
        {
            foreach (var l in S.Lines)
            {
                if (l.def.kind != WorldPlan.LineKind.Water || l.def.name == "arm") continue;
                float off = l.def.half + l.def.bank + (l.def.dyke > 0f ? l.def.dykeHalf + 4.5f : 3f), step = l.def.name == "canal" ? 13f : l.def.name == "river" ? 30f : 34f;
                foreach (float side in l.def.name == "canal" ? new[] { -1f } : new[] { -1f, 1f }) Along(l.pts, step, (p, d) =>
                {
                    Vector3 q = p + Vector3.Cross(Vector3.up, d) * (off * side + (R() - 0.5f) * 1.5f);
                    plant(q, TreeSpecies.Pick(l.def.name == "river" ? Habitat.DeltaRiver : l.def.name.Contains("drain") ? Habitat.DeltaDrain : Habitat.DeltaCanal, R()), 0.4f);
                });
            }
            foreach (var r in L.Roads)   // shade trees along the highway and the asphalt roads
            {
                if (r.inCore || r.ferry || !r.asphalt || r.name.StartsWith("poi:")) continue;
                float side = 1f;
                Along(r.path, r.highway ? 24f : 40f, (p, d) => { side = -side; plant(p + Vector3.Cross(Vector3.up, d) * side * (r.width * 0.5f + 7f), TreeSpecies.Pick(r.highway ? Habitat.DeltaRoad : R() < 0.5f ? Habitat.DeltaRoad : Habitat.DeltaCanal, R()), 0.2f); });
            }
            for (int i = 0; i < 110; i++)   // palm clumps, single mulberries and a few old sycamores on the field corners
            {
                Vector3 p = Anywhere(rnd); var t = TreeSpecies.Pick(Habitat.DeltaField, R()); int n = t == TreeType.DatePalm ? 1 + rnd.Next(5) : 1;
                for (int k = 0; k < n; k++) plant(p + new Vector3((R() - 0.5f) * 11f, 0f, (R() - 0.5f) * 11f), t, 3f);
            }
            for (int i = 0, made = 0; i < 200 && made < 14; i++)   // mango and orange orchards: 6 x 5 trees on an 8 m grid
            {
                Vector3 p = Anywhere(rnd); if (!FreeSpot(p, 26f)) continue; made++; Vector3 row = S.RowDirection(p.x, p.z), across = Vector3.Cross(Vector3.up, row);
                for (int a = -3; a <= 2; a++) for (int b = -2; b <= 2; b++) plant(p + row * (a * 8f + 4f) + across * (b * 8f), TreeType.Mango, 0.5f);
                Orchards.Add(p);
            }
            Vector3 isl = L.Center + new Vector3(-1800f, 0f, -1000f);
            for (int i = 0; i < 230; i++) { Vector3 q = isl + new Vector3((R() - 0.5f) * 190f, 0f, (R() - 0.5f) * 460f); if (S.CanalDistance(q.x, q.z) > 9f) plant(q, TreeSpecies.Pick(Habitat.DeltaOrchard, R()), 0f); }
        }
        else
        {
            // the oasis: date palms on an 8 m grid in blocks split by the channels
            var oasis = L.Poi("oasis");
            if (oasis != null)
                for (int x = -14; x <= 14; x++)
                    for (int z = -14; z <= 14; z++)
                    {
                        if (x % 5 == 0 || z % 7 == 0) continue;
                        Vector3 q = oasis.pos + new Vector3(x * 8f + (R() - 0.5f) * 1.6f, 0f, z * 8f + (R() - 0.5f) * 1.6f); q.y = 0f;
                        float d = Flat(q - oasis.pos).magnitude, pool = Flat(q - L.Center - new Vector3(-600f, 0f, 1668f)).magnitude;
                        if (d > 118f || pool < 27f || S.RoadDistance(q, out _, out _) < 7f || !WorldPlaces.Clear(oasis, q, 5f)) continue;
                        spots.Add(new TreeSpot { p = q, type = TreeType.DatePalm });
                    }
            var wadi = S.Lines[0];
            Along(wadi.pts, 17f, (p, d) => { Vector3 q = p + Vector3.Cross(Vector3.up, d) * ((R() - 0.5f) * 62f); if (R() < 0.75f) plant(q, TreeSpecies.Pick(Habitat.NajdWadi, R()), 1f); });
            for (int i = 0; i < 420; i++)
            {
                Vector3 p = Anywhere(rnd);
                if (S.PlateauMask(p.x, p.z) > 0.05f) continue;
                if (S.RedSands(p.x, p.z) > 0.3f) continue;   // below
                if (i % 11 == 0) for (int k = 0; k < 3 + rnd.Next(4); k++) plant(p + new Vector3((R() - 0.5f) * 40f, 0f, (R() - 0.5f) * 40f), TreeType.Acacia, 3f);   // acacia groups
                else plant(p, TreeSpecies.Pick(Habitat.NajdPlain, R()), 3f);
            }
            foreach (var poi in L.Pois)   // athel wind-break rows on the north side of the farms
            {
                if (poi.kind != PoiKind.Neighbour && poi.kind != PoiKind.Dairy && poi.kind != PoiKind.Fodder && poi.kind != PoiKind.Silo) continue;
                foreach (float off in new[] { 0f, 7f }) for (int i = -9; i <= 9; i++) plant(poi.pos + new Vector3(i * 5.5f + off * 0.4f, 0f, poi.radius + 13f + off), TreeType.Athel, 0.2f);
            }
            for (int i = 0, clumps = 0; i < 4000 && clumps < 120; i++)   // ghada and arfaj on the red sands
            {
                Vector3 p = Anywhere(rnd); if (S.RedSands(p.x, p.z) < 0.3f) continue;
                clumps++;
                for (int k = 0; k < 2 + rnd.Next(4); k++) plant(p + new Vector3((R() - 0.5f) * 26f, 0f, (R() - 0.5f) * 26f), TreeSpecies.Pick(Habitat.NajdSand, R()), 2f);
            }
            if (S.PondRadius > 0f)
                for (int i = 0; i < 16; i++)
                {
                    Vector3 q = S.Pond + Quaternion.Euler(0f, i * 22.5f + R() * 10f, 0f) * Vector3.forward * (S.PondRadius + 3f + R() * 6f);
                    if (S.RoadDistance(q, out _, out _) >= 8f) spots.Add(new TreeSpot { p = q, type = TreeType.DatePalm });
                }
        }
        if (density < 0.99f) { var keep = new List<TreeSpot>(); foreach (var t in spots) if (R() < Mathf.Max(0.35f, density)) keep.Add(t); spots = keep; }
        // 160 m cells: LOD trees near the player, one merged low mesh per cell further away
        var trees = new GameObject("Scenery").transform; trees.SetParent(root, false);
        const float cell = 160f;
        var cells = new Dictionary<long, List<TreeSpot>>();
        foreach (var t in spots)
        {
            long k = ((long)Mathf.FloorToInt(t.p.x / cell) << 32) ^ (uint)Mathf.FloorToInt(t.p.z / cell);
            if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<TreeSpot>();
            l.Add(t); Trees++;
        }
        foreach (var kv in cells)
        {
            var list = kv.Value; Vector3 c = Vector3.zero; foreach (var t in list) c += t.p / list.Count;
            var m = new WorldMesh(); var fr = new System.Random(list.Count * 31 + 7); var cards = new Dictionary<Material, List<CombineInstance>>();
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i]; t.p = Base(t.p, 0.3f); list[i] = t; Vector3 o = t.p - new Vector3(c.x, 0f, c.z);
                if (TreeModels.AddFar(cards, o, t.p, t.type)) continue;
                TreeSpecies.Far(m, t.type, o, fr);
            }
            var far = new GameObject("Far trees"); far.transform.SetParent(trees, false); far.transform.position = c; TreeModels.EmitFar(cards, far.transform);
            foreach (var r in m.Emit(far.transform, "Trees", false)) r.receiveShadows = false;
            AddChunk(new Chunk { name = "Trees", c = c, near = 190f, far = far, build = t => Plant(t, list) });
        }
        Roadside(rnd, trees);
    }

    private static IEnumerator Plant(Transform parent, List<TreeSpot> list)
    {
        foreach (var t in list) { Vegetation.PlaceTree(t.p, t.type, 0, parent, false); yield return null; }
    }

    private Vector3 Anywhere(System.Random rnd) => new Vector3(Layout.Center.x + ((float)rnd.NextDouble() * 2f - 1f) * (Layout.Half - 40f), 0f, Layout.Center.z + ((float)rnd.NextDouble() * 2f - 1f) * (Layout.Half - 40f));

    /// <summary>Call at(point, direction) every step metres along a polyline.</summary>
    private static void Along(List<Vector3> path, float step, System.Action<Vector3, Vector3> at)
    {
        float left = step * 0.5f;
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 a = Flat(path[i - 1]), d = Flat(path[i]) - a; float len = d.magnitude;
            if (len < 1e-3f) continue;
            d /= len;
            while (left < len) { at(a + d * left, d); left += step; }
            left -= len;
        }
    }

    // Power poles with sagging lines along the asphalt roads, and every 250-350 m of road something to see.
    private void Roadside(System.Random rnd, Transform parent)
    {
        var cells = new Dictionary<long, (WorldMesh m, Vector3 c)>(); const float cell = 400f;
        System.Func<Vector3, (WorldMesh m, Vector3 c)> at = p =>
        {
            int x = Mathf.FloorToInt(p.x / cell), z = Mathf.FloorToInt(p.z / cell); long k = ((long)x << 32) ^ (uint)z;
            if (!cells.TryGetValue(k, out var v)) cells[k] = v = (new WorldMesh(), new Vector3((x + 0.5f) * cell, 0f, (z + 0.5f) * cell));
            return v;
        };
        Landmarks = 0;
        foreach (var r in Layout.Roads)
        {
            if (r.inCore || r.ferry || r.name.StartsWith("poi:") || r.name == "farmroad") continue;
            if (r.asphalt && !r.highway)
            {
                Vector3? last = null;
                Along(r.path, 45f, (p, d) =>
                {
                    Vector3 side = Vector3.Cross(Vector3.up, d), q = p + side * (r.width * 0.5f + 4.5f);
                    if (Shape.Built(q.x, q.z) > 0.2f && Shape.RoadDistance(q, out _, out _) < 6f) { last = null; return; }
                    q = OnGround(q); var c = at(q); Vector3 o = q - c.c;
                    WorldPlaces.Pole(c.m, o, Quaternion.LookRotation(d));
                    if (last.HasValue && Flat(last.Value - q).magnitude < 60f)
                        foreach (float x in new[] { -0.75f, 0.75f }) WorldPlaces.Wire(c.m, last.Value - c.c + side * x + Vector3.up * 7.35f, o + side * x + Vector3.up * 7.35f);
                    last = q;
                });
            }
            Along(r.path, 290f, (p, d) =>
            {
                for (int t = 0; t < 6; t++)
                {
                    Vector3 q = p + Vector3.Cross(Vector3.up, d) * ((rnd.Next(2) * 2 - 1) * (r.width * 0.5f + 11f + (float)rnd.NextDouble() * 10f)) + d * ((float)rnd.NextDouble() - 0.5f) * 60f;
                    if (!FreeSpot(q, 6f) || Slope(q, 4f) > 0.2f) continue;
                    var c = at(q);
                    WorldPlaces.RoadsideProp(c.m, OnGround(q) - c.c, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f), Layout.Delta, rnd); Landmarks++;
                    break;
                }
            });
        }
        foreach (var v in cells.Values)
        {
            var go = new GameObject("Roadside"); go.transform.SetParent(parent, false); go.transform.position = v.c;
            var cols = new List<WorldCollider>(); Vector3 at0 = v.c; WorldSolids.Fill(v.m, cols, q => TerrainY(q + at0), null, q => OnRoad(q + at0));
            v.m.Emit(go.transform, "Roadside", true); if (!Rp.ResidentDrawer) StaticBatchingUtility.Combine(go); Colliders(go, cols);
            culled.Add((go, v.c, 750f));
        }
    }

    /// <summary>Roadside things to see (pump huts, cairns, ruined walls...).</summary>
    public int Landmarks { get; private set; }

    public float Slope(Vector3 p, float r)
    {
        float x = GroundY(p + Vector3.right * r) - GroundY(p - Vector3.right * r), z = GroundY(p + Vector3.forward * r) - GroundY(p - Vector3.forward * r);
        return Mathf.Sqrt(x * x + z * z) / (2f * r);
    }

    // ------------------------------------------------------------------ base sites, secrets

    private readonly Dictionary<string, float> away = new Dictionary<string, float>();
    public static string SecretKey(string id) => "mazraa.world.secret." + id;
    public bool Found(string secretId) => SaveData.GetInt(SecretKey(secretId), 0) == 1;
    public Vector3 SpotPos(SpotDef s) => OnGround(new Vector3(Layout.Center.x + s.x, 0f, Layout.Center.z + s.z));

    private void BuildSpots()
    {
        var holder = new GameObject("Spots").transform; holder.SetParent(root, false);
        foreach (var s in WorldPlan.Bases(Layout.Delta)) Spot(holder, s, 500f);
        foreach (var s in WorldPlan.Secrets(Layout.Delta)) Spot(holder, s, 260f);
        GroundCover.Attach(this);
    }

    private void Spot(Transform parent, SpotDef s, float view)
    {
        var go = new GameObject("Spot " + s.id); go.transform.SetParent(parent, false); go.transform.position = SpotPos(s);
        var m = new WorldMesh(); var cols = new List<WorldCollider>();
        WorldPlaces.BuildSpot(m, cols, s.id, p => GroundY(go.transform.position + p) - go.transform.position.y);
        if (s.id == "najd_grandfather_palm" && MazraaModels.Has(WorldPlaces.OldPalm)) { var old = MazraaModels.Spawn(WorldPlaces.OldPalm, go.transform); if (old != null) old.transform.localScale *= 1.3f; }
        WorldSolids.Fill(m, cols, p => TerrainY(go.transform.position + p) - go.transform.position.y, null, q => OnRoad(go.transform.position + q));
        m.Emit(go.transform, s.id, true); Colliders(go, cols);
        culled.Add((go, go.transform.position, view));
    }

    /// <summary>On a carriageway (with the wheels' width): nothing solid may be added here.</summary>
    private bool OnRoad(Vector3 p) { bool asphalt; float half; float d = Shape.RoadDistance(p, out asphalt, out half); return d < half - 0.2f; }

    /// <summary>The box colliders of a merged piece of the world (solid, ground raycasts ignore them).</summary>
    private static void Colliders(GameObject visual, List<WorldCollider> cols)
    {
        if (cols.Count == 0) return;
        foreach (var c in cols)
        {
            BoxCollider bc;
            if (Mathf.Abs(Mathf.DeltaAngle(c.yaw, 0f)) < 0.5f) { bc = visual.AddComponent<BoxCollider>(); bc.center = c.center; }
            else
            {   // turned piece (a stall at an angle, a parked tractor): its own box, exactly as turned as its mesh
                var holder = new GameObject("Collider");
                holder.layer = DesertProps.PropLayer;
                holder.transform.SetParent(visual.transform, false);
                holder.transform.localPosition = c.center;
                holder.transform.localRotation = Quaternion.Euler(0f, c.yaw, 0f);
                bc = holder.AddComponent<BoxCollider>();
                bc.center = Vector3.zero;
            }
            bc.size = c.size;
        }
        visual.layer = DesertProps.PropLayer;
    }

    // ------------------------------------------------------------------ arrivals (4 times a second)

    public const float ReachPad = 12f, ReachAgain = 150f;
    private float sunk;

    private void TickPlaces(Vector3 a)
    {
        foreach (var p in Layout.Pois)
        {
            if (p.kind == PoiKind.Land) continue;
            float d = Flat(a - p.pos).magnitude, r = Mathf.Max(p.radius, p.reach);
            bool out_ = !away.TryGetValue(p.id, out var st) || st > 0f;
            if (out_ && d < r + ReachPad) { away[p.id] = 0f; WorldEvents.RaiseReached(p.id); }
            else if (!out_ && d > r + ReachAgain) away[p.id] = 1f;
        }
        foreach (var s in WorldPlan.Secrets(Layout.Delta))
        {
            float dx = a.x - Layout.Center.x - s.x, dz = a.z - Layout.Center.z - s.z;
            if (dx * dx + dz * dz > s.r * s.r || Found(s.id)) continue;
            SaveData.SetInt(SecretKey(s.id), 1);
            Alert(Loc.T("Secret found: {0}", Loc.Raw(s.nameEn)));
            WorldEvents.RaiseSecret(s.id);
        }
        // a vehicle in deep water is put back on the road after a moment
        var v = Vehicle.Current;
        if (v != null && WaterDepth(v.transform.position) > 0.85f) { sunk += 0.25f; if (sunk >= 1.5f && StuckRescue.Instance != null) { sunk = 0f; StuckRescue.Instance.Rescue(v.transform, true); } }
        else sunk = 0f;
    }
}
