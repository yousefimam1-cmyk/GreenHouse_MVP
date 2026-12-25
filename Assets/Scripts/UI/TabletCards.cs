using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The tablet pages as cards (RowCards): what every row of Prices, Contracts, Stats, Calendar, Weather, Vehicles and Animals
/// shows, the line above the cards and the short text below them. Row numbers are those of EconomyPages / MenuPages, so
/// keys, pad and mouse act on the same rows as before.
/// </summary>
public static class TabletCards
{
    public static bool Has(FarmInfoScreen.Page p) => p == FarmInfoScreen.Page.Prices || p == FarmInfoScreen.Page.Contracts || p == FarmInfoScreen.Page.Stats
        || p == FarmInfoScreen.Page.Calendar || p == FarmInfoScreen.Page.Weather || p == FarmInfoScreen.Page.Vehicles || p == FarmInfoScreen.Page.Animals;

    public static int Columns(FarmInfoScreen.Page p) => p == FarmInfoScreen.Page.Stats ? 2 : 1;
    public static int Most(FarmInfoScreen.Page p) => p == FarmInfoScreen.Page.Prices ? 6 : p == FarmInfoScreen.Page.Stats ? 8 : 7;

    private static string D(string s) => Loc.Display(s);
    private static string Sar(float v) => Mathf.RoundToInt(v).ToString("N0") + " " + Loc.Raw("SAR");

    public static List<RowCard> Rows(FarmInfoScreen.Page p, out string above, out string below, int sel, int action)
    {
        above = below = "";
        var list = new List<RowCard>();
        switch (p)
        {
            case FarmInfoScreen.Page.Prices: Prices(list, sel, ref above, ref below); break;
            case FarmInfoScreen.Page.Contracts: Contracts(list, sel, ref above, ref below); break;
            case FarmInfoScreen.Page.Stats: Stats(list); below = FarmInfoScreen.DutiesText(); break;
            case FarmInfoScreen.Page.Calendar: Calendar(list, ref above, ref below); break;
            case FarmInfoScreen.Page.Weather: Weather(list, ref below); break;
            case FarmInfoScreen.Page.Vehicles: Vehicles(list, ref below, sel, action); break;
            case FarmInfoScreen.Page.Animals: Animals(list, ref below); break;
        }
        return list;
    }

    private static void Prices(List<RowCard> list, int sel, ref string above, ref string below)
    {
        var eco = EconomyManager.Instance; var m = MarketManager.Instance;
        if (eco == null || m == null) return;
        above = D(Loc.Raw("Sell truck loads at") + ": < " + (m.Destination == "" ? Loc.Raw("Auto (best price for each good)") : MarketManager.PointName(m.Point(m.Destination))) + " >");
        var goods = eco.Data.goods;
        for (int i = 0; i < goods.Length; i++)
        {
            var g = goods[i];
            string best = m.BestPoint(g.id);
            float have = eco.Stored(g.id);
            var ev = m.Events.Find(e => e.good == g.id);
            string sub = ev != null ? Loc.Raw("High demand") + ": " + MarketManager.PointName(m.Point(ev.point)) + " +" + Mathf.RoundToInt((ev.mul - 1f) * 100f) + "%"
                : Loc.Raw("best") + ": " + MarketManager.PointName(m.Point(best)) + "  " + m.NetPrice(g.id, best).ToString("F1");
            list.Add(new RowCard
            {
                icon = ItemCard.IconFor(g.id), title = D(EconomyManager.GoodName(g)), sub = D(sub),
                value = D(m.Price(g.id).ToString("F1") + " " + Loc.Raw("SAR") + " / " + EconomyManager.Unit(g)), trend = m.Trend(g.id, MarketManager.CentralId),
                note = have >= 0.5f ? D(Loc.Raw("in storage") + " " + have.ToString("N0")) : "",
            });
        }
        if (sel < 0 || sel >= goods.Length) return;
        // the three best places for the chosen good
        var pts = new List<SellPointDef>();
        foreach (var pt in m.Points) if (MarketMath.Accepts(pt, goods[sel].id)) pts.Add(pt);
        string id = goods[sel].id;
        pts.Sort((a, b) => m.NetPrice(id, b.id).CompareTo(m.NetPrice(id, a.id)));
        for (int i = 0; i < pts.Count && i < 3; i++)
        {
            float glut = m.Glut(pts[i].id, id);
            string s = (i + 1) + ".  " + MarketManager.PointName(pts[i]) + ": " + m.NetPrice(id, pts[i].id).ToString("F1") + (pts[i].haul > 0f ? " " + Loc.Raw("net") : "")
                + (glut >= 0.01f ? "  ·  " + Loc.Raw("oversupplied") + " -" + Mathf.RoundToInt(glut * 100f) + "%" : "");
            below += (i > 0 ? "\n" : "") + D(s);
        }
    }

    private static void Contracts(List<RowCard> list, int sel, ref string above, ref string below)
    {
        var m = MarketManager.Instance;
        if (m == null) return;
        int today = WorldClock.Instance != null ? WorldClock.Instance.Day : 1;
        above = D(Loc.Raw("Active contracts") + ": " + m.ActiveBoardContracts + " / " + m.MaxActive);
        int n = m.Contracts.Count + m.Offers.Count;
        for (int i = 0; i < n; i++)
        {
            var c = EconomyPages.ContractAt(i, out bool active);
            string pay = c.reward > 0 && c.unitPrice <= 0f ? Sar(c.reward) : c.unitPrice > 0f ? Sar(c.unitPrice * c.amount + c.reward) : "+" + Mathf.RoundToInt((c.bonus - 1f) * 100f) + "%";
            list.Add(new RowCard
            {
                icon = c.Field() ? c.task == "Seeder" ? "implement_seeder" : c.task == "Harvester" ? "vehicle_harvester" : "implement_plow" : ItemCard.IconFor(c.good),
                title = D(MarketManager.ContractWhat(c)), sub = D(MarketManager.BuyerName(c)),
                value = D(pay), note = active ? D(Mathf.Max(0, c.dueDay - today) + " " + Loc.Raw("days left")) : D(c.days + " " + Loc.Raw("days")),
                bar = active ? c.delivered / Mathf.Max(0.01f, c.amount) : -1f, valueColor = active ? UiTheme.Good : (Color?)null,
            });
        }
        if (n == 0) { below = D(Loc.Raw("No offers today - new clients come every morning")); return; }
        var pick = EconomyPages.ContractAt(sel, out bool on);
        if (pick == null) return;
        if (on) below = D(pick.delivered.ToString("N0") + " / " + pick.amount.ToString("N0"));
        else if (pick.unitPrice > 0f) below = D(pick.unitPrice.ToString("F1") + " " + Loc.Raw("SAR") + " / " + EconomyManager.Unit(EconomyManager.Instance?.Good(pick.good)));
        if (pick.reward > 0) below += (below == "" ? "" : "     ") + D(Loc.Raw("bonus") + " " + Sar(pick.reward));
        if (pick.penalty > 0) below += (below == "" ? "" : "     ") + "<color=" + UiTheme.BadHex + ">" + D(Loc.Raw("penalty") + " " + Sar(pick.penalty)) + "</color>";
    }

    private static void Stat(List<RowCard> list, string icon, string name, string value) => list.Add(new RowCard { icon = icon, title = UiText.T(name), value = D(value) });

    private static void Stats(List<RowCard> list)
    {
        var info = FarmInfoScreen.Instance; var eco = EconomyManager.Instance; var gm = GameManager.Instance; var mm = MissionManager.Instance; var clock = WorldClock.Instance; var sw = VehicleSwitcher.Instance;
        if (eco != null) Stat(list, "money", "Money now", Sar(eco.Money));
        if (info != null) Stat(list, "coins", "Money earned", Sar(info.MoneyEarned));
        if (gm != null) Stat(list, "crop_wheat", "Harvested", gm.TotalHarvestKg.ToString("N0") + " " + Loc.Raw("kg"));
        if (eco != null) Stat(list, "warehouse", "Goods in storage", eco.StorageWeight.ToString("N0") + " " + Loc.Raw("kg"));
        if (clock != null) Stat(list, "calendar", "Days played", clock.Day.ToString("N0"));
        if (mm != null) Stat(list, "journal", "Missions done", Mathf.Min(mm.DoneCount, mm.Missions.Length) + " / " + mm.Missions.Length);
        if (sw != null) Stat(list, "vehicle_pickup", "Distance driven", (sw.TotalDistance / 1000f).ToString("0.0") + " " + Loc.Raw("km"));
        if (eco != null) { int n = 0; foreach (var a in eco.Data.animals) n += eco.Owned(a.id); Stat(list, "animal_cow", "Animals", n.ToString("N0")); }
    }

    private static void Calendar(List<RowCard> list, ref string above, ref string below)
    {
        var clock = WorldClock.Instance;
        if (clock != null) above = D(clock.SeasonName() + "  " + clock.DayOfSeason + " / " + clock.daysPerSeason);
        foreach (var r in FarmMenuData.Calendar.Rows())
            list.Add(new RowCard { icon = string.IsNullOrEmpty(r.id) ? "crop_generic" : ItemCard.IconFor("seed_" + r.id), title = D(r.name), left = r.sow, right = r.harvest });
        if (list.Count == 0) below = UiText.T("No crops on this map");
    }

    public static string[] SeasonNames() => new[] { Loc.T("Spring"), Loc.T("Summer"), Loc.T("Autumn"), Loc.T("Winter") };

    private static string WeatherIcon(global::Weather w) => w == global::Weather.Rain ? "weather_rain" : w == global::Weather.Cloudy ? "weather_cloud" : w == global::Weather.Heatwave ? "weather_heat" : "weather_sun";

    private static void Weather(List<RowCard> list, ref string below)
    {
        var clock = WorldClock.Instance;
        if (clock == null) return;
        for (int i = 0; i <= clock.Forecast.Count; i++)
        {
            int day = clock.Day + i;
            var w = i == 0 ? clock.Weather : clock.Forecast[i - 1];
            var season = i == 0 ? clock.Season : clock.SeasonOf(day);
            var t = WorldClock.Temperature(season, w);
            list.Add(new RowCard { icon = WeatherIcon(w), title = i == 0 ? UiText.T("Today") : D(UiText.Raw("Day") + " " + day), sub = i == 0 ? D(clock.WeatherName()) : D(Loc.Raw(w.ToString()) + "  ·  " + Loc.Raw(season.ToString())), value = t.x + "° / " + t.y + "°" });
        }
        below = UiText.T("Rain waters every field; heatwaves dry fields twice as fast.");
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static void Vehicles(List<RowCard> list, ref string below, int sel, int action)
    {
        var all = VehicleSwitcher.All(); var sw = VehicleSwitcher.Instance; var anchor = Minimap.Anchor(); var tractor = Tractor.Instance;
        foreach (var v in all)
        {
            float fuel = v.Fuel / Mathf.Max(1f, v.fuelCapacity);
            int cond = Mathf.RoundToInt(Mathf.Min(v.EngineCondition, v.TyreCondition) * 100f);
            list.Add(new RowCard
            {
                icon = ItemCard.IconFor("vehicle_" + v.Id), title = D(VehicleSwitcher.VehicleName(v)), bar = fuel,
                sub = D(UiText.Raw("Fuel") + " " + Mathf.RoundToInt(fuel * 100f) + "%  ·  " + UiText.Raw("Condition") + " " + cond + "%"),
                value = v == Vehicle.Current ? UiText.T("in use") : anchor != null ? D(WorldMap.Metres(Vector3.Distance(Flat(anchor.position), Flat(v.transform.position)))) : "",
                note = sw != null ? D((sw.Distance(v.Id) / 1000f).ToString("0.0") + " " + Loc.Raw("km") + "  ·  " + VehicleConfig.PaintName(v.Id)) : "",
            });
        }
        foreach (var kind in MenuPages.Implements)
        {
            bool sold = ImplementYard.IsSold(kind);
            list.Add(new RowCard
            {
                icon = kind == Implement.Seeder ? "implement_seeder" : kind == Implement.Harvester ? "vehicle_harvester" : "implement_plow", title = D(Tractor.ImplementName(kind)), dim = sold,
                sub = D(Tractor.ImplementWidth(kind).ToString("0.0") + " m"), value = sold ? D(ImplementYard.Price(kind).ToString("N0") + " " + Loc.Raw("SAR")) : "",
                note = UiText.T(sold ? "sold" : tractor != null && tractor.ActiveImplement == kind ? "on the tractor" : "parked"),
            });
        }
        below = MenuPages.ActionsLine(sel, action);
    }

    private static void Animals(List<RowCard> list, ref string below)
    {
        var eco = EconomyManager.Instance; var pen = AnimalPen.Instance;
        if (eco == null) return;
        foreach (var a in eco.Data.animals)
        {
            float waiting = 0f; if (pen != null && pen.Waiting != null) pen.Waiting.TryGetValue(a.id, out waiting);
            var g = eco.Good(a.product);
            list.Add(new RowCard
            {
                icon = ItemCard.IconFor(a.id), title = D(EconomyManager.AnimalName(a)), sub = D(g != null ? EconomyManager.GoodName(g) : a.product), dim = eco.Owned(a.id) == 0,
                value = eco.Owned(a.id) + " / " + a.max, note = waiting > 0.05f ? D(UiText.Raw("ready") + " " + waiting.ToString("0.#")) : "",
            });
        }
        below = D(UiText.Raw("Feed") + ": " + eco.Feed.ToString("N0"));
        if (pen != null) below += "     " + D(UiText.Raw("Water") + " " + Mathf.RoundToInt(pen.WaterLevel * 100f) + "%  ·  " + UiText.Raw("Cleanliness") + " " + Mathf.RoundToInt(pen.Cleanliness * 100f) + "%  ·  " + UiText.Raw("Health") + " " + Mathf.RoundToInt(pen.Health * 100f) + "%");
    }
}
