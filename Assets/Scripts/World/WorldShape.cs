using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ground height of the open world (metres, relative to the scene terrain's base) and its surface layers.
/// Najd: rolling plain, a 55-70 m two-step sandstone cliff to the west, red dunes in the south, an oasis basin and a
/// jebel in the north, a wadi across the map; Nile Delta: flat alluvium with a river (dykes, side arm, island), canals,
/// drains, a lagoon and a railway bank (WorldPlan holds the lines). Both rise into a soft edge at the map's
/// rim and blend into the scene terrain at its edges. Roads, pads and fields are flattened (spatial hash of features,
/// so a heightmap sample only looks at the few features near it). Pure maths: the same function makes the heightmaps
/// and places every object, so nothing floats or sinks.
/// </summary>
public class WorldShape
{
    public const float MinH = -30f, Range = 170f;   // heightmap span below / above the scene terrain's base
    public const float EdgeBand = 160f;

    public readonly string Region;
    public readonly Vector3 CoreMin, CoreMax, Center;
    public readonly float Half;
    private readonly Func<Vector3, float> coreHeight;
    public bool Delta => Region == "nile_delta";

    /// <summary>A wadi, river, canal or railway bank of this map.</summary>
    public class GroundLine { public WorldPlan.LineDef def; public List<Vector3> pts; public float reach; }
    public readonly List<GroundLine> Lines = new List<GroundLine>();
    // line segments by 50 m cell, grouped by line (a height sample only looks at the segments near it)
    private const float LineCell = 50f;
    private struct LineSeg { public Vector3 a, b; public int line; public float fa, fb; }
    private readonly Dictionary<long, List<LineSeg>> lineGrid = new Dictionary<long, List<LineSeg>>();
    /// <summary>The water lines as polylines (river, canals, drains).</summary>
    public readonly List<List<Vector3>> Canals = new List<List<Vector3>>();
    /// <summary>Round open water with a flat bed: town pond, spring, reservoir (centre with y = water surface, radius).</summary>
    public readonly List<(Vector3 c, float r)> Pools = new List<(Vector3, float)>();
    public Vector3 Pond { get; private set; }
    public float PondRadius { get; private set; }

    private struct Feature
    {
        public Vector3 a, b; public float ha, hb, flat, shoulder, half, yaw; public bool disc, road, asphalt, basin, tilled, land;
    }
    private readonly List<Feature> features = new List<Feature>();
    private const float Cell = 40f;
    /// <summary>Ground kept dead flat beyond the road's shoulders (m), so the road strip never meets a slope at its edge.</summary>
    public const float RoadFlatPad = 4.5f;   // more than one height sample (4 m)
    private readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();

    public WorldShape(string region, Vector3 coreMin, Vector3 coreMax, Func<Vector3, float> coreHeight)
    {
        Region = region ?? Regions.DefaultId;
        CoreMin = coreMin; CoreMax = coreMax; CoreMin.y = CoreMax.y = 0f;
        Center = (CoreMin + CoreMax) * 0.5f;
        Half = WorldLayout.HalfFor(coreMin, coreMax);
        this.coreHeight = coreHeight ?? (p => 0f);
        SampleCore();
        foreach (var d in WorldPlan.Lines(Delta))
        {
            var l = new GroundLine { def = d, pts = WorldPlan.Curve(d.pts, Center, 20f), reach = d.half + d.bank + (d.dyke > 0f ? d.dykeHalf * 2f + 10f : 0f) + 24f };
            Lines.Add(l);
            if (d.kind == WorldPlan.LineKind.Water) Canals.Add(l.pts);
            AddLine(l, Lines.Count - 1);
        }
    }

    private void AddLine(GroundLine l, int index)
    {
        int n = l.pts.Count;
        for (int i = 0; i + 1 < n; i++)
        {
            Vector3 a = l.pts[i], b = l.pts[i + 1];
            // the bed falls from its start height to its end height over the first quarter of the line
            float fa = Mathf.Lerp(l.def.floorStart, l.def.floor, WorldLayout.Smooth01(i / (n * 0.25f))), fb = Mathf.Lerp(l.def.floorStart, l.def.floor, WorldLayout.Smooth01((i + 1) / (n * 0.25f)));
            int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - l.reach) / LineCell), x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + l.reach) / LineCell);
            int z0 = Mathf.FloorToInt((Mathf.Min(a.z, b.z) - l.reach) / LineCell), z1 = Mathf.FloorToInt((Mathf.Max(a.z, b.z) + l.reach) / LineCell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    long k = Key(x, z);
                    if (!lineGrid.TryGetValue(k, out var g)) lineGrid[k] = g = new List<LineSeg>();
                    g.Add(new LineSeg { a = a, b = b, line = index, fa = fa, fb = fb });
                }
        }
    }

    // Beds cut into (and dykes raised over) the ground h at a point.
    private float Carve(float x, float z, float h)
    {
        if (!lineGrid.TryGetValue(Key(Mathf.FloorToInt(x / LineCell), Mathf.FloorToInt(z / LineCell)), out var list)) return h;
        var p = new Vector3(x, 0f, z);
        float bed = float.MaxValue, bedW = 0f, bank = float.NegativeInfinity;
        for (int i = 0; i < list.Count;)
        {
            int line = list[i].line; float d = float.MaxValue, floor = 0f;
            for (; i < list.Count && list[i].line == line; i++)
            {
                float e = Seg(p, list[i].a, list[i].b, out float t);
                if (e < d) { d = e; floor = Mathf.Lerp(list[i].fa, list[i].fb, t); }
            }
            var def = Lines[line].def;
            float w = 1f - WorldLayout.Smooth01((d - def.half) / def.bank);
            if (def.kind == WorldPlan.LineKind.Rail) { h = Mathf.Lerp(h, floor, w); continue; }
            if (w > 0f) { bedW = Mathf.Max(bedW, w); bed = Mathf.Min(bed, floor); }
            if (def.dyke > 0f)
            {
                float side = 1f - WorldLayout.Smooth01((Mathf.Abs(d - def.half - def.bank - def.dykeHalf) - def.dykeHalf) / 8f);
                if (side > 0f) bank = Mathf.Max(bank, Mathf.Lerp(h, def.dyke, side));
            }
        }
        if (bank > h) h = bank;
        return bedW > 0f ? Mathf.Lerp(h, Mathf.Min(h, bed), bedW) : h;
    }

    /// <summary>Distance beyond the bed's edge of the nearest line of a kind (negative inside the bed); MaxValue = none near.</summary>
    public float LineEdge(float x, float z, WorldPlan.LineKind kind)
    {
        if (!lineGrid.TryGetValue(Key(Mathf.FloorToInt(x / LineCell), Mathf.FloorToInt(z / LineCell)), out var l)) return float.MaxValue;
        float best = float.MaxValue;
        var p = new Vector3(x, 0f, z);
        foreach (var s in l) { var def = Lines[s.line].def; if (def.kind == kind) best = Mathf.Min(best, Seg(p, s.a, s.b, out _) - def.half); }
        return best;
    }

    /// <summary>Metres inside the lagoon's shore (negative on land). Delta only.</summary>
    public float LagoonDepth(float x, float z) => Delta ? z - Center.z - WorldPlan.Along(WorldPlan.LagoonShore, x - Center.x) + (x - Center.x < 330f ? (x - Center.x - 330f) * 2f : 0f) : float.MinValue;

    /// <summary>Height of the open water surface at a point (relative to the base), or NaN when there is none.</summary>
    public float WaterAt(float x, float z)
    {
        foreach (var q in Pools) if ((x - q.c.x) * (x - q.c.x) + (z - q.c.z) * (z - q.c.z) < q.r * q.r) return q.c.y;
        if (PondRadius > 0f && (x - Pond.x) * (x - Pond.x) + (z - Pond.z) * (z - Pond.z) < (PondRadius - 2f) * (PondRadius - 2f)) return Pond.y + 0.75f;
        if (Delta && LagoonDepth(x, z) > 0f) return WorldPlan.LagoonWater;
        if (!lineGrid.TryGetValue(Key(Mathf.FloorToInt(x / LineCell), Mathf.FloorToInt(z / LineCell)), out var l)) return float.NaN;
        var p = new Vector3(x, 0f, z);
        foreach (var s in l) { var def = Lines[s.line].def; if (!float.IsNaN(def.water) && Seg(p, s.a, s.b, out _) < def.half + def.bank * 0.5f) return def.water; }
        return float.NaN;
    }

    // ------------------------------------------------------------------ natural ground

    private static float N(float x, float z, float f, float ox, float oz) => Mathf.PerlinNoise(x * f + ox, z * f + oz);

    /// <summary>The land without roads or pads (no scene blend, no edge).</summary>
    public float Natural(float x, float z)
    {
        if (Delta) return 0.7f * N(x, z, 1f / 260f, 3.1f, 1.7f) + 0.25f * N(x, z, 1f / 70f, 9.4f, 5.2f);
        float rolling = 5f * N(x, z, 1f / 320f, 11.3f, 7.9f) + 1.6f * N(x, z, 1f / 85f, 2.2f, 4.4f);
        float dx = x - Center.x, dz = z - Center.z;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        float cliff = PlateauMask(x, z), red = RedSands(x, z), basin = OasisBasin(x, z);
        float duneMask = WorldLayout.Smooth01((N(x, z, 1f / 760f, 5.5f, 8.8f) - 0.42f) / 0.2f) * WorldLayout.Smooth01((d - 430f) / 260f) * (1f - WorldLayout.Smooth01((d - 900f) / 300f) * 0.6f) * (1f - red) * (1f - basin);
        float ridge = 1f - Mathf.Abs(2f * N(x, z * 0.22f, 1f / 95f, 1.3f, 6.1f) - 1f);
        float dunes = duneMask * ridge * ridge * 12f;
        float h = rolling * (1f - 0.75f * basin) + dunes - 6f * basin;
        if (red > 0f) h = Mathf.Lerp(h, 3f + RedDune(x, z), red);
        if (cliff > 0f) h = Mathf.Lerp(h, 52f + rolling + 13f * Bump(dx + 1600f, dz - 280f, 260f), cliff);
        h += 45f * Jebel(dx, dz) * (0.75f + 0.5f * N(x, z, 1f / 45f, 3.3f, 9.1f));
        return h;
    }

    private static float Bump(float dx, float dz, float r) => WorldLayout.Smooth01(1f - Mathf.Sqrt(dx * dx + dz * dz) / r);
    private static float Jebel(float dx, float dz) => Mathf.Max(Bump(dx - 1760f, dz - 1840f, 300f), 0.8f * Bump(dx - 1560f, dz - 1890f, 190f));

    /// <summary>0..1 how deep a point is in the red sands (south-west).</summary>
    public float RedSands(float x, float z)
    {
        if (Delta) return 0f;
        float u = (x - Center.x + 950f) / 760f, v = (z - Center.z + 1640f) / 470f;
        return WorldLayout.Smooth01((1.05f - Mathf.Sqrt(u * u + v * v) + 0.18f * (N(x, z, 1f / 160f, 8.1f, 2.6f) - 0.5f)) / 0.28f);
    }

    // Long crescent ridges across the south-west wind: a gentle windward side and a steep slip face.
    private static float RedDune(float x, float z)
    {
        float bend = 46f * (N(x, z, 1f / 210f, 5.7f, 1.9f) - 0.5f) + 22f * (N(x, z, 1f / 75f, 2.3f, 7.7f) - 0.5f);
        float u = (x * 0.94f + z * 0.34f + bend * 2f) / 185f; u -= Mathf.Floor(u);
        float wave = u < 0.74f ? WorldLayout.Smooth01(u / 0.74f) : 1f - WorldLayout.Smooth01((u - 0.74f) / 0.26f);
        float height = 12f + 22f * N(x, z, 1f / 260f, 4.9f, 3.7f);
        return wave * height + 1.2f * N(x, z, 1f / 24f, 6.6f, 0.4f);
    }

    /// <summary>0..1 how deep a point is in the oasis basin (north).</summary>
    public float OasisBasin(float x, float z)
    {
        if (Delta) return 0f;
        float u = (x - Center.x + 600f) / 440f, v = (z - Center.z - 1600f) / 330f;
        return WorldLayout.Smooth01((1f - Mathf.Sqrt(u * u + v * v)) / 0.4f);
    }

    /// <summary>Najd: 0..1 how far up the west cliff a point is: scree, lower wall, a terrace, upper wall, plateau.</summary>
    public float PlateauMask(float x, float z)
    {
        if (Delta) return 0f;
        float dx = x - Center.x, dz = z - Center.z;
        if (dx > -1300f) return 0f;
        float u = WorldPlan.Along(WorldPlan.Cliff, dz) - dx + 26f * (N(x, z, 1f / 60f, 4.4f, 0.7f) - 0.5f);
        if (u < -80f) return 0f;
        if (u < -26f) return 0.1f * WorldLayout.Smooth01((u + 80f) / 54f);
        if (u < -6f) return 0.1f + 0.5f * WorldLayout.Smooth01((u + 26f) / 20f);
        if (u < 14f) return 0.6f + 0.06f * (u + 6f) / 20f;
        return 0.66f + 0.34f * WorldLayout.Smooth01((u - 14f) / 18f);
    }

    public float WadiMask(float x, float z) { if (Delta) return 0f; float d = LineEdge(x, z, WorldPlan.LineKind.Wadi); return d == float.MaxValue ? 0f : 1f - WorldLayout.Smooth01((d + 6f) / 26f); }

    /// <summary>Distance from open water as if every canal were 9 m wide (about 4.5 = the water's edge, less = in the water).</summary>
    public float CanalDistance(float x, float z)
    {
        float d = LineEdge(x, z, WorldPlan.LineKind.Water);
        if (Delta) d = Mathf.Min(d, -LagoonDepth(x, z));
        return d >= 1e6f ? float.MaxValue : d + 4.5f;
    }

    public static float Seg(Vector3 p, Vector3 a, Vector3 b, out float t)
    {
        float abx = b.x - a.x, abz = b.z - a.z;
        float len2 = abx * abx + abz * abz;
        t = len2 < 1e-6f ? 0f : Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2);
        float qx = a.x + abx * t - p.x, qz = a.z + abz * t - p.z;
        return Mathf.Sqrt(qx * qx + qz * qz);
    }

    public float CoreDistance(float x, float z)
    {
        float dx = Mathf.Max(Mathf.Max(CoreMin.x - x, 0f), x - CoreMax.x), dz = Mathf.Max(Mathf.Max(CoreMin.z - z, 0f), z - CoreMax.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public float EdgeDistance(float x, float z) => Mathf.Min(Mathf.Min(x - (Center.x - Half), Center.x + Half - x), Mathf.Min(z - (Center.z - Half), Center.z + Half - z));

    /// <summary>Ground before roads and pads: natural land, blended into the scene terrain near it, rising at the map's rim.</summary>
    public float Raw(float x, float z)
    {
        float h = Natural(x, z);
        float dc = CoreDistance(x, z);
        if (dc < 200f)
        {
            var edge = new Vector3(Mathf.Clamp(x, CoreMin.x, CoreMax.x), 0f, Mathf.Clamp(z, CoreMin.z, CoreMax.z));
            h = Mathf.Lerp(CoreEdge(edge), h, WorldLayout.Smooth01(dc / 200f));
        }
        float t = 1f - Mathf.Clamp01(EdgeDistance(x, z) / EdgeBand);
        if (t > 0f)
        {
            float rise = Delta ? 7f : (34f + 10f * N(x, z, 1f / 60f, 7.7f, 3.3f)) * (1f - PlateauMask(x, z));
            h += rise * WorldLayout.Smooth01(t);
        }
        h = Carve(x, z, h);
        if (Delta)
        {
            float lag = LagoonDepth(x, z);
            if (lag > -14f) h = Mathf.Lerp(h, Mathf.Min(h, WorldPlan.LagoonFloor), WorldLayout.Smooth01((lag + 14f) / 34f));
        }
        return h;
    }

    // The scene terrain's heights on a 2 m grid, sampled once: terrain tiles are filled on worker threads, where Unity's
    // terrain can not be asked.
    private float[] core; private int coreW, coreL;
    private void SampleCore()
    {
        coreW = Mathf.CeilToInt((CoreMax.x - CoreMin.x) / 2f) + 1; coreL = Mathf.CeilToInt((CoreMax.z - CoreMin.z) / 2f) + 1;
        core = new float[coreW * coreL];
        for (int j = 0; j < coreL; j++)
            for (int i = 0; i < coreW; i++)
                if (i < 2 || j < 2 || i > coreW - 4 || j > coreL - 4)   // only its edge is ever used
                    core[j * coreW + i] = coreHeight(new Vector3(Mathf.Min(CoreMin.x + i * 2f, CoreMax.x), 0f, Mathf.Min(CoreMin.z + j * 2f, CoreMax.z)));
    }
    private float CoreEdge(Vector3 p)
    {
        float u = Mathf.Clamp((p.x - CoreMin.x) / 2f, 0f, coreW - 1.001f), v = Mathf.Clamp((p.z - CoreMin.z) / 2f, 0f, coreL - 1.001f);
        int i = (int)u, j = (int)v; float fu = u - i, fv = v - j;
        if (i >= 2 && j >= 2 && i < coreW - 4 && j < coreL - 4) return coreHeight(p);   // inside the scene terrain (main thread only)
        return Mathf.Lerp(Mathf.Lerp(core[j * coreW + i], core[j * coreW + i + 1], fu), Mathf.Lerp(core[(j + 1) * coreW + i], core[(j + 1) * coreW + i + 1], fu), fv);
    }

    // ------------------------------------------------------------------ flattened features

    /// <summary>Flatten roads (smoothed profiles) and pads (discs) of a layout into the ground.</summary>
    public void AddFeatures(WorldLayout w)
    {
        features.Clear(); grid.Clear();
        foreach (var r in w.Roads)
        {
            if (r.inCore || r.ferry || r.path.Count < 2) continue;
            if (r.name.StartsWith("poi:") && r.profile != null)
            {   // an access road is on the yard's level before it reaches the yard, as far as a 14% climb from both ends allows
                var yard = w.Poi(r.name.Substring(4)); int n = r.path.Count; float first = r.profile[0];
                if (yard != null && Mathf.Abs(r.profile[n - 1] - yard.pos.y) < 1f)
                {
                    var from = new float[n]; for (int i = 1; i < n; i++) from[i] = from[i - 1] + Vector3.Distance(Flat(r.path[i]), Flat(r.path[i - 1]));
                    for (int i = 1; i < n - 1; i++)
                    {
                        Vector3 d = Flat(r.path[i] - yard.pos); float beyond = Mathf.Max(0f, d.magnitude - yard.radius - 4f), level = r.profile[i], end = r.profile[n - 1];
                        float want = end > level ? Mathf.Max(level, end - 0.14f * beyond) : Mathf.Min(level, end + 0.14f * beyond);
                        want = Mathf.Clamp(want, first - 0.14f * from[i], first + 0.14f * from[i]); r.profile[i] = end > level ? Mathf.Max(level, want) : Mathf.Min(level, want);
                    }
                }
            }
            for (int i = 0; i + 1 < r.path.Count; i++)
                Add(new Feature { a = r.path[i], b = r.path[i + 1], ha = r.profile[i], hb = r.profile[i + 1], flat = r.width * 0.5f + WorldLayout.Shoulder + RoadFlatPad, shoulder = r.asphalt ? 14f : 10f, half = r.width * 0.5f, road = true, asphalt = r.asphalt });
        }
        foreach (var p in w.Pois)
        {
            if (p.kind == PoiKind.Farm) continue;
            Add(new Feature { a = p.pos, b = p.pos, ha = p.pos.y, hb = p.pos.y, flat = p.radius, shoulder = 26f, disc = true, tilled = Delta && p.kind == PoiKind.Neighbour, land = p.kind == PoiKind.Land, yaw = p.yaw * Mathf.Deg2Rad });
        }
        foreach (var s in w.Fuels)
        {
            var road = w.Roads[s.road]; s.pos.y = road.profile != null && !road.inCore ? road.profile[s.idx] : road.path[s.idx].y;
            Add(new Feature { a = s.pos, b = s.pos, ha = s.pos.y, hb = s.pos.y, flat = FuelStations.PadRadius, shoulder = 14f, disc = true });
        }
        foreach (var q in WorldPlan.Pads(Delta))
        {
            if (q.z <= 0f) continue;
            float x = Center.x + q.x, z = Center.z + q.y, y = q.w;
            if (float.IsNaN(y)) { y = Raw(x, z); for (int i = 0; i < 8; i++) y += Raw(x + Mathf.Sin(i * 0.785f) * q.z * 0.7f, z + Mathf.Cos(i * 0.785f) * q.z * 0.7f); y /= 9f; }
            var at = new Vector3(x, y, z);
            Add(new Feature { a = at, b = at, ha = y, hb = y, flat = q.z, shoulder = 22f, disc = true });
        }
        if (!Delta)   // the reservoir behind the dam and the spring pool of the oasis: basins with a flat floor
        {
            Pools.Clear();
            Basin(-1800f, -615f, 56f, 1.5f, 18f, 5.5f);
            var oasis = w.Poi("oasis");
            if (oasis != null) Basin(-600f, 1668f, 17f, oasis.pos.y - 1.6f, 5f, oasis.pos.y - 0.45f);
        }
        // Najd oasis: a pond beside the town (carved a little lower, palms around it)
        var town = w.Poi("town");
        if (!Delta && town != null)
        {
            Vector3 away = Quaternion.Euler(0f, town.yaw, 0f) * Vector3.back;
            Pond = town.pos + away * (town.radius + 34f);
            Pond = new Vector3(Pond.x, town.pos.y - 1.4f, Pond.z);
            PondRadius = 17f;
            Add(new Feature { a = Pond, b = Pond, ha = Pond.y, hb = Pond.y, flat = PondRadius, shoulder = 12f, disc = true });
        }
        else PondRadius = 0f;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private void Basin(float x, float z, float r, float y, float shoulder, float water)
    {
        Pools.Add((new Vector3(Center.x + x, water, Center.z + z), r + shoulder * 0.55f));
        var at = new Vector3(Center.x + x, y, Center.z + z);
        Add(new Feature { a = at, b = at, ha = y, hb = y, flat = r, shoulder = shoulder, disc = true, basin = true });
    }

    private void Add(Feature f)
    {
        features.Add(f);
        int id = features.Count - 1;
        float pad = f.flat + f.shoulder;
        int x0 = Mathf.FloorToInt((Mathf.Min(f.a.x, f.b.x) - pad) / Cell), x1 = Mathf.FloorToInt((Mathf.Max(f.a.x, f.b.x) + pad) / Cell);
        int z0 = Mathf.FloorToInt((Mathf.Min(f.a.z, f.b.z) - pad) / Cell), z1 = Mathf.FloorToInt((Mathf.Max(f.a.z, f.b.z) + pad) / Cell);
        for (int i = x0; i <= x1; i++)
            for (int j = z0; j <= z1; j++)
            {
                long k = Key(i, j);
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                l.Add(id);
            }
    }

    private static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

    /// <summary>Final ground height (roads and pads flattened).</summary>
    public float Final(float x, float z)
    {
        float h = Raw(x, z);
        if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var list)) return h;
        float bestW = 0f, sum = 0f, mix = 0f, target = h, basinW = 0f, basinY = 0f;
        var p = new Vector3(x, 0f, z);
        foreach (int id in list)
        {
            var f = features[id];
            float t = 0f, d;
            if (f.disc) d = Mathf.Sqrt((x - f.a.x) * (x - f.a.x) + (z - f.a.z) * (z - f.a.z));
            else d = Seg(p, f.a, f.b, out t);
            float w = d <= f.flat ? 1f : 1f - WorldLayout.Smooth01((d - f.flat) / f.shoulder);
            if (f.basin) { if (w > basinW) { basinW = w; basinY = f.ha; } continue; }
            // where two of them meet (road into a yard, junctions) the ground runs over from one height to the other
            float k = w * w; k *= k; if (!f.disc && d > f.half) k *= 0.35f; if (f.disc) k *= Mathf.Clamp(2.2f - 2f * d / Mathf.Max(1f, f.flat), 0.05f, 1f) * (d > f.flat ? 1f : 6f); if (w > 0f) { sum += k; mix += k * Mathf.Lerp(f.ha, f.hb, t); }
            if (w > bestW) bestW = w;
        }
        if (sum > 1e-6f) target = mix / sum;
        h = Mathf.Lerp(h, target, bestW);
        return basinW > 0f ? Mathf.Lerp(h, basinY, basinW) : h;
    }

    /// <summary>Distance to the nearest road outside the scene terrain (asphalt = that road is asphalt). MaxValue if none near.</summary>
    public float RoadDistance(Vector3 p, out bool asphalt, out float halfWidth)
    {
        asphalt = false; halfWidth = 0f;
        float best = float.MaxValue;
        if (!grid.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out var list)) return best;
        foreach (int id in list)
        {
            var f = features[id];
            if (!f.road) continue;
            float d = Seg(p, f.a, f.b, out _);
            if (d < best) { best = d; asphalt = f.asphalt; halfWidth = f.half; }
        }
        return best;
    }

    // ------------------------------------------------------------------ surface layers

    /// <summary>Surface layer colours: Najd sand, rock, gravel, red sand; Delta young crops (berseem), soil, ripening fields.</summary>
    public Color[] LayerColors(Color ground)
    {
        if (Delta) return new[] { ground, new Color(0.33f, 0.25f, 0.17f), new Color(0.58f, 0.6f, 0.3f), new Color(0.5f, 0.44f, 0.36f) };
        return new[] { ground, new Color(0.55f, 0.43f, 0.33f), new Color(0.66f, 0.56f, 0.44f), new Color(0.72f, 0.36f, 0.2f) };
    }

    /// <summary>Crops of the Delta quilt.</summary>
    public const int NoField = -1, Berseem = 0, Wheat = 1, Fallow = 2, Leafy = 3, Cotton = 4, Rice = 5, Maize = 6, Cane = 7;
    /// <summary>Delta: the summer crops stand (rice, maize, cotton), else the winter ones (berseem, wheat, beet and beans).</summary>
    public bool Summer;
    private const float QuiltTurn = 0.14f, StripW = 20f, StripL = 80f;
    /// <summary>The crop strip at a point and the metres to its nearest edge (NoField outside the fields).</summary>
    public int FieldAt(float x, float z, out float edge)
    {
        float c = Mathf.Cos(QuiltTurn), s = Mathf.Sin(QuiltTurn);
        float u = x * c - z * s, v = x * s + z * c;
        // every other 160 m block has its strips the other way round
        int bu = Mathf.FloorToInt(u / 160f), bv = Mathf.FloorToInt(v / 160f);
        bool turned = ((bu * 7 + bv * 13) & 1) == 1;
        float a = (turned ? v : u) / StripW, b = (turned ? u : v) / StripL;
        int ia = Mathf.FloorToInt(a), ib = Mathf.FloorToInt(b);
        float fa = (a - ia) * StripW, fb = (b - ib) * StripL;
        edge = Mathf.Min(Mathf.Min(fa, StripW - fa), Mathf.Min(fb, StripL - fb));
        if (!Delta) { edge = 0f; return NoField; }
        uint h = (uint)(ia * 73856093 ^ ib * 19349663 ^ (turned ? 83492791 : 0)); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        int k = (int)(h % 100);
        if (k >= 97 && Tilled(x, z)) k = 10;   // a neighbour leaves nothing bare
        // every strip has its winter crop (sown autumn, cut April-May) and its summer crop (May to October), as the Delta farms it
        if (Summer) return k < 34 ? Rice : k < 64 ? Maize : k < 91 ? Cotton : k < 97 ? Leafy : Fallow;
        return k < 34 ? Wheat : k < 80 ? Berseem : k < 97 ? Leafy : Fallow;
    }
    /// <summary>Is the strip at a point one of the half that ripens first?</summary>
    public static bool Early(float x, float z)
    {
        float u, v; ToQuilt(x, z, out u, out v); bool t = Turned(Mathf.FloorToInt(u / 160f), Mathf.FloorToInt(v / 160f));
        int a = Mathf.FloorToInt((t ? v : u) / StripW), b = Mathf.FloorToInt((t ? u : v) / StripL); return ((a * 5 + b * 3) & 3) < 2;
    }
    /// <summary>The quilt's own turned axes (blocks of 160 m, strips 20 x 80 m).</summary>
    public static void ToQuilt(float x, float z, out float u, out float v) { float c = Mathf.Cos(QuiltTurn), s = Mathf.Sin(QuiltTurn); u = x * c - z * s; v = x * s + z * c; }
    public static Vector3 FromQuilt(float u, float v) { float c = Mathf.Cos(QuiltTurn), s = Mathf.Sin(QuiltTurn); return new Vector3(u * c + v * s, 0f, -u * s + v * c); }
    /// <summary>Do the strips of this block run along u?</summary>
    public static bool Turned(int bu, int bv) => ((bu * 7 + bv * 13) & 1) == 1;
    /// <summary>Direction of the strip rows at a point (unit, flat).</summary>
    public Vector3 RowDirection(float x, float z)
    {
        float c = Mathf.Cos(QuiltTurn), s = Mathf.Sin(QuiltTurn);
        int bu = Mathf.FloorToInt((x * c - z * s) / 160f), bv = Mathf.FloorToInt((x * s + z * c) / 160f);
        return ((bu * 7 + bv * 13) & 1) == 1 ? new Vector3(c, 0f, -s) : new Vector3(s, 0f, c);
    }

    private bool Tilled(float x, float z)
    {
        if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var list)) return false;
        foreach (int id in list) { var f = features[id]; if (f.tilled && (x - f.a.x) * (x - f.a.x) + (z - f.a.z) * (z - f.a.z) < f.flat * f.flat) return true; }
        return false;
    }

    /// <summary>0..1 how much a point belongs to a road, a yard or another levelled piece of ground.</summary>
    public float Built(float x, float z, bool land = true)
    {
        if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var list)) return 0f;
        float best = 0f; var p = new Vector3(x, 0f, z);
        foreach (int id in list)
        {
            var f = features[id];
            if (f.land && !land) continue;
            if (f.tilled)
            {   // a neighbour's level land carries his crops; only the house yard in its corner is trodden
                float dx = x - f.a.x, dz = z - f.a.z, cy = Mathf.Cos(f.yaw), sy = Mathf.Sin(f.yaw), hx = dx * cy - dz * sy - 38f, hz = dx * sy + dz * cy - 32f; best = Mathf.Max(best, 1f - Mathf.Clamp01((Mathf.Sqrt(hx * hx + hz * hz) - 24f) / 4f)); continue;
            }
            float d = f.disc ? Mathf.Sqrt((x - f.a.x) * (x - f.a.x) + (z - f.a.z) * (z - f.a.z)) : Seg(p, f.a, f.b, out _);
            float flat = f.road && Delta ? f.half + 1.5f : f.flat;   // the Delta farms up to the ditch beside the road
            best = Mathf.Max(best, d <= flat ? 1f : 1f - Mathf.Clamp01((d - flat) / (f.road && Delta ? 5.4f : 6f)));
        }
        return best;
    }

    /// <summary>Delta: 0..1 how bare and trodden the ground is: road sides and the middle of yards; grass grows at a yard's rim and on land for sale.</summary>
    private float Trodden(float x, float z)
    {
        if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var list)) return 0f;
        float best = 0f, ragged = 0.3f * (N(x, z, 1f / 13f, 4.7f, 9.3f) - 0.5f) + 0.16f * (N(x, z, 1f / 4f, 2.7f, 1.3f) - 0.5f); var p = new Vector3(x, 0f, z);
        foreach (int id in list)
        {
            var f = features[id]; if (f.land || f.tilled) continue;
            float w = f.disc ? 1f - WorldLayout.Smooth01((Mathf.Sqrt((x - f.a.x) * (x - f.a.x) + (z - f.a.z) * (z - f.a.z)) / Mathf.Max(1f, f.flat) + ragged - 0.62f) / 0.22f)
                : 1f - WorldLayout.Smooth01((Seg(p, f.a, f.b, out _) - f.half - 1f + ragged * 4f) / 2.4f);
            best = Mathf.Max(best, w);
        }
        return Mathf.Max(best, Built(x, z) > 0.9f && Tilled(x, z) ? 1f : 0f);
    }

    /// <summary>Layer weights at a point (sum 1). slope = rise per metre of the ground there.</summary>
    public void Weights(float x, float z, float slope, float[] w)
    {
        if (Delta)
        {
            // the quilt: strips 20 x 80 m, one crop each; dry dark soil on yards, road sides, banks and between strips
            int crop = FieldAt(x, z, out float edge);
            w[0] = w[1] = w[2] = w[3] = 0f;
            bool thirst = crop == Wheat || crop == Rice;   // the paler third of the strips, winter and summer
            float soil = crop == Fallow || edge < 1.2f ? 1f : crop == Leafy ? 0.25f : 0.1f;
            float bare = Trodden(x, z), built = Built(x, z);
            if (built > 0.12f) { soil = Mathf.Min(soil, 0.25f); crop = Berseem; thirst = false; }   // no crop here: rough grass
            float worked = Mathf.Clamp01(bare * 1.6f) * (0.35f + 0.65f * Mathf.Clamp01(N(x, z, 1f / 11f, 6.2f, 3.8f) * 1.6f - 0.3f));   // trodden in patches, grass between
            soil = Mathf.Max(soil, worked * 0.85f);
            float bank = LineEdge(x, z, WorldPlan.LineKind.Water), lag = -LagoonDepth(x, z);
            float wet = Mathf.Min(bank, lag);
            if (wet < 5f) soil = 1f; else if (wet < 26f) soil = 0.3f;   // mud at the water, then the grassy bank
            // roads and yards: pale dust trodden into the soil; rice and cane a yellower green than clover and maize
            float dust = Mathf.Clamp01(bare * 1.3f - 0.15f) * (0.5f + 0.4f * N(x, z, 1f / 7f, 1.2f, 8.4f)); if (wet < 5f) dust = 0f;
            float pale = wet < 26f ? 0f : thirst ? 0.55f : crop == Cotton ? 0.12f : 0f;
            w[3] = dust; w[1] = soil * (1f - dust); float green = (1f - soil) * (1f - dust); w[2] = green * pale; w[0] = green * (1f - pale);
            Normalize(w);
            return;
        }
        float rock = Mathf.Clamp01((slope - 0.32f) / 0.3f) + PlateauMask(x, z) * 0.55f + 0.5f * Jebel(x - Center.x, z - Center.z);
        float yard = Built(x, z); yard *= 0.55f + 0.45f * N(x, z, 1f / 9f, 6.2f, 3.8f);   // trodden ground round roads and in yards, ragged at the edge
        rock *= 1f - Built(x, z);
        float gravel = yard + WadiMask(x, z) * 0.9f + 0.25f * N(x, z, 1f / 40f, 1.9f, 8.3f);
        w[1] = Mathf.Clamp01(rock); w[2] = Mathf.Clamp01(gravel) * (1f - w[1]); w[0] = Mathf.Max(0f, 1f - w[1] - w[2]);
        float patch = GroundLook.PatchAt(x, z, 0.55f) * w[0]; w[0] -= patch; w[2] += patch;   // the farm terrain's own patches go on outside: no colour edge at its border
        w[3] = w[0] * Mathf.Max(RedSands(x, z), GroundLook.ShadeAt(x, z)); w[0] -= w[3];
        Normalize(w);
    }

    private static void Normalize(float[] w)
    {
        float s = 0f; foreach (var v in w) s += v;
        if (s <= 1e-5f) { w[0] = 1f; for (int i = 1; i < w.Length; i++) w[i] = 0f; return; }
        for (int i = 0; i < w.Length; i++) w[i] /= s;
    }
}
