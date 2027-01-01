using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Power and water (key U, a utility part, or Production in the menu): a page of the farm menu. One line per source with
/// what it gives now, and beside it how much is needed, the daily water limit, the bill and what is wrong.
/// </summary>
public class UtilitiesUI : MonoBehaviour
{
    public static UtilitiesUI Instance;
    private PagePanel page;
    public bool IsOpen => page != null && page.IsOpen;

    private void Awake() { Instance = this; page = new PagePanel(FarmInfoScreen.Page.Utilities, BuildText); }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void Open() { if (page != null) page.Open(); }
    public void Close() { if (page != null) page.Close(); }
    public void Toggle() { if (IsOpen) Close(); else Open(); }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || kb.uKey == null || Time.timeScale <= 0f || !kb.uKey.wasPressedThisFrame || NetSession.Typing) return;
        if (IsOpen) Close();
        else if (Vehicle.Current == null && CozyKeys.Free) Open();
    }

    // ---------------------------------------------------------------- the page

    private struct Source { public string name, item, icon; public bool own, water; public float now, most; }

    private static List<Source> Sources()
    {
        var list = new List<Source>(); var g = UtilityGrid.Instance; if (g == null) return list;
        var m = g.Model;
        list.Add(new Source { name = "Power grid", icon = "electricity", own = true, now = m.GridOut, most = UtilityModel.GridKw[Mathf.Clamp(m.GridLevel, 0, 2)] });
        list.Add(new Source { name = "Solar panels", item = "util_solar", own = m.Solar > 0, now = m.SolarOut, most = m.Solar * UtilityModel.SolarKwp });
        list.Add(new Source { name = "Wind turbine", icon = "shop_turbine", own = m.Wind > 0, now = m.WindOut, most = m.Wind * UtilityModel.WindKw });
        list.Add(new Source { name = "Biogas", item = "util_biogas", own = m.Biogas, now = m.BiogasOut, most = UtilityModel.BiogasKw });
        list.Add(new Source { name = "Generator", item = "util_generator", own = m.Generator, now = m.DieselOut, most = UtilityModel.GeneratorKw });
        list.Add(new Source { name = "Farm well", item = "util_deepwell", own = true, water = true, now = m.WellOut, most = UtilityModel.WellM3 });
        list.Add(new Source { name = "Deep well", icon = "poi_well", own = m.DeepWell, water = true, now = m.DeepOut, most = UtilityModel.DeepWellM3 });
        list.Add(new Source { name = "Treated water", icon = "shop_pipe", own = m.Tse, water = true, now = m.TseOut, most = UtilityModel.TseM3 });
        list.Add(new Source { name = "Water tank", item = "util_tank", own = true, water = true, now = m.Stored, most = m.StorageCapacity });
        return list;
    }

    public static int RowCount => UtilityGrid.Instance != null ? 9 : 0;

    /// <summary>Enter: more power or water is in the shop.</summary>
    public static void Act()
    {
        int row = FarmInfoScreen.Instance != null ? FarmInfoScreen.Instance.Row : 0;
        if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Close();
        if (ShopUI.Instance != null) ShopUI.Instance.OpenCategory(row >= 5 ? "Water" : "Power");
    }

    public static void Table(TablePage t, int sel)
    {
        var g = UtilityGrid.Instance; if (g == null) return;
        var m = g.Model; var list = Sources();
        PageTables.Cols(t, new[] { 4f, 2.4f, 2.6f }, "Source", "Now", "Share");
        foreach (var s in list)
        {
            string unit = s.water ? Loc.Raw(s.name == "Water tank" ? "m3" : "m3 a day") : Loc.Raw("kW");
            PageTables.Row(t, s.item ?? "", s.icon ?? "", UiText.T(s.name), s.own ? Loc.Display(s.now.ToString("0.#") + " " + unit) : UiText.T("Not built"), s.own ? PageTables.Bar(s.now / Mathf.Max(0.01f, s.most), s.water ? UiTheme.Info : UiTheme.Accent) : "").dim = !s.own;
        }
        bool wet = sel >= 5; var d = t.detail = new TableDetail { icon = wet ? "water" : "electricity", title = UiText.T(wet ? "Water" : "Power") };
        if (wet)
        {
            d.Add("drop", Loc.Display(string.Format(Loc.Raw("Needs {0}, gets {1}"), m.WaterDemand.ToString("0.#"), Mathf.Min(m.WaterDemand, m.WaterSupply).ToString("0.#")) + " " + Loc.Raw("m3 a day")), m.WaterShort ? UiTheme.Bad : UiTheme.Good);
            d.Add("calendar", Loc.Display(Loc.Raw("Used today") + "  " + m.WaterUsedToday.ToString("0.#") + " / " + UtilityModel.DailyWaterLimit.ToString("0")), m.WaterUsedToday >= UtilityModel.DailyWaterLimit ? UiTheme.Bad : (Color?)null);
            if (m.WellOut <= 0f) d.Add("flag", UiText.T("Start the well"), UiTheme.Bad);
        }
        else
        {
            d.Add("electricity", Loc.Display(string.Format(Loc.Raw("Needs {0}, gets {1}"), m.PowerDemand.ToString("0.#"), m.PowerServed.ToString("0.#")) + " " + Loc.Raw("kW")), m.PowerShort ? UiTheme.Bad : UiTheme.Good);
            if (m.Generator) d.Add("fuel", Loc.Display(m.DieselL.ToString("0") + " " + Loc.Raw("L")), m.DieselL < 50f ? UiTheme.Bad : (Color?)null);
            if (m.Dust >= 0.3f) d.Add("flag", UiText.T("Clean the solar panels"), UiTheme.Warn);
        }
        d.Add("coins", Loc.Display(Loc.Raw("Bill today") + "  " + Mathf.RoundToInt(m.BillSoFar()) + " " + Loc.Raw("SAR")));
        d.actions = new[] { UiText.T("Open the shop") };
    }

    private static string Head(string s) => "<color=#F6B93B><b>" + s + "</b></color>";
    private static string Bad(string s) => "<color=#FF6A4D>" + s + "</color>";
    private static string Ok(string s) => "<color=#8CE08C>" + s + "</color>";
    private static string F(float v) => v.ToString("F1");

    /// <summary>Panel text (translated + shaped), also used by tests.</summary>
    public static string BuildText()
    {
        var g = UtilityGrid.Instance;
        if (g == null) return "";
        var m = g.Model;
        var sb = new StringBuilder();
        sb.Append("<size=130%>").Append(Head(Loc.T("Utilities - Power & Water"))).Append("</size>\n");

        // Power
        string pLine = Loc.T("Power: demand {0} kW, supplied {1} kW (capacity {2} kW)", F(m.PowerDemand), F(m.PowerServed), m.PowerCapacity.ToString("F0"));
        sb.Append('\n').Append(Head(m.PowerShort ? Bad(pLine) : Ok(pLine)));
        sb.Append('\n').Append("  " + Loc.T("SEC grid: {0} of {1} kW", F(m.GridOut), UtilityModel.GridKw[Mathf.Clamp(m.GridLevel, 0, 2)].ToString("F0")));
        if (m.Solar > 0) sb.Append('\n').Append("  " + Loc.T("Solar ({0} x 10 kWp): {1} kW, dust {2}%", m.Solar, F(m.SolarOut), Mathf.RoundToInt(m.Dust * 100f)));
        if (m.Wind > 0) sb.Append('\n').Append("  " + Loc.T("Wind ({0} x 5 kW): {1} kW", m.Wind, F(m.WindOut)));
        if (m.Biogas) sb.Append('\n').Append("  " + Loc.T("Biogas: {0} kW (manure {1} kg)", F(m.BiogasOut), (EconomyManager.Instance != null ? EconomyManager.Instance.Stored("manure") : 0f).ToString("F0")));
        if (m.Generator) sb.Append('\n').Append("  " + Loc.T("Diesel generator: {0} kW (fuel {1} L)", F(m.DieselOut), m.DieselL.ToString("F0")));

        // Water
        string wLine = Loc.T("Water: demand {0} m3/day, supply {1} m3/day, stored {2}/{3} m3", F(m.WaterDemand), F(m.WaterSupply), m.Stored.ToString("F0"), m.StorageCapacity.ToString("F0"));
        sb.Append("\n\n").Append(Head(m.WaterShort ? Bad(wLine) : Ok(wLine)));
        sb.Append('\n').Append(m.WellOut > 0f ? "  " + Loc.T("Farm well: {0} m3/day", F(m.WellOut)) : Bad("  " + Loc.T("Farm well: stopped - start the well")));
        if (m.DeepWell) sb.Append('\n').Append("  " + Loc.T("Deep aquifer well: {0} m3/day (needs power)", F(m.DeepOut)));
        if (m.Tse) sb.Append('\n').Append("  " + Loc.T("Treated wastewater: {0} m3/day (fodder fields only)", F(UtilityModel.TseM3)));

        // Today + cost
        float limit = UtilityModel.DailyWaterLimit;
        string used = Loc.T("Water used today: {0} / {1} m3 (daily limit)", m.WaterUsedToday.ToString("F1"), limit.ToString("F0"));
        sb.Append("\n\n").Append(m.WaterUsedToday >= limit ? Bad(used) : used);
        sb.Append('\n').Append(Loc.T("Bill so far today: {0} SAR   Daily cost now: about {1} SAR", Mathf.RoundToInt(m.BillSoFar()), Mathf.RoundToInt(m.DailyCostEstimate())));

        // Warnings
        if (m.PowerShort) sb.Append('\n').Append(Bad(Loc.T("! Not enough power: greenhouse cooling pads slow down and beds stop growing")));
        if (m.WaterShort) sb.Append('\n').Append(Bad(Loc.T("! Not enough water: greenhouse beds slow down and fields dry out faster")));
        if (m.Dust >= 0.3f) sb.Append('\n').Append(Bad(Loc.T("! Solar panels are dusty - clean them with E")));
        if (m.Generator && m.DieselL < 50f) sb.Append('\n').Append(Bad(Loc.T("! Generator fuel is low")));
        if (m.WaterUsedToday >= limit * 0.8f) sb.Append('\n').Append(Bad(Loc.T("! Save water: drip irrigation uses about half the water")));

        sb.Append("\n\n<color=#C9C4B6>").Append(UiKit.Keycaps(Glyphs.Apply(Loc.T("[Esc] close")))).Append("</color>");
        return sb.ToString();
    }
}
