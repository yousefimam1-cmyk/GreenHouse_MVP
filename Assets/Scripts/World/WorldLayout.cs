using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a point of interest on the open world map is.</summary>
public enum PoiKind { Farm, Town, Fuel, Dealer, Silo, Dairy, Fodder, Port, Gin, RiceMill, VillageSouq, Neighbour, Land,
    // 4 x 4 km map: Najd / Nile Delta (WorldPlan)
    OldVillage, Marqab, Oasis, Pivots, CamelMarket, DateFactory, RestStop, WadiDam, RedDunes, Quarry,
    Barrage, BridgeCafe, Ferry, Island, FishLake, Station, SugarFactory, BrickKiln, Ezba, Moulid }

/// <summary>A place on the open world map (town market, fuel station, silo, neighbour farm, land for sale...).</summary>
public class WorldPoi
{
    public string id, nameEn, nameAr, letter;
    /// <summary>Collects the house doors while the place is built (x, direction in y, z); null = not asked for.</summary>
    public List<Vector3> doors;
    /// <summary>The same for the doors of homes only (HomeMissions).</summary>
    public List<Vector3> homes;
    public PoiKind kind;
    public bool roadside;           // a station whose forecourt opens along the road (FuelStations)
    public string sellPoint;        // MarketManager point id sold to on this POI's pad ("" = none)
    public Vector3 pos;             // centre (y = flattened pad height, relative to the core terrain's base)
    public float radius;            // flattened pad radius
    public float reach;             // counts as being there within this radius (+ a few metres)
    public float padHeight = float.NaN;   // pad height of the design (NaN = the land's average)
    public string trunk = "";       // road its access road leaves from ("" = the ring highway)
    public float yaw;               // buildings face their access road
    public bool asphalt;            // access road kind
    public int node = -1;           // graph node of the POI
    public Vector3 gate;            // where the access road ends (pad edge)
    public Vector3 arrival;         // fast travel spot (on the access road, outside the buildings)
    public Color color = Color.white;
    public LandParcel parcel;       // Land only
    // while the place's meshes are made in its own frame: where it stands on the map (things that line up with a river or cliff)
    public Vector3 mapPos, mapCentre; public float mapYaw;
    public Func<Vector3, float> mapGround;       // drawn ground height at a local point
    public float mapX => mapPos.x - mapCentre.x;
    public float mapZ => mapPos.z - mapCentre.z;
    /// <summary>One of the 4 x 4 km map's places (WorldPlan).</summary>
    public bool Planned => kind >= PoiKind.OldVillage;
    public bool Sells => !string.IsNullOrEmpty(sellPoint);
}

/// <summary>Expansion farmland on the open world map: a block of field plots bought from its sign (WorldLand).</summary>
public class LandParcel
{
    public string id;
    public int rows, cols, indexBase;
    /// <summary>Real land price of this map for the land the plots stand for.</summary>
    public int price => Prices.Nice(Prices.Of("land.dunam", 20000f) * rows * cols * plotSize * plotSize * Prices.LandScale / 1000f);
    public float plotSize = 10f, gap = 1.4f;
    public Vector3 center;
    public Quaternion rot = Quaternion.identity;
    public int Plots => rows * cols;
    public Vector2 HalfExtents => new Vector2(cols * (plotSize + gap) * 0.5f + 3f, rows * (plotSize + gap) * 0.5f + 3f);
    public Vector3 PlotPos(int r, int c) => center + rot * new Vector3((c - (cols - 1) * 0.5f) * (plotSize + gap), 0f, (r - (rows - 1) * 0.5f) * (plotSize + gap));
}

/// <summary>Road graph node: a junction, a POI or the farm gate.</summary>
public class WorldNode
{
    public Vector3 pos;
    public float h;                         // road height at the node (relative to the core base)
    public readonly List<int> roads = new List<int>();
    public int poi = -1;                    // index of the POI that owns this node (-1 = junction)
    public bool sign;                       // a signpost stands here
    public bool set;                        // its height is fixed (while the profiles are made)
}

/// <summary>A road between two graph nodes: asphalt highway / farm road or dirt track, as a polyline with a height profile.</summary>
public class WorldRoad
{
    public int a, b;
    public bool asphalt;
    public bool inCore;                     // inside the scene terrain: draped on the ground, terrain not flattened
    public bool highway;                    // part of the ring highway
    public bool ferry;                      // a ferry line over the river: part of the graph, not a road on the ground
    public string name = "";                // the road it is a piece of ("ring", "north", "poi:town"...)
    public float width;
    public readonly List<Vector3> path = new List<Vector3>();
    public float[] profile;                 // road surface height per path point (relative to the core base)
    private float length = -1f;
    public float Length { get { if (length >= 0f) return length; float l = 0f; for (int i = 1; i < path.Count; i++) l += Flat(path[i] - path[i - 1]).magnitude; if (profile != null) length = l; return l; } }
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}

/// <summary>Region defaults for a POI, in fractions of the world half-size from the core centre.</summary>
public struct PoiDef
{
    public string id, nameEn, nameAr, sell, letter;
    public PoiKind kind;
    public float fx, fz, radius;
    public bool asphalt;
    public PoiDef(string id, PoiKind kind, string nameEn, string nameAr, string sell, float fx, float fz, float radius, bool asphalt, string letter)
    { this.id = id; this.kind = kind; this.nameEn = nameEn; this.nameAr = nameAr; this.sell = sell; this.fx = fx; this.fz = fz; this.radius = radius; this.asphalt = asphalt; this.letter = letter; }
}

/// <summary>
/// The open world around the farm, as data: world bounds (much larger than the scene terrain), points of interest,
/// expansion land, neighbour farms and a road graph (asphalt ring highway with exits, asphalt / dirt access roads)
/// that connects the farm gate to every place. Region-aware (Najd desert or Nile Delta). Pure logic (no scene objects),
/// so tests can check it: Reachable() is a graph search from the farm.
/// </summary>
public class WorldLayout
{
    public const float MinHalfSize = 2000f;        // world half-size from the core centre (4 km x 4 km at least)
    /// <summary>Half size of the first map (2.4 km): the fractions of the first places, land and ring are of this, so they stay where they always were.</summary>
    public const float LegacyHalfSize = 1200f;
    public float Legacy;
    public const float RoadStep = 8f;
    /// <summary>Carriageway widths (m): ring highway and its exits, asphalt access roads, the farm road, dirt tracks.</summary>
    public const float HighwayWidth = 8f, AsphaltWidth = 6f, FarmRoadWidth = 5f, DirtWidth = 3.5f;
    /// <summary>Gravel shoulder beside the carriageway (m, each side): a shallow ramp down to the ground, no kerb.</summary>
    public const float Shoulder = 0.8f;

    public string Region;
    /// <summary>Stations beside the main roads (FuelStations), besides the "fuel" place and the town's pump.</summary>
    public readonly List<FuelSite> Fuels = new List<FuelSite>();
    public Vector3 CoreMin, CoreMax, Center;
    public float Half;
    public Vector3 Min => new Vector3(Center.x - Half, 0f, Center.z - Half);
    public Vector3 Max => new Vector3(Center.x + Half, 0f, Center.z + Half);
    public readonly List<WorldPoi> Pois = new List<WorldPoi>();
    public readonly List<WorldNode> Nodes = new List<WorldNode>();
    public readonly List<WorldRoad> Roads = new List<WorldRoad>();
    public readonly List<LandParcel> Parcels = new List<LandParcel>();
    public readonly List<Vector3> Ring = new List<Vector3>();     // the ring highway (closed polyline)
    public int FarmPoi = -1;
    public bool Delta => Region == "nile_delta";

    // ------------------------------------------------------------------ region data

    public static readonly PoiDef[] NajdPois =
    {
        new PoiDef("town", PoiKind.Town, "Town market", "سوق البلدة", "souq", 0.78f, 0.42f, WorldTown.Radius, true, "T"),
        new PoiDef("fuel", PoiKind.Fuel, "Fuel station", "محطة الوقود", "", 0.42f, -0.40f, 22f, true, "F"),
        new PoiDef("dealer", PoiKind.Dealer, "Dealer & workshop", "معرض وورشة المعدات", "", 0.44f, 0.15f, 30f, true, "D"),
        new PoiDef("silo", PoiKind.Silo, "Grain silo", "صوامع الحبوب", "mill", -0.36f, 0.60f, 30f, false, "S"),
        new PoiDef("dairy", PoiKind.Dairy, "Dairy co-op", "جمعية الألبان", "dairy", -0.52f, -0.46f, 30f, false, "M"),
        new PoiDef("fodder", PoiKind.Fodder, "Fodder traders", "تجار الأعلاف", "fodder", 0.06f, 0.76f, 26f, false, "H"),
        new PoiDef("port", PoiKind.Port, "Dry port (export)", "الميناء الجاف (تصدير)", "port", 0.82f, -0.78f, 46f, true, "P"),
        new PoiDef("n_abufahd", PoiKind.Neighbour, "Abu Fahd's farm", "مزرعة أبو فهد", "", -0.30f, 0.24f, 70f, false, "N"),
        new PoiDef("n_alotaibi", PoiKind.Neighbour, "Al-Otaibi farm", "مزرعة العتيبي", "", 0.18f, -0.66f, 70f, false, "N"),
        new PoiDef("n_alharbi", PoiKind.Neighbour, "Al-Harbi farm", "مزرعة الحربي", "", 0.80f, 0.74f, 70f, false, "N"),
    };

    public static readonly PoiDef[] DeltaPois =
    {
        new PoiDef("town", PoiKind.Town, "Town market", "سوق البندر", "souq", 0.66f, 0.40f, WorldTown.Radius, true, "T"),
        new PoiDef("village", PoiKind.VillageSouq, "Village souq", "سوق القرية", "village", -0.42f, 0.62f, 34f, false, "V"),
        new PoiDef("gin", PoiKind.Gin, "Cotton gin", "محلج القطن", "gin", 0.30f, -0.62f, 30f, false, "G"),
        new PoiDef("ricemill", PoiKind.RiceMill, "Rice mill", "مضرب الرز", "ricemill", -0.62f, -0.30f, 30f, false, "R"),
        new PoiDef("dairy", PoiKind.Dairy, "Dairy co-op", "جمعية الألبان", "dairy", 0.06f, 0.74f, 28f, false, "M"),
        new PoiDef("fuel", PoiKind.Fuel, "Fuel station", "بنزينة", "", 0.46f, -0.34f, 22f, true, "F"),
        new PoiDef("dealer", PoiKind.Dealer, "Dealer & workshop", "معرض وورشة المعدات", "", 0.44f, 0.12f, 30f, true, "D"),
        new PoiDef("port", PoiKind.Port, "Damietta port (export)", "ميناء دمياط (تصدير)", "port", 0.84f, -0.82f, 46f, true, "P"),
        new PoiDef("n_hassan", PoiKind.Neighbour, "Hajj Mahmoud's farm", "غيط الحاج محمود", "", -0.28f, 0.24f, 70f, false, "N"),
        new PoiDef("n_saad", PoiKind.Neighbour, "Saad's farm", "غيط سعد", "", 0.12f, -0.66f, 70f, false, "N"),
        new PoiDef("n_fathy", PoiKind.Neighbour, "Fathy's farm", "غيط فتحي", "", 0.80f, 0.70f, 70f, false, "N"),
    };

    /// <summary>Expansion land for sale (same spots on both maps, around the farm): id, fx, fz, rows, cols, price.</summary>
    public static readonly (string id, float fx, float fz, int rows, int cols, int price)[] LandDefs =
    {
        ("land_west", -0.27f, -0.08f, 2, 2, 3000),
        ("land_east", 0.24f, -0.04f, 6, 8, 5000),    // 91 x 67 m, 0.6 ha
        ("land_north", 0.10f, 0.34f, 9, 9, 9000),    // 101 x 101 m: a hectare, work for the combine
    };

    private static readonly Vector2[] NajdRing = { new Vector2(0.30f, -0.30f), new Vector2(-0.05f, -0.34f), new Vector2(-0.40f, -0.26f), new Vector2(-0.55f, 0.02f), new Vector2(-0.47f, 0.40f), new Vector2(-0.14f, 0.66f), new Vector2(0.24f, 0.70f), new Vector2(0.52f, 0.48f), new Vector2(0.66f, 0.14f), new Vector2(0.60f, -0.16f) };
    private static readonly Vector2[] DeltaRing = { new Vector2(0.32f, -0.34f), new Vector2(-0.32f, -0.36f), new Vector2(-0.50f, -0.10f), new Vector2(-0.48f, 0.36f), new Vector2(-0.12f, 0.58f), new Vector2(0.30f, 0.60f), new Vector2(0.55f, 0.36f), new Vector2(0.58f, -0.08f) };

    public static PoiDef[] PoiDefs(string region) => region == "nile_delta" ? DeltaPois : NajdPois;

    public static string LandNameEn => "Farmland for sale";
    public static string LandNameAr => "أرض زراعية للبيع";

    // ------------------------------------------------------------------ build

    /// <summary>Obstacle on the scene terrain (plot, greenhouse, pen, loading bay, start) for routing the farm road.</summary>
    public struct Obstacle { public Vector3 p; public float r; public Obstacle(Vector3 p, float r) { this.p = p; this.r = r; } }

    /// <summary>Lay out the world around the scene terrain rect (coreMin..coreMax). farmPad = the farm's market pad (the
    /// farm road starts there); obstacles = farm features the road must not cross; coreHeight = scene ground height.</summary>
    public static WorldLayout Create(string region, Vector3 coreMin, Vector3 coreMax, Vector3 farmPad, IList<Obstacle> obstacles, Func<Vector3, float> coreHeight, Func<float, float, float> rawHeight)
    {
        var w = new WorldLayout { Region = region ?? Regions.DefaultId, CoreMin = Flat(coreMin), CoreMax = Flat(coreMax) };
        w.Center = (w.CoreMin + w.CoreMax) * 0.5f;
        w.Half = HalfFor(coreMin, coreMax);
        w.Legacy = LegacyFor(coreMin, coreMax);
        w.BuildRing(w.Delta ? DeltaRing : NajdRing);
        // farm POI + farm road
        var farm = new WorldPoi { id = "farm", kind = PoiKind.Farm, nameEn = "Your farm", nameAr = "مزرعتك", letter = "", pos = Flat(farmPad), radius = FarmPlan.On ? 2.4f : 8f, asphalt = true, color = new Color(0.35f, 0.85f, 0.35f) };
        w.FarmPoi = w.AddPoi(farm);
        // POIs
        foreach (var d in PoiDefs(w.Region))
        {
            var p = new WorldPoi { id = d.id, kind = d.kind, nameEn = d.nameEn, nameAr = d.nameAr, sellPoint = d.sell, letter = d.letter, radius = d.radius, asphalt = d.asphalt, color = KindColor(d.kind) };
            p.pos = w.OutsideCore(w.Center + new Vector3(d.fx * w.Legacy, 0f, d.fz * w.Legacy), d.radius + 70f);
            w.AddPoi(p);
        }
        int li = 0;
        foreach (var l in LandDefs)
        {
            var parcel = new LandParcel { id = l.id, rows = l.rows, cols = l.cols, indexBase = FarmFields.WorldFieldBase + (w.Delta ? 100 : 0) + li++ * 10 };
            var hx = parcel.HalfExtents;
            var p = new WorldPoi { id = l.id, kind = PoiKind.Land, nameEn = LandNameEn, nameAr = LandNameAr, sellPoint = "", letter = "L", radius = hx.magnitude + 2f, asphalt = false, color = KindColor(PoiKind.Land), parcel = parcel };
            p.pos = w.OutsideCore(w.Center + new Vector3(l.fx * w.Legacy, 0f, l.fz * w.Legacy), p.radius + 45f);
            parcel.center = p.pos;
            w.Parcels.Add(parcel);
            w.AddPoi(p);
        }
        foreach (var d in WorldPlan.Places(w.Delta))
            w.AddPoi(new WorldPoi { id = d.id, kind = d.kind, nameEn = d.nameEn, nameAr = d.nameAr, sellPoint = "", letter = d.letter, radius = d.radius, reach = d.reach, padHeight = d.height,
                trunk = d.trunk, asphalt = d.asphalt, color = KindColor(d.kind), pos = w.Center + new Vector3(d.x, 0f, d.z) });
        w.Connect(obstacles);
        FuelStations.Place(w);
        w.Profiles(coreHeight, rawHeight);
        return w;
    }

    /// <summary>World half-size for a scene terrain rect: at least 2 km, more around a very large scene terrain.</summary>
    public static float HalfFor(Vector3 coreMin, Vector3 coreMax)
    {
        float coreHalf = Mathf.Max(coreMax.x - coreMin.x, coreMax.z - coreMin.z) * 0.5f;
        return Mathf.Max(MinHalfSize, coreHalf * 4f + 1400f);
    }

    public static float LegacyFor(Vector3 coreMin, Vector3 coreMax)
    {
        float coreHalf = Mathf.Max(coreMax.x - coreMin.x, coreMax.z - coreMin.z) * 0.5f;
        return Mathf.Max(LegacyHalfSize, coreHalf * 4f + 600f);
    }

    /// <summary>Highway exits stop this far inside the edge (the last 160 m rise into the soft edge).</summary>
    public const float ExitInset = 185f;

    public static Color KindColor(PoiKind k)
    {
        switch (k)
        {
            case PoiKind.Town: return new Color(1f, 0.8f, 0.2f);
            case PoiKind.Fuel: return new Color(0.95f, 0.25f, 0.2f);
            case PoiKind.Dealer: return new Color(0.3f, 0.6f, 1f);
            case PoiKind.Neighbour: return new Color(0.6f, 0.75f, 0.5f);
            case PoiKind.Land: return new Color(1f, 0.92f, 0.35f);
            case PoiKind.Farm: return new Color(0.35f, 0.85f, 0.35f);
            case PoiKind.Marqab: case PoiKind.Barrage: case PoiKind.OldVillage: case PoiKind.Ezba: return new Color(0.95f, 0.85f, 0.65f);   // sights
            case PoiKind.Oasis: case PoiKind.Island: case PoiKind.WadiDam: case PoiKind.FishLake: case PoiKind.Ferry: return new Color(0.35f, 0.8f, 0.85f);   // water
            default: return new Color(1f, 0.6f, 0.25f);   // selling points
        }
    }

    private int AddPoi(WorldPoi p)
    {
        Pois.Add(p);
        var n = new WorldNode { pos = p.pos, poi = Pois.Count - 1 };
        Nodes.Add(n);
        p.node = Nodes.Count - 1;
        return Pois.Count - 1;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Distance (flat) from p to the scene terrain rect (0 inside).</summary>
    public float CoreDistance(Vector3 p)
    {
        float dx = Mathf.Max(Mathf.Max(CoreMin.x - p.x, 0f), p.x - CoreMax.x), dz = Mathf.Max(Mathf.Max(CoreMin.z - p.z, 0f), p.z - CoreMax.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public bool InCore(Vector3 p, float pad = 0f) => p.x > CoreMin.x - pad && p.x < CoreMax.x + pad && p.z > CoreMin.z - pad && p.z < CoreMax.z + pad;
    public bool InWorld(Vector3 p, float pad = 0f) => p.x > Center.x - Half + pad && p.x < Center.x + Half - pad && p.z > Center.z - Half + pad && p.z < Center.z + Half - pad;

    /// <summary>Distance to the world's outer edge (negative outside).</summary>
    public float EdgeDistance(Vector3 p) => Mathf.Min(Mathf.Min(p.x - (Center.x - Half), Center.x + Half - p.x), Mathf.Min(p.z - (Center.z - Half), Center.z + Half - p.z));

    // Push a spot out of the scene terrain (a big scene terrain would swallow the fractions).
    private Vector3 OutsideCore(Vector3 p, float clearance)
    {
        p = Flat(p);
        if (!InCore(p, clearance)) return ClampWorld(p, clearance);
        Vector3 dir = p - Center; dir.y = 0f;
        if (dir.sqrMagnitude < 1f) dir = Vector3.forward;
        dir.Normalize();
        for (float s = 0f; s < Half; s += 10f)
        {
            Vector3 q = p + dir * s;
            if (!InCore(q, clearance)) return ClampWorld(q, clearance);
        }
        return ClampWorld(p, clearance);
    }

    private Vector3 ClampWorld(Vector3 p, float pad)
    {
        pad = Mathf.Min(pad + 60f, Legacy * 0.5f);   // the first map's limits: its places must not move
        p.x = Mathf.Clamp(p.x, Center.x - Legacy + pad, Center.x + Legacy - pad);
        p.z = Mathf.Clamp(p.z, Center.z - Legacy + pad, Center.z + Legacy - pad);
        return p;
    }

    // ------------------------------------------------------------------ ring highway

    private void BuildRing(Vector2[] pts)
    {
        var ctrl = new List<Vector3>();
        float ringPad = 110f;
        foreach (var f in pts) ctrl.Add(OutsideCore(Center + new Vector3(f.x * Legacy, 0f, f.y * Legacy), ringPad));
        Ring.Clear();
        int n = ctrl.Count;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
            float len = Flat(p2 - p1).magnitude;
            int steps = Mathf.Max(2, Mathf.CeilToInt(len / RoadStep));
            for (int s = 0; s < steps; s++) Ring.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
        }
    }

    public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    private int NearestRing(Vector3 p)
    {
        int best = 0; float bd = float.MaxValue;
        for (int i = 0; i < Ring.Count; i++) { float d = Flat(Ring[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        return best;
    }

    // ------------------------------------------------------------------ graph

    /// <summary>A whole road before it is cut into graph edges at its junctions.</summary>
    private class Trunk
    {
        public string name; public List<Vector3> pts = new List<Vector3>(); public bool asphalt = true, ring; public float width, grade = 0.1f;
        public int endPoi = -1;                                          // node of the place it ends at (never merged with a junction)
        public readonly List<(int i, int node)> cuts = new List<(int, int)>();
        public float[] h;
        public Vector3 min, max;
    }
    private readonly List<Trunk> trunks = new List<Trunk>();
    private const float MergeDistance = 30f;

    private static int NearestIndex(List<Vector3> pts, Vector3 p)
    {
        int best = 0; float bd = float.MaxValue;
        for (int i = 0; i < pts.Count; i++) { float d = Flat(pts[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        return best;
    }

    /// <summary>The junction of a road near one of its points: an existing one within MergeDistance, else a new one there.</summary>
    private int JunctionOn(Trunk t, int i)
    {
        foreach (var c in t.cuts) if (c.node != t.endPoi && Mathf.Abs(c.i - i) * RoadStep < MergeDistance) return c.node;
        Nodes.Add(new WorldNode { pos = Flat(t.pts[i]), sign = true });
        t.cuts.Add((i, Nodes.Count - 1));
        return Nodes.Count - 1;
    }

    private Trunk FindTrunk(string reference)
    {
        if (reference == "ring") return trunks[0];
        string n = reference.StartsWith("road:") ? reference.Substring(5) : reference;
        return trunks.Find(t => t.name == n) ?? trunks[0];
    }

    private void Spur(int junction, WorldPoi p, float width, bool straight)
    {
        var t = new Trunk { name = "poi:" + p.id, asphalt = p.asphalt, width = width, grade = p.asphalt ? 0.1f : 0.13f, endPoi = p.node };
        if (straight) AddLine(t.pts, Nodes[junction].pos, p.gate); else Branch(t.pts, Nodes[junction].pos, p.gate, p.node);
        t.cuts.Add((0, junction)); t.cuts.Add((t.pts.Count - 1, p.node));
        trunks.Add(t);
    }

    private void Face(WorldPoi p, Vector3 toward)
    {
        Vector3 dir = Flat(toward - p.pos);
        if (dir.sqrMagnitude < 1f) dir = Vector3.forward;
        float dist = dir.magnitude;
        dir /= dist;
        p.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;   // buildings face their road
        p.gate = p.pos + dir * (p.kind == PoiKind.Land ? p.parcel.HalfExtents.y + 5f : p.kind == PoiKind.Town ? WorldTown.GateDistance : p.radius * (p.Planned ? 0.6f : 0.45f));
        p.arrival = p.pos + dir * (p.Planned ? Mathf.Min(p.radius + 16f, dist) : p.radius + 16f);
        if (p.parcel != null) p.parcel.rot = Quaternion.Euler(0f, p.yaw, 0f);
    }

    private void Connect(IList<Obstacle> obstacles)
    {
        trunks.Clear();
        var ring = new Trunk { name = "ring", pts = Ring, ring = true, width = HighwayWidth, grade = 0.08f };
        trunks.Add(ring);
        // Ring junctions: where the first map's access roads and the farm road join the ring.
        var attach = new List<(int ringIndex, int target)>();   // target = POI index, -1 = the farm road
        for (int i = 0; i < Pois.Count; i++)
        {
            var p = Pois[i];
            if (p.kind == PoiKind.Farm || p.Planned) continue;
            int ri = NearestRing(p.pos);
            Face(p, Ring[ri]);
            attach.Add((ri, i));
        }
        // Farm road: market pad -> gate on the scene terrain edge -> ring.
        var farm = Pois[FarmPoi];
        Vector3 gate = FarmGate(farm.pos, obstacles);
        Nodes.Add(new WorldNode { pos = gate, sign = true });
        int gateIndex = Nodes.Count - 1;
        var core = new WorldRoad { a = farm.node, b = gateIndex, asphalt = true, inCore = true, width = FarmRoadWidth, name = "farm" };
        AddLine(core.path, farm.pos, gate);
        AddRoad(core);
        farm.arrival = farm.pos + Flat(gate - farm.pos).normalized * 14f;
        attach.Add((NearestRing(gate + OutwardFromCore(gate) * 40f), -1));
        attach.Sort((x, y) => x.ringIndex.CompareTo(y.ringIndex));
        foreach (var at in attach)
        {
            int jn = JunctionOn(ring, at.ringIndex);
            if (at.target >= 0) { Spur(jn, Pois[at.target], Pois[at.target].asphalt ? AsphaltWidth : DirtWidth, false); continue; }
            var t = new Trunk { name = "farmroad", width = FarmRoadWidth, grade = 0.1f };
            if (CrossesCore(Nodes[jn].pos, gate)) RoundCore(t.pts, Nodes[jn].pos, gate); else Branch(t.pts, Nodes[jn].pos, gate, gateIndex);
            t.cuts.Add((0, jn)); t.cuts.Add((t.pts.Count - 1, gateIndex));
            trunks.Add(t);
        }
        // The roads of the 4 x 4 km plan.
        foreach (var d in WorldPlan.Roads(Delta))
        {
            var t = new Trunk { name = d.name, asphalt = d.asphalt, width = d.width, grade = d.grade };
            var c = (Vector2[])d.pts.Clone();
            int from = -1, to = -1;
            if (d.from != "") { var o = FindTrunk(d.from); from = JunctionOn(o, NearestIndex(o.pts, Center + new Vector3(c[0].x, 0f, c[0].y))); c[0] = Rel(Nodes[from].pos); }
            if (d.to != "") { var o = FindTrunk(d.to); int l = c.Length - 1; to = JunctionOn(o, NearestIndex(o.pts, Center + new Vector3(c[l].x, 0f, c[l].y))); c[l] = Rel(Nodes[to].pos); }
            if (d.exit) c[c.Length - 1] = ToEdge(c[c.Length - 1]);
            t.pts = WorldPlan.Curve(c, Center, RoadStep);
            if (from < 0) { Nodes.Add(new WorldNode { pos = t.pts[0] }); from = Nodes.Count - 1; }
            if (to < 0) { Nodes.Add(new WorldNode { pos = t.pts[t.pts.Count - 1] }); to = Nodes.Count - 1; }
            t.cuts.Add((0, from)); t.cuts.Add((t.pts.Count - 1, to));
            trunks.Add(t);
        }
        // Access roads of its places, from the nearest point of the road they belong to.
        foreach (var p in Pois)
        {
            if (!p.Planned || p.kind == PoiKind.Island) continue;
            var t = FindTrunk(p.trunk);
            int jn = JunctionOn(t, NearestIndex(t.pts, p.pos));
            Nodes[jn].sign = true;
            Face(p, Nodes[jn].pos);
            Spur(jn, p, p.asphalt ? AsphaltWidth : DirtWidth, true);
        }
        CutCrossings();
        // The ferry line (Delta): graph only, the raft carries you.
        var ferry = Poi("ferry"); var island = Poi("island");
        if (ferry != null && island != null)
        {
            Face(island, ferry.pos);
            var r = new WorldRoad { a = ferry.node, b = island.node, asphalt = false, ferry = true, width = DirtWidth, name = "ferryline" };
            Vector3 d = Flat(island.pos - ferry.pos).normalized;
            AddLine(r.path, ferry.pos + d * ferry.radius, island.pos - d * island.radius);
            AddRoad(r);
        }
        // Edges between consecutive junctions of every road.
        foreach (var t in trunks)
        {
            t.cuts.Sort((x, y) => x.i.CompareTo(y.i));
            int n = t.cuts.Count;
            for (int k = 0; k < (t.ring ? n : n - 1); k++)
            {
                var a = t.cuts[k]; var b = t.cuts[(k + 1) % n];
                if (a.i == b.i && !t.ring) continue;
                var road = new WorldRoad { a = a.node, b = b.node, asphalt = t.asphalt, width = t.width, highway = t.ring, name = t.name };
                int q = a.i;
                road.path.Add(t.pts[q]);
                do { q = (q + 1) % t.pts.Count; road.path.Add(t.pts[q]); } while (q != b.i);
                AddRoad(road);
            }
        }
    }

    private Vector2 Rel(Vector3 p) => new Vector2(p.x - Center.x, p.z - Center.z);

    // A highway exit runs on to just inside the edge, whatever the world's size.
    private Vector2 ToEdge(Vector2 v)
    {
        float e = Half - ExitInset;
        if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) v.x = Mathf.Sign(v.x) * e; else v.y = Mathf.Sign(v.y) * e;
        return v;
    }

    // Where two roads cross without a junction of the plan, both get one: every crossing can be driven either way.
    private void CutCrossings()
    {
        foreach (var t in trunks)
        {
            t.min = new Vector3(float.MaxValue, 0f, float.MaxValue); t.max = -t.min;
            foreach (var p in t.pts) { t.min = Vector3.Min(t.min, p); t.max = Vector3.Max(t.max, p); }
        }
        for (int x = 0; x < trunks.Count; x++)
            for (int y = x + 1; y < trunks.Count; y++)
            {
                Trunk a = trunks[x], b = trunks[y];
                if (a.max.x < b.min.x || b.max.x < a.min.x || a.max.z < b.min.z || b.max.z < a.min.z) continue;
                for (int i = 0; i + 1 < a.pts.Count; i++)
                    for (int j = 0; j + 1 < b.pts.Count; j++)
                    {
                        if (!Cross(a.pts[i], a.pts[i + 1], b.pts[j], b.pts[j + 1], out var q)) continue;
                        bool shared = false;   // they already meet here
                        foreach (var c in a.cuts) foreach (var d in b.cuts) if (c.node == d.node && Flat(Nodes[c.node].pos - q).magnitude < MergeDistance) shared = true;
                        if (shared) continue;
                        int node = -1;
                        foreach (var c in a.cuts) if (c.node != a.endPoi && Flat(Nodes[c.node].pos - q).magnitude < 14f) node = c.node;
                        if (node < 0) { Nodes.Add(new WorldNode { pos = q, sign = false }); node = Nodes.Count - 1; int ia = NearestIndex(a.pts, q); a.pts[ia] = q; a.cuts.Add((ia, node)); }
                        int ib = NearestIndex(b.pts, q); b.pts[ib] = Nodes[node].pos; b.cuts.Add((ib, node));
                    }
            }
    }

    private static bool Cross(Vector3 a, Vector3 b, Vector3 c, Vector3 d, out Vector3 at)
    {
        at = a;
        float rx = b.x - a.x, rz = b.z - a.z, sx = d.x - c.x, sz = d.z - c.z, den = rx * sz - rz * sx;
        if (Mathf.Abs(den) < 1e-6f) return false;
        float t = ((c.x - a.x) * sz - (c.z - a.z) * sx) / den, u = ((c.x - a.x) * rz - (c.z - a.z) * rx) / den;
        if (t < 0f || t >= 1f || u < 0f || u >= 1f) return false;
        at = new Vector3(a.x + rx * t, 0f, a.z + rz * t);
        return true;
    }

    private void AddRoad(WorldRoad r)
    {
        Roads.Add(r);
        Nodes[r.a].roads.Add(Roads.Count - 1);
        Nodes[r.b].roads.Add(Roads.Count - 1);
    }

    private static void AddLine(List<Vector3> path, Vector3 a, Vector3 b)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Flat(b - a).magnitude / RoadStep));
        for (int i = path.Count == 0 ? 0 : 1; i <= n; i++) path.Add(Vector3.Lerp(Flat(a), Flat(b), i / (float)n));
    }

    // Access road: a gentle curve from the junction to the destination (smoothed through an offset midpoint).
    private void Branch(List<Vector3> path, Vector3 a, Vector3 b, int seed)
    {
        a = Flat(a); b = Flat(b);
        Vector3 d = b - a; float len = d.magnitude;
        if (len < RoadStep * 2f) { AddLine(path, a, b); return; }
        Vector3 side = Vector3.Cross(Vector3.up, d / len);
        float off = ((seed * 37 % 11) / 10f - 0.5f) * Mathf.Min(len * 0.18f, 60f);
        Vector3 m = (a + b) * 0.5f + side * off;
        if (InCore(m, 30f)) m = (a + b) * 0.5f;
        int steps = Mathf.Max(2, Mathf.CeilToInt(len / RoadStep));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector3 q = Vector3.Lerp(Vector3.Lerp(a, m, t), Vector3.Lerp(m, b, t), t);   // quadratic Bezier
            path.Add(q);
        }
    }

    /// <summary>Would a straight road from the highway to the gate run over the farm? (In Najd it did: asphalt through the yard and past the fields.)</summary>
    public bool CrossesCore(Vector3 a, Vector3 gate)
    {
        for (int i = 1; i < 60; i++) { Vector3 q = Vector3.Lerp(Flat(a), Flat(gate), i / 60f); if (InCore(q, -2f)) return true; }
        return false;
    }
    // The farm road leaves the gate outward, swings round the farm's land at a distance and runs on to the highway.
    private void RoundCore(List<Vector3> path, Vector3 a, Vector3 gate)
    {
        const float off = 62f; float side = a.x > Center.x + 40f || Mathf.Abs(a.x - Center.x) <= 40f ? 1f : -1f, x = (side > 0f ? CoreMax.x : CoreMin.x) + side * off, dir = gate.z > Center.z ? 1f : -1f, far = dir > 0f ? CoreMin.z : CoreMax.z;
        var c = new[] { new Vector2(a.x, a.z), new Vector2(Mathf.Lerp(a.x, x, 0.42f), Mathf.Lerp(a.z, far, 0.45f)), new Vector2(x - side * 6f, far - dir * 12f), new Vector2(x + side * 4f, Center.z), new Vector2(x - side * 8f, gate.z - dir * 14f),
            new Vector2(Mathf.Lerp(gate.x, x, 0.62f), gate.z + dir * 38f), new Vector2(gate.x + side * 17f, gate.z + dir * 37f), new Vector2(gate.x, gate.z + dir * 14f), new Vector2(gate.x, gate.z) };
        path.AddRange(WorldPlan.Curve(c, Vector3.zero, RoadStep));
    }

    private Vector3 OutwardFromCore(Vector3 p)
    {
        float l = p.x - CoreMin.x, r = CoreMax.x - p.x, s = p.z - CoreMin.z, n = CoreMax.z - p.z;
        float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(s, n));
        if (m == l) return Vector3.left;
        if (m == r) return Vector3.right;
        if (m == s) return Vector3.back;
        return Vector3.forward;
    }

    // Where the farm road leaves the scene terrain: the edge point reachable from the market pad with the fewest farm
    // features in the way (then the shortest).
    private Vector3 FarmGate(Vector3 pad, IList<Obstacle> obstacles)
    {
        pad = Flat(pad);
        if (FarmPlan.On) return new Vector3(pad.x, 0f, CoreMax.z);   // the site plan: straight north from the farm gate
        var candidates = new List<Vector3>();
        for (int i = 0; i <= 8; i++)
        {
            float t = i / 8f;
            candidates.Add(new Vector3(Mathf.Lerp(CoreMin.x, CoreMax.x, t), 0f, CoreMax.z));
            candidates.Add(new Vector3(Mathf.Lerp(CoreMin.x, CoreMax.x, t), 0f, CoreMin.z));
            candidates.Add(new Vector3(CoreMin.x, 0f, Mathf.Lerp(CoreMin.z, CoreMax.z, t)));
            candidates.Add(new Vector3(CoreMax.x, 0f, Mathf.Lerp(CoreMin.z, CoreMax.z, t)));
        }
        Vector3 best = candidates[0]; float bestScore = float.MaxValue;
        foreach (var c in candidates)
        {
            float len = (c - pad).magnitude;
            int hits = 0;
            if (obstacles != null)
                for (float s = 10f; s < len; s += 4f)
                {
                    Vector3 q = Vector3.Lerp(pad, c, s / len);
                    foreach (var o in obstacles) if (Flat(q - o.p).magnitude < o.r + 4f) { hits++; break; }
                }
            // corners make awkward exits; ring proximity shortens the drive
            float corner = Mathf.Min(Mathf.Min(Mathf.Abs(c.x - CoreMin.x), Mathf.Abs(c.x - CoreMax.x)), 1e9f) < 1f && Mathf.Min(Mathf.Abs(c.z - CoreMin.z), Mathf.Abs(c.z - CoreMax.z)) < 1f ? 200f : 0f;
            float score = len + hits * 400f + corner;
            if (score < bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    // ------------------------------------------------------------------ heights

    /// <summary>Road heights: the raw ground along each road, smoothed (no steep climbs over dunes), pinned at the nodes so
    /// roads meet at the same height. Pads take the average ground height of their area.</summary>
    private void Profiles(Func<Vector3, float> coreHeight, Func<float, float, float> raw)
    {
        foreach (var p in Pois)
        {
            if (p.kind == PoiKind.Farm) { p.pos.y = coreHeight(p.pos); continue; }
            float h = 0f; int n = 0;
            for (int i = 0; i < 9; i++)
            {
                Vector3 q = p.pos + Quaternion.Euler(0f, i * 40f, 0f) * Vector3.forward * (i == 0 ? 0f : p.radius * 0.7f);
                h += raw(q.x, q.z); n++;
            }
            p.pos.y = float.IsNaN(p.padHeight) ? h / n : p.padHeight;
            Nodes[p.node].h = p.pos.y;
            p.gate.y = p.pos.y; p.arrival.y = p.pos.y;
            if (p.parcel != null) p.parcel.center.y = p.pos.y;
        }
        foreach (var n in Nodes) if (n.poi < 0 && (InCore(n.pos, 0.5f) || CoreDistance(n.pos) < 0.5f)) { n.h = coreHeight(n.pos); n.set = true; }
        foreach (var p in Pois) Nodes[p.node].set = true;
        // every road in the order it was planned: the ground along it, smoothed, held at the junctions that already have a
        // height, never steeper than its grade; its other junctions take their height from it
        foreach (var t in trunks)
        {
            int c = t.pts.Count;
            var h = new float[c];
            for (int i = 0; i < c; i++) h[i] = raw(t.pts[i].x, t.pts[i].z);
            h = Smooth(h, t.ring ? 7 : 6, t.ring);
            var dist = new float[c];
            for (int i = 1; i < c; i++) dist[i] = dist[i - 1] + Flat(t.pts[i] - t.pts[i - 1]).magnitude;
            float around = t.ring ? dist[c - 1] + Flat(t.pts[0] - t.pts[c - 1]).magnitude : 0f;
            var pins = new List<(float d, float h)>();
            foreach (var cut in t.cuts) if (Nodes[cut.node].set) pins.Add((dist[cut.i], Nodes[cut.node].h));
            for (int i = 0; i < c; i++)
            {
                float lo = float.NegativeInfinity, hi = float.PositiveInfinity;
                foreach (var p in pins)
                {
                    float d = Mathf.Abs(p.d - dist[i]);
                    h[i] = Mathf.Lerp(h[i], p.h, Smooth01(1f - Mathf.Clamp01(d / 60f)));
                    lo = Mathf.Max(lo, p.h - t.grade * d); hi = Mathf.Min(hi, p.h + t.grade * d);
                }
                h[i] = lo > hi ? (lo + hi) * 0.5f : Mathf.Clamp(h[i], lo, hi);
            }
            LimitGrade(h, dist, t.grade, around);
            t.h = h;
            foreach (var cut in t.cuts) { var n = Nodes[cut.node]; if (!n.set) { n.h = h[cut.i]; n.set = true; } }
            for (int i = 0; i < c; i++) t.pts[i] = new Vector3(t.pts[i].x, h[i], t.pts[i].z);
        }
        foreach (var n in Nodes) if (n.poi < 0) n.pos.y = n.h;
        foreach (var r in Roads)
        {
            int c = r.path.Count;
            r.profile = new float[c];
            Trunk t = r.inCore || r.ferry ? null : trunks.Find(x => x.name == r.name);
            int start = 0;
            if (t != null) foreach (var cut in t.cuts) if (cut.node == r.a && Flat(t.pts[cut.i] - r.path[0]).sqrMagnitude < 0.01f) start = cut.i;
            for (int i = 0; i < c; i++)
            {
                float y = r.inCore ? coreHeight(r.path[i]) : t != null ? t.h[(start + i) % t.pts.Count] : 0f;
                r.profile[i] = y;
                r.path[i] = new Vector3(r.path[i].x, y, r.path[i].z);
            }
        }
        trunks.Clear();
    }

    // The mean of the lowest and the highest line that never exceed the grade: keeps cuts and fills balanced.
    private static void LimitGrade(float[] h, float[] dist, float g, float around)
    {
        int n = h.Length;
        var lo = (float[])h.Clone(); var hi = (float[])h.Clone();
        for (int pass = 0; pass < (around > 0f ? 2 : 1); pass++)
        {
            for (int i = 1; i < n; i++) { float d = g * (dist[i] - dist[i - 1]); lo[i] = Mathf.Min(lo[i], lo[i - 1] + d); hi[i] = Mathf.Max(hi[i], hi[i - 1] - d); }
            for (int i = n - 2; i >= 0; i--) { float d = g * (dist[i + 1] - dist[i]); lo[i] = Mathf.Min(lo[i], lo[i + 1] + d); hi[i] = Mathf.Max(hi[i], hi[i + 1] - d); }
            if (around <= 0f) break;
            float seam = g * (around - dist[n - 1]);
            lo[0] = Mathf.Min(lo[0], lo[n - 1] + seam); lo[n - 1] = Mathf.Min(lo[n - 1], lo[0] + seam);
            hi[0] = Mathf.Max(hi[0], hi[n - 1] - seam); hi[n - 1] = Mathf.Max(hi[n - 1], hi[0] - seam);
        }
        for (int i = 0; i < n; i++) h[i] = (lo[i] + hi[i]) * 0.5f;
    }

    public static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    private static float[] Smooth(float[] h, int radius, bool loop)
    {
        int n = h.Length;
        var o = new float[n];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                float s = 0f; int k = 0;
                for (int j = -radius; j <= radius; j++)
                {
                    int q = i + j;
                    if (loop) q = (q % n + n) % n; else if (q < 0 || q >= n) continue;
                    s += h[q]; k++;
                }
                o[i] = s / k;
            }
            var t = h; h = o; o = t;
        }
        return h;
    }

    // ------------------------------------------------------------------ queries

    /// <summary>Nodes reachable from the farm (graph search over the roads).</summary>
    public HashSet<int> Reachable(int from = -1)
    {
        if (from < 0) from = Pois[FarmPoi].node;
        var seen = new HashSet<int> { from };
        var q = new Queue<int>(); q.Enqueue(from);
        while (q.Count > 0)
        {
            int n = q.Dequeue();
            foreach (int ri in Nodes[n].roads)
            {
                var r = Roads[ri];
                int o = r.a == n ? r.b : r.a;
                if (seen.Add(o)) q.Enqueue(o);
            }
        }
        return seen;
    }

    /// <summary>Road distance (metres) from node a to every node (Dijkstra over road lengths).</summary>
    public float RoadDistance(int a, int b)
    {
        var dist = new Dictionary<int, float> { { a, 0f } };
        var open = new List<int> { a };
        var done = new HashSet<int>();
        while (open.Count > 0)
        {
            int best = open[0];
            foreach (int o in open) if (dist[o] < dist[best]) best = o;
            open.Remove(best);
            if (best == b) return dist[best];
            if (!done.Add(best)) continue;
            foreach (int ri in Nodes[best].roads)
            {
                var r = Roads[ri];
                int o = r.a == best ? r.b : r.a;
                float d = dist[best] + r.Length;
                if (!dist.TryGetValue(o, out var cur) || d < cur) { dist[o] = d; if (!open.Contains(o)) open.Add(o); }
            }
        }
        return float.PositiveInfinity;
    }

    public WorldPoi Poi(string id) => Pois.Find(p => p.id == id);

    /// <summary>Destinations a signpost at this node points to (POIs at the far end of each road, followed through junctions).</summary>
    public List<(WorldPoi poi, Vector3 dir, float metres)> SignTargets(int node)
    {
        var list = new List<(WorldPoi, Vector3, float)>();
        var n = Nodes[node];
        foreach (int ri in n.roads)
        {
            var r = Roads[ri];
            int o = r.a == node ? r.b : r.a;
            Vector3 next = r.a == node ? r.path[Mathf.Min(3, r.path.Count - 1)] : r.path[Mathf.Max(0, r.path.Count - 4)];
            Vector3 dir = Flat(next - n.pos);
            if (dir.sqrMagnitude < 0.01f) continue;
if (Nodes[o].poi >= 0) { list.Add((Pois[Nodes[o].poi], dir.normalized, r.Length)); continue; }
            if (r.highway) continue;
            // a through road: the places that branch off it further on (at most three)
            float run = r.Length; int at = o, came = ri, found = 0;
            for (int hop = 0; hop < 12 && found < 3; hop++)
            {
                int on = -1;
                foreach (int k in Nodes[at].roads)
                {
                    var q = Roads[k]; int end = q.a == at ? q.b : q.a;
                    if (k == came || q.highway) continue;
                    if (q.name == r.name) on = k;
                    else if (Nodes[end].poi >= 0 && q.name == "poi:" + Pois[Nodes[end].poi].id) { list.Add((Pois[Nodes[end].poi], dir.normalized, run + q.Length)); found++; }
                }
                if (on < 0) break;
                run += Roads[on].Length; at = Roads[on].a == at ? Roads[on].b : Roads[on].a; came = on;
            }
        }
        return list;
    }
}
