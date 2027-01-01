#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenario fields: the whole field chain in the real picture. A hired driver ploughs, a crop grows, the combine cuts it and
/// pours into the truck, the truck tips at the silo, bales, a basin that fills from its gate, the job board, the driver's own view back.</summary>
public partial class SladePlaytest
{
    private IEnumerator FieldsBody()
    {
        yield return CloseAll(); Pace(0.05f, 4);
        var ff = FarmFields.Instance; var eco = EconomyManager.Instance; var t = Tractor.Instance; var f = ff.Fields[0];
        eco.AddMoney(60000); eco.AddSeeds("wheat", 10); ff.SetSowCrop("wheat"); t.Refuel(500f);
        Vector3 side = f.center + f.Rotation * new Vector3(-13f, 5.5f, -11f), low = f.center + f.Rotation * new Vector3(-8f, 1.7f, -10f);
        Note("field cells " + f.Cells + " of " + f.cellSize + " m");

        var d = FieldDriver.Ensure(); string why = d.Hire(f, FieldTool.Plough); Expect(why == null, "driver refuses: " + why);
        float t0 = Time.time; bool half = false; int left;
        while (d.Active && Time.time - t0 < 260f)
        {
            yield return Game(1f); float done = FieldWork.Done(f, FieldTool.Plough, null, out left);
            if (!half && done > 0.3f) { half = true; yield return Tour("driver_ploughs", side, f.center); yield return Tour("driver_ploughs_low", low, t.transform.position + Vector3.up); Pace(0.05f, 4); }
        }
        Note("driver: " + FieldWork.Done(f, FieldTool.Plough, null, out left).ToString("P0") + " in " + (Time.time - t0).ToString("F0") + " s, put on the line " + d.Rescues + " times");
        Expect(!d.Active && FieldWork.Done(f, FieldTool.Plough, null, out left) > 0.95f, "driver did not finish the field"); FieldDriver.Dismiss(null);
        yield return Tour("ploughed", side, f.center);

        Sow(f, "wheat", 0.6f); yield return Game(1f); yield return Tour("wheat_growing", low, f.center); Sow(f, "wheat", 1f); yield return Game(1f); yield return Tour("wheat_ripe", low, f.center);

        // combine over half of the field, truck beside it, then the silo
        var c = CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "robot_combine", f.center + f.Rotation * new Vector3(-3.4f, 0f, 13f), f.yaw + 180f) as CombineVehicle;   // from the open side
        Need(c != null, "no combine"); yield return Game(2f); c.Interact(); yield return Game(1.5f); if (CutsceneDirector.Busy) yield return Film("first_vehicle"); if (!c.HeaderDown) c.ToggleHeader();
        Hold(UnityEngine.InputSystem.Key.W, true); yield return Game(5.5f); yield return Shot("combine_cuts"); yield return Tour("combine_cuts_side", side, c.transform.position); Pace(0.05f, 4);
        yield return Game(2.5f); Hold(UnityEngine.InputSystem.Key.W, false); Note("tank " + ff.Tank.kg.ToString("F0") + " kg " + ff.Tank.crop); Expect(ff.Tank.kg > 5f, "combine cut nothing");
        yield return Game(2f); if (CutsceneDirector.Busy) yield return Film("first_harvest");
        c.ToggleHeader(); var truck = FarmTruck.Instance; truck.RescueTo(c.transform.position - c.transform.right * 4.3f - c.transform.forward * 1f, c.transform.eulerAngles.y); yield return Game(2f);
        float tank = ff.Tank.kg; yield return Tour("combine_pours", c.transform.position + c.transform.forward * 9f + Vector3.up * 4f - c.transform.right * 6f, c.transform.position + Vector3.up * 1.5f); Pace(0.05f, 4);
        yield return Game(5f); Note("poured " + (tank - ff.Tank.kg).ToString("F0") + ", on the truck " + truck.CargoWeight.ToString("F0")); Expect(tank - ff.Tank.kg > 5f || truck.CargoWeight > 5f, "combine did not pour into the truck"); c.Exit(); yield return Game(0.5f); Destroy(c.gameObject);
        var silo = GrainSilo.Instance; Need(silo != null, "no silo");
        truck.RescueTo(silo.transform.position, silo.transform.eulerAngles.y); yield return Game(1f); truck.Interact(); yield return Game(1f); if (CutsceneDirector.Busy) yield return Film("first_harvest"); yield return Game(2f);
        yield return Tour("silo_tipping", silo.transform.position + silo.transform.rotation * new Vector3(9f, 4f, -9f), silo.transform.position + silo.transform.rotation * new Vector3(-2f, 1.5f, 0f)); Pace(0.05f, 4);
        yield return Game(8f); Expect(truck.Cargo.Count == 0, "truck not empty after tipping"); truck.Exit(); yield return Game(0.5f);
        truck.RescueTo(DeliveryZone.LoadingBay.transform.position, silo.transform.eulerAngles.y);

        // bales
        Sow(f, "alfalfa", 1f); foreach (var tool in new[] { FieldTool.Mower, FieldTool.Baler }) { if (tool == FieldTool.Baler) f.swathDry = 1f; for (float x = -5f; x <= 5f; x += 2.5f) ff.Work(tool, f.center + f.Rotation * new Vector3(x, 0f, -8f), f.center + f.Rotation * new Vector3(x, 0f, 8f), 2.6f, false, true); if (tool == FieldTool.Mower) { yield return Game(1f); yield return Tour("mown_swath", side, f.center); } }
        yield return Game(1f); Note("bales " + FieldBales.All.Count); yield return Tour("bales", low, f.center);
        if (FieldBales.All.Count > 0) { var b = FieldBales.All[0].pos; yield return Tour("bale_close", b + new Vector3(1.8f, 1.2f, -2f), b + Vector3.up * 0.2f); }

        // basin
        var well = FindAnyObjectByType<WellController>(); if (well != null && !well.IsRunning) well.StartWell();
        Sow(f, "wheat", 0.3f); f.basin = true; for (int i = 0; i < f.Cells; i++) f.Set(FieldLayer.Moisture, i, 0.75f); f.TouchAll(); Paddies.SetGate(f, 1);
        Vector3 gate = f.center + f.Rotation * new Vector3(-1.5f, 1.9f, -f.depth * 0.5f - 4.5f), gateAt = f.center + f.Rotation * new Vector3(-4f, 0.2f, -f.depth * 0.5f + 1.5f);
        for (int k = 0; k < 400 && Paddies.Reach(f) < 0.45f; k++) yield return Game(0.5f);
        yield return Tour("basin_filling", gate, gateAt); yield return Tour("basin_filling_high", side, f.center); Pace(0.05f, 4);
        for (int k = 0; k < 400 && f.gate != 0; k++) yield return Game(0.5f);
        Note("basin " + Paddies.DepthCm(f).ToString("F1") + " cm, gate " + f.gate); yield return Tour("basin_full", gate, gateAt); f.basin = false; Pace(0.05f, 4);

        // board, and the driver's own eyes: strip under the tool, look back
        var board = FindAnyObjectByType<JobBoard>(); if (board != null) yield return Tour("job_board", board.transform.position + board.transform.forward * 4.5f + Vector3.up * 1.7f + board.transform.right * 1.5f, board.transform.position + Vector3.up * 1.2f); else Expect(false, "no job board");
        for (int i = 0; i < f.Cells; i++) { f.ground[i] = (byte)Ground.Stubble; f.crop[i] = 0; } f.TouchAll();
        t.Attach(Implement.Plow); t.RescueTo(f.center + f.Rotation * new Vector3(0f, 0f, 12.5f), f.yaw + 180f); yield return Game(1.5f); t.Interact(); yield return Game(1.5f); t.SetLowered(true);
        Hold(UnityEngine.InputSystem.Key.W, true); yield return Game(6f); yield return Shot("own_pass"); Hold(UnityEngine.InputSystem.Key.X, true); yield return Game(1.2f); yield return Shot("look_back"); Hold(UnityEngine.InputSystem.Key.X, false);
        Hold(UnityEngine.InputSystem.Key.W, false); yield return Game(2f); yield return Tap(UnityEngine.InputSystem.Key.J, 2f); yield return Shot("driver_takes_over"); Expect(FieldDriver.Instance.Active && !t.IsDriving, "J did not hand over to the driver"); FieldDriver.Dismiss(null);
    }

    private IEnumerator MapPalletBody()
    {
        yield return CloseAll(); Pace(0.05f, 4);
        var ff = FarmFields.Instance; var eco = EconomyManager.Instance; var t = Tractor.Instance; var map = Minimap.Instance; var yard = PalletYard.Instance;
        Need(yard != null, "no pallet yard");
        eco.AddMoney(60000); Sow(ff.Fields[0], "wheat", 1f); yield return Game(2.5f);

        // the full map with its bar, the field colours up to "next job", and the round map's sizes
        yield return Tap(UnityEngine.InputSystem.Key.N, 1f); Expect(map.FullOpen, "N did not open the full map"); yield return Shot("map_full");
        for (int i = 0; i < 4; i++) { map.MapKey("'"); yield return Real(0.3f); } yield return Game(2.5f); yield return Shot("map_next_job");
        yield return Tap(UnityEngine.InputSystem.Key.Escape, 0.6f); Expect(!map.FullOpen, "Esc did not close the map");
        yield return Tap(UnityEngine.InputSystem.Key.Semicolon, 1.5f); yield return Shot("minimap_far");
        yield return Tap(UnityEngine.InputSystem.Key.Semicolon, 1.5f); yield return Shot("minimap_hidden");
        yield return Tap(UnityEngine.InputSystem.Key.Semicolon, 1.5f);

        // a pallet: stacked at the stand, lifted on the forks, put in the truck
        eco.AddGood("wheat", 400f); var stand = Object.FindAnyObjectByType<PalletStand>(); Need(stand != null, "no pallet stand");
        stand.Interact(); yield return Game(1f); Need(yard.All.Count == 1, "no pallet stacked"); var p = yard.All[0];
        Vector3 at = p.pos, r = stand.transform.right, fwd = stand.transform.forward;
        yield return Tour("pallet_stand", at + r * 4f + fwd * 3f + Vector3.up * 2.2f, at + Vector3.up * 0.5f);
        t.Refuel(500f); t.Attach(Implement.Forks); t.SetLowered(true);
        // the tractor in front of the pallet, forks under it
        float yaw = Quaternion.LookRotation(fwd).eulerAngles.y; t.RescueTo(at + fwd * 3.2f, yaw); yield return Game(0.5f);
        for (int i = 0; i < 3; i++) { Vector3 d = at - PalletYard.ForkPoint(t); d.y = 0f; t.transform.position += d; yield return Game(0.2f); }
        yield return Tour("forks_under", at + r * 5f + Vector3.up * 2f, at + Vector3.up * 0.6f);
        t.SetLowered(false); yield return Game(1.5f); Expect(yard.Carried == p, "the forks did not lift the pallet");
        yield return Tour("pallet_lifted", PalletYard.ForkPoint(t) + r * 5f + Vector3.up * 2f, PalletYard.ForkPoint(t) + Vector3.up * 0.8f);
        var truck = FarmTruck.Instance; truck.ClearCargo();
        Vector3 bed = truck.cargoRoot.position, side = truck.transform.right;
        t.RescueTo(bed + side * 4f, Quaternion.LookRotation(side).eulerAngles.y); yield return Game(0.5f);
        for (int i = 0; i < 3; i++) { Vector3 d = bed + side * 2.2f - PalletYard.ForkPoint(t); d.y = 0f; t.transform.position += d; yield return Game(0.2f); }
        yield return Tour("pallet_beside_truck", bed + truck.transform.forward * -5f + side * 3f + Vector3.up * 2.5f, bed);
        t.SetLowered(true); yield return Game(1.5f); Expect(yard.All.Count == 0 && truck.CargoWeight > 200f, "the pallet did not go into the truck: " + truck.CargoWeight);
        yield return Tour("pallet_in_truck", bed + truck.transform.forward * -4f + side * 2.5f + Vector3.up * 2.5f, bed);

        // leasing in the shop
        ShopUI.Instance.OpenCategory("Leasing"); yield return Real(1f); yield return Shot("shop_leasing"); yield return CloseAll();

        // go to the nearest town: the pause menu row, the full map's button on foot, then again with the truck
        yield return Tap(UnityEngine.InputSystem.Key.P, 1f); yield return Shot("pause_nearest_town"); yield return CloseAll();
        var wm = WorldMap.Instance; var ow = OpenWorld.Instance;
        yield return Tap(UnityEngine.InputSystem.Key.N, 1f); yield return Shot("map_town_button");
        var first = wm.NearestTown(Minimap.Anchor().position); Need(first != null, "no town");
        yield return Tap(UnityEngine.InputSystem.Key.Digit9, 0.1f); yield return Shot("town_fade"); yield return Game(4f);
        var me = Minimap.Anchor();
        Expect(!map.FullOpen && Vector3.Distance(me.position, first.arrival) < 45f, "did not arrive on foot: " + Vector3.Distance(me.position, first.arrival));
        Expect(Mathf.Abs(me.position.y - ow.GroundY(me.position)) < 0.8f, "on foot not on the ground: " + (me.position.y - ow.GroundY(me.position)));
        yield return Shot("town_arrived_foot");
        truck.Interact(); yield return Game(1.5f);
        var next = wm.NearestTown(truck.transform.position); Need(next != null, "no second town");
        Expect(wm.GoToTown(), "the truck could not travel"); yield return Game(5f);
        float above = truck.transform.position.y - ow.GroundY(truck.transform.position);
        Expect(Vector3.Distance(truck.transform.position, next.arrival) < 50f && above > -0.2f && above < 2f && truck.transform.up.y > 0.9f, "the truck did not arrive standing: " + above);
        yield return Shot("town_arrived_truck");
        yield return Tour("town_arrived_truck_side", truck.transform.position + truck.transform.right * 8f + Vector3.up * 4f, truck.transform.position);
        truck.Exit();
    }

    private static void Sow(FarmField f, string crop, float growth)
    {
        byte ci = FcData.CropIndex(crop);
        for (int i = 0; i < f.Cells; i++) { f.ground[i] = (byte)Ground.Sown; f.crop[i] = ci; f.Set(FieldLayer.Growth, i, growth); f.Set(FieldLayer.Yield, i, 0.9f); f.Set(FieldLayer.Moisture, i, 0.6f); f.Set(FieldLayer.Weeds, i, 0.03f); f.flags[i] = 0; f.stones[i] = 0; }
        f.cuts = 0; f.TouchAll();
    }
}
#endif
