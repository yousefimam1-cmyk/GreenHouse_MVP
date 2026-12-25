using UnityEngine;

/// <summary>
/// Water through the field gate, from the canal, the falaj or the running well. An open field drinks from its furrows: the water runs
/// down from the gate and shuts when the far end is wet. Basins: earth banks around a field let water stand on it (rice; also the old way to water clover and wheat). Open the gate and it
/// fills from the canal on its day or from the well, then closes by itself; the banks hold the water for days, weeds drown, and
/// before the harvest the gate lets it out again (a machine will not go into a flooded basin).
/// </summary>
public static class Paddies
{
    public const float DeepCm = 6f, FillMmPerHour = 30f, BankPricePerM = 2f;

    /// <summary>How deep a basin is filled: 6 cm on clay, about 4 on sand (it holds less).</summary>
    public static float TargetCm(float capacityMm) => Mathf.Min(DeepCm, 0.06f * capacityMm);

    /// <summary>Standing water rice wants at a growth stage (cm on clay): shallow on seedlings, deepest at flowering, dry before the harvest.</summary>
    public static float RiceCm(float growth, float capacityMm)
    {
        float cm = growth < 0.1f ? 2f : growth < 0.5f ? 5f : growth < 0.75f ? 7f : growth < 0.9f ? 3f : 0f;
        return cm * TargetCm(capacityMm) / DeepCm;
    }

    /// <summary>Mean growth of the paddy rice standing on a field, or -1.</summary>
    private static float RiceGrowth(FarmField f)
    {
        float g = 0f; int n = 0;
        for (int i = 0; i < f.Cells; i++)
        {
            if (f.ground[i] != (byte)Ground.Sown || f.crop[i] == 0) continue;
            var c = FarmSim.CropOf(f.crop[i]);
            if (c == null || !c.flood) continue;
            g += Mathf.Min(1f, f.Get(FieldLayer.Growth, i)); n++;
        }
        return n * 2 > f.Cells ? g / n : -1f;
    }

    public static bool Rice(FarmField f) => f.basin && RiceGrowth(f) >= 0f;

    /// <summary>The level this basin should stand at now (cm): by the stage of its rice, else its full depth.</summary>
    public static float WantCm(FarmField f) => WantCm(f, FcData.CurrentRegion.capacityMm);
    public static float WantCm(FarmField f, float capacityMm) { float g = RiceGrowth(f); return g < 0f ? TargetCm(capacityMm) : RiceCm(g, capacityMm); }
    /// <summary>An open drain stops here (cm): at the level the rice wants, or dry.</summary>
    public static float DrainTo(FarmField f, float capacityMm) { float g = RiceGrowth(f); return g < 0f ? 0f : RiceCm(g, capacityMm); }

    /// <summary>Of the water let onto an open field this share reaches the roots; the rest seeps from the ditch.</summary>
    public const float FurrowShare = 0.7f, FurrowFull = 0.95f;

    public static int BankPrice(FarmField f) => Mathf.RoundToInt((f.width + f.depth) * 2f * BankPricePerM);

    public static float Mean(FarmField f)
    {
        float s = 0f;
        for (int i = 0; i < f.Cells; i++) s += f.Get(FieldLayer.Moisture, i);
        return f.Cells > 0 ? s / f.Cells : 0f;
    }

    /// <summary>Standing water (cm): what the soil can no longer hold.</summary>
    public static float DepthCm(FarmField f) => Mathf.Max(0f, Mean(f) - 1f) * FcData.CurrentRegion.capacityMm / 10f;

    /// <summary>Is there water to fill with now?</summary>
    public static bool Source()
    {
        if (FarmModifiers.IrrigationBanned) return false;
        if (FcData.CurrentRegion.canal && IrrigationSystem.CanalOpen()) return true;
        foreach (var w in Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (w.IsRunning) return true;
        return false;
    }

    public static bool Build(FarmField f)
    {
        var eco = EconomyManager.Instance;
        if (f == null || f.basin || f.IsJob || eco == null) return false;
        bool paid; using (Ledger.As(Ledger.Purchases)) paid = eco.Spend(BankPrice(f));
        if (!paid) { FcText.Say(FcText.R("Not enough money")); return false; }
        f.basin = true; f.gate = 0; f.SaveDirty = true;
        GameEvents.RaiseCustom("basinBuilt", 1f);
        FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R("banks are up - open the gate to fill the basin"));
        return true;
    }

    public static bool SetGate(FarmField f, int gate)
    {
        if (f == null || f.IsJob || (gate == 2 && !f.basin)) return false;
        if (gate == 1 && f.basin && WantCm(f) < 0.1f) { FcText.Say(FcText.R("The rice is ripening: keep the basin dry for the harvest")); return false; }
        if (gate == 1 && !Source()) { FcText.Say(FcText.R("No water now: wait for the canal day or start the well")); return false; }
        f.gate = gate; f.SaveDirty = true;
        FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R(gate == 1 && !f.basin ? "the water runs down the furrows" : gate == 1 ? "the basin is filling" : gate == 2 ? "the basin is draining" : "the gate is closed"));
        return true;
    }

    /// <summary>How far down the field water stands (0..1), counted from the gate.</summary>
    public static float Reach(FarmField f)
    {
        int last = 0;
        for (int z = 0; z < f.rows; z++) if (f.Get(FieldLayer.Moisture, z * f.cols + f.cols / 2) > 1.02f) last = z + 1;
        return last / (float)f.rows;
    }

    private static float live;

    /// <summary>While a gate is open the water moves twice a second, so you can watch it run.</summary>
    public static void Live(FarmFields ff, float hours)
    {
        live += hours;
        if (live < 0.02f) return;
        float h = live; live = 0f;
        for (int i = 0; i < ff.Fields.Count; i++)
        {
            var f = ff.Fields[i];
            if (f.gate == 0) continue;
            Step(f, h, FarmEnv.Now());
            f.gateHours += h;
        }
    }

    /// <summary>One simulation step before the soil's own (evaporation, seepage and draining are in FarmSim).</summary>
    public static void Step(FarmField f, float hours, FarmEnv env)
    {
        if (f.gate == 0) return;
        float cap = Mathf.Max(10f, (env.region ?? FcData.CurrentRegion).capacityMm);
        float full = f.basin ? 1f + WantCm(f, cap) * 10f / cap : FurrowFull;
        if (f.gate == 2)
        {
            float stop = DrainTo(f, cap);
            if (Mean(f) > 1.001f + stop * 10f / cap) return;
            f.gate = 0; f.TouchAll();
            FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R(stop > 0.1f ? "the water stands at the right level" : "the basin is dry - machines can go in"));
            return;
        }
        if (!Source()) return;                       // the turn is over: go on at the next one
        float room = 0f;
        for (int i = 0; i < f.Cells; i++) room += Mathf.Max(0f, full - f.Get(FieldLayer.Moisture, i));
        float add = Mathf.Min(FillMmPerHour * hours / cap * f.Cells, room) / f.Cells;
        if (add > 0.00001f)
        {
            // it comes in at the gate and runs down the furrows: near cells are full before the far ones get any
            float mass = add * f.Cells;
            int row = 0;
            while (mass > 0.0001f && row < f.rows)
            {
                float need = 0f;
                for (int x = 0; x < f.cols; x++) need += Mathf.Max(0f, full - f.Get(FieldLayer.Moisture, row * f.cols + x));
                float share = need > 0f ? Mathf.Min(1f, mass / need) : 0f;
                if (share > 0f)
                    for (int x = 0; x < f.cols; x++) { int k = row * f.cols + x; float m = f.Get(FieldLayer.Moisture, k); if (m < full) f.Set(FieldLayer.Moisture, k, m + (full - m) * share); }
                mass -= need * share;
                row++;
            }
            float m3 = add * cap * f.Area / 1000f / (f.basin ? 1f : FurrowShare);
            f.cycleWaterM3 += m3;
            if (IrrigationSystem.Instance != null) IrrigationSystem.Instance.BookExtraWater(m3);
            f.TouchAll();
        }
        if (room / f.Cells - add > 0.01f) return;
        f.gate = 0;
        FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R(f.basin ? "the basin is full" : "the field has drunk its fill"));
    }
}
