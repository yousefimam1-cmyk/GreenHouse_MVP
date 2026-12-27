using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public enum WaterSource { Well, Canal, Truck }
/// <summary>What the house has: valves you turn by hand, a clock that opens them, or soil probes that do it all.</summary>
public enum WaterKit { Drip, Timer, Sensor }
public enum WaterMode { Manual, Timer, Auto }
public enum PumpPower { None, Grid, Diesel }
public enum WaterNews { BedReady, TooWet, TankEmpty, TankFull, FilterDirty, NoPower, Drying }

/// <summary>What the water of one greenhouse needs to know about the farm this moment.</summary>
public struct WaterWorld
{
    public float hour;          // 0..24
    public float dry;           // 1 = a spring day; summer and heat dry the soil faster
    public bool well, canal;    // running / open
    public float powerRatio;    // 0..1 from the grid
    public float diesel;        // litres in stock
}

/// <summary>
/// Water of one greenhouse, plain numbers without a scene: tank, pump, filter, fertiliser, a valve and the soil moisture of each
/// bed. Simple rules: keep every bed's bar in the green (35 - 75%). Below it the plants slow down and after half a day bone dry
/// they die; above it the roots drown and growth halves. The filter clogs with the water that runs through it and the flow drops.
/// </summary>
public class WaterSim
{
    public class Bed { public float moist, parched, fed, timer; public bool open, alive; public bool told; }

    public const float TankM3 = 5f, SoilM3 = 1.2f;          // m3 in the tank; m3 that take one bed from dust to mud
    public const float Low = 0.35f, High = 0.75f, Target = 0.62f;
    public const float GainPerHour = 1.4f;                   // moisture an open valve gives in a game hour (a dry bed is good in half a minute)
    public const float DryPerDay = 0.75f;                    // share of its moisture a bed loses in a spring day
    public const float RunHours = 0.2f, Morning = 6f, Evening = 18f;
    public const float ParchedAt = 0.05f, ParchedHours = 12f, FeedM3 = 8f, PumpKw = 1.5f, DieselPerHour = 0.45f, MistM3h = 0.05f;
    public static float FillPerHour(WaterSource s) => s == WaterSource.Truck ? 30f : s == WaterSource.Canal ? 10f : 7f;
    public static float DirtPerM3(WaterSource s) => s == WaterSource.Truck ? 0.01f : s == WaterSource.Canal ? 0.06f : 0.03f;

    public float tank, clog, feed, dirt = 0.03f, truckLeft;
    public bool filling, runAm = true, runPm = true, hasMist, mistOn;
    public WaterSource source; public WaterKit kit; public WaterMode mode;
    public Bed[] beds = new Bed[0];

    // ---- this moment
    public float Flow { get; private set; }                  // m3 per hour through the pump
    public bool Pumping => Flow > 0.001f;
    public bool Misting { get; private set; }
    public PumpPower Power { get; private set; } = PumpPower.Grid;
    // ---- used since somebody asked (the grid's bill, the farm's water, the diesel tank)
    public float WellM3, DieselL, KwNow;
    public readonly List<KeyValuePair<WaterNews, int>> News = new List<KeyValuePair<WaterNews, int>>();
    private float seen = -1f;
    private bool toldEmpty, toldDirty, toldPower;

    public WaterSim(int n) { beds = new Bed[n]; for (int i = 0; i < n; i++) beds[i] = new Bed(); }

    public bool AllAlive { get { foreach (var b in beds) if (!b.alive) return false; return true; } }
    public float Average { get { float s = 0f; foreach (var b in beds) s += b.moist; return beds.Length == 0 ? 1f : s / beds.Length; } }
    public bool AnyOpen { get { foreach (var b in beds) if (b.open) return true; return false; } }
    public float Rate => 1f - 0.8f * Mathf.Clamp01(clog);
    public bool SourceReady(WaterWorld w) => source == WaterSource.Well ? w.well : source == WaterSource.Canal ? w.canal : truckLeft > 0f;

    /// <summary>0 dust, 1 dry, 2 good, 3 too wet.</summary>
    public static int Band(float moist) => moist < 0.15f ? 0 : moist < Low ? 1 : moist <= High ? 2 : 3;

    /// <summary>Growth of a bed by its water: 1 in the green, slower when dry or drowned, a little more with fertiliser and mist.</summary>
    public float Growth(int i)
    {
        if (i < 0 || i >= beds.Length) return 1f;
        var b = beds[i]; if (!b.alive) return 0f;
        float g = b.moist < Low ? Mathf.Clamp01((b.moist - ParchedAt) / (Low - ParchedAt)) : b.moist > High ? Mathf.Lerp(1f, 0.5f, (b.moist - High) / (1f - High)) : 1f;
        return g * (1f + 0.12f * b.fed) * (Misting ? 1.08f : 1f);
    }

    public void Ready() { tank = TankM3; clog = 0f; filling = false; foreach (var b in beds) { b.moist = Target; b.alive = true; b.parched = 0f; b.open = false; b.timer = 0f; } }
    /// <summary>Failure (training): a clogged filter, shut valves and dust in the beds; water for one round is in the tank.</summary>
    public void Fail() { tank = Mathf.Max(tank, 4f); clog = 1f; mode = WaterMode.Manual; foreach (var b in beds) { b.moist = 0f; b.alive = false; b.open = false; b.timer = 0f; } }

    public void Step(float hours, WaterWorld w)
    {
        float h0 = w.hour - hours;
        while (hours > 1e-6f)
        {
            float dt = Mathf.Min(hours, 0.05f); hours -= dt; float from = h0; h0 += dt;
            Slice(dt, Mathf.Repeat(from, 24f), Mathf.Repeat(from, 24f) + dt, w);
        }
    }

    private static bool Crossed(float a, float b, float at) => a < at && b >= at || a < at + 24f && b >= at + 24f;

    private void Slice(float dt, float a, float b, WaterWorld w)
    {
        // ---- the clock and the probes turn the valves (from where the last slice ended: a run at exactly 6 is never stepped over)
        float since = seen >= 0f && Mathf.Abs(Mathf.DeltaAngle(seen * 15f, a * 15f)) < 3f ? a - Mathf.DeltaAngle(seen * 15f, a * 15f) / 15f : a; seen = Mathf.Repeat(b, 24f);
        if (mode == WaterMode.Timer && kit >= WaterKit.Timer && (runAm && Crossed(since, b, Morning) || runPm && Crossed(since, b, Evening))) foreach (var x in beds) { x.timer = RunHours; x.open = true; }
        foreach (var x in beds)
        {
            if (mode == WaterMode.Timer && x.timer > 0f) { x.timer -= dt; if (x.timer <= 0f || x.moist >= 0.72f) { x.timer = 0f; x.open = false; } }
            if (mode == WaterMode.Auto && kit == WaterKit.Sensor) { if (x.moist < 0.48f) x.open = true; else if (x.moist >= Target) x.open = false; }
        }
        // ---- tank
        if (kit >= WaterKit.Timer && !filling && source != WaterSource.Truck && tank < TankM3 * 0.3f) filling = true;   // the float valve
        if (filling)
        {
            if (SourceReady(w))
            {
                float add = Mathf.Min(FillPerHour(source) * dt, TankM3 - tank); if (source == WaterSource.Truck) { add = Mathf.Min(add, truckLeft); truckLeft -= add; }
                if (add > 0f) dirt = Mathf.Lerp(dirt, DirtPerM3(source), add / (tank + add));
                tank += add; if (source == WaterSource.Well) WellM3 += add; if (tank > 0.2f) toldEmpty = false;
            }
            if (tank >= TankM3 - 1e-3f || source == WaterSource.Truck && truckLeft <= 1e-4f) { filling = false; truckLeft = 0f; Tell(WaterNews.TankFull); }
        }
        // ---- pump
        bool wants = AnyOpen || mistOn && hasMist; float push = 0f;
        Power = w.powerRatio >= 0.5f ? PumpPower.Grid : w.diesel - DieselL > 0f ? PumpPower.Diesel : PumpPower.None;
        if (Power != PumpPower.None) { push = Rate; toldPower = false; } else if (wants && !toldPower) { toldPower = true; Tell(WaterNews.NoPower); }
        float used = 0f, heat = w.dry;
        bool day = a >= 9f && a < 17f; Misting = hasMist && mistOn && day && heat >= 1.1f && push > 0f && tank > 0.02f;
        if (Misting) used += MistM3h * dt;
        for (int i = 0; i < beds.Length; i++)
        {
            var x = beds[i];
            if (x.open && push > 0f && tank - used > 1e-4f)
            {
                float gain = GainPerHour * push * dt, m3 = Mathf.Min(gain * SoilM3, tank - used); used += m3; gain = m3 / SoilM3;
                float was = x.moist; x.moist = Mathf.Min(1f, x.moist + gain);
                if (feed > 0f) { x.fed = Mathf.Min(1f, x.fed + gain * 2.5f); feed = Mathf.Max(0f, feed - m3 / FeedM3); }
                if (mode == WaterMode.Manual) { if (was < Target && x.moist >= Target) Tell(WaterNews.BedReady, i); if (was <= High + 0.05f && x.moist > High + 0.05f) Tell(WaterNews.TooWet, i); }
            }
            x.moist *= Mathf.Exp(-DryPerDay * heat * (Misting ? 0.7f : 1f) * dt / 24f); x.fed = Mathf.Max(0f, x.fed - 0.5f * dt / 24f);
            if (x.moist < ParchedAt) { x.parched += dt; if (x.parched >= ParchedHours) x.alive = false; } else x.parched = 0f;
            if (x.moist >= Low) { x.alive = true; x.told = false; } else if (x.alive && !x.open && x.moist < 0.2f && !x.told) { x.told = true; Tell(WaterNews.Drying, i); }
        }
        tank = Mathf.Max(0f, tank - used); Flow = used / dt; KwNow = used > 0f ? PumpKw : 0f; if (used > 0f && Power == PumpPower.Diesel) DieselL += DieselPerHour * dt;
        if (AnyOpen && tank <= 0.02f && !toldEmpty) { toldEmpty = true; Tell(WaterNews.TankEmpty); }
        // ---- filter
        clog = Mathf.Min(1f, clog + used * dirt); if (kit == WaterKit.Sensor && clog > 0.5f) clog = 0.03f;   // washes itself
        if (clog < 0.5f) toldDirty = false; else if (clog >= 0.6f && !toldDirty) { toldDirty = true; Tell(WaterNews.FilterDirty); }
    }

    private void Tell(WaterNews n, int bed = -1) { if (News.Count < 12) News.Add(new KeyValuePair<WaterNews, int>(n, bed)); }

    // ------------------------------------------------------------------ save and co-op
    public string Write()
    {
        var c = CultureInfo.InvariantCulture; System.Func<bool, string> B = x => x ? "1" : "0"; System.Func<float, string> F = x => x.ToString("0.###", c);
        var l = new List<string> { "1", F(tank), F(clog), F(feed), F(dirt), F(truckLeft), B(filling), B(runAm), B(runPm), B(hasMist), B(mistOn), ((int)source).ToString(c), ((int)kit).ToString(c), ((int)mode).ToString(c) };
        foreach (var b in beds) l.Add(F(b.moist) + "," + F(b.parched) + "," + F(b.fed) + "," + F(b.timer) + "," + B(b.open) + "," + B(b.alive));
        return string.Join("_", l.ToArray());
    }

    public bool Read(string text)
    {
        var p = (text ?? "").Split('_'); if (p.Length < 14 || p[0] != "1") return false;
        System.Func<int, float> F = i => NetText.PF(p[i]);
        tank = Mathf.Clamp(F(1), 0f, TankM3); clog = Mathf.Clamp01(F(2)); feed = Mathf.Clamp(F(3), 0f, 3f); dirt = Mathf.Clamp(F(4), 0f, 0.2f); truckLeft = Mathf.Clamp(F(5), 0f, TankM3);
        filling = p[6] == "1"; runAm = p[7] == "1"; runPm = p[8] == "1"; hasMist = p[9] == "1"; mistOn = p[10] == "1";
        source = (WaterSource)Mathf.Clamp(NetText.PI(p[11]), 0, 2); kit = (WaterKit)Mathf.Clamp(NetText.PI(p[12]), 0, 2); mode = (WaterMode)Mathf.Clamp(NetText.PI(p[13]), 0, (int)kit);
        for (int i = 0; i < beds.Length && i + 14 < p.Length; i++)
        {
            var q = p[i + 14].Split(','); if (q.Length < 6) continue; var b = beds[i];
            b.moist = Mathf.Clamp01(NetText.PF(q[0])); b.parched = NetText.PF(q[1]); b.fed = Mathf.Clamp01(NetText.PF(q[2])); b.timer = NetText.PF(q[3]); b.open = q[4] == "1"; b.alive = q[5] == "1";
        }
        return true;
    }
}
