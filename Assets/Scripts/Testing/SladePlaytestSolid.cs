#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>Scenarios "solid" and "solid_delta": everything drawn between knee and head height on the farm, in every place and along the roads must have a solid collider.</summary>
public partial class SladePlaytest
{
    private readonly Dictionary<int, Vector3[]> meshPoints = new Dictionary<int, Vector3[]>(); private readonly Dictionary<int, int[]> meshTris = new Dictionary<int, int[]>();
    private readonly HashSet<string> closed = new HashSet<string>();
    private readonly Collider[] solids = new Collider[32];

    /// <summary>The points of a mesh, also of one the build keeps only on the graphics card.</summary>
    private bool Shape(Mesh m, out Vector3[] v, out int[] t)
    {
        int id = m.GetInstanceID(); if (meshPoints.TryGetValue(id, out v)) { t = meshTris[id]; return v != null; }
        v = null; t = null;
        try
        {
            if (m.isReadable) { v = m.vertices; var l = new List<int>(); for (int s = 0; s < m.subMeshCount; s++) l.AddRange(m.GetTriangles(s)); t = l.ToArray(); }
            else
            {
                int stream = m.GetVertexAttributeStream(VertexAttribute.Position), off = m.GetVertexAttributeOffset(VertexAttribute.Position), stride = m.GetVertexBufferStride(stream), n = m.vertexCount; var f = m.GetVertexAttributeFormat(VertexAttribute.Position);
                var raw = new byte[n * stride]; using (var b = m.GetVertexBuffer(stream)) b.GetData(raw); v = new Vector3[n];
                for (int i = 0; i < n; i++) { int o = i * stride + off; v[i] = f == VertexAttributeFormat.Float16 ? new Vector3(Mathf.HalfToFloat(BitConverter.ToUInt16(raw, o)), Mathf.HalfToFloat(BitConverter.ToUInt16(raw, o + 2)), Mathf.HalfToFloat(BitConverter.ToUInt16(raw, o + 4))) : new Vector3(BitConverter.ToSingle(raw, o), BitConverter.ToSingle(raw, o + 4), BitConverter.ToSingle(raw, o + 8)); }
                var l = new List<int>(); using (var ib = m.GetIndexBuffer())
                {
                    bool wide = m.indexFormat == IndexFormat.UInt32; var ri = new byte[ib.count * ib.stride]; ib.GetData(ri);
                    for (int s = 0; s < m.subMeshCount; s++) { int a = (int)m.GetIndexStart(s), c = (int)m.GetIndexCount(s), bv = (int)m.GetBaseVertex(s); for (int i = a; i < a + c; i++) l.Add(bv + (wide ? (int)BitConverter.ToUInt32(ri, i * 4) : BitConverter.ToUInt16(ri, i * 2))); }
                }
                t = l.ToArray();
            }
        }
        catch (Exception e) { closed.Add(m.name + " (" + e.GetType().Name + ")"); v = null; }
        meshPoints[id] = v; meshTris[id] = t; return v != null;
    }

    private static bool IsSoft(Renderer r) => SolidCover.Passable(r.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "") + " " + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : ""));

    private bool SolidAt(Vector3 p, float room)
    {
        if (OpenWorld.Instance.WaterDepth(p) > 0.9f) return true;   // nobody walks there
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.95f, p + Vector3.up * 1.3f, room, solids, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!(solids[i] is TerrainCollider) && !Own(solids[i].transform)) return true;
        return false;
    }

    private static string KindOf(Transform t)
    {
        var l = new List<string>(); for (; t != null; t = t.parent) l.Add(t.name); l.Reverse(); if (l.Count > 1 && l[0] == "OpenWorld") l.RemoveAt(0);
        return string.Join("/", l.Take(4).Concat(l.Skip(Mathf.Max(4, l.Count - 1))).ToArray());
    }

    private void ScanAround(SolidScan scan, Vector3 c, float radius)
    {
        Physics.SyncTransforms(); var lower = new HashSet<Renderer>(); foreach (var g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) { var l = g.GetLODs(); for (int i = 1; i < l.Length; i++) foreach (var r in l[i].renderers) if (r != null) lower.Add(r); if (l.Length > 0) foreach (var r in l[0].renderers) if (r != null) lower.Remove(r); }
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || lower.Contains(r) || IsSoft(r)) continue; var b = r.bounds; if (Flat(b.ClosestPoint(c), c) > radius || r.GetComponentInParent<Canvas>() != null || r.GetComponent<TMPro.TMP_Text>() != null) continue;
            if (Own(r.transform) || r.GetComponentInParent<Animator>() != null || r.GetComponentInParent<TrafficVehicle>() != null || r.GetComponentInParent<TownCar>() != null) continue;   // moving traffic is gone before anyone gets there
            if (r.transform.root.name.StartsWith("Far") || r.transform.parent != null && r.transform.parent.name == "Far trees") continue;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; Vector3[] v; int[] t; if (!Shape(mf.sharedMesh, out v, out t)) continue;
            var w = new Vector3[v.Length]; bool batched = r.isPartOfStaticBatch; var mx = r.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) w[i] = batched ? v[i] : mx.MultiplyPoint3x4(v[i]);
            int from = 0, count = t.Length; var ms = r.sharedMaterials; if (!batched && ms.Length > 1 && mf.sharedMesh.subMeshCount > 1 && ms[0] != null && (ms[0].name.StartsWith("Bark") || ms[0].name.StartsWith("Palm"))) { from = 0; count = (int)mf.sharedMesh.GetIndexCount(0); }   // the trunk; leaves are soft
            if (batched) { from = (int)mf.sharedMesh.GetIndexStart(r.subMeshStartIndex); count = (int)mf.sharedMesh.GetIndexCount(r.subMeshStartIndex); }
            scan.Add(KindOf(r.transform) + " [" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + "]", w, t, from, count, c, radius);
        }
    }

    private IEnumerator SolidBody()
    {
        Fast(); var w = OpenWorld.Instance; var scan = new SolidScan { ground = p => w.TerrainY(p), solid = p => SolidAt(p, 0.36f), beside = p => SolidAt(p, 0.62f) }; var spots = new List<KeyValuePair<string, Vector4>>();
        Vector3 start = Body.position; for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) spots.Add(new KeyValuePair<string, Vector4>("farm", new Vector4(w.Layout.Pois[w.Layout.FarmPoi].pos.x + x * 60f, 0f, w.Layout.Pois[w.Layout.FarmPoi].pos.z + z * 60f, 45f)));
        foreach (var p in w.Layout.Pois) if (p.kind != PoiKind.Farm) spots.Add(new KeyValuePair<string, Vector4>(p.id, new Vector4(p.pos.x, 0f, p.pos.z, Mathf.Clamp(p.radius + 12f, 30f, 110f))));
        foreach (var s in WorldPlan.Bases(w.Layout.Delta)) { var q = w.SpotPos(s); spots.Add(new KeyValuePair<string, Vector4>("base " + s.id, new Vector4(q.x, 0f, q.z, 30f))); }
        foreach (var s in WorldPlan.Secrets(w.Layout.Delta)) { var q = w.SpotPos(s); spots.Add(new KeyValuePair<string, Vector4>("secret " + s.id, new Vector4(q.x, 0f, q.z, 30f))); }
        foreach (var r in w.Layout.Roads) if (!r.inCore && !r.ferry) for (int i = 12; i < r.path.Count; i += Mathf.Max(12, r.path.Count / 3)) spots.Add(new KeyValuePair<string, Vector4>("road " + r.name, new Vector4(r.path[i].x, 0f, r.path[i].z, 60f)));
        var text = new StringBuilder(); int before = 0; float t0 = Time.realtimeSinceStartup;
        foreach (var s in spots)
        {
            if (Time.realtimeSinceStartup - t0 > 2400f) { Note("out of time at " + s.Key); break; }
            Vector3 c = new Vector3(s.Value.x, 0f, s.Value.z); c.y = w.TerrainY(c); Put(c); w.StreamNow(c); yield return Frames(3); yield return Game(0.6f);
            ScanAround(scan, c, s.Value.w); int n = scan.misses.Count - before; if (n > 0) text.Append("== ").Append(s.Key).Append(": ").Append(n).Append('\n'); for (int i = before; i < scan.misses.Count; i++) text.Append(scan.misses[i]).Append('\n'); before = scan.misses.Count; yield return null;
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "solid_misses.txt"), text.ToString());
        Note(spots.Count + " spots, " + scan.seen + " meshes at body height, " + scan.misses.Count + " places to walk through" + (closed.Count > 0 ? "; unreadable: " + string.Join(", ", closed.Take(10).ToArray()) : ""));
        foreach (var g in scan.misses.GroupBy(m => m.kind.Split('[')[0]).OrderByDescending(g => g.Count()).Take(40)) Note(g.Count() + " x " + g.Key);
        Expect(scan.misses.Count == 0, scan.misses.Count + " things that look solid are not"); Put(start); yield return Game(1f);
    }

    /// <summary>Scenario "solid_dump": the boxes that fit the finished models at body height, as C# (WorldSolids.Models).</summary>
    private IEnumerator SolidDumpBody()
    {
        var sb = new StringBuilder(); const float C = 0.2f;
        foreach (string group in new[] { "NajdHouse", "NajdKit", "Delta", "Props", "Well", "Greenhouse", "Trees" }) foreach (var pre in Resources.LoadAll<GameObject>("Models/Mazraa/" + group))
        {
            var go = new GameObject("dump"); go.transform.position = new Vector3(0f, 500f, 0f); var m = MazraaModels.Spawn(group + "/" + pre.name, go.transform); if (m == null) { Destroy(go); continue; } yield return null; var cells = new HashSet<long>(); bool tree = group == "Trees"; int tris = 0; Bounds b = PlaceModel.LocalBounds(go.transform);
            var lower = new HashSet<Renderer>(); foreach (var g in go.GetComponentsInChildren<LODGroup>()) { var l = g.GetLODs(); for (int i = 1; i < l.Length; i++) foreach (var r in l[i].renderers) if (r != null) lower.Add(r); }
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                Vector3[] v; int[] t; var mf = r.GetComponent<MeshFilter>(); if (lower.Contains(r) || mf == null || mf.sharedMesh == null || !Shape(mf.sharedMesh, out v, out t)) continue; var mx = go.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                int end = tree && mf.sharedMesh.subMeshCount > 1 ? (int)mf.sharedMesh.GetIndexCount(0) : t.Length; if (tree && r.sharedMaterials.Length < 2 && r.sharedMaterial != null && !r.sharedMaterial.name.StartsWith("Bark")) continue;
                for (int i = 0; i + 2 < end; i += 3)
                {
                    Vector3 p = mx.MultiplyPoint3x4(v[t[i]]), q = mx.MultiplyPoint3x4(v[t[i + 1]]), s = mx.MultiplyPoint3x4(v[t[i + 2]]); if (Mathf.Max(p.y, Mathf.Max(q.y, s.y)) < 0.5f || Mathf.Min(p.y, Mathf.Min(q.y, s.y)) > 1.7f) continue; tris++; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((q - p).magnitude, (s - p).magnitude) / 0.1f), 1, 200);
                    for (int a = 0; a <= n; a++) for (int c = 0; c <= n - a; c++) { Vector3 k = p + (q - p) * (a / (float)n) + (s - p) * (c / (float)n); if (k.y > 0.5f && k.y < 1.7f) cells.Add(((long)Mathf.FloorToInt(k.x / C) << 32) ^ (uint)Mathf.FloorToInt(k.z / C)); }
                }
            }
            sb.Append(group + "/" + pre.name + " bounds " + b.center.ToString("F2") + " " + b.size.ToString("F2") + " tris " + tris + "\n"); if (cells.Count > 0)
            {
                int x0 = cells.Min(k => (int)(k >> 32)), x1 = cells.Max(k => (int)(k >> 32)), z0 = cells.Min(k => (int)(uint)k), z1 = cells.Max(k => (int)(uint)k); sb.Append("  from " + (x0 * C).ToString("F1") + " " + (z0 * C).ToString("F1") + "\n");
                for (int z = z1; z >= z0; z--) { sb.Append("  "); for (int x = x0; x <= x1; x++) sb.Append(cells.Contains(((long)x << 32) ^ (uint)z) ? '#' : '.'); sb.Append('\n'); }
            }
            Destroy(go);
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "solid_models.txt"), sb.ToString()); Note(sb.Length + " letters of models");
    }

    // ---------------------------------------------------------------- walking, riding and driving into things
    private class Target { public BoxCollider c; public string kind; public Vector3 centre, size; public float yaw; public Vector3 from, dir; }
    private static float Depth(Target t, Vector3 p) { Vector3 l = Quaternion.Euler(0f, -t.yaw, 0f) * new Vector3(p.x - t.centre.x, 0f, p.z - t.centre.z); return Mathf.Min(t.size.x * 0.5f - Mathf.Abs(l.x), t.size.z * 0.5f - Mathf.Abs(l.z)); }

    /// <summary>Boxes round c that can be walked up to from open ground, some of every kind, every side that is free.</summary>
    private List<Target> Targets(Vector3 c, float radius, float room, float run, int perKind)
    {
        var list = new List<Target>(); var w = OpenWorld.Instance; var had = new Dictionary<string, int>(); RaycastHit h;
        foreach (var b in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(b => b.enabled && !b.isTrigger && Flat(b.bounds.center, c) < radius).OrderBy(b => Flat(b.bounds.center, c)))
        {
            Vector3 k = b.transform.lossyScale, s = new Vector3(Mathf.Abs(b.size.x * k.x), Mathf.Abs(b.size.y * k.y), Mathf.Abs(b.size.z * k.z)), m = b.transform.TransformPoint(b.center); float g = w.TerrainY(m); if (m.y + s.y * 0.5f < g + 1f || m.y - s.y * 0.5f > g + 0.8f || Vector3.Angle(b.transform.up, Vector3.up) > 5f || Own(b.transform) || NpcBump.IsBumpable(b.transform)) continue;
            string kind = KindOf(b.transform) + (Mathf.Max(s.x, s.z) < 0.6f ? " post" : Mathf.Min(s.x, s.z) < 0.5f ? " wall" : Mathf.Max(s.x, s.z) < 3f ? " thing" : " big"); int n; had.TryGetValue(kind, out n); if (n >= perKind) continue; int sides = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = Quaternion.Euler(0f, b.transform.eulerAngles.y + i * 90f, 0f) * Vector3.forward; float half = (i % 2 == 0 ? s.z : s.x) * 0.5f; Vector3 q = m - d * (half + run); q.y = w.TerrainY(q);
                if (!StuckRescue.Clear(q, Mathf.Min(room, 1.2f)) || Mathf.Abs(q.y - g) > 1f || !Physics.SphereCast(q + Vector3.up * 0.9f, 0.25f, d, out h, run + 1f, ~((1 << 8) | (1 << 6)), QueryTriggerInteraction.Ignore) || h.collider != b) continue;
                list.Add(new Target { c = b, kind = kind, centre = m, size = s, yaw = b.transform.eulerAngles.y, from = q, dir = d }); sides++;
            }
            if (sides > 0) had[kind] = n + 1;
        }
        return list;
    }

    private IEnumerator SolidPushBody()
    {
        yield return CloseAll(); Fast(); EventDirector.RandomEventsEnabled = false; var w = OpenWorld.Instance; var cc = Body.GetComponent<CharacterController>(); int walks = 0, through = 0; var bad = new List<string>(); var kinds = new HashSet<string>();
        var spots = new List<Vector3> { w.Layout.Pois[w.Layout.FarmPoi].pos }; foreach (var p in w.Layout.Pois) if (p.kind != PoiKind.Farm && p.kind != PoiKind.Land) spots.Add(p.pos);
        foreach (var at in spots)
        {
            Put(at); w.StreamNow(at); yield return Frames(3); yield return Game(0.5f); Physics.SyncTransforms();
            foreach (var t in Targets(at, 70f, 0.5f, 2.5f, 2))
                foreach (float step in new[] { 0.14f, 1.4f })   // a sprint at 60 pictures a second; a gallop at ten
                {
                    if (t.c == null) continue; cc.enabled = false; Body.position = t.from + Vector3.up * 0.05f; cc.enabled = true; Physics.SyncTransforms(); float deep = -9f; for (float m = 0f; m < 5f; m += step) { cc.Move(t.dir * step + Vector3.down * 0.05f); deep = Mathf.Max(deep, Depth(t, Body.position)); }
                    walks++; kinds.Add(t.kind); if (deep > -0.2f) { through++; if (bad.Count < 12) bad.Add(t.kind + " " + V(t.centre) + " " + deep.ToString("F2")); }
                }
            yield return null;
        }
        Note("on foot: " + walks + " runs into " + kinds.Count + " kinds of things, " + through + " got in: " + string.Join("; ", bad.ToArray())); Expect(through == 0 && walks > 200, "one can walk into things: " + through + " of " + walks);
        // the tractor and the pickup at full throttle
        Vector3 home = w.Layout.Pois[w.Layout.FarmPoi].pos; var village = w.Layout.Pois.First(p => p.kind == PoiKind.Neighbour).pos; int drives = 0, broke = 0; bad.Clear(); var stood = new[] { Tractor.Instance != null ? Tractor.Instance.transform.position : home, FarmTruck.Instance != null ? FarmTruck.Instance.transform.position : home };
        foreach (var at in new[] { home, village }) foreach (var v in new Vehicle[] { Tractor.Instance, FarmTruck.Instance })
        {
            if (v == null) continue; Put(at); w.StreamNow(at); yield return Game(0.6f); int n = 0; var seen = new HashSet<string>();
            foreach (var t in Targets(at, 75f, v.BodyHalfExtents.x + 0.4f, v.BodyHalfExtents.z + 7f, 2))
            {
                if (n >= 8) break; if (t.c == null || t.c.transform.IsChildOf(v.transform) || t.c.GetComponentInParent<Vehicle>() == v || !seen.Add(t.kind + t.dir)) continue; n++; float yaw = Mathf.Atan2(t.dir.x, t.dir.z) * Mathf.Rad2Deg; v.RescueTo(t.from, yaw); yield return Game(0.4f);
                v.AutoPilot = (a, dt) => new Vehicle.PilotInput { throttle = 1f }; float deep = -9f, t0 = Time.time, top = 0f; while (Time.time - t0 < 3.5f) { yield return null; top = Mathf.Max(top, Mathf.Abs(v.Speed)); for (int k = -1; k <= 1; k++) deep = Mathf.Max(deep, Depth(t, v.transform.TransformPoint(v.BodyCenter + new Vector3(k * v.BodyHalfExtents.x * 0.8f, 0f, v.BodyHalfExtents.z * 0.95f)))); }
                v.AutoPilot = null; drives++; if (deep > 0.3f) { broke++; if (bad.Count < 12) bad.Add(v.name + " into " + t.kind + " " + V(t.centre) + " " + deep.ToString("F2") + " at " + top.ToString("F1") + " m/s"); if (broke == 1) yield return Shot("vehicle_inside"); }
            }
            if (n > 0) yield return Shot("drive_" + v.name + "_" + (at == home ? "farm" : "village"));
        }
        Note(drives + " runs with tractor and pickup, " + broke + " drove in: " + string.Join("; ", bad.ToArray())); Expect(broke == 0 && drives > 8, "vehicles drive into things: " + broke + " of " + drives);
        for (int i = 0; i < 2; i++) { var v = i == 0 ? (Vehicle)Tractor.Instance : FarmTruck.Instance; if (v != null) v.RescueTo(stood[i], 0f); }
        // on the horse, with real keys
        var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse");
        if (horse != null)
        {
            yield return GetOn(horse, new Vector3(-1.7f, 0f, 0f), "horse"); int rides = 0, inside = 0; bad.Clear();
            if (rideOn) foreach (var at in new[] { home, village })
            {
                yield return PutRider(at, Vector3.forward, "riding ground"); w.StreamNow(at); yield return Game(0.8f); int n = 0; var seen = new HashSet<string>();
                foreach (var t in Targets(at, 75f, 0.8f, 7f, 2))
                {
                    if (n >= 8 || !AnimalRide.Riding) break; if (t.c == null || t.c.transform.IsChildOf(horse.transform) || !seen.Add(t.kind)) continue; n++; rides++; yield return PutRider(t.from, t.dir, "before " + t.kind); Hold(Key.W, true); Hold(Key.LeftShift, true); float t0 = Time.time, deep = -9f; float nose = horse.Body.Species.halfLength * 0.9f;
                    while (Time.time - t0 < 2.6f) { yield return null; deep = Mathf.Max(deep, Depth(t, horse.transform.position + horse.transform.forward * nose), Depth(t, Body.position)); } Hold(Key.W, false); Hold(Key.LeftShift, false);
                    if (deep > 0.2f) { inside++; bad.Add(t.kind + " " + V(t.centre) + " " + deep.ToString("F2")); } if (n == 2) yield return Shot("ride_" + (at == home ? "farm" : "village"));
                }
            }
            Note(rides + " gallops, " + inside + " went in: " + string.Join("; ", bad.ToArray())); Expect(inside == 0 && rides > 5, "the horse goes into things: " + inside + " of " + rides); if (AnimalRide.Riding) yield return GetOff("after the gallops");
        }
        // the camera behind the player with his back to a wall
        ThirdPersonView.SetMode(true); int looks = 0, blind = 0; Put(home); yield return Game(1f);
        foreach (var t in Targets(home, 75f, 0.5f, 1f, 1)) { if (!t.kind.EndsWith("big") || t.size.y < 2.2f || looks >= 5) continue; looks++; yield return PutRider(t.from, -t.dir, "back to " + t.kind); yield return Game(0.8f); if (Camera.main != null && Depth(t, Camera.main.transform.position) > 0f && Camera.main.transform.position.y < t.centre.y + t.size.y * 0.5f) blind++; if (looks == 1) yield return Shot("back_to_wall"); }
        ThirdPersonView.SetMode(false); Note(looks + " times back to a wall, camera inside " + blind); Expect(blind == 0, "camera inside a wall " + blind + " of " + looks);
    }

    /// <summary>Everything one uses can still be walked up to: doors, shops, action spots, what stands on the farm.</summary>
    private IEnumerator SolidReachBody()
    {
        Fast(); var w = OpenWorld.Instance; var lost = new List<string>(); int asked = 0; bool fine; float t0 = Time.realtimeSinceStartup;
        foreach (var p in w.Layout.Pois)
        {
            if (Time.realtimeSinceStartup - t0 > 1500f) { Note("out of time at " + p.id); break; }
            var goals = new List<KeyValuePair<string, Vector3>>(); Transform place; Vector3 start = p.arrival; bool farm = p.kind == PoiKind.Farm; if (farm) start = FarmYard.Instance != null ? FarmYard.Instance.View : p.pos;
            Put(start); w.StreamNow(start); yield return Frames(3); yield return Game(0.6f); start = Body.position;
            foreach (var h in w.Homes) if (h.place == p.id) goals.Add(new KeyValuePair<string, Vector3>("door " + h.id, h.Step(1f)));
            if (w.Places.TryGetValue(p.id, out place) && place != null) { foreach (var a in place.GetComponentsInChildren<PlaceActionSpot>()) goals.Add(new KeyValuePair<string, Vector3>(a.Def.action, a.transform.position)); foreach (var a in place.GetComponentsInChildren<TownShop>()) goals.Add(new KeyValuePair<string, Vector3>(a.name, a.transform.position)); }
            if (farm) foreach (var i in FindObjectsByType<Interactable>(FindObjectsSortMode.None)) if (i.CanInteract && Flat(i.transform.position, start) < 110f && i.GetComponentInParent<Animator>() == null) goals.Add(new KeyValuePair<string, Vector3>(i.name, i.transform.position));
            foreach (var s in farm ? WorldPlan.Bases(w.Layout.Delta).Concat(WorldPlan.Secrets(w.Layout.Delta)) : Enumerable.Empty<SpotDef>()) { var q = w.SpotPos(s); Put(q + new Vector3(0f, 0f, -12f)); w.StreamNow(q); if (SolidCover.Instance != null) SolidCover.Instance.Now(q, 25f); yield return Frames(3); FindPath(Body.position, q, Mathf.Max(2.4f, s.r), out fine, 60000); asked++; if (!fine) lost.Add("mission " + s.id + " " + V(q)); }
            if (farm) { Put(start); w.StreamNow(start); yield return Frames(3); }
            if (SolidCover.Instance != null) SolidCover.Instance.Now(start, farm ? 110f : Mathf.Clamp(p.radius + 20f, 40f, 110f));
            foreach (var g in goals) { asked++; bool pond = g.Key == "Reservoir Water" && FishingManager.Instance != null && FishingManager.Instance.Pond != null;   // the water is used from the jetty
                FindPath(start, pond ? FishingManager.Instance.Pond.TransformPoint(new Vector3(0f, 0f, -FishingManager.PondRadius - 0.8f)) : g.Value, farm ? 3.2f : 2.4f, out fine, 60000); if (!fine) { lost.Add(p.id + " " + g.Key + " " + V(g.Value)); } if (asked % 6 == 0) yield return null; }
        }
        yield return GateBody(lost);
        Note(asked + " doors, shops, spots and things of the farm; no way on foot: " + lost.Count + ": " + string.Join("; ", lost.Take(25).ToArray())); Expect(lost.Count <= 2, lost.Count + " cannot be reached on foot");
    }

    /// <summary>A built gate: shut it stops the player, open it lets them through.</summary>
    private IEnumerator GateBody(List<string> bad)
    {
        var site = Buildings.Instance != null ? Buildings.Instance.Site : null; var def = BuildData.Find("gate"); var cc = Body.GetComponent<CharacterController>(); var w = OpenWorld.Instance; if (site == null || def == null) { bad.Add("no gate to test"); yield break; }
        Vector3 at = w.Layout.Pois[w.Layout.FarmPoi].pos; Put(at); w.StreamNow(at); yield return Game(0.6f); if (!StuckRescue.Clear(at, 2.5f)) at = Body.position; at.y = w.TerrainY(at);
        var piece = new BuildPiece { uid = 999999, def = def, pos = at, grounded = true }; site.Put(piece); yield return Frames(3);
        for (int open = 0; open < 2; open++)
        {
            if (open == 1) { site.Toggle(piece.uid); yield return Frames(3); }
            if (SolidCover.Instance != null) SolidCover.Instance.Now(at, 6f);
            cc.enabled = false; Body.position = at + new Vector3(0f, 0.08f, -1.8f); cc.enabled = true; Physics.SyncTransforms();
            for (int i = 0; i < 24; i++) cc.Move(Vector3.forward * 0.15f + Vector3.down * 0.12f);
            bool passed = Body.position.z > at.z + 0.8f; Note("gate " + (open == 1 ? "open" : "shut") + ": " + (passed ? "passed" : "stopped")); if (passed != (open == 1)) bad.Add("gate " + (open == 1 ? "open but shut" : "shut but passed"));
        }
        site.Drop(piece.uid);
    }
}
#endif
