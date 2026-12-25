// PlantingPlanner (Assets/Scripts/FarmCore/PlantingPlanner.cs, docs/PLANTING_DESIGN.md): scoring, reasons, rotation, companions,
// seed rate, combos, surprises, mastery and "apply best plan" on a real field of the main world.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class PlantingTests
{
    static PlanContext Ctx(Season s, string last = "", bool sampled = true, bool irrigated = true, params string[] crops)
    {
        var prices = new Dictionary<string, float> { { "wheat", 1.55f }, { "millet", 2.2f }, { "tomato", 2.3f }, { "alfalfa", 1.3f }, { "onion", 1.8f }, { "potato", 2f }, { "watermelon", 1.5f }, { "sorghum", 2.4f } };
        return new PlanContext
        {
            season = s, lastCrop = last, sampled = sampled, irrigated = irrigated, n = 200f, ph = 7.6f, ec = 1.0f,
            crops = crops.ToList(),
            price = id => prices.TryGetValue(id, out var v) ? v : 5f,
            seedCostHa = id => { var e = EconomyManager.Instance.FieldCrop(id); return e != null ? e.seedPrice * 10f : 10000f; },
        };
    }

    static float Best(PlanContext x) => x.crops.Select(id => { var c = FcData.Crop(id); float w = PlantingPlanner.WaterScore(c, x); return PlantingPlanner.ProfitHa(c, x, PlantingPlanner.BestDensity(c, x, w), w); }).Max();

    public static void Run()
    {
        Console.WriteLine("Planting planner: scoring, rotation, companions, seed rate, surprises, apply best plan");
        Loc.SetLanguage(Language.English);
        var d = PlantingPlanner.Data;
        T.Check("Planner data: weights add to 100, companions, combos and rare variants from planting.json",
            Math.Abs(d.wSeason + d.wRotation + d.wSoil + d.wWater + d.wMarket - 100f) < 0.01f && d.companions.Length >= 5 && d.combos.Length == 3 && d.rare.Length >= 4);

        // season: wheat (autumn) beats millet (summer) in autumn, and the reason says why
        var x = Ctx(Season.Autumn, "", true, true, "wheat", "millet");
        var rank = PlantingPlanner.Rank(x);
        var wheat = rank.First(p => p.crop == "wheat"); var millet = rank.First(p => p.crop == "millet");
        T.Check("Planner: in-season crop ranks first (wheat in autumn over summer millet)", rank[0].crop == "wheat" && wheat.score > millet.score + 20f && wheat.inSeason && !millet.inSeason, wheat.score + " vs " + millet.score);
        T.Check("Planner: 0-100 score, 1-5 stars, top 3 reasons with text", rank.All(p => p.score >= 0f && p.score <= 100f && p.stars >= 1 && p.stars <= 5) && wheat.Top().Count <= 3 && wheat.Top().Count >= 2
            && wheat.Top().Any(r => r.text.Contains("In the sowing window")) && millet.Top().Any(r => r.points < 0f), string.Join(" | ", wheat.Top().Select(r => r.text)));
        var xs = Ctx(Season.Summer, "", true, true, "wheat", "millet");
        T.Check("Planner: next season the ranking flips (millet in summer)", PlantingPlanner.Rank(xs)[0].crop == "millet");

        // rotation: wheat after alfalfa (legume) beats wheat after wheat; combo legumes then cereal
        var afterLegume = PlantingPlanner.Score("wheat", Ctx(Season.Autumn, "alfalfa", true, true, "wheat"), 50000f, null);
        var afterWheat = PlantingPlanner.Score("wheat", Ctx(Season.Autumn, "wheat", true, true, "wheat"), 50000f, null);
        var tomAfterPotato = PlantingPlanner.Score("tomato", Ctx(Season.Autumn, "potato", true, true, "tomato"), 600000f, null);
        T.Check("Planner: rotation bonus (wheat after alfalfa > after wheat) with the legume-then-cereal combo", afterLegume.score > afterWheat.score + 5f && afterLegume.combos.Contains("legume_cereal") && !afterWheat.combos.Contains("legume_cereal")
            && afterLegume.reasons.Any(r => r.text.Contains("Good rotation after")), afterLegume.score + " vs " + afterWheat.score);
        T.Check("Planner: same family again is flagged (tomato after potato)", tomAfterPotato.reasons.Any(r => r.points < 0f && r.text.Contains("Same crop family again")));

        // companions and conflicts
        T.Check("Planner: companion bonus (wheat + alfalfa) and conflicts (onion + alfalfa, tomato + potato)",
            PlantingPlanner.Companion("wheat", "alfalfa") > 0.05f && PlantingPlanner.Companion("onion", "alfalfa") < 0f && PlantingPlanner.Companion("tomato", "potato") < 0f && PlantingPlanner.Companion("wheat", "wheat") == 0f);
        var xc = Ctx(Season.Autumn, "", true, true, "wheat", "alfalfa", "onion");
        float bc = Best(xc);
        var inter = PlantingPlanner.Score("wheat", xc, bc, "");
        var solo = PlantingPlanner.Score("wheat", xc, bc, null);
        var clash = PlantingPlanner.Score("onion", Ctx(Season.Winter, "", true, true, "onion", "alfalfa"), bc, "alfalfa");
        var onionSolo = PlantingPlanner.Score("onion", Ctx(Season.Winter, "", true, true, "onion", "alfalfa"), bc, null);
        T.Check("Planner: picks an intercrop partner by itself (wheat + alfalfa) and it scores higher", inter.pattern == PlantPattern.Intercrop && inter.partner == "alfalfa" && inter.companion > 0f && inter.score > solo.score, inter.partner + " " + inter.score + " vs " + solo.score);
        T.Check("Planner: a conflicting partner lowers the plan and says so", clash.companion < 0f && clash.score < onionSolo.score && clash.reasons.Any(r => r.points < 0f && r.text.Contains("Onion stunts legumes")));
        T.Check("Planner: row crops without a partner use a grid, others rows", PlantingPlanner.Score("tomato", Ctx(Season.Autumn, "", true, true, "tomato"), 1f, null).pattern == PlantPattern.Grid && solo.pattern == PlantPattern.Rows);

        // seed rate: high pays on valuable irrigated tomatoes, not on wheat, not without water
        var tc = FcData.Crop("tomato"); var wc = FcData.Crop("wheat");
        var wet = Ctx(Season.Autumn, "", true, true, "tomato"); var dry = Ctx(Season.Autumn, "", true, false, "tomato");
        T.Check("Seed rate: high on irrigated tomatoes, normal on wheat, never high when the crop goes thirsty",
            PlantingPlanner.BestDensity(tc, wet, PlantingPlanner.WaterScore(tc, wet)) == 2 && PlantingPlanner.BestDensity(wc, wet, PlantingPlanner.WaterScore(wc, wet)) == 1 && PlantingPlanner.BestDensity(tc, dry, PlantingPlanner.WaterScore(tc, dry)) != 2);
        T.Check("Seed rate: trade-off text (High: +6% yield, +30% seed)", PlantingPlanner.DensityTradeOff(2).Contains("+6%") && PlantingPlanner.DensityTradeOff(2).Contains("+30%") && PlantingPlanner.DensityTradeOff(0).Contains("-25%"), PlantingPlanner.DensityTradeOff(2));

        // soil test and water
        var salty = Ctx(Season.Winter, "", true, true, "onion", "sorghum"); salty.ec = 6f;
        var unk = Ctx(Season.Winter, "", false, true, "onion");
        T.Check("Soil test: salty soil sinks onion and is explained; no test = a guess", PlantingPlanner.Score("onion", salty, 1f, null).reasons.Any(r => r.text.Contains("Salty soil")) && PlantingPlanner.Score("onion", salty, 1f, null).score < PlantingPlanner.Score("onion", Ctx(Season.Winter, "", true, true, "onion"), 1f, null).score
            && PlantingPlanner.Score("onion", unk, 1f, null).reasons.Any(r => r.text.Contains("No soil test")));
        var rice = Ctx(Season.Summer, "", true, false, "rice");
        T.Check("Water: rice without canal or irrigation is flagged", PlantingPlanner.Score("rice", rice, 1f, null).reasons.Any(r => r.text.Contains("canal")));

        // combos from the farm: bees near the orchard, palm windbreak
        var bees = Ctx(Season.Autumn, "", true, true, "alfalfa"); bees.hives = 2; bees.orchardTrees = 3; bees.palms = 2;
        var nob = PlantingPlanner.Score("alfalfa", Ctx(Season.Autumn, "", true, true, "alfalfa"), 1f, null); var withb = PlantingPlanner.Score("alfalfa", bees, 1f, null);
        T.Check("Combos: bees near the orchard and palm windbreak add points and yield", withb.combos.Contains("bees_orchard") && withb.combos.Contains("palm_windbreak") && withb.score > nob.score && withb.yieldMul > 1.05f, withb.yieldMul + "");

        // surprises: only perfect plans, seeded dice
        var perfect = new CropPlan { crop = "wheat", score = 95f, inSeason = true };
        var good = new CropPlan { crop = "wheat", score = 70f, inSeason = true };
        var rng = new System.Random(7);
        int giant = 0, rare = 0, none = 0;
        for (int i = 0; i < 2000; i++)
        {
            if (PlantingPlanner.Roll(good, true, rng) != PlantSurprise.None) none++;
            if (PlantingPlanner.Roll(perfect, false, rng) != PlantSurprise.None) none++;
            var s = PlantingPlanner.Roll(perfect, true, rng);
            if (s == PlantSurprise.Giant) giant++; else if (s == PlantSurprise.Rare) rare++;
        }
        T.Check("Surprises: giant crop / rare variant only when the plan is perfect and the soil tested (seeded RNG)", none == 0 && giant > 60 && giant < 190 && rare > 25 && rare < 110, giant + " giant, " + rare + " rare, " + none + " wrong");
        var a1 = new System.Random(42); var a2 = new System.Random(42);
        T.Check("Surprises: the same seed rolls the same", Enumerable.Range(0, 50).All(i => PlantingPlanner.Roll(perfect, true, a1) == PlantingPlanner.Roll(perfect, true, a2)) && PlantingPlanner.RareName("wheat").Contains("Golden"));

        Scene();
    }

    static void Scene()
    {
        var ff = FarmFields.Instance; var eco = EconomyManager.Instance;
        if (ff == null || eco == null) { T.Check("Planner scene: FarmFields and economy", false); return; }
        float xp0 = PlantingPlanner.Xp; string sow0 = ff.SowCrop; int dens0 = ff.Density;
        PlantingPlanner.SetXp(0f);
        T.Check("Mastery: a new planter sees one score; apply best plan is locked", GameModes.EverythingUnlocked || (PlantingPlanner.Level == 1 && PlantingPlanner.ActionCount == 1));
        var f = ff.CreateField(977, "Field 977", new Vector3(260f, 0f, 260f), Quaternion.identity, 10f, 14f, "test");
        f.ResetSoil(FcData.CurrentRegion);
        FC.Prepare(f);
        int worked = FC.Worked(f);
        if (!GameModes.EverythingUnlocked) T.Check("Mastery: apply is refused below skill 3", PlantingPlanner.ApplyBest(f) == 0 && FC.Sown(f) == 0);
        PlantingPlanner.SetXp(PlantingPlanner.Data.applyBestXp);
        T.Check("Mastery: skill XP unlocks the auto-planner and apply best plan (5 field actions)", PlantingPlanner.Level == 3 && PlantingPlanner.ActionCount == 5 && PlantingPlanner.ActionName(4).Contains("Apply best plan"));
        foreach (var c in eco.Data.fieldCrops) if (EconomyManager.Available(c)) eco.AddSeeds(c.id, 6);
        var list = PlantingPlanner.Suggestions(f);
        var best = list[0];
        var lines = PlantingPlanner.Lines(f, 1);
        T.Check("Fields page: ranked suggestions with stars, score and reasons", list.Count >= 3 && lines.Count >= 7 && lines.Any(l => l.Contains("1. ") && l.Contains("/100")), string.Join(" / ", lines.Take(4)));
        float xpBefore = PlantingPlanner.Xp;
        int sown = PlantingPlanner.ApplyBest(f);
        ff.FlushHarvests(true);
        bool partnerOk = best.pattern != PlantPattern.Intercrop || FC.Count(f, i => f.crop[i] == FcData.CropIndex(best.partner)) > 0;
        T.Check("Apply best plan: one click sows the worked field with the best crop at its seed rate", sown > 0 && FC.Sown(f) == worked && FC.Crop(f) == best.crop && f.plantedCrop == best.crop && ff.SowCrop == best.crop && ff.Density == best.density && partnerOk,
            best.crop + " " + best.pattern + " " + sown + "/" + worked + " " + FC.Crop(f));
        T.Check("Apply best plan: plan bonuses applied once and planting XP earned", PlantingPlanner.Pending(f) == null && PlantingPlanner.Xp > xpBefore && f.rotation >= best.yieldMul * 0.999f, f.rotation + " " + PlantingPlanner.Xp);

        // Arabic
        Loc.SetLanguage(Language.Arabic);
        string ar = string.Join("\n", PlantingPlanner.Lines(f, 4));
        Loc.SetLanguage(Language.English);
        T.Check("Planner: Fields page plan block in Arabic", ar.Any(ch => ch >= '؀' && ch <= 'ۿ') && !ar.Contains("Planting skill"), ar.Length > 80 ? ar.Substring(0, 80) : ar);

        ff.RemoveField(f, true);
        ff.SetSowCrop(sow0); ff.SetDensity(dens0); PlantingPlanner.SetXp(xp0);
    }
}
