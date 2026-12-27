using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a family asks for. kind: bring | fetch | round | job | animal | fix | find | guard | plant | teach | photo | race
/// (HomeMissions.Steps turns it into story steps, StoryManager plays them).</summary>
[Serializable]
public class HomeJob
{
    public string kind, place = "", good = "", animal = "", prop = "", by = "any", tool = "", titleEn, titleAr, askEn, askAr, doneEn, doneAr;
    public float amount, ring; public int count = 1;
    public string[] with;   // round: the homes to call at
}
[Serializable] public class HomeDef { public string id, who = "a", nameEn, nameAr, gift = ""; public HomeJob job; }
[Serializable] public class HomeLine { public string en, ar, eg; }
[Serializable] public class HomeFile { public string region; public string[] gifts; public HomeDef[] homes; public HomeJob[] requests; public HomeLine[] hello, replies; }

/// <summary>
/// A family in every house of the map (OpenWorld.Homes): knock with [E], somebody opens and may need help. Each family has a
/// mission of its own, afterwards small requests come back day by day. Only a few families ask at the same time; more do as
/// days pass and the farm's name in the villages grows. Data: Resources/Data/Homes/*.json, one file per map.
/// The steps are played by StoryManager (its "home" track), a guest of a shared farm plays them too: taking a mission and every
/// finished step go through NetActions, the state is a section of its own.
/// Saved under mazraa.homes.{region}. : rep.{id} (0-5), done.{id}, asked.{id} (day), open ("id|request|step;..."), and
/// mazraa.hometrack (the one this player follows).
/// </summary>
[MazraaSystem(80)]
public class HomeMissions : MonoBehaviour
{
    public static HomeMissions Instance { get; private set; }
    public const int MaxRep = 5, MaxOpen = 6, MaxOffers = 10, MaxRequests = 4;
    private const string Root = "mazraa.homes.", TrackKey = "mazraa.hometrack";

    public class Entry { public string id; public int request = -1, step; public StoryMission mission; }
    public HomeFile File { get; private set; }
    public readonly List<Entry> Open = new List<Entry>();
    public CozyPanel Panel { get; private set; }
    private readonly List<HomeFile> files = new List<HomeFile>();
    private readonly Dictionary<string, HomeDef> defs = new Dictionary<string, HomeDef>();
    private static string K => Root + Regions.CurrentId + ".";

    // ------------------------------------------------------------------ life

    private void Awake()
    {
        Instance = this;
        foreach (var f in DataPacks.LoadAs<HomeFile>("Homes")) if (f != null && f.homes != null) files.Add(f);
        Panel = new CozyPanel(transform, "Homes UI", 860f);
        NetActions.Register("home.take", NetPermission.Helper, OnTake, 4f);
        NetActions.Register("home.step", NetPermission.Helper, OnStep, 6f);
        NetActions.Register("home.back", NetPermission.Helper, OnBack, 4f);
        NetActions.Register("home.drop", NetPermission.Helper, OnDrop, 4f);
        NetWorld.Register(new SaveKeysSection("homes", 1f, Load, Root));
        Load();
    }
    private void OnEnable() { GameEvents.NewGameStarted += OnNewGame; GameEvents.RegionChanged += OnRegion; GameEvents.Custom += OnCustom; GameEvents.TractorWorked += OnTractor; }
    private void OnDisable() { GameEvents.NewGameStarted -= OnNewGame; GameEvents.RegionChanged -= OnRegion; GameEvents.Custom -= OnCustom; GameEvents.TractorWorked -= OnTractor; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnRegion(string id) => Load();
    private void OnNewGame() { SaveData.DeletePrefix(Root); SaveData.DeleteKey(TrackKey); Load(); }

    private void Load()
    {
        int before = 0; foreach (var o in Open) before += 100 + o.step;
        File = files.Find(f => f.region == Regions.CurrentId);
        defs.Clear(); if (File != null) foreach (var h in File.homes) defs[h.id] = h;
        var old = new List<Entry>(Open); Open.Clear();
        foreach (var part in SaveData.GetString(K + "open", "").Split(';'))
        {
            var p = part.Split('|'); int r, s; HomeDef d;
            if (p.Length < 3 || !defs.TryGetValue(p[0], out d) || !int.TryParse(p[1], out r) || !int.TryParse(p[2], out s) || JobOf(d, r) == null) continue;
            var was = old.Find(x => x.id == p[0] && x.request == r);   // the same object: a step that is being played goes on
            var e = new Entry { id = p[0], request = r, mission = was != null ? was.mission : Make(d, r) };
            e.step = Mathf.Clamp(s, 0, e.mission.steps.Length - 1); Open.Add(e);
        }
        if (NetSession.IsClient) foreach (var o in old) if (!Open.Exists(x => x.id == o.id && x.request == o.request) && Asked(o.id) == CozyFx.Today) CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("{0} thanks you"), NameOf(o.id))));
        look = null; Follow();
    }

    private void Store()
    {
        var parts = new List<string>(); foreach (var e in Open) parts.Add(e.id + "|" + e.request + "|" + e.step);
        SaveData.SetString(K + "open", string.Join(";", parts.ToArray())); SaveData.Save();
        look = null; Follow(); NetWorld.MarkDirty("homes");
    }

    public static int Rep(string id) => Mathf.Clamp(SaveData.GetInt(K + "rep." + id, 0), 0, MaxRep);
    public static bool Helped(string id) => SaveData.GetInt(K + "done." + id, 0) > 0;
    private static int Asked(string id) => SaveData.GetInt(K + "asked." + id, 0);
    public int TotalRep { get { int n = 0; if (File != null) foreach (var h in File.homes) n += Rep(h.id); return n; } }
    public int HelpedCount { get { int n = 0; if (File != null) foreach (var h in File.homes) if (Helped(h.id)) n++; return n; } }
    public Entry EntryOf(string id) => Open.Find(e => e.id == id);
    public HomeDef Def(string id) { HomeDef d; return id != null && defs.TryGetValue(id, out d) ? d : null; }
    public HomeJob JobOf(HomeDef d, int request) => d == null ? null : request < 0 ? d.job : File.requests != null && request < File.requests.Length ? File.requests[request] : null;

    public static string NameOf(string id) { var d = Instance != null ? Instance.Def(id) : null; return d == null ? "" : Loc.Pick(d.nameEn, d.nameAr); }
    public static bool Find(string id, out OpenWorld.Home home)
    {
        home = default; var w = OpenWorld.Instance; if (w == null || !w.IsBuilt) return false;
        for (int i = 0; i < w.Homes.Count; i++) if (w.Homes[i].id == id) { home = w.Homes[i]; return true; }
        return false;
    }
    public static string PlaceName(string id)
    {
        switch (id) { case "farm": return Loc.Raw("your farm"); case "market": return Loc.Raw("the roadside market"); case "well": return Loc.Raw("your well"); case "pen": return Loc.Raw("your animal pen"); }
        var w = OpenWorld.Instance; if (w != null && w.IsBuilt) foreach (var p in w.Layout.Pois) if (p.id == id) return Loc.Pick(p.nameEn, p.nameAr);
        return id;
    }

    // ------------------------------------------------------------------ who asks today

    /// <summary>How many families ask for their own mission at the same time: three on the first day, more by day and reputation.</summary>
    public int Window => Mathf.Min(MaxOffers, 2 + (CozyFx.Today + 1) / 2 + TotalRep / 6);

    /// <summary>The mission a family offers now: -1 its own, 0.. a request; -2 nothing.</summary>
    public int OfferOf(string id) { Refresh(); int r; return id != null && offers.TryGetValue(id, out r) ? r : -2; }
    public readonly Dictionary<string, int> offers = new Dictionary<string, int>();
    private int offersDay = -1; private string look;

    private void Refresh()
    {
        int day = CozyFx.Today; if (look != null && offersDay == day) return;
        offersDay = day; look = ""; offers.Clear(); if (File == null) return;
        int left = Window;
        foreach (var h in File.homes)
        {
            if (left <= 0) break; if (Helped(h.id)) continue;
            left--; if (EntryOf(h.id) == null) offers[h.id] = -1;
        }
        if (File.requests == null || File.requests.Length == 0) return;
        // families that were helped before: a few small requests a day, the same for everybody on the farm
        int n = File.homes.Length, start = (day * 17) % n; left = MaxRequests;
        for (int k = 0; k < n && left > 0; k++)
        {
            var h = File.homes[(start + k * 7 % n) % n]; if (!Helped(h.id) || offers.ContainsKey(h.id)) continue;
            left--; if (Asked(h.id) == day || EntryOf(h.id) != null) continue;
            for (int t = 0; t < File.requests.Length; t++) { int r = (day * 3 + k + t) % File.requests.Length; if (Fits(File.requests[r])) { offers[h.id] = r; break; } }
        }
    }
    private static bool Fits(HomeJob j) { var eco = EconomyManager.Instance; return j.good == "" || eco == null || eco.GoodAvailable(j.good); }

    // ------------------------------------------------------------------ data -> story steps

    private static Func<string> L(string key, params Func<string>[] a) => () => a.Length == 0 ? Loc.Raw(key) : a.Length == 1 ? string.Format(Loc.Raw(key), a[0]()) : string.Format(Loc.Raw(key), a[0](), a[1]());

    public StoryMission Make(HomeDef d, int request)
    {
        var j = JobOf(d, request); string at = "home:" + d.id; var steps = new List<StoryStep>();
        Func<string> name = () => NameOf(d.id), place = () => PlaceName(j.place);
        Action<StoryStep> add = s => steps.Add(s);
        switch (j.kind)
        {
            case "bring": add(new StoryStep { kind = "give", place = at, who = d.who, nameEn = d.nameEn, nameAr = d.nameAr, good = j.good, amount = j.amount, line = () => string.Format(Loc.Raw("Bring {0} to {1}"), GoodText(j), name()) }); break;
            case "fetch":
                add(new StoryStep { kind = "work", place = j.place, prop = j.prop, count = j.count, ring = j.ring, line = L("Load up at {0}", place), verb = L("Load it") });
                add(new StoryStep { kind = "go", place = at, mount = j.by, line = j.by == "animal" ? L("Ride with the load to {0}", name) : L("Drive or ride the load to {0}", name) }); break;
            case "round":
                for (int i = 0; i < j.with.Length; i++)
                {
                    var o = Def(j.with[i]); if (o == null) continue; var say = File.replies[(i + d.id.Length) % File.replies.Length];
                    add(new StoryStep { kind = "talk", place = "home:" + o.id, who = o.who, nameEn = o.nameEn, nameAr = o.nameAr, sayEn = say.en, sayAr = say.ar, line = () => string.Format(Loc.Raw("Call at the door: {0}"), NameOf(o.id)) });
                }
                break;
            case "job": add(new StoryStep { kind = "job", place = "farm", good = j.tool, line = () => JobLine(j) }); break;
            case "animal": add(new StoryStep { kind = "lead", place = j.place, ring = j.ring, animal = j.animal, to = at, line = L("Find the lost animal: {0}", place), verb = L("Call it") }); break;
            case "fix":
                if (j.place != "") add(new StoryStep { kind = "find", place = j.place, prop = "crates", count = 1, ring = j.ring, line = L("Get the parts at {0}", place), verb = L("Take the parts") });
                add(new StoryStep { kind = "work", place = at, prop = j.prop, count = j.count, ring = 4f, line = L("Repair it: {0}", name), verb = L("Repair it") }); break;
            case "find": add(new StoryStep { kind = "find", place = j.place, prop = j.prop, count = j.count, ring = j.ring, line = L("Search near {0}", place), verb = L("Pick it up") }); break;
            case "guard": add(new StoryStep { kind = "guard", place = at, when = "night", count = j.count, ring = 6f, line = L("Guard the hens: {0}", name) }); break;
            case "plant": case "teach": add(new StoryStep { kind = "plant", place = at, prop = "hole", who = j.kind == "teach" ? "kid" : "", count = j.count, ring = 3.5f, line = j.kind == "teach" ? L("Teach the child planting: {0}", name) : L("Plant the saplings: {0}", name), verb = L("Plant it") }); break;
            case "photo": add(new StoryStep { kind = "photo", place = j.place, ring = Mathf.Max(60f, j.ring), line = L("Take a photo: {0}", place) }); break;
            case "race":
                add(new StoryStep { kind = "go", place = at, mount = "horse", line = L("Ride a horse to {0}", name) });
                add(new StoryStep { kind = "go", place = j.place, mount = "horse", pace = 4.2f, extra = 40f, back = 1, line = L("Race to {0}", place) });
                add(new StoryStep { kind = "go", place = at, mount = "horse", pace = 4.2f, extra = 40f, back = 2, line = L("Race back to {0}", name) }); break;
        }
        add(new StoryStep { kind = "talk", place = at, who = d.who, nameEn = d.nameEn, nameAr = d.nameAr, sayEn = j.doneEn, sayAr = j.doneAr, line = L("Talk to {0}", name) });
        return new StoryMission { id = "home:" + d.id, titleEn = j.titleEn, titleAr = j.titleAr, steps = steps.ToArray(), money = 0 };
    }

    private static string GoodText(HomeJob j) { var eco = EconomyManager.Instance; var g = eco != null ? eco.Good(j.good) : null; return g == null ? j.good : j.amount.ToString("0.#") + " " + EconomyManager.Unit(g) + " " + EconomyManager.GoodName(g); }
    private static FieldTool ToolOf(HomeJob j) { FieldTool t; return Enum.TryParse(j.tool, true, out t) ? t : FieldTool.Plough; }
    private static string JobLine(HomeJob j)
    {
        string tool = Tractor.ImplementName(FarmTools.ImplementOf(ToolOf(j)));
        return FieldJobs.HasLand ? string.Format(Loc.Raw("Work his field with the tractor: {0}"), tool) + (FieldJobs.Active != null ? "  " + FcText.Pct(FieldJobs.Progress()) : "") : string.Format(Loc.Raw("Lend a hand on your own field: {0}"), tool);
    }

    /// <summary>What a mission pays: the goods at a third above their price, else by the kind of work.</summary>
    public static int Pay(HomeJob j)
    {
        var eco = EconomyManager.Instance; var g = eco != null && j.good != "" ? eco.Good(j.good) : null;
        if (j.kind == "bring") return Prices.Nice((g != null ? g.price * j.amount * 1.3f : 0f) + Prices.Reward(60));
        switch (j.kind) { case "race": case "guard": return Prices.Reward(260); case "job": case "fetch": return Prices.Reward(180); case "photo": case "find": return Prices.Reward(110); default: return Prices.Reward(140); }
    }

    // ------------------------------------------------------------------ taking, stepping, finishing (host / offline)

    private string OnTake(NetActor who, string[] a)
    {
        string id = a.Length > 0 ? a[0] : ""; int r = OfferOf(id); var d = Def(id);
        if (r < -1 || d == null || !Find(id, out _)) return "This family needs nothing now";
        if (Open.Count >= MaxOpen) return "You promised enough people already - finish one first";
        Open.Add(new Entry { id = id, request = r, mission = Make(d, r) });
        if (who.IsLocal) SaveData.SetString(TrackKey, id);
        Store(); return null;
    }

    private string OnStep(NetActor who, string[] a)
    {
        int at; var e = a.Length > 1 ? EntryOf(a[0]) : null; if (e == null || !int.TryParse(a[1], out at) || at != e.step) return null;   // somebody else was quicker
        var s = e.mission.steps[e.step]; var eco = EconomyManager.Instance;
        if (s.kind == "job" && !who.IsLocal) return null;   // the field itself says when it is done
        if (s.kind == "give" && (eco == null || eco.Stored(s.good) < s.amount - 0.01f || !eco.TakeGood(s.good, s.amount))) return "Not enough in the farm store yet";
        Step(e); return null;
    }
    private void Step(Entry e) { e.step++; if (e.step >= e.mission.steps.Length) Finish(e); else Store(); }

    private string OnBack(NetActor who, string[] a)
    {
        int at; var e = a.Length > 1 ? EntryOf(a[0]) : null; if (e == null || !int.TryParse(a[1], out at) || at != e.step) return null;
        e.step = Mathf.Max(0, e.step - Mathf.Max(1, e.mission.steps[e.step].back)); Store(); return null;
    }
    private string OnDrop(NetActor who, string[] a) { var e = a.Length > 0 ? EntryOf(a[0]) : null; if (e != null) { Open.Remove(e); Store(); } return null; }

    private void Finish(Entry e)
    {
        var d = Def(e.id); var j = JobOf(d, e.request); Open.Remove(e); int pay = Pay(j), rep = Rep(e.id), now = Mathf.Min(MaxRep, rep + (e.request < 0 ? 2 : 1));
        if (e.request < 0) SaveData.SetInt(K + "done." + e.id, 1);
        SaveData.SetInt(K + "asked." + e.id, CozyFx.Today); SaveData.SetInt(K + "rep." + e.id, now);
        if (EconomyManager.Instance != null) using (Ledger.As(Ledger.Rewards)) EconomyManager.Instance.AddMoney(pay);
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(30f);
        string msg = string.Format(Loc.Raw("{0} thanks you"), NameOf(e.id)) + "  +" + pay.ToString("N0") + " " + Loc.Raw("SAR") + "  " + Stars(now);
        var story = StoryManager.Instance;
        // small unlocks: a present from every family that knows you well; every tenth family helped, buyers pay 1% more
        if (rep < 3 && now >= 3 && story != null) { string gift = d.gift != "" ? d.gift : File.gifts[Array.IndexOf(File.homes, d) % File.gifts.Length]; story.GiveGift(gift); msg += "\n" + Loc.Raw("They put a present into your store"); }
        if (e.request < 0 && HelpedCount % 10 == 0 && story != null) { story.GiveGift("price:1"); msg += "\n" + Loc.Raw("The whole village talks about you: buyers pay 1% more"); }
        CozyFx.Alert(Loc.Display(msg)); Store(); Resident(d);   // he waves goodbye
        GameEvents.RaiseCustom("homeMission", 1f); GameEvents.RaiseCustom("home_" + j.kind, 1f);
    }

    public void Advance(string mission, int step) => NetActions.Do("home.step", mission.Substring(5), step.ToString());
    public void Back(string mission, int step) => NetActions.Do("home.back", mission.Substring(5), step.ToString());
    public bool Take(string id) { bool ok = NetActions.Do("home.take", id); if (ok && NetSession.IsClient) SaveData.SetString(TrackKey, id); return ok; }
    public void Drop(string id) => NetActions.Do("home.drop", id);
    public void Track(string id) { SaveData.SetString(TrackKey, id ?? ""); Follow(); }

    /// <summary>StoryManager plays the followed mission; when it is over the next one of the list.</summary>
    private void Follow()
    {
        var story = StoryManager.Instance; if (story == null) return;
        var e = EntryOf(SaveData.GetString(TrackKey, "")) ?? (Open.Count > 0 && SaveData.GetString(TrackKey, "") != "-" ? Open[0] : null);
        story.SetHome(e != null ? e.mission : null, e != null ? e.step : 0);
    }

    // a neighbour's field: his job is started when none is running; done when FieldJobs says so (or on your own field when no land is left)
    private static bool IsJob(Entry e) => e.mission.steps[e.step].kind == "job";
    private void OnCustom(string type, float amount) { if (type == "fieldJobDone" && !NetSession.IsClient && lastJob != FieldTool.None) { var e = Open.Find(x => IsJob(x) && ToolOf(JobOf(Def(x.id), x.request)) == lastJob); if (e != null) Step(e); } }
    private void OnTractor(Implement i) { if (NetSession.IsClient || FieldJobs.HasLand) return; var e = Open.Find(x => IsJob(x) && FarmTools.ImplementOf(ToolOf(JobOf(Def(x.id), x.request))) == i); if (e != null) Step(e); }
    private FieldTool lastJob;
    private void Jobs()
    {
        if (NetSession.IsClient) return;
        if (FieldJobs.Active != null) { lastJob = FieldJobs.Active.tool; return; }
        foreach (var e in Open) if (IsJob(e) && FieldJobs.HasLand) { FieldJobs.StartFor(ToolOf(JobOf(Def(e.id), e.request))); return; }
    }

    // ------------------------------------------------------------------ at the door

    public static string Stars(int n) => new string('*', n) + new string('-', MaxRep - n);
    private enum Page { None, Say, Offer, Open, List }
    private Page page; private string at; private int first; private readonly List<string> rows = new List<string>();
    private GameObject resident; private float residentLeft;

    private string DoorPrompt(string id)
    {
        bool asks = OfferOf(id) >= -1, mine = EntryOf(id) != null;
        return Loc.Display(Loc.Raw("[E] Knock") + " - " + NameOf(id) + "  " + Stars(Rep(id)) + (asks ? "  !" : mine ? "  ..." : ""));
    }

    public void Knock(string id)
    {
        var d = Def(id); if (d == null) return;
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        var story = StoryManager.Instance; var e = EntryOf(id); string here = "home:" + id;
        var waits = Open.Find(x => x.mission.steps[x.step].place == here && (x.mission.steps[x.step].kind == "talk" || x.mission.steps[x.step].kind == "give"));   // also an invitation for this house
        if (waits != null && story != null) { if (story.HomeMission != waits.mission) Track(waits.id); if (story.UseDoor(id)) return; }
        Resident(d); at = id;
        page = e != null ? Page.Open : OfferOf(id) >= -1 ? Page.Offer : Page.Say; Panel.Open(); Show();
    }

    /// <summary>The same clothes every time this door opens.</summary>
    public static int LookOf(string id) { int n = 7; foreach (char c in id) n = (n * 31 + c) % 9973; return n % 97; }
    /// <summary>StoryManager puts somebody at the door: nobody stands there twice.</summary>
    public static void HideResident() { if (Instance != null && Instance.resident != null) { Destroy(Instance.resident); Instance.resident = null; } }

    private void Resident(HomeDef d)
    {
        if (resident != null) Destroy(resident); OpenWorld.Home h; if (!Find(d.id, out h)) return;
        bool woman = d.who == "b" || d.who == "d"; int seed = LookOf(d.id);
        var a = Actor.Spawn("Characters/character-" + (woman ? "female-" : "male-") + d.who, 1.65f, true, ActorMode.Stand, Build.OnGround(h.Step(0.7f)), transform);
        if (a == null) return;
        resident = a.gameObject; residentLeft = 25f; AppearancePanel.DressNpc(resident, woman, seed); resident.transform.rotation = Quaternion.Euler(0f, h.yaw, 0f);
        CozyFx.DataLabel(resident.transform, new Vector3(0f, 2.2f, 0f), () => Loc.Display(NameOf(d.id)), 2f, new Color(1f, 0.82f, 0.45f));
        if (PeopleTalk.Instance != null) PeopleTalk.Instance.Welcome(resident, Helped(d.id), EntryOf(d.id) != null || OfferOf(d.id) >= -1); else VoiceLines.Say("greet", resident); PersonFace.Speak(resident, 4f);
    }

    /// <summary>The page with everything you promised and who else asks (pause menu > On the farm).</summary>
    public void OpenList() { page = Page.List; first = 0; Panel.Open(); Show(); }

    private void Show()
    {
        var lines = new List<string>(); string foot = Loc.Raw("[Esc] Close"), title = page == Page.List ? Loc.Raw("Neighbours") : NameOf(at) + "   " + Stars(Rep(at));
        var e = EntryOf(at); int r = OfferOf(at);
        switch (page)
        {
            case Page.Say:
                var hello = File.hello[(CozyFx.Today + at.Length + Array.FindIndex(File.homes, h => h.id == at)) % File.hello.Length]; lines.Add(Loc.Pick(hello.en, hello.ar));
                string other = null; Refresh(); foreach (var o in offers) { other = o.Key; break; }
                if (other != null) { lines.Add(""); lines.Add(string.Format(Loc.Raw("{0} is looking for help"), NameOf(other)) + " - " + Where(other)); }
                break;
            case Page.Offer:
                var j = JobOf(Def(at), r); var m = Make(Def(at), r);
                lines.Add(Loc.Pick(j.askEn, j.askAr)); lines.Add(""); lines.Add(Loc.Pick(j.titleEn, j.titleAr) + ": " + LineOf(m.steps[0]));
                lines.Add(Loc.Raw("Reward") + ": " + Pay(j).ToString("N0") + " " + Loc.Raw("SAR") + "   " + Loc.Raw("Friendship") + ": +" + (r < 0 ? 2 : 1));
                foot = Loc.Raw("[1] I will help   [Esc] Not now"); break;
            case Page.Open:
                if (e == null) { page = Page.Say; Show(); return; }
                lines.Add(Loc.Pick(e.mission.titleEn, e.mission.titleAr)); lines.Add(LineOf(e.mission.steps[e.step])); foot = Loc.Raw("[1] Follow this one   [2] I can't do it   [Esc] Close"); break;
            case Page.List:
                rows.Clear(); Refresh(); foreach (var o in Open) rows.Add(o.id); foreach (var o in offers) rows.Add(o.Key);
                if (first >= rows.Count) first = 0;
                lines.Add(string.Format(Loc.Raw("Families helped: {0} of {1}"), HelpedCount, File != null ? File.homes.Length : 0)); lines.Add("");
                for (int i = first; i < rows.Count && i < first + 4; i++)
                {
                    var x = EntryOf(rows[i]); bool on = x != null && StoryManager.Instance != null && StoryManager.Instance.HomeMission == x.mission;
                    lines.Add((i - first + 1) + ")  " + NameOf(rows[i]) + " - " + Where(rows[i]) + "  " + (x == null ? "!" : on ? "<<" : "..."));
                    lines.Add("      " + (x != null ? Loc.Pick(x.mission.titleEn, x.mission.titleAr) + ": " + LineOf(x.mission.steps[x.step]) : Loc.Raw("asks for help - knock at the door")));
                }
                if (rows.Count == 0) lines.Add(Loc.Raw("Nobody needs you today"));
                foot = Loc.Raw("[1] [2] [3] [4] Follow   [0] More   [Esc] Close"); break;
        }
        Panel.Show(title, lines, foot);
    }
    private static string LineOf(StoryStep s) => s.line != null ? s.line() : Loc.Pick(s.textEn, s.textAr);
    private static string Where(string id)
    {
        OpenWorld.Home h; if (!Find(id, out h)) return ""; var p = CozyFx.Player; Vector3 d = p != null ? h.door - p.position : Vector3.zero; d.y = 0f;
        return PlaceName(h.place) + " (" + (Mathf.Round(d.magnitude / 50f) * 0.05f).ToString("0.0") + " " + Loc.Raw("km") + ")";
    }

    /// <summary>A button of the open page (1-4, 0 = more).</summary>
    public void Press(int n)
    {
        if (page == Page.Offer && n == 1) { string id = at; ClosePage(); if (Take(id)) CozyFx.Alert(Loc.T("Written on your list: pause menu, On the farm, Neighbours")); }
        else if (page == Page.Open && n == 1) { Track(at); ClosePage(); }
        else if (page == Page.Open && n == 2) { Drop(at); ClosePage(); }
        else if (page == Page.List && n == 0) { first += 4; Show(); }
        else if (page == Page.List && n >= 1 && first + n - 1 < rows.Count) { string id = rows[first + n - 1]; if (EntryOf(id) != null) { Track(id); Show(); } }
    }
    private void ClosePage() { page = Page.None; Panel.Close(); }

    // ------------------------------------------------------------------ each frame

    private float timer;
    private void Update()
    {
        if (page != Page.None)
        {
            if (!Panel.IsOpen || Panel.CloseRequested) ClosePage();
            else if (Time.frameCount != Panel.OpenedFrame) { int d = CozyKeys.Digit(); if (d > 0) Press(d); else if (CozyKeys.Down("0")) Press(0); }
        }
        if (resident != null && (residentLeft -= Time.deltaTime) <= 0f && page == Page.None) { Destroy(resident); resident = null; }
        timer -= Time.deltaTime; if (timer > 0f) return; timer = 0.5f;
        if (File == null || OpenWorld.Instance == null || !OpenWorld.Instance.IsBuilt) return;
        Doors(); Markers(); Jobs(); Saplings();
    }

    // doors one can knock at: only those near the player exist
    public readonly Dictionary<string, GameObject> DoorsNear = new Dictionary<string, GameObject>();
    private readonly List<string> gone = new List<string>();
    private void Doors()
    {
        var p = CozyFx.Player; if (p == null) return; Vector3 me = Vehicle.Current != null ? Vehicle.Current.transform.position : p.position; var homes = OpenWorld.Instance.Homes;
        for (int i = 0; i < homes.Count; i++)
        {
            var h = homes[i]; Vector3 d = h.door - me; d.y = 0f; float far = d.sqrMagnitude; GameObject go;
            if (DoorsNear.TryGetValue(h.id, out go)) { if (far > 70f * 70f || go == null || (go.transform.position - h.door).sqrMagnitude > 1f) { if (go != null) Destroy(go); DoorsNear.Remove(h.id); } continue; }
            if (far > 50f * 50f || !defs.ContainsKey(h.id)) continue;
            go = new GameObject("Home door " + h.id); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(h.door, Quaternion.Euler(0f, h.yaw, 0f)); string id = h.id;
            CozyFx.MakeInteractable(go, new Vector3(0f, 1.1f, 0.12f), new Vector3(1.5f, 2.2f, 0.4f), () => DoorPrompt(id), () => Knock(id)); go.GetComponent<BoxCollider>().isTrigger = true;
            DoorsNear[h.id] = go;
        }
    }

    // a mark over the door and on the map: yellow "!" asks for help, green "?" is on your list
    public readonly Dictionary<string, GameObject> Marks = new Dictionary<string, GameObject>(); private readonly Dictionary<string, bool> markMine = new Dictionary<string, bool>();
    private void Markers()
    {
        Refresh(); gone.Clear();
        foreach (var m in Marks) { bool mine = EntryOf(m.Key) != null; if (m.Value == null || markMine[m.Key] != mine || (!mine && !offers.ContainsKey(m.Key))) gone.Add(m.Key); }
        foreach (var id in gone) { if (Marks[id] != null) Destroy(Marks[id]); Marks.Remove(id); }
        foreach (var o in offers) Mark(o.Key, false);
        foreach (var e in Open) Mark(e.id, true);
    }
    private void Mark(string id, bool mine)
    {
        OpenWorld.Home h; if (Marks.ContainsKey(id) || !Find(id, out h)) return;
        var go = new GameObject("Home mark " + id); go.transform.SetParent(transform, false); go.transform.position = h.Step(0.5f);
        var c = mine ? new Color(0.45f, 0.9f, 0.45f) : new Color(1f, 0.85f, 0.25f); string letter = mine ? "?" : "!";
        CozyFx.DataLabel(go.transform, new Vector3(0f, 2.9f, 0f), () => letter, 7f, c);
        MinimapIcon.Add(go, MinimapIconKind.Custom, c, letter, 15f); Marks[id] = go; markMine[id] = mine;
    }

    // ------------------------------------------------------------------ places beside a house

    /// <summary>The i-th free spot beside a house that one can walk to from its door: no wall, no street, no other door.</summary>
    public static Vector3 SpotNear(OpenWorld.Home h, float min, int i)
    {
        Vector3 from = h.Step(1.6f); if (OpenWorld.Instance == null || !OpenWorld.Instance.IsBuilt) return from;
        for (int pass = 0; pass < 2; pass++)   // tight places: closer together
        {
            int found = 0; float apart = pass == 0 ? 2.2f : 1.4f;
            for (float d = min; d < min + 20f; d += pass == 0 ? 1.5f : 0.8f)
                for (int k = 0; k < 26; k++)
                {
                    float a = (k % 2 == 0 ? 1f : -1f) * (90f - k * 3.5f) + h.yaw; Vector3 p = OpenWorld.Instance.OnGround(from + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d);
                    bool taken = false; for (int q = 0; q < found && !taken; q++) taken = (used[q] - p).sqrMagnitude < apart * apart;
                    if (taken || !SpotFree(h, from, p)) continue;
                    if (found < used.Count) used[found] = p; else used.Add(p);
                    if (found++ == i) { Vector3 top = Build.OnGround(p); return Mathf.Abs(top.y - p.y) < 0.6f ? top : p; }   // on the pavement, not on a roof over it
                }
        }
        return Build.OnGround(h.Step(2f));
    }
    private static readonly List<Vector3> used = new List<Vector3>();
    private static bool SpotFree(OpenWorld.Home h, Vector3 from, Vector3 p)
    {
        if (Mathf.Abs(p.y - from.y) > 1.2f) return false; var w = OpenWorld.Instance; if (w == null || !w.HasGroundAt(p)) return false;
        for (int i = 0; i < w.Homes.Count; i++) if ((w.Homes[i].door - p).sqrMagnitude < 2f * 2f) return false;
        if (h.place != "town") { if (w.RoadNear(p, 0.6f)) return false; }
        else if (w.Town != null && w.Town.plan != null) { Vector3 l = w.Town.root.InverseTransformPoint(p); foreach (var s in w.Town.plan.streets) if (s.Contains(l)) return false; }
        if (Physics.CheckCapsule(p + Vector3.up * 0.8f, p + Vector3.up * 1.5f, 0.55f, ~0, QueryTriggerInteraction.Ignore)) return false;
        return !Physics.Linecast(from + Vector3.up, p + Vector3.up, ~0, QueryTriggerInteraction.Ignore);
    }

    // the saplings one planted stay beside the house
    private readonly List<GameObject> grown = new List<GameObject>(); private string grownFor = "";
    public static void Planted(Vector3 p)
    {
        var story = StoryManager.Instance; if (Instance == null) return; string id = story != null && story.HomeMission != null ? story.HomeMission.id.Substring(5) : "";
        if (Instance.grownFor != id) { foreach (var o in Instance.grown) if (o != null) Destroy(o); Instance.grown.Clear(); Instance.grownFor = id; }
        Instance.Grow(p);
    }
    private void Grow(Vector3 p) { var g = FarmProps.Create("sapling", p, 0f, Instance.transform); if (g != null) grown.Add(g); }
    private void Saplings()
    {
        if (grownFor != "" && DoorsNear.ContainsKey(grownFor)) return;   // they stand there already
        string near = ""; foreach (var d in DoorsNear) { var h = Def(d.Key); if (h != null && Helped(d.Key) && (h.job.kind == "plant" || h.job.kind == "teach")) { near = d.Key; break; } }
        if (near == grownFor || (near == "" && DoorsNear.Count > 0)) return;
        foreach (var g in grown) if (g != null) Destroy(g); grown.Clear(); grownFor = near; OpenWorld.Home home; if (near == "" || !Find(near, out home)) return;
        for (int i = 0; i < Def(near).job.count; i++) Grow(SpotNear(home, 3.5f, i));
    }
}
