#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Scenarios "audit" / "audit_delta": the farm on foot with the real physics (every work spot, the shade tree, Unstuck),
/// then pictures of what no other scenario shows: hives, pallets, house furniture, a car into a weak fence, cliffs and the marqab road.</summary>
public partial class SladePlaytest
{
    private IEnumerator AuditBody()
    {
        yield return CloseAll(); Fast(); EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false;
        var w = OpenWorld.Instance; var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.27f, Weather.Sunny);
        Vector3 start = CozyFx.FarmStart, farm = w.Layout.Pois[w.Layout.FarmPoi].pos; Put(start); yield return Game(2f);
        if (SolidCover.Instance != null) SolidCover.Instance.Now(farm, 90f); yield return Frames(3);

        // every work spot, walked up to from where the player starts, with the real colliders
        const float G = 0.4f, R = 90f; int N = (int)(R * 2f / G); Vector3 o = new Vector3(farm.x - R, 0f, farm.z - R); var seen = new bool[N * N]; var q = new Queue<int>();
        System.Func<Vector3, bool> free = p => { float y = w.TerrainY(p); int n = Physics.OverlapCapsuleNonAlloc(new Vector3(p.x, y + 0.7f, p.z), new Vector3(p.x, y + 1.5f, p.z), 0.32f, solids, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (!(solids[i] is TerrainCollider) && !Own(solids[i].transform) && solids[i].GetComponentInParent<Animator>() == null) return false; return true; };
        System.Func<Vector3, int> cell = p => { int x = Mathf.RoundToInt((p.x - o.x) / G), z = Mathf.RoundToInt((p.z - o.z) / G); return x < 0 || z < 0 || x >= N || z >= N ? -1 : x * N + z; };
        int s0 = cell(start); seen[s0] = true; q.Enqueue(s0); int steps = 0;
        while (q.Count > 0)
        {
            int c = q.Dequeue(), x = c / N, z = c % N; if (++steps % 6000 == 0) yield return null;
            for (int k = 0; k < 4; k++) { int a = x + (k == 0 ? 1 : k == 1 ? -1 : 0), b = z + (k == 2 ? 1 : k == 3 ? -1 : 0); if (a < 0 || b < 0 || a >= N || b >= N || seen[a * N + b] || !free(o + new Vector3(a * G, 0f, b * G))) continue; seen[a * N + b] = true; q.Enqueue(a * N + b); }
        }
        System.Func<Vector3, bool> reached = p => { int i = cell(p); return i >= 0 && seen[i]; };
        var lost = new List<string>(); int asked = 0;
        foreach (var t in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m is IInteractable && !(m is Cropbed) && Flat(m.transform.position, farm) < 75f && m.GetComponentInParent<Vehicle>() == null && m.GetComponentInParent<Carriable>() == null && m.GetComponentInParent<FarmAnimal>() == null && m.GetComponentInParent<Actor>() == null))
        {
            Vector3 at = t.transform.position; int sides = 0; asked++;
            for (int k = 0; k < 8; k++) for (float r = 0.8f; r <= 4f; r += 0.4f) if (reached(at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * r)) { sides++; break; }
            if (sides == 0) lost.Add(t.GetType().Name + " " + t.name + " " + V(at)); else if (sides < 4) Note(t.GetType().Name + " " + t.name + ": " + sides + " sides of 8");
        }
        Note(asked + " work spots, " + lost.Count + " cannot be walked up to: " + string.Join("; ", lost.Take(8).ToArray()));

        // the well on foot from the west, the way the smoke run came
        var well = FindAnyObjectByType<WellController>(); if (well != null) { Put(new Vector3(-33.5f, 0f, 29.9f)); yield return Game(0.5f); yield return Walk(well.transform.position, 3.2f, 60f); Note("walk to the well: " + walkOk + " at " + V(Body.position)); Expect(walkOk, "the well is not reached on foot from the west"); }
        yield return Shot("well_reached");

        // hung up at the shade tree: Unstuck sets the player on ground that leads on
        Vector3 hung = new Vector3(-10.5f, w.TerrainY(new Vector3(-10.5f, 0f, 21.3f)) + 0.45f, 21.3f); var cc = Body.GetComponent<CharacterController>(); cc.enabled = false; Body.position = hung; cc.enabled = true; Physics.SyncTransforms(); yield return Frames(3);
        Expect(StuckRescue.Unstuck(), "Unstuck did nothing"); yield return Game(0.5f); Note("unstuck to " + V(Body.position)); Expect(reached(Body.position), "Unstuck left the player in a pocket");
        yield return FxLook(new Vector3(-10.5f, 0f, 16f), new Vector3(-10.5f, 0.5f, 23f), "shade_tree");

        // hives and pallets
        var hive = HiveFarm.Instance; if (hive != null)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            typeof(HiveFarm).GetProperty("Hives").SetValue(hive, 4); typeof(HiveFarm).GetMethod("SyncHives", flags).Invoke(hive, null); yield return Game(1.5f);
            var h = FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Hive 1");
            if (h != null) yield return Tour("beehives", h.position + new Vector3(3f, 1.7f, -3f), h.position + Vector3.up * 0.5f); else Note("no beehive model");
        }
        var pallet = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name == "Props/Pallet" || x.name == "Pallet stand").OrderBy(x => Flat(x.position, farm)).FirstOrDefault();
        if (pallet != null) yield return Tour("pallets", pallet.position + new Vector3(2.8f, 1.8f, -2.8f), pallet.position + Vector3.up * 0.4f); else Note("no pallet");

        // house furniture, set out in a row
        if (Buildings.Instance != null)
        {
            Vector3 row = farm + new Vector3(-30f, 0f, -30f); Put(row); w.StreamNow(row); yield return Game(1f); string[] ids = { "majlis_seat", "coffee_table", "carpet", "bed", "chest", "hearth", "oven", "workbench", "loom", "water_jar", "plant_pot", "lamp_stand" };
            for (int i = 0; i < ids.Length; i++) { var def = BuildData.Find(ids[i]); if (def == null) { Note("no piece " + ids[i]); continue; } Vector3 at = row + new Vector3((i % 6) * 2.6f, 0f, (i / 6) * 3f); at.y = w.TerrainY(at); Buildings.Instance.Site.Put(new BuildPiece { uid = 990000 + i, def = def, pos = at, grounded = true }); }
            yield return Game(1.5f); Vector3 mid = row + new Vector3(6.5f, 0f, 1.5f); mid.y = w.TerrainY(mid);
            yield return Tour("furniture_front", mid + new Vector3(-3f, 3.2f, -6.5f), mid); yield return Tour("furniture_near", mid + new Vector3(3f, 2f, 4.5f), mid + new Vector3(2f, 0f, 0f));
        }

        // the farm truck into the weak fence
        var fence = WorldBreak.All.Where(b => b != null && b.kind == Smash.Kind.Fence && !b.broken).OrderBy(b => Flat(b.transform.position, farm)).FirstOrDefault(); var truck = FarmTruck.Instance;
        if (truck != null)
        {
            if (fence == null) Note("no breakable fence");
            else
            {
                Vector3 f = fence.transform.position, across = fence.transform.forward; across.y = 0f; across.Normalize(); Put(f + across * 14f); w.StreamNow(f); yield return Game(1f);
                truck.RescueTo(Build.OnGround(f - across * 7f), Quaternion.LookRotation(across).eulerAngles.y); yield return Game(1f);
                yield return Tour("fence_before", f - across * 5f + Vector3.Cross(Vector3.up, across) * 5f + Vector3.up * 2.2f, f);
                var speed = typeof(Vehicle).GetProperty("Speed"); Put(truck.transform.position + Vector3.Cross(Vector3.up, across) * 2.5f); truck.Interact(); yield return Game(0.5f); Expect(Vehicle.Current == truck, "not in the truck");
                for (int i = 0; i < 25 && !fence.broken; i++) { speed.SetValue(truck, 8f); yield return Game(0.1f); }
                yield return Tour("fence_hit", f - across * 5f + Vector3.Cross(Vector3.up, across) * 5f + Vector3.up * 2.2f, f); Note("fence broken by the truck: " + fence.broken + ", truck at " + V(truck.transform.position));
                speed.SetValue(truck, 0f); if (Vehicle.Current == truck) truck.Exit(); yield return Game(0.5f);
            }
        }

        // the bee box by the flowers, and what the barber, phone and building shops show
        var box = FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Bee box");
        if (box != null) { Put(box.position + box.parent.right * 2.5f); w.StreamNow(box.position); yield return Game(1f); yield return Tour("bee_box", box.position + box.parent.right * 3f + box.parent.forward * 2f + Vector3.up * 0.6f, box.position); }
        foreach (var shop in new[] { "Barber", "Mobile phones", "Hardware" })
        {
            if (w.Town == null) { var t = w.Layout.Pois.First(k => k.kind == PoiKind.Town); Put(t.arrival); w.StreamNow(t.arrival); yield return Game(3f); }
            var lot = w.Town == null ? null : w.Town.plan.lots.FirstOrDefault(l => l.nameEn == shop); if (lot == null) { Note("no " + shop); continue; }
            Vector3 front = w.Town.root.TransformPoint(lot.P(0f, 1.6f, lot.d * 0.5f)), eye = w.Town.root.TransformPoint(lot.P(1.5f, 1.8f, lot.d * 0.5f + 4.5f)); Put(eye); w.StreamNow(front); yield return Game(2f);
            yield return Tour("shop_" + shop.Replace(" ", "_"), eye, front);
        }

        if (w.Layout.Delta) yield break;
        // cliffs, the wadi dam and the marqab road
        foreach (var p in w.Layout.Pois.Where(k => k.kind == PoiKind.Marqab || k.kind == PoiKind.WadiDam))
        {
            Put(p.arrival); w.StreamNow(p.arrival); yield return Game(5f); yield return Tour(p.id, w.OnGround(p.arrival, 1.7f), w.OnGround(p.pos, 1f));
        }
        var up = new Vector3(-1599f, 0f, 246f); Put(up); w.StreamNow(up); yield return Game(5f);
        yield return Tour("marqab_climb", w.OnGround(up, 2.5f), w.OnGround(new Vector3(-1599f, 0f, 262f), 2f)); yield return Tour("marqab_side", w.OnGround(new Vector3(-1588f, 0f, 240f), 6f), w.OnGround(new Vector3(-1600f, 0f, 258f), 1f));
        bool cliff = false; for (float x = -900f; x > -1950f && !cliff; x -= 6f) { var p = w.OnGround(w.Layout.Center + new Vector3(x, 0f, 100f)); if (w.GroundY(p + Vector3.left * 6f) - p.y > 7f) { cliff = true; Put(p); w.StreamNow(p); yield return Game(5f); yield return Tour("cliff", p + new Vector3(30f, 2f, 0f), p + new Vector3(-12f, 14f, 6f)); } }
    }
}
#endif
