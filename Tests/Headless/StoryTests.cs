// The people story (StoryManager), farm projects (FarmProjects) and the evening summary: every mission of both maps is played
// to its end through the same calls the player makes (walk or drive to the light, press [E], turn the page, answer).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class StoryTests
{
    static StoryManager S => StoryManager.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static WorldClock Clock => WorldClock.Instance;
    static readonly System.Reflection.PropertyInfo Cur = typeof(Vehicle).GetProperty("Current");

    public static void Farm(string region)
    {
        if (Vehicle.Current != null) Cur.SetValue(null, null);
        GameMenu.Instance.StartCareer(region, Career.Start.FarmManager, Career.Economy.Normal);
        FakeEngine.Run(6f, 0.5f); Time.timeScale = 1f; Clock.secondsPerDay = 1440f;
        PlayBot.OnlyLogic("StoryManager", "FarmProjects", "CampaignManager", "OpenWorld", "StarterAssetsInputs", "FarmTruck", "FazaManager", "VillageCalendar");
        FakeEngine.Run(2f, 0.25f);
    }
    static void Put(Vector3 p) { if (Vehicle.Current != null) Vehicle.Current.transform.position = p; else CozyFx.Player.position = p; }

    /// <summary>Play the step that is open now like a player would. False when it cannot be played.</summary>
    public static bool PlayStep(int answer, out string why)
    {
        why = ""; var s = S.Step; int at = S.StepIndex, done = S.Done; var mis = S.Current;
        if (s == null) { why = "no step"; return false; }
        if (s.when == "night") { T.SetProp(Clock, "DayProgress", 0.4f); FakeEngine.Run(0.6f, 0.2f); if (S.Things.Count > 0) { why = "night step is open by day"; return false; } T.SetProp(Clock, "DayProgress", 0.55f); }
        else T.SetProp(Clock, "DayProgress", 0.2f);
        FakeEngine.Run(0.6f, 0.2f);
        Vector3 to = S.Target;
        if (float.IsNaN(to.x) || (to - CozyFx.FarmStart).magnitude > 6000f) { why = "target outside the map"; return false; }
        if (s.kind == "drive")
        {
            Put(to); FakeEngine.Run(0.6f, 0.2f);
            if (S.StepIndex != at || S.Done != done || S.Current != mis) { why = "a drive step passed on foot"; return false; }
            var truck = UnityEngine.Object.FindAnyObjectByType<FarmTruck>(); Cur.SetValue(null, truck); Put(to); FakeEngine.Run(0.6f, 0.2f); Cur.SetValue(null, null);
        }
        else if (s.kind == "go") { Put(to); FakeEngine.Run(0.6f, 0.2f); }
        else
        {
            for (int guard = 0; guard < 40 && S.StepIndex == at && S.Done == done && S.Current == mis; guard++)
            {
                if (S.Things.Count == 0 && !S.AnimalFollows) { why = "nothing to press [E] on"; return false; }
                if (S.Things.Count > 0)
                {
                    var t = S.Things[0].GetComponent<CozyProp>();
                    if (string.IsNullOrEmpty(t.InteractionPrompt)) { why = "no prompt"; return false; }
                    Put(S.Things[0].transform.position); t.Interact();
                }
                for (int p = 0; p < 12 && S.Talking; p++) S.NextPage(answer);
                if (S.AnimalFollows) { Put(S.Target); FakeEngine.Run(0.6f, 0.2f); }
            }
        }
        if (S.StepIndex == at && S.Done == done && S.Current == mis) { why = "stuck on " + s.kind; return false; }
        return true;
    }

    public static void Reselect() { typeof(StoryManager).GetMethod("Select", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(S, null); T.Set(S, "timer", 0f); }
    /// <summary>Play the open favour or evening event to its end. Returns what went wrong, or "".</summary>
    public static string PlaySide(int answer)
    {
        string id = S.Side?.id, why = ""; if (id == null) return "no side job";
        for (int g = 0; g < 40 && S.Side != null && S.Side.id == id; g++) { FakeEngine.Run(0.6f, 0.2f); int st = S.StepIndex; if (!PlayStep(answer, out why) && S.Side != null) return id + " step " + st + ": " + why; }
        return S.Side == null || S.Side.id != id ? "" : id + " does not end";
    }

    static void PlayAll(string region, int answer)
    {
        Farm(region);
        T.Check("Story " + region + ": 20 missions, nothing on day 1", S.File != null && S.File.missions.Length == 20 && S.Current == null && S.Done == 0);
        T.SetProp(Clock, "Day", 60);
        string stuck = ""; int m0 = Eco.Money;
        for (int guard = 0; guard < 400 && !S.AllDone && stuck == ""; guard++)
        {
            string id = S.Mission.id; int st = S.StepIndex, before = S.Done; string why;
            FakeEngine.Run(3.2f, 0.4f);
            if (!PlayStep(answer, out why)) stuck = id + " step " + st + ": " + why;
            if (S.Done != before) FakeEngine.Run(0.5f, 0.25f);
        }
        T.Check("Story " + region + ": every mission can be finished (answer " + answer + ")", S.AllDone && stuck == "", stuck == "" ? S.Done + "" : stuck);
        int props = S.File.missions.Sum(m => Count(m.gift) + Count(answer == 1 ? m.giftA : m.giftB));
        T.Check("Story " + region + ": the gifts stand on the farm, none on a field", SaveData.GetString("mazraa.story.props").Split(';').Length == props && props >= 10, props + "");
        T.Check("Story " + region + ": pays, and buyers pay a little more (at most 10%)", Eco.Money > m0 + 5000 && SaveData.GetInt("mazraa.story.price", 0) >= 5, SaveData.GetInt("mazraa.story.price", 0) + "%");
        SaveData.Flush(true); SaveData.Reload();
        T.Set(S, "timer", 0f); typeof(StoryManager).GetMethod("Select", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(S, null);
        FakeEngine.Run(4f, 0.5f);
        T.Check("Story " + region + ": finished after loading the save, gifts rebuilt", S.AllDone && UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name.StartsWith("Farm prop ")) >= props);
        T.Check("Story " + region + ": no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }
    static int Count(string gift) => string.IsNullOrEmpty(gift) ? 0 : gift.Split(';').Count(g => g.StartsWith("prop:"));

    static void Data()
    {
        var kinds = new[] { "talk", "go", "drive", "find", "work", "lead", "give" }; string bad = ""; var ids = new HashSet<string>(); int choices = 0, races = 0, nights = 0, verbs = 0;
        foreach (var f in DataPacks.LoadAs<StoryFile>("Story"))
        {
            int day = 0;
            foreach (var m in f.missions.Concat(f.favours).Concat(f.commissions).Concat(f.events))
            {
                if (m == f.favours[0] || m == f.commissions[0] || m == f.events[0]) day = 0;
                if (!ids.Add(m.id)) bad += m.id + " twice; ";
                if (m.day < day || m.chapter >= f.chapters.Length) bad += m.id + " order; "; day = m.day;
                if (m.steps.Length < 2 || m.steps.Last().kind == "drive") bad += m.id + " too thin; ";
                if (m.steps[0].pace > 0f) bad += m.id + " starts with a race; ";
                if (string.IsNullOrEmpty(m.titleAr) || ArabicShaper.HasArabic(m.titleEn)) bad += m.id + " title; ";
                foreach (var g in new[] { m.gift, m.giftA, m.giftB }) foreach (var x in (g ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) if (!GiftOk(x)) bad += m.id + " gift " + x + "; ";
                foreach (var s in m.steps)
                {
                    if (!kinds.Contains(s.kind) || !Pair(s.textEn, s.textAr, true)) bad += m.id + " text; ";
                    if (s.kind == "talk" && (!Pair(s.sayEn, s.sayAr, true) || !Pair(s.nameEn, s.nameAr, true) || s.sayEn.Split('|').Length != s.sayAr.Split('|').Length)) bad += m.id + " talk; ";
                    if ((s.kind == "find" || s.kind == "work" || s.kind == "lead") && !Pair(s.verbEn, s.verbAr, true)) bad += m.id + " verb; ";
                    if ((s.kind == "find" || s.kind == "work") && !FarmProps.Make(s.prop, new GameObject("probe").transform)) bad += m.id + " prop " + s.prop + "; ";
                    if (!Pair(s.aEn, s.aAr, false) || !Pair(s.bEn, s.bAr, false) || !Pair(s.failEn, s.failAr, s.pace > 0f)) bad += m.id + " choice / fail; ";
                    if (!string.IsNullOrEmpty(s.aEn)) choices++; if (s.pace > 0f) races++; if (s.when == "night") nights++; if (s.kind != "talk") verbs++;
                }
            }
            foreach (var x in f.secrets) if (!Pair(x.textEn, x.textAr, true)) bad += x.id + "; ";
        }
        foreach (var g in GameObject.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "probe").ToList()) UnityEngine.Object.Destroy(g.gameObject);
        T.Check("Story data: 58 missions, both languages, every prop and gift exists", ids.Count == 58 && bad == "", bad);
        T.Check("Story data: choices, races and nights are in it", choices >= 7 && races >= 10 && nights >= 8 && verbs > 80, choices + " " + races + " " + nights + " " + verbs);
        bad = "";
        foreach (var d in FarmProjects.Instance.Data.projects) foreach (var s in d.stages) { if (!Pair(s.nameEn, s.nameAr, true) || !Pair(s.gainEn, s.gainAr, true)) bad += d.id + "; "; var o = new GameObject("probe2"); if (!FarmProps.Make(s.prop, o.transform)) bad += s.prop + "; "; UnityEngine.Object.Destroy(o); }
        T.Check("Projects: names, gains and buildings exist", bad == "", bad);
    }
    static bool Pair(string en, string ar, bool must) => string.IsNullOrEmpty(en) && string.IsNullOrEmpty(ar) ? !must : !string.IsNullOrEmpty(en) && !string.IsNullOrEmpty(ar) && !ArabicShaper.HasArabic(en) && ArabicShaper.HasArabic(ar);
    static bool GiftOk(string g)
    {
        var p = g.Split(':');
        switch (p[0])
        {
            case "prop": var o = new GameObject("probe"); bool ok = FarmProps.Make(p[1], o.transform); return ok;
            case "good": return Eco.Good(p[1]) != null;
            case "seeds": return Eco.Data.fieldCrops.Any(c => c.id == p[1]);
            case "animal": return Eco.Animal(p[1]) != null;
            case "hearts": return Villagers.Ids.Contains(p[1]);
            case "price": case "feed": int n; return int.TryParse(p[1], out n) && n > 0;
        }
        return false;
    }

    static void Race()
    {
        Farm("najd"); T.SetProp(Clock, "Day", 60); string why;
        while (S.Mission.id != "n_coffee") { FakeEngine.Run(3.2f, 0.4f); if (!PlayStep(1, out why)) break; }
        FakeEngine.Run(3.2f, 0.4f); PlayStep(1, out why); FakeEngine.Run(0.5f, 0.25f);
        float left = S.TimeLeft; T.Check("Race: there is a clock, with time to spare", S.Step.pace > 0f && left > 40f && left < 900f, left + "");
        FakeEngine.Run(left + 2f, 0.5f);
        T.Check("Race lost: back to the step before, nothing else lost", S.Mission.id == "n_coffee" && S.StepIndex == 0 && S.Done == 1, S.Mission.id + " " + S.StepIndex);
        // leave in the middle of a talk: the talk waits
        FakeEngine.Run(1f, 0.25f); S.Things[0].GetComponent<CozyProp>().Interact(); bool open = S.Talking; S.Panel.Close(); FakeEngine.Run(0.4f, 0.2f);
        T.Check("Closing a talk leaves it to do", open && !S.Talking && S.StepIndex == 0);
        T.Check("Story page in the campaign menu", CampaignManager.Instance.Overview().Contains("1/4"));
        int money = Eco.Money; T.Check("A hidden place pays once", Found("najd_meteor") && !S.OnSecret("najd_meteor") && !S.OnSecret("delta_sakia") && Eco.Money == money + Prices.Reward(4000));
        int far = S.Glint(); GameEvents.RaiseCustom("use_marqab_climb_tower", 1f); bool lit = S.Glints.Count == far; FakeEngine.Run(61f, 0.5f);
        T.Check("From the tower the hidden places glint for a minute (as far as this map reaches)", lit && far <= 3 && S.Glints.Count == 0, far + "");
        float load = Eco.TruckCapacity; Found("najd_truck_wreck"); Found("najd_old_well");
        T.Check("Hidden places give abilities: a bigger load, water by hand on restriction days", Mathf.Abs(Eco.TruckCapacity - load - 300f) < 0.01f && StoryManager.Skill("handwater"));
        for (int d = 0; d < 6; d++) { var plan = DaySummary.Plan(); T.Check("Day card: three different things for today (" + d + ")", plan.Count == 3 && plan.Distinct().Count() == 3, string.Join(" / ", plan)); T.SetProp(Clock, "DayProgress", 0.55f); SleepSystem.Instance.TrySleep(); FakeEngine.Run(1.5f, 0.5f); }
        GameMenu.Instance.StartCareer("nile_delta", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(3f, 0.5f);
        T.Check("A new farm on the other map starts its own story", S.File.region == "nile_delta" && S.Done == 0 && SaveData.GetString("mazraa.story.props", "") == "" && SaveData.GetInt("mazraa.story.price", 0) == 0);
    }

    static bool Found(string id) { GameEvents.RaiseCustom("secret_" + id, 1f); return SaveData.GetInt("mazraa.story.secret." + id, 0) == 1; }

    static void Projects()
    {
        Farm("najd"); var P = FarmProjects.Instance;
        Eco.AddMoney(2000000); if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(500000f);
        T.Check("Shop: this map's projects only", ShopCatalog.Entries.Any(e => e.id == "project_n_well") && !ShopCatalog.Entries.Any(e => e.id == "project_d_well"));
        float w0 = Eco.StorageWeight; Eco.AddGood("crops", 100f);
        T.Check("House stage: paid, a building site, no effect yet", Eco.TryBuy("project_house") && P.UnderConstruction("house") && P.Ready("house") == 0 && P.ReputationBonus == 0f && P.Standing("house") != null && !Eco.TryBuy("project_house"));
        Eco.TryBuy("project_shed"); Eco.TryBuy("project_flower");
        Clock.Sleep_(); FakeEngine.Run(2f, 0.5f);
        T.SetProp(Clock, "DayProgress", 0.46f); T.Check("The first stage is a roof: sleep opens at 17:00", P.Ready("house") == 1 && SleepSystem.CanSleepNow(Clock));
        Eco.TryBuy("project_house"); Clock.Sleep_(); FakeEngine.Run(2f, 0.5f);
        T.Check("The majlis stands and buyers pay 2% more", P.Ready("house") == 2 && !P.UnderConstruction("house") && Mathf.Abs(P.ReputationBonus - 0.02f) < 1e-4f, P.ReputationBonus + "");
        T.Check("Pallets: vegetables take half the truck", Mathf.Abs(FarmProjects.RoomOf("crops", 1f) - 0.5f) < 1e-4f && FarmProjects.RoomOf("milk", 1f) == 1f);
        var cargo = new Dictionary<string, float>(); Eco.AddGood("crops", 1000f); Eco.LoadInto(cargo, 100f);
        T.Check("Pallets: 200 kg on a 100 kg truck", Mathf.Abs(cargo.Where(k => k.Key == "crops").Sum(k => k.Value) - 200f) < 0.5f, cargo.Sum(k => k.Value) + "");
        float kg = P.Flowers; T.Check("Roses at dawn, picked once", kg > 0f && P.PickFlowers() && !P.PickFlowers() && Eco.Stored("rose") >= kg, kg + "");
        Eco.TryBuy("project_shed"); Clock.Sleep_(); FakeEngine.Run(2f, 0.5f);
        int m0 = Eco.Money; float have = Eco.Stored("crops"); FarmProjects.DriverSold(120f, 500); FarmProjects.DriverSold(80f, 300);
        string rep = P.EveningReport();
        T.Check("Evening: one summary for the driver's trips and the lorry", rep != null && rep.Split('\n').Length == 2 && Eco.Money > m0 && Eco.Stored("crops") < have && P.EveningReport() == null, rep);
        int bought = 0; for (int d = 0; d < 12; d++) { foreach (var e in ShopCatalog.Entries.Where(x => x.category == "Projects").ToList()) if (Eco.TryBuy(e.id)) bought++; Clock.Sleep_(); FakeEngine.Run(1.5f, 0.5f); }
        T.Check("Every stage of every project can be bought", P.Data.projects.Where(d => Regions.Allows(d.regions)).All(d => P.Ready(d.id) == d.stages.Length), bought + "");
        T.Check("The finished farm sells 18% better, never more", Mathf.Abs(P.ReputationBonus - 0.18f) < 1e-3f, P.ReputationBonus + "");
        var spots = P.Data.projects.Where(d => P.Standing(d.id) != null).Select(d => new { d.id, position = P.Standing(d.id).transform.position, d.radius }).ToList(); string clash = "";
        for (int i = 0; i < spots.Count; i++) { if (FarmFields.Instance.FieldAt(spots[i].position, 1f) != null) clash += spots[i].id + " on a field "; for (int k = 0; k < i; k++) if ((spots[i].position - spots[k].position).magnitude < spots[i].radius + spots[k].radius - 0.1f) clash += spots[i].id + "/" + spots[k].id + " "; }
        T.Check("Projects do not stand on a field or in each other", spots.Count == 8 && clash == "", spots.Count + " " + clash);
        int sum = P.Data.projects.Where(d => Regions.Allows(d.regions)).Sum(d => d.stages.Sum(s => s.price));
        T.Check("Projects are worth a long farm (400,000 to 650,000)", sum > 400000 && sum < 650000, sum + "");
        GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(3f, 0.5f);
        T.Check("A new farm has no projects", P.Paid("house") == 0 && P.Standing("house") == null && P.ReputationBonus == 0f && FarmProjects.RoomOf("crops", 1f) == 1f);
    }
    static void Sleep_(this WorldClock c) { T.SetProp(c, "DayProgress", 0.55f); SleepSystem.Instance.TrySleep(); }

    public static void Run()
    {
        Console.WriteLine("Story, projects, evening summary");
        bool ev = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false; FakeEngine.Errors.Clear();
        PlaythroughTests.Boot(); Data();
        PlayAll("najd", 1); PlayAll("nile_delta", 2); Race(); Projects();
        EventDirector.RandomEventsEnabled = ev;
    }
}

static class SpotTests
{
    // the new systems in the story: at the right place, old saves keep their mission, chapters keep theirs
    static void Progress()
    {
        var mm = MissionManager.Instance; var cm = CampaignManager.Instance;
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(1f, 0.25f);
            string pre = region == "najd" ? "p_" : "eg_p_"; var add = mm.Missions.Where(m => !string.IsNullOrEmpty(m.after)).ToList();
            T.Check("Progress " + region + ": 9 missions join crafting, building, projects, driver, vehicle, place, field job and faz'a", add.Count == 9 && add.All(m => m.id.StartsWith(pre) && ArabicShaper.HasArabic(m.titleAr) && ArabicShaper.HasArabic(m.descAr) && !ArabicShaper.HasArabic(m.descEn)), add.Count + "");
            T.Check("Progress " + region + ": each stands behind the mission it follows", add.All(m => Array.FindIndex(mm.Missions, x => x.id == m.id) > Array.FindIndex(mm.Missions, x => x.id == m.after)));
            var plain = mm.Missions.Where(m => string.IsNullOrEmpty(m.after)).Select(m => m.id).ToList(); string bad = "";
            for (int i = 0; i < plain.Count; i++)
            {   // a save of the old chain: only the number was kept
                SaveData.SetInt("mazraa.mission", i); SaveData.SetString("mazraa.missionId", ""); mm.GetType().GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(mm, null);
                if (mm.Current?.id != plain[i]) bad += i + " " + mm.Current?.id + "; ";
            }
            SaveData.SetInt("mazraa.mission", plain.Count); mm.GetType().GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(mm, null);
            T.Check("Progress " + region + ": every old save comes back to the same mission", bad == "" && mm.AllDone, bad);
            int from; int end; string heads = ""; for (int c = 0; c < cm.Chapters.Length; c++) { cm.Range(c, out from, out end); heads += (from < mm.Missions.Length ? mm.Missions[from].id : "-") + " "; if (end <= from || (from < mm.Missions.Length && mm.Missions[from].id != plain[cm.Chapters[c].fromMission - 1])) bad += c + " "; }
            T.Check("Progress " + region + ": chapters still begin with their own mission", bad == "", heads);
            mm.ResetChain();
        }
        Loc.SetLanguage(Language.Arabic); string delta = Loc.Raw("Hire a driver"); GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal); string najd = Loc.Raw("Hire a driver"); Loc.SetLanguage(Language.English);
        T.Check("One text, two dialects: Egyptian in the Delta, Gulf in Najd, English untouched", delta != najd && ArabicShaper.HasArabic(delta) && ArabicShaper.HasArabic(najd) && Loc.Raw("Hire a driver") == "Hire a driver", delta + " / " + najd);
    }

    static void Beds()
    {
        var g = GameManager.Instance.Greenhouses[0]; var bed = g.Cropbeds[0]; Vector3 c = Vector3.zero; foreach (var b in g.Cropbeds) c += b.transform.position; c /= g.Cropbeds.Count;
        T.Check("A bed is worked from inside its house, not through the wall", !InteractionController.OutsideHouse(c + Vector3.up * 1.6f, bed) && InteractionController.OutsideHouse(c + new Vector3(60f, 1.6f, 60f), bed));
    }

    public static void Run()
    {
        PlaythroughTests.Boot(); Beds(); Progress();
        GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(3f, 0.25f);
        var p = CozyFx.Player; Vector3 toField = FarmFields.Instance.Fields[0].center - p.position; toField.y = 0f;
        Vector3 see = Vector3.Lerp(FarmFields.Instance.Fields[0].center, GameManager.Instance.Greenhouses[0].transform.position, 0.6f) - p.position; see.y = 0f;
        T.Check("A new farm starts looking at the farm", Vector3.Angle(p.forward, see) < 2f, Vector3.Angle(p.forward, see) + "");
        Vector3 at = p.position + new Vector3(37f, 0f, -22f); p.position = at; p.rotation = Quaternion.Euler(0f, 123f, 0f); FakeEngine.Run(2.5f, 0.25f);
        SaveData.Flush(true); SaveData.Reload(); FakeEngine.Reset();
        typeof(Program).GetMethod("BuildWorld", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
        FakeEngine.Run(3f, 0.25f); p = CozyFx.Player; Vector3 d = p.position - at; d.y = 0f;
        T.Check("Loading puts you back where you saved, looking the same way", d.magnitude < 2.5f && Mathf.Abs(Mathf.DeltaAngle(p.eulerAngles.y, 123f)) < 2f, d.magnitude + " m " + p.eulerAngles.y);
        GameMenu.Instance.StartCareer("nile_delta", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(0.1f);
        var c = WorldClock.Instance; c.secondsPerDay = 1440f; T.SetProp(c, "Day", 1); c.BeginFirstEvening(); float p0 = c.DayProgress; FakeEngine.Run(60f, 1f);
        T.Check("First evening: golden light from 16:30, about 25 minutes to 18:00", p0 > 0.43f && (0.5f - p0) / ((c.DayProgress - p0) / 60f) > 1200f && (0.5f - p0) / ((c.DayProgress - p0) / 60f) < 1800f, p0 + " " + c.DayProgress);
        T.SetProp(c, "DayProgress", 0.51f); p0 = c.DayProgress; FakeEngine.Run(30f, 1f); T.Check("The night runs at the normal pace", c.DayProgress - p0 > 0.015f, c.DayProgress - p0 + "");
        T.Check("A new farm forgets the old spot", !SaveData.HasKey("mazraa.me.x"));
    }
}

static class FazaTests
{
    static FazaManager F => FazaManager.Instance; static StoryManager S => StoryManager.Instance; static EconomyManager Eco => EconomyManager.Instance; static WorldClock Clock => WorldClock.Instance; static FarmFields FF => FarmFields.Instance;
    static void Farm(string region, int done)
    {
        StoryTests.Farm(region);
        SaveData.SetInt("mazraa.story.at", done); SaveData.SetInt("mazraa.story.step", 0); StoryTests.Reselect();
        foreach (var id in Villagers.Ids) SaveData.SetInt("mazraa.cozy.v." + id + ".hearts", 0);
    }
    static void At(int day, float progress) { T.SetProp(Clock, "Day", day); T.SetProp(Clock, "DayProgress", progress); }

    static void One(string region)
    {
        Farm(region, 3); At(10, 0.6f); FakeEngine.Run(1.5f, 0.5f);
        T.Check("Faz'a " + region + ": closed before the pump of the neighbour is repaired", !F.Unlocked && !F.Call("harvest") && F.FirePlace == null);
        SaveData.SetInt("mazraa.story.at", 4); StoryTests.Reselect(); T.Check("Faz'a " + region + ": closed without a friend", !F.Unlocked);
        SaveData.SetInt("mazraa.cozy.v.neighbour.hearts", 2); FakeEngine.Run(1.5f, 0.5f);
        T.Check("Faz'a " + region + ": the fire stands when it opens", F.Unlocked && F.FirePlace != null);
        T.SetProp(Clock, "DayProgress", 0.3f); T.Check("Faz'a " + region + ": only after 18:00", F.BlockReason() == "Call from the fire after 18:00"); T.SetProp(Clock, "DayProgress", 0.6f);
        T.Check("Faz'a: jobs that make no sense are not offered", F.JobFits("harvest") && !F.JobFits("build") && !F.JobFits("storm"));
        // a ripe field, nobody else working
        var f = FF.Fields[0]; for (int i = 0; i < f.Cells; i++) { f.ground[i] = (byte)Ground.Sown; f.crop[i] = FcData.CropIndex("wheat"); f.Set(FieldLayer.Growth, i, 1f); f.Set(FieldLayer.Yield, i, 1f); f.Set(FieldLayer.Moisture, i, 0.8f); f.SetFlag(i, CellFlags.Withered, false); }
        int guests = FarmLevel.Instance != null && FarmLevel.Instance.Level >= 9 ? 6 : 3; int m0 = Eco.Money;
        T.Check("Faz'a " + region + ": called, coffee and bread are paid, once", F.Call("harvest") && !F.Call("harvest") && F.Coming.Count == guests && m0 - Eco.Money == Prices.Cost(guests * 40), F.Coming.Count + " " + (m0 - Eco.Money));
        At(11, 0.03f); FakeEngine.Run(1f, 0.25f); T.Check("Faz'a: nobody before 07:00", F.People.Count == 0);
        T.SetProp(Clock, "DayProgress", 0.0425f); FakeEngine.Run(0.5f, 0.25f); T.Check("Faz'a " + region + ": they are there at 07:00", F.People.Count == guests && F.People.All(p => p != null));
        m0 = Eco.Money; int ripe0 = Ripe(f); FakeEngine.Run(60f, 0.5f);
        // quit in the middle of the morning and come back
        int work = F.Work; typeof(FazaManager).GetMethod("Store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(F, null); SaveData.Flush(true); SaveData.Reload();
        typeof(FazaManager).GetMethod("OnRegion", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(F, new object[] { "" });
        FakeEngine.Run(1f, 0.25f); T.Check("Faz'a: loading in the morning brings them back to work", F.People.Count == guests && F.Work == work && F.Job == "harvest", F.People.Count + " " + F.Work + "/" + work);
        T.SetProp(Clock, "DayProgress", 3.02f / 24f); FakeEngine.Run(0.5f, 0.25f); T.Check("Faz'a: the tray is ready at 09:00", F.TrayReady);
        F.FirePlace.GetComponent<CozyProp>().Interact();
        foreach (var p in F.People.ToList()) { CozyFx.Player.position = p.transform.position; FakeEngine.Run(0.25f, 0.25f); }
        T.Check("Faz'a: everybody served in a minute", F.Served);
        for (int i = 0; i < 400 && Clock.DayProgress < FazaManager.Eleven - 0.001f; i++) FakeEngine.Run(0.5f, 0.5f);
        T.Check("Faz'a " + region + ": with you idle they finish 60% of the field by 11:00", ripe0 >= 30 && Ripe(f) <= ripe0 * 0.4f && Eco.Stored("wheat") > 20f, ripe0 + " -> " + Ripe(f) + ", " + Eco.Stored("wheat") + " kg, " + F.Work + " jobs");
        FakeEngine.Run(3f, 0.5f); T.Check("Faz'a: one mat, one meal, no wage", F.Ate && F.People.Count == guests && Eco.Money >= m0);
        FakeEngine.Run(33f, 0.5f); T.Check("Faz'a: they go home, each is owed a favour", F.People.Count == 0 && F.Job == "" && F.Owed.Count == guests, F.Owed.Count + "");
        T.SetProp(Clock, "DayProgress", 0.6f); T.Check("Faz'a: no new call while favours are open", F.BlockReason() == "They helped you - help one of them first" && !F.Call("harvest"));
        SleepSystem.Instance.TrySleep(); FakeEngine.Run(0.5f, 0.25f); SleepSystem.Instance.TrySleep(); T.SetProp(Clock, "DayProgress", 0.6f); SleepSystem.Instance.TrySleep(); FakeEngine.Run(1f, 0.25f);
        T.Check("Faz'a " + region + ": within days one of them calls you", S.Side != null && S.Side.id.Contains("f_"), S.Side == null ? "none on day " + Clock.Day : S.Side.id);
        string why = StoryTests.PlaySide(1); T.Check("Faz'a " + region + ": the favour can be done and is paid back", why == "" && F.Owed.Count == guests - 1, why + F.Owed.Count);
        At(18, 0.6f); T.Check("Faz'a: after one favour the next call goes out", F.BlockReason() == null, F.BlockReason());
        T.Check("Faz'a " + region + ": no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }
    static int Ripe(FarmField f) { int n = 0; for (int i = 0; i < f.Cells; i++) if (FarmSim.Ripe(f, i)) n++; return n; }

    // one straight line with the machine: nothing under it is missed, and a ripe field fills the store
    static void FieldPass()
    {
        Farm("najd", 0); var f = FF.Fields[0]; FC.Whole(f, FieldTool.Cultivator, true); Eco.AddSeeds("wheat", 5); FF.SetSowCrop("wheat");
        var t = Tractor.Instance; t.Attach(Implement.Seeder); if (!t.ImplementLowered) t.ToggleLower(); FakeEngine.Run(1.6f, 0.05f);
        Vector3 fw = f.Rotation * Vector3.forward, side = f.Rotation * Vector3.right; float w = FarmTools.Width(Implement.Seeder); FarmTools.ResetPass(t); t.transform.position = f.center;
        for (float z = -f.depth * 0.5f - 1f; z <= f.depth * 0.5f + 1f; z += 0.3f) FarmTools.TractorWork(t, Implement.Seeder, f.center + fw * z, 2.2f);
        int under = 0, hit = 0; for (int i = 0; i < f.Cells; i++) if (Mathf.Abs(Vector3.Dot(f.CellCenter(i) - f.center, side)) <= w * 0.5f - 0.05f) { under++; if (f.ground[i] == (byte)Ground.Sown) hit++; }
        T.Check("Field pass: one line of the seeder sows all it covers, half the field", hit >= under * 0.95f && under >= f.Cells * 0.4f, hit + " of " + under + " under " + w + " m, field " + f.Cells);
        FC.Whole(f, FieldTool.Seeder, true, "wheat"); for (int i = 0; i < f.Cells; i++) { f.Set(FieldLayer.Growth, i, 1f); f.Set(FieldLayer.Yield, i, 0.8f); }
        float s0 = Eco.StorageWeight; FC.Whole(f, FieldTool.Harvester, true); FF.UnloadTank();
        T.Check("Field pass: a ripe wheat field gives 60 kg or more", Eco.StorageWeight - s0 >= 60f, Eco.StorageWeight - s0 + "");
        foreach (var k in new[] { Implement.Plow, Implement.Cultivator, Implement.Seeder, Implement.Harvester }) { float lanes = Mathf.Ceil(10f / FarmTools.Width(k)), sec = lanes * (14f + 12f) / Mathf.Min(FarmTools.MaxSpeed(k), 8f / 3.6f); T.Check("Field pass: " + k + " needs a minute or less for the small field", sec <= 90f && lanes <= 3f, lanes + " lanes " + sec + " s"); }
    }

    static void Building()
    {
        Farm("najd", 4); SaveData.SetInt("mazraa.cozy.v.neighbour.hearts", 3); At(10, 0.6f); Eco.AddMoney(50000); FarmLevel.Instance.AddXp(3000f); Eco.TryBuy("project_house"); FakeEngine.Run(1.5f, 0.5f);
        T.Check("Faz'a: a building site makes 'raise the building' possible", F.JobFits("build") && F.Call("build"));
        SaveData.SetInt("mazraa.proj.house.day", 12);   // would be ready a day later
        At(11, 0.0425f); FakeEngine.Run(110f, 0.5f);
        T.Check("Faz'a: the neighbours finish the building the same morning", FarmProjects.Instance.Ready("house") == 1 && !FarmProjects.Instance.UnderConstruction("house"), F.Work + "");
    }

    static void Calendar()
    {
        var V = VillageCalendar.Instance;
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            Farm(region, 0); int markets = 0, nights = 0; for (int d = 1; d <= 60; d++) { if (VillageCalendar.IsMarketDay(d)) markets++; if (VillageCalendar.IsWaterNight(d)) nights++; }
            T.Check("Calendar " + region + ": 8 markets in 60 days, water nights only in the Delta", markets == 8 && (region == "najd" ? nights == 0 : nights >= 14), markets + " " + nights);
            At(14, 0.05f); FakeEngine.Run(1.5f, 0.5f); bool early = V.Ring != null; T.SetProp(Clock, "DayProgress", 0.1f); FakeEngine.Run(1.5f, 0.5f);
            T.Check("Market " + region + ": the ring stands from 08:00", !early && V.Ring != null);
            Eco.AddMoney(200000); int won = 0; string bad = ""; V.Ring.GetComponent<CozyProp>().Interact();
            for (int guard = 0; guard < 200 && V.Lot < 3; guard++)
            {
                int lot = V.Lot, had = Eco.Owned(V.Animal.id), money = Eco.Money; var a = V.Animal;
                if (!V.Raise()) { V.LetGo(); continue; }
                int bid = V.Bid; if (bid > a.price * 1.3f + 11) bad += a.id + " " + bid + "; ";
                V.Rival(); if (V.Lot != lot && Eco.Owned(a.id) == had + 1) { won++; if (money - Eco.Money != bid) bad += "paid " + (money - Eco.Money) + "; "; }
            }
            T.Check("Market " + region + ": three lots, bids end, never above 1.3 x value", V.Lot == 3 && bad == "" && won >= 1 && !V.Panel.IsOpen, won + " " + bad);
            T.SetProp(Clock, "DayProgress", 0.3f); FakeEngine.Run(1.5f, 0.5f); T.Check("Market " + region + ": gone after 12:00", V.Ring == null);
        }
        Farm("nile_delta", 0); At(16, 0.51f); FakeEngine.Run(1.5f, 0.5f);
        T.Check("Water night: Am Hassan waits at the field", S.Side != null && S.Side.id == "de_night");
        foreach (var f in FF.Fields) FC.Wet(f, 0.2f);
        string why = StoryTests.PlaySide(1); T.Check("Water night: four gates in order, every field drinks", why == "" && FF.Fields.All(f => f.Get(FieldLayer.Moisture, 3) > 0.9f), why);
        At(20, 0.51f); FakeEngine.Run(1.5f, 0.5f); bool open = S.Side != null; T.SetProp(Clock, "DayProgress", 0.6f); SleepSystem.Instance.TrySleep(); FakeEngine.Run(1f, 0.25f); T.Check("Water night missed: gone in the morning, nothing lost", open && S.Side == null);
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            Farm(region, 20); At(41, 0.1f); Eco.AddMoney(50000); var seen = new List<string>(); int longest = 0;
            for (int n = 0; n < 4; n++)
            {
                for (int d = 0; d < 4 && S.Commission == null; d++) Night();
                if (S.Commission == null) break;
                string id = S.Commission.id; int d0 = Clock.Day; why = "";
                for (int guard = 0; guard < 60 && S.Commission != null && S.Commission.id == id && why == ""; guard++)
                {
                    if (S.Side != null) S.DropSide();
                    if (S.Current == S.Commission) { Eco.AddGood("crops", 300f); Eco.AddGood("eggs", 60f); FakeEngine.Run(0.6f, 0.2f); StoryTests.PlayStep(1, out why); }
                    else Night();
                }
                if (why == "") seen.Add(id); else seen.Add(id + " " + why); longest = Mathf.Max(longest, Clock.Day - d0);
            }
            T.Check("After the story " + region + ": one season job after the other, each inside 10 days", seen.Distinct().Count() == 4 && seen.All(x => !x.Contains(" ")) && longest >= 3 && longest <= 10, string.Join(",", seen) + " " + longest);
        }
    }
    static void Night() { T.SetProp(Clock, "DayProgress", 0.6f); SleepSystem.Instance.TrySleep(); FakeEngine.Run(1f, 0.25f); }

    public static void Run()
    {
        Console.WriteLine("Faz'a, market day, water night, season jobs");
        bool ev = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false; FakeEngine.Errors.Clear();
        PlaythroughTests.Boot(); One("najd"); One("nile_delta"); FieldPass(); Building(); Calendar();
        EventDirector.RandomEventsEnabled = ev;
    }
}
