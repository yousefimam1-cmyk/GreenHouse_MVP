// Field depth: a pass that pays, bends without gaps, bales, straw, basins, hired driver on a course, field jobs, leasing, dates, old saves.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class DepthTests
{
    const float Dt = 0.02f;
    static FarmField New(int id, float w, float d, float yaw = 0f, string region = "najd") { var f = new FarmField(id, "Test " + id, Vector3.zero, yaw, w, d); f.ResetSoil(FcData.Region(region)); return f; }
    static void All(FarmField f, FieldTool tool, string crop = "") { var c = new WorkContext { tool = tool, crop = crop }; for (int i = 0; i < f.Cells; i++) if (FieldWork.ApplyCell(f, i, c)) f.Touch(i); }

    /// <summary>Main run (inside the big test) = pure rules only; alone (MAZRAA_ONLY=Depth) with its own world.</summary>
    public static void Run()
    {
        Program.BuildWorld();
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        Loc.SetLanguage(Language.English);
        int e0 = FakeEngine.Errors.Count;
        Console.WriteLine("Field depth: rules");
        Rules();
        Console.WriteLine("Field depth: on the farm");
        World();
        T.Check("Depth: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    static void Rules()
    {
        // a curved pass leaves no teeth: every cell whose centre is clearly inside the swept ring is worked
        var f = New(801, 60f, 60f);
        float r = 14f, w = 5f; var ctx = new WorkContext { tool = FieldTool.Plough };
        Vector3 last = new Vector3(r, 0, 0), before = Vector3.zero;
        for (float a = 2f; a <= 360f; a += 2f)
        {
            var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 0, Mathf.Sin(a * Mathf.Deg2Rad) * r);
            ctx.Clear(); ctx.tool = FieldTool.Plough; ctx.prevDir = before;
            FieldWork.Paint(f, last, p, w, ctx);
            before = p - last; last = p;
        }
        int inside = 0, missed = 0;
        for (int i = 0; i < f.Cells; i++)
        {
            float d = f.LocalCellCenter(i).magnitude;
            if (Math.Abs(d - r) > w * 0.5f - 0.15f) continue;
            inside++; if (f.ground[i] != (byte)Ground.Ploughed) missed++;
        }
        T.Check("Pass: a full circle with a 5 m plough misses no cell under it", inside > 80 && missed == 0, missed + " of " + inside);

        // the yield of the farm's own field
        var y = New(802, 10f, 14f);
        All(y, FieldTool.Plough); FC.Wet(y, 0.7f); All(y, FieldTool.Seeder, "wheat");
        for (int d = 0; d < 400 && FC.Ripe(y) < y.Cells; d++) { FC.Wet(y, 0.7f); FarmSim.Step(y, 1f, FC.Env(temp: 20f)); }
        float kg = FarmSim.Summarize(y).expectedKg;
        T.Check("Pass: a ripe 140 m2 wheat field gives 60 kg or more", FC.Ripe(y) == y.Cells && kg >= 60f, kg + " kg");

        // hay: green swath dries, rain wets it, wet bales become silage
        var h = New(803, 10f, 14f);
        All(h, FieldTool.Plough); All(h, FieldTool.Seeder, "alfalfa"); FC.Ripen(h); All(h, FieldTool.Mower);
        float cut = h.swathKg;
        for (int k = 0; k < 6; k++) FarmSim.Step(h, 1f, FC.Env(hour: 12));
        float dry6 = h.swathDry; var rain = FC.Env(hour: 12); rain.rainMmPerHour = 1.5f;
        FarmSim.Step(h, 3f, rain); float wet = h.swathDry;
        for (int k = 0; k < 30; k++) FarmSim.Step(h, 1f, FC.Env(hour: 12));
        T.Check("Hay: a cut dries in the sun within a day or two, rain sets it back", cut > 100f && dry6 > 0.1f && dry6 < 1f && wet < dry6 && h.swathDry >= FieldBales.HayDry, cut + " " + dry6 + " " + wet + " " + h.swathDry);

        // straw behind the combine
        var s = New(804, 10f, 14f);
        All(s, FieldTool.Plough); All(s, FieldTool.Seeder, "wheat"); FC.Ripen(s); All(s, FieldTool.Harvester);
        float lying = s.strawKg; var sb = new WorkContext { tool = FieldTool.Baler };
        for (int i = 0; i < s.Cells; i++) FieldWork.ApplyCell(s, i, sb);
        int left; FieldWork.Done(s, FieldTool.Baler, null, out left);
        T.Check("Straw: the baler takes the straw behind the combine once", lying > 60f && Math.Abs(sb.baledKg - lying) < 0.1f && s.strawKg < 0.01f && left == 0, sb.baledKg + " " + left);

        // basin: holds water, drowns weeds, the combine waits for dry ground
        var a1 = New(805, 10f, 14f, 0f, "nile_delta"); var b1 = New(806, 10f, 14f, 0f, "nile_delta"); a1.basin = true;
        foreach (var x in new[] { a1, b1 }) { All(x, FieldTool.Plough); All(x, FieldTool.Seeder, "rice"); FC.Wet(x, 1.4f); for (int i = 0; i < x.Cells; i++) x.Set(FieldLayer.Weeds, i, 0.1f); }
        for (int k = 0; k < 12; k++) { FarmSim.Step(a1, 1f, FC.Env("nile_delta", Season.Summer, 12, 30f)); FarmSim.Step(b1, 1f, FC.Env("nile_delta", Season.Summer, 12, 30f)); }
        T.Check("Basin: banks hold the water and the weeds stay down", Paddies.Mean(a1) > Paddies.Mean(b1) + 0.08f && FarmSim.Summarize(a1).weeds < FarmSim.Summarize(b1).weeds, Paddies.Mean(a1) + " " + Paddies.Mean(b1) + " " + FarmSim.Summarize(a1).weeds + " " + FarmSim.Summarize(b1).weeds);
        FC.Ripen(a1); FC.Wet(a1, 1.3f);
        var hv = new WorkContext { tool = FieldTool.Harvester };
        bool no = !FieldWork.ApplyCell(a1, 0, hv) && hv.blocked == "Drain the basin before the harvest";
        a1.gate = 2; for (int k = 0; k < 24 && Paddies.Mean(a1) > 1.0f; k++) FarmSim.Step(a1, 1f, FC.Env("nile_delta", Season.Summer, 12, 30f));
        hv.blocked = null;
        T.Check("Basin: no combine in standing water; drained within a day it goes in", no && Paddies.Mean(a1) <= 1.01f && FieldWork.ApplyCell(a1, 0, hv), Paddies.Mean(a1) + " " + hv.blocked);

        // half-metre cells: old saves are spread over them, a straight pass is exact
        var two = New(820, 10f, 14f); All(two, FieldTool.Plough); two.ground[0] = (byte)Ground.Stubble; two.crop[6] = FcData.CropIndex("wheat"); two.ground[6] = (byte)Ground.Sown;
        var half = new FarmField(820, "x", Vector3.zero, 0f, 10f, 14f, 0.5f); half.ResetSoil(FcData.Region("najd"));
        bool read = half.DecodeCells(two.EncodeCells());
        T.Check("Cells: a save with 2 m cells is spread over half-metre cells", read && half.Cells == 560 && FC.Count(half, i => half.ground[i] == (byte)Ground.Stubble) == 16 && FC.Count(half, i => half.ground[i] == (byte)Ground.Sown && half.CropId(i) == "wheat") == 16, read + " " + half.Cells);
        var exact = new FarmField(821, "x", Vector3.zero, 0f, 20f, 20f, 0.5f); exact.ResetSoil(FcData.Region("najd"));
        var ex = new WorkContext { tool = FieldTool.Plough }; Vector3 prev = new Vector3(1f, 0, -11f);
        for (float z = -10.7f; z <= 11f; z += 0.3f) { ex.Clear(); ex.tool = FieldTool.Plough; FieldWork.Paint(exact, prev, new Vector3(1f, 0, z), 4.2f, ex); prev = new Vector3(1f, 0, z); }
        int want = 0, got = 0, extra = 0;
        for (int i = 0; i < exact.Cells; i++) { bool under = Math.Abs(exact.LocalCellCenter(i).x - 1f) <= 2.1f, did = exact.ground[i] == (byte)Ground.Ploughed; if (under) { want++; if (did) got++; } else if (did) extra++; }
        T.Check("Cells: a straight 4.2 m pass works 98% or more of what is under it and nothing beside it", got >= want * 0.98f && extra == 0, got + "/" + want + " extra " + extra);

        // forecast: said at 30% growth, true at the harvest
        var fc = New(822, 10f, 14f); All(fc, FieldTool.Plough); FC.Wet(fc, 0.7f); All(fc, FieldTool.Seeder, "wheat");
        var ev = FC.Env(temp: 20f); ev.weeds = false; float said = 0f;
        for (int h1 = 0; h1 < 600 && FC.Ripe(fc) < fc.Cells; h1++) { FC.Wet(fc, 0.7f); FarmSim.Step(fc, 1f, ev); if (said == 0f && fc.Get(FieldLayer.Growth, 0) > 0.3f) said = FarmSim.Summarize(fc).forecastKg; }
        float real = FarmSim.Summarize(fc).expectedKg;
        T.Check("Field card: the forecast at 30% growth is within 5% of the harvest", said > 1f && Math.Abs(said - real) < real * 0.05f, said + " vs " + real);

        // water runs from the gate, and what goes in is what is there
        var wf = new FarmField(823, "x", Vector3.zero, 0f, 10f, 14f, 0.5f); wf.ResetSoil(FcData.Region("najd")); wf.basin = true; wf.gate = 1; FC.Wet(wf, 0.5f);
        var wells = UnityEngine.Object.FindAnyObjectByType<WellController>(); if (!wells.IsRunning) wells.StartWell();
        float w0 = Paddies.Mean(wf), c0 = wf.cycleWaterM3; Paddies.Step(wf, 1f, FC.Env()); float r1 = Paddies.Reach(wf);
        float gained = (Paddies.Mean(wf) - w0) * 70f * wf.Area / 1000f;
        T.Check("Basin: the wet front runs from the gate; the water put in is the water in the soil (1%)", r1 > 0.1f && r1 < 0.9f && Math.Abs(gained - (wf.cycleWaterM3 - c0)) < 0.01f * gained, r1 + " " + gained + " " + (wf.cycleWaterM3 - c0));
        var fr = FcData.Crop("rice"); var rf = New(824, 10f, 14f, 0f, "nile_delta"); All(rf, FieldTool.Plough); All(rf, FieldTool.Seeder, "rice"); for (int i = 0; i < rf.Cells; i++) rf.Set(FieldLayer.Growth, i, 0.4f);
        FC.Wet(rf, 1.3f); float fw = FarmAgronomy.Factors(rf, 0, fr).water; FC.Wet(rf, 1.0f); float fd = FarmAgronomy.Factors(rf, 0, fr).water;
        rf.basin = true; string levels = ""; foreach (float g in new[] { 0.05f, 0.3f, 0.6f, 0.8f, 0.95f }) { for (int i = 0; i < rf.Cells; i++) rf.Set(FieldLayer.Growth, i, g); levels += Paddies.WantCm(rf, 140f).ToString("F0") + " "; }
        T.Check("Rice: its level follows the stage: 2, 5, 7, 3 cm, dry before the harvest", levels == "2 5 7 3 0 ", levels);
        for (int i = 0; i < rf.Cells; i++) rf.Set(FieldLayer.Growth, i, 0.8f); FC.Wet(rf, 1.5f); rf.gate = 2;
        var de = FC.Env("nile_delta", Season.Summer, 12, 30f); de.growthSpeed = 0f; for (int k = 0; k < 48 && rf.gate == 2; k++) { Paddies.Step(rf, 0.5f, de); FarmSim.Step(rf, 0.5f, de); }
        float leftCm = (Paddies.Mean(rf) - 1f) * 14f; T.Check("Rice: the drain stops at the level of the stage", rf.gate == 0 && leftCm > 2f && leftCm < 3.5f, leftCm + " gate " + rf.gate);
        T.Check("Rice: standing water pays, soil that is only wet costs yield", fw > 0.99f && fd < 0.9f, fw + " " + fd);

        // course
        var c = FieldCourse.Build(New(807, 34f, 20f), 5f, null);
        T.Check("Course: along the long side, evenly spread, edges covered", c.turned && c.offsets.Count == 5 && Math.Abs(c.offsets[0] + 7.5f) < 0.01f && c.offsets.Zip(c.offsets.Skip(1), (p, q) => q - p).All(g => g > 0f && g <= 5f), string.Join(",", c.offsets));

        // saves
        var old = New(808, 10f, 14f); old.lastCrop = "wheat"; old.history = "3|wheat|80|90|200|1.0|5|0;5|rice|70|80|1|1|1|1"; old.basin = true; old.gate = 1; old.swathDry = 0.4f; old.chamberKg = 7f; old.chamberGood = "alfalfa";
        string meta = old.EncodeMeta(); var again = New(808, 10f, 14f); again.DecodeMeta(meta);
        var before16 = New(808, 10f, 14f); before16.DecodeMeta(string.Join("|", meta.Split('|').Take(16)));
        T.Check("Save: new field values round trip, saves from before still load", again.basin && again.gate == 1 && Math.Abs(again.swathDry - 0.4f) < 0.001f && again.chamberGood == "alfalfa" && again.history == old.history && before16.lastCrop == "wheat" && !before16.basin && before16.history == old.history);

        // garbage of the stroke itself
        var g1 = New(809, 100f, 100f); var gc = new WorkContext { tool = FieldTool.Plough };
        FieldWork.Paint(g1, Vector3.zero, Vector3.forward, 5f, gc);
        long m0 = GC.GetTotalMemory(false);
        for (int k = 0; k < 2000; k++) { gc.Clear(); gc.tool = FieldTool.Cultivator; FieldWork.Paint(g1, new Vector3(0, 0, k % 40), new Vector3(0, 0, k % 40 + 0.3f), 5f, gc); }
        long used = GC.GetTotalMemory(false) - m0;
        T.Check("Pass: 2000 strokes make next to no garbage", used < 400000, used + " bytes");
    }

    static bool TickUntil(float seconds, Func<bool> done) { for (float t = 0; t < seconds; t += Dt) { FakeEngine.Tick(Dt); if (done()) return true; } return false; }

    static void World()
    {
        var ff = FarmFields.Instance; var eco = EconomyManager.Instance; var t = Tractor.Instance;
        eco.AddMoney(20000); eco.AddSeeds("wheat", 20); ff.SetSowCrop("wheat");
        var f = ff.Fields[0];
        T.Set(t, "<Fuel>k__BackingField", 100f);
        var d = FieldDriver.Ensure();

        // hired driver: plough and sow the field with real steering
        int m0 = eco.Money;
        string why = d.Hire(f, FieldTool.Plough);
        T.Check("Driver: takes the job", why == null && d.Active && t.AutoPilot != null, why);
        bool ended = TickUntil(400f, () => !d.Active);
        int left; float done = FieldWork.Done(f, FieldTool.Plough, null, out left);
        T.Check("Driver: ploughs at least 98% of the farm field by driving it", ended && done >= 0.98f, "ended " + ended + ", done " + done + ", left " + left + ", rescues " + d.Rescues + ", at " + t.transform.position + " field " + f.center);
        T.Check("Driver: paid per m2 worked, nothing for turning", m0 - eco.Money >= 10 && m0 - eco.Money <= Mathf.CeilToInt(f.Area * FieldDriver.WagePerM2 * Prices.Money.reward) + 1, (m0 - eco.Money) + " SAR for " + f.Area);
        T.Check("Driver: he did not need to be put on the line by hand more than twice", d.Rescues <= 2, d.Rescues + "");
        T.Check("Driver: leaves the tractor off, raised and free", t.AutoPilot == null && !t.ImplementLowered && !t.Drive.EngineOn);
        why = d.Hire(f, FieldTool.None, true);
        ended = TickUntil(400f, () => !d.Active);
        T.Check("Driver: 'everything it needs' picks the seeder next and sows", why == null && ended && FC.Sown(f) >= f.Cells * 0.98f && FC.Crop(f) == "wheat", why + " sown " + FC.Sown(f) + "/" + f.Cells + " ground " + string.Join("", f.ground) + " seeds " + eco.Seeds("wheat") + " left " + ff.SeedLeft("wheat") + " " + d.LastCoverage + " waits " + d.Waiting + " blocked " + FarmTools.LastBlocked + " day " + WorldClock.Instance.Day);
        T.Check("Driver: finds nothing to do on a growing field and never ploughs it", FieldDriver.BestTool(f) == FieldTool.None && d.Hire(f, FieldTool.None) == "Nothing to do on this field now" && FC.Sown(f) >= f.Cells * 0.98f);

        // large field, coverage and time
        var big = ff.CreateField(950, "Field 50", f.center + new Vector3(0f, 0f, 220f), Quaternion.Euler(0f, 25f, 0f), 44f, 34f, "farm");
        T.Set(t, "<Fuel>k__BackingField", 100f);
        t.RescueTo(big.center + big.Rotation * new Vector3(-30f, 0f, -20f), 0f); FakeEngine.Tick(Dt);
        why = d.Hire(big, FieldTool.Cultivator);
        float took = 0f; ended = TickUntil(900f, () => { took += Dt; return !d.Active; });
        float cov = FieldWork.Done(big, FieldTool.Cultivator, null, out left);
        T.Check("Driver: 1500 m2 turned 25 degrees: 98% or more", why == null && ended && cov >= 0.98f, why + " " + cov + " in " + took + " s, rescues " + d.Rescues);
        int unsteady = d.Rescues; T.Check("Driver: no rescue on open land", unsteady == 0, unsteady + " " + d.LastRescue);

        // stop, take over, resume with what is left
        for (int i = 0; i < big.Cells; i++) { big.ground[i] = (byte)Ground.Stubble; }
        T.Set(t, "<Fuel>k__BackingField", 100f);
        d.Hire(big, FieldTool.Plough); TickUntil(60f, () => FieldWork.Done(big, FieldTool.Plough, null, out left) > 0.3f);
        FieldDriver.Dismiss("went home");
        FieldWork.Done(big, FieldTool.Plough, null, out left); int before = left;
        why = d.Hire(big, FieldTool.Plough);
        T.Check("Driver: hired again he only gets the lines that are left", why == null && d.LinesLeft < FieldCourse.Build(big, FarmTools.Width(Implement.Plow), null).offsets.Count && before < big.Cells, d.LinesLeft + " lines of " + FieldCourse.Build(big, FarmTools.Width(Implement.Plow), null).offsets.Count + ", " + before + " cells of " + big.Cells + " width " + FarmTools.Width(Implement.Plow) + " done per column " + string.Join(" ", Enumerable.Range(0, Mathf.Max(big.cols, big.rows)).Select(k => Enumerable.Range(0, big.Cells).Count(i => (big.width > big.depth ? i % big.cols : i / big.cols) == k && big.ground[i] == (byte)Ground.Ploughed))));
        FieldDriver.Dismiss(null);
        ff.RemoveField(big, true);

        // harvest into the truck beside it
        FC.Ripen(f);
        t.RescueTo(f.center, 0f); FakeEngine.Tick(Dt);
        if (t.ActiveImplement != Implement.Harvester) t.Attach(Implement.Harvester);
        ff.UnloadTank();
        FC.Whole(f, FieldTool.Harvester);
        float tank = ff.Tank.kg;
        T.Check("Harvest: the farm field puts 60 kg or more into the tank", tank >= 60f, tank + "");
        var truck = FarmTruck.Instance; truck.ClearCargo();
        t.RescueTo(f.center + new Vector3(0f, 0f, 60f), 0f); truck.RescueTo(t.transform.position + new Vector3(5f, 0f, 60f), 0f);
        T.SetProp(t, "Speed", 0f); T.SetProp(truck, "Speed", 0f);
        truck.transform.position = t.transform.position + new Vector3(5f, 0f, 0f);
        float poured = 0f; for (int i = 0; i < 40; i++) poured += GrainFlow.Pour(ff, t, 0.1f);
        float cargo; truck.Cargo.TryGetValue("wheat", out cargo);
        T.Check("Harvest: the tank pours into the truck beside it, up to the truck's room, nothing lost", poured > 50f && Math.Abs(cargo - poured) < 0.1f && Math.Abs(ff.Tank.kg + poured - tank) < 0.1f && truck.CargoWeight <= eco.TruckCapacity + 0.01f, poured + " " + cargo + " " + ff.Tank.kg);
        // tip it at the silo: field > tank > truck > silo, nothing lost
        GrainSilo.Ensure(); var silo = GrainSilo.Instance; float store0 = eco.Stored("wheat");
        T.Check("Silo: stands beside the loading bay", silo != null);
        T.SetProp(typeof(Vehicle), "Current", truck, true); truck.transform.position = silo.transform.position; T.SetProp(truck, "Speed", 0f);
        for (int i = 0; i < 200; i++) silo.Tick(0.1f);
        T.SetProp(typeof(Vehicle), "Current", null, true);
        T.Check("Silo: the load is tipped into the store to the last kg", truck.Cargo.Count == 0 && Math.Abs(eco.Stored("wheat") - store0 - cargo) < cargo * 0.005f, (eco.Stored("wheat") - store0) + " of " + cargo);
        ff.UnloadTank(); truck.ClearCargo();

        // straw and hay bales
        FieldBales.Clear();
        FC.Whole(f, FieldTool.Baler);
        float baled = FieldBales.All.Sum(b => b.kg), strawOf = tank * FieldWork.StrawPerGrain * FcData.Crop("wheat").residue;
        T.Check("Bales: the straw of the grain cut lies on the field in bales, nothing lost", Math.Abs(baled - strawOf) < strawOf * 0.005f && FieldBales.All.Count == Mathf.CeilToInt(baled / FieldBales.BaleKg(f) - 0.05f) && f.strawKg < 0.01f && FieldBales.All.All(b => b.good == "straw" && f.Contains(b.pos, 3f)), FieldBales.All.Count + " " + baled);
        T.Check("Bales: straw is no harvest of its own (rotation keeps the wheat)", f.lastCrop == "wheat", f.lastCrop);
        FieldBales.Add("alfalfa", 20f, f.center, 0f);
        ff.SaveAll();
        int n0 = FieldBales.All.Count; FieldBales.Load();
        T.Check("Bales: saved and loaded where they lay", FieldBales.All.Count == n0 && FieldBales.All.All(b => b.go != null), FieldBales.All.Count + " / " + n0);
        float straw0 = eco.Stored("straw"), feed0 = eco.Feed;
        FieldBales.FetchAll();
        T.Check("Bales: carried in they are straw in the store and hay as feed", eco.Stored("straw") > straw0 + 40f && eco.Feed > feed0 + 0.05f && FieldBales.All.Count == 0, eco.Stored("straw") + " " + eco.Feed);

        // basin
        var well = UnityEngine.Object.FindAnyObjectByType<WellController>(); if (!well.IsRunning) well.StartWell();
        FakeEngine.Tick(Dt); int money = eco.Money;
        T.Check("Basin: banks cost by their length", Paddies.Build(f) && money - eco.Money == Paddies.BankPrice(f) && f.basin);
        FC.Wet(f, 0.5f); Paddies.SetGate(f, 1);
        for (int i = 0; i < 24 && f.gate == 1; i++) Paddies.Step(f, 0.5f, FarmEnv.Now());
        T.Check("Basin: fills to its depth (about 4 cm on sand) and closes by itself", f.gate == 0 && Math.Abs(Paddies.DepthCm(f) - Paddies.TargetCm(70f)) < 0.6f, Paddies.DepthCm(f) + " gate " + f.gate);
        f.basin = false; FC.Wet(f, 0.5f);

        // an open field drinks from its furrows: what is booked is what arrives plus the ditch's loss
        float in0 = f.cycleWaterM3, soil0 = Paddies.Mean(f); Paddies.SetGate(f, 1); Paddies.Step(f, 0.5f, FarmEnv.Now());
        bool front = f.Get(FieldLayer.Moisture, 0) > f.Get(FieldLayer.Moisture, f.Cells - 1) + 0.2f;
        for (int i = 0; i < 24 && f.gate == 1; i++) Paddies.Step(f, 0.5f, FarmEnv.Now());
        float arrived = (Paddies.Mean(f) - soil0) * FcData.CurrentRegion.capacityMm * f.Area / 1000f, booked = (f.cycleWaterM3 - in0) * Paddies.FurrowShare;
        T.Check("Gate: waters an open field from the gate down, shuts by itself, water conserved within 1%", front && f.gate == 0 && Paddies.Mean(f) > 0.9f && Paddies.Mean(f) < 1f && Math.Abs(arrived - booked) < 0.01f * arrived, arrived + " " + booked + " mean " + Paddies.Mean(f) + " gate " + f.gate);
        FC.Wet(f, 0.5f);

        // the combine left standing at the field pours into the truck you bring, then the mill takes the load
        var parked = CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "test_pour", f.center + new Vector3(40f, 0f, 0f), 0f) as CombineVehicle;
        t.Detach(); T.SetProp(typeof(CombineVehicle), "Last", parked, true);
        ff.Tank.crop = "wheat"; ff.Tank.kg = 60f; truck.ClearCargo(); truck.RescueTo(parked.transform.position + new Vector3(4f, 0f, 0f), 0f);
        T.SetProp(typeof(Vehicle), "Current", truck, true);
        bool early = parked.PipeReady; TickUntil(8f, () => ff.Tank.kg <= 0.01f);
        float onTruck; truck.Cargo.TryGetValue("wheat", out onTruck);
        T.Check("Combine: standing alone it swings its pipe and pours into the truck you drive up, nothing lost", !early && parked.PipeReady && Math.Abs(onTruck + ff.Tank.kg - 60f) < 0.05f && onTruck > 50f, onTruck + " " + ff.Tank.kg + " pipe " + parked.PipeReady);
        T.Check("Combine: the grain in the hopper shows from the first sacks and is full at the end", CombineVehicle.Level(new HarvestTank { kg = 60f }) > 0.2f && CombineVehicle.Level(new HarvestTank { kg = 2500f }) > 0.999f && CombineVehicle.Level(new HarvestTank()) == 0f);
        var yard = ProcessingYard.Instance; var plant = yard != null ? yard.Get("proc_mill") : null; bool owned = plant != null && plant.owned;
        if (plant != null)
        {
            plant.owned = true; plant.inStore.Clear(); if (plant.visual == null) typeof(ProcessingYard).GetMethod("BuildVisual", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(yard, new object[] { plant });
            truck.transform.position = plant.visual.transform.position + new Vector3(3f, 0f, 0f); T.SetProp(truck, "Speed", 0f);
            float brought; truck.Cargo.TryGetValue("wheat", out brought);
            for (int i = 0; i < 200 && truck.Cargo.Count > 0; i++) GrainSilo.Instance.Tick(0.1f);
            T.Check("Mill: a load of wheat is tipped straight into the mill, to the kg", brought > 50f && truck.Cargo.Count == 0 && Math.Abs(plant.InTotal - brought) < 0.05f, plant.InTotal + " of " + brought);
            plant.inStore.Clear(); plant.owned = owned;
        }
        else T.Check("Mill: a load of wheat is tipped straight into the mill, to the kg", false, "no mill");
        T.SetProp(typeof(Vehicle), "Current", null, true); T.SetProp(typeof(CombineVehicle), "Last", null, true); truck.ClearCargo(); ff.Tank.kg = 0f; ff.Tank.crop = ""; UnityEngine.Object.Destroy(parked.gameObject);

        Jobs(ff, eco, t, d);
        Leases(ff, eco, t);
        Dates();
        Page(ff, f);
    }

    static void Jobs(FarmFields ff, EconomyManager eco, Tractor t, FieldDriver d)
    {
        FieldJobs.MakeOffers(4);
        T.Check("Jobs: three offers of different work", FieldJobs.Offers.Count == 3 && FieldJobs.Offers.Select(o => o.tool).Distinct().Count() == 3 && FieldJobs.Offers.All(o => o.pay > 150 && o.m2 > 300f), string.Join(" | ", FieldJobs.Offers.Select(FieldJobs.Describe)));
        if (FieldJobs.Offers.Count == 0) return;
        var all = new[] { FieldTool.Plough, FieldTool.Seeder, FieldTool.Harvester, FieldTool.Mower, FieldTool.Baler, FieldTool.Sprayer, FieldTool.Spreader };
        float wheat0 = eco.Data.goods.Sum(g => eco.Stored(g.id));
        foreach (var tool in all)
        {
            for (int day = 4; day < 60; day++) { FieldJobs.MakeOffers(day); if (FieldJobs.Offers.Exists(o => o.tool == tool)) break; }
            int i = FieldJobs.Offers.FindIndex(o => o.tool == tool);
            if (i < 0) { T.Check("Jobs: " + tool + " is offered", false); continue; }
            int pay = FieldJobs.PayOf(FieldJobs.Offers[i], true);
            FieldJobs.Offers[i].due = 9999;
            string why = FieldJobs.Accept(i, true);
            var jf = FieldJobs.Field;
            float p0 = FieldJobs.Progress(); int money = eco.Money;
            FC.Whole(jf, tool);
            float p1 = FieldJobs.Progress();
            FieldJobs.End(p1);
            T.Check("Job " + tool + ": 0% at first, done with one pass over everything, paid", why == null && p0 < 0.05f && p1 >= 0.98f && eco.Money - money >= pay * 0.98f && FieldJobs.Active == null && FieldJobs.Field == null, why + " " + p0 + " " + p1 + " paid " + (eco.Money - money) + " of " + pay);
        }
        T.Check("Jobs: the neighbour's crop never lands in your store", Math.Abs(eco.Data.goods.Sum(g => eco.Stored(g.id)) - wheat0) < 0.5f && ff.Tank.kg < 0.5f && FieldBales.All.Count == 0, ff.Tank.kg + " " + FieldBales.All.Count);

        // saved in the middle, too late
        FieldJobs.MakeOffers(7); int k = 0;
        FieldJobs.Accept(k, true); var f = FieldJobs.Field; var job = FieldJobs.Active;
        FieldJobs.Load();
        T.Check("Jobs: saved with the field", FieldJobs.Active != null && FieldJobs.Active != job && FieldJobs.Active.tool == job.tool && FieldJobs.Active.pay == job.pay && FieldJobs.Active.parcel == job.parcel);
        int m1 = eco.Money; FieldJobs.OnDay(FieldJobs.Active.due + 1);
        T.Check("Jobs: nothing done in time, nothing paid, the field is gone", FieldJobs.Active == null && eco.Money == m1 && FieldJobs.Field == null);

        // the hired driver can do a neighbour's job
        for (int day = 4; day < 60; day++) { FieldJobs.MakeOffers(day); if (FieldJobs.Offers.Exists(o => o.tool == FieldTool.Plough)) break; }
        FieldJobs.Accept(FieldJobs.Offers.FindIndex(o => o.tool == FieldTool.Plough), true);
        f = FieldJobs.Field; if (f == null) return;
        FieldJobs.Active.due = 9999;
        T.Set(t, "<Fuel>k__BackingField", 100f);
        t.RescueTo(f.center + f.Rotation * new Vector3(0f, 0f, -f.depth * 0.5f - 12f), f.yaw); FakeEngine.Tick(Dt);
        int done0 = FieldJobs.DoneCount; string w = d.Hire(f, FieldTool.None);
        bool ok = TickUntil(900f, () => FieldJobs.Active == null);
        T.Check("Jobs: a hired driver ploughs the neighbour's land and you are paid", w == null && ok && FieldJobs.DoneCount == done0 + 1, w + " " + ok + " rescues " + d.Rescues + " progress " + FieldJobs.Progress());
        FieldDriver.Dismiss(null);
    }

    static void Leases(FarmFields ff, EconomyManager eco, Tractor t)
    {
        if (t.ActiveImplement == Implement.Baler) t.Attach(Implement.Plow);
        t.SellImplement(Implement.Baler);
        T.Check("Lease: baler sold", ImplementYard.IsSold(Implement.Baler));
        FieldLeases.TakeMachine(Implement.Baler);
        T.Check("Lease: a leased baler stands in the yard and cannot be sold", !ImplementYard.IsSold(Implement.Baler) && FieldLeases.Leased(Implement.Baler) && t.SellImplement(Implement.Baler) == 0);
        int m = eco.Money; FieldLeases.OnDay(ff, 5);
        T.Check("Lease: a day costs its fee", m - eco.Money == FieldLeases.DayFee(Implement.Baler), (m - eco.Money) + "");
        FieldLeases.Load();
        T.Check("Lease: saved", FieldLeases.Leased(Implement.Baler));
        t.Attach(Implement.Baler); FieldLeases.ReturnMachine(Implement.Baler);
        T.Check("Lease: given back, also from the hitch", ImplementYard.IsSold(Implement.Baler) && t.ActiveImplement == Implement.None);
        t.BuyBackImplement(Implement.Baler);
        var p = OpenWorld.Instance.Layout.Parcels[0];
        FieldLeases.TakeLand(p);
        T.Check("Lease: land for a season is a field of yours", ff.Find(p.indexBase) != null && !WorldLand.Instance.Owned(p));
        FieldLeases.ReturnLand(p);
        T.Check("Lease: given back the field is gone", ff.Find(p.indexBase) == null && !FieldLeases.LandLeased(p));
    }

    static void Dates()
    {
        var go = new GameObject("Tree test"); var s = go.AddComponent<TreeSlot>(); s.Setup(77);
        s.Plant("palm_sukkari"); T.SetProp(s, "Pollinated", true);
        T.Check("Dates: after pollination the bunches are thinned and covered", s.NeedsBagging && s.PromptRaw().Contains("cover the bunches"), s.PromptRaw());
        s.Interact(); T.Check("Dates: covered once", s.Bagged && !s.NeedsBagging);
        s.Clear(); UnityEngine.Object.Destroy(go);
        var yard = ProcessingYard.Instance;
        var pack = yard.Get("proc_dates");
        T.Check("Dates: the packing house takes the farm's own dates (Sukkari, Khalas, Ajwa)", new[] { "dates_sukkari", "dates_khalas", "dates_ajwa" }.All(x => pack.def.recipes[0].inputs.Contains(x)));
        T.Check("Cotton and rice: gin and huller only where the crop grows", !ProcessingYard.Usable(yard.Get("proc_gin")) && !ProcessingYard.Usable(yard.Get("proc_rice")));
    }

    static void Page(FarmFields ff, FarmField f)
    {
        FieldsPage.Select(f);
        for (int i = 0; i < 12 && FieldsPage.FieldAction < PlantingPlanner.ActionCount; i++) FieldsPage.Adjust(1);
        string page = FieldsPage.Text();
        T.Check("Fields page: steps line and the hired driver as an action", page.Contains("Steps") && page.Contains("Hire a driver"), page);
        Loc.SetLanguage(Language.Arabic);
        T.Check("Fields page: Arabic without English left over", !FieldsPage.Text().Contains("Steps") && !FieldsPage.Text().Contains("Hire"));
        Loc.SetLanguage(Language.English);
        var miss = new List<string>();
        foreach (var k in new[] { "Driver", "Drain the basin before the harvest", "This is not the work the neighbour asked for", "Finish the job you have first", "went home", "The tractor is out of fuel", "No job left today", "You own this machine", "Leasing", "Field jobs", "Only the host can hire a driver", "Get out of the tractor first" }) if (!Loc.HasTranslation(k)) miss.Add(k);
        T.Check("Depth: indirect texts have Arabic", miss.Count == 0, string.Join(" | ", miss));
    }
}
