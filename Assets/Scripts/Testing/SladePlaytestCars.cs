#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Linq;
using UnityEngine;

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
            tr.Attach(k); yield return Game(2.5f); var go = tr.Visual(k); var im = go != null ? go.GetComponent<ImplementModel>() : null; Expect(im != null, k + " is still the old block shape");
            yield return Tour("implement_" + k + "_up", Eye(tr.transform, 8f, 145f), Mid(tr.transform) - tr.transform.forward * 2.5f);
            tr.ToggleLower(); yield return Game(4f); yield return Tour("implement_" + k + "_down", Eye(tr.transform, 8f, 145f), Mid(tr.transform) - tr.transform.forward * 2.5f);
            yield return Tour("implement_" + k + "_side", Eye(tr.transform, 9f, 90f), Mid(tr.transform) - tr.transform.forward * 2.5f);
        }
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
