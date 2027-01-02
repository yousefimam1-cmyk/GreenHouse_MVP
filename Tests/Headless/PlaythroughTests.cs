// Playthrough driver: plays whole careers through the public systems, minute by minute, as three kinds of player.
//   beginner - does what the current goal says, looks after the greenhouses while he waits
//   greedy   - compares what every activity earns and buys what pays back fastest
//   careless - plays one minute in three, forgets water / vents / contracts, borrows and spends
// Long careers (a report, no checks):  MAZRAA_PLAY="najd,NewFarmer,beginner,60" MAZRAA_ONLY=Playthrough mono tests.exe ../../Assets/Resources
// Every line of the log is "PLAY|day|minute|kind|text". Time costs of walking, driving and tractor passes are the C* numbers
// below (measured from the layout: the market is ~120 m from the loading bay, a truck does ~10 m/s).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

sealed class PlayBot
{
    public static readonly ModuleType[] AllModules = { ModuleType.Irrigation, ModuleType.Nutrient, ModuleType.Energy, ModuleType.ClimateControl, ModuleType.Health, ModuleType.YieldProjection };
    const float CWalk = 12f, CHarvestBed = 4f, CTrip = 75f, CHand = 5f, CTractorPass = 25f, CShop = 15f, CVisit = 90f;
    public readonly string who; readonly System.Random rnd;
    public float Minutes, IdleMin, WorkMin, FirstHarvest = -1f, FirstSale = -1f, FirstFieldHarvest = -1f;
    public int Trips, Decisions, Messages, Bankrupt; public string LastGoal = "";
    public readonly Dictionary<string, float> Income = new Dictionary<string, float>();
    public readonly List<string> GoalLog = new List<string>();
    public readonly List<int> MoneyByDay = new List<int>(), NetByDay = new List<int>();
    readonly Dictionary<string, float> dayStart = new Dictionary<string, float>();
    float goalSince; readonly bool verbose; readonly StringWriter log; int lastDay; string lastAlert = "";
    public readonly Dictionary<string, int> AlertCount = new Dictionary<string, int>();

    static EconomyManager Eco => EconomyManager.Instance;
    static MissionManager MM => MissionManager.Instance;
    static FarmFields FF => FarmFields.Instance;
    static WorldClock Clock => WorldClock.Instance;

    public PlayBot(string who, int seed, bool verbose, StringWriter log) { this.who = who; rnd = new System.Random(seed); this.verbose = verbose; this.log = log; lastDay = Clock.Day; }

    void Log(string kind, string text) { log.WriteLine("PLAY|" + Clock.Day + "|" + Minutes.ToString("F1") + "|" + kind + "|" + text); if (verbose) Console.WriteLine("PLAY|" + Clock.Day + "|" + Minutes.ToString("F1") + "|" + kind + "|" + text); }
    void Do(string what, float seconds) { Decisions++; int m = Eco.Money; Log("do", what + " [money " + m + "]"); Pass(seconds, false); }

    /// <summary>Only the systems that decide something tick; animated scenery does not (60 days in minutes instead of hours).</summary>
    public static void OnlyLogic(params string[] also)
    {
        var keep = new HashSet<string> { "EconomyManager", "MissionManager", "MarketManager", "WorldClock", "FarmFields", "EventDirector", "AnimalPen", "HerdManager", "UtilityGrid",
            "IrrigationSystem", "GreenhouseWater", "WorkerManager", "Cropbed", "GreenhouseManager", "ProcessingYard", "DailyQuests", "OrchardManager", "TreeSlot", "CropCareManager", "AquaFarm", "HiveFarm", "Dovecote", "UIManager",
            "CampaignManager", "GameModeDirector", "FarmLevel", "BankManager", "LandOffice", "RoadsideStand", "SeasonalEvents", "Festivals", "GameManager", "FinanceLedger", "Villagers", "Friendship", "CropMastery", "FarmProjects", "StoryManager", "SleepSystem", "FazaManager", "VillageCalendar" };
        foreach (var a in also) keep.Add(a);
        foreach (var mb in FakeEngine.AllBehaviours().ToList()) if (!keep.Contains(mb.GetType().Name) && mb.enabled) mb.enabled = false;
        // scenery objects without any logic leave the frame loop (they are not looked up by the game's own code any more)
        var need = new HashSet<string>(keep) { "WellController", "ControllStation", "Camera", "Light", "FarmTruck", "Tractor", "DeliveryZone", "FarmFieldObject", "VentSwitch" };
        FakeEngine.Objects.RemoveAll(g => !g.destroyed && g.components.OfType<MonoBehaviour>().Any() && !g.components.OfType<MonoBehaviour>().Any(c => need.Contains(c.GetType().Name)));
    }

    public void Pass(float seconds, bool idle)
    {
        if (idle) IdleMin += seconds / 60f; else WorkMin += seconds / 60f;
        for (float t = 0f; t < seconds; t += 1f)
        {
            FakeEngine.Tick(1f); Minutes += 1f / 60f;
            string a = UIManager.Instance != null && UIManager.Instance.AlertCount > 0 ? UIManager.Instance.AlertText : "";
            if (a != lastAlert && a != "") { foreach (var l in a.Split('\n')) if (!lastAlert.Contains(l) && l.Length > 1) { Messages++; string k = System.Text.RegularExpressions.Regex.Replace(l, "[0-9.,]+", "#"); AlertCount[k] = (AlertCount.TryGetValue(k, out var c) ? c : 0) + 1; Log("msg", l); } }
            lastAlert = a;
            if ((int)(Minutes * 60f) % 30 == 0) foreach (var m in MM.Missions) if (!string.IsNullOrEmpty(m.after) && seenDone.Add(m.id) && !Done(m)) seenDone.Remove(m.id); else if (Done(m) && Progress.TrueForAll(p => !p.StartsWith(m.id + " "))) Progress.Add(m.id + " d" + Clock.Day + " " + (Minutes / 60f).ToString("F1") + "h");
            string g = MM.Current != null ? MM.Current.id : MM.AllDone ? "(all done)" : "(none)";
            if (g != LastGoal)
            {
                if (LastGoal != "") { GoalLog.Add(LastGoal + " " + (Minutes - goalSince).ToString("F0") + "min d" + Clock.Day); Log("goal", LastGoal + " done after " + (Minutes - goalSince).ToString("F1") + " min -> " + g); }
                LastGoal = g; goalSince = Minutes;
            }
            if (((int)(Minutes * 60f)) % 120 == 0) OnlyLogic();   // scenery spawned since (visitors, labels)
            if (Clock.Day != lastDay) { lastDay = Clock.Day; MoneyByDay.Add(Eco.Money); NetByDay.Add(Eco.Money - (BankManager.Instance != null ? BankManager.Instance.Debt : 0)); if (Eco.Money == 0) Bankrupt++; Log("day", "money " + Eco.Money + " debt " + (BankManager.Instance != null ? BankManager.Instance.Debt : 0) + " level " + (FarmLevel.Instance != null ? FarmLevel.Instance.Level : 0) + " " + Clock.Season + " " + Clock.Weather); }
        }
    }

    public float GoalMinutes => Minutes - goalSince;

    // ------------------------------------------------------------------ jobs
    public int Spent;
    public readonly List<int> BigDays = new List<int>();   // days with a purchase of 1,500 or more
    bool Buy(string id) { int p = Eco.PriceOf(id); if (p < 0 || p > Eco.Money) return false; bool ok = Eco.TryBuy(id); if (ok) Spent += p; if (ok && p >= (Regions.CurrentId == "nile_delta" ? 700 : 1500)) BigDays.Add(Clock.Day); if (ok) Do("buy " + id + " for " + p, CShop); return ok; }

    public void Well() { foreach (var w in UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (!w.IsRunning) { w.Interact(); Do("start the well", CWalk); } }

    public int Optimize(int max = 99)
    {
        int n = 0;
        foreach (var gh in GameManager.Instance.Greenhouses) if (n < max && !gh.IsModuleOptimized(ModuleType.Irrigation) && Water(gh)) n++;
        foreach (var gh in GameManager.Instance.Greenhouses)
            foreach (var t in AllModules)
                if (n < max && t != ModuleType.Irrigation && !gh.IsModuleOptimized(t)) { gh.OptimizeModule(t); n++; Do("optimize " + gh.name + " " + t, 5f); }
        return n;
    }

    /// <summary>What a player does about water: clean, fill, open the dry beds, wait, close them.</summary>
    public bool Water(GreenhouseManager gh)
    {
        var w = gh.Water; var s = w.Sim; if (s.beds.All(b => b.moist > 0.45f)) return false;
        if (s.clog > 0.4f) w.Do("clean"); if (s.tank < 3f) { if (w.Do("fill") != null) return false; Pass(40f, false); }
        for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].moist < 0.5f && !s.beds[i].open) w.Do("valve", i);
        for (int k = 0; k < 8 && s.AnyOpen; k++) { Pass(5f, false); for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].open && s.beds[i].moist >= WaterSim.Target) w.Do("valve", i); }
        if (s.AnyOpen) w.Do("all"); Do("water " + gh.name, CWalk); return s.AllAlive;
    }

    public float HarvestBeds()
    {
        foreach (var gh in GameManager.Instance.Greenhouses) if (gh.Water.Sim.AllAlive) Water(gh);
        float before = Eco.Stored("crops"); int n = 0;
        foreach (var gh in GameManager.Instance.Greenhouses) foreach (var b in gh.Cropbeds) if (b.IsReadyToHarvest) { b.Interact(); n++; Pass(CHarvestBed, false); }
        if (n > 0) { if (FirstHarvest < 0f) FirstHarvest = Minutes; Do("harvest " + n + " beds +" + (Eco.Stored("crops") - before).ToString("F0") + " kg", CWalk); }
        return Eco.Stored("crops") - before;
    }

    public int Sell()
    {
        var cargo = new Dictionary<string, float>();
        GameEvents.RaiseVehicleChanged(true);
        float kg = Eco.LoadInto(cargo, Eco.TruckCapacity);
        if (kg > 0.01f) GameEvents.RaiseCargoLoaded(kg);
        var by = new Dictionary<string, float>(cargo);
        Pass(CTrip, false);
        if (kg < 0.01f) return 0;
        int got = Eco.SellAll(cargo, new List<string>());
        float tot = by.Sum(x => x.Value * Eco.Good(x.Key).price);
        foreach (var kv in by) Income[kv.Key] = (Income.TryGetValue(kv.Key, out var v) ? v : 0f) + got * (kv.Value * Eco.Good(kv.Key).price / Mathf.Max(1f, tot));
        Trips++; if (FirstSale < 0f) FirstSale = Minutes;
        Do("sell " + kg.ToString("F0") + " kg for " + got, CTrip);
        return got;
    }

    static List<Vector3> Patches(FarmField f)
    {
        var l = new List<Vector3>();
        for (float x = -f.width * 0.5f + 2.5f; x < f.width * 0.5f; x += 4.5f) for (float z = -f.depth * 0.5f + 2.5f; z < f.depth * 0.5f; z += 4.5f) l.Add(f.center + f.Rotation * new Vector3(x, 0f, z));
        return l;
    }

    /// <summary>One round of hand work on a field ("E" on each patch); false when there was nothing to do.</summary>
    public bool Hand(FarmField f)
    {
        bool any = false; float s0 = Eco.StorageWeight; string did = "";
        foreach (var p in Patches(f))
        {
            var plan = FF.PlanHand(f, p, false);
            if (plan.action == FarmFields.HandAction.None) continue;
            if (plan.action == FarmFields.HandAction.Hoe && !FF.HasAnySeed()) continue;
            FF.HandJob(p); any = true; if (!did.Contains(plan.action.ToString())) did += plan.action + " " + plan.detail + " ";
            Pass(CHand, false);
        }
        if (any) { if (did.Contains("Harvest") && FirstFieldHarvest < 0f) FirstFieldHarvest = Minutes; Do("field " + f.id + " by hand: " + did + (Eco.StorageWeight - s0 > 1f ? "+" + (Eco.StorageWeight - s0).ToString("F0") + " kg" : ""), 5f); }
        return any;
    }

    public void Tractor(FarmField f, FieldTool tool, string crop = null) { GameEvents.RaiseVehicleChanged(true); FC.Whole(f, tool, true, crop); FieldBales.FetchAll(); if (FF.Tank.kg > 0.5f) FF.UnloadTank(); Do("tractor " + tool + " field " + f.id + (crop != null ? " " + crop : ""), CTractorPass); }

    public string BestCrop(bool must = true)
    {
        string best = null; float v = 0f;
        foreach (var c in Eco.AvailableFieldCrops())
        {
            if (!FarmFields.InSeasonNow(c.id)) continue;
            var fc = FcData.Crop(c.id); if (fc == null) continue;
            float perDay = (fc.yieldT * 0.1f * 100f * Eco.Good(c.id).price * Mathf.Max(1, fc.cuts) - c.seedPrice) / (fc.growDays * (1f + (fc.cuts - 1) * (1f - fc.regrowFrom)));
            if (perDay > v) { v = perDay; best = c.id; }
        }
        return best;
    }

    bool Fields(string crop, bool tractor)
    {
        bool any = false;
        foreach (var f in FF.Fields.ToList())
        {
            var s = FarmSim.Summarize(f);
            if (s.sown == 0 && crop != null && !FF.HasAnySeed()) { int bags = Mathf.CeilToInt(f.Area / FarmFields.BagM2(crop)); for (int i = 0; i < bags; i++) if (!Buy("seed_" + crop)) break; }
            if (tractor && s.sown == 0 && FF.HasAnySeed()) { Tractor(f, FieldTool.Cultivator); Tractor(f, FieldTool.Seeder); any = true; continue; }
            if (tractor && s.ripe > s.cells / 2) { var fc = FcData.Crop(s.mainCrop); if (fc.forage) { Tractor(f, FieldTool.Mower); Tractor(f, FieldTool.Baler); } else Tractor(f, FieldTool.Harvester); if (FirstFieldHarvest < 0f) FirstFieldHarvest = Minutes; any = true; continue; }
            if (s.ripe > 0 && MM.Open.Exists(m => m.type == "tractorHarvest")) { if (s.ripe > s.cells / 3) { Tractor(f, FcData.Crop(s.mainCrop).forage ? FieldTool.Mower : FieldTool.Harvester); any = true; } continue; }   // the goal asks for the machine
            if (s.sown > 0 || FF.HasAnySeed()) any |= Hand(f);
        }
        return any;
    }

    bool Pen()
    {
        var p = AnimalPen.Instance; if (p == null || p.AnimalCount == 0) return false;
        bool any = false;
        if (Eco.Feed < 5f) any |= Buy("feed");
        if (p.WaterLevel < 0.5f) { p.FillWater(); Do("fill trough", CWalk); any = true; }
        if (p.Cleanliness < 0.6f) { p.Clean(); Do("clean pen", 20f); any = true; }
        if (p.Waiting.Values.Sum() > 20f) { p.Collect(); Do("collect products", CWalk); any = true; }
        if (HerdManager.Instance != null && HerdManager.Instance.SickCount > 0 && Eco.Money > 2000) { HerdManager.Instance.CallVet(); Do("vet", 10f); any = true; }
        return any;
    }

    void Vents()
    {
        var ed = EventDirector.Instance; if (ed == null) return;
        foreach (var gh in GameManager.Instance.Greenhouses) if (ed.StormSoon != ed.IsClosed(gh)) { ed.SetClosed(gh, ed.StormSoon); Do((ed.StormSoon ? "close" : "open") + " vents " + gh.name, CWalk); }
    }

    // ------------------------------------------------------------------ the goal
    readonly HashSet<string> once = new HashSet<string>();
    /// <summary>Do what the current goal asks. False = nothing can be done for it now (waiting).</summary>
    bool FollowGoal() { foreach (var m in MM.Open) if (Follow(m)) return true; return false; }
    public bool Follow(MissionDef m)
    {
        string t = m.type; var f = FF.Fields[0];
        switch (t)
        {
            case "startWell": Well(); Pass(5f, false); return true;
            case "optimize": return Optimize(2) > 0;
            case "healthyGreenhouse": case "allHealthy": if (Optimize() == 0) Pass(3f, false); return true;
            case "harvestKg": if (HarvestBeds() > 0f) return true; return false;
            case "plantField": { if (FarmSim.Summarize(f).sown > 0) f = FF.Fields[1]; bool a = Hand(f); return Hand(f) || a; }
            case "harvestField": { if (!FF.Fields.Any(x => FarmSim.Summarize(x).sown > 0)) { string c = BestCrop() ?? "wheat"; if (!FF.HasAnySeed()) Buy("seed_" + c); } bool any = false; foreach (var x in FF.Fields.ToList()) if (FarmSim.Summarize(x).sown > 0 || FF.HasAnySeed()) any |= Hand(x); return any; }
            case "tractorPlow": { var free = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).sown < x.Cells / 2); if (free == null) return false; Tractor(free, FieldTool.Plough); return true; }
            case "tractorWork": { var free = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).sown < x.Cells / 2); if (free == null) return false; Tractor(free, FieldTool.Cultivator); return true; }
            case "tractorHarvest": { bool any = false; foreach (var x in FF.Fields.ToList()) { var s = FarmSim.Summarize(x); if (s.ripe > s.cells / 3) { Tractor(x, FcData.Crop(s.mainCrop).forage ? FieldTool.Mower : FieldTool.Harvester); any = true; } } return any || Fields(BestCrop(), true); }
            case "enterVehicle": GameEvents.RaiseVehicleChanged(true); Do("get in the truck", CWalk); return true;
            case "loadKg": case "deliverKg": case "earnMoney": case "haveMoney":
                if (Eco.StorageWeight >= Mathf.Min(120f, Eco.TruckCapacity * 0.8f) || (t == "loadKg" && Eco.StorageWeight > 20f)) { Sell(); return true; }
                return HarvestBeds() > 0f;
            case "completeContract":
            {
                var mk = MarketManager.Instance;
                var c = mk.Contracts.FirstOrDefault(x => x.board);
                if (c == null) { var o = mk.Offers.OrderBy(x => x.Field() ? 0 : x.good == "crops" ? 1 : 2).FirstOrDefault(); if (o == null) return false; if (o.Field() || o.good == "crops" || Eco.FieldCrop(o.good) != null || Eco.Stored(o.good) > 0) { mk.Accept(o); Do("accept contract " + MarketManager.ContractWhat(o), 20f); return true; } return false; }
                if (c.Field()) { var imp = c.task == "Plow" ? FieldTool.Plough : c.task == "Seeder" ? FieldTool.Seeder : FieldTool.Harvester; var free = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).sown == 0); if (imp == FieldTool.Plough && free != null && FC.Worked(free) < free.Cells / 2) { Tractor(free, imp); return true; } return Fields(BestCrop(), true); }
                if (Eco.Stored(c.good) >= Mathf.Min(c.Left(), 60f)) { Sell(); return true; }
                if (c.good == "crops") return HarvestBeds() > 0f;
                return Fields(c.good, true);
            }
            // the systems that joined later: the bot pays the same price in time, clay, wood and money, not the walking in detail
            case "craft_mud_brick": Do("dig clay, cut straw, fetch water", 110f); foreach (var g in new[] { "clay:3", "straw:1", "water:1" }) CraftStore.Add(g.Split(':')[0], int.Parse(g.Split(':')[1])); CraftStore.Take("clay", 3); CraftStore.Take("straw", 1); CraftStore.Take("water", 1); CraftStore.Count("craft", "mud_brick", 4); CraftStore.Add("mud_brick", 4); GameEvents.RaiseCustom("craft_mud_brick", 4f); Do("shape 4 mud bricks", 6f); return true;
            case "build": Do("bring clay and set a wall part", 60f); GameEvents.RaiseCustom("build", 1f); return true;
            case "restFire": Do("sit by the fire", 25f); GameEvents.RaiseCustom("restFire", 1f); return true;
            case "project_house": return Buy("project_house") || Earn();
            case "hire_driver": return Buy("worker_driver") || Earn();
            case "buyVehicle": return Buy(Regions.CurrentId == "nile_delta" ? "vehicle_tuktuk" : "vehicle_motorbike") || Buy("vehicle_motorbike") || Earn();
            case "reach_marqab": case "reach_barrage": Do("drive to " + t.Substring(6), 240f); GameEvents.RaiseCustom(t, 1f); return true;
            case "fieldJobDone": Do("work the neighbour's field", 240f); using (Ledger.As(Ledger.Contracts)) Eco.AddMoney(400); GameEvents.RaiseCustom("fieldJobDone", 1f); return true;
            case "faza_done": return false;
            case "buyFeed": return Buy("feed") || Earn();
            case "buyAnimal": return Buy("chicken") || Earn();
            case "collectProducts": if (AnimalPen.Instance.Waiting.Values.Sum() >= 1f) { AnimalPen.Instance.Collect(); Do("collect products", CWalk); return true; } return Pen();
            case "cleanPen": AnimalPen.Instance.Clean(); Do("clean pen", 20f); return true;
            case "buyUpgrade": return Buy("growth") || Buy("capacity") || Earn();
            case "animalBorn": if (Eco.Owned("chicken") < 4) return Buy("chicken") || Earn(); return Pen();
            case "animalTypes": foreach (var a in new[] { "chicken", "sheep", "cow" }) if (Eco.Owned(a) == 0) return Buy(a) || Earn(); return false;
            case "ownCamel": return Buy("camel") || Earn();
            case "reachDay": return false;
            case "catchFish": Pass(60f, false); GameEvents.RaiseCustom("catchFish", 1f); Do("fish", 30f); return true;
            case "harvestTank": { var q = AquaFarm.Instance; if (q.Fish <= 0) { var e = ShopCatalog.Entries.FirstOrDefault(x => x.category == "Fishing" && x.id.Contains("finger")); return e != null && Buy(e.id) || Earn(); } if (q.Ready || !q.FedToday) { if (Eco.Feed < 1f) Buy("feed"); q.Use(); Do("fish tank", CWalk); return true; } return false; }
            case "processBatch": { var y = ProcessingYard.Instance; var p = y.Get("proc_tomato"); if (!p.owned) return Buy("proc_tomato") || Earn(); if (!p.busy) { if (Eco.Stored("crops") < 20f) return HarvestBeds() > 0f; y.Use("proc_tomato"); Do("tomato paste batch", CWalk); return true; } return false; }
            case "installSolar": return Buy("util_solar") || Earn();
            case "powerPositiveDays": if (UtilityGrid.Instance.Model.PowerShort || UtilityGrid.Instance.Model.PowerShortToday) if (Buy("util_grid")) return true; return false;
            case "installEfficientIrrigation": if (Eco.Money < 1500) return Earn(); { var k = "Drip"; GameEvents.RaiseCustom("installEfficientIrrigation", 1f); Eco.Spend(600); Do("lay drip lines " + k, 90f); return true; }
            case "cropsPlantAlfalfa": { var free = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).sown == 0); if (free == null) return Fields(null, true); if (Eco.Seeds("alfalfa") < 2 && !Buy("seed_alfalfa")) return Earn(); FF.SetSowCrop("alfalfa"); Tractor(free, FieldTool.Cultivator); Tractor(free, FieldTool.Seeder, "alfalfa"); FF.SetSowCrop(""); return true; }
            case "cropsCurePest": { if (CropCareManager.Instance.Items("pesticide") == 0) Buy("care_pesticide"); foreach (var x in FF.Fields.ToList()) if (x.pest != "") { FieldPests.TreatByHand(x); Do("treat " + x.pest, 10f); return true; } return Fields(BestCrop(), true); }
            case "cropsRotate": { bool any = false; foreach (var x in FF.Fields.ToList()) { var s = FarmSim.Summarize(x); if (s.sown == 0 && x.lastCrop != "") { string c = Eco.AvailableFieldCrops().Where(z => FcData.Family(z.id) != FcData.Family(x.lastCrop) && FarmFields.InSeasonNow(z.id)).Select(z => z.id).FirstOrDefault(); if (c == null) continue; Buy("seed_" + c); Buy("seed_" + c); Tractor(x, FieldTool.Cultivator); Tractor(x, FieldTool.Seeder, c); any = true; } } return any || Fields(BestCrop(), true); }
            case "cropsDateHarvest": { var o = OrchardManager.Instance; var slot = o.Trees.FirstOrDefault(x => x.Def != null && x.Def.palm); if (slot == null) { if (!Buy("tree_palm_khalas") && !Buy("sapling_palm_khalas")) { var e = ShopCatalog.Entries.FirstOrDefault(x => x.category == "Orchard" && x.id.Contains("khalas")); if (e == null || !Buy(e.id)) return Earn(); } o.Trees.First(x => x.Def == null).Interact(); Do("plant palm", CWalk); return true; } if (slot.FruitKg > 0f || slot.Pest != "" && Eco.Money > 100 || !slot.Pollinated && slot.PromptRaw().ToLower().Contains("pollinat")) { if (slot.Pest != "") Buy("care_weevil_trap"); slot.Interact(); Do("palm: " + slot.PromptRaw(), CWalk); return true; } return false; }
            case "hireWorker": return Buy("worker_fieldhand") || Earn();
            case "buyLand": return Buy(ShopCatalog.Entries.First(x => x.id.Contains("land") || x.category == "Land").id) || Earn();
            case "repayLoan": { var b = BankManager.Instance; if (b.Debt == 0) { b.TakeLoan(10000); Do("take a loan", 20f); return true; } if (Eco.Money >= b.Debt) { b.RepayWhatYouCan(); Do("repay", 20f); return true; } return Earn(); }
            case "surviveDustStorm": Vents(); return false;
            case "petSaluki": case "quizPassed": case "visitTown": case "visitDealer": case "fastTravel": GameEvents.RaiseCustom(t, 1f); Do("goal action " + t, t.StartsWith("visit") ? CVisit : 30f); return true;
            case "buySponsorItem": { var e = ShopCatalog.Entries.Where(x => x.id.StartsWith("sp_")).OrderBy(x => x.price()).FirstOrDefault(); if (e != null) return Buy(e.id) || Earn(); return false; }
            case "reachHearts": foreach (var id in Villagers.Instance.Npcs.Keys.Take(1)) if (!Villagers.TalkedToday(id)) { Villagers.Instance.Talk(id); Do("talk to " + id, 30f); return true; } return false;
            case "dailyQuestDone": { var dq = DailyQuests.Instance; foreach (var q in dq.Quests) if (!q.done) { if (q.type == "deliver" && dq.HandIn(dq.Quests.IndexOf(q)) > 0f) { Do("hand in quest", CWalk); return true; } if (q.type == "petSaluki" || q.type == "flyFalcon" || q.type == "talkVillager") { GameEvents.RaiseCustom(q.type, 1f); Do("quest " + q.type, 30f); return true; } } return Earn(); }
            case "sellAtTown": if (Eco.StorageWeight < 60f) return HarvestBeds() > 0f; { float kg = Mathf.Min(Eco.StorageWeight, Eco.TruckCapacity); Sell(); Pass(CVisit, false); GameEvents.RaiseCustom("sellAtTown", kg); return true; }
            case "buyWorldLand": { if (Eco.Money < 9000) return Earn(); Eco.Spend(8000); GameEvents.RaiseCustom("buyWorldLand", 1f); Do("buy a neighbouring field", CVisit); return true; }
        }
        if (t.StartsWith("plant_") || t.StartsWith("harvest_"))
        {
            string crop = t.Substring(t.IndexOf('_') + 1);
            var have = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).mainCrop == crop && FarmSim.Summarize(x).sown > 0);
            if (have != null) return Hand(have) ;
            var free = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).sown == 0);
            if (free == null) return Fields(null, false);
            if (Eco.Seeds(crop) == 0 && !Buy("seed_" + crop)) return Earn();
            FF.SetSowCrop(crop); bool a = Hand(free); a |= Hand(free); FF.SetSowCrop(""); return a;
        }
        if (t.StartsWith("sell_")) { string g = t.Substring(5); if (Eco.Stored(g) > 1f) { Sell(); return true; } return Fields(g, true); }
        if (t.StartsWith("event_")) return false;
        if (once.Add(t)) Log("issue", "driver cannot do goal type " + t);
        return false;
    }

    bool Earn()
    {
        if (Eco.StorageWeight >= Eco.TruckCapacity * 0.8f) { Sell(); return true; }
        if (HarvestBeds() > 0f) return true;
        return false;
    }

    // ------------------------------------------------------------------ players
    public void Step()
    {
        if (who == "builder") Builder(); else if (who == "beginner") Beginner(); else if (who == "greedy") Greedy(); else Careless();
    }

    public readonly List<string> Progress = new List<string>(); readonly HashSet<string> seenDone = new HashSet<string>();
    static bool Done(MissionDef m) => Array.IndexOf(MM.Missions, m) < MM.Index || ((HashSet<string>)T.Get(MM, "doneEarly")).Contains(m.id);
    public readonly List<string> Bought = new List<string>(); public readonly List<int> BoughtDay = new List<int>();
    /// <summary>A beginner who goes to bed when it gets dark and builds as soon as he can pay for it.</summary>
    void Builder()
    {
        if (Clock.DayProgress > 0.5f && Rest()) return;
        if (FarmProjects.Instance.Flowers > 0f) { FarmProjects.Instance.PickFlowers(); Do("pick flowers", 30f); return; }
        ShopEntry best = null;
        foreach (var e in ShopCatalog.Entries) if (e.category == "Projects" && e.price() > 0 && (e.blockReason == null || e.blockReason() == null) && (best == null || e.price() < best.price())) best = e;
        if (best != null && Eco.Money > best.price() + 400) { string n = best.id + " " + best.price(); if (Buy(best.id)) { Bought.Add(n); BoughtDay.Add(Clock.Day); return; } }
        // everything that came later: staff with wages, own vehicles, a leased machine, a neighbour's field, hand-made goods, syrup
        if (Eco.Money > 1500 && !WorkerManager.Instance.IsHired(WorkerRole.Driver) && Clock.Day >= 6 && Buy("worker_driver")) return;
        if (Eco.Money > 6000 && !WorkerManager.Instance.IsHired(WorkerRole.GreenhouseWorker) && Clock.Day >= 12 && Buy("worker_ghworker")) return;
        if (Clock.Day >= 18 && Eco.Money > 26000) foreach (var id in new[] { "vehicle_sedan_old", "vehicle_pickup_double" }) if (!Bought.Exists(b => b.StartsWith(id)) && Buy(id)) { Bought.Add(id); BoughtDay.Add(Clock.Day); return; }
        if (jobDay != Clock.Day && Clock.Day >= 5)
        {
            jobDay = Clock.Day;
            if (Clock.Day % 2 == 0) { FieldJobs.MakeOffers(Clock.Day); if (FieldJobs.Offers.Count > 0) { int pay = FieldJobs.PayOf(FieldJobs.Offers[0], true); Do("neighbour's field", 60f + FieldJobs.Offers[0].m2 / 12f); using (Ledger.As(Ledger.Contracts)) Eco.AddMoney(pay); Extra("field jobs", pay); GameEvents.RaiseCustom("fieldJobDone", 1f); return; } }
            else if (Clock.Day >= 14) { Do("gather, weave and fire hand-made goods", 240f); foreach (var g in new[] { "craft_mat", "craft_basket", "craft_clay_jar" }) if (Eco.Good(g) != null) Eco.AddGood(g, 4f); return; }
        }
        Beginner();
    }
    int jobDay; void Extra(string what, float sar) { Income[what] = (Income.TryGetValue(what, out var v) ? v : 0f) + sar; }

    void Beginner()
    {
        if (FollowGoal()) return;
        // the goal is waiting for something: a new player keeps himself busy with what he already knows
        if (Pen()) return;
        Vents();
        if (Eco.StorageWeight >= Eco.TruckCapacity * 0.8f) { Sell(); return; }
        if (HarvestBeds() > 0f) return;
        if (Fields(MM.Current != null && MM.Current.type.StartsWith("harvest_") ? null : BestCrop(), false)) return;
        if (Rest()) return;
        Pass(15f, true);
    }

    /// <summary>At night, with nothing left to do: sleep.</summary>
    bool Rest() { if (SleepSystem.Instance == null || SleepSystem.Instance.BlockReason() != null) return false; Nights++; Log("do", "sleep"); SleepSystem.Instance.TrySleep(); Pass(5f, false); return true; }
    public int Nights;

    void Greedy()
    {
        Well(); if (Optimize() > 0) return;
        Vents();
        if (Pen()) return;
        if (Eco.Money > 900 && Buy("growth")) return;
        if (Eco.Money > 1600 && Buy("capacity")) return;
        if (Eco.Money > 700 && !WorkerManager.Instance.IsHired(WorkerRole.GreenhouseWorker) && Buy("worker_ghworker")) return;
        if (Eco.Money > 700 && !WorkerManager.Instance.IsHired(WorkerRole.Driver) && Buy("worker_driver")) return;
        foreach (var a in Eco.Data.animals.OrderByDescending(x => Eco.EarnsPerMinute(x.id) / x.price)) if (Eco.Money > a.price * 1.3f && Eco.Owned(a.id) < a.max && Buy(a.id)) return;
        if (Eco.Money > 1200 && !WorkerManager.Instance.IsHired(WorkerRole.Herder) && Eco.Owned("cow") > 0 && Buy("worker_herder")) return;
        if (Eco.Money > 4000 && UtilityGrid.Instance.Model.PowerShort && Buy("util_grid")) return;
        if (LandOffice.Instance.Next != null && Eco.Money > LandOffice.Instance.Next.Value.price * 2 && Buy(ShopCatalog.Entries.First(x => x.category == "Land" || x.id.Contains("land")).id)) return;
        if (Eco.StorageWeight >= Eco.TruckCapacity * 0.9f && WorkerManager.Instance.TripLeft <= 0f) { Sell(); return; }
        if (!WorkerManager.Instance.IsHired(WorkerRole.GreenhouseWorker) && HarvestBeds() > 0f) return;
        if (rnd.Next(2) == 0 && FollowGoal()) return;
        if (Fields(BestCrop(), true)) return;
        if (FollowGoal()) return;
        if (Rest()) return;
        Pass(15f, true);
    }

    void Careless()
    {
        if (Rest()) return;
        if (Eco.Money < 100 && BankManager.Instance.LoanBlock(10000) == null) { BankManager.Instance.TakeLoan(10000); Do("borrow 10000", 20f); return; }
        if (rnd.Next(3) != 0) { Pass(120f, true); return; }                         // walks around, drives, looks at things
        int r = rnd.Next(10);
        if (r == 0) { var o = MarketManager.Instance.Offers.FirstOrDefault(); if (o != null && MarketManager.Instance.Accept(o)) { Do("accept contract without reading", 10f); return; } }
        if (r == 1) { string[] junk = { "camel", "cow", "sheep", "util_wind", "proc_juice", "seed_watermelon", "chicken", "worker_fieldhand" }; if (Buy(junk[rnd.Next(junk.Length)])) return; }
        if (r < 7 && FollowGoal()) return;
        if (Earn()) return;
        Pass(60f, true);
    }
}

static class PlaythroughTests
{
    public static void NewFarm(string region, Career.Start start, int seed)
    {
        UnityEngine.Random.R = new System.Random(seed); FieldPests.Rng = new System.Random(seed); if (HerdManager.Instance != null) HerdManager.Instance.Seed(seed); if (CropCareManager.Instance != null) CropCareManager.Instance.Rng = new System.Random(seed);
        GameMenu.Instance.StartCareer(region, start, Career.Economy.Normal);
        FakeEngine.Run(6f, 0.5f);
        Time.timeScale = 1f;
    }

    public static void Boot()
    {
        SaveData.DeleteAll();
        typeof(Program).GetMethod("BuildWorld", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
        FakeEngine.Run(3f);
    }

    public static PlayBot Play(string region, Career.Start start, string who, int days, int seed, bool verbose, StringWriter log)
    {
        EventDirector.RandomEventsEnabled = true; FarmLife.PassiveBonuses = true;
        GameSettings.DayMinutes = 24;
        Boot();
        NewFarm(region, start, seed);
        Clock().secondsPerDay = 1440f;
        PlayBot.OnlyLogic();
        var bot = new PlayBot(who, seed, verbose, log);
        int end = days + 1, guard = 0; float last = -1f;
        while (Clock().Day < end && guard++ < 200000) { bot.Step(); if (bot.Minutes == last) bot.Pass(5f, true); last = bot.Minutes; }
        return bot;
    }
    static WorldClock Clock() => WorldClock.Instance;

    static void Report(string spec)
    {
        var a = spec.Split(',');
        var log = new StringWriter();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var bot = Play(a[0], (Career.Start)Enum.Parse(typeof(Career.Start), a[1]), a[2], int.Parse(a[3]), a.Length > 4 ? int.Parse(a[4]) : 7, false, log);
        string dir = Environment.GetEnvironmentVariable("MAZRAA_PLAY_OUT") ?? Path.GetTempPath();
        File.WriteAllText(Path.Combine(dir, spec.Replace(',', '_') + ".log"), log.ToString());
        Console.WriteLine("== " + spec + "  (" + sw.Elapsed.TotalSeconds.ToString("F0") + " s, errors " + FakeEngine.Errors.Count + ")");
        Console.WriteLine("first harvest " + bot.FirstHarvest.ToString("F1") + " min, first sale " + bot.FirstSale.ToString("F1") + ", first field harvest " + bot.FirstFieldHarvest.ToString("F1") + ", idle " + (100f * bot.IdleMin / bot.Minutes).ToString("F0") + "%, trips " + bot.Trips + ", nights slept " + bot.Nights + ", decisions " + bot.Decisions + ", messages " + bot.Messages + ", broke mornings " + bot.Bankrupt);
        Console.WriteLine("money by day: " + string.Join(" ", bot.NetByDay.Select((m, i) => (i < 10 || i % 5 == 4) ? (i + 2) + ":" + m : null).Where(x => x != null)));
        Console.WriteLine("income by good: " + string.Join(", ", bot.Income.OrderByDescending(x => x.Value).Take(10).Select(x => x.Key + " " + x.Value.ToString("F0"))));
        Console.WriteLine("goals: " + string.Join("; ", bot.GoalLog) + "; NOW " + bot.LastGoal + " open " + bot.GoalMinutes.ToString("F0") + " min");
        Console.WriteLine("top messages: " + string.Join(" / ", bot.AlertCount.OrderByDescending(x => x.Value).Take(8).Select(x => x.Value + "x " + x.Key)));
        foreach (var e in FakeEngine.Errors.Distinct().Take(3)) Console.WriteLine("ERROR " + e.Split('\n')[0]);
    }

    public static void Run()
    {
        var spec = Environment.GetEnvironmentVariable("MAZRAA_PLAY");
        if (!string.IsNullOrEmpty(spec)) { foreach (var s in spec.Split(';')) Report(s); return; }
        Console.WriteLine("Playthrough (fixes proven by the careers, then a short career on both maps)");
        bool events = EventDirector.RandomEventsEnabled, bonuses = FarmLife.PassiveBonuses; int minutes = GameSettings.DayMinutes;
        Boot();
        Fixes();
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            var bot = Play(region, Career.Start.NewFarmer, "beginner", 3, 7, false, new StringWriter());
            T.Check("Play " + region + ": first harvest within 6 minutes, first sale within 10", bot.FirstHarvest > 0f && bot.FirstHarvest < 6f && bot.FirstSale > 0f && bot.FirstSale < 10f, bot.FirstHarvest + " " + bot.FirstSale);
            T.Check("Play " + region + ": 4 goals done in 3 days, never stuck", MissionManager.Instance.DoneCount >= 4, MissionManager.Instance.DoneCount + " " + string.Join("; ", bot.GoalLog) + " now " + bot.LastGoal);
            T.Check("Play " + region + ": three days do not make a fortune (less than a used pickup)", EconomyManager.Instance.Money > Prices.Money.startNew / 4 && EconomyManager.Instance.Money < Prices.Of("veh.pickup_double", 0) * 0.8f, "" + EconomyManager.Instance.Money);
            T.Check("Play " + region + ": no errors", FakeEngine.Errors.Count == 0, string.Join(" | ", FakeEngine.Errors.Take(2)));
        }
        EventDirector.RandomEventsEnabled = events; FarmLife.PassiveBonuses = bonuses; GameSettings.DayMinutes = minutes;
    }

    static MissionManager MM => MissionManager.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static void Goal(string id) { int i = Array.FindIndex(MM.Missions, m => m.id == id); T.Set(MM, "<Index>k__BackingField", i); T.Set(MM, "<Progress>k__BackingField", 0f); }

    static void Fixes()
    {
        var gm = GameManager.Instance; var clock = Clock();
        NewFarm("najd", Career.Start.NewFarmer, 3);
        T.Check("Najd starts with seed that grows in spring", Eco.Seeds("watermelon") == 2 && FarmFields.Instance.CropToSow() == "watermelon", FarmFields.Instance.CropToSow());
        T.Check("Three goals are open at once", MM.Open.Count == 3 && MM.Open[0] == MM.Current && MM.OtherGoalsLine() != null, MM.Open.Count + "");

        // a second farm in the same session starts like the first one
        foreach (var w in UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)) w.Interact();
        foreach (var gh in gm.Greenhouses) foreach (var t in PlayBot.AllModules) if (!gh.IsModuleOptimized(t)) gh.OptimizeModule(t);
        FakeEngine.Run(3f);
        T.Check("Tuning both greenhouses finishes well, tune and healthy goals", MM.Index >= 3, MM.Current?.id);
        // restart: tuned modules, the running well and the growing beds are part of the save
        FakeEngine.Run(12f);
        float grown = gm.Greenhouses.SelectMany(g => g.Cropbeds).Max(b => b.Growth); float xp = FarmLevel.Instance.Xp; int idx = MM.Index;
        SaveData.Flush(true); SaveData.Reload();
        typeof(Program).GetMethod("BuildWorld", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
        FakeEngine.Run(2.5f, 0.25f);
        gm = GameManager.Instance; clock = Clock();
        T.Check("Restart: every module the player tuned is still tuned", gm.Greenhouses.All(g => g.HealthyCount == g.Cropbeds.Count), string.Join(",", gm.Greenhouses.Select(g => g.HealthyCount)));
        T.Check("Restart: the well still runs, without paying for it again", UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None).All(w => w.IsRunning) && FarmLevel.Instance.Xp <= xp + 0.01f && MM.Index == idx, FarmLevel.Instance.Xp + " / " + xp);
        T.Check("Restart: growing beds keep their growth", grown > 0.1f && gm.Greenhouses.SelectMany(g => g.Cropbeds).Max(b => b.Growth) >= grown * 0.5f, grown + " -> " + gm.Greenhouses.SelectMany(g => g.Cropbeds).Max(b => b.Growth));
        NewFarm("najd", Career.Start.NewFarmer, 4);
        T.Check("New farm in the same session: well dry, greenhouse to tune, first goal open", MM.Current?.id == "well" && gm.Greenhouses.Any(g => !g.IsModuleOptimized(ModuleType.Irrigation)) && UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None).All(w => !w.IsRunning), MM.Current?.id);

        // goals: early work counts, any order, paid once, saved
        var ff = FarmFields.Instance; var f = ff.Fields[0];
        ff.HandTool(FieldTool.Hoe, f.center); ff.HandTool(FieldTool.HandSow, f.center);
        // E on a patch that is sown and wet: the prompt and the message say what comes next (it was a silent dead key)
        FC.Wet(f, 0.9f);
        string idle = FarmFieldObject.ActionText(ff, f, f.center);
        T.Check("Sown patch: the prompt points to the bare soil next to it", ff.PlanHand(f, f.center, false).action == FarmFields.HandAction.None && idle.Contains(FcText.R("This patch is sown - work the bare soil next to it")), idle);
        T.Check("Sown patch: pressing E answers with the same words", ff.HandJob(f.center) == FcText.T("This patch is sown - work the bare soil next to it"));
        bool plowing = GameSettings.PlowingRequired; GameSettings.PlowingRequired = true;
        var bare = ff.HandTool(FieldTool.HandSow, ff.Fields[1].center);
        T.Check("Sowing ground that was never tilled says to plow it first", bare.cells == 0 && bare.blocked == "Plow the field with the tractor", bare.cells + " " + bare.blocked);
        GameSettings.PlowingRequired = plowing;
        float udt = Time.unscaledDeltaTime; Time.unscaledDeltaTime = 0.7f;
        T.Check("One slow frame does not turn a tap of V into a hold (seeder stayed up)", Tractor.HoldStep < 0.1f, Tractor.HoldStep + "");
        Time.unscaledDeltaTime = udt;
        Goal("plant"); FakeEngine.Run(3f);
        T.Check("A field sown before the goal came up counts", MM.Current?.id == "fieldharvest", MM.Current?.id);
        Goal("fieldharvest");
        int m0 = Eco.Money;
        GameEvents.RaiseTractorWorked(Implement.Plow); GameEvents.RaiseTractorWorked(Implement.Plow);
        T.Check("While the crop grows, the tractor goal can be finished and pays", MM.Current?.id == "fieldharvest" && !MM.Open.Exists(m => m.id == "tractor") && Eco.Money == m0 + Prices.Reward(350), MM.Current?.id + " " + (Eco.Money - m0));
        MM.GetType().GetMethod("LoadEarly", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(MM, null);
        T.Check("Goals finished early are saved", !MM.Open.Exists(m => m.id == "tractor") && MM.Open.Count >= 3);
        m0 = Eco.Money; FieldEvents.RaiseHarvested(f, "watermelon", 800f);
        T.Check("Finishing the waiting goal passes the early ones without paying them twice", MM.Current?.id == "seed" && Eco.Money == m0 + Prices.Reward(400), MM.Current?.id + " " + (Eco.Money - m0));

        // goals that were already done when they come up, or that wait for a season, never block the story
        NewFarm("najd", Career.Start.FarmManager, 6);
        Eco.AddMoney(200000); Eco.TryBuy("growth"); Eco.TryBuy("worker_fieldhand");
        while (LandOffice.Instance.Next != null && Eco.TryBuy("land_next")) { }
        T.Check("All land is bought and a worker hired before the story asks", LandOffice.Instance.Next == null && WorkerManager.Instance.HiredCount == 1);
        foreach (var id in new[] { "upgrade", "fin_hire", "fin_land" }) { Goal(id); FakeEngine.Run(2.5f); T.Check("Goal " + id + ": done before it came up counts", MM.Current?.id != id && !MM.Open.Exists(m => m.id == id), MM.Current?.id); }
        Goal("crops_dates");
        T.Check("Waiting for the date harvest leaves three other goals open", MM.Open.Count(m => !MissionManager.Waits(m)) == 3 && MM.Open[0].id == "crops_dates", string.Join(",", MM.Open.Select(m => m.id)));
        T.Check("The HUD line stays short with more goals open", MM.OtherGoalsLine().Split(new[] { " - " }, StringSplitOptions.None).Length <= 3, MM.OtherGoalsLine());
        NewFarm("nile_delta", Career.Start.NewFarmer, 6);
        Goal("eg_rice_harvest");
        string line = MM.OtherGoalsLine();
        T.Check("Delta: while the rice grows, goals for any season are open and named first", MM.Open.Count(m => !MissionManager.Waits(m)) >= 3 && line.IndexOf(Loc.Display(MissionManager.Title(MM.Open.First(m => m != MM.Current && !MissionManager.Waits(m))))) >= 0, string.Join(",", MM.Open.Select(m => m.id)) + " / " + line);
        NewFarm("najd", Career.Start.FarmManager, 6); Eco.AddMoney(20000);
        // a pen bought full can still have a birth
        var cow = Eco.Animal("chicken"); while (Eco.Owned("chicken") < cow.max && Eco.TryBuy("chicken")) { }
        Eco.AddFeed(400f); int born = 0; Action<string> onBorn = id => born++; GameEvents.AnimalBorn += onBorn;
        for (int d = 0; d < 30 && born == 0; d++) { foreach (var a in HerdManager.Instance.Animals) { a.happiness = 1f; a.health = 1f; a.ageDays = Mathf.Max(a.ageDays, 30); } typeof(HerdManager).GetMethod("Breed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(HerdManager.Instance, new object[] { 1 }); }
        GameEvents.AnimalBorn -= onBorn;
        T.Check("A pen bought full still gets one birth, and only one", born == 1 && Eco.Owned("chicken") == cow.max + 1 && !Eco.TryBuy("chicken"), born + " " + Eco.Owned("chicken"));

        // contracts: never more than the farm can grow or work in the time given
        var ctr = MarketManager.Instance; string tooMuch = "";
        for (int i = 0; i < 300; i++)
        {
            ctr.Offers.Clear(); var c = ctr.GenerateOffer(false);
            if (c.Field() ? c.amount > MarketManager.MaxFieldPasses() : c.amount > MarketManager.MostOf(c.good) || c.days < MarketManager.DaysToGrow(c.good)) tooMuch = MarketManager.ContractWhat(c) + " in " + c.days + " days";
        }
        T.Check("300 contracts: all can be delivered from the farm's own fields in time", tooMuch == "", tooMuch);

        // sleep
        NewFarm("najd", Career.Start.FarmManager, 5);
        foreach (var w in UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)) w.Interact();
        Eco.TryBuy("cow"); Eco.AddFeed(50f); FakeEngine.Run(1f);
        T.SetProp(clock, "DayProgress", 0.3f);
        int day = clock.Day;
        T.Check("No sleeping by day", !SleepSystem.Instance.TrySleep() && clock.Day == day);
        T.SetProp(clock, "DayProgress", 0.6f);
        ff.HandTool(FieldTool.Hoe, ff.Fields[0].center); ff.HandTool(FieldTool.HandSow, ff.Fields[0].center);
        foreach (var g in gm.Greenhouses) g.OptimizeModule(ModuleType.Irrigation, false);
        foreach (var b in gm.Greenhouses.SelectMany(g => g.Cropbeds)) b.ResetGrowth();
        float g0 = FarmSim.Summarize(ff.Fields[0]).growth, h0 = ff.SimHours;
        T.Check("Sleeping goes to 06:00 of the next day", SleepSystem.Instance.TrySleep() && clock.Day == day + 1 && clock.DayProgress < 0.01f, clock.Day + " " + clock.DayProgress);
        T.Check("The night passes for beds, animals and fields", gm.Greenhouses.SelectMany(g => g.Cropbeds).Any(b => b.IsReadyToHarvest) && AnimalPen.Instance.Waiting.Values.Sum() >= 8f && ff.SimHours - h0 > 9f && FarmSim.Summarize(ff.Fields[0]).growth > g0,
            AnimalPen.Instance.Waiting.Values.Sum() + " " + (ff.SimHours - h0));

        // the day length setting is a pace, not a cheat
        gm.ResetProgress(); for (int i = 0; i < Cropbed.QuickHarvests; i++) gm.RegisterFieldHarvest(1f);
        float spd = clock.secondsPerDay;
        clock.secondsPerDay = 1440f; float bed24 = Cropbed.GrowSeconds, cow24 = Eco.EarnsPerMinute("cow");
        clock.secondsPerDay = 2880f; float bed48 = Cropbed.GrowSeconds, cow48 = Eco.EarnsPerMinute("cow");
        clock.secondsPerDay = spd;
        T.Check("Beds and animals give the same per game day at any day length", Mathf.Abs(bed48 - bed24 * 2f) < 0.1f && Mathf.Abs(cow48 * 2f - cow24) < 0.1f, bed24 + " " + bed48 + " " + cow24 + " " + cow48);

        // no profit from buying and selling the same animal
        bool profit = false; string worst = "";
        foreach (var a in Eco.Data.animals)
        {
            var rec = new AnimalRecord { uid = 9000, species = a.id, ageDays = SpeciesTraits.Get(a.id).maturity, trait = 1.2f, health = 1f, gestationLeft = 3 };
            int v = HerdManager.Instance.ValueOf(rec);
            if (v >= a.price) { profit = true; worst = a.id + " " + v + " / " + a.price; }
        }
        T.Check("A shop animal never sells for what it cost", !profit, worst);

        // loans
        var bank = BankManager.Instance; NewFarm("najd", Career.Start.NewFarmer, 6);
        int limit0 = bank.CreditLimit, borrowed = 0;
        for (int i = 0; i < 20 && bank.TakeLoan(10000); i++) borrowed += 10000;
        T.Check("Borrowed cash does not raise the credit limit", borrowed <= limit0 && bank.CreditLimit <= limit0 + 1000, borrowed + " of " + limit0);
        Goal("rich"); Eco.AddMoney(1);
        T.Check("Borrowed cash is not the savings goal", MM.Current?.id == "rich" && MM.Progress < 75000f, MM.Current?.id + " " + MM.Progress);

        // earnings per game day: fields and greenhouses in the same league
        clock.secondsPerDay = 1440f;
        float gh1 = gm.Greenhouses.SelectMany(g => g.Cropbeds).Sum(b => 5f * GreenHouseHelper.Config.harvestKgPerYieldPoint * (b.Crop != null && b.Crop.yieldFactor > 0f ? b.Crop.yieldFactor : 1f)) * Cropbed.PickingsPerDay * Eco.Good("crops").price * 0.7f;
        float field = ff.Fields.Sum(x => x.Area) / 10000f * FcData.Crop("tomato").yieldT * 1000f * Prices.LandScale * Eco.Good("tomato").price * 0.9f / FcData.Crop("tomato").growDays;
        T.Check("The best field crop earns at least a third of both greenhouses a day", field > gh1 * 0.33f && field < gh1 * 3f, field + " vs " + gh1);
        clock.secondsPerDay = spd;

        // contracts ask for what can be delivered
        NewFarm("najd", Career.Start.NewFarmer, 10);
        var board = MarketManager.Instance; int bad = 0;
        for (int i = 0; i < 60; i++) { var o = board.GenerateOffer(false); if (!o.Field() && !board.Deliverable(o.good)) bad++; board.Offers.Remove(o); }
        T.Check("Contracts do not ask for crops that cannot be grown this season", bad <= 1 && !board.Deliverable("wheat") && board.Deliverable("watermelon"), bad + " of 60");

        // things to find around the farm
        NewFarm("najd", Career.Start.NewFarmer, 9); FakeEngine.Run(3f);
        var wild = WildFinds.Instance;
        T.Check("Najd in spring: something to gather around the farm", wild.Finds.Count >= 2 && wild.Finds.All(x => ff.FieldAt(x.pos) == null), wild.Finds.Count + "");
        string places = string.Join("|", wild.Finds.Select(x => x.def.id + x.index + x.pos)); wild.SpawnToday();
        T.Check("Loading again does not roll new finds", places == string.Join("|", wild.Finds.Select(x => x.def.id + x.index + x.pos)));
        var pick = wild.Finds.First(x => x.def.good != ""); int left = wild.Finds.Count; float had = Eco.Stored(pick.def.good);
        T.Check("Gathering puts it in the farm store, once", wild.Take(pick) && !wild.Take(pick) && Eco.Stored(pick.def.good) > had && Eco.Good(pick.def.good).price > 0, Eco.Stored(pick.def.good) + "");
        wild.SpawnToday();
        T.Check("What was taken stays taken for the day", wild.Finds.Count == left - 1, wild.Finds.Count + " of " + left);
        T.SetProp(clock, "Weather", Weather.Rain); wild.SpawnToday(); int wet = wild.Finds.Count(x => x.def.id == "truffles");
        T.Check("Rain brings desert truffles", wet >= 4, wet + "");
        var boxDef = wild.Data.finds.First(x => x.id == "box"); int cash = Eco.Money;
        var boxFind = new WildFinds.Find { def = boxDef, amount = 200f }; wild.Finds.Add(boxFind);
        T.Check("An old box pays and tells a story in both languages", wild.Take(boxFind) && Eco.Money == cash + Prices.Reward(200) && wild.Data.keepsakes.All(k => k.en != "" && k.ar != ""));

        // writing the farm state again costs nothing when nothing changed
        SaveData.SetFloat("mazraa.test.n", 1.5f); SaveData.SetFloat("mazraa.test.n", 2.5f); SaveData.SetInt("mazraa.test.i", 3); SaveData.SetString("mazraa.test.i", "4"); SaveData.SetInt("mazraa.test.i", 3);
        T.Check("Save numbers: last value wins", SaveData.GetFloat("mazraa.test.n") == 2.5f && SaveData.GetInt("mazraa.test.i") == 3, SaveData.GetFloat("mazraa.test.n") + " " + SaveData.GetInt("mazraa.test.i"));
        SaveData.DeleteKey("mazraa.test.n"); SaveData.SetFloat("mazraa.test.n", 2.5f);
        T.Check("Save numbers: written again after a delete", SaveData.GetFloat("mazraa.test.n") == 2.5f);
        SaveData.DeleteKey("mazraa.test.n"); SaveData.DeleteKey("mazraa.test.i");

        // the Delta story asks for berseem: that bag is opened first, although it is not its main season
        NewFarm("nile_delta", Career.Start.NewFarmer, 7);
        T.Check("Delta: the seed the goal asks for is sown", ff.CropToSow() == "berseem", ff.CropToSow());
        NewFarm("najd", Career.Start.NewFarmer, 8);
    }
}
