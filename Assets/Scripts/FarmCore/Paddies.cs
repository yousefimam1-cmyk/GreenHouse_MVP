using UnityEngine;

/// <summary>
/// Basins: earth banks around a field let water stand on it (rice; also the old way to water clover and wheat). Open the gate and it
/// fills from the canal on its day or from the well, then closes by itself; the banks hold the water for days, weeds drown, and
/// before the harvest the gate lets it out again (a machine will not go into a flooded basin).
/// </summary>
public static class Paddies
{
    public const float DeepCm = 6f, FillMmPerHour = 30f, BankPricePerM = 2f;

    /// <summary>How deep a basin is filled: 6 cm on clay, about 4 on sand (it holds less).</summary>
    public static float TargetCm(float capacityMm) => Mathf.Min(DeepCm, 0.06f * capacityMm);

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
        if (f == null || !f.basin) return false;
        if (gate == 1 && !Source()) { FcText.Say(FcText.R("No water now: wait for the canal day or start the well")); return false; }
        f.gate = gate; f.SaveDirty = true;
        FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R(gate == 1 ? "the basin is filling" : gate == 2 ? "the basin is draining" : "the gate is closed"));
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
            if (!f.basin || f.gate == 0) continue;
            Step(f, h, FarmEnv.Now());
            f.gateHours += h;
        }
    }

    /// <summary>One simulation step before the soil's own (evaporation, seepage and draining are in FarmSim).</summary>
    public static void Step(FarmField f, float hours, FarmEnv env)
    {
        if (!f.basin || f.gate == 0) return;
        float cap = Mathf.Max(10f, (env.region ?? FcData.CurrentRegion).capacityMm);
        float mean = Mean(f), full = 1f + TargetCm(cap) * 10f / cap;
        if (f.gate == 2)
        {
            if (mean > 1.0f) return;
            f.gate = 0; f.TouchAll();
            FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R("the basin is dry - machines can go in"));
            return;
        }
        if (!Source()) return;                       // the turn is over: go on at the next one
        float add = Mathf.Min(FillMmPerHour * hours / cap, full - mean);
        if (add > 0f)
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
            float m3 = add * cap * f.Area / 1000f;
            f.cycleWaterM3 += m3;
            if (IrrigationSystem.Instance != null) IrrigationSystem.Instance.BookExtraWater(m3);
            f.TouchAll();
        }
        if (Mean(f) < full - 0.01f) return;
        f.gate = 0;
        FcText.Say(FarmFields.FieldName(f) + ": " + FcText.R("the basin is full"));
    }
}
