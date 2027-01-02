// Greenhouse water (WaterSim, GreenhouseWater, WaterPanel): filling, valves, moisture, clock, probes, filter, power, upgrades, old saves,
// co-op text, the first-use guide, the parts along the real beds. MAZRAA_ONLY=Water.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class WaterTests
{
    static WaterWorld W(float hour = 10f, float dry = 1f, bool well = true, float power = 1f, float diesel = 0f, bool canal = false) => new WaterWorld { hour = hour, dry = dry, well = well, powerRatio = power, diesel = diesel, canal = canal };
    static float Days(WaterSim s, float days, float dry = 1f) { float h = 0f, low = 1f; while (h < days * 24f) { s.Step(0.25f, W((6f + h) % 24f + 0.25f, dry)); h += 0.25f; low = Math.Min(low, s.beds.Min(b => b.moist)); } return low; }

    public static void Run()
    {
        Console.WriteLine("Greenhouse water");
        if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>(); if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        if (UnityEngine.InputSystem.Keyboard.current == null)
        {
            var kb = new UnityEngine.InputSystem.Keyboard(); foreach (var f0 in typeof(UnityEngine.InputSystem.Keyboard).GetFields()) if (f0.FieldType == typeof(UnityEngine.InputSystem.KeyControl)) f0.SetValue(kb, new UnityEngine.InputSystem.KeyControl());
            UnityEngine.InputSystem.Keyboard.current = kb;
        }
        // ---- the numbers alone
        var s = new WaterSim(4); s.filling = true; s.Step(0.8f, W());
        T.Check("Water: the well fills the tank in under a game hour", s.tank > 4.99f && !s.filling && s.WellM3 > 4.99f, s.tank + "");
        s.beds[0].open = true; s.Step(0.45f, W()); s.beds[0].open = false;
        T.Check("Water: an open valve brings a dust-dry bed into the green in half a game hour, the others stay dry", WaterSim.Band(s.beds[0].moist) == 2 && s.beds[0].alive && s.beds[1].moist == 0f && !s.beds[1].alive, s.beds[0].moist + "");
        T.Check("Water: full growth in the green, none in a dead bed", s.Growth(0) == 1f && s.Growth(1) == 0f);
        s.beds[0].open = true; s.Step(0.5f, W()); T.Check("Water: a valve left open drowns the bed: slower, and the tank runs down", s.beds[0].moist > 0.9f && s.Growth(0) < 0.75f && s.News.Any(n => n.Key == WaterNews.TooWet), s.beds[0].moist + " " + s.Growth(0));
        s.beds[0].open = false; float low = Days(s, 1f); T.Check("Water: a watered bed holds a day", s.beds[0].moist > 0.35f, s.beds[0].moist + "");
        Days(s, 4f, 1.5f); T.Check("Water: forgotten for days in summer it dies", !s.beds[0].alive && s.News.Any(n => n.Key == WaterNews.Drying), s.beds[0].moist + "");
        s.tank = 0f; s.beds[0].open = true; s.News.Clear(); s.Step(0.2f, W()); T.Check("Water: an empty tank gives nothing and says so once", s.beds[0].moist < 0.05f && s.News.Count(n => n.Key == WaterNews.TankEmpty) == 1 && !s.Pumping);
        s.Ready(); s.clog = 1f; s.beds[0].moist = 0f; s.beds[0].open = true; s.Step(0.2f, W()); float slow = s.beds[0].moist; s.clog = 0f; s.beds[0].moist = 0f; s.Step(0.2f, W());
        T.Check("Water: a clogged filter chokes the flow", slow < s.beds[0].moist * 0.3f && slow > 0f, slow + " / " + s.beds[0].moist);
        s.beds[0].moist = 0f; s.Step(0.2f, W(power: 0.2f)); bool dead = s.beds[0].moist == 0f && s.Power == PumpPower.None; s.Step(0.2f, W(power: 0.2f, diesel: 10f)); T.Check("Water: no power, no pump; diesel takes over and is used", dead && s.beds[0].moist > 0.1f && s.DieselL > 0f, s.DieselL + "");
        foreach (var season in new[] { 0.7f, 1f, 1.5f })
        {
            var t = new WaterSim(4) { kit = WaterKit.Timer, mode = WaterMode.Timer }; t.Ready(); t.runPm = season > 0.8f; Days(t, 2f, season); float l = Days(t, 4f, season);
            T.Check("Water: the timer keeps the beds going by itself (dryness " + season + ")", t.AllAlive && l > 0.24f && t.beds.All(b => t.Growth(0) > 0.6f) && t.tank > 0.5f, l + " tank " + t.tank);
        }
        var x = new WaterSim(4) { kit = WaterKit.Sensor, mode = WaterMode.Auto }; x.Ready(); float least = Days(x, 20f, 1.9f); T.Check("Water: soil sensors keep every bed green for 20 hot days and wash the filter", least > 0.45f && x.beds.Max(b => b.moist) < 0.7f && x.clog < 0.55f, least + " clog " + x.clog);
        var f = new WaterSim(1); f.Ready(); f.beds[0].moist = 0f; f.feed = 1f; f.beds[0].open = true; f.Step(0.42f, W()); T.Check("Water: fertiliser in the water lifts growth a little", f.Growth(0) > 1.05f && f.Growth(0) < 1.13f && f.feed < 1f, f.Growth(0) + "");
        var copy = new WaterSim(4); x.source = WaterSource.Canal; x.hasMist = true; T.Check("Water: written and read back the same", copy.Read(x.Write()) && copy.Write() == x.Write() && !copy.Read("rubbish"), x.Write());

        // ---- in the farm
        var gm = GameManager.Instance; var g1 = gm.Greenhouses.First(g => g.name == "GreenHouse"); var g2 = gm.Greenhouses.First(g => g.name == "GreenHouse-1"); var eco = EconomyManager.Instance; eco.AddMoney(20000);
        T.Check("Water: a new farm has one green house and one dry one, both with bare drip lines", g1.Water.Sim.AllAlive && !g2.Water.Sim.AllAlive && g1.Water.Sim.kit == WaterKit.Drip && g2.Water.Sim.kit == WaterKit.Drip, g1.Water.Sim.Write() + " | " + g2.Water.Sim.Write());
        foreach (var w in UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (!w.IsRunning) w.StartWell();
        for (int c = 1; c < CareSim.Count; c++) g2.Do((Care)c);
        T.Check("Water: every care done but no water: the beds are dead and say why", g2.HealthyCount == 0 && g2.Cropbeds[0].StatusText() == Loc.T("Dry - open its valve"), g2.Cropbeds[0].StatusText());
        var ui = UIManager.Instance; GreenhouseWater.GuideDone = false; int told = 0; Action<GreenhouseManager, Care> on = (g, m) => { if (m == Care.Water) told++; }; GameEvents.CareDone += on;
        var water = g2.Water; water.Sim.tank = 0f; int row; ui.ShowWaterUI(water); var page = ui.WaterPage;
        T.Check("Guide: step 1 is the tank, and that row is chosen", page.Hint(out row) == Loc.Raw("Step 1 of 3: fill the tank") && row == 0 && page.List.Selected == 0, page.Hint(out row));
        Press(ui); T.Check("Guide: Enter fills it from the well", water.Sim.filling && page.Hint(out row) == Loc.Raw("Step 1 of 3: the tank is filling")); water.Advance(0.8f, W());
        T.Check("Guide: step 2 points at a dry bed", page.Hint(out row) == Loc.Raw("Step 2 of 3: open the valve of a dry bed") && row >= 1 && row <= 4, page.Hint(out row));
        for (int i = 0; i < 4; i++) { page.Hint(out row); page.List.Select(row); Press(ui); if (i == 0) T.Check("Guide: Enter opens the valve, step 3 waits for the green", water.Sim.beds[row - 1].open && page.Hint(out _) == Loc.Raw("Step 3 of 3: wait for the green, then close the valve"), page.Hint(out _)); water.Advance(0.45f, W()); if (i == 0) T.Check("Guide: green: close it", page.Hint(out _) == Loc.Raw("Step 3 of 3: the bar is green, close the valve")); page.Hint(out row); page.List.Select(row); Press(ui); }
        T.Check("Guide: over after the beds are green, the house is healthy and the goal counts it once", page.Hint(out _) == null && GreenhouseWater.GuideDone && g2.HealthyCount == 4 && told == 1, g2.HealthyCount + " " + told); GameEvents.CareDone -= on;
        string label = string.Join(" / ", page.List.Rows.Select(r => r.label())); T.Check("Water page: every bed has its bar, percent and word", page.List.Rows.Skip(1).Take(4).All(r => r.label().Contains("|||") && r.label().Contains("%")), label); ui.HideWaterUI(); T.Check("Water page: closed again", !ui.IsUIOpened);
        // money, upgrades
        int cash = eco.Money; T.Check("Upgrades: timer, then sensors, each for its price", water.Do("mode", 1) != null && water.Do("kit") == null && water.Sim.kit == WaterKit.Timer && water.Sim.mode == WaterMode.Timer && cash - eco.Money == GreenhouseWater.TimerPrice && water.Do("kit") == null && water.Sim.mode == WaterMode.Auto && cash - eco.Money == GreenhouseWater.TimerPrice + GreenhouseWater.SensorPrice && water.Do("kit") != null, (cash - eco.Money) + "");
        water.Sim.tank = 1f; water.Do("source", 2); cash = eco.Money; int price = water.TruckPrice; water.Do("fill"); T.Check("Tank: the water truck is paid once and brings what fits", cash - eco.Money == price && price > 0 && water.Do("fill") == null && eco.Money == cash - price && Drain(water) > 4.9f, price + " " + water.Sim.tank);
        water.Do("source", 0); T.Check("Tank: the canal only where there is one", (water.Do("source", 1) == null) == GreenhouseWater.HasCanal); water.Do("source", 0); T.Check("Mist: bought once, then a switch", water.Do("mist") == null && water.Sim.mistOn && water.Do("mist") == null && !water.Sim.mistOn && water.Sim.hasMist);
        water.Do("valve", 0); T.Check("Valves: a hand on the tap takes over from the sensors", water.Sim.mode == WaterMode.Manual && water.Sim.beds[0].open); water.Do("valve", 0);
        water.Sim.clog = 0.7f; T.Check("Filter: cleaned by hand", water.Do("clean") == null && water.Sim.clog == 0f && water.Do("clean") != null);
        // co-op text
        var section = new GreenhouseSection(); string sent = section.Capture(); string was = water.Sim.Write(); water.Sim.tank = 0.5f; water.Sim.beds[2].open = true; section.Apply(sent); T.Check("Co-op: the host's tank and valves come over", water.Sim.Write() == was, was + " | " + water.Sim.Write());
        // old saves: a tuned house from before gets the timer and keeps going, an untuned one is dry
        string key = "mazraa.gh.GreenHouse-1.water"; SaveData.DeleteKey(key); SaveData.SetInt("mazraa.gh.GreenHouse-1.Irrigation", 1); water.Restore(false, true);
        T.Check("Old save: a tuned greenhouse has a full tank, wet beds and a running timer", water.Sim.kit == WaterKit.Timer && water.Sim.mode == WaterMode.Timer && water.Sim.AllAlive && water.Sim.tank > 4.9f && SaveData.HasKey(key)); SaveData.DeleteKey(key); water.Restore(false, false); T.Check("Old save: an untuned one starts dry", water.Sim.kit == WaterKit.Drip && !water.Sim.AllAlive);
        CareChecks(g1, g2, section);
        foreach (var g in gm.Greenhouses) g.Do(Care.Water, false);
    }

    static void CareChecks(GreenhouseManager g1, GreenhouseManager g2, GreenhouseSection section)
    {
        var eco = EconomyManager.Instance; g2.ResetCare(true); g2.Do(Care.Water, false);
        T.Check("Stars: water alone is one", g2.Stars == 1);
        for (int c = 1; c < CareSim.Count; c++)
        {
            g2.Do((Care)c, false);
            T.Check("Stars: " + (Care)c + " adds its star", g2.Good((Care)c) && g2.Stars == c + 1, g2.Stars + "");
            g2.BreakCare((Care)c); bool off = !g2.Good((Care)c) && g2.Stars == Math.Max(1, c); g2.Do((Care)c, false);
            T.Check("Stars: " + (Care)c + " off takes it away", off);
        }
        g2.BreakCare(Care.Water); T.Check("Stars: dry beds lose the water star", g2.Stars == 4, g2.Stars + ""); g2.Do(Care.Water, false);
        T.Check("Neglect: fewer stars, no dead crop", Forget(g2) && g2.Stars == 1 && g2.HealthyCount == 4, g2.Stars + " " + g2.HealthyCount);
        T.Check("Economy: 1 star is the old picking, 3 stars within 15 %, 5 stars +40 %", CareSim.Multiplier(1) == 1f && CareSim.Multiplier(3) <= 1.15f && Math.Abs(CareSim.Multiplier(5) - 1.4f) < 0.001f);
        var sim = new CareSim(); float days = 0f; for (int c = 1; c < CareSim.Count; c++) days += 1f / CareSim.Days((Care)c);
        T.Check("Care: two to three actions a game day", days >= 2f && days <= 3f, days + "");
        sim.Do(Care.Air, 3f); var copy = new CareSim(); T.Check("Care: written and read back", copy.Read(sim.Write()) && copy.Good(Care.Air, 4f) && !copy.Good(Care.Air, 4.3f));
        int cash = eco.Money; T.Check("Auto: bought once, then always good", g2.Press(Care.Bees, true) == null && g2.Press(Care.Bees, true) == null && cash - eco.Money == CareSim.AutoPrice && g2.Sim.Good(Care.Bees, 99999f), (cash - eco.Money) + "");
        string sent = section.Capture(); g2.Sim.auto = 0; section.Apply(sent); T.Check("Co-op: the host's stars come over", g2.Sim.Auto(Care.Bees));
        var guest = new NetActor { Level = NetPermission.Helper, Name = "guest" };
        T.Check("Co-op: a partner's two icons are both done by the host", NetActions.Run(guest, GreenhouseManager.Action, new[] { g2.name, "do", "1" }) == null && NetActions.Run(guest, GreenhouseManager.Action, new[] { g2.name, "do", "2" }) == null && g2.Good(Care.Air) && g2.Good(Care.Light));
        // a save from the module days: tuned modules are fresh cares now
        g2.Sim.Clear(); g2.Sim.auto = 0; SaveData.DeleteKey("mazraa.gh." + g2.name + ".care");
        foreach (var m in new[] { "ClimateControl", "Energy", "Nutrient" }) SaveData.SetInt("mazraa.gh." + g2.name + "." + m, 1);
        typeof(GreenhouseManager).GetMethod("Migrate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(g2, null);
        T.Check("Old save: tuned modules keep their stars", g2.Good(Care.Air) && g2.Good(Care.Light) && g2.Good(Care.Plant) && g2.CaredByPlayer, g2.Sim.Write());
        var workers = WorkerManager.Instance;
        if (workers != null)
        {
            Forget(g1); Forget(g2); workers.Hire(WorkerRole.GreenhouseWorker); for (int i = 0; i < 40 && (g1.Stars < 5 || g2.Stars < 5); i++) FakeEngine.Run(workers.workInterval + 0.5f, 0.25f);
            T.Check("Worker: does the cares by himself", g1.Stars == 5 && g2.Stars == 5, g1.Stars + " " + g2.Stars); workers.Dismiss(WorkerRole.GreenhouseWorker, false);
        }
        else T.Check("Worker manager is there", false);
    }

    static bool Forget(GreenhouseManager g) { for (int c = 1; c < CareSim.Count; c++) g.Sim.Drop((Care)c); return true; }

    static float Drain(GreenhouseWater w) { for (int i = 0; i < 10; i++) w.Advance(0.05f, W()); return w.Sim.tank; }
    static void Press(UIManager ui) { var k = UnityEngine.InputSystem.Keyboard.current.enterKey; FakeEngine.Tick(0.001f); k.wasPressedThisFrame = true; FakeEngine.Tick(0.001f); k.wasPressedThisFrame = false; FakeEngine.Tick(0.001f); }
}
