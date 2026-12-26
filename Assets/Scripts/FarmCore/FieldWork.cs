using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a tool does to the ground (tractor implements and hand tools).</summary>
public enum FieldTool { None, Cultivator, Plough, Seeder, Spreader, Sprayer, Roller, Mulcher, Harvester, Mower, Baler, Hoe, HandSow, HandHarvest, WateringCan }

/// <summary>Settings and results of one piece of field work (one frame of a tractor pass, or one hand job).</summary>
public class WorkContext
{
    public FieldTool tool;
    public bool byHand, machine = true, hot;
    /// <summary>Crop to sow (Seeder / HandSow).</summary>
    public string crop = "";
    /// <summary>Product to spread or spray (amendment id).</summary>
    public string product = "";
    public int density = 1;
    public bool plowingRequired = true;
    /// <summary>Water per cell (WateringCan), mm.</summary>
    public float waterMm = 8f;
    /// <summary>Returns true when there is seed for this many m2 of the crop (takes it).</summary>
    public Func<string, float, bool> takeSeed;
    /// <summary>Returns true when there is product for this many m2 (takes it).</summary>
    public Func<string, float, bool> takeProduct;
    /// <summary>Room left for harvested goods (kg); harvesting stops when it runs out (combine tank full).</summary>
    public float capacityKg = float.MaxValue;
    public int maxCells = int.MaxValue;

    // ---- results
    public int cells;
    public bool empty;                  // out of seed or product, or the tank is full
    public string blocked;              // English Loc key: why nothing could be done (no seed, tank full...)
    public readonly Dictionary<string, float> harvested = new Dictionary<string, float>();
    public readonly Dictionary<string, int> sown = new Dictionary<string, int>();
    public float baledKg, feed;
    public string firstCropPlanted;
    /// <summary>A pesticide pass treated the field's pest.</summary>
    public bool pestCured;
    /// <summary>Direction of the stroke before this one (world, zero = none): in a bend the outer wedge between both strips is worked too.</summary>
    public Vector3 prevDir;
    /// <summary>Harvest by machine: a thin strip left standing beside the pass (next to cut ground or the field's edge) goes with it.</summary>
    public bool tidy;
    /// <summary>Swath / straw cells left on scanField (counted once per stroke, not once per cell).</summary>
    internal int swathCells = -1, sownCells = -1; internal FarmField scanField;
    internal int strawCells = -1; internal FarmField strawField;

    /// <summary>Empty the results so the same object serves the next stroke (a tractor pass makes no garbage).</summary>
    public void Clear()
    {
        cells = 0; empty = false; blocked = null; harvested.Clear(); sown.Clear(); baledKg = feed = 0f; firstCropPlanted = null; pestCured = false;
        prevDir = Vector3.zero; tidy = false; swathCells = sownCells = strawCells = -1; scanField = strawField = null; capacityKg = float.MaxValue; maxCells = int.MaxValue; waterMm = 8f;
    }

    public float HarvestedKg { get { float t = 0f; foreach (var v in harvested.Values) t += v; return t; } }
}

/// <summary>
/// Field work painted cell by cell: a tool of a given working width swept from point A to point B (the implement's path since the
/// last frame) changes every cell whose centre lies in the swept strip. Each tool has its own effect on the soil (see ApplyCell),
/// so a whole field is worked by driving over it, like in Farming Simulator.
/// </summary>
public static class FieldWork
{
    /// <summary>Cells of a field whose centre lies within the strip swept from a to b (width across the travel direction).</summary>
    public static void CellsInStrip(FarmField f, Vector3 a, Vector3 b, float width, List<int> into)
    {
        Vector3 la = f.ToLocal(a), lb = f.ToLocal(b);
        la.y = lb.y = 0f;
        Vector3 d = lb - la;
        float len = d.magnitude;
        Vector3 dir = len > 1e-4f ? d / len : Vector3.forward;
        float half = Mathf.Max(0.05f, width * 0.5f);
        // a standing tool still works the strip it covers (half a cell along the travel direction)
        float along0 = len > 1e-4f ? 0f : -f.cellSize * 0.5f, along1 = len > 1e-4f ? len : f.cellSize * 0.5f;
        float pad = half + f.cellSize;
        float minX = Mathf.Min(la.x, lb.x) - pad, maxX = Mathf.Max(la.x, lb.x) + pad, minZ = Mathf.Min(la.z, lb.z) - pad, maxZ = Mathf.Max(la.z, lb.z) + pad;
        int cx0 = Mathf.Max(0, Mathf.FloorToInt((minX + f.width * 0.5f) / f.cellSize)), cx1 = Mathf.Min(f.cols - 1, Mathf.FloorToInt((maxX + f.width * 0.5f) / f.cellSize));
        int cz0 = Mathf.Max(0, Mathf.FloorToInt((minZ + f.depth * 0.5f) / f.cellSize)), cz1 = Mathf.Min(f.rows - 1, Mathf.FloorToInt((maxZ + f.depth * 0.5f) / f.cellSize));
        for (int cz = cz0; cz <= cz1; cz++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                float px = (cx + 0.5f) * f.cellSize - f.width * 0.5f, pz = (cz + 0.5f) * f.cellSize - f.depth * 0.5f;
                float rx = px - la.x, rz = pz - la.z;
                float along = rx * dir.x + rz * dir.z;
                float across = Mathf.Abs(rx * dir.z - rz * dir.x);
                if (along < along0 || along > along1 || across > half) continue;
                into.Add(cz * f.cols + cx);
            }
    }

    private static readonly List<int> scratch = new List<int>();

    /// <summary>The wedge a turning implement sweeps at point a: behind the new strip, ahead of the old one, within the half width.
    /// Without it every bend leaves unworked teeth on its outer side.</summary>
    public static void CellsInWedge(FarmField f, Vector3 a, Vector3 dirBefore, Vector3 dirNow, float width, List<int> into)
    {
        var inv = Quaternion.Inverse(f.Rotation);
        Vector3 d0 = inv * dirBefore, d1 = inv * dirNow, la = f.ToLocal(a);
        d0.y = d1.y = 0f;
        if (d0.sqrMagnitude < 1e-4f || d1.sqrMagnitude < 1e-4f) return;
        d0.Normalize(); d1.Normalize();
        float turn = Vector3.Dot(d0, d1);
        if (turn > 0.99999f || turn < 0f) return;   // straight on, or turned round (raised in between)
        float half = width * 0.5f;
        int cx0 = Mathf.Max(0, Mathf.FloorToInt((la.x - half + f.width * 0.5f) / f.cellSize)), cx1 = Mathf.Min(f.cols - 1, Mathf.FloorToInt((la.x + half + f.width * 0.5f) / f.cellSize));
        int cz0 = Mathf.Max(0, Mathf.FloorToInt((la.z - half + f.depth * 0.5f) / f.cellSize)), cz1 = Mathf.Min(f.rows - 1, Mathf.FloorToInt((la.z + half + f.depth * 0.5f) / f.cellSize));
        for (int cz = cz0; cz <= cz1; cz++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                float rx = (cx + 0.5f) * f.cellSize - f.width * 0.5f - la.x, rz = (cz + 0.5f) * f.cellSize - f.depth * 0.5f - la.z;
                if (rx * rx + rz * rz > half * half) continue;
                if (rx * d1.x + rz * d1.z < 0f && rx * d0.x + rz * d0.z > 0f) into.Add(cz * f.cols + cx);
            }
    }

    /// <summary>Would this tool still find work on the cell? Never true for a growing crop under a plough (hired drivers, progress line).</summary>
    public static bool Needs(FarmField f, int i, FieldTool tool, FcAmendDef product = null)
    {
        var g = (Ground)f.ground[i];
        bool dead = f.Has(i, CellFlags.Withered);
        switch (tool)
        {
            case FieldTool.Plough: return g == Ground.Untilled || g == Ground.Stubble || (g == Ground.Sown && dead);
            case FieldTool.Cultivator: return g == Ground.Untilled || g == Ground.Stubble || (g == Ground.Sown && dead);
            case FieldTool.Seeder: return g == Ground.Cultivated || g == Ground.Ploughed;
            case FieldTool.Harvester: { if (!FarmSim.Ripe(f, i)) return false; var c = FarmSim.CropOf(f.crop[i]); return c != null && !c.forage; }
            case FieldTool.Mower: { if (!FarmSim.Ripe(f, i)) return false; var c = FarmSim.CropOf(f.crop[i]); return c != null && c.forage; }
            case FieldTool.Baler: return f.Has(i, CellFlags.Swath) || (g == Ground.Stubble && f.Has(i, CellFlags.Residue) && !f.Has(i, CellFlags.Mulched));
            case FieldTool.Mulcher: return (g == Ground.Stubble || (g == Ground.Sown && dead)) && !f.Has(i, CellFlags.Mulched);
            case FieldTool.Roller: return f.stones[i] > 0 && !(g == Ground.Sown && f.Get(FieldLayer.Growth, i) > 0.3f);
            case FieldTool.Sprayer:
            case FieldTool.Spreader:
                if (product == null || (tool == FieldTool.Sprayer ? !product.spray : !product.spread)) return false;
                if (product.pesticide) return !string.IsNullOrEmpty(f.pest) && g == Ground.Sown && !dead;
                if (product.herbicide) return f.Get(FieldLayer.Weeds, i) >= 0.05f && !f.Has(i, CellFlags.WeedFree);
                if (g == Ground.Sown && !product.growing) return false;
                return product.mulch ? !f.Has(i, CellFlags.Mulched) : !f.Has(i, CellFlags.Fertilised);
        }
        return false;
    }

    /// <summary>Share of the field this tool has finished (0..1), counting only cells it has something to do with.</summary>
    public static float Done(FarmField f, FieldTool tool, FcAmendDef product, out int left)
    {
        left = 0;
        for (int i = 0; i < f.Cells; i++) if (Needs(f, i, tool, product)) left++;
        return f.Cells > 0 ? 1f - left / (float)f.Cells : 1f;
    }

    /// <summary>Straw of a cell when its harvest is not known (kg/m2: older saves, crops that are no grain).</summary>
    public static float StrawPerM2 => 0.3f * Prices.LandScale;
    /// <summary>Kg of straw left behind for every kg of grain (times the crop's residue).</summary>
    public const float StrawPerGrain = 0.9f;

    private static int StrawCells(FarmField f) { int n = 0; for (int k = 0; k < f.Cells; k++) if (f.Has(k, CellFlags.Residue)) n++; return n; }

    /// <summary>The straw of one cell leaves the ground (baled, ploughed in, mulched): its share of what lies on the field.</summary>
    private static float TakeStraw(FarmField f, int i, WorkContext ctx)
    {
        if (!f.Has(i, CellFlags.Residue)) return 0f;
        if (ctx.strawField != f || ctx.strawCells < 1) { ctx.strawField = f; ctx.strawCells = StrawCells(f); }
        if (f.strawKg < 0f) f.strawKg = ctx.strawCells * StrawPerM2 * f.CellArea;
        float kg = f.strawKg / Mathf.Max(1, ctx.strawCells--);
        f.strawKg = Mathf.Max(0f, f.strawKg - kg);
        f.SetFlag(i, CellFlags.Residue, false);
        return kg;
    }

    /// <summary>Harvest leaves straw on a cell: as much as the grain that stood there gives.</summary>
    private static void LeaveStraw(FarmField f, FcCropDef c, float grainKg, WorkContext ctx)
    {
        if (f.strawKg < 0f) f.strawKg = StrawCells(f) * StrawPerM2 * f.CellArea;
        f.strawKg += c.family == "grain" ? grainKg * StrawPerGrain * c.residue : StrawPerM2 * f.CellArea;
        ctx.strawField = null;
    }

    /// <summary>Work the strip from a to b on one field. Returns the number of cells changed.</summary>
    public static int Paint(FarmField f, Vector3 a, Vector3 b, float width, WorkContext ctx)
    {
        scratch.Clear();
        CellsInStrip(f, a, b, width, scratch);
        if (ctx.prevDir.sqrMagnitude > 1e-4f) CellsInWedge(f, a, ctx.prevDir, b - a, width, scratch);
        if (ctx.tidy) Slivers(f, a, b, width, scratch);
        int changed = 0;
        for (int n = 0; n < scratch.Count; n++)
        {
            int i = scratch[n];
            if (ctx.cells >= ctx.maxCells) break;
            if (ApplyCell(f, i, ctx)) { changed++; ctx.cells++; f.Touch(i); }
            else if (ctx.empty) break;   // no seed, no product, tank full: the rest of the stroke would fail too. One odd cell (not ploughed, wet) never stops it
        }
        if (ctx.tidy && changed > 0 && !ctx.empty) changed += Loners(f, ctx);
        return changed;
    }

    /// <summary>Ripe cells just beside the strip with no crop behind them: the hair of a row between two passes, or along the edge.
    /// In a standing crop there is always more behind them, so a pass never takes more than its width there.</summary>
    private static void Slivers(FarmField f, Vector3 a, Vector3 b, float width, List<int> into)
    {
        float reach = Mathf.Max(0.65f, f.cellSize * 0.6f), half = width * 0.5f;
        Vector3 la = f.ToLocal(a), dir = f.ToLocal(b) - la; la.y = dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) return;
        dir.Normalize(); var side = new Vector3(dir.z, 0f, -dir.x);
        beside.Clear(); CellsInStrip(f, a, b, width + reach * 2f, beside);
        for (int n = 0; n < beside.Count; n++)
        {
            int i = beside[n]; Vector3 p = f.LocalCellCenter(i); float across = Vector3.Dot(p - la, side);
            if (Mathf.Abs(across) <= half || !FarmSim.Ripe(f, i)) continue;
            float s = across < 0f ? -1f : 1f; bool more = true;
            for (float d = f.cellSize; more && Mathf.Abs(across) + d <= half + reach + f.cellSize; d += f.cellSize) more = RipeAt(f, p + side * (s * d));
            if (!more) into.Add(i);
        }
    }
    private static readonly List<int> beside = new List<int>();

    /// <summary>One or two plants left all by themselves beside what was just cut (the outside of a bend, a corner) go too.</summary>
    private static int Loners(FarmField f, WorkContext ctx)
    {
        int more = 0;
        for (int n = 0, count = scratch.Count; n < count && ctx.cells < ctx.maxCells && !ctx.empty; n++)
        {
            int cx = scratch[n] % f.cols, cz = scratch[n] / f.cols;
            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
            {
                int only, other; if (dx == 0 && dz == 0 || !Ripe(f, cx + dx, cz + dz)) continue;
                int near = RipeAround(f, cx + dx, cz + dz, out only); if (near > 1 || near == 1 && RipeAround(f, only % f.cols, only / f.cols, out other) > 1) continue;
                int i = (cz + dz) * f.cols + cx + dx; if (ApplyCell(f, i, ctx)) { more++; ctx.cells++; f.Touch(i); }
                if (near == 1 && !ctx.empty && ApplyCell(f, only, ctx)) { more++; ctx.cells++; f.Touch(only); }
            }
        }
        return more;
    }
    private static bool Ripe(FarmField f, int cx, int cz) => cx >= 0 && cz >= 0 && cx < f.cols && cz < f.rows && FarmSim.Ripe(f, cz * f.cols + cx);
    private static int RipeAround(FarmField f, int cx, int cz, out int one)
    {
        int n = 0; one = -1;
        if (Ripe(f, cx + 1, cz)) { n++; one = cz * f.cols + cx + 1; } if (Ripe(f, cx - 1, cz)) { n++; one = cz * f.cols + cx - 1; }
        if (Ripe(f, cx, cz + 1)) { n++; one = (cz + 1) * f.cols + cx; } if (Ripe(f, cx, cz - 1)) { n++; one = (cz - 1) * f.cols + cx; }
        return n;
    }

    private static bool RipeAt(FarmField f, Vector3 l)
    {
        int cx = Mathf.FloorToInt((l.x + f.width * 0.5f) / f.cellSize), cz = Mathf.FloorToInt((l.z + f.depth * 0.5f) / f.cellSize);
        return Ripe(f, cx, cz);
    }

    private static bool Sowable(FarmField f, int i, WorkContext ctx)
    {
        var g = (Ground)f.ground[i];
        if (g == Ground.Cultivated || g == Ground.Ploughed) return true;
        // direct drilling into stubble or untilled land only when ploughing isn't required (Settings > Game)
        if (g != Ground.Untilled && g != Ground.Stubble) return false;
        if (ctx.plowingRequired && ctx.blocked == null) ctx.blocked = "Plow the field with the tractor";   // the seeder was silent on bare ground
        return !ctx.plowingRequired;
    }

    private static void ClearCrop(FarmField f, int i)
    {
        f.crop[i] = 0;
        f.Set(FieldLayer.Growth, i, 0f);
        f.Set(FieldLayer.Yield, i, 1f);
        f.SetFlag(i, CellFlags.Withered, false);
    }

    /// <summary>The tool's effect on one cell. True when the cell changed.</summary>
    public static bool ApplyCell(FarmField f, int i, WorkContext ctx)
    {
        var g = (Ground)f.ground[i];
        float area = f.CellArea;
        switch (ctx.tool)
        {
            case FieldTool.Cultivator:
            case FieldTool.Hoe:
            {
                // shallow tillage: stubble, untilled land, a withered or unwanted crop (a cultivator destroys what grows)
                if (g == Ground.Cultivated) return false;
                if (g == Ground.Sown && ctx.byHand && !f.Has(i, CellFlags.Withered)) return false;   // the hoe never destroys a crop
                ClearCrop(f, i);
                FarmAgronomy.Till(f, i, false, ctx.hot, TakeStraw(f, i, ctx) > 0f);
                f.ground[i] = (byte)Ground.Cultivated;
                return true;
            }
            case FieldTool.Plough:
            {
                if (g == Ground.Ploughed) return false;
                ClearCrop(f, i);
                FarmAgronomy.Till(f, i, true, ctx.hot, TakeStraw(f, i, ctx) > 0f);
                f.ground[i] = (byte)Ground.Ploughed;
                // ploughing turns up stones now and then (roll them in afterwards)
                if (f.stones[i] == 0 && f.Hash01(i, 97 + f.cuts + (int)(f.om * 10f)) < 0.08f) f.stones[i] = 1;
                return true;
            }
            case FieldTool.Seeder:
            case FieldTool.HandSow:
            {
                if (!Sowable(f, i, ctx) || string.IsNullOrEmpty(ctx.crop)) return false;
                if (ctx.takeSeed != null && !ctx.takeSeed(ctx.crop, area * FarmAgronomy.DensitySeed[Mathf.Clamp(ctx.density, 0, 2)])) { ctx.empty = true; ctx.blocked = "No seeds - buy them at a Farm Shop"; return false; }
                f.ground[i] = (byte)Ground.Sown;
                f.crop[i] = FcData.CropIndex(ctx.crop);
                f.Set(FieldLayer.Growth, i, 0f);
                f.Set(FieldLayer.Yield, i, 1f);
                f.SetFlag(i, CellFlags.Withered, false);
                f.SetFlag(i, CellFlags.Fertilised, false);
                int s; ctx.sown.TryGetValue(ctx.crop, out s); ctx.sown[ctx.crop] = s + 1;
                if (ctx.firstCropPlanted == null) ctx.firstCropPlanted = ctx.crop;
                return true;
            }
            case FieldTool.Spreader:
            case FieldTool.Sprayer:
            {
                var a = FcData.Amendment(ctx.product);
                if (a == null) { ctx.blocked = "Choose a product on the Fields page"; return false; }
                if (ctx.tool == FieldTool.Sprayer ? !a.spray : !a.spread) { ctx.blocked = "This product doesn't fit this machine"; return false; }
                if (a.pesticide) return SprayPest(f, i, a, ctx);
                if (a.herbicide && f.Has(i, CellFlags.WeedFree) && f.Get(FieldLayer.Weeds, i) < 0.01f) return false;
                if (a.mulch && f.Has(i, CellFlags.Mulched)) return false;
                if (!a.herbicide && !a.mulch && f.Has(i, CellFlags.Fertilised) && (a.n > 0f || a.p > 0f || a.k > 0f)) return false;   // one dose per crop cycle
                if (g == Ground.Sown && !a.growing) return false;   // only top dressings go on a growing crop
                if (ctx.takeProduct != null && !ctx.takeProduct(a.id, area)) { ctx.empty = true; ctx.blocked = "The machine is empty - buy more at the Farm Shop"; return false; }
                FarmAgronomy.Apply(f, i, a);
                if (a.herbicide) f.weedFreeDays = Mathf.Max(f.weedFreeDays, 4);
                return true;
            }
            case FieldTool.Roller:
            {
                if (f.Has(i, CellFlags.Rolled) && f.stones[i] == 0) return false;
                if (g == Ground.Sown && f.Get(FieldLayer.Growth, i) > 0.3f) return false;   // only young crops are rolled
                f.SetFlag(i, CellFlags.Rolled, true);
                f.stones[i] = 0;
                f.Set(FieldLayer.Compaction, i, Mathf.Min(1f, f.Get(FieldLayer.Compaction, i) + 0.02f));
                return true;
            }
            case FieldTool.Mulcher:
            {
                bool witheredCrop = g == Ground.Sown && f.Has(i, CellFlags.Withered);
                if (!(g == Ground.Stubble || witheredCrop) || f.Has(i, CellFlags.Mulched)) return false;
                if (witheredCrop) { ClearCrop(f, i); f.ground[i] = (byte)Ground.Stubble; }
                f.SetFlag(i, CellFlags.Mulched, true);
                TakeStraw(f, i, ctx);
                f.Set(FieldLayer.Weeds, i, f.Get(FieldLayer.Weeds, i) * 0.5f);
                return true;
            }
            case FieldTool.Harvester:
            case FieldTool.HandHarvest:
            {
                if (!FarmSim.Ripe(f, i)) return false;
                var c = FarmSim.CropOf(f.crop[i]);
                if (c == null) return false;
                if (c.forage && ctx.tool == FieldTool.Harvester) { ctx.blocked = "Cut this crop with the mower"; return false; }
                if (ctx.tool == FieldTool.Harvester && f.basin && FarmAgronomy.Waterlogged(f.Get(FieldLayer.Moisture, i))) { ctx.blocked = "Drain the basin before the harvest"; return false; }
                float kg = FarmSim.CellKg(f, i, c);
                if (kg > ctx.capacityKg) { ctx.empty = true; ctx.blocked = "The harvester tank is full - unload it at the loading bay"; return false; }
                ctx.capacityKg -= kg;
                float yp = Mathf.Clamp01(f.Get(FieldLayer.Yield, i));
                FarmAgronomy.HarvestCell(f, i, c, yp, !ctx.byHand);
                Add(ctx.harvested, c.id, kg);
                if (c.feedPerKg > 0f) ctx.feed += kg * c.feedPerKg;
                AfterCut(f, i, c, kg, ctx);
                return true;
            }
            case FieldTool.Mower:
            {
                if (!FarmSim.Ripe(f, i)) return false;
                var c = FarmSim.CropOf(f.crop[i]);
                if (c == null || !c.forage) return false;
                float kg = FarmSim.CellKg(f, i, c);
                FarmAgronomy.HarvestCell(f, i, c, Mathf.Clamp01(f.Get(FieldLayer.Yield, i)), true);
                if (f.swathCrop != c.id) { f.swathKg = 0f; f.swathCrop = c.id; }
                f.swathDry = f.swathKg + kg > 0f ? f.swathDry * f.swathKg / (f.swathKg + kg) : 0f;   // fresh grass on top
                f.swathKg += kg;
                f.SetFlag(i, CellFlags.Swath, true);
                AfterCut(f, i, c, 0f, ctx);
                return true;
            }
            case FieldTool.Baler:
            {
                if (!f.Has(i, CellFlags.Swath))
                {
                    if (!Needs(f, i, FieldTool.Baler)) return false;
                    float straw = TakeStraw(f, i, ctx);   // behind the combine
                    Add(ctx.harvested, "straw", straw);
                    ctx.baledKg += straw;
                    return true;
                }
                if (ctx.scanField != f || ctx.swathCells < 1)
                {
                    ctx.scanField = f; ctx.swathCells = 0;
                    for (int k = 0; k < f.Cells; k++) if (f.Has(k, CellFlags.Swath)) ctx.swathCells++;
                }
                float kg = f.swathKg / Mathf.Max(1, ctx.swathCells--);
                f.swathKg = Mathf.Max(0f, f.swathKg - kg);
                f.SetFlag(i, CellFlags.Swath, false);
                if (kg > 0f && !string.IsNullOrEmpty(f.swathCrop))
                {
                    Add(ctx.harvested, f.swathCrop, kg);
                    var c = FcData.Crop(f.swathCrop);
                    if (c != null && c.feedPerKg > 0f) ctx.feed += kg * c.feedPerKg;
                    ctx.baledKg += kg;
                }
                return true;
            }
            case FieldTool.WateringCan:
            {
                if (g != Ground.Sown && g != Ground.Cultivated && g != Ground.Ploughed) return false;
                float cap = Mathf.Max(10f, FcData.CurrentRegion.capacityMm);
                float m = f.Get(FieldLayer.Moisture, i);
                if (m >= 1f) return false;
                f.Set(FieldLayer.Moisture, i, Mathf.Min(1.05f, m + ctx.waterMm / cap));
                return true;
            }
        }
        return false;
    }

    /// <summary>After a harvest cut: multi-cut forage regrows from part-grown, everything else leaves stubble and straw.</summary>
    private static void AfterCut(FarmField f, int i, FcCropDef c, float kg, WorkContext ctx)
    {
        if (c.cuts > 1 && f.cuts + 1 < c.cuts)
        {
            f.Set(FieldLayer.Growth, i, Mathf.Clamp01(c.regrowFrom) * 0.999f);
            return;
        }
        ClearCrop(f, i);
        f.ground[i] = (byte)Ground.Stubble;
        f.SetFlag(i, CellFlags.Fertilised, false);
        f.SetFlag(i, CellFlags.Rolled, false);
        if (c.residue <= 0.3f) return;
        LeaveStraw(f, c, kg, ctx);
        f.SetFlag(i, CellFlags.Residue, true);
    }

    /// <summary>Pesticide on a field with a pest: counts the sprayed crop; the field is treated once half its crop got a dose.</summary>
    private static bool SprayPest(FarmField f, int i, FcAmendDef a, WorkContext ctx)
    {
        if (string.IsNullOrEmpty(f.pest) || f.ground[i] != (byte)Ground.Sown) return false;
        if (ctx.takeProduct != null && !ctx.takeProduct(a.id, f.CellArea)) { ctx.empty = true; ctx.blocked = "The machine is empty - buy more at the Farm Shop"; return false; }
        if (ctx.sownCells < 0) { ctx.sownCells = 0; for (int k = 0; k < f.Cells; k++) if (f.ground[k] == (byte)Ground.Sown) ctx.sownCells++; }
        int sown = ctx.sownCells;
        f.pestSprayedCells++;
        if (f.pestSprayedCells >= Mathf.Max(1, (sown + 1) / 2)) ctx.pestCured = true;
        return true;
    }

    private static void Add(Dictionary<string, float> d, string k, float v) { float x; d.TryGetValue(k, out x); d[k] = x + v; }
}
