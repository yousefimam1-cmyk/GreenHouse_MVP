using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What every page of the menu shows (MenuTable draws it): ONE table with few columns, and beside it the chosen row with
/// its picture, at most five facts and what can be done. Row numbers are those of FieldsPage / EconomyPages / MenuPages,
/// so keys, pad, mouse and touch act on the same rows. Long texts are on request (More).
/// </summary>
public static class PageTables
{
    private static string D(string s) => Loc.Display(s);
    private static string T(string key) => UiText.T(key);
    private static string N(float v) => Mathf.RoundToInt(v).ToString("N0");
    private static string Money(float v) => N(v) + " " + Loc.Raw("SAR");
    private static string Price(float v) => v.ToString(v < 100f ? "0.0" : "N0", System.Globalization.CultureInfo.InvariantCulture);
    private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

    /// <summary>The calendar has cells per season (RowCards); every other page is a table.</summary>
    public static bool Has(FarmInfoScreen.Page p) => p != FarmInfoScreen.Page.None && p != FarmInfoScreen.Page.Calendar && p != FarmInfoScreen.Page.Map;

    public static TablePage Build(FarmInfoScreen.Page p, int sel, int action)
    {
        var t = new TablePage();
        switch (p)
        {
            case FarmInfoScreen.Page.Fields: Fields(t, sel); break;
            case FarmInfoScreen.Page.Weather: Weather(t); break;
            case FarmInfoScreen.Page.Animals: Animals(t, sel); break;
            case FarmInfoScreen.Page.Prices: Prices(t, sel); break;
            case FarmInfoScreen.Page.Inventory: Store(t); break;
            case FarmInfoScreen.Page.Production: Production(t, sel, action); break;
            case FarmInfoScreen.Page.Contracts: Contracts(t, sel); break;
            case FarmInfoScreen.Page.Finances: Finances(t); break;
            case FarmInfoScreen.Page.Stats: Stats(t); break;
            case FarmInfoScreen.Page.Vehicles: Vehicles(t, sel, action); break;
            case FarmInfoScreen.Page.Help: Help(t, sel); break;
            case FarmInfoScreen.Page.Utilities: UtilitiesUI.Table(t, sel); break;
            case FarmInfoScreen.Page.Book: if (CollectionBook.Instance != null) CollectionBook.Instance.Table(t, sel); break;
            case FarmInfoScreen.Page.Learn: if (LearnMode.Instance != null) LearnMode.Instance.Table(t, sel); break;
        }
        return t;
    }

    internal static void Cols(TablePage t, float[] widths, params string[] heads)
    {
        t.widths = widths; t.heads = new string[heads.Length];
        for (int i = 0; i < heads.Length; i++) t.heads[i] = heads[i] == "" ? "" : T(heads[i]);
    }
    internal static TableRow Row(TablePage t, string item, string icon, params TableCell[] cells) { var r = new TableRow { item = item, icon = icon, cells = cells }; t.rows.Add(r); return r; }
    internal static TableCell Bar(float v, Color? c = null) => new TableCell { bar = Mathf.Clamp01(v), color = c };
    internal static TableCell Cell(string s, Color? c) => new TableCell { text = s, color = c };

    // ---------------------------------------------------------------- fields, weather

    /// <summary>Rows of the Fields page: the fields first, then the five tool settings (FieldsPage has them the other way round).</summary>
    public static int FieldRow(int shown) { int n = FieldCount; return shown < n ? FieldsPage.SettingRows + shown : shown - n; }
    public static int ShownFieldRow(int row) => row >= FieldsPage.SettingRows ? row - FieldsPage.SettingRows : FieldCount + row;
    private static int FieldCount => FarmFields.Instance != null ? FarmFields.Instance.Fields.Count : 0;

    private static readonly string[] ToolNames = { "Seeder", "Spreader", "Sprayer", "Sowing density", "Map layer" }, ToolIcons = { "implement_seeder", "shop_sack_npk", "implement_sprayer", "sort", "map" };

    private static string Setting(FarmFields ff, int i)
    {
        switch (i)
        {
            case 0: return string.IsNullOrEmpty(ff.SowCrop) ? Loc.Raw("Best seed") : FcText.CropName(ff.SowCrop);
            case 1: return FcData.AmendName(FcData.Amendment(ff.SpreadProduct));
            case 2: return FcData.AmendName(FcData.Amendment(ff.SprayProduct));
            case 3: return FcText.R(FarmAgronomy.DensityNames[Mathf.Clamp(ff.Density, 0, FarmAgronomy.DensityNames.Length - 1)]);
            default: return FcText.R(FarmFields.LayerName(ff.MapLayer));
        }
    }
    private static int Bags(FarmFields ff, int i)
    {
        var eco = EconomyManager.Instance; string sow = ff.CropToSow();
        return i == 0 ? (eco != null && !string.IsNullOrEmpty(sow) ? eco.Seeds(sow) : 0) : i == 1 ? ff.Bags(ff.SpreadProduct) : i == 2 ? ff.Bags(ff.SprayProduct) : -1;
    }

    private static void Fields(TablePage t, int sel)
    {
        var ff = FarmFields.Instance;
        t.empty = T("No fields yet");
        if (ff == null) return;
        Cols(t, new[] { 3.4f, 2.6f, 1.8f, 1.8f, 2.2f }, "Field", "Crop", "Water", "Weeds", "Next job");
        foreach (var f in ff.Fields)
        {
            var s = FarmSim.Summarize(f, GameSettings.PlowingRequired);
            string job = s.RipeShare > 0.5f ? T("Harvest") : NextJob(f);
            Row(t, s.Planted ? s.mainCrop : "", "poi_field", D(FarmFields.FieldName(f)), s.Planted ? D(FcText.CropName(s.mainCrop) + " " + Mathf.FloorToInt(s.growth * 100f) + "%") : "",
                Bar(s.moisture, s.moisture < 0.25f ? UiTheme.Bad : UiTheme.Info), Bar(s.weeds, s.weeds > 0.3f ? UiTheme.Bad : s.weeds > 0.15f ? UiTheme.Warn : UiTheme.Good), job);
        }
        for (int i = 0; i < FieldsPage.SettingRows; i++)
        {
            int n = Bags(ff, i);
            Row(t, "", ToolIcons[i], D(FcText.R(ToolNames[i])), D(Setting(ff, i)), n >= 0 ? Cell("×" + n, n == 0 ? UiTheme.Bad : (Color?)null) : "", "", "");
        }
        int row = FieldRow(sel);
        var pick = row >= FieldsPage.SettingRows && row - FieldsPage.SettingRows < ff.Fields.Count ? ff.Fields[row - FieldsPage.SettingRows] : null;
        if (pick == null)
        {
            if (row < 0 || row >= FieldsPage.SettingRows) return;
            t.detail = new TableDetail { icon = ToolIcons[row], title = D(FcText.R(ToolNames[row])), actions = new[] { D(Setting(ff, row)) }, turn = true };
            int n = Bags(ff, row); if (n >= 0) t.detail.Add("warehouse", D(string.Format(UiText.Raw("You have {0}"), n)), n == 0 ? UiTheme.Bad : (Color?)null);
            return;
        }
        var p = FarmSim.Summarize(pick, GameSettings.PlowingRequired);
        var d = t.detail = new TableDetail { item = p.Planted ? p.mainCrop : "", icon = "poi_field", title = D(FarmFields.FieldName(pick) + "  ·  " + FcText.Area(pick.Area)) };
        if (p.Planted) { d.Bar("crop_generic", p.growth, UiTheme.Good); d.Add("warehouse", D(FieldOverlay.Kg(p.forecastKg))); }
        else if (!string.IsNullOrEmpty(pick.lastCrop)) d.Add("season", D(FcText.R("Last crop") + ": " + FcText.CropName(pick.lastCrop)));
        d.Bar("water", p.moisture, p.moisture < 0.25f ? UiTheme.Bad : UiTheme.Info);
        if (!string.IsNullOrEmpty(pick.pest)) d.Add("shop_pesticide", D(CropsData.Name(CropsData.Pest(pick.pest))), UiTheme.Bad);
        var acts = new List<string>(); for (int i = 0; i < PlantingPlanner.ActionCount; i++) acts.Add(D(PlantingPlanner.ActionName(i))); for (int i = 0; i < FieldActions.Count(pick); i++) acts.Add(D(FieldActions.Name(pick, i)));
        d.actions = acts.ToArray(); d.action = Mathf.Clamp(FieldsPage.FieldAction, 0, acts.Count - 1); d.turn = true;
    }

    private static string NextJob(FarmField f) { var tool = FieldDriver.BestTool(f); return tool == FieldTool.None ? "" : D(Tractor.ImplementName(FarmTools.ImplementOf(tool))); }

    private static string Sky(global::Weather w) => w == global::Weather.Rain ? "weather_rain" : w == global::Weather.Cloudy ? "weather_cloud" : w == global::Weather.Heatwave ? "weather_heat" : "weather_sun";

    private static void Weather(TablePage t)
    {
        var clock = WorldClock.Instance;
        if (clock == null) return;
        Cols(t, new[] { 3f, 3f, 2f, 2f }, "Day", "Weather", "By day", "At night");
        for (int i = 0; i <= clock.Forecast.Count; i++)
        {
            int day = clock.Day + i; var w = i == 0 ? clock.Weather : clock.Forecast[i - 1];
            var k = WorldClock.Temperature(i == 0 ? clock.Season : clock.SeasonOf(day), w);
            Row(t, "", Sky(w), i == 0 ? T("Today") : D(UiText.Raw("Day") + " " + day), D(Loc.Raw(w.ToString())), Mathf.RoundToInt(k.x) + "°", Mathf.RoundToInt(k.y) + "°");
        }
    }

    // ---------------------------------------------------------------- animals, prices, store, production

    private static void Animals(TablePage t, int sel)
    {
        var eco = EconomyManager.Instance; var pen = AnimalPen.Instance;
        if (eco == null) return;
        Cols(t, new[] { 4f, 2f, 2.6f, 2f }, "Animal", "In the pen", "Gives", "Ready");
        var here = MenuPages.AnimalsHere();
        foreach (var a in here)
        {
            float waiting = 0f; if (pen != null && pen.Waiting != null) pen.Waiting.TryGetValue(a.id, out waiting);
            var g = eco.Good(a.product);
            Row(t, a.id, "", D(EconomyManager.AnimalName(a)), eco.Owned(a.id) + " / " + a.max, D(g != null ? EconomyManager.GoodName(g) : a.product), waiting > 0.05f ? Cell(waiting.ToString("0.#"), UiTheme.Good) : "").dim = eco.Owned(a.id) == 0;
        }
        if (sel < 0 || sel >= here.Count) return;
        var d = t.detail = new TableDetail { item = here[sel].id, title = D(EconomyManager.AnimalName(here[sel])) };
        d.Add("shop_feed", D(Loc.Raw("Feed") + " " + N(eco.Feed)), eco.Feed < 1f ? UiTheme.Bad : (Color?)null);
        if (pen != null) { d.Bar("water", pen.WaterLevel); d.Bar("poi_barn", pen.Cleanliness); d.Bar("shop_medicine", pen.Health); }
    }

    private static void Prices(TablePage t, int sel)
    {
        var eco = EconomyManager.Instance; var m = MarketManager.Instance;
        if (eco == null || m == null) return;
        Cols(t, new[] { 3.6f, 2f, 3.2f, 1.8f }, "Goods", "Price", "Best place", "In store");
        var goods = eco.Data.goods;
        foreach (var g in goods)
        {
            float have = eco.Stored(g.id); bool wanted = m.Events.Exists(e => e.good == g.id);
            Row(t, g.id, "", D(EconomyManager.GoodName(g)), new TableCell { text = Price(m.Price(g.id)), trend = m.Trend(g.id, MarketManager.CentralId), color = UiTheme.Accent },
                Cell(D(MarketManager.PointName(m.Point(m.BestPoint(g.id)))), wanted ? UiTheme.Good : (Color?)null), have >= 0.5f ? N(have) : "");
        }
        if (sel < 0 || sel >= goods.Length) return;
        string id = goods[sel].id;
        var d = t.detail = new TableDetail { item = id, title = D(EconomyManager.GoodName(goods[sel])) };
        var pts = new List<SellPointDef>(); foreach (var pt in m.Points) if (MarketMath.Accepts(pt, id)) pts.Add(pt);
        pts.Sort((a, b) => m.NetPrice(id, b.id).CompareTo(m.NetPrice(id, a.id)));
        for (int i = 0; i < pts.Count && i < 3; i++) d.Add(i == 0 ? "medal_gold" : i == 1 ? "medal_silver" : "medal_bronze", D(MarketManager.PointName(pts[i]) + "  " + Price(m.NetPrice(id, pts[i].id))));
        d.actions = new[] { D(Loc.Raw("Sell at") + ": " + (m.Destination == "" ? Loc.Raw("best price") : MarketManager.PointName(m.Point(m.Destination)))) }; d.turn = true;
    }

    private static void Store(TablePage t)
    {
        var eco = EconomyManager.Instance; var m = MarketManager.Instance;
        t.empty = T("Nothing stored");
        if (eco == null) return;
        Cols(t, new[] { 4f, 2f, 2f, 2f }, "Goods", "In store", "Price", "Worth");
        foreach (var kv in FarmInfoScreen.StoredGoods())
        {
            var g = eco.Good(kv.Key); float price = m != null ? m.Price(g.id) : g.price;
            Row(t, g.id, "", D(EconomyManager.GoodName(g)), D(N(kv.Value) + " " + EconomyManager.Unit(g)), Price(price), Cell(N(kv.Value * price), UiTheme.Accent));
        }
        var truck = FarmTruck.Instance;
        if (truck != null && truck.CargoWeight > 0.05f) Row(t, "vehicle_truck", "", T("Truck cargo"), D(N(truck.CargoWeight) + " " + Loc.Raw("kg")), "", "");
        foreach (var c in eco.Data.fieldCrops) { int n = eco.Seeds(c.id); if (n > 0) Row(t, "", "seed_bag", D(Loc.Raw("Seeds") + ": " + FieldCropText.Name(c)), "×" + n, "", ""); }
        if (eco.Feed >= 0.5f) Row(t, "feed", "", T("Feed"), N(eco.Feed), "", "");
    }

    private static void Production(TablePage t, int sel, int action)
    {
        var plants = EconomyPages.Plants();
        t.empty = T("No production buildings in this game");
        Cols(t, new[] { 4f, 2.4f, 2f, 2.4f }, "Building", "State", "Output stock", "Cost per day");
        foreach (var p in plants)
        {
            var state = !p.owned ? Cell(N(p.def.price), UiTheme.Accent) : p.busy ? Cell(T("Working"), UiTheme.Good) : p.inStore.Count > 0 ? Cell(T("Waiting"), UiTheme.Warn) : (TableCell)T("Idle now");
            Row(t, p.def.id, "", D(EconomyPages.Name(p)), state, p.owned ? Bar(p.OutTotal / Mathf.Max(1f, p.def.outputCapacity), UiTheme.Accent) : "", N(p.def.dailyCost)).dim = !p.owned;
        }
        if (sel < 0 || sel >= plants.Count) return;
        var pick = plants[sel]; var eco = EconomyManager.Instance;
        var d = t.detail = new TableDetail { item = pick.def.id, title = D(EconomyPages.Name(pick)) };
        var ins = new List<string>(); foreach (var g in ProcessingYard.Inputs(pick)) ins.Add(EconomyManager.GoodName(eco?.Good(g)));
        var outs = new List<string>(); if (pick.def.recipes != null) foreach (var r in pick.def.recipes) { var g = eco?.Good(r.output); if (g != null && !outs.Contains(EconomyManager.GoodName(g))) outs.Add(EconomyManager.GoodName(g)); }
        string and = Loc.IsArabic ? "، " : ", ";
        d.Add("arrow_down", D(string.Join(and, ins.GetRange(0, Mathf.Min(2, ins.Count)).ToArray()) + (ins.Count > 2 ? " +" + (ins.Count - 2) : "")));
        d.Add("arrow_up", D(string.Join(and, outs.ToArray())));
        if (!pick.owned) { d.actions = new[] { T("Build") }; return; }
        d.Bar("warehouse", pick.InTotal / Mathf.Max(1f, pick.def.inputCapacity), UiTheme.Info); d.Bar("check", pick.OutTotal / Mathf.Max(1f, pick.def.outputCapacity), UiTheme.Accent);
        d.actions = new string[EconomyPages.ProductionActions.Length]; d.action = action;
        for (int a = 0; a < d.actions.Length; a++) d.actions[a] = D(Loc.Raw(EconomyPages.ProductionActions[a]) + (a == 3 ? ": " + Loc.Raw(pick.auto ? "on" : "off") : ""));
    }

    // ---------------------------------------------------------------- contracts, money, vehicles

    private static void Contracts(TablePage t, int sel)
    {
        var m = MarketManager.Instance;
        t.empty = T("No offers today");
        if (m == null) return;
        Cols(t, new[] { 4.6f, 1.6f, 1.8f, 2.2f }, "Job", "Days", "Done", "Pay");
        int today = WorldClock.Instance != null ? WorldClock.Instance.Day : 1, n = m.Contracts.Count + m.Offers.Count;
        for (int i = 0; i < n; i++)
        {
            var c = EconomyPages.ContractAt(i, out bool active);
            Row(t, c.Field() ? "" : c.good, c.Field() ? c.task == "Seeder" ? "implement_seeder" : c.task == "Harvester" ? "vehicle_harvester" : "implement_plow" : "", D(MarketManager.ContractWhat(c)),
                (active ? Mathf.Max(0, c.dueDay - today) : c.days).ToString(), active ? Bar(c.delivered / Mathf.Max(0.01f, c.amount), UiTheme.Good) : "", Cell(Pay(c), active ? UiTheme.Good : UiTheme.Accent));
        }
        var pick = EconomyPages.ContractAt(sel, out bool on);
        if (pick == null) return;
        var d = t.detail = new TableDetail { item = pick.Field() ? "" : pick.good, icon = pick.Field() ? "poi_field" : "", title = D(MarketManager.BuyerName(pick)) };
        d.Add("coins", D(Pay(pick) + (pick.reward > 0 || pick.unitPrice > 0f ? " " + Loc.Raw("SAR") : "")), UiTheme.Accent);
        if (pick.unitPrice > 0f && !pick.Field()) d.Add("sort", D(Price(pick.unitPrice) + " / " + EconomyManager.Unit(EconomyManager.Instance?.Good(pick.good))));
        if (pick.reward > 0 && pick.unitPrice > 0f) d.Add("plus", D(Loc.Raw("bonus") + " " + N(pick.reward)), UiTheme.Good);
        if (pick.penalty > 0) d.Add("flag", D(Loc.Raw("penalty") + " " + N(pick.penalty)), UiTheme.Bad);
        if (on) d.Bar("check", pick.delivered / Mathf.Max(0.01f, pick.amount), UiTheme.Good); else d.actions = new[] { T("Accept") };
    }

    private static string Pay(Contract c) => c.reward > 0 && c.unitPrice <= 0f ? N(c.reward) : c.unitPrice > 0f ? N(c.unitPrice * c.amount + c.reward) : "+" + Mathf.RoundToInt((c.bonus - 1f) * 100f) + "%";

    public const int FinanceDays = 4;
    private static TableCell Signed(int v) => v == 0 ? "" : Cell((v > 0 ? "+" : "-") + Mathf.Abs(v).ToString("N0"), v > 0 ? UiTheme.Good : UiTheme.Bad);

    /// <summary>One column per day (today last), one line per kind of income and cost, the totals underneath.</summary>
    private static void Finances(TablePage t)
    {
        var led = FinanceLedger.Instance;
        if (led == null) return;
        int today = FinanceLedger.Today; bool rtl = Loc.IsArabic;
        t.widths = new[] { 3f, 1.7f, 1.7f, 1.7f, 1.7f, 2f }; t.heads = new string[FinanceDays + 2]; t.heads[0] = ""; t.heads[FinanceDays + 1] = T("Season");
        for (int i = 0; i < FinanceDays; i++) { int day = today - FinanceDays + 1 + i; t.heads[i + 1] = i == FinanceDays - 1 ? T("Today") : day < 1 ? "" : D(Loc.Raw("Day") + " " + day); }
        System.Func<System.Func<int, int>, int, TableCell[]> line = (of, season) =>
        {
            var c = new TableCell[FinanceDays + 2];
            for (int i = 0; i < FinanceDays; i++) c[i + 1] = Signed(of(today - FinanceDays + 1 + i));
            c[FinanceDays + 1] = Signed(season);
            return c;
        };
        System.Action<string, string, TableCell[], bool> add = (icon, name, c, strong) => { c[0] = D(name); if (icon == "coins") for (int i = 1; i < c.Length; i++) if (string.IsNullOrEmpty(c[i].text) && !string.IsNullOrEmpty(t.heads[i])) c[i] = "0"; t.rows.Add(new TableRow { icon = icon, cells = c, strong = strong }); };
        foreach (var cat in Ledger.Categories) if (led.Used(cat)) { string k = cat; add(MoneyIcon(k), Ledger.Name(k), line(d => led.Net(d, k), led.SeasonNet(k)), false); }
        add("plus", Loc.Raw("Income"), line(d => led.DayIncome(d), led.SeasonIncomeTotal), true);
        add("minus", Loc.Raw("Expenses"), line(d => -led.DayExpense(d), -led.SeasonExpenseTotal), true);
        add("coins", Loc.Raw("Total"), line(d => led.DayIncome(d) - led.DayExpense(d), led.SeasonIncomeTotal - led.SeasonExpenseTotal), true);
        var bank = BankManager.Instance;
        if (bank != null && bank.Debt > 0) { var c = line(d => 0, 0); c[FinanceDays + 1] = Cell(bank.Debt.ToString("N0"), UiTheme.Bad); add("loan", Loc.Raw("Debt"), c, true); }
    }

    private static string MoneyIcon(string cat) => cat == Ledger.Sales || cat == Ledger.Rewards ? "coins" : cat == Ledger.Contracts ? "contract" : cat == Ledger.Production ? "poi_workshop" : cat == Ledger.Purchases ? "poi_shop"
        : cat == Ledger.Wages ? "worker" : cat == Ledger.Interest || cat == Ledger.Loans ? "loan" : cat == Ledger.Utilities ? "electricity" : cat == Ledger.Fuel ? "fuel" : cat == Ledger.Repairs ? "settings" : cat == Ledger.Fines ? "flag" : "money";

    private static void Stats(TablePage t)
    {
        var info = FarmInfoScreen.Instance; var eco = EconomyManager.Instance; var gm = GameManager.Instance; var mm = MissionManager.Instance; var clock = WorldClock.Instance; var sw = VehicleSwitcher.Instance;
        t.widths = new[] { 5f, 3f }; t.heads = null;
        System.Action<string, string, string> add = (icon, name, v) => Row(t, "", icon, T(name), Cell(D(v), UiTheme.Accent));
        if (info != null) add("coins", "Money earned", Money(info.MoneyEarned));
        if (gm != null) add("crop_wheat", "Harvested", N(gm.TotalHarvestKg) + " " + Loc.Raw("kg"));
        if (eco != null) add("warehouse", "In store", N(eco.StorageWeight) + " " + Loc.Raw("kg"));
        if (clock != null) add("calendar", "Days played", N(clock.Day));
        if (mm != null) add("journal", "Missions done", Mathf.Min(mm.DoneCount, mm.Missions.Length) + " / " + mm.Missions.Length);
        if (sw != null) add("vehicle_pickup", "Distance driven", (sw.TotalDistance / 1000f).ToString("0.0") + " " + Loc.Raw("km"));
        if (eco != null) { int n = 0; foreach (var a in eco.Data.animals) n += eco.Owned(a.id); add("animal_cow", "Animals", N(n)); }
        t.detail = new TableDetail { photo = Regions.Picture(Regions.CurrentId), title = GameModes.CurrentFarmName };
        var lvl = FarmLevel.Instance; if (lvl != null) { t.detail.Add("star", D(Loc.Raw("Farm level") + " " + lvl.Level)); t.detail.Bar("trophy", lvl.Progress, UiTheme.Accent); }
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static void Vehicles(TablePage t, int sel, int action)
    {
        var all = VehicleSwitcher.All(); var sw = VehicleSwitcher.Instance; var anchor = Minimap.Anchor(); var tractor = Tractor.Instance;
        Cols(t, new[] { 4f, 2f, 2f, 2f }, "Vehicle", "Fuel", "Condition", "Where");
        foreach (var v in all)
            Row(t, PictureId(v), ItemCard.IconFor("vehicle_" + v.Id), D(VehicleSwitcher.VehicleName(v)), Bar(v.Fuel / Mathf.Max(1f, v.fuelCapacity)), Bar(Mathf.Min(v.EngineCondition, v.TyreCondition)),
                v == Vehicle.Current ? Cell(T("in use"), UiTheme.Good) : anchor != null ? D(WorldMap.Metres(Vector3.Distance(Flat(anchor.position), Flat(v.transform.position)))) : "");
        foreach (var kind in MenuPages.Implements)
        {
            bool sold = ImplementYard.IsSold(kind);
            Row(t, kind.ToString().ToLowerInvariant(), GameHUD.ToolIcon(kind), D(Tractor.ImplementName(kind)), "", "", sold ? Cell(D(Money(ImplementYard.Price(kind))), UiTheme.Accent) : (TableCell)T(tractor != null && tractor.ActiveImplement == kind ? "on the tractor" : "parked")).dim = sold;
        }
        if (sel < 0 || sel >= t.rows.Count) return;
        var d = t.detail = new TableDetail { item = t.rows[sel].item, icon = t.rows[sel].icon, title = t.rows[sel].cells[0].text };
        if (sel < all.Count)
        {
            var v = all[sel]; var g = VehicleGarage.Instance; var own = g != null ? g.Of(v) : null;
            if (sw != null) d.Add("map", D((sw.Distance(v.Id) / 1000f).ToString("0.0") + " " + Loc.Raw("km")));
            if (v.CanCarry) d.Add("warehouse", D(N(v.CargoWeight) + " / " + N(v.CargoCapacity) + " " + Loc.Raw("kg")));
            if (Mathf.Min(v.EngineCondition, v.TyreCondition) < 0.8f) d.Add("poi_workshop", D(Loc.Raw("Repair") + " " + Money(v.RepairCost)), UiTheme.Warn);
            if (own != null) d.Add("coins", D(Loc.Raw("Sells for") + " " + N(g.SellValue(own))), UiTheme.Accent);
        }
        else
        {
            var kind = MenuPages.Implements[sel - all.Count];
            d.Add("sort", D(Tractor.ImplementWidth(kind).ToString("0.0") + " " + Loc.Raw("m")));
            bool lease = FieldLeases.Leased(kind);
            d.Add("coins", D(lease ? Loc.Raw("Leased") + " " + N(FieldLeases.DayFee(kind)) + " / " + Loc.Raw("day") : ImplementYard.IsSold(kind) ? Money(ImplementYard.Price(kind)) : Loc.Raw("Sells for") + " " + N(ImplementYard.SellValue(kind))), UiTheme.Accent);
        }
        var names = MenuPages.ActionsFor(sel); d.actions = new string[names.Length]; d.action = Mathf.Clamp(action, 0, names.Length - 1);
        for (int i = 0; i < names.Length; i++) d.actions[i] = T(names[i]);
    }

    /// <summary>Which picture a vehicle has: its catalogue entry, or the farm's own tractor and pickup.</summary>
    public static string PictureId(Vehicle v)
    {
        if (v is Tractor) return "farm_tractor";
        var own = VehicleGarage.Instance != null ? VehicleGarage.Instance.Of(v) : null;
        return own != null ? "vehicle_" + own.def.id : v is CombineVehicle ? "combine" : "farm_pickup";
    }

    // ---------------------------------------------------------------- help, long texts

    private static readonly string[] HelpIcons = { "home_menu", "vehicle_pickup", "implement_plow", "poi_field", "season", "animal_cow", "poi_market", "map", "poi_workshop", "vehicle_truck" };

    private static void Help(TablePage t, int sel)
    {
        int n = MenuPages.HelpTopics.GetLength(0);
        t.widths = new[] { 1f }; t.heads = null;
        for (int i = 0; i < n; i++) Row(t, "", HelpIcons[i % HelpIcons.Length], T(MenuPages.HelpTopics[i, 0]));
        if (sel >= 0 && sel < n) t.detail = new TableDetail { title = T(MenuPages.HelpTopics[sel, 0]), words = UiKit.Keycaps(Glyphs.Apply(T(MenuPages.HelpTopics[sel, 1]))) };
    }
    /// <summary>Enter on a help topic: nothing more to do when its text already stands beside the list.</summary>
    public static bool HelpAct(int row) => !TouchInput.Available && MenuFrame.ScreenUnits().x > 1300f;

    /// <summary>The long text of a page, shown on request ([F] / Y), or null when the page has none.</summary>
    public static string More(FarmInfoScreen.Page p, int sel)
    {
        if (p == FarmInfoScreen.Page.Help) return sel < 0 || sel >= MenuPages.HelpTopics.GetLength(0) ? null : "<b>" + T(MenuPages.HelpTopics[sel, 0]) + "</b>\n\n" + UiKit.Keycaps(Glyphs.Apply(T(MenuPages.HelpTopics[sel, 1])));
        if (p == FarmInfoScreen.Page.Stats) return FarmInfoScreen.DutiesText();
        if (p != FarmInfoScreen.Page.Fields) return null;
        var ff = FarmFields.Instance; int row = FieldRow(sel) - FieldsPage.SettingRows;
        if (ff == null || row < 0 || row >= ff.Fields.Count) return null;
        var f = ff.Fields[row]; var sb = new System.Text.StringBuilder("<b>" + D(FarmFields.FieldName(f)) + "</b>\n");
        foreach (var l in FieldsPage.FieldLines(f)) sb.Append('\n').Append(D(l));
        foreach (var l in PlantingPlanner.Lines(f, Mathf.Clamp(FieldsPage.FieldAction, 0, PlantingPlanner.ActionCount + FieldActions.Count(f) - 1))) sb.Append('\n').Append(D(l));
        return sb.ToString();
    }
}
