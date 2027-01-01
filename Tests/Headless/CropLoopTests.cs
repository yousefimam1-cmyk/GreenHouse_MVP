// Every field crop of both maps, from bare ground to money: the tool the farm itself suggests at each step, harvest, store, sell.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class CropLoopTests
{
    public static void Run()
    {
        Console.WriteLine("Crop loop: plough, sow, fertilise, water, harvest, store, sell");
        var events = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false;
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            PlaythroughTests.Boot(); PlaythroughTests.NewFarm(region, Career.Start.NewFarmer, 3);
            Loc.SetLanguage(Language.English); int e0 = FakeEngine.Errors.Count;
            var ff = FarmFields.Instance; var eco = EconomyManager.Instance; var f = ff.Fields[0]; eco.AddMoney(100000);
            var bad = new List<string>(); var crops = eco.AvailableFieldCrops();
            foreach (var c in crops)
            {
                var path = new List<string>();
                f.ResetSoil(FcData.CurrentRegion); ff.UnloadTank(); FieldBales.FetchAll();
                eco.AddSeeds(c.id, 20); ff.SetSowCrop(c.id);
                for (int step = 0; step < 4; step++)
                {
                    var t = FieldDriver.BestTool(f);
                    if (t != FieldTool.Plough && t != FieldTool.Seeder && t != FieldTool.Baler && t != FieldTool.Roller) break;
                    path.Add(t.ToString()); FC.Whole(f, t, true, t == FieldTool.Seeder ? c.id : null);
                }
                if (FC.Sown(f) < f.Cells * 9 / 10 || FC.Crop(f) != c.id) { bad.Add(c.id + " not sown (" + string.Join(">", path) + ", " + FC.Sown(f) + "/" + f.Cells + ")"); continue; }
                FC.Whole(f, FieldTool.Spreader, true, null, "urea");
                FC.Wet(f, 0.8f); FC.Ripen(f);
                var cut = FieldDriver.BestTool(f);
                if (cut != FieldTool.Harvester && cut != FieldTool.Mower) { bad.Add(c.id + " ripe but the farm suggests " + cut); continue; }
                float had = eco.Stored(c.id), hay = eco.Stored("hay") + eco.Stored("silage"), money = eco.Money;
                int loads = 0;
                do { FC.Whole(f, cut); ff.UnloadTank(); loads++; } while (cut == FieldTool.Harvester && FC.Ripe(f) > 0 && loads < 12);
                if (cut == FieldTool.Mower)
                {
                    f.swathDry = 1f;
                    var bale = FieldDriver.BestTool(f);
                    if (bale != FieldTool.Baler) { bad.Add(c.id + " mown but the farm suggests " + bale); continue; }
                    FC.Whole(f, FieldTool.Baler);
                    FieldBales.FetchAll();
                }
                var got = eco.Data.goods.Where(g => eco.Stored(g.id) > 0.01f && (g.id == c.id || (cut == FieldTool.Mower))).Select(g => g.id).ToList();
                if (got.Count == 0) { bad.Add(c.id + " nothing in the store"); continue; }
                var cargo = got.ToDictionary(g => g, g => eco.Stored(g));
                int paid = MarketManager.Instance.Sell(cargo, new List<string>());
                if (paid <= 0 && eco.Money <= money) bad.Add(c.id + " could not be sold (" + string.Join(",", got) + ")");
                foreach (var g in got) eco.TakeGood(g, eco.Stored(g));
                var after = FieldDriver.BestTool(f);
                if (after == FieldTool.Harvester || after == FieldTool.Mower) bad.Add(c.id + " still asks to cut after the harvest");
                Console.WriteLine("  " + region + " " + c.id + ": " + string.Join(">", path) + ">" + cut + " stored " + string.Join(",", cargo.Select(x => x.Key + " " + x.Value.ToString("F0"))) + " sold " + paid + " next " + after + " tank loads " + loads);
            }
            T.Check("Crop loop " + region + ": all " + crops.Count + " field crops go from bare ground to money", crops.Count > 3 && bad.Count == 0, string.Join("; ", bad));
            T.Check("Crop loop " + region + ": no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        }
        MapExtras();
        EventDirector.RandomEventsEnabled = events;
    }

    // the round map's size and the field colours, as the keys and the full map's bottom bar give them
    static void MapExtras()
    {
        var map = Minimap.Instance; var ff = FarmFields.Instance;
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        var ui = UIManager.Instance; for (int i = 0; i < 60 && ui.IsUIOpened; i++) { ui.SetExternalPanel(false); FakeEngine.Run(0.5f); }
        T.Check("Minimap: no panel in the way", !ui.IsUIOpened);
        PlayerPrefs.SetInt("mazraa.minimap", 0);
        int start = map.SizeMode; map.CycleSize(); float far = map.miniRange; map.CycleSize(); bool hidden = map.MiniHidden; FakeEngine.Run(0.2f); bool off = !map.MiniRoot.gameObject.activeSelf; map.CycleSize(); FakeEngine.Run(0.2f);
        T.Check("Minimap: near, far, hidden, near again", start == 0 && far == Minimap.FarRange && hidden && off && map.SizeMode == 0 && map.miniRange == Minimap.NearRange && map.MiniRoot.gameObject.activeSelf, start + " " + far + " " + hidden + " " + off);
        map.SetFull(true); var layer = ff.MapLayer; map.MapKey("'"); var next = ff.MapLayer; for (int i = 0; i < 4; i++) map.MapKey("'"); map.MapKey("Esc");
        T.Check("Full map: its bar changes the field colours and closes", next != layer && ff.MapLayer == layer && !map.FullOpen, layer + " > " + next);
        var ripe = new FieldSummary { cells = 10, sown = 10, ripe = 10 }; var thirsty = new FieldSummary { cells = 10, sown = 10, dry = 8 }; var bare = new FieldSummary { cells = 10, untilled = 10 }; var ready = new FieldSummary { cells = 10, ploughed = 10 };
        var seen = new[] { ripe, thirsty, bare, ready }.Select(x => FarmFieldObject.LayerColor(x, FieldMapLayer.Job)).Distinct().Count();
        T.Check("Field colours: cut, water, plough and sow each have their own", seen == 4, seen + "");
    }
}
