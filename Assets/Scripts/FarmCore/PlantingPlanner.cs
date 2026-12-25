using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// The planting planner (docs/PLANTING_DESIGN.md, data Resources/Data/planting.json). Scores every crop for a field from the
// sowing window, rotation, soil test, water and market, explains the top 3 reasons, proposes a pattern (rows / grid /
// intercrop with a companion), a seed rate, combos (legumes then cereal, bees near the orchard, palm windbreak) and rolls
// surprises (giant crop, rare variant) when a plan is perfect. Planting skill XP unlocks the ranked suggestions and the
// one-click "Apply best plan". The scoring is pure (PlanContext in, CropPlan out) so it is tested headless.

[Serializable] public class PlCompanion { public string a = "", b = "", en = "", ar = ""; public float bonus; }
[Serializable] public class PlCombo { public string id = "", needs = "", en = "", ar = ""; public string[] families; public float points, yield; }
[Serializable] public class PlRare { public string crop = "", en = "", ar = ""; }

[Serializable] public class PlantingFile
{
    public float wSeason = 30f, wRotation = 18f, wSoil = 18f, wWater = 16f, wMarket = 18f;
    public float nextSeasonScore = 0.35f, unknownSoil = 0.6f, highSeedWaterPenalty = 0.08f, gridYield = 1.03f;
    public float perfectScore = 85f, giantChance = 0.06f, giantYield = 1.4f, rareChance = 0.03f, rareYield = 1.25f;
    public float xpPlant = 8f, xpSample = 4f, xpSurprise = 15f, autoPlanXp = 30f, applyBestXp = 90f;
    public PlCompanion[] companions = new PlCompanion[0];
    public PlCombo[] combos = new PlCombo[0];
    public PlRare[] rare = new PlRare[0];
}

public enum PlantPattern { Rows, Grid, Intercrop }
public enum PlantSurprise { None, Giant, Rare }

/// <summary>Everything the planner needs to know about one field and the farm (built from the scene by For, or by tests).</summary>
public class PlanContext
{
    public Season season = Season.Autumn;
    public string lastCrop = "";
    public bool sampled;
    public float n = 200f, ph = 7.8f, ec = 1.5f;
    public bool irrigated, canal, irrigationBanned;
    public int hives, orchardTrees, palms;
    public List<string> crops = new List<string>();
    public Func<string, float> price = id => 1f;
    public Func<string, float> seedCostHa = id => 0f;
}

public class PlanReason { public string text; public float points; }

public class CropPlan
{
    public string crop = "", partner = "", partnerWhy = "";
    public PlantPattern pattern;
    public int density = 1;
    public float score, yieldMul = 1f, profitHa, water = 1f, companion;
    public int stars;
    public bool inSeason;
    public readonly List<PlanReason> reasons = new List<PlanReason>();
    public readonly List<string> combos = new List<string>();
    /// <summary>The 3 reasons that moved the score most (good or bad), translated, not shaped.</summary>
    public List<PlanReason> Top(int k = 3)
    {
        var l = new List<PlanReason>(reasons);
        l.Sort((a, b) => Mathf.Abs(b.points).CompareTo(Mathf.Abs(a.points)));
        if (l.Count > k) l.RemoveRange(k, l.Count - k);
        return l;
    }
}

public static class PlantingPlanner
{
    public const string P = FarmFields.P + "plan.";
    public static readonly float[] DensityYield = { 0.9f, 1f, 1.06f };   // matches FarmSim.CellKg

    private static PlantingFile data;
    /// <summary>Surprise dice (tests seed it).</summary>
    public static System.Random Rng = new System.Random();
    private static readonly Dictionary<int, CropPlan> pending = new Dictionary<int, CropPlan>();
    private static readonly Dictionary<int, bool> sownByPlanner = new Dictionary<int, bool>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { data = null; pending.Clear(); sownByPlanner.Clear(); Rng = new System.Random(); }

    public static PlantingFile Data
    {
        get
        {
            if (data != null) return data;
            var json = Resources.Load<TextAsset>("Data/planting");
            try { data = json != null ? JsonUtility.FromJson<PlantingFile>(json.text) : null; }
            catch (Exception e) { Debug.LogError("[Planting] Invalid planting.json: " + e.Message); }
            if (data == null) data = new PlantingFile();
            if (data.companions == null) data.companions = new PlCompanion[0];
            if (data.combos == null) data.combos = new PlCombo[0];
            if (data.rare == null) data.rare = new PlRare[0];
            return data;
        }
    }

    private static string Pick(string en, string ar) => Loc.IsArabic && !string.IsNullOrEmpty(ar) ? ar : en;

    // ------------------------------------------------------------------ pure scoring

    /// <summary>Companion bonus (or conflict, negative) of two crops grown side by side, by family; with its text.</summary>
    public static float Companion(string cropA, string cropB, out string why)
    {
        why = "";
        if (string.IsNullOrEmpty(cropA) || string.IsNullOrEmpty(cropB) || cropA == cropB) return 0f;
        string fa = FcData.Family(cropA), fb = FcData.Family(cropB);
        foreach (var c in Data.companions)
            if ((c.a == fa && c.b == fb) || (c.a == fb && c.b == fa)) { why = Pick(c.en, c.ar); return c.bonus; }
        return 0f;
    }

    public static float Companion(string a, string b) { string w; return Companion(a, b, out w); }

    private static float SeasonScore(string crop, Season s, out bool inSeason)
    {
        inSeason = FcData.InSowingWindow(crop, s);
        if (inSeason) return 1f;
        return FcData.InSowingWindow(crop, (Season)(((int)s + 1) % 4)) ? Data.nextSeasonScore : 0f;
    }

    /// <summary>0-1 water fit: what the field can give over what the crop needs.</summary>
    public static float WaterScore(FcCropDef c, PlanContext x)
    {
        float need = c.flood ? 1.4f : Mathf.Max(0.2f, c.et / 500f);
        float avail = x.irrigationBanned ? 0.25f : x.irrigated ? 1.2f : x.canal ? 0.8f : 0.45f;
        if (c.flood && !x.canal && !x.irrigated) avail = 0.1f;
        return Mathf.Clamp01(avail / need);
    }

    /// <summary>Yield (kg/ha) x price x cuts minus seed, per hectare at a seed rate.</summary>
    public static float ProfitHa(FcCropDef c, PlanContext x, int density, float water)
    {
        float y = DensityYield[density];
        if (density == 2) y -= Data.highSeedWaterPenalty * 2f * (1f - water);
        if (density == 0) y += Data.highSeedWaterPenalty * (1f - water);
        return c.yieldT * 1000f * Mathf.Max(1, c.cuts) * x.price(c.id) * y - x.seedCostHa(c.id) * FarmAgronomy.DensitySeed[density];
    }

    /// <summary>The most profitable seed rate (0 low, 1 normal, 2 high) for a crop on this field.</summary>
    public static int BestDensity(FcCropDef c, PlanContext x, float water)
    {
        int best = 1; float v = ProfitHa(c, x, 1, water);
        for (int d = 0; d <= 2; d += 2) { float p = ProfitHa(c, x, d, water); if (p > v + 0.5f) { v = p; best = d; } }
        return best;
    }

    /// <summary>"High: +6% yield, +30% seed" (translated, not shaped).</summary>
    public static string DensityTradeOff(int d)
    {
        int y = Mathf.RoundToInt((DensityYield[d] - 1f) * 100f), s = Mathf.RoundToInt((FarmAgronomy.DensitySeed[d] - 1f) * 100f);
        return FcText.R(FarmAgronomy.DensityNames[d]) + ": " + (y >= 0 ? "+" : "") + y + "% " + FcText.R("yield") + ", " + (s >= 0 ? "+" : "") + s + "% " + FcText.R("seed");
    }

    private static void Add(CropPlan p, float points, string text) { if (!string.IsNullOrEmpty(text)) p.reasons.Add(new PlanReason { text = text, points = points }); }

    /// <summary>Score one crop (partner: force an intercrop partner, "" = let the planner pick, null = none).</summary>
    public static CropPlan Score(string crop, PlanContext x, float bestProfit, string partner = "")
    {
        var d = Data;
        var c = FcData.Crop(crop);
        var p = new CropPlan { crop = crop };
        if (c == null) return p;
        string fam = FcData.Family(crop), prevFam = string.IsNullOrEmpty(x.lastCrop) ? "" : FcData.Family(x.lastCrop);

        bool inSeason;
        float season = SeasonScore(crop, x.season, out inSeason);
        p.inSeason = inSeason;
        float sPts = d.wSeason * season;
        Add(p, inSeason ? sPts : sPts - d.wSeason, FcText.R(inSeason ? "In the sowing window" : season > 0f ? "Sowing window opens next season" : "Out of season - slow"));

        float rot = FcData.Rotation(prevFam, fam);
        float rotS = prevFam == "" ? 0.6f : Mathf.Clamp01((rot - 0.85f) / 0.35f);
        float rPts = d.wRotation * rotS;
        if (prevFam != "" && rot > 1.001f) Add(p, rPts, FcText.R("Good rotation after") + " " + FcText.CropName(x.lastCrop) + " " + FarmFields.RotationText(rot) + " " + FcText.R("yield"));
        else if (prevFam != "" && rot < 0.999f) Add(p, rPts - d.wRotation, FcText.R("Same crop family again: soil-borne disease") + " " + FarmFields.RotationText(rot) + " " + FcText.R("yield"));

        float soil;
        if (!x.sampled) { soil = d.unknownSoil; Add(p, -d.wSoil * 0.15f, FcText.R("No soil test yet - this plan is a guess")); }
        else
        {
            float phFit = x.ph < c.phMin ? Mathf.Clamp01(1f - 0.4f * (c.phMin - x.ph)) : x.ph > c.phMax ? Mathf.Clamp01(1f - 0.4f * (x.ph - c.phMax)) : 1f;
            float ecFit = Mathf.Clamp01(1f - c.ecS / 100f * Mathf.Max(0f, x.ec - c.ecT));
            float nFit = c.fix > 0f ? 1f : Mathf.Clamp01(0.6f + 0.4f * x.n / Mathf.Max(1f, c.n));
            soil = phFit * ecFit * nFit;
            float sp = d.wSoil * soil;
            if (ecFit < 0.85f) Add(p, sp - d.wSoil, FcText.R("Salty soil for this crop") + " (EC " + x.ec.ToString("F1") + ")");
            else if (phFit < 0.85f) Add(p, sp - d.wSoil, FcText.R("Soil pH out of range") + " (pH " + x.ph.ToString("F1") + ")");
            else if (nFit < 0.8f) Add(p, sp - d.wSoil, FcText.R("Low nitrogen - spread urea first"));
            else if (c.ecT >= 6f && x.ec > 3f) Add(p, sp, FcText.R("Salt tolerant: fits this soil"));
            else if (c.fix > 0f) Add(p, sp, FcText.R("Legume: makes its own nitrogen"));
            else if (soil >= 0.95f) Add(p, sp, FcText.R("Soil test: a perfect match"));
        }

        float water = WaterScore(c, x);
        p.water = water;
        float wPts = d.wWater * water;
        if (c.flood && !x.canal && !x.irrigated) Add(p, wPts - d.wWater, FcText.R("Rice needs canal flooding"));
        else if (water < 0.6f) Add(p, wPts - d.wWater, FcText.R("Thirsty crop - no irrigation here"));
        else if (water >= 0.95f && x.irrigated) Add(p, wPts * 0.5f, FcText.R("Irrigation covers its water need"));
        else if (water >= 0.95f) Add(p, wPts * 0.5f, FcText.R("Low water need"));

        p.density = BestDensity(c, x, water);
        p.profitHa = ProfitHa(c, x, p.density, water);
        float market = bestProfit > 1f ? Mathf.Clamp01(p.profitHa / bestProfit) : 0.5f;
        float mPts = d.wMarket * market;
        if (market >= 0.99f) Add(p, mPts, FcText.R("Best price per hectare"));
        else if (market < 0.3f) Add(p, mPts - d.wMarket, FcText.R("Low market value now"));

        float total = sPts + rPts + d.wSoil * soil + wPts + mPts;

        foreach (var cb in d.combos)
        {
            if (cb.families != null && cb.families.Length > 0 && Array.IndexOf(cb.families, fam) < 0) continue;
            bool ok = cb.needs == "prevLegume" ? prevFam == "legume" : cb.needs == "beesOrchard" ? x.hives > 0 && x.orchardTrees > 0 : cb.needs == "palms" ? x.palms > 0 : false;
            if (!ok) continue;
            total += cb.points; p.yieldMul *= 1f + cb.yield; p.combos.Add(cb.id);
            Add(p, cb.points + 0.01f, Pick(cb.en, cb.ar));
        }

        // pattern: the best in-season companion makes an intercrop, else a grid for row crops, else rows
        string why = "";
        float comp = 0f;
        if (partner != null)
        {
            if (partner == "")
                foreach (var o in x.crops)
                {
                    if (o == crop || !FcData.InSowingWindow(o, x.season)) continue;
                    string w; float b = Companion(crop, o, out w);
                    if (b > comp + 0.0001f) { comp = b; partner = o; why = w; }
                }
            else comp = Companion(crop, partner, out why);
        }
        if (!string.IsNullOrEmpty(partner) && Mathf.Abs(comp) > 0.0001f)
        {
            p.pattern = PlantPattern.Intercrop; p.partner = partner; p.partnerWhy = why; p.companion = comp;
            total += comp * 50f;
            Add(p, comp * 50f, why + " (" + FcText.CropName(partner) + ") " + (comp >= 0f ? "+" : "") + Mathf.RoundToInt(comp * 100f) + "%");
        }
        else p.pattern = c.rows ? PlantPattern.Grid : PlantPattern.Rows;

        p.score = Mathf.Clamp(total, 0f, 100f);
        p.stars = Mathf.Clamp(1 + Mathf.FloorToInt(p.score / 20f), 1, 5);
        return p;
    }

    /// <summary>Every crop of the context ranked best first.</summary>
    public static List<CropPlan> Rank(PlanContext x)
    {
        float best = 1f;
        foreach (var id in x.crops)
        {
            var c = FcData.Crop(id); if (c == null) continue;
            float w = WaterScore(c, x);
            best = Mathf.Max(best, ProfitHa(c, x, BestDensity(c, x, w), w));
        }
        var list = new List<CropPlan>();
        foreach (var id in x.crops) if (FcData.Crop(id) != null) list.Add(Score(id, x, best));
        list.Sort((a, b) => b.score.CompareTo(a.score));
        return list;
    }

    /// <summary>Surprise roll for a plan that was just planted: only a perfect plan (in season, soil tested) can surprise.</summary>
    public static PlantSurprise Roll(CropPlan p, bool sampled, System.Random rng)
    {
        if (p == null || !p.inSeason || !sampled || p.score < Data.perfectScore) return PlantSurprise.None;
        double r = rng.NextDouble();
        if (r < Data.giantChance) return PlantSurprise.Giant;
        if (r < Data.giantChance + Data.rareChance) return PlantSurprise.Rare;
        return PlantSurprise.None;
    }

    public static string RareName(string crop)
    {
        foreach (var r in Data.rare) if (r.crop == crop) return Pick(r.en, r.ar);
        return FcText.R("Rare variant") + ": " + FcText.CropName(crop);
    }

    // ------------------------------------------------------------------ planting skill (mastery)

    public static float Xp => SaveData.GetFloat(P + "xp", 0f);
    public static void SetXp(float v) { SaveData.SetFloat(P + "xp", Mathf.Max(0f, v)); SaveData.Save(); }
    public static void AddXp(float v)
    {
        if (v <= 0f) return;
        int before = Level;
        SetXp(Xp + v);
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(v);
        if (Level > before) FcText.Say(FcText.R("Planting skill up") + ": " + FcText.R(Level >= 3 ? "Apply best plan unlocked" : "Auto-planner unlocked"));
    }

    /// <summary>1 = score of the seeder crop, 2 = ranked suggestions (auto-planner), 3 = apply best plan.</summary>
    public static int Level => GameModes.EverythingUnlocked ? 3 : Xp >= Data.applyBestXp ? 3 : Xp >= Data.autoPlanXp ? 2 : 1;

    public static void OnSampled() => AddXp(Data.xpSample);

    // ------------------------------------------------------------------ the scene: context, choosing, applying

    public static PlanContext For(FarmField f)
    {
        var x = new PlanContext();
        var clock = WorldClock.Instance;
        x.season = clock != null ? clock.Season : Season.Autumn;
        x.lastCrop = !string.IsNullOrEmpty(f.plantedCrop) ? f.plantedCrop : f.lastCrop ?? "";
        var ff = FarmFields.Instance;
        x.sampled = ff != null && ff.Sampled(f);
        var s = FarmSim.Summarize(f);
        x.n = s.n; x.ph = s.ph; x.ec = s.ec;
        x.canal = FcData.CurrentRegion.canal;
        x.irrigationBanned = FarmModifiers.IrrigationBanned;
        var irr = IrrigationSystem.Instance;
        if (irr != null) foreach (var node in irr.Net.Nodes) if (node.IsEmitter && IrrigationNetwork.Cover(node, f, null) > 0) { x.irrigated = true; break; }
        x.hives = HiveFarm.Instance != null ? HiveFarm.Instance.Hives : 0;
        var orch = OrchardManager.Instance;
        if (orch != null)
            foreach (var t in orch.Trees)
            {
                if (t == null || string.IsNullOrEmpty(t.Kind)) continue;
                x.orchardTrees++;
                if (t.Def != null && t.Def.palm) x.palms++;
            }
        var eco = EconomyManager.Instance;
        if (eco != null && eco.Data.fieldCrops != null)
            foreach (var c in eco.Data.fieldCrops) if (EconomyManager.Available(c)) x.crops.Add(c.id);
        var market = MarketManager.Instance;
        x.price = id =>
        {
            float v = market != null ? market.Price(id) : 0f;
            if (v <= 0f && eco != null) { var g = eco.Good(id); v = g != null ? g.price : 0f; }
            return v > 0f ? v : 1f;
        };
        x.seedCostHa = id =>
        {
            var def = eco != null ? eco.FieldCrop(id) : null; var fc = FcData.Crop(id);
            return def != null && fc != null ? def.seedPrice / Mathf.Max(0.0001f, fc.seedBagHa * Prices.LandScale) : 0f;
        };
        return x;
    }

    public static List<CropPlan> Suggestions(FarmField f) => f == null ? new List<CropPlan>() : Rank(For(f));

    /// <summary>The plan waiting for this field's next planting (null = none).</summary>
    public static CropPlan Pending(FarmField f) { CropPlan p; return f != null && pending.TryGetValue(f.id, out p) ? p : null; }

    /// <summary>Pick a plan: the seeder sows its crop at its seed rate, and its bonuses apply when the field is planted.</summary>
    public static void Choose(FarmField f, CropPlan p)
    {
        var ff = FarmFields.Instance;
        if (ff == null || f == null || p == null) return;
        ff.SetSowCrop(p.crop);
        ff.SetDensity(p.density);
        pending[f.id] = p;
        FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R("Plan") + " " + FcText.CropName(p.crop) + " · " + FarmFields.DensityText(p.density) + " · " + PatternText(p));
    }

    /// <summary>One click: choose the best plan and sow every worked cell of the field now with the seed you own
    /// (an intercrop sows its partner on every other strip). Returns cells sown.</summary>
    public static int ApplyBest(FarmField f) { var l = Suggestions(f); return Apply(f, l.Count > 0 ? l[0] : null); }

    public static int Apply(FarmField f, CropPlan p)
    {
        var ff = FarmFields.Instance;
        if (ff == null || f == null || p == null) return 0;
        if (Level < 3) { FcText.Say(FcText.R("Apply best plan unlocks at planting skill 3")); return 0; }
        Choose(f, p);
        bool inter = p.pattern == PlantPattern.Intercrop && !string.IsNullOrEmpty(p.partner) && p.companion > 0f && (ff.SeedLeft(p.partner) > 0f || (EconomyManager.Instance != null && EconomyManager.Instance.Seeds(p.partner) > 0));
        sownByPlanner[f.id] = true;
        int cells = 0;
        float cw = f.width / f.cols;
        var rot = f.Rotation;
        // main crop strips first (they raise the planting events), then the partner rows directly
        for (int col = 0; col < f.cols; col++)
        {
            if (inter && col % 2 == 1) continue;
            float lx = -f.width * 0.5f + (col + 0.5f) * cw;
            var ctx = ff.NewContext(FieldTool.Seeder, false);
            ctx.crop = p.crop; ctx.density = p.density;
            Vector3 a = f.center + rot * new Vector3(lx, 0f, -f.depth * 0.5f - 1f), b = f.center + rot * new Vector3(lx, 0f, f.depth * 0.5f + 1f);
            var r = ff.Work(FieldTool.Seeder, a, b, cw * 1.005f, false, false, ctx);
            if (r != null) cells += r.cells;
        }
        if (inter)
        {
            var ctx = ff.NewContext(FieldTool.Seeder, false);
            ctx.crop = p.partner; ctx.density = p.density;
            for (int i = 0; i < f.Cells; i++) if ((i % f.cols) % 2 == 1 && FieldWork.ApplyCell(f, i, ctx)) { f.Touch(i); cells++; }
            f.SaveDirty = true;
        }
        if (cells == 0)
        {
            sownByPlanner.Remove(f.id);
            FcText.Say(FcText.R("Nothing sown: work the field first and buy seed"));
        }
        return cells;
    }

    public static string PatternText(CropPlan p)
    {
        if (p.pattern == PlantPattern.Intercrop) return FcText.R("Intercrop") + " + " + FcText.CropName(p.partner);
        return FcText.R(p.pattern == PlantPattern.Grid ? "Grid" : "Rows");
    }

    /// <summary>FieldEvents.Planted: a chosen plan's bonuses (combos, pattern, companion) and the surprise roll; planting XP.</summary>
    public static void OnPlanted(FarmField f, string crop)
    {
        CropPlan p;
        if (f == null || !pending.TryGetValue(f.id, out p) || p.crop != crop) return;
        pending.Remove(f.id);
        bool direct = sownByPlanner.ContainsKey(f.id);
        sownByPlanner.Remove(f.id);
        float mul = p.yieldMul;
        if (direct && p.pattern == PlantPattern.Grid) mul *= Data.gridYield;
        if (direct && p.pattern == PlantPattern.Intercrop) mul *= 1f + p.companion;
        var ff = FarmFields.Instance;
        bool sampled = ff != null && ff.Sampled(f);
        var s = Roll(p, sampled, Rng);
        string note = "";
        if (s == PlantSurprise.Giant) { mul *= Data.giantYield; note = FcText.R("Giant crop!"); GameEvents.RaiseCustom("plantGiantCrop", 1f); }
        else if (s == PlantSurprise.Rare) { mul *= Data.rareYield; note = FcText.R("Rare variant") + ": " + RareName(crop); GameEvents.RaiseCustom("plantRareVariant", 1f); }
        f.rotation *= mul;
        f.SaveDirty = true;
        SaveData.SetString(P + "note." + f.id, note);
        AddXp(Data.xpPlant + p.score / 10f + (s != PlantSurprise.None ? Data.xpSurprise : 0f));
        if (note != "") FcText.Say(FarmFields.FieldName(f) + ": " + note);
        else if (Mathf.Abs(mul - 1f) > 0.001f) FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R("Plan bonus") + " " + FarmFields.RotationText(mul) + " " + FcText.R("yield"));
    }

    public static string Note(FarmField f) => f == null ? "" : SaveData.GetString(P + "note." + f.id, "");

    public static void ResetAll()
    {
        pending.Clear(); sownByPlanner.Clear();
        SetXp(0f);
        var ff = FarmFields.Instance;
        if (ff != null) foreach (var f in ff.Fields) if (SaveData.HasKey(P + "note." + f.id)) SaveData.DeleteKey(P + "note." + f.id);
    }

    // ------------------------------------------------------------------ Fields page text

    public static string Stars(int n) => new string('*', Mathf.Clamp(n, 0, 5)) + new string('-', 5 - Mathf.Clamp(n, 0, 5));

    /// <summary>Actions on a field row of the Fields page at this skill level: 0 irrigation planner, 1-3 plans, 4 apply best.</summary>
    public static int ActionCount => Level >= 3 ? 5 : Level >= 2 ? 4 : 1;

    public static string ActionName(int a)
    {
        if (a <= 0) return FcText.R("Irrigation planner");
        if (a >= 4) return FcText.R("Apply best plan");
        return FcText.R("Plan") + " " + a;
    }

    /// <summary>Enter on a field row with an action picked.</summary>
    public static void DoAction(FarmField f, int a)
    {
        if (a >= 4) { ApplyBest(f); return; }
        var list = Suggestions(f);
        if (a >= 1 && a <= list.Count) Choose(f, list[a - 1]);
    }

    /// <summary>The plan block of a field (translated, not shaped).</summary>
    public static List<string> Lines(FarmField f, int action)
    {
        var lines = new List<string>();
        if (f == null || EconomyManager.Instance == null) return lines;
        var list = Suggestions(f);
        int lv = Level;
        string note = Note(f);
        if (note != "") lines.Add("<color=#F2A93B>" + note + "</color>");
        lines.Add(FcText.R("Planting skill") + " " + lv + " (" + Mathf.FloorToInt(Xp) + " " + FcText.R("XP") + ") · " + FcText.R("Action") + ": < " + (action >= ActionCount ? FieldActions.Name(f, action - ActionCount) : ActionName(action)) + " >");
        if (list.Count == 0) return lines;
        if (lv < 2)
        {
            var ff = FarmFields.Instance;
            string sow = ff != null ? ff.CropToSow() : "";
            var p = list.Find(x => x.crop == sow) ?? list[0];
            var top = p.Top(1);
            lines.Add(FcText.CropName(p.crop) + " " + Stars(p.stars) + " " + Mathf.RoundToInt(p.score) + "/100" + (top.Count > 0 ? " - " + top[0].text : ""));
            lines.Add(FcText.R("Plant with the planner to unlock ranked suggestions"));
            return lines;
        }
        for (int k = 0; k < Mathf.Min(3, list.Count); k++)
        {
            var p = list[k];
            string head = (k + 1) + ". " + FcText.CropName(p.crop) + " " + Stars(p.stars) + " " + Mathf.RoundToInt(p.score) + "/100 · " + PatternText(p) + " · " + DensityTradeOff(p.density);
            lines.Add(action == k + 1 ? "<color=#F2A93B>" + head + "</color>" : head);
            var why = new List<string>();
            foreach (var r in p.Top()) why.Add((r.points >= 0f ? "+ " : "- ") + r.text);
            lines.Add("     " + string.Join(" · ", why.ToArray()));
        }
        return lines;
    }
}
