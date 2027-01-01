using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The water of a greenhouse on one page, in the list style of every menu: tank and where it is filled from, a row with the
/// moisture bar for each bed (Enter turns its valve), who turns the valves (you, the clock, the soil probes), filter, fertiliser,
/// mist and the next upgrade. The first time three short steps at the bottom lead through it: fill, open, close in the green.
/// UIManager opens and closes it (the wall panel, or "Water" on the control station).
/// </summary>
public class WaterPanel
{
    private readonly Canvas canvas; private readonly MenuList list; private GreenhouseWater water; private int openedFrame; private float next; private int rowsFor = -1;
    public bool IsOpen => water != null;
    public MenuList List => list;
    public GreenhouseWater Water => water;

    public WaterPanel(Transform host)
    {
        canvas = MenuKit.Canvas("Greenhouse Water UI", host, 60); MenuKit.Backdrop(canvas.transform, 0.35f);
        list = new MenuList(canvas.transform, 860f); canvas.gameObject.SetActive(false);
    }

    public static string Money(int n) => n.ToString("N0") + " " + Loc.Raw("SAR");
    public static string SourceName(WaterSource s) => Loc.Raw(s == WaterSource.Well ? "Well" : s == WaterSource.Canal ? "The canal" : "Water truck");
    private static readonly string[] Bands = { "Dust dry", "Dry", "Good", "Too wet" };
    public static string BandName(WaterSim.Bed b) => Bands[WaterSim.Band(b.moist)];
    private static string Hex(Color c) => "#" + ((int)(c.r * 255)).ToString("X2") + ((int)(c.g * 255)).ToString("X2") + ((int)(c.b * 255)).ToString("X2");
    private static string BandHex(int band) => band == 0 ? UiTheme.BadHex : band == 1 ? "#E8B23A" : band == 2 ? UiTheme.GoodHex : "#6FA8FF";
    private static string Pct(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%";

    /// <summary>Ten little blocks, filled up to the moisture.</summary>
    public static string Bar(float v, string hex)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(v * 10f), 0, 10); string on = new string('|', n * 2), off = new string('|', (10 - n) * 2);
        string a = "<color=" + hex + ">" + on + "</color>", b = "<alpha=#38>" + off + "<alpha=#FF>"; return "<b>" + (Loc.IsArabic ? b + a : a + b) + "</b>";
    }

    public void Open(GreenhouseWater w)
    {
        if (water == null) UiSounds.Play("ui_open");
        water = w; openedFrame = Time.frameCount; canvas.gameObject.SetActive(true); water.Changed += Refresh; rowsFor = -1; Rebuild(Hint(out int row) != null ? row : 0);
    }

    public void Close()
    {
        if (water != null) { UiSounds.Play("ui_back"); water.Changed -= Refresh; }
        water = null; canvas.gameObject.SetActive(false);
    }

    private int Shape() => water == null ? -1 : (int)water.Sim.kit * 8 + (int)water.Sim.mode * 2 + (water.Sim.hasMist ? 1 : 0);
    public void Refresh() { if (!IsOpen) return; if (Shape() != rowsFor) Rebuild(list.Selected); else list.Refresh(); }

    private void Try(string what, int arg = 0)
    {
        string why = water.Do(what, arg); if (why != null) { UiSounds.Play("ui_error"); if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T(why)); } else if (what == "valve" || what == "clean") UiSounds.Play("ui_click");
        Refresh();
    }

    // ------------------------------------------------------------------ the first-use guide

    /// <summary>The step to do now (raw text) and the row that does it; null when the guide is over.</summary>
    public string Hint(out int row)
    {
        row = 0; if (water == null || GreenhouseWater.GuideDone) return null; var s = water.Sim;
        for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].open) { bool full = s.beds[i].moist >= WaterSim.Target; row = 1 + i; return Loc.Raw(full ? "Step 3 of 3: the bar is green, close the valve" : "Step 3 of 3: wait for the green, then close the valve"); }
        int dry = -1; for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].moist < 0.5f && (dry < 0 || s.beds[i].moist < s.beds[dry].moist)) dry = i;
        if (dry < 0 && s.AllAlive) { GreenhouseWater.GuideDone = true; return null; }
        if (s.clog > 0.9f) { row = 1 + s.beds.Length + (s.mode == WaterMode.Timer ? 3 : 1); return Loc.Raw("The filter is clogged: clean it first"); }
        if (s.tank < 0.6f) return Loc.Raw(s.filling ? "Step 1 of 3: the tank is filling" : "Step 1 of 3: fill the tank");
        row = 1 + Mathf.Max(0, dry); return Loc.Raw("Step 2 of 3: open the valve of a dry bed");
    }

    private string Footer()
    {
        string h = Hint(out _); string keys = Loc.T("[Enter] Do   Left / Right: change   [Esc] Close");
        return h == null ? keys : "<color=#F2C14E><size=125%><b>" + Loc.Display(h) + "</b></size></color>\n" + keys;
    }

    private string Title() => water == null ? "" : MenuKit.Title(Loc.T("Greenhouse water")) + "   <size=60%>" + Loc.Display(PowerText()) + "</size>";
    private string PowerText()
    {
        var s = water.Sim; return Loc.Raw("Pump") + ": " + Loc.Raw(s.Power == PumpPower.None ? "no power" : s.Pumping ? s.Power == PumpPower.Diesel ? "running on diesel" : "runs" : "stands");
    }

    // ------------------------------------------------------------------ rows

    private void Rebuild(int select)
    {
        var s = water.Sim; rowsFor = Shape(); var rows = new List<MenuRow>();
        rows.Add(new MenuRow
        {
            label = () => Loc.Display(Loc.Raw("Tank") + "  " + water.Sim.tank.ToString("0.0") + " / " + WaterSim.TankM3.ToString("0") + " " + Loc.Raw("m3") + (water.Sim.filling ? "  " + Loc.Raw("filling") : "")),
            value = () => Loc.Display(SourceName(water.Sim.source) + (water.Sim.source == WaterSource.Truck && GreenhouseWater.Room(water.Sim) > 0.05f ? "  " + Money(water.TruckPrice) : "")),
            confirm = () => Try("fill"), adjust = d => Try("source", NextSource(d)),
        });
        for (int i = 0; i < s.beds.Length; i++)
        {
            int k = i;
            rows.Add(new MenuRow
            {
                label = () => { var b = water.Sim.beds[k]; string hex = BandHex(WaterSim.Band(b.moist)), name = Loc.Display(water.BedName(k)), state = "<color=" + hex + ">" + Loc.Display(Pct(b.moist) + "  " + Loc.Raw(BandName(b))) + "</color>"; return Loc.IsArabic ? state + "   " + Bar(b.moist, hex) + "   " + name : name + "   " + Bar(b.moist, hex) + "   " + state; },
                value = () => water.Sim.beds[k].open ? "<color=#6FA8FF>" + Loc.T("Valve open") + "</color>" : Loc.T("Valve closed"),
                confirm = () => Try("valve", k),
            });
        }
        rows.Add(new MenuRow
        {
            label = () => Loc.T("Who opens the valves"), value = () => Loc.T(water.Sim.mode == WaterMode.Manual ? "By hand" : water.Sim.mode == WaterMode.Timer ? "Timer" : "Soil sensors"),
            enabled = () => water != null && water.Sim.kit > WaterKit.Drip, confirm = () => Try("mode", NextMode(1)), adjust = s.kit > WaterKit.Drip ? d => Try("mode", NextMode(d)) : (System.Action<int>)null,
        });
        if (s.mode == WaterMode.Timer)
        {
            rows.Add(Switch("Water at 6 in the morning", () => water.Sim.runAm, "am")); rows.Add(Switch("Water at 6 in the evening", () => water.Sim.runPm, "pm"));
        }
        rows.Add(new MenuRow
        {
            label = () => { float c = water.Sim.clog; string hex = c > 0.6f ? UiTheme.BadHex : c > 0.35f ? "#E8B23A" : UiTheme.GoodHex; return Loc.T("Filter") + "   <color=" + hex + ">" + Loc.Display(Loc.Raw("Clogged") + " " + Pct(c)) + "</color>"; },
            value = () => Loc.T("Clean it"), enabled = () => water != null && water.Sim.clog >= 0.02f, confirm = () => Try("clean"),
        });
        rows.Add(new MenuRow { label = () => Loc.Display(Loc.Raw("Fertiliser in the water") + "  " + Pct(water.Sim.feed) + "  " + Loc.Raw("(growth +12%)")), value = () => Loc.Display(Money(GreenhouseWater.FeedPrice)), enabled = () => water != null && water.Sim.feed <= 1.05f, confirm = () => Try("feed") });
        rows.Add(s.hasMist ? Switch("Mist in hot hours", () => water.Sim.mistOn, "mist") : new MenuRow { label = () => Loc.T("Buy mist nozzles: cooler on hot days"), value = () => Loc.Display(Money(GreenhouseWater.MistPrice)), confirm = () => Try("mist") });
        if (s.kit < WaterKit.Sensor) rows.Add(new MenuRow
        {
            label = () => Loc.T(water.Sim.kit == WaterKit.Drip ? "Buy a timer: waters and refills by itself" : "Buy soil sensors: exact water, filter washes itself"),
            value = () => Loc.Display(Money(water.Sim.kit == WaterKit.Drip ? GreenhouseWater.TimerPrice : GreenhouseWater.SensorPrice)), confirm = () => Try("kit"),
        });
        list.MostRows = 12; list.Show(Title, rows, Footer, Mathf.Clamp(select, 0, rows.Count - 1));
    }

    private MenuRow Switch(string key, System.Func<bool> on, string act) => new MenuRow { label = () => Loc.T(key), value = () => water != null && on() ? "<color=" + UiTheme.GoodHex + ">" + Loc.T("On") + "</color>" : Loc.T("Off"), confirm = () => Try(act), adjust = d => Try(act) };
    private int NextSource(int d) { int n = (int)water.Sim.source; for (int i = 0; i < 3; i++) { n = (n + d + 3) % 3; if (n != 1 || GreenhouseWater.HasCanal) break; } return n; }
    private int NextMode(int d) { int most = (int)water.Sim.kit + 1; return ((int)water.Sim.mode + d + most) % most; }

    public void Tick()
    {
        if (!IsOpen || Time.frameCount == openedFrame || GameMenu.IsOpen) return;
        list.HandleInput(); if (!IsOpen || Time.unscaledTime < next) return; next = Time.unscaledTime + 0.3f; Refresh();   // the bars climb while you watch
    }
}
