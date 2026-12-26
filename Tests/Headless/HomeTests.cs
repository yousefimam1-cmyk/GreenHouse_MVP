// The families in the houses (HomeMissions): every house of both maps has one, every mission and every request is played to its
// end through the same calls the player makes, and every place one is sent to can be walked to. MAZRAA_ONLY=Home runs it alone.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class HomeTests
{
    static HomeMissions H => HomeMissions.Instance;
    static StoryManager S => StoryManager.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static WorldClock Clock => WorldClock.Instance;
    static readonly System.Reflection.PropertyInfo Cur = typeof(Vehicle).GetProperty("Current");
    static void Put(Vector3 p) { if (Vehicle.Current != null) Vehicle.Current.transform.position = p; else CozyFx.Player.position = p; }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static void Farm(string region)
    {
        if (Vehicle.Current != null) Cur.SetValue(null, null);
        GameMenu.Instance.StartCareer(region, Career.Start.FarmManager, Career.Economy.Normal); FakeEngine.Run(6f, 0.5f); Time.timeScale = 1f; Clock.secondsPerDay = 100000f;
        PlayBot.OnlyLogic("StoryManager", "HomeMissions", "OpenWorld", "FarmTruck", "FieldJobs", "AnimalRide", "StarterAssetsInputs", "FirstPersonController"); FakeEngine.Run(2f, 0.25f);
    }

    static bool Ride(bool on)
    {
        if (on == AnimalRide.Riding) return true; var ride = AnimalRide.Instance;
        if (!on) { T.Set(ride, "mount", null); T.Set(ride, "body", null); var was = GameObject.Find("test horse"); if (was != null) { AnimalBody.All.Remove(was.GetComponent<AnimalBody>()); UnityEngine.Object.Destroy(was); } ride.enabled = true; return true; }
        var h = new GameObject("test horse"); var m = typeof(AnimalRide).GetField("mount", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); m.SetValue(ride, h.transform); var b = h.AddComponent<AnimalBody>(); b.enabled = false; ride.enabled = false;
        typeof(AnimalBody).GetProperty("Species").SetValue(b, AnimalSpecies.Get("horse")); T.Set(ride, "body", b); return AnimalRide.Riding;
    }

    static readonly Dictionary<string, int> played = new Dictionary<string, int>();
    /// <summary>One step of the followed mission, like a player. "" when it moved on.</summary>
    static string Step(HomeMissions.Entry e)
    {
        var s = e.mission.steps[e.step]; int at = e.step; string id = e.id; Func<bool> moved = () => H.EntryOf(id) != e || e.step != at;
        T.SetProp(Clock, "DayProgress", s.when == "night" ? 0.4f : 0.2f); FakeEngine.Run(0.9f, 0.3f);
        if (s.when == "night") { if (S.Things.Count > 0 || S.Fox != null) return "open by day"; T.SetProp(Clock, "DayProgress", 0.55f); FakeEngine.Run(0.6f, 0.3f); }
        if (S.HomeMission != e.mission || S.Step != s) return "not the step that is shown";
        if (string.IsNullOrEmpty(S.WhoWaits()) || S.WhoWaits().Contains("{")) return "no line for the HUD";
        Vector3 to = S.Target; if (float.IsNaN(to.x) || !OpenWorld.Instance.HasGroundAt(to)) return "target outside the map";
        played[s.kind] = played.TryGetValue(s.kind, out var n) ? n + 1 : 1;
        switch (s.kind)
        {
            case "go":
                if (s.mount != "" && !AnimalRide.Riding) { Put(to); FakeEngine.Run(0.6f, 0.3f); if (moved()) return "passed on foot"; }
                if (s.mount == "any") { var truck = UnityEngine.Object.FindAnyObjectByType<FarmTruck>(); Cur.SetValue(null, truck); Put(to); FakeEngine.Run(0.6f, 0.3f); Cur.SetValue(null, null); }
                else { if (!Ride(true)) return "no horse"; Put(to); FakeEngine.Run(0.6f, 0.3f); if (at + 1 >= e.mission.steps.Length || e.mission.steps[at + 1].kind != "go") Ride(false); }
                break;
            case "photo": Put(to + new Vector3(500f, 0f, 0f)); GameEvents.RaiseCustom("photoTaken"); if (moved()) return "a photo from far away counts"; Put(to); GameEvents.RaiseCustom("photoTaken"); break;
            case "guard": Put(to); for (int i = 0; i < 900 && !moved(); i++) { if (S.Fox != null && i % 2 == 0) Put(S.Fox.transform.position); else Put(to); FakeEngine.Run(0.2f, 0.1f); } break;
            case "job": FakeEngine.Run(1.2f, 0.3f); if (FieldJobs.Active == null) return "no field job started"; if (FieldJobs.Active.tool.ToString() != s.good) return "wrong tool"; FieldJobs.End(1f); break;
            default:
                for (int g = 0; g < 20 && !moved(); g++)
                {
                    if (s.kind == "give") Eco.AddGood(s.good, s.amount);
                    if (S.Things.Count > 0) { var t = S.Things[0].GetComponent<CozyProp>(); if (string.IsNullOrEmpty(t.InteractionPrompt)) return "no prompt"; Put(S.Things[0].transform.position); t.Interact(); }
                    else if (!S.AnimalFollows) return "nothing to press [E] on";
                    for (int p = 0; p < 12 && S.Talking && !moved(); p++) S.NextPage();
                    if (S.AnimalFollows) { Put(S.Target); FakeEngine.Run(0.6f, 0.3f); }
                }
                break;
        }
        return moved() ? "" : "stuck on " + s.kind;
    }
    static string PlayOne(string id)
    {
        HomeMissions.Find(id, out var h); Put(h.Step()); FakeEngine.Run(0.6f, 0.3f); int offer = H.OfferOf(id);
        if (!H.DoorsNear.TryGetValue(id, out var door)) return "no door to knock at";
        door.GetComponent<CozyProp>().Interact(); if (!H.Panel.IsOpen || !H.Panel.LastText.Contains("[1]")) return "knocking offers nothing"; H.Press(1);
        var e = H.EntryOf(id); if (e == null) return "not taken"; if (e.request != offer) return "another mission"; H.Track(id);
        for (int g = 0; g < 12 && H.EntryOf(id) == e; g++) { int st = e.step; string why = Step(e); if (why != "") return "step " + st + " (" + e.mission.steps[Mathf.Min(st, e.mission.steps.Length - 1)].kind + "): " + why; }
        while (S.Talking) S.NextPage(); return H.EntryOf(id) == null ? "" : "does not end";
    }

    static void Data(string region)
    {
        var w = OpenWorld.Instance; var f = H.File; string bad = ""; var want = w.Homes.Select(h => h.id).OrderBy(x => x).ToList();
        Console.WriteLine("  " + region + ": " + w.Homes.Count + " houses: " + string.Join(", ", w.Homes.GroupBy(h => h.place).Select(g => g.Key + " " + g.Count())) + "; missions: " + string.Join(", ", f.homes.GroupBy(h => h.job.kind).Select(g => g.Key + " " + g.Count())));
        T.Check(region + ": every house has a family, and every family a house", want.SequenceEqual(f.homes.Select(h => h.id).OrderBy(x => x)), string.Join(",", want.Except(f.homes.Select(h => h.id)).Concat(f.homes.Select(h => h.id).Except(want))));
        T.Check(region + ": no two families or missions are alike", f.homes.Select(h => h.nameEn).Distinct().Count() == f.homes.Length && f.homes.Select(h => h.nameAr).Distinct().Count() == f.homes.Length && f.homes.Select(h => h.job.askEn).Distinct().Count() == f.homes.Length && f.homes.Select(h => h.job.titleEn).Distinct().Count() == f.homes.Length);
        T.Check(region + ": eight kinds of work or more", f.homes.Select(h => h.job.kind).Distinct().Count() >= 8);
        foreach (var j in f.homes.Select(h => h.job).Concat(f.requests))
        {
            string n = j.titleEn; foreach (var p in new[] { (j.titleEn, j.titleAr), (j.askEn, j.askAr), (j.doneEn, j.doneAr) }) if (string.IsNullOrEmpty(p.Item1) || !ArabicShaper.HasArabic(p.Item2)) bad += n + " text; ";
            if (j.good != "" && (Eco.Good(j.good) == null || !Eco.GoodAvailable(j.good))) bad += n + " good " + j.good + "; ";
            if (j.place != "" && j.place != "well" && j.place != "market" && w.Layout.Pois.All(p => p.id != j.place)) bad += n + " place " + j.place + "; ";
            if (j.prop != "") { var o = new GameObject("probe"); if (!FarmProps.Make(j.prop, o.transform)) bad += n + " prop " + j.prop + "; "; UnityEngine.Object.Destroy(o); }
            if (j.with != null) foreach (var x in j.with) if (H.Def(x) == null) bad += n + " house " + x + "; ";
            if (j.askEn.Length > 150 || j.doneEn.Length > 110) bad += n + " too long; "; int pay = HomeMissions.Pay(j); if (pay < Prices.Reward(20) || pay > Prices.Reward(1500)) bad += n + " pays " + pay + "; ";
        }
        T.Check(region + ": texts, goods, places, props and houses exist", bad == "", bad);
    }

    /// <summary>From the road to every door on foot, between the walls that really stand there; and to every spot beside a house.</summary>
    static void Reach(string region)
    {
        var w = OpenWorld.Instance; const float G = 0.7f; var lost = new List<string>(); int spots = 0;
        var boxes = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(b => !b.isTrigger && b.gameObject.name != "PlayerCapsule").ToList();
        foreach (var g in w.Homes.GroupBy(h => h.place))
        {
            var poi = w.Layout.Pois.First(p => p.id == g.Key); float R = Mathf.Max(poi.radius, g.Max(h => Flat(h.door - poi.pos).magnitude)) + 14f; int N = Mathf.CeilToInt(R * 2f / G); Vector3 o = Flat(poi.pos) - new Vector3(R, 0f, R);
            var walls = new List<WorldCollider>();
            foreach (var b in boxes)
            {
                Vector3 c = b.transform.TransformPoint(b.center), k = b.transform.lossyScale, size = new Vector3(b.size.x * k.x, b.size.y * k.y, b.size.z * k.z); float y = w.TerrainY(c);
                if (Flat(c - poi.pos).magnitude > R + 20f || c.y + size.y * 0.5f < y + 0.5f || c.y - size.y * 0.5f > y + 1.7f) continue; walls.Add(new WorldCollider(c, size, b.transform.eulerAngles.y));
            }
            var free = new bool[N, N]; var seen = new bool[N, N]; for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) free[x, z] = true;
            foreach (var c in walls) { float r = new Vector2(c.size.x, c.size.z).magnitude * 0.5f + 0.5f; int x0 = Mathf.FloorToInt((c.center.x - r - o.x) / G), x1 = Mathf.CeilToInt((c.center.x + r - o.x) / G), z0 = Mathf.FloorToInt((c.center.z - r - o.z) / G), z1 = Mathf.CeilToInt((c.center.z + r - o.z) / G); var one = new List<WorldCollider> { c }; for (int x = Mathf.Max(0, x0); x <= Mathf.Min(N - 1, x1); x++) for (int z = Mathf.Max(0, z0); z <= Mathf.Min(N - 1, z1); z++) if (free[x, z] && VillageFolk.Inside(o + new Vector3(x * G, 0f, z * G), one, 0.35f)) free[x, z] = false; }
            Func<Vector3, (int, int)> cell = p => (Mathf.Clamp(Mathf.RoundToInt((p.x - o.x) / G), 0, N - 1), Mathf.Clamp(Mathf.RoundToInt((p.z - o.z) / G), 0, N - 1));
            var q = new Queue<(int, int)>(); var st = cell(poi.arrival); q.Enqueue(st); seen[st.Item1, st.Item2] = true;
            while (q.Count > 0) { var c = q.Dequeue(); foreach (var d in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int x = c.Item1 + d.Item1, z = c.Item2 + d.Item2; if (x < 0 || z < 0 || x >= N || z >= N || seen[x, z] || !free[x, z]) continue; seen[x, z] = true; q.Enqueue((x, z)); } }
            Func<Vector3, bool> got = p => { var c = cell(p); for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) { int a = c.Item1 + x, b = c.Item2 + z; if (a >= 0 && b >= 0 && a < N && b < N && seen[a, b]) return true; } return false; };
            foreach (var h in g)
            {
                if (!got(h.Step())) lost.Add(h.id + " door"); var j = H.Def(h.id).job; int n = j.kind == "plant" || j.kind == "teach" ? j.count : 1; var ps = new List<Vector3>();
                for (int i = 0; i < n; i++) { var p = HomeMissions.SpotNear(h, j.kind == "guard" ? 6f : j.kind == "fix" ? 4f : 3.5f, i); ps.Add(p); spots++; if (!got(p)) lost.Add(h.id + " spot " + i); if ((p - h.Step(2f)).magnitude < 0.05f) lost.Add(h.id + " no room beside the door" + Why(h)); if (Flat(p - h.door).magnitude > 24f) lost.Add(h.id + " spot far"); }
                if (n > 1 && ps.Where((p, i) => ps.Take(i).Any(o2 => (o2 - p).magnitude < 1.2f)).Any()) lost.Add(h.id + " spots on one another " + string.Join(" ", ps) + " step " + h.Step(2f) + Why(h));
            }
        }
        T.Check(region + ": every door and every spot beside a house can be walked to from the road", lost.Count == 0, spots + " spots; " + string.Join(", ", lost));
    }

    static string Why(OpenWorld.Home h)
    {
        var w = OpenWorld.Instance; string r = ""; Vector3 f = h.Step(1.6f);
        foreach (float a in new[] { 90f, 45f, 0f, -45f, -90f }) { Vector3 p = w.OnGround(f + Quaternion.Euler(0f, h.yaw + a, 0f) * Vector3.forward * 5f); r += " [" + a + (w.HasGroundAt(p) ? "" : " noground") + (Mathf.Abs(p.y - f.y) > 1.2f ? " high " + (p.y - f.y) : "") + (w.RoadNear(p, 0.6f) ? " road" : "") + (Physics.CheckCapsule(p + Vector3.up * 0.8f, p + Vector3.up * 1.5f, 0.55f, ~0, QueryTriggerInteraction.Ignore) ? " box" : "") + (Physics.Linecast(f + Vector3.up, p + Vector3.up, ~0, QueryTriggerInteraction.Ignore) ? " line" : "") + "]"; }
        return r;
    }

    static void PlayAll(string region)
    {
        var f = H.File; int n = f.homes.Length, most = 0; var bad = new List<string>(); int money = Eco.Money;
        T.SetProp(Clock, "Day", 1); T.Set(H, "look", null); H.OfferOf("x"); T.Check(region + ": three families ask on the first day, not all", H.offers.Count == 3, H.offers.Count + "");
        FakeEngine.Run(1f, 0.25f); T.Check(region + ": a mark on the map over each of them, none elsewhere", H.Marks.Count == 3 && H.Marks.Values.All(m => m.GetComponent<MinimapIcon>() != null));
        string shut = f.homes[n - 1].id; HomeMissions.Find(shut, out var sh); Put(sh.Step()); FakeEngine.Run(0.6f, 0.3f); H.Knock(shut); T.Check(region + ": a house that needs nothing yet says hello and names one that does", H.Panel.IsOpen && !H.Panel.LastText.Contains("[1]") && H.EntryOf(shut) == null); H.Panel.Close(); FakeEngine.Run(0.6f, 0.3f);
        for (int guard = 0; guard < n + 5 && H.HelpedCount < n && bad.Count < 6; guard++)
        {
            most = Mathf.Max(most, H.offers.Count(o => o.Value == -1)); string id = H.offers.Where(o => o.Value == -1 && !bad.Any(b => b.StartsWith(o.Key + " "))).Select(o => o.Key).FirstOrDefault() ?? (H.OfferOf("x") == -2 ? H.offers.Keys.FirstOrDefault() : null);
            if (id == null) { bad.Add("nobody asks"); break; } string why = PlayOne(id); if (why != "") { bad.Add(id + " " + H.Def(id).job.kind + " " + why); H.Drop(id); }
        }
        T.Check(region + ": all " + n + " missions played to the end", H.HelpedCount == n && bad.Count == 0, H.HelpedCount + " done; " + string.Join(" | ", bad));
        T.Check(region + ": never more than ten ask at once; money and reputation came in", most <= 10 && Eco.Money > money + n * 50 && H.TotalRep >= n * 2, most + " / " + (Eco.Money - money) + " SAR / " + H.TotalRep);
        // requests: every template once, and they come back
        var seen = new HashSet<int>(); bad.Clear(); int perDay = 0;
        for (int day = 2; day < 90 && seen.Count < f.requests.Length && bad.Count < 4; day++)
        {
            T.SetProp(Clock, "Day", day); FakeEngine.Run(0.6f, 0.3f); H.OfferOf("x"); perDay = Mathf.Max(perDay, H.offers.Count);
            foreach (var o in H.offers.ToList()) if (o.Value >= 0 && !seen.Contains(o.Value)) { string why = PlayOne(o.Key); if (why == "") seen.Add(o.Value); else { bad.Add(f.requests[o.Value].titleEn + ": " + why); H.Drop(o.Key); break; } }
        }
        T.Check(region + ": the small requests come back every day, each kind can be finished", seen.Count == f.requests.Length && perDay == 4 && bad.Count == 0, seen.Count + " of " + f.requests.Length + ", " + perDay + " a day; " + string.Join(" | ", bad));
        T.Check(region + ": families that know you well gave a present", f.homes.Any(h => HomeMissions.Rep(h.id) >= 3) && SaveData.GetInt("mazraa.story.price", 0) >= n / 10);
    }

    static void SaveAndList()
    {
        Farm("najd"); T.SetProp(Clock, "Day", 9); T.Set(H, "look", null); H.OfferOf("x"); var ids = H.offers.Keys.Take(4).ToList(); foreach (var id in ids) H.Take(id); Ride(false);
        T.Check("Four promises at once, all on the list", H.Open.Count == 4); T.Set(H, "at", null); H.OpenList(); string list = H.Panel.LastText; T.Check("List page: names, places and what to do", ids.All(id => list.Contains(HomeMissions.NameOf(id))) && list.Contains("km") && !list.Contains("{"), list); H.Press(2); T.Check("List page: another one is followed", S.HomeMission == H.Open[1].mission); H.Panel.Close(); FakeEngine.Run(0.6f, 0.3f);
        // one step further, then save and load
        var e = H.Open.First(x => x.mission.steps.Length > 1 && x.mission.steps[0].kind != "job"); H.Track(e.id); string why = Step(e); while (S.Talking) S.NextPage(); int step = e.step;
        SaveData.Flush(true); SaveData.Reload(); typeof(HomeMissions).GetMethod("Load", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(H, null);
        T.Check("Saved in the middle: the same promises and the same step after loading", H.Open.Count == 4 && H.EntryOf(e.id).step == step && step == 1 && S.HomeMission.id == "home:" + e.id, why + " " + step);
        // a race that is lost starts again at the house
        foreach (var o in H.Open.ToList()) H.Drop(o.id); T.SetProp(Clock, "Day", 1); T.Set(H, "look", null); H.OfferOf("x"); string racer = H.offers.Keys.First(k => H.Def(k).job.kind == "race"); Ride(false); H.Take(racer); H.Track(racer); e = H.EntryOf(racer); why = Step(e); Ride(false); FakeEngine.Run(0.9f, 0.3f);
        float left = S.TimeLeft; int was = e.step; FakeEngine.Run(left + 2f, 0.5f); T.Check("A lost race: back to the start, nothing else lost", was == 1 && left > 60f && left < 400f && e.step == 0 && H.EntryOf(racer) == e, why + " " + was + " " + left + " " + e.step); Ride(false); H.Drop(racer);
        T.Check("A promise can be given back", H.Open.Count == 0 && S.HomeMission == null);
        GameMenu.Instance.StartCareer("nile_delta", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(2f, 0.5f); T.Check("A new farm: other people, nobody helped yet", H.File.region == "nile_delta" && H.TotalRep == 0 && H.Open.Count == 0);
        Loc.SetLanguage(Language.Arabic); H.OfferOf("x"); string first = H.offers.Keys.First(); H.Knock(first); T.Check("Arabic: the page has no English left", !System.Text.RegularExpressions.Regex.IsMatch(H.Panel.LastText.Replace("Esc", ""), "[A-Za-z]{3}"), H.Panel.LastText); H.Panel.Close(); Loc.SetLanguage(Language.English);
    }

    /// <summary>A shared farm: the guest takes a mission, finishes its steps and the host pays; both see the same list.</summary>
    static void Shared()
    {
        Farm("najd"); T.SetProp(Clock, "Day", 1); T.Set(H, "look", null); H.OfferOf("x"); foreach (var k in new[] { "n_abufahd.0", "town.0" }) SaveData.SetInt("mazraa.homes.najd.done." + k, 1); T.Set(H, "look", null); H.OfferOf("x");
        string id = H.offers.Keys.First(k => H.Def(k).job.kind == "bring"); var job = H.Def(id).job; int m0 = Eco.Money; var guest = new NetActor { Id = 5, Name = "Omar", Level = NetPermission.Helper }; Func<string, string[], string> ask = (a, x) => NetActions.Run(guest, a, x);
        T.Check("Co-op: a visitor may not take missions, a helper may", NetActions.Run(new NetActor { Id = 6, Level = NetPermission.Visitor }, "home.take", new[] { id }) != null && ask("home.take", new[] { id }) == null && H.EntryOf(id) != null);
        T.Check("Co-op: a family that does not ask cannot be taken", ask("home.take", new[] { H.File.homes.Last().id }) != null && ask("home.take", new[] { "town.99" }) != null && ask("home.take", new[] { id }) != null);
        T.Check("Co-op: nothing to give, nothing moves", ask("home.step", new[] { id, "0" }) != null && H.EntryOf(id).step == 0); Eco.AddGood(job.good, job.amount); float have = Eco.Stored(job.good);
        T.Check("Co-op: the guest hands over, the host's store pays, once", ask("home.step", new[] { id, "0" }) == null && ask("home.step", new[] { id, "0" }) == null && H.EntryOf(id).step == 1 && Mathf.Abs(have - Eco.Stored(job.good) - job.amount) < 0.01f);
        string section = SaveData.Export(k => k.StartsWith("mazraa.homes.")); T.Check("Co-op: the list travels as a section", NetWorld.Known("homes") && section.Contains(id + "|-1|1"), section.Length + " letters");
        T.Check("Co-op: the last word finishes it for everybody", ask("home.step", new[] { id, "1" }) == null && H.EntryOf(id) == null && HomeMissions.Helped(id) && Eco.Money > m0);
    }

    public static void Run()
    {
        Console.WriteLine("Homes: a family in every house"); bool ev = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false; FakeEngine.Errors.Clear();
        PlaythroughTests.Boot();
        foreach (var region in new[] { "najd", "nile_delta" }) { Farm(region); Data(region); Reach(region); PlayAll(region); }
        foreach (var k in new[] { "bring", "give", "work", "go", "talk", "lead", "find", "guard", "plant", "photo", "job" }) if (k != "bring") T.Check("Homes: a \"" + k + "\" step was really played", played.ContainsKey(k));
        SaveAndList(); Shared(); T.Check("Homes: no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
        EventDirector.RandomEventsEnabled = ev;
    }
}
