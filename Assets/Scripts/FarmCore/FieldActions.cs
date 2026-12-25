using System.Collections.Generic;
using UnityEngine;

/// <summary>More things to do with a field on the Fields page (after the planner's own): hired driver, basin and gate.</summary>
public static class FieldActions
{
    private enum Act { DriverNext, DriverAll, DriverHome, Banks, Fill, Drain, Shut }
    private static readonly List<Act> list = new List<Act>();

    private static List<Act> For(FarmField f)
    {
        list.Clear();
        if (f == null) return list;
        var d = FieldDriver.Instance;
        if (d != null && d.Active) list.Add(Act.DriverHome);
        else { list.Add(Act.DriverNext); if (!f.IsJob) list.Add(Act.DriverAll); }
        if (f.IsJob) return list;
        if (!f.basin) { list.Add(f.gate != 1 ? Act.Fill : Act.Shut); list.Add(Act.Banks); }
        else
        {
            if (f.gate != 1) list.Add(Act.Fill);
            if (f.gate != 2 && Paddies.DepthCm(f) > 0.3f) list.Add(Act.Drain);
            if (f.gate != 0) list.Add(Act.Shut);
        }
        return list;
    }

    public static int Count(FarmField f) => For(f).Count;

    /// <summary>Translated name of action i (not shaped).</summary>
    public static string Name(FarmField f, int i)
    {
        var l = For(f);
        if (i < 0 || i >= l.Count) return "";
        switch (l[i])
        {
            case Act.DriverNext:
            {
                var tool = FieldDriver.BestTool(f);
                return FcText.R("Hire a driver") + ": " + (tool == FieldTool.None ? FcText.R("nothing to do now") : Tractor.ImplementName(FarmTools.ImplementOf(tool)) + " (" + Mathf.CeilToInt(f.Area * FieldDriver.WagePerM2 * Prices.Money.reward) + " " + FcText.R("SAR") + ")");
            }
            case Act.DriverAll: return FcText.R("Hire a driver for everything it needs");
            case Act.DriverHome: return FcText.R("Send the driver home");
            case Act.Banks: return FcText.R("Build banks for a basin") + " (" + Paddies.BankPrice(f) + " " + FcText.R("SAR") + ")";
            case Act.Fill: return FcText.R(f.basin ? "Open the gate: fill the basin" : "Open the gate: water the field");
            case Act.Drain: return FcText.R("Drain the basin");
            default: return FcText.R("Close the gate");
        }
    }

    public static void Do(FarmField f, int i)
    {
        var l = For(f);
        if (i < 0 || i >= l.Count) return;
        if (NetSession.IsClient) { FcText.Say(FcText.R("Only the host can do this")); return; }
        switch (l[i])
        {
            case Act.DriverNext: case Act.DriverAll:
            {
                string why = FieldDriver.Ensure().Hire(f, FieldTool.None, l[i] == Act.DriverAll);
                if (why != null) FcText.Say(FcText.R(why));
                break;
            }
            case Act.DriverHome: FieldDriver.Dismiss("went home"); break;
            case Act.Banks: Paddies.Build(f); break;
            case Act.Fill: Paddies.SetGate(f, 1); break;
            case Act.Drain: Paddies.SetGate(f, 2); break;
            default: Paddies.SetGate(f, 0); break;
        }
    }
}

/// <summary>What each step of the work brings on this field: the FS-style list of steps, but with this soil's own numbers.</summary>
public static class FieldSteps
{
    /// <summary>Translated lines, not shaped: the steps with their effect on the yield, then the next useful job.</summary>
    public static List<string> Lines(FarmField f, FieldSummary s)
    {
        var lines = new List<string>();
        if (f == null || s.cells == 0) return lines;
        int stones = 0, rolled = 0, mulched = 0, fed = 0;
        for (int i = 0; i < f.Cells; i++)
        {
            if (f.stones[i] > 0) stones++;
            if (f.Has(i, CellFlags.Rolled)) rolled++;
            if (f.Has(i, CellFlags.Mulched)) mulched++;
            if (f.Has(i, CellFlags.Fertilised)) fed++;
        }
        var t = new List<string>();
        t.Add(Step("Ground", s.untilled + s.stubble == 0, FcText.Pct(1f - (s.untilled + s.stubble) / (float)s.cells)));
        t.Add(Step("Fertilizer", fed * 10 >= s.cells * 9, FcText.Pct(fed / (float)s.cells)));
        t.Add(Step("Weeds", s.weeds < 0.15f, FcText.Pct(s.weeds)));
        t.Add(Step("Stones", stones * 20 < s.cells, FcText.Pct(stones / (float)s.cells)));
        t.Add(Step("Rolled", rolled * 10 >= s.cells * 9, "+2.5%"));
        t.Add(Step("Straw cover", mulched * 10 >= s.cells * 9, "+2.5%"));
        lines.Add(FcText.R("Steps") + ": " + string.Join(" · ", t.ToArray()));
        string extra = "";
        if (f.basin) extra += FcText.R("Basin") + " " + Paddies.DepthCm(f).ToString("F0") + " " + FcText.R("cm") + (Paddies.Rice(f) ? " (" + FcText.R("wanted now") + " " + Paddies.WantCm(f).ToString("F0") + ")" : "") + (f.gate == 1 ? " (" + FcText.R("the basin is filling") + ")" : f.gate == 2 ? " (" + FcText.R("the basin is draining") + ")" : "");
        if (f.swathKg > 0.5f) extra += (extra == "" ? "" : " · ") + FcText.R("Cut fodder") + " " + f.swathKg.ToString("F0") + " " + FcText.R("kg") + ", " + (f.swathDry >= FieldBales.HayDry ? FcText.R("dry: bale it as hay") : FcText.R("dry") + " " + FcText.Pct(f.swathDry) + " (" + FcText.R("baled now it becomes silage") + ")");
        if (extra != "") lines.Add(extra);
        var next = FieldDriver.BestTool(f);
        if (next != FieldTool.None) lines.Add(FcText.R("Next job") + ": " + Tractor.ImplementName(FarmTools.ImplementOf(next)));
        return lines;
    }

    private static string Step(string key, bool ok, string value) => FcText.R(key) + " " + (ok ? FcText.R("done") : value);
}
