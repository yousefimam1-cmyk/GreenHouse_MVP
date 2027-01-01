#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Robot: the prepared start of a new farm, and the look of field work on a hectare.</summary>
public partial class SladePlaytest
{
    private IEnumerator StartBody()
    {
        yield return CloseAll(); var t = Tractor.Instance; var mm = MissionManager.Instance; Expect(StartPlots.Active, "the three plots were not prepared"); Note("first goal " + (mm.Current != null ? mm.Current.id : "-") + ", tractor at " + t.transform.position + ", " + Flat(Body.position, t.transform.position).ToString("F0") + " m from the start");
        var f = FarmFields.Instance.Find(2); var ripe = FarmFields.Instance.Find(1); Vector3 fw = f.Rotation * Vector3.forward, right = f.Rotation * Vector3.right;
        yield return Tour("start_plots", (f.center + ripe.center) * 0.5f - fw * 17f + Vector3.up * 7f, (f.center + ripe.center) * 0.5f);
        float t0 = Time.time; yield return Use(t, "tractor", "start_tractor"); yield return Until(() => Vehicle.Current == t, 10f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor"); Note("on the tractor after " + (Time.time - t0).ToString("F0") + " game seconds of walking");
        yield return Game(1.5f); yield return Shot("start_goal_plough", 4);
        for (int k = 0; k < 3; k++)
        {
            var field = k == 2 ? ripe : f; float mid = k == 0 ? -field.width * 0.25f : k == 1 ? field.width * 0.25f : 0f, wide = k == 2 ? field.width : field.width * 0.5f, lane = Mathf.Max(1.6f, FarmTools.Width(t.ActiveImplement) - 0.5f), half = field.depth * 0.5f; int dir = 1;
            yield return Until(() => k == 0 || t.ActiveImplement == (k == 1 ? Implement.Seeder : Implement.Harvester), 12f, "the next implement on the hitch"); lane = Mathf.Max(1.6f, FarmTools.Width(t.ActiveImplement) - 0.5f);
            for (float x = mid - wide * 0.5f + lane * 0.4f; x < mid + wide * 0.5f && StartPlots.Share(k) < 85f; x += lane, dir = -dir)
            {
                Vector3 c = field.center + right * x; yield return Drive(c - fw * (half + 7f) * dir, 3f, 50f, 5f); if (!t.ImplementLowered) { yield return Press(Key.V); yield return Game(0.4f); }
                yield return Drive(c, 2.5f, 25f, 4f); if (x < mid - wide * 0.5f + lane) yield return Shot("start_work_" + k); yield return Drive(c + fw * (half + 5f) * dir, 3f, 30f, 4f);
            }
            Note("plot " + k + ": " + StartPlots.Share(k).ToString("F0") + "%"); Expect(StartPlots.Share(k) >= 80f, "plot " + k + " is not done"); yield return Game(2f); if (CutsceneDirector.Busy) yield return Film("plot");
        }
        yield return Shot("start_after"); Note("goal now " + (mm.Current != null ? mm.Current.id : "-") + " after " + (Time.time - t0).ToString("F0") + " game seconds"); Expect(mm.Current != null && mm.Current.type == "deliverKg", "the chain did not reach the sale");
        yield return Tour("start_plots_after", (f.center + ripe.center) * 0.5f - fw * 17f + Vector3.up * 7f, (f.center + ripe.center) * 0.5f);
    }

    private IEnumerator FieldLookBody()
    {
        yield return CloseAll(); var ow = OpenWorld.Instance; var ff = FarmFields.Instance; var p = ow.Layout.Parcels.Find(q => q.id == "land_north"); EconomyManager.Instance.AddMoney(50000000); Expect(WorldLand.Instance.Buy(p), "the hectare cannot be bought"); var f = WorldLand.Instance.FieldOf(p); Need(f != null, "no field on the bought land");
        yield return Teleport(ow.OnGround(f.center - f.Rotation * Vector3.forward * (f.depth * 0.5f + 8f)), 0.5f, "the hectare"); byte wheat = FcData.CropIndex("wheat");
        // the whole hectare under wheat: just before and after a stage, turning ripe, ripe from the ground and from the air
        Vector3 near0 = f.center - f.Rotation * Vector3.forward * (f.depth * 0.5f), fw0 = f.Rotation * Vector3.forward;
        foreach (float g in new[] { 0.7f, 0.85f, 0.9f, 0.94f, 0.97f, 1f })
        {
            for (int i = 0; i < f.Cells; i++) { f.crop[i] = wheat; f.ground[i] = (byte)Ground.Sown; f.Set(FieldLayer.Growth, i, g); f.Set(FieldLayer.Moisture, i, 0.25f); f.Set(FieldLayer.Weeds, i, 0.03f); f.stones[i] = 0; f.Touch(i); }
            yield return Game(2f); yield return Tour("grow_" + Mathf.RoundToInt(g * 100f), near0 - fw0 * 4f + Vector3.up * 1.7f, near0 + fw0 * 16f + Vector3.up * 0.6f); yield return Tour("grow_air_" + Mathf.RoundToInt(g * 100f), near0 - fw0 * 34f + Vector3.up * 32f, f.center);
        }
        foreach (float up in new[] { 25f, 70f, 160f }) { yield return Tour("hectare_ripe_air_" + up, near0 - fw0 * up * 1.2f + Vector3.up * up, f.center); Note("ripe hectare from " + up + " m up: " + FarmFieldRenderer.Instance.DrawnLastFrame + " plants, " + FarmFieldRenderer.Instance.TrianglesLastFrame + " triangles of " + FarmFieldRenderer.Instance.InstanceCount + " plants"); }
        for (int i = 0; i < f.Cells; i++)
        {   // six strips across: stubble, ploughed, cultivated, sown, young, ripe (the ripe one is the widest)
            float u = (i % f.cols) / (float)f.cols; int s = u < 0.13f ? 0 : u < 0.26f ? 1 : u < 0.39f ? 2 : u < 0.52f ? 3 : u < 0.62f ? 4 : 5; f.crop[i] = (byte)(s >= 3 ? wheat : 0); f.Set(FieldLayer.Growth, i, s == 5 ? 1f : s == 4 ? 0.45f : 0f); f.Set(FieldLayer.Moisture, i, 0.25f); f.Set(FieldLayer.Weeds, i, 0.03f); f.stones[i] = 0;
            f.ground[i] = (byte)(s == 0 ? Ground.Stubble : s == 1 ? Ground.Ploughed : s == 2 ? Ground.Cultivated : Ground.Sown); f.SetFlag(i, CellFlags.Residue, s == 0); f.SetFlag(i, CellFlags.Withered, false); f.Touch(i);
        }
        f.plantedCrop = "wheat"; yield return Game(4f); Note("field " + f.width + " x " + f.depth + " m, ridges " + f.View.Ridges); Vector3 fw = f.Rotation * Vector3.forward, right = f.Rotation * Vector3.right, near = f.center - fw * (f.depth * 0.5f);
        yield return Tour("field_states_high", near - fw * 14f + Vector3.up * 26f, f.center - fw * 10f); yield return Tour("field_states_low", near - fw * 5f - right * 22f + Vector3.up * 2.2f, near + fw * 14f - right * 26f); yield return Tour("field_edge", near - fw * 6f + right * 2f + Vector3.up * 1.8f, near + fw * 12f + right * 12f);
        Vector3 lane = right * (f.width * 0.5f - 1.6f); var c = (CombineVehicle)CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "park_combine_look", near - fw * 8f + lane, f.yaw); yield return Game(1.5f); yield return Use(c, "combine"); yield return Until(() => Vehicle.Current == c, 10f, "sitting in the combine"); if (CutsceneDirector.Busy) yield return Film("combine");
        yield return Press(Key.V); yield return Game(2.5f); Hold(Key.W, true); yield return Game(9f); yield return Shot("hectare_cutting"); yield return Tour("hectare_cutting_side", Eye(c.transform, 9f, 40f) + Vector3.up * 1.5f, Mid(c.transform)); yield return Tour("hectare_cutting_back", Eye(c.transform, 9f, 160f) + Vector3.up * 2.5f, Mid(c.transform)); yield return Game(4f); yield return Shot("hectare_cutting_far");
        ReleaseAll(); yield return Game(2f); if (CutsceneDirector.Busy) yield return Film("first_harvest"); yield return Tour("hectare_straw_row", c.transform.position - fw * 14f - right * 5f + Vector3.up * 3.2f, c.transform.position - fw * 4f); Note("combine cut " + c.CellsCut + " cells"); yield return Press(Key.E); yield return Game(1f); Destroy(c.gameObject);
        // the plough: dry from the stubble side, then in soaked soil
        var t = Tractor.Instance; for (int k = 0; k < 2; k++)
        {
            float x = -f.width * 0.5f + 3f + k * 4f; if (k == 1) for (int i = 0; i < f.Cells; i++) { f.Set(FieldLayer.Moisture, i, 0.95f); f.Touch(i); }
            t.RescueTo(near + right * (x + f.width * 0f) - fw * 6f, f.yaw); yield return Game(1f); if (Vehicle.Current != t) { yield return Use(t, "tractor"); yield return Until(() => Vehicle.Current == t, 10f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor"); }
            if (t.ActiveImplement != Implement.Plow) t.Attach(Implement.Plow); if (!t.ImplementLowered) yield return Press(Key.V); yield return Game(1f); Hold(Key.W, true); yield return Game(6f); string w = k == 0 ? "dry" : "wet";
            yield return Shot("plough_" + w); yield return Tour("plough_" + w + "_side", Eye(t.transform, 8f, 140f) + Vector3.up * 0.8f, Mid(t.transform) - fw * 2f); ReleaseAll(); yield return Game(1.5f); if (t.ImplementLowered) yield return Press(Key.V);
            // out of the field over the other strips: the prints
            Vector3 from = f.center + right * (f.width * (0.08f - 0.03f * k)); t.RescueTo(from - fw * 20f, f.yaw + 20f); yield return Game(0.6f); Hold(Key.W, true); yield return Game(5f); ReleaseAll(); yield return Tour("wheel_marks_" + w, t.transform.position - t.transform.forward * 13f + Vector3.up * 2.4f + right * 2f, t.transform.position - t.transform.forward * 5f);
        }
        t.RescueTo(near - fw * 14f, f.yaw + 90f); yield return Game(0.6f); Hold(Key.W, true); yield return Game(5f); ReleaseAll(); yield return Tour("wheel_marks_land", t.transform.position - t.transform.forward * 13f + Vector3.up * 2.4f + fw * 2f, t.transform.position - t.transform.forward * 5f);
        if (Vehicle.Current != null) yield return Press(Key.E);
        for (int k = 0; k < 4; k++) { HdrpLook.CloudLook = k; HdrpLook.Instance.SyncExposure(); yield return Game(1.5f); yield return Tour("sky_" + k, near - fw * 30f + Vector3.up * 3f, near - fw * 130f + Vector3.up * 32f); }
        HdrpLook.CloudLook = 2; HdrpLook.Instance.SyncExposure();
        // the farm road, its bend round the farm and the end of a track
        foreach (var r in ow.Layout.Roads) if (r.name == "farmroad" && r.path.Count > 30) { int k = r.path.Count - 12; Vector3 a = ow.OnGround(r.path[k - 10]), b = ow.OnGround(r.path[k]); yield return Tour("farm_road_bend", a + Vector3.up * 4f, b); a = ow.OnGround(r.path[8]); b = ow.OnGround(r.path[0]); yield return Tour("farm_road_junction", a + Vector3.up * 5f, b); break; }
        yield return Tour("land_track_end", ow.OnGround(p.center + p.rot * new Vector3(6f, 0f, p.HalfExtents.y + 22f)) + Vector3.up * 3.5f, ow.OnGround(p.center + p.rot * new Vector3(0f, 0f, p.HalfExtents.y + 4f)));
        foreach (var q in ow.Layout.Pois) if (q.kind == PoiKind.Silo || q.kind == PoiKind.Gin || q.kind == PoiKind.Port || q.kind == PoiKind.RiceMill || q.kind == PoiKind.Dealer) { Vector3 o = ow.OnGround(q.pos), z = Quaternion.Euler(0f, q.yaw, 0f) * Vector3.forward; yield return Tour("front_" + q.id, o + z * 16f + Vector3.up * 3f, o - z * 14f + Vector3.up * 4f); }
        yield return Tour("home_yard_high", new Vector3(-34f, 24f, 74f), new Vector3(4f, 0f, 22f)); yield return Tour("home_track", new Vector3(1f, 2.6f, 9f), new Vector3(0f, 0f, -20f)); yield return Tour("home_sheds", new Vector3(2f, 2.4f, 34f), new Vector3(-12f, 1f, 54f)); yield return Tour("home_sheds_east", new Vector3(4f, 2.4f, 36f), new Vector3(18f, 1f, 54f));
    }
}
#endif
