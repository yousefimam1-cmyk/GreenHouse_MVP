// Everything that looks solid is solid (WorldSolids): the scan of the robot over every merged mesh of both maps, and nothing that must
// stay open is shut: doors, shops and action spots, roads. MAZRAA_ONLY=Solid runs it alone; MAZRAA_SOLID_LIST=1 prints the spots.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class SolidTests
{
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    /// <summary>Switched off for good; what only the distance switched off (places, spots, roadside) counts as there.</summary>
    static bool Off(GameObject g) { if (g.activeInHierarchy) return false; for (var t = g.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf && t.parent != null && !(t.parent.name == "Places" || t.parent.name == "Spots" || t.parent.name == "Scenery" || t.parent.name == "Hamlets" || t.parent.name == "Signposts" || t.name == "Hamlet" || t.name == "Camp" || t.name == "Boulders" || t.parent.name == "Fillers")) return true; return false; }
    class Boxes
    {
        readonly Dictionary<long, List<WorldCollider>> grid = new Dictionary<long, List<WorldCollider>>(); public int Count; public string Last;
        static long K(int x, int z) => ((long)x << 32) ^ (uint)z;
        public Boxes()
        {
            foreach (var b in FakeEngine.Objects.Where(g => !g.destroyed && !Off(g)).SelectMany(g => g.components).OfType<BoxCollider>())
            {
                if (b.destroyed || b.isTrigger || !b.enabled || b.gameObject.name == "PlayerCapsule" || b.GetComponentInParent<Vehicle>() != null || b.gameObject.name == "Traffic car") continue;   /* moving traffic is gone before anyone gets there */   /* where an earlier section left the farm truck is no wall of the map */ Vector3 c = b.transform.TransformPoint(b.center), k = b.transform.lossyScale, s = new Vector3(Math.Abs(b.size.x * k.x), Math.Abs(b.size.y * k.y), Math.Abs(b.size.z * k.z));
                if (s.x > 600f || s.z > 600f) continue; var w = new WorldCollider(c, s, b.transform.eulerAngles.y); float r = new Vector2(s.x, s.z).magnitude * 0.5f + 1f; Count++;
                for (int x = Mathf.FloorToInt((c.x - r) / 6f); x <= Mathf.FloorToInt((c.x + r) / 6f); x++) for (int z = Mathf.FloorToInt((c.z - r) / 6f); z <= Mathf.FloorToInt((c.z + r) / 6f); z++) { if (!grid.TryGetValue(K(x, z), out var l)) grid[K(x, z)] = l = new List<WorldCollider>(); l.Add(w); }
            }
        }
        public bool At(Vector3 p, float lo, float hi, float room)
        {
            if (!grid.TryGetValue(K(Mathf.FloorToInt(p.x / 6f), Mathf.FloorToInt(p.z / 6f)), out var l)) return false;
            foreach (var w in l) if (w.center.y + w.size.y * 0.5f > p.y + lo && w.center.y - w.size.y * 0.5f < p.y + hi && WorldSolids.Inside(w, p, room)) { Last = w.center + " " + w.size + " " + w.yaw; return true; } return false;
        }
    }

    static void Map(string region)
    {
        var w = OpenWorld.Instance; Regions.Select(region); w.BuildWorld(); FakeEngine.Run(1f, 0.25f); T.Check("Solid: the map " + region + " is there", w.IsBuilt && w.BuiltRegion == region, w.BuiltRegion);
        foreach (var pi in ParkedImplement.All.ToList()) { foreach (var f in pi.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) f.sharedMesh.MeasureBounds(); pi.SetParked(true); }   // the fake engine leaves bounds empty
        if (SolidCover.Instance != null) SolidCover.Instance.Now(w.Layout.Pois[w.Layout.FarmPoi].pos, 100f);   // what the farm bought in earlier sections is covered as in the game
        var boxes = new Boxes(); var scan = new SolidScan { ground = p => w.TerrainY(p), solid = p => boxes.At(p, 0.55f, 1.65f, 0.36f) || w.WaterDepth(p) > 0.9f, beside = p => boxes.At(p, 0.55f, 1.65f, 0.62f) };
        foreach (var mf in FakeEngine.Objects.Where(g => !g.destroyed && !Off(g)).SelectMany(g => g.components).OfType<MeshFilter>())
        {
            var m = mf.sharedMesh; if (m == null || m.vertices == null || m.vertices.Length == 0 || m.triangles.Length == 0) continue; var up = mf.transform; string path = ""; bool skip = false;
            for (var t = up; t != null; t = t.parent) { path = t.name + "/" + path; if (t.GetComponent<Vehicle>() != null || t.name == "Far trees"   /* its boxes are left out too: wherever an earlier section drove the tractor, it is no wall of the map */ || t.name == "Horizon" || t.name == "Roads" || t.name == "Water" || t.name == "Heat haze ring" || t.name.StartsWith("LOD") && t.name != "LOD0" || t.name == "Streamed" || t.GetComponent<Actor>() != null) skip = true; }
            var r = mf.GetComponent<MeshRenderer>(); var look = r != null ? LookLibrary.Classify(r.sharedMaterial) : null; if (skip || (look.HasValue && (look.Value == LookMat.Grass || look.Value == LookMat.Linen || (look.Value >= LookMat.LeavesAcacia && look.Value <= LookMat.GrassDry)))) continue;
            var v = new Vector3[m.vertices.Length]; for (int i = 0; i < v.Length; i++) v[i] = up.TransformPoint(m.vertices[i]);
            scan.Add(path + " [" + (look.HasValue ? look.Value.ToString() : r != null && r.sharedMaterial != null ? ("rgb " + r.sharedMaterial.color.r.ToString("F2") + "/" + r.sharedMaterial.color.g.ToString("F2") + "/" + r.sharedMaterial.color.b.ToString("F2")) : "-") + "]", v, m.triangles, 0, m.triangles.Length, Vector3.zero, 1e6f);
        }
        if (Environment.GetEnvironmentVariable("MAZRAA_SOLID_LIST") != null) foreach (var m in scan.misses) Console.WriteLine("MISS " + region + " " + m);
        T.Check("Solid: " + region + ": nothing big between knee and head can be walked through", scan.misses.Count <= 25 && scan.misses.Count(m => m.w > 2.9f && m.d > 2.9f) <= 4, scan.misses.Count + " of " + scan.seen + " meshes, " + boxes.Count + " boxes, " + WorldSolids.Added + " added: " + string.Join("; ", scan.misses.Take(5)));
        // roads stay open
        var shut = new List<string>(); foreach (var road in w.Layout.Roads) if (!road.ferry) for (int i = 0; i + 1 < road.path.Count; i++) for (float t = 0f; t < 1f; t += 0.25f) { Vector3 p = Vector3.Lerp(road.path[i], road.path[i + 1], t); p.y = w.GroundY(p); if (boxes.At(p, 0.5f, 1.6f, 1f)) { shut.Add(road.name + " " + p + " " + boxes.Last); break; } }
        T.Check("Solid: " + region + ": every road is open", shut.Count == 0, shut.Count + ": " + string.Join("; ", shut.Take(6)));
        // from the arrival of every place to what one uses there
        var lost = new List<string>(); int asked = 0;
        foreach (var poi in w.Layout.Pois)
        {
            if (poi.kind == PoiKind.Farm || !w.Places.TryGetValue(poi.id, out var place)) continue; var goals = new List<KeyValuePair<string, Vector3>>();
            foreach (var a in place.GetComponentsInChildren<PlaceActionSpot>(true)) goals.Add(new KeyValuePair<string, Vector3>(a.Def.action, a.transform.position)); foreach (var a in place.GetComponentsInChildren<TownShop>(true)) goals.Add(new KeyValuePair<string, Vector3>("shop " + a.name, a.transform.position));
            if (goals.Count == 0) continue; const float G = 0.6f; float R = poi.radius + 20f; int N = Mathf.CeilToInt(R * 2f / G); Vector3 o = Flat(poi.pos) - new Vector3(R, 0f, R); var seen = new bool[N, N]; var q = new Queue<int>();
            Func<int, int, bool> open = (x, z) => { Vector3 p = o + new Vector3(x * G, 0f, z * G); p.y = w.GroundY(p); return !boxes.At(p, 0.5f, 1.7f, 0.42f); };
            int sx = Mathf.Clamp(Mathf.RoundToInt((poi.arrival.x - o.x) / G), 0, N - 1), sz = Mathf.Clamp(Mathf.RoundToInt((poi.arrival.z - o.z) / G), 0, N - 1); seen[sx, sz] = true; q.Enqueue(sx * N + sz);
            while (q.Count > 0) { int c = q.Dequeue(), x = c / N, z = c % N; for (int k = 0; k < 4; k++) { int a = x + (k == 0 ? 1 : k == 1 ? -1 : 0), b = z + (k == 2 ? 1 : k == 3 ? -1 : 0); if (a < 0 || b < 0 || a >= N || b >= N || seen[a, b] || !open(a, b)) continue; seen[a, b] = true; q.Enqueue(a * N + b); } }
            foreach (var g in goals)
            {
                asked++; int cx = Mathf.RoundToInt((g.Value.x - o.x) / G), cz = Mathf.RoundToInt((g.Value.z - o.z) / G); bool ok = false;
                for (int x = cx - 4; x <= cx + 4 && !ok; x++) for (int z = cz - 4; z <= cz + 4; z++) if (x >= 0 && z >= 0 && x < N && z < N && seen[x, z]) { ok = true; break; }
                if (!ok) lost.Add(poi.id + " " + g.Key);
            }
        }
        T.Check("Solid: " + region + ": every shop and action spot can be walked up to from the arrival", lost.Count == 0 && asked > 5, asked + " spots; lost: " + string.Join(", ", lost));
    }

    /// <summary>The farm on foot: from where the player starts, round every work spot from eight sides and away again.</summary>
    static void Farm()
    {
        var w = OpenWorld.Instance; var boxes = new Boxes(); var start = CozyFx.FarmStart; const float G = 0.35f, R = 100f; int N = (int)(R * 2f / G); Vector3 farm = Flat(w.Layout.Pois[w.Layout.FarmPoi].pos), o = farm - new Vector3(R, 0f, R); var seen = new bool[N * N]; var q = new Queue<int>();
        Func<Vector3, bool> free = p => { p.y = w.GroundY(p); return !boxes.At(p, 0.4f, 1.7f, 0.36f); };
        Func<Vector3, int> cell = p => { int x = Mathf.RoundToInt((p.x - o.x) / G), z = Mathf.RoundToInt((p.z - o.z) / G); return x < 0 || z < 0 || x >= N || z >= N ? -1 : x * N + z; };
        int s0 = cell(start); seen[s0] = true; q.Enqueue(s0);
        while (q.Count > 0) { int c = q.Dequeue(), x = c / N, z = c % N; for (int k = 0; k < 4; k++) { int a = x + (k == 0 ? 1 : k == 1 ? -1 : 0), b = z + (k == 2 ? 1 : k == 3 ? -1 : 0); if (a < 0 || b < 0 || a >= N || b >= N || seen[a * N + b] || !free(o + new Vector3(a * G, 0f, b * G))) continue; seen[a * N + b] = true; q.Enqueue(a * N + b); } }
        var bad = new List<string>(); int asked = 0;
        foreach (var t in FakeEngine.Objects.Where(g => !g.destroyed && !Off(g)).SelectMany(g => g.components).OfType<MonoBehaviour>().Where(m => m is IInteractable && !(m is Cropbed) && Flat(m.transform.position - farm).magnitude < 75f && m.GetComponentInParent<Vehicle>() == null && m.GetComponentInParent<Carriable>() == null && m.GetComponentInParent<FarmAnimal>() == null && m.GetComponentInParent<Actor>() == null))
        {
            Vector3 at = Flat(t.transform.position); int sides = 0; asked++; var shut = new List<string>();
            for (int k = 0; k < 8; k++)
            {
                Vector3 d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward; bool ok = false, pocket = false;
                for (float r = 0.8f; r <= 4f && !ok; r += 0.35f) { Vector3 p = at + d * r; int i = cell(p); if (i < 0 || !free(p)) continue; if (seen[i]) ok = true; else pocket = true; }
                if (ok) sides++; else if (pocket) shut.Add((k * 45).ToString());
            }
            if (sides == 0 || Environment.GetEnvironmentVariable("MAZRAA_SOLID_LIST") != null && shut.Count > 0) bad.Add(t.GetType().Name + " " + t.name + " " + at + " sides " + sides + " shut " + string.Join("/", shut));
        }
        if (Environment.GetEnvironmentVariable("MAZRAA_SOLID_LIST") != null) Console.WriteLine("FARM start " + start + " spots " + asked + "\n  " + string.Join("\n  ", bad));
        T.Check("Solid: farm: every work spot is walked up to from where the player starts, and away again", bad.Count == 0 && asked > 3, asked + " spots; " + string.Join("; ", bad.Take(8)));
        // a ledge higher than a step and lower than a jump is where one gets hung up: none a player can stand against on the farm
        var ledge = FakeEngine.Objects.Where(g => !g.destroyed && !Off(g)).SelectMany(g => g.components).OfType<BoxCollider>().Where(b => !b.isTrigger && b.enabled && Flat(b.transform.TransformPoint(b.center) - farm).magnitude < 75f && Mathf.Min(b.size.x, b.size.z) > 2f).Where(b => { var c = b.transform.TransformPoint(b.center); float top = c.y + b.size.y * 0.5f - w.GroundY(c); return top > StuckRescue.StepOffset + 0.02f && top < 0.7f; }).Select(b => b.transform.TransformPoint(b.center) + " " + b.size).ToList();
        T.Check("Solid: farm: no wide ledge too high to step on", ledge.Count == 0, string.Join("; ", ledge.Take(6)));
    }

    public static void Run()
    {
        Console.WriteLine("Solid: what looks solid is solid"); if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); } string was = Regions.CurrentId; for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f); int e0 = FakeEngine.Errors.Count;
        foreach (var r in new[] { "najd", "nile_delta" }) { Map(r); Farm(); }
        T.Check("Solid: no errors", FakeEngine.Errors.Count == e0, FakeEngine.Errors.LastOrDefault());
        Regions.Select(was); OpenWorld.Instance.BuildWorld();
    }
}
