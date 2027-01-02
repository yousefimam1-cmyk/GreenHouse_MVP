// The 4 x 4 km map: both regions' roads, places, ground, water, streaming, traffic, people, arrival events, old positions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

static class WorldMapTests
{
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static readonly string Out = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MAZRAA_WORLD_OUT")) ? null : Environment.GetEnvironmentVariable("MAZRAA_WORLD_OUT");

    public static void Run()
    {
        Console.WriteLine("World 4 x 4 km: places, roads, water, streaming, traffic, people");
        if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        int e0 = FakeEngine.Errors.Count;
        foreach (var region in new[] { "najd", "nile_delta" }) Region(region);
        GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal);
        FakeEngine.Run(0.5f);
        T.Check("4 km: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(4)));
    }

    // fuel: no road point far from a pump, every station level, clear and able to fill a truck with a trailer
    static void Fuel(OpenWorld w, string N)
    {
        var L = w.Layout; var S = w.Shape; var spots = FuelGuide.Spots();
        var map = new FuelStations.Map(L, spots.Select(s => s.pos).ToList());
        var old = new FuelStations.Map(L, new[] { spots[0].pos, spots[spots.Count - 1].pos }.ToList());
        float worst = 0f, before = 0f; string at = "";
        foreach (int r in Enumerable.Range(0, L.Roads.Count).Where(r => !L.Roads[r].ferry))
            for (int i = 0; i < L.Roads[r].path.Count; i++)
            {
                map.On(r, i, out float d); if (d > worst) { worst = d; at = L.Roads[r].name + " " + (L.Roads[r].path[i] - L.Center); }
                old.On(r, i, out float o); before = Math.Max(before, o);
            }
        T.Check($"{N}: no road point more than 1.2 km by road from fuel", worst <= 1200f, $"worst {worst:F0} m (before {before:F0} m) {at}, {L.Fuels.Count} new stations");
        foreach (var p in L.Pois.Where(p => p.kind == PoiKind.Town || p.kind == PoiKind.OldVillage || p.kind == PoiKind.Ezba || p.id == "village"))
        { map.Nearest(p.pos, out float d); T.Check($"{N}: fuel in or near {p.id}", d <= 800f, d + " m"); }
        var bad = new List<string>();
        foreach (var f in L.Fuels)
        {
            var road = L.Roads[f.road]; Vector3 fwd = Quaternion.Euler(0f, f.yaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, fwd);
            float level = 0f; for (int a = -12; a <= 12; a += 6) for (int b = 0; b <= 12; b += 6) level = Math.Max(level, Math.Abs(w.TerrainY(f.pos + side * a + fwd * b) - w.BaseY - f.pos.y));
            if (level > 0.6f) bad.Add($"{f.id} not level {level:F1}");
            if (Flat(road.path[f.idx] - f.pos).magnitude - road.width * 0.5f > FuelStations.FromKerb + 1f) bad.Add(f.id + " far from its road");
            foreach (var o in L.Roads) for (int k = 0; k + 1 < o.path.Count; k++) if (WorldShape.Seg(Flat(f.pos), Flat(o.path[k]), Flat(o.path[k + 1]), out _) < o.width * 0.5f + 12f) { bad.Add(f.id + " road through it " + o.name); k = o.path.Count; }
            if (L.InCore(f.pos, 25f) || !L.InWorld(f.pos, 25f)) bad.Add(f.id + " in the farm or off the map");
            foreach (var p in L.Pois) if (Flat(p.pos - f.pos).magnitude < p.radius + FuelStations.PadRadius) bad.Add(f.id + " on " + p.id);
        }
        var cut = L.Fuels.Where(f => { var one = new FuelStations.Map(L, new[] { f.pos }.ToList()); one.Nearest(L.Pois[L.FarmPoi].pos, out float d); return !(d < 12000f); }).Select(f => f.id).ToList();
        T.Check($"{N}: every station is reached by road from the farm", L.Fuels.Count >= 8 && cut.Count == 0, string.Join(",", cut));
        T.Check($"{N}: stations are level, beside a road, clear of roads, places and the farm", bad.Count == 0, string.Join(" | ", bad.Distinct().Take(8)));
        // the way along the front is free of anything solid, and a stopped truck there is filled and charged
        var solids = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(c => !c.isTrigger && c.GetComponentInParent<Vehicle>() == null).ToList();
        var blocked = new List<string>(); var dry = new List<string>();
        var truck = FarmTruck.Instance; truck.Interact();
        foreach (var f in L.Fuels)
        {
            Quaternion q = Quaternion.Euler(0f, f.yaw, 0f); Vector3 world = new Vector3(f.pos.x, w.BaseY + f.pos.y, f.pos.z);
            for (float x = -17f; x <= 17f; x += 1f) foreach (float z in new[] { 7f, 9f, 11f })
            {
                var pt = world + q * new Vector3(x, 1.2f, z);
                var hit = solids.Find(c => c.bounds.Contains(pt));
                if (hit != null) { blocked.Add($"{f.id} {hit.transform.parent?.name}/{hit.name} at {x},{z}"); x = 99f; break; }
            }
            truck.RescueTo(world + q * new Vector3(0f, 0.2f, 8f), f.yaw + 90f); T.SetProp(truck, "Speed", 0f);
            EconomyManager.Instance.AddMoney(2000); int money = EconomyManager.Instance.Money;
            T.SetProp(truck, "Fuel", truck.fuelCapacity * 0.1f); FakeEngine.Run(2.5f);
            if (truck.Fuel < truck.fuelCapacity * 0.9f || EconomyManager.Instance.Money >= money) dry.Add($"{f.id} {truck.Fuel} at {Flat(truck.transform.position - f.pos).magnitude:F0} m");
        }
        truck.Exit();
        T.Check($"{N}: the way through each forecourt is free", blocked.Count == 0, string.Join(" | ", blocked.Take(6)));
        T.Check($"{N}: every new station fills a truck and takes the money", dry.Count == 0, string.Join(" | ", dry.Take(6)));
    }

    static void Region(string region)
    {
        GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal);
        FakeEngine.Run(0.5f);
        var w = OpenWorld.Instance; bool delta = region == "nile_delta"; string N = delta ? "Delta" : "Najd";
        var watch = System.Diagnostics.Stopwatch.StartNew(); w.BuildWorld(); long buildMs = watch.ElapsedMilliseconds;
        var L = w.Layout; var S = w.Shape;
        T.Check($"{N}: 4 x 4 km", L.Half >= 2000f && w.Tiles.Count == 24, L.Half + " built in " + buildMs + " ms");
        if (Out != null) Dump(w, region);
        Fuel(w, N);

        // old places where they were on the 2.4 km map
        var moved = WorldLayout.PoiDefs(region).Where(d => d.kind != PoiKind.Town && Math.Abs(d.fx) < 0.7f && Math.Abs(d.fz) < 0.7f && Flat(L.Poi(d.id).pos - L.Center - new Vector3(d.fx * L.Legacy, 0f, d.fz * L.Legacy)).magnitude > 1f).Select(d => d.id).ToList();
        T.Check($"{N}: the first map's places kept their metres", moved.Count == 0 && L.Legacy < 1300f, string.Join(",", moved) + " legacy " + L.Legacy);
        var plan = WorldPlan.Places(delta);
        T.Check($"{N}: ten new places at the design's metres, names in both languages", plan.Length == 10 && plan.All(d => L.Poi(d.id) != null && Flat(L.Poi(d.id).pos - L.Center - new Vector3(d.x, 0f, d.z)).magnitude < 0.5f && Loc.HasTranslation(d.nameEn)));

        // roads
        var reach = L.Reachable(); int farm = L.Pois[L.FarmPoi].node;
        var far = L.Pois.Where(p => !reach.Contains(p.node) || L.RoadDistance(farm, p.node) > 9000f).Select(p => p.id).ToList();
        T.Check($"{N}: every place reachable by road (the island by ferry)", far.Count == 0, string.Join(",", far));
        var steep = new List<string>(); var odd = new List<string>(); float worst = 0f;
        foreach (var r in L.Roads.Where(r => !r.inCore && !r.ferry))
        {
            for (int i = 1; i < r.path.Count; i++) { float d = Flat(r.path[i] - r.path[i - 1]).magnitude; if (d < 1f) continue; float g = Math.Abs(r.profile[i] - r.profile[i - 1]) / d; worst = Math.Max(worst, g); if (g > 0.16f) steep.Add($"{r.name} {g:F2} at {r.path[i] - L.Center}"); if (d > 22f) odd.Add($"{r.name} gap {d:F0}"); }
            if (Flat(r.path[0] - L.Nodes[r.a].pos).magnitude > 1f && L.Nodes[r.a].poi < 0) odd.Add(r.name + " start off its junction"); if (Flat(r.path[r.path.Count - 1] - L.Nodes[r.b].pos).magnitude > 1f && L.Nodes[r.b].poi < 0) odd.Add(r.name + " end off its junction");
        }
        T.Check($"{N}: no road steeper than 16%", steep.Count == 0, "worst " + worst + " " + string.Join(" | ", steep.Take(5)));
        T.Check($"{N}: roads are whole and start / end on their junctions", odd.Count == 0, string.Join(" | ", odd.Distinct().Take(6)));
        // the drawn ground carries the road (terrain sample along the middle and both edges)
        float lump = 0f; string lumpAt = "";
        foreach (var r in L.Roads.Where(r => !r.inCore && !r.ferry)) for (int i = 2; i + 2 < r.path.Count; i += 2)
            {
                Vector3 d = Flat(r.path[i + 1] - r.path[i - 1]).normalized, side = Vector3.Cross(Vector3.up, d) * r.width * 0.5f;
                foreach (var q in new[] { r.path[i], r.path[i] + side, r.path[i] - side }) { float e = Math.Abs(w.TerrainY(q) - w.BaseY - r.profile[i]); if (e > lump && L.Nodes.All(n => Flat(n.pos - q).magnitude > 30f)) { lump = e; lumpAt = r.name + " " + (q - L.Center); } }
            }
        if (lump >= 0.6f) foreach (var r in L.Roads.Where(r => lumpAt.StartsWith(r.name + " ") && r.name.StartsWith("poi:"))) { var y = L.Poi(r.name.Substring(4)); Console.WriteLine("    " + r.name + " yard " + y.pos.y + " r " + y.radius + ": " + string.Join(" ", r.path.Select((q, i) => $"{Flat(q - y.pos).magnitude:F0}m:{r.profile[i]:F1}/{w.TerrainY(q) - w.BaseY:F1}"))); }
        T.Check($"{N}: the ground is flat under every road (within 0.6 m of its profile)", lump < 0.6f, lump + " " + lumpAt);
        var through = L.Roads.Where(r => !r.inCore && !r.ferry && !r.name.StartsWith("poi:")).SelectMany(r => r.path.Select(q => new { r, q })).SelectMany(x => L.Pois.Where(p => p.kind != PoiKind.Farm && Flat(p.pos - x.q).magnitude < p.radius + x.r.width * 0.5f).Select(p => x.r.name + " through " + p.id)).Distinct().ToList();
        T.Check($"{N}: no through road runs over a place", through.Count == 0, string.Join(", ", through));
        var clash = new List<string>();
        for (int i = 0; i < L.Pois.Count; i++) for (int j = i + 1; j < L.Pois.Count; j++) if (Flat(L.Pois[i].pos - L.Pois[j].pos).magnitude < L.Pois[i].radius + L.Pois[j].radius) clash.Add(L.Pois[i].id + "/" + L.Pois[j].id);
        T.Check($"{N}: places do not overlap", clash.Count == 0, string.Join(",", clash));
        T.Check($"{N}: every asphalt or dirt road has a signpost with places in both languages", w.Signs >= 12 && Enumerable.Range(0, L.Nodes.Count).Where(i => L.Nodes[i].sign).SelectMany(i => w.SignLines(i)).Select(t => t.poi.id).Distinct().Count(id => plan.Any(d => d.id == id)) >= 9, w.Signs + "");

        // water only in its channels
        int wet = 0, land = 0; string wetAt = "";
        for (float x = -1900f; x < 1900f; x += 38f) for (float z = -1900f; z < 1900f; z += 38f) { var p = L.Center + new Vector3(x, 0f, z); if (L.InCore(p)) continue; land++; if (w.WaterDepth(p) > 0.02f && S.CanalDistance(p.x, p.z) > 14f && !S.Pools.Any(q => Flat(p - q.c).magnitude < q.r + 6f) && Flat(p - S.Pond).magnitude > S.PondRadius + 6f) { wet++; wetAt = (p - L.Center).ToString(); } }
        T.Check($"{N}: water lies only in rivers, canals, pools and the lagoon", wet == 0 && w.Water.Count >= (delta ? 7 : 2), wet + " " + wetAt + " sheets " + w.Water.Count);
        var drowned = L.Pois.Where(p => p.kind != PoiKind.Farm && (w.WaterDepth(p.pos) > 0.01f || w.WaterDepth(p.arrival) > 0.01f)).Select(p => p.id).ToList();
        foreach (var r in L.Roads.Where(r => !r.inCore && !r.ferry)) if (r.path.Any(q => w.WaterDepth(q) > 0.05f)) drowned.Add("road " + r.name);
        T.Check($"{N}: places, arrivals and roads are dry", drowned.Count == 0, string.Join(",", drowned.Distinct()));
        if (delta) T.Check("Delta: the river is 1 to 2 m deep and as wide as designed", w.WaterDepth(L.Center + new Vector3(-1650f, 0f, 500f)) > 0.9f && w.WaterDepth(L.Center + new Vector3(-1590f, 0f, 500f)) > 0.5f && w.WaterDepth(L.Center + new Vector3(-1500f, 0f, 500f)) == 0f, w.WaterDepth(L.Center + new Vector3(-1650f, 0f, 500f)) + "");
        else T.Check("Najd: the cliff, the tower and the dunes stand up", S.Final(L.Center.x - 1700f, L.Center.z + 800f) > 45f && L.Poi("marqab").pos.y >= 69f && Enumerable.Range(0, 60).Max(i => S.Raw(L.Center.x - 1300f + i * 12f, L.Center.z - 1400f)) > 18f);

        // places are built, cheap enough, with things to do and people
        var tri = w.PlaceTriangles; T.Check($"{N}: every place has a mesh inside its triangle budget (60k)", L.Pois.Where(p => WorldPlaces.Makes(p.kind)).All(p => tri[p.id] > 100 && tri[p.id] < 60000), string.Join(" ", tri.Select(k => k.Key + ":" + k.Value)));
        T.Check($"{N}: every new place has something to do and somebody there", plan.All(d => PlaceActions.All.Any(a => a.place == d.id) && OpenWorld.Peopled.Contains(d.id)));
        T.Check($"{N}: every older place has something to do too", w.Layout.Pois.All(q => q.kind == PoiKind.Farm || q.kind == PoiKind.Land || w.Actions.Any(a => a.Def.place == q.id)), string.Join(",", w.Layout.Pois.Where(q => q.kind != PoiKind.Farm && q.kind != PoiKind.Land && !w.Actions.Any(a => a.Def.place == q.id)).Select(q => q.id)));
        T.Check($"{N}: every activity speaks Arabic", PlaceActions.All.All(a => Loc.HasTranslation(a.en) && a.replyAr.Any(c => c >= 0x600)), string.Join(",", PlaceActions.All.Where(a => !Loc.HasTranslation(a.en)).Select(a => a.en)));
        var goods = PlaceActions.All.Where(a => a.good != null && (a.what == PlaceAction.Do.Buy || a.what == PlaceAction.Do.Sell)).SelectMany(a => a.good.Split(',').Select(g => new { a, g })).Where(x => EconomyManager.Instance.Good(x.g) == null).Select(x => x.a.place + ":" + x.g).ToList();
        T.Check($"{N}: goods of the activities exist", goods.Count == 0, string.Join(",", goods));
        // activity spots stand on free ground, not inside a wall
        var inWall = new List<string>();
        foreach (var a in w.Actions) { var visual = w.Places[a.Def.place].Find("Visual"); Vector3 l = visual.InverseTransformPoint(a.transform.position + Vector3.up); foreach (var b in visual.GetComponentsInChildren<BoxCollider>(true)) { if (b.size.x * b.size.z < 5f) continue; /* a counter, a wheel, a block: used from beside it (SolidTests walks there) */ Vector3 q = b.transform == visual ? l : b.transform.InverseTransformPoint(a.transform.position + Vector3.up); Vector3 e = q - b.center; if (Math.Abs(e.x) < b.size.x * 0.5f + 0.35f && Math.Abs(e.y) < b.size.y * 0.5f && Math.Abs(e.z) < b.size.z * 0.5f + 0.35f) inWall.Add(a.Def.place + "/" + a.Def.action); } }
        T.Check($"{N}: activity spots are not inside walls", inWall.Count == 0, string.Join(", ", inWall.Distinct()));
        // the arrival spot and the way in are free
        var blocked = new List<string>();
        foreach (var p in L.Pois.Where(p => WorldPlaces.Makes(p.kind)))
        {
            var visual = w.Places[p.id].Find("Visual"); var boxes = visual.GetComponentsInChildren<BoxCollider>(true);
            for (float t = 0f; t <= 1f; t += 0.1f) { Vector3 at = Vector3.Lerp(p.arrival, p.gate, t); at.y = visual.position.y + 1f; foreach (var b in boxes) { Vector3 q = b.transform.InverseTransformPoint(at) - b.center; if (Math.Abs(q.x) < b.size.x * 0.5f + 1.1f && Math.Abs(q.y) < b.size.y * 0.5f && Math.Abs(q.z) < b.size.z * 0.5f + 1.1f) { blocked.Add(p.id); break; } } }
        }
        T.Check($"{N}: the way from the road into every place is open for a vehicle", blocked.Count == 0, string.Join(",", blocked.Distinct()));

        Arrivals(w, N, plan); Stream(w, N); Traffic(w, N); People(w, N); if (delta) Train(w);
    }

    static void Arrivals(OpenWorld w, string N, PlaceDef[] plan)
    {
        var L = w.Layout; var player = GameObject.FindGameObjectWithTag("Player").transform; Vector3 home = player.position; var got = new List<string>(); var used = new List<string>(); var secrets = new List<string>();
        Action<string> on = id => got.Add(id); Action<string, string> use = (p, a) => used.Add(p + "/" + a); Action<string> sec = id => secrets.Add(id);
        WorldEvents.PlaceReached += on; WorldEvents.PlaceUsed += use; WorldEvents.SecretFound += sec;
        T.Check($"{N}: a new place can not be fast-travelled to before a visit", !w.Seen(L.Poi(plan[0].id)) && WorldMap.Instance.FastTravelBlock(L.Poi(plan[0].id)) != null);
        foreach (var d in plan) { player.position = w.OnGround(L.Poi(d.id).pos, 1f); FakeEngine.Run(0.4f); }
        player.position = w.OnGround(L.Poi(plan[0].id).pos, 1f); FakeEngine.Run(0.6f);
        T.Check($"{N}: PlaceReached fires on arrival, and again after having been away", plan.All(d => got.Contains(d.id)) && got.Count(x => x == plan[0].id) == 2, string.Join(",", got));
        T.Check($"{N}: a visit unlocks fast travel", plan.All(d => w.Seen(L.Poi(d.id))));
        EconomyManager.Instance.AddMoney(50000); int ok = 0, tried = 0; string bad = "";
        foreach (var a in w.Actions.Where(a => a.Offered && a.Def.what != PlaceAction.Do.Sell && a.Def.what != PlaceAction.Do.Rest && !(a.Def.good == "island" || a.Def.good == "ferry"))) { if (!PlaceActionSpot.OpenAt(a.Def, TownLife.Hour)) continue; tried++; int n = used.Count; string s = a.Use(); if (used.Count == n + 1 && s.Length > 0) ok++; else bad += a.Def.action + ":" + s + " "; }
        T.Check($"{N}: activities answer and raise PlaceUsed", tried >= 8 && ok == tried, ok + "/" + tried + " " + bad);
        foreach (var s in WorldPlan.Secrets(L.Delta)) { player.position = w.OnGround(w.SpotPos(s), 1f); FakeEngine.Run(0.4f); FakeEngine.Run(0.4f); }
        T.Check($"{N}: five secrets, each found once", secrets.Count == 5 && secrets.Distinct().Count() == 5, string.Join(",", secrets));
        WorldEvents.PlaceReached -= on; WorldEvents.PlaceUsed -= use; WorldEvents.SecretFound -= sec;
        player.position = home; FakeEngine.Run(0.3f);
    }

    static void Stream(OpenWorld w, string N)
    {
        var player = GameObject.FindGameObjectWithTag("Player").transform; Vector3 home = player.position; var L = w.Layout; int most = 0; float worst = 0f;
        foreach (var p in L.Pois.Where(p => p.kind != PoiKind.Farm).Take(12)) { w.StreamNow(p.pos); most = Math.Max(most, w.ChunksReady); }
        T.Check($"{N}: only the surroundings are built (streamed chunks)", w.ChunkCount > 60 && most < w.ChunkCount * 0.5f, most + " of " + w.ChunkCount);
        var gc = GroundCover.Instance; T.Check($"{N}: crops, tufts or stones grow around the player", gc != null && gc.Instances > 1500 && gc.ChunkCount < 200, gc?.Instances + " in " + gc?.ChunkCount);
        player.position = home; FakeEngine.Run(0.3f);
    }

    static void Traffic(OpenWorld w, string N)
    {
        // a day of traffic around the farm's junction and around the first new places: nobody overlaps, nobody stands for ever
        var L = w.Layout; int overlaps = 0, overlapRun = 0, worstRun = 0; float worstStuck = 0f; int passes = 0, hours = 0; var sim = new TrafficSim(L, 5); double ms = 0; long steps = 0; float maxStill = 0f; var still = new Dictionary<int, float>();
        int fr = L.Roads.FindIndex(r => r.name == "farmroad"); Vector3 junction = L.Nodes[L.Roads[fr].a].pos; var lastSide = new Dictionary<int, float>(); int quiet = 0, longestQuiet = 0; const float dt = 0.05f; string where = "";
        foreach (var centre in new[] { junction, L.Poi(L.Delta ? "bridge_cafe" : "date_factory").pos, L.Poi("town").arrival })
        {
            sim.Clear(); lastSide.Clear(); quiet = 0;
            for (int s = 0; s < 1200; s++)
            {
                if (s % 5 == 0) sim.Populate(centre, 14);
                bool passed = false;
                for (int k = 0; k < 20; k++)
                {
                    var t0 = System.Diagnostics.Stopwatch.GetTimestamp(); sim.Step(dt); ms += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; steps++;
                }
                foreach (var c in sim.Cars) { if (Flat(c.pos - centre).magnitude < 25f) passed = true; still.TryGetValue(c.id, out float st); st = c.speed < 0.05f ? st + 1f : 0f; still[c.id] = st; if (st > maxStill) { maxStill = st; where = L.Roads[c.road].name + " " + (c.pos - L.Center); if (st == 40f) Console.WriteLine("    waiting: " + sim.Why(c)); } }
                bool any = false; for (int i = 0; i < sim.Cars.Count; i++) for (int j = i + 1; j < sim.Cars.Count; j++) if (Flat(sim.Cars[i].pos - sim.Cars[j].pos).sqrMagnitude < 36f && TrafficSim.Overlap(sim.Cars[i], sim.Cars[j])) { any = true; if (overlaps++ < 4) Console.WriteLine("    overlap: " + sim.Why(sim.Cars[i]) + " / " + sim.Why(sim.Cars[j])); }
                overlapRun = any ? overlapRun + 1 : 0; worstRun = Math.Max(worstRun, overlapRun);
                if (centre == junction && s > 60) { if (passed) { passes++; quiet = 0; } else longestQuiet = Math.Max(longestQuiet, ++quiet); }
            }
        }
        T.Check($"{N}: traffic for an hour: no two cars ever overlap", overlaps == 0, overlaps + " seconds, longest " + worstRun);
        T.Check($"{N}: no car stands still for more than 45 s", maxStill <= 45f, maxStill + " s " + where);
        T.Check($"{N}: cars pass the farm junction by day (never 2 minutes without one)", longestQuiet <= 120, "longest gap " + longestQuiet + " s, seconds with a car " + passes);
        T.Check($"{N}: cars never vanish near the player", sim.DespawnedNear == 0 && sim.Spawned > 20, sim.Spawned + "");
        T.Check($"{N}: traffic logic under 0.6 ms a frame", ms / steps < 0.6, (ms / steps).ToString("F3") + " ms");
        // cut in: brake and horn at once
        sim.Clear(); for (int i = 0; i < 40 && sim.Cars.Count < 6; i++) sim.Populate(junction, 6); for (int i = 0; i < 100; i++) sim.Step(dt);
        var car = sim.Cars.Where(c => !c.Turning && c.speed > 5f).OrderByDescending(c => c.speed).FirstOrDefault();
        if (car != null) { Vector3 f = Quaternion.Euler(0f, car.yaw, 0f) * Vector3.forward; sim.Obstacles.Add((car.pos + f * (car.length * 0.5f + 2.5f + car.speed * 0.7f), 0.5f)); int h0 = sim.Honks; int frames = 0; while (sim.Honks == h0 && frames < 40) { sim.Step(1f / 60f); frames++; } for (int i = 0; i < 240; i++) sim.Step(1f / 60f); T.Check($"{N}: a car that is cut up sounds the horn within 0.3 s and stops short", frames <= 18 && car.speed < 0.1f && Vector3.Dot(sim.Obstacles[0].p - car.pos, f) > car.length * 0.5f, frames + " frames, speed " + car.speed); }
        else T.Check($"{N}: a car to cut up", false);
        // the player stands parked in the lane: they brake, honk, go round it; nobody waits for ever
        {
            var road = L.Roads.Where(r => !r.inCore && !r.ferry && r.asphalt && r.name != "farmroad" && r.path.Count > 10).OrderByDescending(r => r.path.Count).First(); var q = road.path; var jam = new TrafficSim(L, 7); int m = q.Count / 2;
            Vector3 d = (q[m + 1] - q[m]).normalized, p = q[m] + Vector3.Cross(Vector3.up, d) * Mathf.Max(1.15f, road.width * 0.25f);
            foreach (float o in new[] { -1.8f, 0f, 1.8f }) jam.Obstacles.Add((p + d * o, 1.3f));
            var held = new Dictionary<int, float>(); float longest = 0f; int touched = 0, went = 0; var gone = new HashSet<int>();
            for (int k = 0; k < 20 * 600; k++)
            {
                if (k % 5 == 0) jam.Populate(p, 14); jam.Step(dt);
                foreach (var c in jam.Cars)
                {
                    Vector3 e = Flat(c.pos - p); float along = Math.Abs(Vector3.Dot(e, d)), across = Math.Abs(Vector3.Dot(e, Vector3.Cross(Vector3.up, d)));
                    if (along < c.length * 0.5f + 2.4f && across < 1.6f) touched++;
                    if (c.dodge != 0f && along < 2f && gone.Add(c.id)) went++;
                    held.TryGetValue(c.id, out float h); h = c.speed < 0.05f && e.magnitude < 60f ? h + dt : 0f; held[c.id] = h; longest = Math.Max(longest, h);
                }
            }
            T.Check($"{N}: a parked player in the lane is honked at and driven round, never a permanent jam", jam.Honks > 0 && went > 0 && touched == 0 && longest < 45f, jam.Honks + " honks, " + went + " went round, " + touched + " touched, longest " + longest + " s");
        }
        // a tractor at 14 km/h on the road: they come up behind it, sound the horn and pass, without touching it or each other
        {
            var road = L.Roads.Where(r => !r.inCore && !r.ferry && r.asphalt && r.name != "farmroad" && r.path.Count > 10).OrderByDescending(r => r.path.Count).First(); var q = road.path; var slow = new TrafficSim(L, 3); float at = 60f, len = 0f; for (int i = 1; i < q.Count; i++) len += Flat(q[i] - q[i - 1]).magnitude;
            int hits = 0, crash = 0;
            for (int k = 0; k < 20 * 240; k++)
            {
                at += 4f * dt; if (at > len - 60f) break; float a = 0f; Vector3 p = q[0], d = Vector3.forward;
                for (int i = 1; i < q.Count; i++) { float m = Flat(q[i] - q[i - 1]).magnitude; if (a + m >= at) { d = (q[i] - q[i - 1]).normalized; p = Vector3.Lerp(q[i - 1], q[i], (at - a) / m) + Vector3.Cross(Vector3.up, d) * Mathf.Max(1.15f, road.width * 0.25f); break; } a += m; }
                slow.Obstacles.Clear(); slow.Movers.Clear(); slow.Movers.Add(new TrafficSim.Mover { p = p, dir = d, speed = 4f, length = 5.4f, r = 1.3f }); foreach (float o in new[] { -1.8f, 0f, 1.8f }) slow.Obstacles.Add((p + d * o, 1.3f));
                if (k % 5 == 0) slow.Populate(p, 14); slow.Step(dt);
                foreach (var c in slow.Cars) if (c.shift >= 1f) { Vector3 e = Flat(c.pos - p); if (Mathf.Abs(Vector3.Dot(e, d)) < 4.8f && Mathf.Abs(Vector3.Dot(e, Vector3.Cross(Vector3.up, d))) < 1.95f) hits++; }
                if (k % 4 == 0) for (int i = 0; i < slow.Cars.Count; i++) for (int j = i + 1; j < slow.Cars.Count; j++) if (Flat(slow.Cars[i].pos - slow.Cars[j].pos).sqrMagnitude < 36f && TrafficSim.Overlap(slow.Cars[i], slow.Cars[j])) crash++;
            }
            T.Check($"{N}: cars overtake a slow tractor with the horn, nobody is touched", slow.Overtakes > 0 && slow.Honks >= slow.Overtakes && hits == 0 && crash == 0, slow.Overtakes + " overtakes, " + hits + " touched, " + crash + " crashes");
        }
        T.Check($"{N}: fewer cars at night", TrafficSim.Density(3f) < 0.2f && TrafficSim.Density(8f) > 0.9f);
    }

    static void People(OpenWorld w, string N)
    {
        var sim = w.Town.sim; int reached0 = sim.People.Sum(c => c.reached); var byHour = new int[24]; const float dt = 0.25f; float hoursPerSecond = 24f / 1440f; sim.CatchUp(1, 6f); foreach (var c in sim.People) { c.reached = 0; c.missed = 0; } float still = 0f; var last = sim.People.Select(c => c.pos).ToArray(); var idle = new float[sim.People.Count]; double ms = 0; int steps = 0;
        for (int day = 1; day <= 10; day++) for (float t = 0f; t < 1440f; t += dt)
            {
                float h = (6f + t * hoursPerSecond) % 24f; int d = day + (t >= 1080f ? 1 : 0); var t0 = System.Diagnostics.Stopwatch.GetTimestamp(); sim.Step(dt, d, h); ms += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; steps++;
                for (int i = 0; i < idle.Length; i++) { var c = sim.People[i]; idle[i] = c.moving && (c.pos - last[i]).magnitude < 0.01f ? idle[i] + dt : 0f; last[i] = c.pos; still = Math.Max(still, idle[i]); }
                if (Math.Abs(h % 1f - 0.5f) < 0.003f) byHour[(int)h] = Math.Max(byHour[(int)h], sim.Outside);
            }
        int reached = sim.People.Sum(c => c.reached), missed = sim.People.Sum(c => c.missed);
        T.Check($"{N}: 10 days of town life: 95% of the day's stops reached in time", reached > 500 && reached >= (reached + missed) * 0.95f, reached + " reached, " + missed + " missed");
        T.Check($"{N}: nobody is ever stuck on the way", still < 1f, still + " s");
        T.Check($"{N}: 15 to 40 people out by day, 2 to 6 late at night", Enumerable.Range(8, 3).Concat(new[] { 17, 18 }).All(h => byHour[h] >= 15 && byHour[h] <= 40) && byHour[1] >= 2 && byHour[1] <= 6, string.Join(" ", byHour.Select((n, h) => h + ":" + n)));
        T.Check($"{N}: shops close at night and on Friday noon", !NpcSim.ShopsOpen(3, 2f) && NpcSim.ShopsOpen(3, 12f) && !NpcSim.ShopsOpen(5, 12f));
        T.Check($"{N}: people logic is cheap", ms / steps < 0.3, (ms / steps).ToString("F3") + " ms");
        var tw = w.Town.walkers[0]; T.Check($"{N}: everyone in the town is a citizen of the simulation", w.Town.walkers.Count == sim.People.Count && tw.citizen != null, w.Town.walkers.Count + "/" + sim.People.Count);
    }

    static void Train(OpenWorld w)
    {
        var t = w.Train; T.Check("Delta: a railway with a train", t != null); if (t == null) return;
        t.Depart(1); FakeEngine.Run(20f, 0.1f); T.Check("Delta: the train runs", t.Running && t.Speed > 10f, t.Speed + "");
        float s0 = 0f; bool halted = false; for (int i = 0; i < 4000 && t.Running; i++) { FakeEngine.Tick(0.1f); s0 += 0.1f; if (t.Speed < 0.01f) halted = true; }
        T.Check("Delta: it stops at the halt and leaves the map again", halted && !t.Running && t.Passes == 1, s0 + " s, nose " + t.NoseZ);
    }

    // pictures and geometry for looking at the world without Unity (MAZRAA_WORLD_OUT=folder)
    static void Dump(OpenWorld w, string region)
    {
        Directory.CreateDirectory(Out); const int n = 1024; var px = WorldMapImage.Paint(w.Layout, w.Shape, n);
        using (var f = new BinaryWriter(File.Create(Path.Combine(Out, region + "_map.ppm")))) { f.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{n} {n}\n255\n")); for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) { var c = px[y * n + x]; f.Write(c.r); f.Write(c.g); f.Write(c.b); } }
        foreach (var kv in w.Places)
        {
            var visual = kv.Value.Find("Visual"); if (visual == null) continue;
            using (var f = new BinaryWriter(File.Create(Path.Combine(Out, region + "_" + kv.Key + ".mesh"))))
                foreach (var mr in visual.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; var m = mr.sharedMaterial; var look = LookLibrary.Classify(m); Color c = Rp.GetColor(m); if (look.HasValue) { var a = LookLibrary.AverageColor(look.Value); c = new Color(c.r * a.r, c.g * a.g, c.b * a.b); }
                    var v = mf.sharedMesh.vertices; var t = mf.sharedMesh.triangles; f.Write(t.Length / 3); f.Write(c.r); f.Write(c.g); f.Write(c.b); foreach (int i in t) { f.Write(v[i].x); f.Write(v[i].y); f.Write(v[i].z); }
                }
        }
        // three junctions with the ground round them, seen close: roads, ditches, crops
        w.StreamNow(w.Layout.Nodes.First(q => q.roads.Count > 2).pos);
        int shot = 0;
        foreach (var node in w.Layout.Nodes.Where(q => q.roads.Count > 2).Take(3))
            using (var f = new BinaryWriter(File.Create(Path.Combine(Out, region + "_junction" + shot++ + ".mesh"))))
            {
                Vector3 c = node.pos; c.y = w.TerrainY(c); const float R = 70f, G = 2.5f;
                var gt = new List<Vector3>(); for (float x = -R; x < R; x += G) for (float z = -R; z < R; z += G) { System.Func<float, float, Vector3> P = (i, k) => { var q = new Vector3(c.x + i, 0f, c.z + k); return new Vector3(i, w.TerrainY(q) - c.y, k); }; gt.Add(P(x, z)); gt.Add(P(x, z + G)); gt.Add(P(x + G, z + G)); gt.Add(P(x, z)); gt.Add(P(x + G, z + G)); gt.Add(P(x + G, z)); }
                f.Write(gt.Count / 3); f.Write(0.45f); f.Write(0.35f); f.Write(0.22f); foreach (var q in gt) { f.Write(q.x); f.Write(q.y); f.Write(q.z); }
                foreach (var mr in w.GetComponentsInChildren<MeshRenderer>(true).Where(m => m.name == "Road" || m.name == "Ditch bank" || m.name == "Water ditch" || m.name == "Crops"))
                {
                    var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; var m = mr.sharedMaterial; var look = LookLibrary.Classify(m); Color col = Rp.GetColor(m); if (look.HasValue) { var av = LookLibrary.AverageColor(look.Value); col = new Color(col.r * av.r, col.g * av.g, col.b * av.b); } if (mr.name == "Crops") col = new Color(0.3f, 0.55f, 0.15f); if (mr.name == "Water ditch") col = new Color(0.2f, 0.4f, 0.55f);
                    var v = mf.sharedMesh.vertices.Select(q => mr.transform.TransformPoint(q) - c).ToArray(); var t = mf.sharedMesh.triangles; var keep = new List<int>();
                    for (int i = 0; i < t.Length; i += 3) if (Math.Abs(v[t[i]].x) < R && Math.Abs(v[t[i]].z) < R) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                    if (keep.Count == 0) continue; f.Write(keep.Count / 3); f.Write(col.r); f.Write(col.g); f.Write(col.b); foreach (int i in keep) { f.Write(v[i].x); f.Write(v[i].y); f.Write(v[i].z); }
                }
            }
        var pois = w.Layout.Pois.Select(p => $"{p.id} {p.pos.x - w.Layout.Center.x:F1} {p.pos.y:F1} {p.pos.z - w.Layout.Center.z:F1} {p.yaw:F1} {p.radius}"); File.WriteAllLines(Path.Combine(Out, region + "_pois.txt"), pois);
        const int g = 501; using (var f = new BinaryWriter(File.Create(Path.Combine(Out, region + "_height.f32")))) for (int z = 0; z < g; z++) for (int x = 0; x < g; x++) f.Write(w.Shape.Final(w.Layout.Center.x - 2000f + x * 8f, w.Layout.Center.z - 2000f + z * 8f));
    }
}
