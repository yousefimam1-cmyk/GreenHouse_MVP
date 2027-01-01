using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The site plan of the home farm (LAYOUT.md), in world metres (x east, z north), the same on both maps: one farm road
/// from the north with a gate, a gravel working yard behind it, machine sheds along the gate wall, vehicle bays and the
/// loading bay on the yard's east edge, greenhouses in a row east of the yard, the well on a stone apron beside them,
/// fuel, silo and the utilities shed on the yard's south edge, a field track south with the fields on its east and the
/// pen, orchard, pond and hives on its west, the walled home west of the yard at the end of a palm lane, and the market
/// lay-by outside the gate. Spawners ask Pos / Rot; things they do not ask for are settled by FarmSite.
/// </summary>
public static class FarmPlan
{
    /// <summary>False = the old prototype positions (the layout test shows it failing on them).</summary>
    public static bool On = System.Environment.GetEnvironmentVariable("MAZRAA_PLAN_OFF") != "1";
    public const int Version = 2;

    public struct Slot { public string id; public float x, z, yaw, w, d; public char kind; }
    /// <summary>A road, lane or path: centre line, width, drive = vehicles use it (else a footpath).</summary>
    public class Way { public string id; public Vector3[] pts; public float width; public bool drive; public string surface; }
    /// <summary>Made ground: yard, lay-by, apron (things may stand on it; green may not).</summary>
    public struct Apron { public string id; public float x0, z0, x1, z1; public string surface; }

    public static readonly List<Slot> Slots = new List<Slot>();
    public static readonly List<Way> Ways = new List<Way>();
    public static readonly List<Apron> Aprons = new List<Apron>();
    /// <summary>Root name of a thing built elsewhere -> its slot (FarmSite settles these after they appear).</summary>
    public static readonly Dictionary<string, string> Settle = new Dictionary<string, string>();
    /// <summary>Old scene spot name -> slot (FishSite.At).</summary>
    public static readonly Dictionary<string, string> Spots = new Dictionary<string, string> { { "ApiarySpot", "apiary" }, { "CraftYardSpot", "craft" }, { "DovecoteSpot", "dovecote" }, { "FishPondSpot", "pond" }, { "FishTankSpot", "tanks" }, { "ProcessingSpot", "processing" } };

    public const float GateZ = 58f, RoadW = 6f, YardX0 = -24f, YardX1 = 26f, YardZ0 = 10f, YardZ1 = 50f;

    // kind: B building, V vehicle bay, S verge sign, G gate, Z painted zone, F field block, P prop, H home
    private static void S(string id, float x, float z, float yaw, float w, float d, char kind = 'B') => Slots.Add(new Slot { id = id, x = x, z = z, yaw = yaw, w = w, d = d, kind = kind });
    private static void W(string id, float width, bool drive, string surface, params float[] xz)
    {
        var p = new Vector3[xz.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector3(xz[i * 2], 0f, xz[i * 2 + 1]);
        Ways.Add(new Way { id = id, pts = p, width = width, drive = drive, surface = surface });
    }
    private static void A(string id, float x0, float z0, float x1, float z1, string surface) => Aprons.Add(new Apron { id = id, x0 = x0, z0 = z0, x1 = x1, z1 = z1, surface = surface });

    static FarmPlan()
    {
        // ---- ways: the farm road comes from the north edge (OpenWorld draws it to the gate), the rest is ours
        W("farm_road", RoadW, true, "asphalt", 0, 99, 0, GateZ);
        W("drive", RoadW, true, "gravel", 0, GateZ, 0, YardZ1);
        W("field_track", 4f, true, "dirt", 0, YardZ0, 0, -64);
        W("home_lane", 5f, true, "earth", YardX0, 32, -38, 32);
        W("glass_lane", 4f, true, "gravel", YardX1, 37, 52, 37);
        W("glass_walk", 1.6f, false, "gravel", 51.2f, 46, 51.2f, 28);
        W("well_walk2", 1.6f, false, "gravel", 30.2f, 24.2f, 30.2f, 35.2f);
        W("well_walk", 1.6f, false, "gravel", YardX1, 21, 27.4f, 21);
        W("headland", 4f, true, "dirt", 0, 3f, 30, 3f);
        W("headland_e", 4f, true, "dirt", 30, 3f, 30, -22);
        W("west_walk", 1.6f, false, "earth", -2, -12, -26, -12, -26, -47);
        W("games_walk", 1.6f, false, "earth", 0, 70, -9, 70);
        W("market_walk", 1.4f, false, "gravel", 10.3f, 68, 10.3f, 92);
        // ---- made ground
        A("yard", YardX0, YardZ0, YardX1, YardZ1, "gravel");
        A("games", -39, 66, -8, 94, "earth");   // the farm games pitch: flat, nothing grows or stands on it (Party)
        A("layby", 3.2f, 66, 9.4f, 94, "gravel");
        A("market", 9.4f, 66, 21, 94, "earth");
        A("well", 27, 18, 33.4f, 24.4f, "stone");
        // ---- the gate and what stands at the verge
        S("gate", 0, GateZ, 0, 9, 1, 'G');
        S("farm_sign", 6.2f, 61.5f, 180, 2.4f, 0.3f, 'S');
        S("start", 4, 45, 180, 1, 1, 'P');
        // ---- yard: machine sheds along the gate wall (ten bays), vehicles and loading on the east edge
        for (int i = 0; i < 10; i++) S("impl" + i, i < 5 ? -22 + i * 4 : 6 + (i - 5) * 4, 54, 180, 3.4f, 6, 'V');
        S("impl10", 21, 42, 180, 2, 2.4f, 'V');   // the pallet forks, beside the tractor's bay
        S("shed_w", -14, 54.5f, 180, 20, 7); S("shed_e", 14, 54.5f, 180, 20, 7);
        S("bay", 21, 30, 270, 3.6f, 7.5f, 'Z');
        S("tractor", 21, 35.5f, 270, 3.6f, 7.5f, 'V');
        S("job_board", 25.3f, 16.8f, 270, 1.8f, 0.4f, 'S');
        S("fuel", 6.5f, 13, 90, 2.4f, 4.6f); S("silo", 13.5f, 13.6f, 0, 4.6f, 4.6f); S("utilities", 21, 13.6f, 90, 3, 8.3f);
        // ---- glass: two houses side by side, doors to the yard, the well between yard and house 1
        S("gh1", 42, 29, 270, 8, 15); S("gh2", 42, 45, 270, 8, 15);   // as in the scene: control station at the east end
        S("well", 29.6f, 21.2f, 90, 2.6f, 2.6f);
        // ---- south: fields east of the track (more land is sold southward), animals and trees west of it
        S("fields", 16, -10, 180, 21.2f, 14, 'F');
        S("land_sign", 3.4f, -10f, 270, 2.2f, 0.6f, 'S');   // beside the field: at its corner it stood where tractors turn, and the outer row could not be reached
        S("pen", -14, 0, 0, 18.2f, 12.8f);
        S("orchard", -14, -19.5f, 0, 12.2f, 7.2f, 'F');
        S("apiary", -35, -22, 0, 7, 2.4f);
        S("craft", -21, 22, 270, 4, 12); S("processing", -9, 13.6f, 0, 5, 4);
        S("pond", -18, -44, 0, 13, 13); S("tanks", -33, -44, 90, 9, 4.2f);
        // ---- home: walled yard, its gate to the working yard at the end of a palm lane
        S("home", -50, 32, 90, 30, 24, 'H');
        S("dovecote", -28.6f, 13, 0, 3.2f, 3.2f); S("date_palms", -30, 47.5f, 0, 7.5f, 2.5f, 'P'); S("perch", -27.5f, 19.5f, 90, 0.9f, 0.9f, 'P');
        // ---- outside the gate: lay-by, selling bay, stalls and boards behind it; sponsor boards at the verge
        S("market", 6.3f, 80, 0, 3.6f, 9, 'Z');
        S("market_stall", 14, 86, 270, 3.2f, 1.6f); S("stand", 14, 76, 270, 2.8f, 1.2f);
        S("quest_board", 13, 69.5f, 90, 2.6f, 0.6f, 'S'); S("bank_sign", 13, 91.5f, 270, 2.2f, 0.6f, 'S');
        S("bb0", -6.6f, 68, 90, 3.4f, 0.4f, 'S'); S("bb1", -6.6f, 88, 90, 3.4f, 0.4f, 'S'); S("bb2", -4.6f, -30, 90, 3.4f, 0.4f, 'S'); S("bb3", -4.6f, -54, 90, 3.4f, 0.4f, 'S');

        foreach (var kv in new[] { ("Apiary", "apiary"), ("Aquaculture Tanks", "tanks"), ("Fish Reservoir", "pond"), ("Dovecote", "dovecote"), ("Date Palms", "date_palms"),
            ("Falcon Perch", "perch"), ("Job board", "job_board"), ("Roadside Stand", "stand"), ("Daily Quest Board", "quest_board"), ("Bank Sign", "bank_sign"), ("Land Office Sign", "land_sign") })
            Settle[kv.Item1] = kv.Item2;
    }

    public static bool Has(string id) { foreach (var s in Slots) if (s.id == id) return true; return false; }
    public static Slot Get(string id) { foreach (var s in Slots) if (s.id == id) return s; return default; }
    public static Vector3 Flat(string id) { var s = Get(id); return new Vector3(s.x, 0f, s.z); }
    /// <summary>The slot's place on the ground, or the old place when the plan is off or has no such slot.</summary>
    public static Vector3 Pos(string id, Vector3 fallback) => On && Has(id) ? Build.OnGround(Flat(id)) : fallback;
    public static Quaternion Rot(string id, Quaternion fallback) => On && Has(id) ? Quaternion.Euler(0f, Get(id).yaw, 0f) : fallback;

    /// <summary>Flat distance from p to the centre line of the nearest way (drive only = roads, lanes and tracks).</summary>
    public static float WayDistance(Vector3 p, bool driveOnly, out Way nearest)
    {
        float best = float.MaxValue; nearest = null; var q = new Vector3(p.x, 0f, p.z);
        foreach (var w in Ways)
        {
            if (driveOnly && !w.drive) continue;
            for (int i = 0; i + 1 < w.pts.Length; i++)
            {
                Vector3 a = w.pts[i], ab = w.pts[i + 1] - a; float t = Mathf.Clamp01(Vector3.Dot(q - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                float d = (q - (a + ab * t)).magnitude; if (d < best) { best = d; nearest = w; }
            }
        }
        return best;
    }
    /// <summary>p (with radius r) touches a road, lane, track or path.</summary>
    public static bool OnWay(Vector3 p, float r, bool driveOnly = false) { float d = WayDistance(p, driveOnly, out var w); return w != null && d < w.width * 0.5f + r; }
    /// <summary>On the farm games pitch.</summary>
    public static bool InGames(Vector3 p, float r) => On && p.x > -39f - r && p.x < -8f + r && p.z > 66f - r && p.z < 94f + r;
    public static bool OnApron(Vector3 p, float r) { foreach (var a in Aprons) if (p.x > a.x0 - r && p.x < a.x1 + r && p.z > a.z0 - r && p.z < a.z1 + r) return true; return false; }
    public static bool InSlot(Vector3 p, float r)
    {
        foreach (var s in Slots)
        {
            if (s.kind == 'P' && s.id == "start") continue;
            Vector3 l = Quaternion.Euler(0f, -s.yaw, 0f) * new Vector3(p.x - s.x, 0f, p.z - s.z);
            if (Mathf.Abs(l.x) < s.w * 0.5f + r && Mathf.Abs(l.z) < s.d * 0.5f + r) return true;
        }
        return false;
    }
    /// <summary>Ground the plan uses: nothing wild (tree, shrub, rock, thing to gather) may stand here.</summary>
    /// <summary>The planted palm rows (x, z from, z to): nothing to gather grows in them.</summary>
    public static readonly Vector3[] PalmRows = { new Vector3(-5.6f, 60f, 97f), new Vector3(5.4f, 59f, 65f), new Vector3(-4.6f, -63f, -11f), new Vector3(34.6f, -61f, 1f) };
    private static bool InRow(Vector3 p, float r) { foreach (var w in PalmRows) if (Mathf.Abs(p.x - w.x) < 1.2f + r && p.z > w.y - r && p.z < w.z + r) return true; return false; }
    public static bool Reserved(Vector3 p, float r) => On && (InRow(p, r) || OnWay(p, r + 0.6f) || OnApron(p, r + 0.5f) || InSlot(p, r + 1f) || (p.z < -8f && p.z > -62f && p.x > 2f && p.x < 30f) || (Mathf.Abs(p.x - 1f) < 28.5f + r && p.z > 49f - r && p.z < 60f + r));   // sold land south of the fields; the gate wall and sheds

    /// <summary>The scene's own objects (greenhouses, well, player) go to their slots.
    /// Runs once, before any system asks where the farm starts.</summary>
    public static void ApplyScene()
    {
        if (!On) return;
        foreach (var g in Object.FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) { var r = Top(g.transform); Move(r, r.name.EndsWith("-1") ? "gh1" : "gh2"); }
        var well = Object.FindAnyObjectByType<WellController>(); if (well != null) Move(Top(well.transform), "well");
        var inputs = Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>(); var player = inputs != null ? inputs.gameObject : GameObject.Find("PlayerCapsule");
        if (player != null)
        {
            var cc = player.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            Vector3 at = Build.OnGround(Flat("start"), 0.05f); player.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Get("start").yaw, 0f));
            if (cc != null) cc.enabled = true;
        }
    }
    /// <summary>Height of the scene terrain alone under p (no colliders); 0 without a terrain.</summary>
    public static float TerrainY(Vector3 p)
    {
        var t = OpenWorld.CoreTerrain != null ? OpenWorld.CoreTerrain : Terrain.activeTerrain;
        return t != null && t.terrainData != null ? t.SampleHeight(p) + t.transform.position.y : 0f;
    }
    private static Transform Top(Transform t) { while (t.parent != null) t = t.parent; return t; }
    private static readonly HashSet<int> moved = new HashSet<int>();
    private static void Move(Transform root, string id)
    {
        if (root == null || root.GetComponent<GameManager>() != null || !moved.Add(root.gameObject.GetInstanceID())) return; var g = root.gameObject;
        // height: the same distance above the TERRAIN as in the scene. (A ray from above hits the model's own roof: the
        // greenhouses were set 1.2 m into the ground that way, beds and station under the floor.)
        Vector3 old = g.transform.position, to = Flat(id); to.y = old.y + TerrainY(to) - TerrainY(old);
        g.transform.position = to;
        Debug.Log($"[FarmPlan] {g.name} -> {id}: y {old.y:0.00} -> {to.y:0.00} (terrain {TerrainY(old):0.00} -> {TerrainY(to):0.00})");   // the scene rotation stays (the models carry their own import turn; the slots are drawn for it)
    }
}
