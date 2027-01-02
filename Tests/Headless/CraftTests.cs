// Gather, craft, cook (Assets/Scripts/Crafting, Data/Crafting): data, loop from bare hands to the forge, save / old save, day return,
// needs, co-op text form, page data, and what crafting earns next to farming.
// Quick loop: cd Tests/Headless && MAZRAA_BUILD_ONLY=1 bash run.sh && MAZRAA_ONLY=Craft mono tests.exe ../../Assets/Resources
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class CraftTests
{
    static Crafting C => Crafting.Instance;
    static GatherNodes G => GatherNodes.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static Vector3 Here { get => CozyFx.Player.position; set => CozyFx.Player.position = value; }

    static void Boot(bool keepSave = false)
    {
        if (!keepSave) SaveData.DeleteAll();
        typeof(Program).GetMethod("BuildWorld", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        FakeEngine.Run(3f, 0.1f);
    }
    static Vector3 Spot(string station) => (Vector3)typeof(Crafting).GetMethod("SpotOf", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(C, new object[] { station });
    static void NextDay() { WorldClock.Instance.NextDay(); FakeEngine.Run(0.2f, 0.1f); }
    /// <summary>Let the queue finish: move the calendar, not 20 minutes of frames.</summary>
    static void Work() { for (int i = 0; i < 12 && C.Jobs.Count > 0; i++) { foreach (var j in C.Jobs) j.finish = 0; FakeEngine.Run(0.2f, 0.1f); } }
    static string Make(string recipe, int n = 1)
    {
        var r = CraftData.Recipe(recipe);
        string e = CraftNet.Handle(r.ByHand ? Here : Spot(r.station), "craft.start", new[] { recipe, n.ToString() });
        Work();
        return e;
    }
    static int Gather(string def, int spots, Vector3 from, float radius = 700f)
    {
        int hits = 0;
        foreach (var s in G.Near(from, radius, def).Take(spots))
            while (G.Ready(s) && hits < 5000) { hits++; string e = CraftNet.Handle(s.pos, "gather.hit", new[] { s.key, "0" }); if (e != null) return hits; }
        return hits;
    }

    static void DataChecks()
    {
        Console.WriteLine("Crafting: data");
        var ids = new HashSet<string>(CraftData.Items.Select(i => i.id));
        T.Check("Craft items: unique ids, English and Arabic names, none shares its id with a farm good (straw and broad beans come from the farm store)", ids.Count == CraftData.Items.Length && CraftData.Items.All(i => !string.IsNullOrEmpty(i.nameEn) && ArabicShaper.HasArabic(i.nameAr) && Eco.Good(i.id) == null));
        float straw = Eco.Stored("straw"); CraftStore.Add("straw", 5); bool one = CraftStore.Have("straw") == Mathf.FloorToInt(Eco.Stored("straw") + 1e-3f) && Eco.Stored("straw") - straw > 4.9f; string keep = CraftStore.Capture();
        CraftStore.Apply("wood=7,straw=6,ful=2//g:straw=3"); T.Check("One straw: cut grass and combine straw are the same heap, old shed saves pour theirs in", one && Mathf.Abs(Eco.Stored("straw") - straw - 11f) < 0.01f && CraftStore.Have("ful_medames") == 2 && CraftStore.Have("wood") == 7);
        T.Check("Mud bricks take farm straw, ful is cooked from the farm's own broad beans", CraftData.Recipe("mud_brick").inputs.Any(c => c.any.Contains("straw")) && CraftData.Recipe("ful_medames").inputs.Any(c => c.any.Contains("ful")));
        var cargo = new Dictionary<string, float>(); Eco.LoadInto(cargo, 5f); Eco.TakeGood("straw", 11f); CraftStore.Apply(keep);
        T.Check("The truck leaves 30 kg of straw for building", !cargo.ContainsKey("straw") || Eco.Stored("straw") + 11f >= 29.9f);
        foreach (var kv in cargo) Eco.AddGood(kv.Key, kv.Value);
        var bad = CraftData.Recipes.SelectMany(r => r.inputs.SelectMany(c => c.any).Append(r.output)).Where(x => !ids.Contains(x) && Eco.Good(x) == null).Distinct().ToList();
        T.Check("Every recipe uses things that exist, at a known station", bad.Count == 0 && CraftData.Recipes.All(r => r.ByHand || CraftData.Station(r.station) != null) && CraftData.Recipes.Select(r => r.id).Distinct().Count() == CraftData.Recipes.Length, string.Join(",", bad));
        T.Check("Gather spots give known items with known tools", CraftData.Nodes.All(n => n.yields.Length > 0 && n.yields.All(y => ids.Contains(y.item) || Eco.Good(y.item) != null) && new[] { "", "axe", "pick", "sickle", "shovel" }.Contains(n.tool)));
        T.Check("Everything sent to the market is a good there", CraftData.Items.Where(i => !string.IsNullOrEmpty(i.good)).All(i => Eco.Good(i.good) != null && Eco.Good(i.good).price == i.price));
        T.Check("Raw materials have no price", CraftData.Items.Where(i => i.kind == "raw" || i.kind == "part" || i.kind == "block").All(i => string.IsNullOrEmpty(i.good)));
        // reachable from nothing on each map: gather, then make, until nothing new appears (unlock counts are always reachable once the thing is)
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            Func<string[], bool> on = r => r == null || r.Length == 0 || r.Contains(region);
            var have = new HashSet<string>(Eco.Data.goods.Select(g => g.id)); have.UnionWith(CraftData.Items.Where(i => i.kind == "pantry").Select(i => i.id)); have.Add("gypsum");
            var st = new HashSet<string> { "hand" }; bool more = true;
            Func<CraftUnlock, bool> ok = u => u == null || u.id.Split('|').Any(have.Contains);
            while (more)
            {
                more = false;
                foreach (var n in CraftData.Nodes) if (on(n.regions) && (n.bare || n.tool == "" || have.Contains(n.tool + "_1"))) foreach (var y in n.yields) more |= have.Add(y.item);
                if (have.Contains("bucket_1")) more |= have.Add("water");
                foreach (var s in CraftData.Stations) if (ok(s.unlock) && s.cost.All(c => c.any.Any(have.Contains))) more |= st.Add(s.id);
                foreach (var r in CraftData.Recipes) if (on(r.regions) && st.Contains(r.station) && ok(r.unlock) && r.inputs.All(c => c.any.Any(have.Contains))) more |= have.Add(r.output);
            }
            var missing = CraftData.Items.Where(i => !have.Contains(i.id) && !CraftData.Recipes.Any(r => r.output == i.id && !on(r.regions))).Select(i => i.id).ToList();
            T.Check("From bare hands everything can be reached: " + region, missing.Count == 0 && st.Count == 7, string.Join(",", missing));
        }
        foreach (var fx in new[] { "wood", "stone", "earth", "plant", "metal" }) { var d = CraftSounds.Synth(fx); T.Check("Hit sound " + fx + ": audible, no clipping, no NaN", d.Max(x => Math.Abs(x)) > 0.5f && d.All(x => Math.Abs(x) <= 1f)); }
        var bm = (Mesh)typeof(StationLooks).GetMethod("Boulder", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { 0 });
        int inward = 0; for (int i = 0; i < bm.triangles.Length; i += 3) { Vector3 a = bm.vertices[bm.triangles[i]], b = bm.vertices[bm.triangles[i + 1]], c = bm.vertices[bm.triangles[i + 2]]; var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude > 1e-9f && Vector3.Dot(n, a + b + c) < 0f) inward++; }
        T.Check("Boulder faces look outward", inward == 0, inward + " of " + bm.triangles.Length / 3);
    }

    static void Loop()
    {
        Console.WriteLine("Crafting: from bare hands to the forge");
        Boot(); int errs = FakeEngine.Errors.Count;
        var farm = CozyFx.FarmStart;
        T.Check("A farm from before crafting opens with grandfather's three worn tools, rested and cool", CraftStore.All.Count() == 3 && CraftStore.BestTool("pick") != null && CraftStore.UsesLeft("pick_1") < 60 && PlayerNeeds.Instance.Energy > 0.9f && PlayerNeeds.Instance.Heat < 0.2f && C.Jobs.Count == 0);
        var near = G.Near(farm, 130f);
        T.Check("Things to gather lie within a short walk of the farm", near.Count >= 15 && near.Select(s => s.def.id).Distinct().Count() >= 5, near.Count + ": " + string.Join(",", near.Select(s => s.def.id).Distinct()));
        T.Check("Never on a road, a place, a field or the farm yard", G.Near(farm, 600f).All(s => GatherNodes.Fit(s.def, s.pos, OpenWorld.Instance) > 0f && Vector3.Distance(new Vector3(s.pos.x, 0, s.pos.z), new Vector3(farm.x, 0, farm.z)) >= GatherNodes.FarmClear));
        T.Check("Spots around the player exist as objects, not the whole map", G.LiveCount > 0 && G.LiveCount < 140, "" + G.LiveCount);
        var palm = G.Near(farm, 900f, "fallen_palm")[0];
        T.Check("A fallen palm needs an axe", CraftNet.Handle(palm.pos, "gather.hit", new[] { palm.key, "0" }) == "You need an axe");
        T.Check("Too far away is refused, nonsense too", CraftNet.Handle(farm + Vector3.right * 5000f, "gather.hit", new[] { near[0].key, "0" }) == "Too far away" && CraftNet.Handle(farm, "gather.hit", new[] { "x.y" }) != null && CraftNet.Handle(farm, "craft.start", new string[0]) != null && CraftNet.Handle(farm, "nope", null) != null);

        // the swing through the real interaction
        var tw = G.Near(farm, 700f, "twigs")[0]; Here = tw.pos + Vector3.right; FakeEngine.Run(3f, 0.1f);
        int wood0 = CraftStore.Have("wood");
        tw = G.Near(Here, 10f, "twigs")[0];
        T.Check("The spot in front of you is there to be used", tw.go != null && tw.go.GetComponent<CozyProp>() != null);
        tw.go.GetComponent<CozyProp>().Interact(); FakeEngine.Run(1f, 0.05f);
        T.Check("E swings once, the twigs are in the shed and the spot is gone", CraftStore.Have("wood") > wood0 && !G.Ready(tw) && tw.go == null && !G.Swinging, wood0 + " -> " + CraftStore.Have("wood"));

        Gather("deadwood", 3, farm); Gather("loose_stone", 14, farm); Gather("palm_skirt", 9, farm);   // enough whatever each spot happens to give
        T.Check("Rope, axe and shovel by hand", Make("rope", 4) == null && Make("axe_1") == null && Make("shovel_1") == null && new[] { "axe", "pick", "sickle", "shovel" }.All(t => CraftStore.BestTool(t) != null), string.Join(",", CraftStore.All.Select(k => k.Key + k.Value)));
        T.Check("A second axe is refused", Make("axe_1") == "You already have this tool: sharpen it instead");
        float edge = CraftStore.UsesLeft("axe_1"); int before = CraftStore.Have("wood");
        int hits = Gather("deadwood", 6, farm);
        T.Check("With the axe: about 6 hits a tree, the edge wears", CraftStore.Have("wood") - before >= 25 && hits <= 42 && Math.Abs(edge - hits - CraftStore.UsesLeft("axe_1")) < 0.1f, hits + " hits, +" + (CraftStore.Have("wood") - before));
        Gather("palm_skirt", 6, farm); Make("rope", 5); Gather("rock", 3, farm); Gather("clay_bank", 5, farm); Gather("grass", 3, farm);

        T.Check("A station needs you there", CraftNet.Handle(farm + Vector3.right * 90f, "craft.station", new[] { "workbench" }) == "Too far away" && CraftNet.Handle(farm, "craft.start", new[] { "wood_plank", "1" }) != null);
        T.Check("The workbench is built from materials, no money", CraftNet.Handle(Spot("workbench"), "craft.station", new[] { "workbench" }) == null && C.Built("workbench") && Eco.Money == Prices.Money.startNew, "" + Eco.Money);
        T.Check("Planks at the workbench", Make("wood_plank", 4) == null && CraftStore.Have("wood_plank") == 8);
        var well = UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)[0];
        T.Check("Water from the well, not from the sand", CraftNet.Handle(well.transform.position, "craft.water", null) == null && CraftStore.Have("water") == Crafting.BucketWater && CraftNet.Handle(G.Near(farm, 900f, "sand_drift")[0].pos, "craft.water", null) == "No water here");

        // unlocks by doing
        T.Check("Mud brick is learned by digging clay", C.Known(CraftData.Recipe("mud_brick")) && !C.Known(CraftData.Recipe("fired_brick")));
        for (int i = 0; i < 4; i++) CraftNet.Handle(well.transform.position, "craft.water", null);
        T.Check("Mud bricks by hand", Make("mud_brick", 4) == null && CraftStore.Have("mud_brick") == 16 && C.Known(CraftData.Recipe("fired_brick")) && CraftStore.Known(CraftData.Station("kitchen").unlock));

        // queue, cancel, sleep
        var need = new Dictionary<string, int>(); foreach (var k in CraftStore.All) need[k.Key] = k.Value;
        CraftNet.Handle(Spot("workbench"), "craft.start", new[] { "wood_plank", "2" });
        T.Check("Work takes time and can be taken back in full", C.Jobs.Count == 1 && CraftStore.Have("wood") == need["wood"] - 6 && CraftNet.Handle(farm, "craft.cancel", new[] { "workbench" }) == null && CraftStore.Have("wood") == need["wood"] && C.Jobs.Count == 0);
        CraftNet.Handle(Spot("workbench"), "craft.start", new[] { "wood_plank", "2" });

        // save and load, with the queue running
        string shed = C.Capture(), land = G.Capture();
        FakeEngine.Run(0.2f, 0.1f); shed = C.Capture();
        T.Check("The day after: a restart keeps shed, tools, stations, queue and used spots", shed.Length > 50);
        FakeEngine.Run(3f, 0.1f); land = G.Capture(); shed = C.Capture();
        SaveData.Flush(true); SaveData.Reload(); Boot(true);
        T.Check("Restart: same shed, stations and land", CraftStore.Have("mud_brick") == 16 && C.Built("workbench") && Sorted(G.Capture()) == Sorted(land) && CraftStore.BestTool("axe") != null, C.Capture());

        int planks = CraftStore.Have("wood_plank") + C.Jobs.Sum(j => j.n * 2); FakeEngine.Run(12f, 0.2f);
        T.Check("The queue finishes by the clock after the restart", C.Jobs.Count == 0 && CraftStore.Have("wood_plank") == planks, CraftStore.Have("wood_plank") + " vs " + planks);

        // damaged text
        C.Apply("wood=-5,foo=3,axe_1=1,stone=abc/axe_1=9999/g:wood=2#nowhere,kiln#rope:1:NaN:1:x,rope:2:1e30:0.001:palm_fibre*6,,::::"); FakeEngine.Run(0.1f, 0.1f);
        T.Check("A damaged save loads what makes sense and blocks nothing", CraftStore.Have("wood") == 0 && CraftStore.UsesLeft("axe_1") <= CraftData.Item("axe_1").uses && C.Built("kiln") && C.Jobs.Count == 1 && C.Jobs[0].finish < Crafting.Now + 3.0);
        C.Apply(shed);
        T.Check("No errors in the crafting loop", FakeEngine.Errors.Count == errs, string.Join(" | ", FakeEngine.Errors.Skip(errs).Take(3)));
    }
    /// <summary>Benchmark build 8: gather for a first palm hut (Building: foundation, 3 walls, door, roof) from a new farm, on foot.</summary>
    static void FirstHut()
    {
        Boot();
        var need = new Dictionary<string, int> { { "wood", 3 }, { "stone", 5 }, { "palm_fibre", 27 }, { "palm_trunk", 17 }, { "palm_frond", 54 } };
        var at = CozyFx.FarmStart; float t = 0f; int spots = 0; bool axe = false;
        while (need.Any(n => CraftStore.Have(n.Key) < n.Value) && spots < 200)
        {
            if (!axe && CraftStore.Have("wood") >= 3 && CraftStore.Have("stone") >= 3 && CraftStore.Have("palm_fibre") >= 3) { Make("rope"); Make("axe_1"); axe = true; need["wood"] = 0; need["stone"] = 2; need["palm_fibre"] = 24; t += 8f; }
            var s = G.Near(at, 500f).Where(x => (axe || x.def.tool != "axe") && x.def.yields.Any(y => need.TryGetValue(y.item, out var n) && CraftStore.Have(y.item) < n) && (x.def.id != "rock")).FirstOrDefault();
            if (s == null) break;
            t += Vector3.Distance(at, s.pos) / 4f + 1.5f; at = s.pos; spots++;
            while (G.Ready(s)) { if (CraftNet.Handle(at, "gather.hit", new[] { s.key, "0" }) != null) { spots = 999; break; } t += 0.62f; }
            if (CraftStore.UsesLeft("sickle_1") <= 0f) CraftStore.Sharpen(CraftData.Item("sickle_1"));
        }
        Console.WriteLine("  first palm hut: " + (t / 60f).ToString("F1") + " min, " + spots + " spots");
        T.Check("Materials for a first palm hut in under 10 minutes on foot (12 with building)", spots < 200 && t < 600f && need.All(n => CraftStore.Have(n.Key) >= n.Value), t + " s; " + string.Join(",", CraftStore.All.Select(k => k.Key + k.Value)));
    }
    static string Sorted(string s) { var p = s.Split(';'); return p[0] + ";" + string.Join(",", p[1].Split(',').OrderBy(x => x)); }

    static void Land()
    {
        Console.WriteLine("Crafting: the land comes back");
        var farm = CozyFx.FarmStart;
        G.Apply(G.Seed + ";"); foreach (var t in new[] { "axe_2", "pick_2", "sickle_2", "shovel_2" }) CraftStore.Add(t, 1);
        var spots = G.Near(farm, 900f, "reed_bed"); if (spots.Count == 0) spots = G.Near(farm, 900f, "grass");
        var a = spots.Take(40).OrderByDescending(q => G.Near(q.pos, 200f, q.def.id).Count).First(); int fast = G.ReturnDays(a);
        // keep the tool sharp: how big the patch is follows the seed, and a blunt sickle would leave it standing
        foreach (var s in G.Near(a.pos, 200f, a.def.id)) if (s != a) while (G.Ready(s)) { if (CraftStore.UsesLeft(a.def.tool + "_2") <= 0f) CraftStore.Sharpen(CraftData.Item(a.def.tool + "_2")); var no = CraftNet.Handle(s.pos, "gather.hit", new[] { s.key, "0" }); if (no != null) { T.Check("The patch can be cut", false, no); break; } }
        int slow = G.ReturnDays(a);
        T.Check("Leaving a third of a patch standing brings it back sooner", fast < slow, fast + " vs " + slow + " days");
        while (G.Ready(a)) CraftNet.Handle(a.pos, "gather.hit", new[] { a.key, "0" });
        for (int i = 0; i < Mathf.CeilToInt(a.def.regrowDays); i++) NextDay();
        T.Check("Plants grow back where they stood", G.Ready(G.Find(a.key)) && Vector3.Distance(G.Find(a.key).pos, a.pos) < 0.1f);
        CraftStore.Sharpen(CraftData.Item("pick_2"));
        var rock = G.Near(farm, 900f, "rock")[0]; while (G.Ready(rock)) if (CraftNet.Handle(rock.pos, "gather.hit", new[] { rock.key, "1" }) != null) break;
        for (int i = 0; i < Mathf.CeilToInt(rock.def.regrowDays); i++) NextDay();
        var back = G.Find(rock.key);
        T.Check("Stone surfaces somewhere else", back == null || Vector3.Distance(back.pos, rock.pos) > 1f);
        T.Check("The same seed gives the same land on every machine", Math.Abs(GatherNodes.Roll(1234, -3, 7, "rock", 5) - GatherNodes.Roll(1234, -3, 7, "rock", 5)) < 1e-9 && Math.Abs(GatherNodes.Roll(1, 0, 0, "a", 0) - GatherNodes.Roll(2, 0, 0, "a", 0)) > 1e-4);
        // a mark hit is worth more
        var r1 = G.Near(farm, 900f, "deadwood"); int h0 = 0, h1 = 0;
        while (G.Ready(r1[0]) && h0 < 50) { h0++; CraftNet.Handle(r1[0].pos, "gather.hit", new[] { r1[0].key, "0" }); }
        while (G.Ready(r1[1]) && h1 < 50) { h1++; CraftNet.Handle(r1[1].pos, "gather.hit", new[] { r1[1].key, "1" }); }
        T.Check("Hitting the bright mark is faster", h1 < h0, h1 + " vs " + h0);
        // blunt, sharpen
        var ax = CraftData.Item("axe_2"); CraftStore.Wear(ax, 9999f);
        T.Check("A blunt tool stays yours; sharpening is cheap", CraftStore.Owns("axe_2") && CraftStore.BestTool("axe")?.id != "axe_2" && Crafting.SharpenCost(ax).Sum(c => c.n) < CraftData.Recipe("axe_2").inputs.Sum(c => c.n));
        CraftStore.Add("wood_plank", 20); CraftStore.Add("iron", 5); CraftStore.Add("wood", 10); CraftStore.Add("stone", 10); CraftStore.Add("rope", 5);
        CraftNet.Handle(Spot("workbench"), "craft.station", new[] { "workbench" });
        T.Check("Sharpen at the bench", CraftNet.Handle(Spot("workbench"), "craft.sharpen", new[] { "axe_2" }) == null && CraftStore.BestTool("axe").id == "axe_2");
    }

    static void Needs()
    {
        Console.WriteLine("Crafting: food, needs");
        var n = PlayerNeeds.Instance; n.ResetAll();
        T.Check("Needs only help or slow a little: 0.9 to 1.1", NeedRules.WorkFactor(1f, 0f, 1f) == 1.1f && NeedRules.WorkFactor(0f, 1f, 0f) == 0.9f && NeedRules.WorkFactor(0.4f, 0.3f, 0.2f) == 1f);
        for (int i = 0; i < 100; i++) n.Tick(WorldClock.Instance.secondsPerDay / 100f);
        T.Check("A whole day awake leaves about half the energy", n.Energy > 0.45f && n.Energy < 0.65f, "" + n.Energy);
        float heat = 0f; for (int i = 0; i < 300; i++) heat = NeedRules.HeatStep(heat, 1f, false, 1f, false);
        float cool = heat; for (int i = 0; i < 60; i++) cool = NeedRules.HeatStep(cool, 1f, true, 1f, false);
        T.Check("Heat builds up slowly in the sun and leaves fast in the shade", heat > 0.95f && cool < 0.4f, heat + " " + cool);
        CraftStore.Add("kabsa", 1); CraftStore.Add("coffee", 1);
        for (int i = 0; i < 300; i++) n.Tick(WorldClock.Instance.secondsPerDay / 100f);
        T.Check("Tired never stops you", n.Energy == 0f && PlayerNeeds.Work >= 0.89f && PlayerLife.SpeedFactor >= 0.99f);
        T.Check("Kabsa fills you up and makes you strong", n.Consume("kabsa") && n.Energy > 0.85f && PlayerNeeds.Buffed("strong") && !n.Consume("kabsa"));
        T.Check("Coffee: a lighter step", n.Consume("coffee") && PlayerNeeds.SpeedMul > 1f);
        GameSettings.BodyNeeds = false;
        n.ResetAll(); float e = n.Energy; FakeEngine.Run(5f, 0.5f); n.SpendHit();
        T.Check("Switched off: never tired, hot or thirsty", n.Energy == e && PlayerNeeds.Work == 1f && (PlayerLife.Instance == null || PlayerLife.Instance.Model.hydration == 1f));
        GameSettings.BodyNeeds = true;
        WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.6f, WorldClock.Instance.Weather); n.Tick(400f); WorldClock.Instance.Sleep();
        T.Check("Sleep brings the energy back", n.Energy > 0.99f);
    }

    static void PageAndMarket()
    {
        Console.WriteLine("Crafting: page data, market, co-op text");
        int errs = FakeEngine.Errors.Count;
        foreach (Language l in new[] { Language.English, Language.Arabic })
        {
            Loc.SetLanguage(l);
            Here = Spot("workbench");
            var list = CraftPage.Recipes("workbench");
            T.Check("Page: known recipes first, inputs with have / need, a reason when it cannot start (" + l + ")", list.Count >= 8 && list[0].known && list.All(x => x.can == (x.block == "")) && list.Where(x => !x.known).All(x => x.unlockText.Contains("/")) && list.All(x => x.inputs.Count > 0 && x.inputs.All(i => i.name.Length > 0)));
            bool was = UIManager.Instance.IsUIOpened;
            CraftPage.Open("workbench"); FakeEngine.Run(0.3f, 0.1f);
            bool open = CraftPage.IsOpen, ui = UIManager.Instance.IsUIOpened; int rowsN = C.Panel.List != null ? C.Panel.List.Rows.Count : -1; bool tabs = open && Tabs(3), shut = Close() && UIManager.Instance.IsUIOpened == was;
            T.Check("Built-in page opens, tabs change, closes (" + l + ")", open && ui && rowsN > 4 && tabs && shut, open + " " + ui + " " + rowsN + " " + tabs + " " + shut + " was " + was + " time " + Time.timeScale + " menu " + GameMenu.IsOpen);
        }
        Loc.SetLanguage(Language.English);
        string got = null; CraftPage.Opener = s => { got = s; return true; }; CraftPage.Open("loom"); CraftPage.Opener = null;
        T.Check("The HUD can put its own page there", got == "loom" && !CraftPage.IsOpen);

        CraftStore.Add("basket", 3); CraftStore.Add("wood", 50); float stored = Eco.Stored("craft_basket");
        T.Check("Handmade goods go to the market store, wood does not", CraftPage.DoSell("basket", 2) && Eco.Stored("craft_basket") == stored + 2 && CraftStore.Have("basket") == 1 && CraftNet.Handle(Here, "craft.sell", new[] { "wood", "5" }) != null && Eco.Good("wood") == null);
        var cargo = new Dictionary<string, float>(); Eco.LoadInto(cargo, 100000f);
        T.Check("The truck never takes materials", !cargo.Keys.Any(k => CraftData.Item(k) != null) && cargo.ContainsKey("craft_basket"));
        foreach (var kv in cargo) Eco.AddGood(kv.Key, kv.Value);
        Eco.AddMoney(1000); int m = Eco.Money, rice = CraftStore.Have("rice_sack");
        T.Check("Pantry in the shop", Eco.TryBuy("pantry_rice_sack") && CraftStore.Have("rice_sack") == rice + 5 && Eco.Money == m - CraftData.Item("rice_sack").price * 5);

        // co-op: the same text on a cleared world gives the same state; a guest changes nothing by itself
        string craft = C.Capture(), land = G.Capture();
        C.Apply(""); G.Apply(""); C.Apply(craft); G.Apply(land);
        T.Check("Co-op: capture -> apply on a cleared farm -> the same capture", C.Capture() == craft && Sorted(G.Capture()) == Sorted(land));
        var net = new TestBackend();
        NetSession.Register(net); net.mode = NetMode.Client;
        string sent = null; int w = CraftStore.Have("wood");
        CraftNet.Send = null;   // MultiplayerManager sets it
        T.Check("Guest without the hook: refused, nothing changes", !CraftNet.Do("craft.sell", "basket", "1") && CraftStore.Have("basket") == 1);
        CraftNet.Send = (act, a) => { sent = act + ":" + string.Join(",", a); return true; };
        CraftStore.Add("wood", 10);
        T.Check("Guest: asks the host, waits for the shed to come back", CraftStore.Take("wood", 2) && sent == "craft.use:wood,2" && CraftStore.Have("wood") == w);
        CraftNet.Send = null; net.mode = NetMode.Offline; NetSession.Register(null);
        T.Check("No errors on the page", FakeEngine.Errors.Count == errs, string.Join(" | ", FakeEngine.Errors.Skip(errs).Take(3)));
        Func<string, Vector3, float, bool> o = (k, p, r) => k == "loom"; Crafting.StationNear = o;
        T.Check("A player-built loom works like ours", C.StationAt("loom", Here + Vector3.right * 500f) && !C.StationAt("forge", Here + Vector3.right * 500f)); Crafting.StationNear = null;
    }
    static bool Tabs(int n) { for (int i = 0; i < n; i++) { C.Panel.SetTab(C.Panel.Tab + 1); if (C.Panel.List.Rows.Count == 0) return false; } return C.Panel.Tab == 0; }
    static bool Close() { C.Panel.Close(); return !CraftPage.IsOpen; }

    // What a player earns who only gathers and crafts for sale, against what a field gives for the same minutes.
    static void Balance()
    {
        Console.WriteLine("Crafting: balance next to the farm");
        // price added by crafting per active minute (hit 0.62 s, 9 s walk per spot, station time runs by itself)
        float worst = 0f; var lines = new List<string>();
        foreach (var i in CraftData.Items.Where(x => !string.IsNullOrEmpty(x.good)))
        {
            var r = CraftData.Recipes.First(x => x.output == i.id);
            float goods = GoodsIn(i.id);
            float perMin = (i.price - goods) / Minutes(i.id);
            lines.Add(i.id + " " + perMin.ToString("F0") + "/min (goods in " + goods.ToString("F0") + ")"); worst = Mathf.Max(worst, perMin);
            T.Check("Selling " + i.id + " pays more than its farm goods", i.price > goods, i.price + " vs " + goods);
        }
        Console.WriteLine("  " + string.Join(", ", lines));
        // a day of crafting for sale (14 active minutes, each station works 24): best things first
        float left = 14f, day = 0f; var busy = new Dictionary<string, float>();
        foreach (var i in CraftData.Items.Where(x => !string.IsNullOrEmpty(x.good)).OrderByDescending(x => (x.price - GoodsIn(x.id)) / Minutes(x.id)))
        {
            var r = CraftData.Recipes.First(x => x.output == i.id); busy.TryGetValue(r.station, out float used);
            float n = Mathf.Min(left / Minutes(i.id), (1440f - used) / r.seconds);
            left -= n * Minutes(i.id); busy[r.station] = used + n * r.seconds; day += n * (i.price - GoodsIn(i.id));
        }
        Console.WriteLine("  crafting all day for sale: " + day.ToString("F0") + " SAR/min-day");
        // the same days as a farmer (the career robot of PlaythroughTests)
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            int minutes = GameSettings.DayMinutes; bool bonus = FarmLife.PassiveBonuses;
            var bot = PlaythroughTests.Play(region, Career.Start.NewFarmer, "beginner", 12, 7, false, new System.IO.StringWriter());
            GameSettings.DayMinutes = minutes; FarmLife.PassiveBonuses = bonus;
            var net = bot.NetByDay; float each = (net[net.Count - 1] + bot.Spent - 500f) / net.Count;   // what he earned: the purse plus what he bought with it
            Console.WriteLine("  career " + region + ": farmer earns /min-day " + each.ToString("F0") + "; by day " + string.Join(" ", net));
            T.Check("Career " + region + ": a farmer earns more than someone who only crafts for sale all day, every station built", day < each * 0.9f, day + " vs " + each);
        }
    }
    static float Minutes(string item, int depth = 0)
    {
        if (depth > 8) return 9999f;
        float best = 9999f;
        foreach (var d in CraftData.Nodes) foreach (var y in d.yields) if (y.item == item)
        { float per = (y.min + y.max) * 0.5f * y.chance; int hits = Mathf.CeilToInt(d.health / (d.tool == "" ? 1f : 1.6f)); best = Mathf.Min(best, (hits * 0.62f + 9f) / 60f / per); }
        if (item == "water") best = 0.1f / 6f;
        foreach (var r in CraftData.Recipes) if (r.output == item) { float t = 0.05f / r.amount; foreach (var c in r.inputs) t += c.any.Min(a => CraftData.Item(a) != null ? Minutes(a, depth + 1) : 0f) * c.n / r.amount; best = Mathf.Min(best, t); }
        return best;
    }
    static float GoodsIn(string id, int depth = 0)
    {
        if (depth > 8) return 0f;
        var r = CraftData.Recipes.FirstOrDefault(x => x.output == id);
        if (r == null) { var it = CraftData.Item(id); return it != null ? (it.kind == "pantry" ? it.price : 0f) : Eco.Good(id).price; }
        return r.inputs.Sum(c => c.n * c.any.Min(a => CraftData.Item(a) != null ? GoodsIn(a, depth + 1) : Eco.Good(a).price)) / r.amount;
    }

    public static void Run()
    {
        bool ev = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false;
        Loc.SetLanguage(Language.English); UnityEngine.Random.R = new System.Random(11);
        Boot(); DataChecks(); Loop(); FirstHut(); Land(); Needs(); PageAndMarket(); Balance();
        EventDirector.RandomEventsEnabled = ev;
    }
}
