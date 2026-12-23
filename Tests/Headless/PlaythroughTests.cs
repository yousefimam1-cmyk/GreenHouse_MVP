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
    public static void OnlyLogic()
    {
        var keep = new HashSet<string> { "EconomyManager", "MissionManager", "MarketManager", "WorldClock", "FarmFields", "EventDirector", "AnimalPen", "HerdManager", "UtilityGrid",
            "IrrigationSystem", "WorkerManager", "Cropbed", "GreenhouseManager", "ProcessingYard", "DailyQuests", "OrchardManager", "TreeSlot", "CropCareManager", "AquaFarm", "HiveFarm", "Dovecote", "UIManager",
            "CampaignManager", "GameModeDirector", "FarmLevel", "BankManager", "LandOffice", "RoadsideStand", "SeasonalEvents", "Festivals", "GameManager", "FinanceLedger", "Villagers", "Friendship", "CropMastery" };
        foreach (var mb in FakeEngine.AllBehaviours().ToList()) if (!keep.Contains(mb.GetType().Name) && mb.enabled) mb.enabled = false;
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
            string g = MM.Current != null ? MM.Current.id : MM.AllDone ? "(all done)" : "(none)";
            if (g != LastGoal)
            {
                if (LastGoal != "") { GoalLog.Add(LastGoal + " " + (Minutes - goalSince).ToString("F0") + "min d" + Clock.Day); Log("goal", LastGoal + " done after " + (Minutes - goalSince).ToString("F1") + " min -> " + g); }
                LastGoal = g; goalSince = Minutes;
            }
            if (Clock.Day != lastDay) { lastDay = Clock.Day; MoneyByDay.Add(Eco.Money); NetByDay.Add(Eco.Money - (BankManager.Instance != null ? BankManager.Instance.Debt : 0)); if (Eco.Money == 0) Bankrupt++; Log("day", "money " + Eco.Money + " debt " + (BankManager.Instance != null ? BankManager.Instance.Debt : 0) + " level " + (FarmLevel.Instance != null ? FarmLevel.Instance.Level : 0) + " " + Clock.Season + " " + Clock.Weather); }
        }
    }

    public float GoalMinutes => Minutes - goalSince;

    // ------------------------------------------------------------------ jobs
    bool Buy(string id) { int p = Eco.PriceOf(id); if (p < 0 || p > Eco.Money) return false; bool ok = Eco.TryBuy(id); if (ok) Do("buy " + id + " for " + p, CShop); return ok; }

    public void Well() { foreach (var w in UnityEngine.Object.FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (!w.IsRunning) { w.Interact(); Do("start the well", CWalk); } }

    public int Optimize(int max = 99)
    {
        int n = 0;
        foreach (var gh in GameManager.Instance.Greenhouses)
            foreach (var t in new[] { ModuleType.Irrigation, ModuleType.Nutrient, ModuleType.Energy, ModuleType.ClimateControl })
                if (n < max && !gh.IsModuleOptimized(t)) { gh.OptimizeModule(t); n++; Do("optimize " + gh.name + " " + t, 5f); }
        return n;
    }

    public float HarvestBeds()
    {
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

    public void Tractor(FarmField f, FieldTool tool, string crop = null) { GameEvents.RaiseVehicleChanged(true); FC.Whole(f, tool, true, crop); if (FF.Tank.kg > 0.5f) FF.UnloadTank(); Do("tractor " + tool + " field " + f.id + (crop != null ? " " + crop : ""), CTractorPass); }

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
    bool FollowGoal()
    {
        var m = MM.Current; if (m == null) return false;
        string t = m.type; var f = FF.Fields[0];
        switch (t)
        {
            case "startWell": Well(); Pass(5f, false); return true;
            case "optimize": return Optimize(2) > 0;
            case "healthyGreenhouse": case "allHealthy": if (Optimize() == 0) Pass(3f, false); return true;
            case "harvestKg": if (HarvestBeds() > 0f) return true; return false;
            case "plantField": { if (FarmSim.Summarize(f).sown > 0) f = FF.Fields[1]; bool a = Hand(f); return Hand(f) || a; }
            case "harvestField": { if (!FF.Fields.Any(x => FarmSim.Summarize(x).sown > 0)) { string c = BestCrop() ?? "wheat"; if (!FF.HasAnySeed()) Buy("seed_" + c); } bool any = false; foreach (var x in FF.Fields.ToList()) if (FarmSim.Summarize(x).sown > 0 || FF.HasAnySeed()) any |= Hand(x); return any; }
            case "tractorPlow": Tractor(FF.Fields.OrderBy(x => FarmSim.Summarize(x).sown).First(), FieldTool.Plough); return true;
            case "tractorWork": Tractor(FF.Fields.OrderBy(x => FarmSim.Summarize(x).sown).First(), FieldTool.Cultivator); return true;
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
                if (c.Field()) { var imp = c.task == "Plow" ? FieldTool.Plough : c.task == "Seeder" ? FieldTool.Seeder : FieldTool.Harvester; var free = FF.Fields.FirstOrDefault(x => FarmSim.Summarize(x).sown == 0); if (imp == FieldTool.Plough && free != null) { Tractor(free, imp); return true; } return Fields(BestCrop(), true); }
                if (Eco.Stored(c.good) >= Mathf.Min(c.Left(), 60f)) { Sell(); return true; }
                if (c.good == "crops") return HarvestBeds() > 0f;
                return Fields(c.good, true);
            }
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
            case "buySponsorItem": { var e = ShopCatalog.Entries.Where(x => x.category == "Sponsors").OrderBy(x => x.price()).FirstOrDefault(); if (e != null) return Buy(e.id) || Earn(); return false; }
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
        if (who == "beginner") Beginner(); else if (who == "greedy") Greedy(); else Careless();
    }

    void Beginner()
    {
        if (FollowGoal()) return;
        // the goal is waiting for something: a new player keeps himself busy with what he already knows
        if (Pen()) return;
        Vents();
        if (Eco.StorageWeight >= Eco.TruckCapacity * 0.8f) { Sell(); return; }
        if (HarvestBeds() > 0f) return;
        if (Fields(MM.Current != null && MM.Current.type.StartsWith("harvest_") ? null : BestCrop(), false)) return;
        Pass(15f, true);
    }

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
        if (Fields(BestCrop(), true)) return;
        if (MM.Current != null && FollowGoal()) return;
        Pass(15f, true);
    }

    void Careless()
    {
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
    static void NewFarm(string region, Career.Start start, int seed)
    {
        UnityEngine.Random.R = new System.Random(seed); FieldPests.Rng = new System.Random(seed); if (HerdManager.Instance != null) HerdManager.Instance.Seed(seed); if (CropCareManager.Instance != null) CropCareManager.Instance.Rng = new System.Random(seed);
        GameMenu.Instance.StartCareer(region, start, Career.Economy.Normal);
        FakeEngine.Run(6f, 0.5f);
        Time.timeScale = 1f;
    }

    static void Boot()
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
        Console.WriteLine("first harvest " + bot.FirstHarvest.ToString("F1") + " min, first sale " + bot.FirstSale.ToString("F1") + ", first field harvest " + bot.FirstFieldHarvest.ToString("F1") + ", idle " + (100f * bot.IdleMin / bot.Minutes).ToString("F0") + "%, trips " + bot.Trips + ", decisions " + bot.Decisions + ", messages " + bot.Messages + ", broke mornings " + bot.Bankrupt);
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
        Console.WriteLine("Playthrough (a short career per player, both maps)");
    }
}
