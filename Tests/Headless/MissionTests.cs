// Every mission source walked to its end on both maps: the goal chain (MissionManager), the people's side jobs (favours, season
// commissions, evening events) with save/load and cancel in the middle, and the marker on the step. MAZRAA_ONLY=Mission.
// (The main story is StoryTests, the families in the houses are HomeTests, faz'a is FazaTests.)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

static class MissionTests
{
    static MissionManager MM => MissionManager.Instance;
    static StoryManager S => StoryManager.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static WorldClock Clock => WorldClock.Instance;
    static readonly string[] Maps = { "najd", "nile_delta" };
    static bool Passed(MissionDef m) => Array.IndexOf(MM.Missions, m) < MM.Index || ((HashSet<string>)T.Get(MM, "doneEarly")).Contains(m.id);
    static bool Text(string en, string ar) => !string.IsNullOrEmpty(en) && !ArabicShaper.HasArabic(en) && !string.IsNullOrEmpty(ar) && ArabicShaper.HasArabic(ar);
    static void Reload(object o) { SaveData.Flush(true); SaveData.Reload(); o.GetType().GetMethod(o is StoryManager ? "Select" : "Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(o, null); }

    static string fazaWhy;
    static void Chain(string region)
    {
        EventDirector.RandomEventsEnabled = true;
        PlaythroughTests.Boot();
        GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(6f, 0.5f); Time.timeScale = 1f; Clock.secondsPerDay = 1440f;
        PlayBot.OnlyLogic("OpenWorld");
        var bot = new PlayBot("beginner", 7, false, new StringWriter());
        int paid = 0; GameEvents.MissionCompleted += m => paid += m.reward;
        var all = MM.Missions.ToList(); var stuck = new List<string>(); var bad = new List<string>(); string lost = "";
        foreach (var m in all) { if (!Text(m.titleEn, m.titleAr) || !Text(m.descEn, m.descAr)) bad.Add(m.id + " text"); if (m.reward <= 0 || m.target <= 0) bad.Add(m.id + " reward/target"); }
        T.Check($"Goals {region}: {all.Count} missions, each with both languages and a reward", all.Count > 30 && bad.Count == 0, string.Join(", ", bad));
        int n = 0;
        while (MM.Current != null && n++ < all.Count + 5)
        {
            var m = MM.Current;
            for (int k = 0; k < 60 && !Passed(m); k++)
            {
                if (Eco.Money < 100000) Eco.AddMoney(300000);
                if (FarmLevel.Instance != null && FarmLevel.Instance.Level < 9) FarmLevel.Instance.AddXp(5000f);
                if (!Farming(bot, m) && !bot.Follow(m)) Wait(m);
                bot.Pass(3f, false);
                if (!Passed(m) && k % 12 == 11) { T.SetProp(Clock, "Day", Clock.Day + 30); bot.Pass(3f, false); }   // another season
            }
            if (!Passed(m)) { stuck.Add(m.id + "(" + m.type + " " + MM.ProgressOf(m) + "/" + m.target + (m.type == "faza_done" ? " " + fazaWhy : "") + " job=" + FazaManager.Instance.Job + "/" + FazaManager.Instance.Day + " day=" + Clock.Day + " en=" + FazaManager.Instance.enabled + " sleep=" + SleepSystem.Instance.BlockReason() + " chick=" + Eco.Owned("chicken") + " pen=" + AnimalPen.Instance.AnimalCount + " storm=" + EventDirector.Instance.StormsSurvived + " last=" + FarmFields.Instance.Fields[0].lastCrop + "/" + FarmFields.Instance.Fields[0].plantedCrop + ")"); Force(m); }
            if (n % 7 == 3)
            {
                int i = MM.Index; float p = MM.Progress; var open = string.Join(",", MM.Open.Select(x => x.id + " " + MM.ProgressOf(x)));
                Reload(MM);
                var now = string.Join(",", MM.Open.Select(x => x.id + " " + MM.ProgressOf(x)));
                if (MM.Index != i || Mathf.Abs(MM.Progress - p) > 0.001f || now != open) lost += m.id + " [" + open + "] -> [" + now + "] ";
            }
        }
        T.Check($"Goals {region}: every mission can be finished", stuck.Count == 0, stuck.Count + ": " + string.Join(", ", stuck));
        T.Check($"Goals {region}: rewards were announced, progress survives save + load", MM.AllDone && paid > 0 && lost == "", lost);
        T.Check($"Goals {region}: no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }

    static void NextDay() { int d = Clock.Day; T.SetProp(Clock, "DayProgress", 0.55f); SleepSystem.Instance.TrySleep(); FakeEngine.Run(1.5f, 0.5f); if (Clock.Day == d) { T.SetProp(Clock, "DayProgress", 0.999f); FakeEngine.Run(6f, 0.5f); } }
    static IEnumerable<Vector3> Patches(FarmField f) { for (float x = -f.width * 0.5f + 1.5f; x < f.width * 0.5f; x += 2.5f) for (float z = -f.depth * 0.5f + 1.5f; z < f.depth * 0.5f; z += 2.5f) yield return f.center + f.Rotation * new Vector3(x, 0f, z); }
    static void Season(string crop) { for (int i = 0; i < 40 && !FarmFields.InSeasonNow(crop); i++) { T.SetProp(Clock, "Day", Clock.Day + 3); FakeEngine.Run(1.2f, 0.6f); } }
    static bool Farming(PlayBot bot, MissionDef m)
    {
        string t = m.type, crop = t.StartsWith("plant_") || t.StartsWith("harvest_") ? t.Substring(t.IndexOf('_') + 1) : t.StartsWith("sell_") && t != "sellAtTown" ? t.Substring(5) : null;
        bool cut = t == "harvestField" || t == "tractorHarvest" || t.StartsWith("harvest_") || t.StartsWith("sell_") && t != "sellAtTown";
        var ff = FarmFields.Instance;
        if (t == "sellAtTown" || t == "deliverKg" || t == "earnMoney" || t == "loadKg" || t == "completeContract" && MarketManager.Instance.Contracts.Any(c => c.board && !c.Field()))
        {
            var c = t == "completeContract" ? MarketManager.Instance.Contracts.First(x => x.board && !x.Field()) : null;
            Eco.AddGood(c != null ? c.good : "dates", c != null ? c.Left() : 400f); float kg = Mathf.Min(Eco.StorageWeight, Eco.TruckCapacity); bot.Sell(); if (t == "sellAtTown") GameEvents.RaiseCustom("sellAtTown", kg); return true;
        }
        if (t == "completeContract")
        {
            var mk = MarketManager.Instance; var c = mk.Contracts.FirstOrDefault(x => x.board);
            if (c == null) { var o = mk.Offers.FirstOrDefault(x => !x.Field()) ?? mk.Offers.FirstOrDefault(); if (o == null) { T.SetProp(Clock, "Day", Clock.Day + 1); FakeEngine.Run(2f, 0.5f); return true; } mk.Accept(o); return true; }
            foreach (var f in ff.Fields.ToList()) { bot.Tractor(f, FieldTool.Plough); GameEvents.RaiseTractorWorked(c.task == "Plow" ? Implement.Plow : c.task == "Seeder" ? Implement.Seeder : Implement.Harvester); }
            return true;
        }
        if (t == "animalBorn") { if (Eco.Owned("chicken") < 4) Eco.TryBuy("chicken"); var pen = AnimalPen.Instance; Eco.AddFeed(100f); pen.FillWater(); pen.Clean(); NextDay(); bot.Pass(120f, false); return true; }
        if (t == "buyLand") { Eco.TryBuy("land_next"); return true; }
        if (t == "harvestTank") { var q = AquaFarm.Instance; if (q.Fish <= 0) { var e = ShopCatalog.Entries.FirstOrDefault(x => x.category == "Fishing" && x.id.Contains("finger")); if (e != null) Eco.TryBuy(e.id); } Eco.AddFeed(20f); q.Use(); NextDay(); bot.Pass(30f, false); return true; }
        if (t == "processBatch") { var y = ProcessingYard.Instance; if (!y.Get("proc_tomato").owned) { Eco.TryBuy("proc_tomato"); return true; } if (!y.Get("proc_tomato").busy) { Eco.AddGood("crops", 100f); y.Use("proc_tomato"); } NextDay(); bot.Pass(240f, false); return true; }
        if (t == "cropsCurePest") { var f = ff.Fields[0]; Season("wheat"); if (FarmSim.Summarize(f).sown == 0) { Eco.AddSeeds("wheat", 20); ff.SetSowCrop("wheat"); bot.Tractor(f, FieldTool.Cultivator); bot.Tractor(f, FieldTool.Seeder, "wheat"); ff.SetSowCrop(""); } f.pest = "aphids"; Eco.TryBuy("care_pesticide"); FieldPests.TreatByHand(f); return true; }
        if (t == "cropsRotate") { var f = ff.Fields[0]; Season("wheat"); bot.Tractor(f, FieldTool.Plough); Eco.AddSeeds("wheat", 20); ff.SetSowCrop("wheat"); bot.Tractor(f, FieldTool.Cultivator); bot.Tractor(f, FieldTool.Seeder, "wheat"); for (int i = 0; i < 40 && FarmSim.Summarize(f).ripe < FarmSim.Summarize(f).cells / 2; i++) { f.pest = ""; foreach (var at in Patches(f)) ff.HandTool(FieldTool.WateringCan, at, 20f); ff.SimulateLong(48f); } bot.Tractor(f, FieldTool.Harvester); string c = null; for (int k = 0; k < 12 && c == null; k++) { c = Eco.AvailableFieldCrops().Where(z => FarmFields.InSeasonNow(z.id) && FcData.Rotation(FcData.Family("wheat"), FcData.Family(z.id)) > 1.001f).Select(z => z.id).FirstOrDefault(); if (c == null) { T.SetProp(Clock, "Day", Clock.Day + 10); FakeEngine.Run(1.2f, 0.6f); } } bot.Tractor(f, FieldTool.Plough); Eco.AddSeeds(c ?? "wheat", 20); ff.SetSowCrop(c); bot.Tractor(f, FieldTool.Cultivator); bot.Tractor(f, FieldTool.Seeder, c); ff.SetSowCrop(""); return true; }
        if (t == "surviveDustStorm") { Wait(m); return true; }
        if (t == "cropsDateHarvest") { var o = OrchardManager.Instance; var slot = o.Trees.FirstOrDefault(x => x.Def != null && x.Def.palm); if (slot == null) { var e = ShopCatalog.Entries.FirstOrDefault(x => x.id.Contains("khalas") || x.id.Contains("zaghloul")); if (e != null) Eco.TryBuy(e.id); o.Trees.First(x => x.Def == null).Interact(); return true; } if (slot.Pest != "") Eco.TryBuy("care_weevil_trap"); slot.Interact(); for (int d = 0; d < 8; d++) NextDay(); bot.Pass(30f, false); return true; }
        if (t == "money" || t == "haveMoney") return false;
        bool sow = t == "tractorPlow" || t == "tractorWork" || t == "plantField" || t.StartsWith("plant_") || t == "cropsPlantAlfalfa";
        if (!cut && !sow) return false;
        if (t == "cropsPlantAlfalfa") crop = "alfalfa";
        if (crop == null) { Season("wheat"); crop = bot.BestCrop() ?? "wheat"; }
        Season(crop);
        foreach (var f in ff.Fields.ToList())
        {
            bot.Tractor(f, FieldTool.Plough);
            if (t == "tractorPlow") continue;
            Eco.AddSeeds(crop, 20); ff.SetSowCrop(crop); bot.Tractor(f, FieldTool.Cultivator); bot.Tractor(f, FieldTool.Seeder, crop); ff.SetSowCrop("");
            if (!cut) continue;
            for (int i = 0; i < 40 && FarmSim.Summarize(f).ripe < FarmSim.Summarize(f).cells / 2; i++) { foreach (var x in ff.Fields) x.pest = ""; foreach (var at in Patches(f)) ff.HandTool(FieldTool.WateringCan, at, 20f); ff.SimulateLong(48f); }
            if (FcData.Crop(crop).forage) { bot.Tractor(f, FieldTool.Mower); bot.Tractor(f, FieldTool.Baler); } else bot.Tractor(f, FieldTool.Harvester);
        }
        if (t.StartsWith("sell_")) bot.Sell();
        return true;
    }
    // goals that only wait: do what the world does by itself after a while
    static void Wait(MissionDef m)
    {
        if (m.type == "dailyQuestDone")
        {   // today's quests depend on the day rolled: one of them is finished through the quest's own counting
            var dq = DailyQuests.Instance; var q = ((QuestState)T.Get(dq, "state")).quests.FirstOrDefault(x => !x.done);
            if (q == null) { T.SetProp(Clock, "Day", Clock.Day + 1); FakeEngine.Run(2f, 0.5f); }
            else typeof(DailyQuests).GetMethod("Add", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(dq, new object[] { q.type, q.target, q.good });
        }
        else if (m.type == "reachDay") T.SetProp(Clock, "Day", Mathf.Max(Clock.Day, (int)m.target));
        else if (m.type == "surviveDustStorm" || m.type.StartsWith("event_"))
        {
            var ed = EventDirector.Instance; if (ed.Active != null) ed.EndActive();
            string id = m.type.StartsWith("event_") ? m.type.Substring(6) : System.Array.Find(ed.Data.events, x => x.type == "haboob").id;
            var e = ed.Find(id); if (e == null) return;
            ed.StartNow(id); PlayBotVents(); for (int d = 0; d <= Mathf.Max(1, e.days); d++) { FakeEngine.Run(60f, 1f); NextDay(); }
        }
        else if (m.type == "powerPositiveDays") { Eco.TryBuy("util_grid"); NextDay(); }
        else if (m.type == "faza_done")
        {
            var f = FazaManager.Instance; SaveData.SetInt("mazraa.story.at", 20); StoryTests.Reselect(); foreach (var id in Villagers.Ids) SaveData.SetInt("mazraa.cozy.v." + id + ".hearts", 3); T.SetProp(Clock, "DayProgress", 0.55f); SaveData.SetInt("mazraa.faza.next", 0); SaveData.SetString("mazraa.faza.owed", "");
            if (f.Job == "" && !f.Call("water")) { fazaWhy = f.BlockReason(); return; }
            NextDay(); NextDay();
        }
    }
    static void PlayBotVents() { foreach (var gh in GameManager.Instance.Greenhouses) EventDirector.Instance.SetClosed(gh, true); }
    static void Force(MissionDef m) { GameEvents.RaiseCustom(m.type, m.target); FakeEngine.Run(0.5f, 0.25f); if (!Passed(m)) { typeof(MissionManager).GetMethod("SetProgress", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(MM, new object[] { m, m.target }); typeof(MissionManager).GetMethod("CheckDone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(MM, new object[] { m }); } }

    static void Sides(string region)
    {
        PlaythroughTests.Boot(); StoryTests.Farm(region);
        var cal = UnityEngine.Object.FindAnyObjectByType<VillageCalendar>(); if (cal != null) cal.enabled = false;
        T.SetProp(Clock, "Day", 60);
        var f = S.File; var jobs = f.favours.Concat(f.commissions).Concat(f.events).ToList(); var bad = new List<string>();
        var ended = new List<string>(); Action<string, bool> on = (id, ok) => { if (ok) ended.Add(id); }; StoryManager.SideEnded += on;
        int day = 60;
        foreach (var m in jobs)
        {
            foreach (var x in m.steps) { if (x.kind != "talk" && !Text(x.textEn, x.textAr)) bad.Add(m.id + " step text"); }
            if (!Text(m.titleEn, m.titleAr)) bad.Add(m.id + " title");
            if (m.money <= 0 && m.xp <= 0 && string.IsNullOrEmpty(m.gift) && string.IsNullOrEmpty(m.giftA)) bad.Add(m.id + " no reward");
            bool season = f.commissions.Contains(m);
            foreach (int answer in new[] { 1, 2 })
            {
                if (answer == 2 && m.steps.All(x => string.IsNullOrEmpty(x.aEn))) continue;
                StoryTests.Reselect();
                if (!S.StartSide(m.id)) { bad.Add(m.id + " does not start"); break; }
                ended.Clear(); string why = ""; int g = 0, money = Eco.Money; float xp = FarmLevel.Instance.Xp; bool loaded = false;
                for (; g < 30 && !ended.Contains(m.id) && why == ""; g++)
                {
                    T.SetProp(Clock, "Day", day += 15);   // a resting commission is ready again
                    T.SetProp(Clock, "DayProgress", 0.2f); FakeEngine.Run(0.6f, 0.2f);
                    if (S.Current == null || S.Current.id != m.id) { why = "not the job that is shown: " + S.Current?.id; break; }
                    if (S.Step.when != "night")
                    {   // the beacon and its map mark stand on the step
                        var beacon = GameObject.Find("Story beacon");
                        if (beacon == null) why = "no marker";
                        else if ((new Vector2(beacon.transform.position.x - S.Target.x, beacon.transform.position.z - S.Target.z)).magnitude > 0.5f) why = "marker not on the step";
                        else if (OpenWorld.Instance != null && OpenWorld.Instance.IsBuilt && !OpenWorld.Instance.HasGroundAt(S.Target)) why = "target off the map";
                        if (why != "") break;
                    }
                    if (!loaded && S.StepIndex > 0 && S.Step.pace <= 0f)
                    {
                        loaded = true; int at = S.StepIndex; Reload(S); T.Set(S, "timer", 0f); FakeEngine.Run(0.6f, 0.2f);
                        if (S.Current?.id != m.id || S.StepIndex != at) { why = "step lost on load " + at + " -> " + S.StepIndex; break; }
                    }
                    if (S.Step.kind == "give") { if (S.Step.good != "") Eco.AddGood(S.Step.good, S.Step.amount); else Eco.AddMoney(S.Step.money); }
                    if (!StoryTests.PlayStep(answer, out why) && ended.Contains(m.id)) why = "";
                }
                if (why != "" || !ended.Contains(m.id)) { bad.Add(m.id + ": " + (why != "" ? why : "does not end")); S.DropSide(); break; }
                if (m.money > 0 && Eco.Money <= money) bad.Add(m.id + " not paid");
            }
        }
        // half of a several-press step survives a load
        Func<StoryStep, bool> several = x => x.count > 1 && (x.kind == "find" || x.kind == "work") && x.when != "night" && x.pace <= 0f;
        var multi = jobs.FirstOrDefault(x => x.steps.Any(y => several(y)) && !f.commissions.Contains(x)) ?? jobs.FirstOrDefault(x => x.steps.Any(y => several(y)));
        StoryTests.Reselect();
        if (multi != null && S.StartSide(multi.id))
        {
            int want = Array.FindIndex(multi.steps, y => several(y)); string why;
            for (int g = 0; g < 12; g++) { T.SetProp(Clock, "Day", day += 15); FakeEngine.Run(0.6f, 0.2f); if (S.Current?.id != multi.id || S.StepIndex >= want) break; if (S.Step.kind == "give") Eco.AddGood(S.Step.good, S.Step.amount); StoryTests.PlayStep(1, out why); }
            T.SetProp(Clock, "DayProgress", 0.2f); FakeEngine.Run(0.6f, 0.2f); int n = S.Things.Count; S.Things[0].GetComponent<CozyProp>().Interact();
            Reload(S); T.Set(S, "timer", 0f); FakeEngine.Run(0.6f, 0.2f);
            if (S.StepIndex != want || (int)T.Get(S, "pressed") != 1 || multi.steps[want].kind == "find" && S.Things.Count != n - 1) bad.Add(multi.id + " loses a half-done step: step " + S.StepIndex + " pressed " + T.Get(S, "pressed") + " " + S.Things.Count + "/" + n);
            S.DropSide();
        }
        else Console.WriteLine("  (no several-press side job on this map)");
        // cancel in the middle: nothing stays locked
        var quick = f.favours[0]; S.StartSide(quick.id); S.DropSide(); FakeEngine.Run(1f, 0.25f);
        if (S.Side != null || !S.StartSide(f.favours[1 % f.favours.Length].id)) bad.Add("cancel leaves the side track locked");
        S.DropSide();
        StoryManager.SideEnded -= on;
        T.Check($"Side jobs {region}: {jobs.Count} favours, commissions and evenings finish, marked, saved, paid", bad.Count == 0, string.Join(" | ", bad.Distinct()));
        T.Check($"Side jobs {region}: no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }

    // ------------------------------------------------------------------ friendship: every villager to five hearts

    static void Friends(string region)
    {
        PlaythroughTests.Boot(); StoryTests.Farm(region);
        var fr = Friendship.Instance; var bad = new List<string>(); int day = 10;
        FakeEngine.Run(2f, 0.25f);
        foreach (var v in FarmLife.Data.villagers)
        {
            GameObject go;
            if (!fr.Npcs.TryGetValue(v.id, out go) || go == null) { bad.Add(v.id + " not in the world"); continue; }
            var prop = go.GetComponent<CozyProp>();
            if (prop == null || string.IsNullOrEmpty(prop.InteractionPrompt)) bad.Add(v.id + " no prompt");
            string loved = v.loves != null ? v.loves.FirstOrDefault(x => Eco.Good(x) != null) : null;
            if (!v.old && loved == null) bad.Add(v.id + " loves nothing that exists");
            int money = Eco.Money;
            for (int n = 0; n < 60 && fr.Hearts(v.id) < Villagers.MaxHearts; n++)
            {
                T.SetProp(Clock, "Day", ++day);
                if (prop != null) prop.Interact();
                if (!fr.PanelOpen) { bad.Add(v.id + " E opens nothing"); break; }
                string line = fr.Talk(v.id);
                if (string.IsNullOrEmpty(line)) { bad.Add(v.id + " says nothing"); break; }
                if (loved != null) { Eco.AddGood(loved, 1f); fr.Gift(v.id, loved); }
                fr.Close();
            }
            if (fr.Hearts(v.id) < Villagers.MaxHearts) bad.Add(v.id + " stops at " + fr.Hearts(v.id) + " hearts");
            if (v.events != null) foreach (var e in v.events) if (!fr.EventSeen(v.id, e.hearts)) bad.Add(v.id + " heart event " + e.hearts + " never comes");
        }
        var were = FarmLife.Data.villagers.Select(v => fr.Hearts(v.id)).ToList();
        SaveData.Flush(true); SaveData.Reload(); FakeEngine.Run(1f, 0.25f);
        if (!were.SequenceEqual(FarmLife.Data.villagers.Select(v => fr.Hearts(v.id)))) bad.Add("hearts lost on load");
        T.Check($"Missions {region}: every friendship can be filled, its events come and it survives a load", bad.Count == 0, string.Join(" | ", bad));
        if (region == "nile_delta")
        {
            var said = string.Join(" ", Enumerable.Range(1, 5).Select(h => Villagers.Line("buyer", h)));
            T.Check("Missions: the Delta buyer does not talk about Qassim", !said.Contains("Qassim") && !said.Contains("Buraidah"), said);
        }
        T.Check($"Missions {region}: friendship, no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }

    // ------------------------------------------------------------------ the co-op farm goal: all three kinds

    static void Goals(string region)
    {
        var g = CoopGoals.Instance; g.enabled = true; var net = new NetPair { mode = NetMode.Host }; NetSession.Register(net);
        var seen = new HashSet<CoopGoals.Kind>(); var bad = new List<string>(); int day = Clock.Day;
        try
        {
            for (int n = 0; n < 60 && seen.Count < 3; n++)
            {
                T.SetProp(Clock, "Day", ++day); FakeEngine.Run(0.3f, 0.1f);
                if (g.Day != day) { bad.Add("no goal on day " + day); break; }
                if (!seen.Add(g.Type)) continue;
                if (string.IsNullOrEmpty(g.Text()) || g.Reward <= 0 || g.Target <= 0) bad.Add(g.Type + " has no text, target or reward");
                Action<float> work = x => { if (g.Type == CoopGoals.Kind.Deliver) GameEvents.RaiseDelivered(x, 0); else if (g.Type == CoopGoals.Kind.Harvest) FieldEvents.RaiseHarvested(null, "", x); else FieldEvents.RaiseWorked(null, default(FieldTool), (int)x); };
                int money = Eco.Money; work(g.Target / 2);
                float half = g.Progress; SaveData.Flush(true); SaveData.Reload(); g.RestoreLocal(); FakeEngine.Run(0.3f, 0.1f);
                if (g.Progress != half || half <= 0f) bad.Add(g.Type + " half done lost on load: " + half + " -> " + g.Progress);
                money = Eco.Money; work(g.Target);
                if (!g.Done) bad.Add(g.Type + " does not finish: " + g.Progress + "/" + g.Target);
                if (Eco.Money - money != g.Reward) bad.Add(g.Type + " paid " + (Eco.Money - money) + " of " + g.Reward);
                money = Eco.Money; work(g.Target); SaveData.Flush(true); SaveData.Reload(); g.RestoreLocal(); FakeEngine.Run(0.3f, 0.1f); work(g.Target);
                if (Eco.Money != money || !g.Done) bad.Add(g.Type + " pays twice");
            }
            if (seen.Count < 3) bad.Add("only " + string.Join(",", seen));
        }
        finally { NetSession.Register(null); }
        T.Check($"Missions {region}: the co-op farm goal of every kind is reached, paid once and kept", bad.Count == 0, string.Join(" | ", bad));
    }

    public static void Run()
    {
        Console.WriteLine("Missions (every source, both maps)");
        bool ev = EventDirector.RandomEventsEnabled; int dm = GameSettings.DayMinutes; bool bonus = FarmLife.PassiveBonuses;
        foreach (var r in Maps) { FakeEngine.Errors.Clear(); EventDirector.RandomEventsEnabled = false; Sides(r); }
        foreach (var r in Maps) { FakeEngine.Errors.Clear(); Chain(r); }
        foreach (var r in Maps) { FakeEngine.Errors.Clear(); Friends(r); Goals(r); }
        EventDirector.RandomEventsEnabled = ev; GameSettings.DayMinutes = dm; FarmLife.PassiveBonuses = bonus;
    }
}
