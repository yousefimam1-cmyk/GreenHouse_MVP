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
            // water runs level: low cells fill first
            for (int i = 0; i < f.Cells; i++) { float m = f.Get(FieldLayer.Moisture, i); f.Set(FieldLayer.Moisture, i, Mathf.Min(full + 0.02f, m + add + (mean - m) * 0.5f)); }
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
