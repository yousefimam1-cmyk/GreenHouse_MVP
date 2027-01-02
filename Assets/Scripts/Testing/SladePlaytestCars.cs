#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario cars: every vehicle and machine model stood on open ground, measured against its catalogue entry and
/// photographed from the front, the side and behind; dirty and repainted; as traffic; the implements on the tractor.</summary>
public partial class SladePlaytest
{
    private IEnumerator CarParkBody()
    {
        yield return CloseAll(); Pace(0.05f, 4);
        Vector3 at = DeliveryZone.LoadingBay.transform.position + new Vector3(26f, 0f, -26f);
        for (float r = 20f; r < 120f; r += 10f) { bool ok = false; for (int k = 0; k < 12 && !ok; k++) { var q = DeliveryZone.LoadingBay.transform.position + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * r; if (StuckRescue.Clear(Build.OnGround(q), 9f)) { at = Build.OnGround(q); ok = true; } } if (ok) break; }
        foreach (var d in VehicleCatalogue.All)
        {
            if (!VehicleModel.Exists(d)) { Note(d.id + ": no model file, stand-in"); continue; }
            if (d.IsTrailer)
            {
                var tow = CatalogueVehicle.Create(VehicleCatalogue.Find("pickup_double"), "park_tow", at, 30f); var tl = VehicleTrailer.Create(d, "park_" + d.id, at - tow.transform.forward * 7f, 30f); yield return Game(1f);
                yield return Tour(d.id + "_alone", Eye(tl.transform, d.length, 35f), Mid(tl.transform)); tow.Hitch(tl); yield return Game(2f); Expect(tl.Tow == tow && tl.Jockey > 0.3f, "the trailer is not hitched");
                yield return Tour(d.id + "_hitched_side", Eye(tl.transform, d.length + 2f, 90f), Mid(tl.transform)); yield return Tour(d.id + "_hitched_back", Eye(tl.transform, d.length, 215f), Mid(tl.transform)); Destroy(tl.gameObject); Destroy(tow.gameObject); yield return null; continue;
            }
            var v = CatalogueVehicle.Create(d, "park_" + d.id, at, 30f); yield return Game(1.2f);
            Measure(v.Look, d, v.transform, v.rideHeight); CheckWheels(v, d.id);
            yield return Round(d.id, v.transform, d.length);
            if (d.id == "pickup_double" || d.id == "sedan_old")
            {
                var w = VehicleWear.Of(v); w.Tick(1400f, 1f, DriveSurface.Sand, false, false, false); w.Tick(330f, 1f, DriveSurface.WetField, true, false, false); w.Refresh();
                yield return Tour(d.id + "_dirty", Eye(v.transform, d.length, 35f), Mid(v.transform)); w.Wash();
                if (v.Look.atlas != null) { v.Look.atlas.SetPaint(VehicleConfig.PaintColors[2]); Note(d.id + ": atlas painted " + v.Look.atlas.Bakes + " times"); } yield return Tour(d.id + "_green", Eye(v.transform, d.length, 35f), Mid(v.transform));
            }
            Destroy(v.gameObject); yield return null;
        }
        foreach (var id in new[] { "sedan_old", "suv", "microbus" })
        {
            var d = VehicleCatalogue.Find(id); var root = new GameObject("street"); root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 30f, 0f));
            var t = TrafficVehicle.Create(root.transform, d, TrafficVehicle.ColourOf(d, "najd", 5)); for (int i = 0; i < 10; i++) { t.Drive(4f, 20f, true, 1, 0.05f); yield return null; }
            yield return Tour("traffic_" + id, Eye(t.transform, d.length, 35f), Mid(t.transform)); Destroy(root);
        }
        var tr = Tractor.Instance; tr.RescueTo(at, 30f); yield return Game(1f);
        foreach (var k in new[] { Implement.Plow, Implement.Seeder, Implement.Cultivator })
        {
            var yard = tr.Visual(k); if (yard != null) yard.transform.SetPositionAndRotation(tr.HitchPoint - tr.transform.forward * 1.6f + tr.transform.right * 0.6f, Quaternion.Euler(0f, tr.Yaw + 12f, 0f)); tr.Attach(k); yield return Game(2.5f); var go = tr.Visual(k); var im = go != null ? go.GetComponent<ImplementModel>() : null; Expect(im != null, k + " is still the old block shape");
            yield return Tour("implement_" + k + "_up", Eye(tr.transform, 8f, 145f), Mid(tr.transform) - tr.transform.forward * 2.5f);
            tr.ToggleLower(); yield return Game(4f); yield return Tour("implement_" + k + "_down", Eye(tr.transform, 8f, 145f), Mid(tr.transform) - tr.transform.forward * 2.5f);
            yield return Tour("implement_" + k + "_side", Eye(tr.transform, 9f, 90f), Mid(tr.transform) - tr.transform.forward * 2.5f);
        }
    }

    /// <summary>Scenario carlook: the farm pickup from close by, its cab, and at night with the lamps on.</summary>
    private IEnumerator PickupLookBody()
    {
        yield return CloseAll(); Pace(0.05f, 4);
        Vehicle v = FarmTruck.Instance; var t = v.transform; var c = WorldClock.Instance;
        foreach (var night in new[] { false, true })
        {
            c.ApplyRemote(c.Day, night ? 0.9f : 0.45f, Weather.Sunny); yield return Game(4f);
            string n = night ? "night" : "day"; Vector3 mid = t.position + Vector3.up * 0.9f;
            if (night) { yield return Use(v, "pickup"); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the pickup"); yield return Game(1f); yield return Until(() => !CutsceneDirector.Busy, 30f, "the driving cutscene to end"); }
            yield return Tour("look_" + n + "_front", mid + t.rotation * new Vector3(2.9f, 0.7f, 4.3f), mid);
            yield return Tour("look_" + n + "_rear", mid + t.rotation * new Vector3(-2.9f, 1.1f, -4.6f), mid);
            if (!night)
            {
                yield return Tour("look_day_wheel", mid + t.rotation * new Vector3(2.4f, 0f, 1.6f), mid + t.rotation * new Vector3(0.7f, -0.3f, 1.3f));
                yield return Use(v, "pickup"); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the pickup"); yield return Game(1.5f); if (CutsceneDirector.Busy) { yield return Press(Key.Enter); yield return Until(() => !CutsceneDirector.Busy, 30f, "the driving cutscene to end"); } yield return Shot("look_day_seat");
            }
            yield return CabShot("look_" + n);
            yield return Press(Key.E); yield return Game(1f);
        }
    }

    private IEnumerator CabShot(string n)
    {
        yield return Press(Key.C); yield return Press(Key.C); yield return Game(0.5f); Hold(Key.W, true); yield return Game(1.6f); yield return Shot("cab_" + n); ReleaseAll();
        var rig = Vehicle.Current != null ? Vehicle.Current.CameraRig : null; Note("cab " + n + ": " + (rig != null && rig.CabNow != null ? rig.CabNow.Mirrors + " mirrors, live " + rig.CabNow.LivePictures + ", needle " + rig.CabNow.SpeedNeedle.ToString("F2") : "no dials"));
        Hold(Key.Space, true); yield return Game(1.2f); ReleaseAll(); yield return Press(Key.C); yield return Press(Key.C); yield return Game(0.5f);
    }

    /// <summary>The combine at work: ripe wheat, header down, cut a strip, unload into the pickup; hitching seen half way; a hired driver by J.</summary>
    private IEnumerator CombineBody()
    {
        yield return CloseAll(); var ff = FarmFields.Instance; var f = ff.Fields[0];
        System.Action<FieldTool, string> all = (tool, crop) => { for (float x = -f.width * 0.5f + 1f; x < f.width * 0.5f; x += 2f) { var ctx = ff.NewContext(tool, false); if (crop != null) ctx.crop = crop; ff.Work(tool, f.center + f.Rotation * new Vector3(x, 0f, -f.depth * 0.5f - 1f), f.center + f.Rotation * new Vector3(x, 0f, f.depth * 0.5f + 1f), 2.01f, false, true, ctx); } };
        all(FieldTool.Plough, null); all(FieldTool.Seeder, "wheat");
        for (int i = 0; i < f.Cells; i++) if (f.crop[i] != 0) { f.Set(FieldLayer.Growth, i, 1f); f.SetFlag(i, CellFlags.Withered, false); f.Touch(i); }
        ff.Tank.kg = 0f; yield return Game(3f);
        // drive in from the side of the field where nothing stands
        float into = f.yaw; Vector3 from = f.center;
        for (int k = 0; k < 4; k++) { float half = (k % 2 == 0 ? f.depth : f.width) * 0.5f + 5.5f; Vector3 q = f.center - Quaternion.Euler(0f, f.yaw + k * 90f, 0f) * Vector3.forward * half; if (k > 0 && !StuckRescue.Clear(Build.OnGround(q), 4.5f)) continue; from = q; into = f.yaw + k * 90f; if (StuckRescue.Clear(Build.OnGround(q), 4.5f)) break; }
        Note("field " + f.width + " x " + f.depth + ", combine starts at " + from + " heading " + into);
        var c = (CombineVehicle)CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "park_combine_work", from, into); yield return Game(1.5f);
        yield return Use(c, "combine"); yield return Until(() => Vehicle.Current == c, 10f, "sitting in the combine"); if (CutsceneDirector.Busy) yield return Film("combine"); yield return Game(1f); yield return Shot("combine_seat");
        yield return Press(Key.V); yield return Game(2.5f); Expect(c.HeaderDown, "V does not lower the header"); yield return Shot("combine_header_down");
        Hold(Key.W, true); yield return Game(4f); yield return Shot("combine_cutting"); yield return Press(Key.C); yield return Press(Key.C); yield return Game(1f); yield return Shot("combine_cab"); yield return Press(Key.C); yield return Press(Key.C); yield return Game(2f); ReleaseAll();
        Note("combine: " + c.CellsCut + " cells cut, tank " + ff.Tank.kg.ToString("F0") + " kg, last obstacle " + (c.LastObstacle != null ? NetIds.Path(c.LastObstacle.transform) : "-")); Expect(c.CellsCut > 0 && ff.Tank.kg > 1f, "the combine cut nothing");
        Hold(Key.Space, true); yield return Game(2f); ReleaseAll(); if (CutsceneDirector.Busy) yield return Film("first_harvest"); yield return Press(Key.V); var truck = FarmTruck.Instance; truck.RescueTo(c.transform.position - c.transform.right * 4.5f - c.transform.forward * 1f, c.Yaw); float before = truck.CargoWeight;
        yield return Game(2.5f); if (CutsceneDirector.Busy) { yield return Film("first_harvest"); yield return Game(2.5f); } yield return Shot("combine_unloading"); yield return Tour("combine_unloading_side", truck.transform.position - truck.transform.right * 5.5f - truck.transform.forward * 4f + Vector3.up * 3f, truck.transform.position + Vector3.up * 1.4f); yield return Game(5f); Note("on the truck: " + (truck.CargoWeight - before).ToString("F0") + " kg, left " + ff.Tank.kg.ToString("F0")); Expect(truck.CargoWeight > before, "the combine does not unload into the truck");
        yield return Tour("combine_heap", truck.transform.position - truck.transform.forward * 4.2f + Vector3.up * 3.2f, truck.transform.position + Vector3.up * 0.8f); Note("bed heap " + (truck.OwnBed != null ? truck.OwnBed.HeapTop.ToString("F2") : "none") + " m, tank size " + ff.Tank.capacity.ToString("F0"));
        yield return Press(Key.E); yield return Game(1f); yield return Tour("combine_work_front", Eye(c.transform, 9f, 35f), Mid(c.transform)); Destroy(c.gameObject);
        var tr = Tractor.Instance; tr.RescueTo(f.center - f.Rotation * Vector3.forward * (f.depth * 0.5f + 4f), f.yaw); yield return Game(1f); yield return Use(tr, "tractor"); yield return Until(() => Vehicle.Current == tr, 10f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor"); yield return CabShot("tractor"); yield return Press(Key.J); yield return Game(1f);
        Expect(Vehicle.Current == null, "J does not hand the tractor to a driver"); Note("driver: " + (FieldDriver.Instance != null && FieldDriver.Instance.Active ? FieldDriver.Instance.Tool + ", " + FieldDriver.Instance.Now : "none")); yield return Game(8f);
        yield return Tour("driver_working", Eye(tr.transform, 9f, 145f), Mid(tr.transform)); yield return Game(4f); yield return Tour("driver_working_side", Eye(tr.transform, 9f, 90f), Mid(tr.transform));
        for (int k = 0; k < 150 && FieldDriver.Instance.Active; k++) { yield return Game(1f); if (k == 25 || k == 50) { yield return Tour("driver_rows_" + k, f.center + f.Rotation * new Vector3(-16f, 17f, -12f), f.center); Pace(0.05f, 10); } }
        Note("driver done: " + (!FieldDriver.Instance.Active) + ", " + FieldDriver.Instance.LastCoverage.ToString("P0") + ", put on the row " + FieldDriver.Instance.Rescues + " times " + FieldDriver.Instance.LastRescue); Expect(!FieldDriver.Instance.Active && FieldDriver.Instance.LastCoverage > 0.97f, "the hired driver left some of the field"); FieldDriver.Dismiss(null);
        yield return Tour("driver_finished", f.center + f.Rotation * new Vector3(-16f, 17f, -12f), f.center);
        truck.RescueTo(f.center + f.Rotation * new Vector3(0f, 0f, 14f), f.yaw); yield return Game(1f); yield return Use(truck, "truck"); yield return Until(() => Vehicle.Current == truck, 10f, "sitting in the pickup"); if (CutsceneDirector.Busy) yield return Film("pickup"); yield return CabShot("pickup"); yield return Press(Key.E); yield return Game(1f);
    }

    private static Vector3 Mid(Transform t) => t.position + Vector3.up * 0.5f;
    private static Vector3 Eye(Transform t, float len, float side) => t.position + Quaternion.Euler(0f, t.eulerAngles.y + side, 0f) * Vector3.forward * (len * 1.05f + 1.6f) + Vector3.up * 1.5f;

    private IEnumerator Round(string id, Transform t, float len)
    {
        yield return Tour(id + "_front", Eye(t, len, 35f), Mid(t)); yield return Tour(id + "_side", Eye(t, len, 90f), Mid(t)); yield return Tour(id + "_back", Eye(t, len, 215f), Mid(t));
    }

    /// <summary>Size, axes and parts of an imported model in the notes; wrong ones fail the step.</summary>
    private void Measure(VehicleModel m, VehicleDef d, Transform t, float ride)
    {
        Bounds b = default; bool first = true;
        foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled && VehicleSkin.LodOf(r.name) == 0) { var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; var mb = f.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var p = t.InverseTransformPoint(r.transform.TransformPoint(mb.min + Vector3.Scale(mb.size, new Vector3(i & 1, i >> 1 & 1, i >> 2)))); if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p); } }
        Note(d.id + ": size " + b.size.ToString("F2") + " centre " + b.center.ToString("F2") + " wants " + d.width.ToString("F2") + " x " + d.height.ToString("F2") + " x " + d.length.ToString("F2") + ", wheels " + string.Join(" ", m.wheels.Select(w => w.name + t.InverseTransformPoint(w.position).ToString("F2"))) + ", doors " + m.doors.Count + ", lamps " + string.Join("/", m.lamps.Keys) + ", cab " + (m.Anchor("cabcam") != null ? t.InverseTransformPoint(m.Anchor("cabcam").position).ToString("F2") : "-") + ", LODs " + m.root.GetComponentsInChildren<LODGroup>().Count(g => g.enabled));
        Expect(Mathf.Abs(b.size.z - d.length) < d.length * 0.25f + (d.kind == "combine" ? 3f : 0.5f) && b.size.y < d.height * 1.4f, d.id + " has the wrong size or lies on its side: " + b.size.ToString("F2"));
        Expect(Mathf.Abs(b.min.y + ride) < 0.15f, d.id + " stands " + (b.min.y + ride).ToString("F2") + " m off the ground"); Expect(m.wheels.Count >= 2, d.id + " has " + m.wheels.Count + " wheels");
        var tex = m.root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && VehicleSkin.LodOf(r.name) == 0 && r.name.StartsWith("Body")).Select(r => r.sharedMaterial).FirstOrDefault(x => x != null); Expect(tex != null && Rp.GetBaseMap(tex) != null, d.id + " is untextured: " + (tex != null ? tex.name : "no material"));
        var front = m.wheels.FirstOrDefault(w => w.name.ToLowerInvariant().Contains("front")); if (front != null) Expect(t.InverseTransformPoint(front.position).z > 0f, d.id + " faces backwards");
    }
}
#endif
