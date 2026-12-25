using System.Collections.Generic;
using UnityEngine;

/// <summary>A place of the 4 x 4 km map, in metres from the core centre (x east, z north).</summary>
public struct PlaceDef
{
    public string id, nameEn, nameAr, letter, trunk;
    public PoiKind kind;
    public float x, z, radius, reach;     // flattened yard radius / radius that counts as "being there"
    public float height;                  // pad height, NaN = the land's own average
    public bool asphalt;
}

/// <summary>
/// A road of the plan as control points (metres). from / to: "ring" (nearest ring point), "poi:id" (that place's access
/// road), "road:name" (nearest point of a road above it in the list) or "" (starts / ends at its own first / last point).
/// </summary>
public class TrunkDef
{
    public string name, from = "", to = "";
    public bool asphalt = true, exit, ferry;
    public float width = WorldLayout.AsphaltWidth, grade = 0.09f;
    public Vector2[] pts;
}

/// <summary>A spot that has no buildings of its own (gather spot, base site, secret): position and radius in metres.</summary>
public struct SpotDef
{
    public string id, nameEn, nameAr, what; public float x, z, r;
    public SpotDef(string id, string what, float x, float z, float r, string en = "", string ar = "") { this.id = id; this.what = what; this.x = x; this.z = z; this.r = r; nameEn = en; nameAr = ar; }
}

/// <summary>
/// The design of both 4 x 4 km maps as data (plan/PLACES.md): new places, roads, gather spots, base sites, secrets,
/// rivers, canals, cliffs. WorldLayout turns it into the road graph, WorldShape into ground. Metres from the core centre.
/// </summary>
public static class WorldPlan
{
    private static PlaceDef P(string id, PoiKind k, string en, string ar, float x, float z, float r, float reach, string trunk, bool asphalt, string letter, float h = float.NaN)
        => new PlaceDef { id = id, kind = k, nameEn = en, nameAr = ar, x = x, z = z, radius = r, reach = reach, trunk = trunk, asphalt = asphalt, letter = letter, height = h };
    private static Vector2[] V(params float[] a) { var r = new Vector2[a.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(a[i * 2], a[i * 2 + 1]); return r; }

    // ------------------------------------------------------------------ places

    public static readonly PlaceDef[] NajdPlaces =
    {
        P("old_village", PoiKind.OldVillage, "Old Village", "القرية القديمة", -1240f, 1000f, 90f, 90f, "west", true, "V"),
        P("marqab", PoiKind.Marqab, "Watchtower Hill", "المرقب", -1600f, 280f, 26f, 30f, "cliff", false, "W", 70f),
        P("oasis", PoiKind.Oasis, "Palm Spring", "عين النخيل", -600f, 1640f, 105f, 120f, "north", true, "O"),
        P("pivots", PoiKind.Pivots, "Pivot Fields", "حقول الرشاشات", 1100f, 1600f, 55f, 240f, "north", true, "I"),
        P("camel_market", PoiKind.CamelMarket, "Camel Market", "سوق الإبل", 1680f, 160f, 80f, 80f, "east", true, "C"),
        P("date_factory", PoiKind.DateFactory, "Date Packing House", "مصنع تعبئة التمور", 1720f, 1000f, 45f, 45f, "north", true, "B"),
        P("rest_stop", PoiKind.RestStop, "Highway Rest Stop", "استراحة الطريق", 200f, -1720f, 60f, 60f, "south", true, "R"),
        P("wadi_dam", PoiKind.WadiDam, "Wadi Dam", "سد الوادي", -1680f, -600f, 40f, 70f, "caravan", false, "A", 3f),
        P("red_dunes", PoiKind.RedDunes, "Red Sands Camp", "مخيم الرمال الحمراء", -1200f, -1560f, 45f, 55f, "dunes", false, "X", 11f),
        P("quarry", PoiKind.Quarry, "Stone Quarry", "المحجر", -1720f, 1440f, 55f, 65f, "quarryroad", false, "Q", 42f),
    };

    public static readonly PlaceDef[] DeltaPlaces =
    {
        P("barrage", PoiKind.Barrage, "The Barrage", "القناطر", -1520f, 200f, 42f, 85f, "river", true, "B", 2.2f),
        P("bridge_cafe", PoiKind.BridgeCafe, "Bridge Café", "قهوة الكوبري", -1040f, 280f, 28f, 28f, "river", true, "C"),
        P("ferry", PoiKind.Ferry, "River Ferry", "المعدّية", -1440f, -1120f, 32f, 35f, "bank", false, "E", 1.2f),
        P("island", PoiKind.Island, "Banana Island", "جزيرة الموز", -1800f, -1000f, 45f, 95f, "ferryline", false, "I", 1.2f),
        P("fish_lake", PoiKind.FishLake, "Fishermen's Lake", "بحيرة الصيادين", 800f, 1720f, 66f, 110f, "lake", true, "K", 0.7f),
        P("station", PoiKind.Station, "Railway Halt", "محطة القطر", 1720f, 280f, 48f, 50f, "east", true, "S", 1f),
        P("sugar_factory", PoiKind.SugarFactory, "Sugar Factory", "مصنع السكر", 1720f, -800f, 55f, 70f, "rail", true, "U", 1f),
        P("brick_kiln", PoiKind.BrickKiln, "Brick Kiln", "قمينة الطوب", 400f, -1720f, 55f, 55f, "south", true, "Q"),
        P("ezba", PoiKind.Ezba, "Pigeon Hamlet", "عزبة الحمام", -400f, -1600f, 72f, 75f, "hamlet", false, "Z"),
        P("moulid", PoiKind.Moulid, "Fair Ground", "ساحة المولد", -600f, 1720f, 70f, 80f, "villagetrack", false, "O"),
    };

    public static PlaceDef[] Places(bool delta) => delta ? DeltaPlaces : NajdPlaces;

    // ------------------------------------------------------------------ roads

    private const float Edge = 1815f;
    public static readonly TrunkDef[] NajdRoads =
    {
        new TrunkDef { name = "east", from = "ring", exit = true, width = WorldLayout.HighwayWidth, grade = 0.07f, pts = V(790,100, 1300,130, 1560,40, Edge,40) },
        new TrunkDef { name = "south", from = "ring", exit = true, width = WorldLayout.HighwayWidth, grade = 0.07f, pts = V(-60,-410, -60,-760, -50,-1030, 60,-1400, 105,-1600, 110,-Edge) },
        new TrunkDef { name = "eastlink", from = "ring", pts = V(624,576, 800,660, 960,700, 1350,740, 1600,860) },
        new TrunkDef { name = "north", from = "ring", to = "road:eastlink", pts = V(-170,790, -420,1200, -470,1420, -200,1490, 100,1480, 600,1370, 1000,1300, 1500,1250, 1625,1080, 1600,860) },
        new TrunkDef { name = "camelroad", from = "road:eastlink", to = "road:east", pts = V(1600,860, 1690,760, 1770,560, 1800,330, 1808,160, 1790,40) },
        new TrunkDef { name = "west", from = "ring", pts = V(-660,24, -950,500, -1060,780) },
        new TrunkDef { name = "cliff", from = "road:west", asphalt = false, width = WorldLayout.DirtWidth, grade = 0.115f, pts = V(-1060,780, -1200,740, -1290,560, -1320,420, -1390,280, -1480,170, -1590,170) },
        new TrunkDef { name = "quarryroad", from = "road:west", asphalt = false, width = WorldLayout.DirtWidth, grade = 0.12f, pts = V(-1060,780, -1050,960, -1110,1140, -1280,1220, -1450,1230, -1590,1290, -1625,1370) },
        new TrunkDef { name = "rim", from = "road:cliff", to = "road:quarryroad", asphalt = false, width = WorldLayout.DirtWidth, grade = 0.12f, pts = V(-1590,170, -1690,300, -1690,600, -1690,1000, -1720,1270, -1590,1290) },
        new TrunkDef { name = "caravan", from = "poi:dairy", asphalt = false, width = WorldLayout.DirtWidth, grade = 0.12f, pts = V(-560,-440, -760,-500, -1100,-620, -1500,-540, -1580,-580) },
        new TrunkDef { name = "dunes", from = "road:caravan", to = "road:south", asphalt = false, width = WorldLayout.DirtWidth, grade = 0.13f, pts = V(-1500,-540, -1490,-800, -1430,-1150, -1360,-1420, -1290,-1640, -1100,-1690, -500,-1650, 105,-1600) },
    };

    public static readonly TrunkDef[] DeltaRoads =
    {
        new TrunkDef { name = "east", from = "ring", exit = true, width = WorldLayout.HighwayWidth, grade = 0.07f, pts = V(690,60, 1000,150, 1300,180, 1700,185, Edge,185) },
        new TrunkDef { name = "south", from = "ring", exit = true, width = WorldLayout.HighwayWidth, grade = 0.07f, pts = V(-40,-420, -10,-800, 90,-1250, 285,-1600, 290,-Edge) },
        new TrunkDef { name = "river", from = "ring", pts = V(-590,150, -800,220, -1040,210, -1300,225, -1435,205) },
        new TrunkDef { name = "bank", from = "road:river", asphalt = false, width = WorldLayout.DirtWidth, pts = V(-1435,205, -1445,90, -1515,-60, -1500,-250, -1466,-500, -1486,-780, -1440,-1030) },
        new TrunkDef { name = "lake", from = "ring", pts = V(-144,696, -40,900, 200,1200, 480,1470, 700,1590) },
        new TrunkDef { name = "villagetrack", from = "ring", asphalt = false, width = WorldLayout.DirtWidth, pts = V(-360,640, -400,830, -560,1250, -600,1590) },
        new TrunkDef { name = "rail", from = "road:east", to = "poi:port", pts = V(1640,185, 1640,0, 1650,-300, 1625,-780, 1600,-900, 1450,-930, 1150,-860, 900,-800) },
        new TrunkDef { name = "hamlet", from = "road:south", asphalt = false, width = WorldLayout.DirtWidth, pts = V(285,-1600, 150,-1640, 0,-1700, -150,-1710, -270,-1690) },
        new TrunkDef { name = "canalwest", from = "road:river", to = "ring", asphalt = false, width = WorldLayout.DirtWidth, pts = V(-1300,225, -1290,400, -1100,470, -700,570, -560,480) },
        new TrunkDef { name = "canaleast", from = "ring", asphalt = false, width = WorldLayout.DirtWidth, pts = V(480,630, 700,745, 960,700, 1100,665, 1500,745, 1740,785) },
        new TrunkDef { name = "causeway", from = "road:lake", asphalt = false, width = WorldLayout.DirtWidth, pts = V(700,1590, 900,1590, 1100,1600, 1250,1610, 1292,1662) },
    };

    public static TrunkDef[] Roads(bool delta) => delta ? DeltaRoads : NajdRoads;

    // ------------------------------------------------------------------ spots

    public static readonly SpotDef[] NajdGather =
    {
        new SpotDef("g_stone_quarry", "stone", -1560f, 1380f, 60f), new SpotDef("g_gypsum_n", "gypsum", -1530f, 640f, 35f), new SpotDef("g_gypsum_s", "gypsum", -1500f, -250f, 35f),
        new SpotDef("g_clay_w", "clay", -900f, -820f, 40f), new SpotDef("g_clay_e", "clay", 300f, -1110f, 40f), new SpotDef("g_wood_w", "wood", -300f, -960f, 45f),
        new SpotDef("g_wood_e", "wood", 1000f, -1370f, 45f), new SpotDef("g_palm", "palm", -800f, 1540f, 60f), new SpotDef("g_reeds", "reeds", -1840f, -520f, 30f),
        new SpotDef("g_sand", "sand", -1000f, -1300f, 80f), new SpotDef("g_flint", "flint", 1560f, 1760f, 50f), new SpotDef("g_salt", "salt", 1500f, -300f, 60f),
    };
    public static readonly SpotDef[] DeltaGather =
    {
        new SpotDef("g_clay_river", "clay", -1420f, -300f, 40f), new SpotDef("g_clay_drain", "clay", 1280f, -700f, 40f), new SpotDef("g_reeds_lake", "reeds", 520f, 1790f, 60f),
        new SpotDef("g_reeds_drain", "reeds", 1300f, -1050f, 60f), new SpotDef("g_palm_village", "palm", -620f, 860f, 45f), new SpotDef("g_palm_island", "palm", -1760f, -880f, 45f),
        new SpotDef("g_wood_w", "wood", -900f, 470f, 50f), new SpotDef("g_wood_e", "wood", 900f, 690f, 50f), new SpotDef("g_stone_barrage", "stone", -1470f, 90f, 25f),
        new SpotDef("g_sand_bar", "sand", -1590f, -1400f, 50f), new SpotDef("g_straw_mud", "straw", -300f, -1520f, 35f), new SpotDef("g_shells", "shells", 1500f, 1720f, 40f),
    };
    public static readonly SpotDef[] NajdBases =
    {
        new SpotDef("base_cliff_ledge", "base", -1380f, 640f, 45f, "Cliff Ledge", "رفّ الجال"), new SpotDef("base_wadi_bend", "base", -820f, -880f, 50f, "Wadi Bend", "لفّة الوادي"),
        new SpotDef("base_oasis_edge", "base", -380f, 1480f, 50f, "Oasis Edge", "طرف العين"), new SpotDef("base_dune_hollow", "base", -880f, -1500f, 40f, "Dune Hollow", "خبّة الرمل"),
        new SpotDef("base_jebel_saddle", "base", 1640f, 1680f, 40f, "Jebel Saddle", "ريع الجبل"), new SpotDef("base_ruined_fort", "base", 1400f, -560f, 45f, "Ruined Fort", "القصر الخراب"),
    };
    public static readonly SpotDef[] DeltaBases =
    {
        new SpotDef("base_river_bend", "base", -1380f, 720f, 45f, "River Bend", "لفّة البحر"), new SpotDef("base_island_tip", "base", -1840f, -770f, 40f, "Island Tip", "راس الجزيرة"),
        new SpotDef("base_lagoon_spit", "base", 1300f, 1700f, 40f, "Lagoon Spit", "لسان البحيرة"), new SpotDef("base_canal_fork", "base", -250f, 700f, 40f, "Canal Fork", "مفرق الترعة"),
        new SpotDef("base_drain_grove", "base", 1180f, -1350f, 40f, "Drain Grove", "غابة المصرف"), new SpotDef("base_old_farmhouse", "base", -1000f, -1560f, 40f, "Old Farmhouse", "الدوّار القديم"),
    };
    public static readonly SpotDef[] NajdSecrets =
    {
        new SpotDef("najd_old_well", "secret", -1380f, 1120f, 7f, "The Hidden Well", "البير المخفي"), new SpotDef("najd_cave", "secret", -1560f, -320f, 9f, "Cave of the Camels", "غار الإبل"),
        new SpotDef("najd_meteor", "secret", -1420f, -1700f, 8f, "The Star Stone", "حجر النجم"), new SpotDef("najd_grandfather_palm", "secret", -640f, 1700f, 7f, "Grandfather's Palm", "نخلة الجد"),
        new SpotDef("najd_truck_wreck", "secret", 700f, -1250f, 8f, "The Old Pickup", "الوانيت القديم"),
    };
    public static readonly SpotDef[] DeltaSecrets =
    {
        new SpotDef("delta_sakia", "secret", -1820f, -940f, 8f, "The Wheel That Still Turns", "الساقية اللي لسه بتلف"), new SpotDef("delta_sunk_boat", "secret", 620f, 1840f, 9f, "The Sunken Boat", "المركب الغرقان"),
        new SpotDef("delta_grandma_tree", "secret", -1010f, 300f, 6f, "Grandma's Sycamore", "جميزة ستّي"), new SpotDef("delta_kiln_cat", "secret", 420f, -1690f, 5f, "The Kiln Cats", "قطط القمينة"),
        new SpotDef("delta_lock_key", "secret", -1500f, 150f, 5f, "The Lock-keeper's Key", "مفتاح الهويس"),
    };
    public static SpotDef[] Gather(bool delta) => delta ? DeltaGather : NajdGather;
    public static SpotDef[] Bases(bool delta) => delta ? DeltaBases : NajdBases;
    public static SpotDef[] Secrets(bool delta) => delta ? DeltaSecrets : NajdSecrets;

    /// <summary>Flattened ground without a place on it: pivot circles, the camel track, base sites that need a floor. (x, z, radius, height or NaN).</summary>
    public static readonly Vector4[] NajdPads =
    {
        new Vector4(1100f, 1750f, 88f, float.NaN), new Vector4(890f, 1530f, 100f, float.NaN), new Vector4(1330f, 1560f, 100f, float.NaN),   // pivot circles
        new Vector4(1500f, 235f, 78f, float.NaN),                                                                                     // camel track
        new Vector4(-1380f, 640f, 30f, 18f), new Vector4(-820f, -880f, 34f, 1f), new Vector4(-380f, 1480f, 0f, float.NaN), new Vector4(-880f, -1500f, 34f, 4f),
        new Vector4(1640f, 1680f, 34f, 30f), new Vector4(1400f, -560f, 40f, float.NaN), new Vector4(1500f, -300f, 70f, 0f),
    };
    public static readonly Vector4[] DeltaPads =
    {
        new Vector4(-1380f, 720f, 36f, 1.4f), new Vector4(-1840f, -770f, 30f, 1.2f), new Vector4(1300f, 1700f, 34f, 0.8f), new Vector4(-250f, 700f, 26f, float.NaN),
        new Vector4(1180f, -1350f, 36f, float.NaN), new Vector4(-1000f, -1560f, 36f, float.NaN),
    };
    /// <summary>Small villages on the Delta's roads (x, z) and herders' camps in Najd (x, z, yaw): where they stand is the architect's (LAYOUT.md); a hamlet needs a pad of 34 m in DeltaPads.</summary>
    public static readonly Vector2[] DeltaHamlets = { };
    public static readonly Vector3[] NajdCamps = { };
    public static Vector4[] Pads(bool delta) => delta ? DeltaPads : NajdPads;

    // ------------------------------------------------------------------ land and water lines

    public enum LineKind { Wadi, Water, Rail }
    public class LineDef
    {
        public string name; public LineKind kind;
        public float half, bank;              // half width of the bed, width of the banks
        public float floor, floorStart;       // bed height at the end / start of the line
        public float water = float.NaN;       // water surface height (NaN = dry)
        public float dyke, dykeHalf = 3f;     // raised banks beside it (0 = none)
        public Vector2[] pts;
    }

    public static readonly LineDef[] NajdLines =
    {
        new LineDef { name = "wadi", kind = LineKind.Wadi, half = 13f, bank = 26f, floorStart = 7f, floor = -4f, pts = V(-2000,-640, -1680,-600, -1350,-690, -1100,-770, -500,-900, 100,-1050, 700,-1250, 1400,-1500, 2000,-1750) },
    };
    public static readonly LineDef[] DeltaLines =
    {
        new LineDef { name = "river", kind = LineKind.Water, half = 78f, bank = 12f, floor = -2.5f, floorStart = -2.5f, water = -1.2f, dyke = 2.4f, pts = V(-1560,-2000, -1650,-1500, -1610,-1000, -1565,-500, -1625,0, -1650,200, -1650,500, -1660,800, -1600,1400, -1700,2000) },
        new LineDef { name = "arm", kind = LineKind.Water, half = 26f, bank = 10f, floor = -2.4f, floorStart = -2.4f, water = -1.2f, pts = V(-1650,-1500, -1880,-1300, -1935,-900, -1800,-600, -1570,-480) },
        new LineDef { name = "canal", kind = LineKind.Water, half = 6f, bank = 6f, floor = -2f, floorStart = -2f, water = -0.8f, dyke = 1.3f, pts = V(-1570,330, -1100,420, -700,520, -250,580, 250,640, 700,700, 1100,620, 1500,700, 2000,760) },
        new LineDef { name = "feeder", kind = LineKind.Water, half = 1.8f, bank = 3f, floor = -1.1f, floorStart = -1.1f, water = -0.4f, pts = V(-150,590, -175,470, -165,330) },
        new LineDef { name = "drain", kind = LineKind.Water, half = 4f, bank = 6f, floor = -2.2f, floorStart = -2.2f, water = -1.3f, pts = V(1350,-2000, 1320,-1500, 1300,-400, 1350,300, 1250,1100, 1040,1480, 1010,1700) },
        new LineDef { name = "southdrain", kind = LineKind.Water, half = 3f, bank = 5f, floor = -2f, floorStart = -2f, water = -1.3f, pts = V(-1570,-1250, -900,-1380, -400,-1480, 300,-1450, 900,-1500, 1318,-1500) },
        new LineDef { name = "railway", kind = LineKind.Rail, half = 3f, bank = 6f, floor = 1.05f, floorStart = 1.05f, pts = V(1790,-2000, 1790,2000) },
    };
    public static LineDef[] Lines(bool delta) => delta ? DeltaLines : NajdLines;

    /// <summary>Delta: the lagoon lies north of this shore line (x, z); its bed and water height.</summary>
    public static readonly Vector2[] LagoonShore = V(200,2100, 260,1960, 380,1800, 560,1765, 800,1800, 1080,1770, 1190,1665, 1420,1640, 1600,1670, 1800,1740, 2100,1780);
    public const float LagoonFloor = -1.5f, LagoonWater = -0.5f;

    /// <summary>Najd: top edge of the west cliff as (z, x), south to north.</summary>
    public static readonly Vector2[] Cliff = V(-2100,-1750, -1300,-1700, -900,-1610, -800,-1590, -600,-1640, -420,-1560, -100,-1470, 250,-1500, 520,-1420, 900,-1460, 1250,-1560, 1500,-1640, 1800,-1500, 2100,-1420);

    /// <summary>Piecewise linear lookup of a line sorted by its first component.</summary>
    public static float Along(Vector2[] line, float t)
    {
        if (t <= line[0].x) return line[0].y;
        for (int i = 1; i < line.Length; i++)
            if (t <= line[i].x) { float u = (t - line[i - 1].x) / (line[i].x - line[i - 1].x); u = u * u * (3f - 2f * u); return line[i - 1].y + (line[i].y - line[i - 1].y) * u; }
        return line[line.Length - 1].y;
    }

    /// <summary>Smooth curve through control points, one point about every step metres.</summary>
    public static List<Vector3> Curve(Vector2[] c, Vector3 origin, float step)
    {
        var o = new List<Vector3>();
        for (int i = 0; i + 1 < c.Length; i++)
        {
            Vector3 p1 = At(c[i], origin), p2 = At(c[i + 1], origin);
            Vector3 p0 = i > 0 ? At(c[i - 1], origin) : p1 + (p1 - p2), p3 = i + 2 < c.Length ? At(c[i + 2], origin) : p2 + (p2 - p1);
            int n = Mathf.Max(1, Mathf.CeilToInt((p2 - p1).magnitude / step));
            // centripetal-like tangents: scaled by the shorter neighbour so uneven control points do not loop
            float l = (p2 - p1).magnitude;
            Vector3 m1 = (p2 - p0) / Mathf.Max(1f, (p2 - p1).magnitude + (p1 - p0).magnitude) * l, m2 = (p3 - p1) / Mathf.Max(1f, (p3 - p2).magnitude + (p2 - p1).magnitude) * l;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                o.Add(p1 * (2f * t3 - 3f * t2 + 1f) + m1 * (t3 - 2f * t2 + t) + p2 * (-2f * t3 + 3f * t2) + m2 * (t3 - t2));
            }
        }
        o.Add(At(c[c.Length - 1], origin));
        return o;
    }
    private static Vector3 At(Vector2 v, Vector3 origin) => new Vector3(origin.x + v.x, 0f, origin.z + v.y);
}
