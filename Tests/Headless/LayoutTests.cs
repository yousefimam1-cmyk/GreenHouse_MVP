// Layout: the really placed objects of the farm core on both maps, judged like a site plan (LAYOUT.md).
// MAZRAA_ONLY=Layout runs it. MAZRAA_PLAN_OFF=1 = the old prototype positions (it fails on them).
// MAZRAA_LAYOUT_OUT=<dir> writes things_<region>.json for the true-scale plans (plan/mazraa-aaa/maps/layout_map.py).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

static class LayoutTests
{
    class Thing { public string name, kind; public Transform t; public List<Bounds> boxes = new List<Bounds>(); public float yaw; public Bounds all; public bool flatOnly; }
    class Road { public string id; public Vector3 a, b; public float width; public bool drive; }
    static readonly string[] Containers = { "GameManager (auto)", "Desert Dressing", "Open World", "Places", "Streamed", "Buildings", "Mazraa Effects", "Gather FX" };
    static readonly string[] Wild = { "Date Palm", "Acacia", "Ghaf", "Sidr", "Shrub", "Dry Shrub", "Eucalyptus", "Gather_", "Wild ", "Rock", "Wilds", "Athel", "Ghada", "Rimth", "Casuarina", "Willow", "Mulberry", "Sycamore", "Ficus", "Mango", "Palm", "Grass", "Tuft", "Merged", "Dune", "Puddle", "Sand drift", "Scenery" };
    const float Core = 104f;

    public static void Run()
    {
        Console.WriteLine("Layout" + (FarmPlan.On ? "" : " (plan off: the old prototype positions)"));
        string outDir = Environment.GetEnvironmentVariable("MAZRAA_LAYOUT_OUT");
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            Program.BuildWorld(); FakeEngine.Run(3f);
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(6f, 0.05f);
            int e0 = FakeEngine.Errors.Count;
            DesertDressing.Instance.BuildAll(); FakeEngine.Run(1.5f, 0.05f);
            T.Check(region + ": the dressing is built without errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(2)));
            if (FarmSite.Instance != null) FarmSite.Instance.SettleNow();
            var things = Collect(); var roads = Roads(); string tag = region == "najd" ? "Najd" : "Delta";
            if (!string.IsNullOrEmpty(outDir)) Dump(Path.Combine(outDir, "things_" + region + (FarmPlan.On ? "" : "_old") + ".json"), things, roads);
            Rules(tag, things, roads);
        }
    }

    // ------------------------------------------------------------------ what stands there
    static bool IsWild(string n) => Wild.Any(w => n.StartsWith(w));
    static bool Mobile(Transform t) => t.GetComponent<Rigidbody>() != null || t.GetComponent<Actor>() != null || t.GetComponent<Carriable>() != null || t.GetComponent<ParkedImplement>() != null || t.name == "PlayerCapsule";

    static List<Thing> Collect()
    {
        var list = new List<Thing>();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.parent == null)) Walk(t, list, 0);
        return list;
    }
    static void Walk(Transform t, List<Thing> list, int depth)
    {
        if (!t.gameObject.activeInHierarchy || t is RectTransform || t.GetComponent<Canvas>() != null) return;
        if (Containers.Contains(t.name) || (depth > 0 && t.name == "Collider" && false)) { for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), list, depth + 1); return; }
        Vector3 p = t.position; if (Mathf.Abs(p.x) > Core || Mathf.Abs(p.z) > Core) return;
        if (t.GetComponent<Camera>() != null || t.GetComponent<Light>() != null || t.GetComponent<AudioSource>() != null || t.GetComponent<ParticleSystem>() != null) return;
        var th = new Thing { name = t.name, t = t, yaw = t.eulerAngles.y, all = new Bounds(p, Vector3.zero) };
        th.kind = Mobile(t) ? "mobile" : IsWild(t.name) ? "wild" : t.name.Contains("Sign") || t.name.Contains("Board") || t.name.Contains("board") || t.name.StartsWith("Billboard") ? "sign" : "built";
        if (th.kind == "built" && t.parent != null && t.parent.name == "Desert Dressing" && !t.name.StartsWith("Farm Yard") && !t.name.StartsWith("Sell Point") && !t.name.StartsWith("Cooling")) th.kind = "wild";   /* trees of any kind the dressing plants */
        if (t.GetComponent<DeliveryZone>() != null) th.kind = "zone";
        foreach (var b in t.GetComponentsInChildren<BoxCollider>(false))
        {
            if (!b.enabled || b.isTrigger) continue; var bb = b.bounds; if (bb.size.x > 60f || bb.size.z > 60f || bb.size.y < 0.12f) continue;
            if (b.GetComponent<TMPro.TextMeshPro>() != null) continue;
            th.boxes.Add(bb);
        }
        // shapes without a collider still stand there (discs, slabs, poles)
        foreach (var r in t.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (r.GetComponent<BoxCollider>() != null && !r.GetComponent<BoxCollider>().isTrigger) continue;
            if (r.transform == t || InEmitted(r.transform, t)) continue; var s = r.transform.lossyScale; if (s.x > 60f || s.z > 60f) continue;
            string rn = r.gameObject.name; if (rn == "Pad" || rn == "Ring" || rn == "Inner" || rn.StartsWith("Beacon")) { float ry = r.transform.eulerAngles.y * Mathf.Deg2Rad, co = Mathf.Abs(Mathf.Cos(ry)), si = Mathf.Abs(Mathf.Sin(ry)); th.boxes.Add(new Bounds(r.transform.position, new Vector3(s.x * co + s.z * si, Mathf.Max(0.2f, s.y * 2f), s.x * si + s.z * co))); th.flatOnly = false; }   // turned like the thing: the silo pad lies across
        }
        if (th.boxes.Count == 0 && th.kind != "zone" && t.GetComponent<GreenhouseManager>() == null && t.GetComponent<WellController>() == null && t.GetComponent<FarmFieldObject>() == null) return;
        if (t.GetComponent<GreenhouseManager>() != null) { th.boxes.Clear(); th.boxes.Add(Oriented(p, 8f, 15f, 270f)); th.kind = "built"; }   // real size of the scene model
        if (t.GetComponent<WellController>() != null) { th.boxes.Clear(); th.boxes.Add(new Bounds(p + Vector3.up, new Vector3(2.6f, 2f, 2.6f))); }
        if (t.GetComponent<FarmFieldObject>() != null) { th.kind = "field"; }
        foreach (var b in th.boxes) th.all.Encapsulate(b);
        var ground = t.Find("OrchardGround"); if (ground != null) { var k = ground.lossyScale; th.all.Encapsulate(Oriented(ground.position, Mathf.Abs(k.x), Mathf.Abs(k.z), ground.eulerAngles.y)); }   // the orchard is its ground, not only the sign in front of it (the one thing of it with a collider)
        list.Add(th);
    }
    static bool InEmitted(Transform r, Transform root) { for (var x = r; x != null && x != root; x = x.parent) if (x.name == "Visual") return true; return false; }
    static Bounds Oriented(Vector3 p, float w, float d, float yaw) { bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 45f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 45f; return new Bounds(p + Vector3.up * 1.5f, turned ? new Vector3(d, 3f, w) : new Vector3(w, 3f, d)); }

    static List<Road> Roads()
    {
        var roads = new List<Road>();
        if (FarmPlan.On) foreach (var w in FarmPlan.Ways) for (int i = 0; i + 1 < w.pts.Length; i++) roads.Add(new Road { id = w.id, a = w.pts[i], b = w.pts[i + 1], width = w.width, drive = w.drive });
        else
        {
            var tr = DesertDressing.Instance.Track; for (int i = 0; i + 1 < tr.Count; i++) roads.Add(new Road { id = "track", a = Flat(tr[i]), b = Flat(tr[i + 1]), width = 3.5f, drive = true });
        }
        var L = OpenWorld.Instance != null ? OpenWorld.Instance.Layout : null;
        if (L != null) foreach (var r in L.Roads) { if (!r.inCore || (FarmPlan.On && r.name == "farm")) continue; for (int i = 0; i + 1 < r.path.Count; i++) roads.Add(new Road { id = "world_" + r.name, a = Flat(r.path[i]), b = Flat(r.path[i + 1]), width = r.width, drive = true }); }
        return roads;
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static float Dist(Vector3 p, Road r) { Vector3 ab = r.b - r.a; float t = Mathf.Clamp01(Vector3.Dot(Flat(p) - r.a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); return (Flat(p) - (r.a + ab * t)).magnitude; }
    /// <summary>Smallest flat distance from a box to the road's centre line (corners, edge mids and centre sampled).</summary>
    static float Dist(Bounds b, Road r)
    {
        float best = float.MaxValue;
        for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++) best = Mathf.Min(best, Dist(new Vector3(Mathf.Lerp(b.min.x, b.max.x, i / 4f), 0f, Mathf.Lerp(b.min.z, b.max.z, j / 4f)), r));
        // a long road can cross a big box between samples: also sample the road against the box
        float len = (r.b - r.a).magnitude; for (float s = 0f; s <= len; s += 1f) { Vector3 q = Vector3.Lerp(r.a, r.b, len < 0.01f ? 0f : s / len); if (q.x >= b.min.x && q.x <= b.max.x && q.z >= b.min.z && q.z <= b.max.z) return 0f; }
        return best;
    }
    static bool Overlap(Bounds a, Bounds b, float slack) => a.min.x < b.max.x - slack && b.min.x < a.max.x - slack && a.min.z < b.max.z - slack && b.min.z < a.max.z - slack && a.min.y < b.max.y - slack && b.min.y < a.max.y - slack;

    // ------------------------------------------------------------------ the rules
    static void Rules(string tag, List<Thing> things, List<Road> roads)
    {
        Func<List<string>, string> few = l => l.Count + ": " + string.Join(" | ", l.Distinct().Take(6));
        var fixedThings = things.Where(t => t.kind != "mobile").ToList();

        // 1. nothing but vehicles and gates on a road, lane or track
        var bad = new List<string>();
        foreach (var t in fixedThings) foreach (var r in roads.Where(r => r.drive)) { if (t.boxes.Any(b => Dist(b, r) < r.width * 0.5f - 0.05f)) { bad.Add($"{t.name} on {r.id}"); break; } }
        T.Check($"{tag}: nothing stands on a road, lane or track", bad.Count == 0, few(bad));

        // 2. nothing stands in something else
        bad = new List<string>();
        for (int i = 0; i < things.Count; i++) for (int j = i + 1; j < things.Count; j++)
        {
            Thing a = things[i], b = things[j]; if (a.kind == "zone" || b.kind == "zone" || a.kind == "field" || b.kind == "field") continue;
            if (a.t.GetComponent<Actor>() != null || b.t.GetComponent<Actor>() != null || a.t.GetComponent<Carriable>() != null || b.t.GetComponent<Carriable>() != null) continue;
            if (a.name == "PlayerCapsule" || b.name == "PlayerCapsule" || a.name.StartsWith("Vent Switch") || b.name.StartsWith("Vent Switch")) continue;   // the switch hangs on the greenhouse wall
            if (!Overlap(a.all, b.all, 0.08f)) continue;
            if (a.boxes.Any(x => b.boxes.Any(y => Overlap(x, y, 0.08f)))) bad.Add($"{a.name} x {b.name}");
        }
        T.Check($"{tag}: no two things overlap", bad.Count == 0, few(bad));

        // 3. every door reaches a path, every path a road
        bad = new List<string>();
        Func<Vector3, float> toWay = p => { float d = roads.Count == 0 ? 999f : roads.Min(r => Mathf.Max(0f, Dist(p, r) - r.width * 0.5f)); if (FarmPlan.On) foreach (var a in FarmPlan.Aprons) d = Mathf.Min(d, Mathf.Max(Mathf.Max(a.x0 - p.x, p.x - a.x1), Mathf.Max(a.z0 - p.z, p.z - a.z1), 0f)); return d; };
        foreach (var t in fixedThings.Where(t => t.kind == "built" || t.kind == "field" || t.kind == "zone"))
        {
            if (t.name == "Farm Site" || t.name.EndsWith(" plot") || t.name.StartsWith("Vent Switch")) continue; var b = t.all; float d = float.MaxValue;
            foreach (var q in new[] { b.center, new Vector3(b.min.x, 0, b.center.z), new Vector3(b.max.x, 0, b.center.z), new Vector3(b.center.x, 0, b.min.z), new Vector3(b.center.x, 0, b.max.z) }) d = Mathf.Min(d, toWay(q));
            if (d > 4.5f) bad.Add($"{t.name} {d:0} m from any path");
        }
        if (FarmYard.Instance != null) { Vector3 gate = FarmYard.Instance.transform.TransformPoint(new Vector3(0f, 0f, FarmYard.HalfDepth + 1f)); float d = toWay(gate); if (d > 2f) bad.Add($"home gate {d:0} m from a lane"); }
        // each way touches another way or made ground that leads to the farm road
        if (FarmPlan.On)
        {
            var reached = new HashSet<string> { "farm_road" }; bool grew = true;
            Func<FarmPlan.Way, FarmPlan.Way, bool> touch = (a, b) => a.pts.Any(p => b.pts.Zip(b.pts.Skip(1), (u, v) => Dist(p, new Road { a = u, b = v })).Min() < b.width * 0.5f + a.width * 0.5f + 0.3f);
            Func<FarmPlan.Way, FarmPlan.Apron, bool> onApron = (w, a) => w.pts.Any(p => p.x > a.x0 - 0.6f && p.x < a.x1 + 0.6f && p.z > a.z0 - 0.6f && p.z < a.z1 + 0.6f);
            while (grew)
            {
                grew = false;
                foreach (var w in FarmPlan.Ways) { if (reached.Contains(w.id)) continue; if (FarmPlan.Ways.Any(o => reached.Contains(o.id) && (touch(w, o) || touch(o, w))) || FarmPlan.Aprons.Any(a => reached.Contains("apron_" + a.id) && onApron(w, a))) { reached.Add(w.id); grew = true; } }
                foreach (var a in FarmPlan.Aprons) { if (reached.Contains("apron_" + a.id)) continue; if (FarmPlan.Aprons.Any(o => reached.Contains("apron_" + o.id) && a.x0 < o.x1 + 0.6f && o.x0 < a.x1 + 0.6f && a.z0 < o.z1 + 0.6f && o.z0 < a.z1 + 0.6f)) { reached.Add("apron_" + a.id); grew = true; continue; } if (FarmPlan.Ways.Any(w => reached.Contains(w.id) && (onApron(w, a) || w.pts.Zip(w.pts.Skip(1), (u, v) => new Road { a = u, b = v, width = w.width }).Any(r => Dist(new Bounds(new Vector3((a.x0 + a.x1) * 0.5f, 0, (a.z0 + a.z1) * 0.5f), new Vector3(a.x1 - a.x0, 1, a.z1 - a.z0)), r) < r.width * 0.5f + 0.4f)))) { reached.Add("apron_" + a.id); grew = true; } }
            }
            foreach (var w in FarmPlan.Ways) if (!reached.Contains(w.id)) bad.Add("way " + w.id + " leads nowhere");
            foreach (var a in FarmPlan.Aprons) if (!reached.Contains("apron_" + a.id)) bad.Add("apron " + a.id + " has no way to it");
        }
        T.Check($"{tag}: every door reaches a path and every path the farm road", bad.Count == 0, few(bad));

        // 4. fences are closed or end at something
        bad = new List<string>();
        var ends = new List<(Vector3 p, string who)>();
        foreach (var t in things) foreach (var c in t.t.GetComponentsInChildren<BoxCollider>(false))
        {
            if (!(c.name.Contains("Fence") || c.name.Contains("Rail"))) continue; var b = c.bounds; bool alongX = b.size.x > b.size.z;
            ends.Add((new Vector3(alongX ? b.min.x : b.center.x, 0, alongX ? b.center.z : b.min.z), t.name)); ends.Add((new Vector3(alongX ? b.max.x : b.center.x, 0, alongX ? b.center.z : b.max.z), t.name));
        }
        int loose = SceneLoose(out int soils);
        if (!FarmPlan.On && loose > 0) bad.Add($"{loose} loose fence runs and {soils} soil strips of the prototype scene still shown");
        for (int i = 0; i < ends.Count; i++)
        {
            bool tied = false;
            for (int j = 0; j < ends.Count && !tied; j++) if (j != i && (ends[j].p - ends[i].p).magnitude < 4.2f && (j / 2 != i / 2)) tied = true;
            if (!tied) foreach (var t in fixedThings) { if (t.name == ends[i].who && t.boxes.Count < 4) continue; foreach (var b in t.boxes) { if (b.size.x < 0.3f && b.size.z > 3f || b.size.z < 0.3f && b.size.x > 3f) continue; Vector3 q = ends[i].p; float dx = Mathf.Max(b.min.x - q.x, q.x - b.max.x, 0f), dz = Mathf.Max(b.min.z - q.z, q.z - b.max.z, 0f); if (dx * dx + dz * dz < 1.5f * 1.5f) { tied = true; break; } } if (tied) break; }
            if (!tied) bad.Add($"{ends[i].who} ends in the open at {ends[i].p.x:0},{ends[i].p.z:0}");
        }
        T.Check($"{tag}: fences are closed or end at something", bad.Count == 0, few(bad));

        // 5. nothing floats or is sunk by more than 5 cm
        bad = new List<string>();
        foreach (var t in fixedThings.Where(t => t.kind == "built" || t.kind == "sign"))
        {
            if (t.boxes.Count == 0 || t.t.GetComponent<GreenhouseManager>() != null || t.t.GetComponent<WellController>() != null) continue;
            float ground = Build.GroundY(t.t.position), low = t.boxes.Min(b => b.min.y);
            if (low - ground > 0.05f || t.t.position.y - ground < -0.05f - 0.75f) bad.Add($"{t.name} {(low - ground) * 100f:0} cm off the ground");
        }
        T.Check($"{tag}: nothing floats or is sunk more than 5 cm", bad.Count == 0, few(bad));

        // 6. built things are square to their street or plot
        bad = new List<string>();
        foreach (var t in fixedThings.Where(t => t.kind == "built" || t.kind == "sign" || t.kind == "field"))
        {
            if (roads.Count == 0 || t.name == "Farm Site") continue; var near = roads.OrderBy(r => Dist(t.t.position, r)).First(); if (Dist(t.t.position, near) > 60f) continue;
            Vector3 d = near.b - near.a; float ry = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, off = Mathf.Abs(Mathf.DeltaAngle(0f, Mathf.Repeat(t.yaw - ry + 45f, 90f) - 45f));
            if (off > 4f) bad.Add($"{t.name} {off:0} deg off {near.id}");
        }
        T.Check($"{tag}: built things are square to their street or plot", bad.Count == 0, few(bad));

        // 7. 4 m to drive and 1.2 m to walk stay free
        bad = new List<string>();
        foreach (var r in roads)
        {
            float need = r.drive ? 2f : 0.6f;
            foreach (var t in fixedThings) if (t.boxes.Any(b => Dist(b, r) < need - 0.02f)) bad.Add($"{t.name} narrows {r.id}");
        }
        T.Check($"{tag}: 4 m driving and 1.2 m walking width stay free", bad.Count == 0, few(bad));

        // 8. places to use are built things (painted bay, post, apron), not glowing discs or beams
        bad = new List<string>();
        foreach (var z in UnityEngine.Object.FindObjectsByType<DeliveryZone>(FindObjectsSortMode.None)) foreach (var r in z.GetComponentsInChildren<MeshRenderer>(false)) if (r.gameObject.name == "Ring" || r.gameObject.name.StartsWith("Beacon") || r.gameObject.name == "Pad") { bad.Add(z.name + " " + r.name); break; }
        T.Check($"{tag}: use zones are painted bays with a sign post, no discs or beams", bad.Count == 0, few(bad));

        // 9. the player and the vehicles start in free places, off the carriageway
        bad = new List<string>();
        foreach (var t in things.Where(t => t.name == "PlayerCapsule" || t.t.GetComponent<Rigidbody>() != null || t.t.GetComponent<ParkedImplement>() != null))
        {
            Vector3 p = t.t.position; var box = t.boxes.Count > 0 ? t.all : new Bounds(p + Vector3.up, new Vector3(1f, 2f, 1f));
            foreach (var o in fixedThings) if (o.t != t.t && o.boxes.Any(b => Overlap(b, box, 0.05f))) { bad.Add($"{t.name} inside {o.name}"); break; }
            if (roads.Any(r => r.drive && Dist(p, r) < r.width * 0.5f)) bad.Add($"{t.name} starts on the road");
        }
        var park = UnityEngine.Object.FindObjectsByType<ParkedImplement>(FindObjectsSortMode.None).Select(i => i.transform.position).ToList();
        for (int i = 0; i < park.Count; i++) for (int j = i + 1; j < park.Count; j++) if (Flat(park[i] - park[j]).magnitude < 3.4f) bad.Add("two implements in one bay");
        T.Check($"{tag}: player, vehicles and implements start in free places", bad.Count == 0, few(bad));

        if (FarmPlan.On)
        {
            // the plan itself: the yard keeps a turning circle for tractor and trailer, greenhouses are parallel with a lane between
            var gh = UnityEngine.Object.FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None);
            T.Check($"{tag}: greenhouses stand parallel, 6 to 12 m apart, beside the yard", gh.Length == 2 && Mathf.Abs(Mathf.DeltaAngle(gh[0].transform.eulerAngles.y, gh[1].transform.eulerAngles.y)) < 1f && Mathf.Abs(gh[0].transform.position.x - gh[1].transform.position.x) < 0.5f && Mathf.Abs(Mathf.Abs(gh[0].transform.position.z - gh[1].transform.position.z) - 8f - 8f) < 4f);
            Vector3 centre = new Vector3(3f, 0f, 31f); float free = fixedThings.Where(t => t.kind != "zone").SelectMany(t => t.boxes).Select(b => Mathf.Sqrt(Mathf.Pow(Mathf.Max(b.min.x - centre.x, centre.x - b.max.x, 0f), 2f) + Mathf.Pow(Mathf.Max(b.min.z - centre.z, centre.z - b.max.z, 0f), 2f))).DefaultIfEmpty(99f).Min();
            T.Check($"{tag}: the yard keeps a 12 m turning circle free", free >= 12f, free.ToString("0.0"));
            var fl = FarmPlan.Slots.First(s => s.id == "fields"); var turn = FarmPlan.Slots.Where(s => s.id != "fields" && Mathf.Abs(s.x - fl.x) < fl.w * 0.5f + 3f && Mathf.Abs(s.z - fl.z) > fl.d * 0.5f && Mathf.Abs(s.z - fl.z) < fl.d * 0.5f + 10f).Select(s => s.id).ToList();
            T.Check($"{tag}: tractors can turn at both ends of the fields (10 m, nothing stands there)", turn.Count == 0, string.Join(", ", turn));
            var well = UnityEngine.Object.FindAnyObjectByType<WellController>(); T.Check($"{tag}: the well stands on its apron, off every road, by greenhouse 1", well != null && FarmPlan.OnApron(well.transform.position, 0f) && !FarmPlan.OnWay(well.transform.position, 1.3f, true) && gh.Any(g => (g.transform.position - well.transform.position).magnitude < 16f));
            T.Check($"{tag}: market at the lay-by outside the gate, 40 m or more from the loading bay", DeliveryZone.Market != null && DeliveryZone.Market.transform.position.z > FarmPlan.GateZ + 6f && (DeliveryZone.Market.transform.position - DeliveryZone.LoadingBay.transform.position).magnitude > 40f);
            T.Check($"{tag}: the site was built (walls, sheds, posts)", FarmSite.Instance != null && FarmSite.Instance.Built > 30, "" + (FarmSite.Instance != null ? FarmSite.Instance.Built : -1));
        }
    }

    // The prototype scene's own loose fence runs and soil strips (not in this fake world): counted from the scene file.
    static int SceneLoose(out int soils)
    {
        soils = 0; string path = Path.Combine(FakeEngine.ResourcesRoot, "..", "Scenes", "Blak_Pulse_Main.unity"); if (!File.Exists(path)) return 0;
        int fences = 0; foreach (var line in File.ReadLines(path)) { string l = line.Trim(); if (!l.StartsWith("m_Name: ")) continue; string n = l.Substring(8); if (n == "Fence" || (n.StartsWith("Fence") && n.Length == 6 && char.IsDigit(n[5]))) fences++; else if (n.StartsWith("Soil") && n != "Soils") soils++; }
        return fences;
    }

    static void Dump(string path, List<Thing> things, List<Road> roads)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture; var sb = new System.Text.StringBuilder("{\"things\":[");
        bool first = true;
        foreach (var t in things)
        {
            if (!first) sb.Append(","); first = false;
            sb.Append("{\"n\":\"" + t.name.Replace("\"", "'").Replace("\\", "/") + "\",\"k\":\"" + t.kind + "\",\"x\":" + t.t.position.x.ToString("0.00", inv) + ",\"z\":" + t.t.position.z.ToString("0.00", inv) + ",\"yaw\":" + t.yaw.ToString("0", inv) + ",\"b\":[");
            sb.Append(string.Join(",", t.boxes.Select(b => "[" + b.min.x.ToString("0.00", inv) + "," + b.min.z.ToString("0.00", inv) + "," + b.max.x.ToString("0.00", inv) + "," + b.max.z.ToString("0.00", inv) + "]")));
            sb.Append("]}");
        }
        sb.Append("],\"roads\":[" + string.Join(",", roads.Select(r => "{\"id\":\"" + r.id + "\",\"a\":[" + r.a.x.ToString("0.0", inv) + "," + r.a.z.ToString("0.0", inv) + "],\"b\":[" + r.b.x.ToString("0.0", inv) + "," + r.b.z.ToString("0.0", inv) + "],\"w\":" + r.width.ToString("0.0", inv) + ",\"d\":" + (r.drive ? "1" : "0") + "}")) + "]");
        if (FarmPlan.On)
        {
            sb.Append(",\"aprons\":[" + string.Join(",", FarmPlan.Aprons.Select(a => "{\"id\":\"" + a.id + "\",\"r\":[" + a.x0.ToString("0.0", inv) + "," + a.z0.ToString("0.0", inv) + "," + a.x1.ToString("0.0", inv) + "," + a.z1.ToString("0.0", inv) + "],\"s\":\"" + a.surface + "\"}")) + "]");
            sb.Append(",\"slots\":[" + string.Join(",", FarmPlan.Slots.Select(s => "{\"id\":\"" + s.id + "\",\"x\":" + s.x.ToString("0.0", inv) + ",\"z\":" + s.z.ToString("0.0", inv) + ",\"yaw\":" + s.yaw.ToString("0", inv) + ",\"w\":" + s.w.ToString("0.0", inv) + ",\"d\":" + s.d.ToString("0.0", inv) + ",\"k\":\"" + s.kind + "\"}")) + "]");
        }
        sb.Append("}"); File.WriteAllText(path, sb.ToString());
    }
}
