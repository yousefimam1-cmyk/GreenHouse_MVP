using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class StoryStep
{
    /// <summary>talk | go | drive | find | work | lead | give</summary>
    public string kind;
    public int rest = 0;                       // opens this many days after the step before (a season commission takes its time)
    public string place = "farm";              // farm | field | pen | well | market | a place id of the map
    public float ring = 0f;                    // look for the spot this far from the place (0 = right beside it)
    public string when = "";                   // "night": only after 18:00
    public string who = "", nameEn, nameAr;    // talk / give: character model letter (a c = men, b d = women) and name
    public string prop = "", animal = "";      // find / work: FarmProps id; lead: animal model
    public int count = 1, back = 1;
    public float pace = 0f, extra = 25f;       // pace > 0: a race; seconds = distance / pace + extra. Too late: "back" steps again
    public string good = ""; public float amount; public int money;   // give
    public string textEn, textAr;              // what to do (HUD)
    public string verbEn, verbAr;              // the [E] prompt of a prop
    public string sayEn, sayAr;                // pages split by |
    public string failEn, failAr;
    public string aEn, aAr, bEn, bAr, afterAEn, afterAAr, afterBEn, afterBAr;   // a choice at the end of a talk
    // steps of the neighbours' missions (HomeMissions makes them from Data/Homes): place "home:ID"; kinds photo | guard | plant | job as well
    [NonSerialized] public string mount = "";  // go: "any" = by vehicle or on an animal, "animal" = riding, "horse"
    [NonSerialized] public string to = "";     // lead: bring it here instead of the farm's pen
    [NonSerialized] public Func<string> line, verb;
}
[Serializable]
public class StoryMission
{
    public string id, titleEn, titleAr, giftEn, giftAr, gift, giftA, giftB;   // gift: "prop:bench;good:rose:2;seeds:wheat:3;feed:10;animal:sheep;hearts:neighbour;price:1"
    public int chapter, day = 1, money, xp = 40;
    public StoryStep[] steps;
}
[Serializable] public class StoryChapter { public string titleEn, titleAr, introEn, introAr; }
[Serializable] public class StorySecret { public string id, textEn, textAr, gift; public int money; public float x, z; }   // x, z: metres from the middle of the map
[Serializable] public class StoryFile { public string region; public StoryChapter[] chapters; public StoryMission[] missions, favours, commissions, events; public StorySecret[] secrets; }

/// <summary>
/// The people story that runs beside the farm goals: someone waits for you, and you drive, search, repair, lead a lost
/// animal home, race the sunset or choose between two neighbours. One mission at a time, a new one every day or two.
/// A mission never fails: a lost race starts again from the step before. Steps are plain data (Resources/Data/Story/*.json,
/// one file per map); gifts leave something on the farm. Hidden places (secrets) of the map pay a gift once.
/// Saved: mazraa.story.at (missions done), .step, .pick.{id} (choice), .props (what stands on the farm), .price (percent).
/// </summary>
[MazraaSystem(74)]
public class StoryManager : MonoBehaviour
{
    public static StoryManager Instance { get; private set; }
    private const string K = "mazraa.story.";
    public StoryFile File { get; private set; }
    public int Done { get; private set; }
    /// <summary>Three things can be open: a quick job (a favour, an evening event), a season commission, and the main story.
    /// The first one that can be played now is shown; a commission that rests until tomorrow steps aside.</summary>
    private class Track { public string key; public StoryMission m; public int step, day; }
    private readonly Track quick = new Track { key = "side" }, season = new Track { key = "long" }, main = new Track { key = "main" };
    private readonly Track home = new Track { key = "home" };   // the neighbour's mission that is followed (HomeMissions owns it, guests of a shared farm play it too)
    private Track On => !Enabled && home.m != null ? home : quick.m != null && Enabled ? quick : home.m != null ? home : season.m != null && !Rests(season) ? season : main;
    private static bool Rests(Track t) { int r = t.step < t.m.steps.Length ? t.m.steps[t.step].rest : 0; return r > 0 && CozyFx.Today < t.day + r; }
    public int StepIndex { get { return On.step; } private set { On.step = value; } }
    public StoryMission Side => quick.m;
    public StoryMission Commission => season.m;
    /// <summary>A quick job or a commission ended: its id, and true when it was finished (false: its time was over).</summary>
    public static event Action<string, bool> SideEnded;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => SideEnded = null;
    public float TimeLeft { get; private set; } = -1f;
    public StoryMission Mission => File != null && Done < File.missions.Length && Enabled ? File.missions[Done] : null;
    /// <summary>The mission that can be played now (its day has come).</summary>
    public StoryMission Current { get { if (On == home || (Enabled && On != main)) return On.m; var m = Mission; return m != null && CozyFx.Today >= m.day ? m : null; } }
    public StoryStep Step { get { var m = Current; return m != null && StepIndex < m.steps.Length ? m.steps[StepIndex] : null; } }
    public bool AllDone => File != null && Done >= File.missions.Length;
    public Vector3 Target { get; private set; }
    public readonly List<GameObject> Things = new List<GameObject>();   // what [E] can be pressed on in this step
    public CozyPanel Panel { get; private set; }

    private static bool Enabled => GameModes.HasStory && !NetSession.IsClient;
    private readonly List<StoryFile> files = new List<StoryFile>();
    private GameObject holder, beacon, animal; private readonly List<GameObject> gifts = new List<GameObject>();
    private StoryStep setFor; private bool ready, called, talking, answered; private int pressed, page, pick; private string[] pages; private float timer = 3f; private string hud;
    private static readonly Func<string> Line = () => Instance != null && Instance.shownVoice == Loc.Voice ? Instance.hud : null;

    private void Awake()
    {
        Instance = this;
        foreach (var f in DataPacks.LoadAs<StoryFile>("Story")) if (f != null && f.missions != null) files.Add(f);
        foreach (var f in files)
        {
            foreach (var list in new[] { f.missions, f.favours, f.commissions, f.events })
            {
                if (list == null) continue;
                string at = "story " + f.region + " " + (list == f.missions ? "a" : list == f.favours ? "b" : list == f.commissions ? "c" : "d");
                Prices.Bind(at, list, m => m.money, (m, v) => m.money = Mathf.RoundToInt(v), null, true);
                var steps = new List<StoryStep>(); foreach (var m in list) if (m.steps != null) steps.AddRange(m.steps);
                Prices.Bind(at + " steps", steps.ToArray(), s => s.money, (s, v) => s.money = Mathf.RoundToInt(v), null, true);
            }
            Prices.Bind("secrets " + f.region, f.secrets, s => s.money, (s, v) => s.money = Mathf.RoundToInt(v), null, true);
        }
        Panel = new CozyPanel(transform, "Story UI", 860f);
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
        HudLines.Now(Line, 45);
        MarketManager.PriceMultipliers.Remove(Thanks); MarketManager.PriceMultipliers.Add(Thanks);
        Select();
    }
    private void OnEnable() { GameEvents.NewGameStarted += OnNewGame; GameEvents.RegionChanged += OnRegion; GameEvents.Custom += OnCustom; }
    private void OnDisable() { GameEvents.NewGameStarted -= OnNewGame; GameEvents.RegionChanged -= OnRegion; GameEvents.Custom -= OnCustom; }
    private void OnDestroy() { if (Instance != this) return; Instance = null; HudLines.Status.Remove(Line); MarketManager.PriceMultipliers.Remove(Thanks); }

    private static float Thanks(string good) => 1f + Mathf.Min(10, SaveData.GetInt(K + "price", 0)) * 0.01f;
    private static string T(string en, string ar) => Loc.Pick(en ?? "", ar);

    private void Select()
    {
        File = files.Find(f => f.region == Regions.CurrentId);
        Done = File == null ? 0 : Mathf.Clamp(SaveData.GetInt(K + "at", 0), 0, File.missions.Length);
        main.m = Mission; main.step = SaveData.GetInt(K + "step", 0); Rewind(main);
        foreach (var t in new[] { quick, season })
        {
            t.m = FindSide(SaveData.GetString(K + t.key, "")); t.step = SaveData.GetInt(K + t.key + ".step", 0); t.day = SaveData.GetInt(K + t.key + ".day", 0);
            Rewind(t);
        }
        ClearStep(); timer = 3f;
        foreach (var g in gifts) if (g != null) Destroy(g);
        gifts.Clear();
    }

    // a step that needs a running animal or a clock starts again from the one before
    private static void Rewind(Track t)
    {
        if (t.m == null || t.step < 0 || t.step >= t.m.steps.Length) { t.step = 0; return; }
        while (t.step > 0 && t.m.steps[t.step].pace > 0f) t.step = Mathf.Max(0, t.step - Mathf.Max(1, t.m.steps[t.step].back));
    }

    private void OnRegion(string id) => Select();
    private void Photo() { var s = Step; if (ready && s != null && s.kind == "photo" && Flat(Here, Target) < s.ring) Next(); }
    private void OnCustom(string type, float amount) { if (type == null || Instance != this) return; if (type == "photoTaken") Photo(); if (type.StartsWith("secret_")) OnSecret(type.Substring(7)); else if (type == "use_marqab_climb_tower" || type == "reach_barrage") Glint(); }   // World/WorldEvents
    private void OnNewGame()
    {
        foreach (var f in files)
        {
            foreach (var m in f.missions) SaveData.DeleteKey(K + "pick." + m.id);
            if (f.secrets != null) foreach (var s in f.secrets) SaveData.DeleteKey(K + "secret." + s.id);
        }
        for (int i = 0; i < 80; i++) FarmProps.Forget("story." + i);
        foreach (var sk in Skills) SaveData.DeleteKey(K + "skill." + sk);
        foreach (var k in new[] { "at", "step", "part", "props", "price", "chapter", "side", "side.step", "side.day", "long", "long.step", "long.day" }) SaveData.DeleteKey(K + k);
        Select();
    }

    // ------------------------------------------------------------------ places

    // New places of the big map fall back to an old one while the map does not have them (older worlds, tests).
    private static readonly Dictionary<string, string> Older = new Dictionary<string, string>
    {
        { "old_village", "n_abufahd" }, { "marqab", "silo" }, { "oasis", "fodder" }, { "pivots", "n_alharbi" }, { "camel_market", "town" }, { "date_factory", "town" },
        { "rest_stop", "fuel" }, { "wadi_dam", "dairy" }, { "red_dunes", "n_alotaibi" }, { "quarry", "silo" },
        { "barrage", "ricemill" }, { "bridge_cafe", "n_hassan" }, { "ferry", "ricemill" }, { "island", "n_saad" }, { "fish_lake", "dairy" }, { "station", "town" },
        { "sugar_factory", "gin" }, { "brick_kiln", "n_saad" }, { "ezba", "gin" }, { "moulid", "village" },
    };

    public static Vector3 PlaceOf(string id)
    {
        Vector3 farm = CozyFx.FarmStart;
        if (id != null && id.StartsWith("home:")) { OpenWorld.Home h; return HomeMissions.Find(id.Substring(5), out h) ? h.Step() : farm; }
        switch (id)
        {
            case "farm": return farm;
            case "field": return FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0 ? FarmFields.Instance.Fields[0].center : farm;
            case "pen": return AnimalPen.Instance != null ? AnimalPen.Instance.transform.position : farm;
            case "market": return DeliveryZone.Market != null ? DeliveryZone.Market.transform.position : farm;
            case "well": var w = FindAnyObjectByType<WellController>(); return w != null ? w.transform.position : farm;
        }
        var world = OpenWorld.Instance;
        if (world != null && world.IsBuilt)
        {
            foreach (var p in world.Layout.Pois) if (p.id == id) return p.arrival;
            if (Older.TryGetValue(id, out var old)) foreach (var p in world.Layout.Pois) if (p.id == old) return p.arrival;
        }
        return farm;
    }

    private static Vector3 Here
    {
        get { return Vehicle.Current != null ? Vehicle.Current.transform.position : CozyFx.Player != null ? CozyFx.Player.position : CozyFx.FarmStart; }
    }
    private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }

    // ------------------------------------------------------------------ steps

    private void ClearStep()
    {
        if (Panel != null && talking) Panel.Close();
        if (holder != null) Destroy(holder);
        holder = null; beacon = null; animal = null; Things.Clear();
        ready = called = talking = false; pressed = 0; TimeLeft = -1f; hud = null;
    }

    // a step that takes several presses (pick up three, mend four posts) goes on where it was left
    private void Resume(StoryStep s)
    {
        var p = SaveData.GetString(K + "part", "").Split('|'); int at, n;
        if (p.Length < 3 || Current == null || p[0] != Current.id || !int.TryParse(p[1], out at) || at != StepIndex || !int.TryParse(p[2], out n) || n >= s.count) return;
        pressed = n;
        if (s.kind != "find" && s.kind != "plant") return;
        for (int i = 0; i < n && Things.Count > 1; i++) { Things[0].SetActive(false); Things.RemoveAt(0); }
        if (Things.Count > 0) Target = Things[0].transform.position;
    }

    private static bool Dark => WorldClock.Instance != null && WorldClock.Instance.IsNight;

    private void SetUp(StoryStep s)
    {
        ready = true; setFor = s;
        holder = new GameObject("Story step"); holder.transform.SetParent(transform, false);
        Vector3 c = PlaceOf(s.place); int seed = Done * 7 + StepIndex;
        OpenWorld.Home house = default; bool atHome = s.place.StartsWith("home:") && HomeMissions.Find(s.place.Substring(5), out house);
        if (atHome) Target = s.kind == "talk" || s.kind == "give" || s.kind == "go" ? c : HomeMissions.SpotNear(house, Mathf.Max(3f, s.ring), 0);
        else Target = s.kind == "go" || s.kind == "drive" || s.kind == "photo" || s.kind == "job" ? Build.OnGround(c) : FarmProps.Spot(c, Mathf.Max(4f, s.ring), Mathf.Max(60f, s.ring + 50f), 1.4f, seed * 67.5f);
        switch (s.kind)
        {
            case "talk": case "give": Person(s, seed); break;
            case "find":
                for (int i = 0; i < Mathf.Max(1, s.count); i++) Thing(s, i == 0 ? Target : atHome ? HomeMissions.SpotNear(house, Mathf.Max(3f, s.ring), i) : FarmProps.Spot(c, Mathf.Max(6f, s.ring) + i * 7f, 120f, 1.4f, seed * 67.5f + i * 135f));
                break;
            case "work": Thing(s, Target); break;
            case "plant":
                for (int i = 0; i < Mathf.Max(1, s.count); i++) Thing(s, i == 0 ? Target : HomeMissions.SpotNear(house, Mathf.Max(3f, s.ring), i));
                if (s.who == "kid") Kid(Target);
                break;
            case "guard": Coop(); break;
            case "lead":
                var a = Actor.Spawn(s.animal, s.animal == "chicken" ? 0.45f : s.animal == "cat" || s.animal == "dog" ? 0.7f : 1.5f, true, ActorMode.Stand, Target, holder.transform);
                animal = a != null ? a.gameObject : new GameObject("Lost animal");
                if (a == null) { animal.transform.SetParent(holder.transform, false); animal.transform.position = Target; Build.Part(PrimitiveType.Capsule, animal.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 0.6f, 1f), Build.Mat(new Color(0.8f, 0.7f, 0.55f), 0.2f)); }
                CozyFx.MakeInteractable(animal, new Vector3(0f, 0.7f, 0f), new Vector3(1.8f, 1.6f, 1.8f), () => Loc.Display("[E] " + Verb(s)), CallAnimal).available = () => !called;
                animal.name = NpcBump.LostAnimal; animal.GetComponent<BoxCollider>().isTrigger = true;
                Things.Add(animal);
                break;
        }
        Resume(s);
        if (s.pace > 0f) TimeLeft = Flat(Here, Target) / s.pace + s.extra;
        Beacon();
    }

    private void Person(StoryStep s, int seed)
    {
        bool female = s.who == "b" || s.who == "d";
        var a = Actor.Spawn("Characters/character-" + (female ? "female-" : "male-") + (s.who == "" ? "c" : s.who), 1.6f, true, ActorMode.Stand, Target, holder.transform);
        GameObject go = a != null ? a.gameObject : new GameObject("Story person");
        if (a == null) { go.transform.SetParent(holder.transform, false); go.transform.position = Target; CozyFx.PrimitivePerson(go.transform, Appearance.ThobeColors[0]); }
        if (s.place.StartsWith("home:")) { seed = HomeMissions.LookOf(s.place.Substring(5)); HomeMissions.HideResident(); }
        AppearancePanel.DressNpc(go, female, seed);
        Vector3 look = PlaceOf(s.place) - Target; look.y = 0f;
        OpenWorld.Home h; if (s.place.StartsWith("home:") && HomeMissions.Find(s.place.Substring(5), out h)) { go.transform.position = h.Step(0.8f); look = h.Step(3f) - h.Step(0.8f); }
        if (look.sqrMagnitude > 0.1f) go.transform.rotation = Quaternion.LookRotation(look);
        CozyFx.DataLabel(go.transform, new Vector3(0f, 2.2f, 0f), () => Loc.Display(T(s.nameEn, s.nameAr)), 2f, new Color(1f, 0.82f, 0.45f));
        CozyFx.MakeInteractable(go, new Vector3(0f, 0.9f, 0f), new Vector3(1f, 1.9f, 1f), () => PersonPrompt(s), () => { if (s.kind == "give") Give(s); else Talk(s); });
        go.GetComponent<BoxCollider>().isTrigger = true;   // a truck does not crash into a story
        Things.Add(go);
    }

    private static string PersonPrompt(StoryStep s)
    {
        string n = T(s.nameEn, s.nameAr);
        if (s.kind != "give") return Loc.Display(Loc.Raw("[E] Talk to") + " " + n);
        return Loc.Display("[E] " + Loc.Raw("Give") + " " + GiveText(s) + " - " + n);
    }
    private static string GiveText(StoryStep s)
    {
        var eco = EconomyManager.Instance; var g = eco != null && s.good != "" ? eco.Good(s.good) : null;
        return g != null ? s.amount.ToString("0.#") + " " + EconomyManager.Unit(g) + " " + EconomyManager.GoodName(g) : s.money.ToString("N0") + " " + Loc.Raw("SAR");
    }

    private void Thing(StoryStep s, Vector3 pos)
    {
        var go = FarmProps.Create(s.prop == "" ? "sack" : s.prop, pos, (pos.x * 37f) % 360f, holder.transform);
        if (go == null) return;
        CozyFx.MakeInteractable(go, new Vector3(0f, 0.8f, 0f), new Vector3(2.4f, 1.8f, 2.4f), () => Loc.Display("[E] " + Verb(s) + (s.kind == "work" && s.count > 1 ? "  " + pressed + "/" + s.count : "")), () => Use(s, go));
        go.GetComponent<BoxCollider>().isTrigger = true;
        Things.Add(go);
    }

    private void Use(StoryStep s, GameObject go)
    {
        if (Step != s || !Things.Contains(go)) return;
        pressed++;
        if (pressed < s.count && On != home) SaveData.SetString(K + "part", Current.id + "|" + StepIndex + "|" + pressed);   // half done survives a load
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        if (s.kind == "plant") HomeMissions.Planted(go.transform.position);
        if (s.kind == "find" || s.kind == "plant") { Things.Remove(go); go.SetActive(false); if (Things.Count > 0) { Target = Things[0].transform.position; Beacon(); } }
        if (pressed >= Mathf.Max(1, s.count)) Next();
    }

    private void Give(StoryStep s)
    {
        var eco = EconomyManager.Instance;
        if (Step != s || eco == null) return;
        if (On == home) { if (eco.Stored(s.good) < s.amount - 0.01f) CozyFx.Alert(Loc.Display(Loc.Raw("You still need") + " " + GiveText(s))); else Next(); return; }   // the host takes the goods
        bool ok = s.good != "" ? eco.TakeGood(s.good, s.amount) : eco.Money >= s.money;
        if (!ok) { CozyFx.Alert(Loc.Display(Loc.Raw("You still need") + " " + GiveText(s))); return; }
        if (s.good == "" && s.money > 0) eco.Spend(s.money);
        if (string.IsNullOrEmpty(s.sayEn)) Next(); else Talk(s);
    }

    private void CallAnimal()
    {
        if (called || animal == null) return;
        called = true;
        var a = animal.GetComponent<Actor>();
        if (a != null) { a.speed = 5.5f; a.mode = ActorMode.FollowPlayer; }
        CozyFx.Hearts(animal.transform.position + Vector3.up * 1.6f);
        Things.Clear();
        string to = Step != null ? Step.to : "";
        Target = !string.IsNullOrEmpty(to) ? PlaceOf(to) : Build.OnGround(AnimalPen.Instance != null ? PlaceOf("pen") : CozyFx.FarmStart);
        Beacon();
    }
    public bool AnimalFollows => called;

    private void Next()
    {
        var m = Current; var t = On; if (m == null) return;
        if (t == home) { int at = t.step; ClearStep(); timer = 0.6f; HomeMissions.Instance.Advance(m.id, at); return; }   // the host decides, SetHome brings the next step
        ClearStep(); SaveData.DeleteKey(K + "part");
        t.step++;
        SaveStep(t);
        if (t.step >= m.steps.Length) { if (t == main) Finish(m); else End(t, true); } else SaveData.Save();
        timer = 0f;
    }

    private void Fail(StoryStep s)
    {
        string msg = T(s.failEn, s.failAr);
        CozyFx.Alert(Loc.Display(msg != "" ? msg : Loc.Raw("Too late - try once more")));
        ClearStep();
        if (On == home) { timer = 1f; HomeMissions.Instance.Back(home.m.id, home.step); return; }
        StepIndex = Mathf.Max(0, StepIndex - Mathf.Max(1, s.back));
        SaveStep(On);
        timer = 1f;
    }

    private static void SaveStep(Track t)
    {
        if (t.key == "main") { SaveData.SetInt(K + "step", t.step); return; }
        t.day = CozyFx.Today;
        SaveData.SetInt(K + t.key + ".step", t.step); SaveData.SetInt(K + t.key + ".day", t.day);
    }

    public StoryMission FindSide(string id)
    {
        if (File == null || string.IsNullOrEmpty(id)) return null;
        foreach (var l in new[] { File.favours, File.commissions, File.events }) if (l != null) foreach (var m in l) if (m.id == id) return m;
        return null;
    }

    /// <summary>Begin a favour or evening event (quick), or a season commission. False while one of its kind is open or a talk goes on.</summary>
    public bool StartSide(string id)
    {
        var m = FindSide(id);
        var t = m != null && File.commissions != null && Array.IndexOf(File.commissions, m) >= 0 ? season : quick;
        if (m == null || t.m != null || talking || !Enabled) return false;
        ClearStep();
        t.m = m; t.step = 0; timer = 0f;
        SaveData.SetString(K + t.key, id); SaveStep(t); SaveData.Save();
        return true;
    }

    /// <summary>The neighbour's mission that is followed now (null = none) and its step. Nothing changes when it is the same.</summary>
    public void SetHome(StoryMission m, int step)
    {
        if (home.m == m && home.step == step) return;
        bool same = home.m == m, shown = On == home; if (shown || m != null) ClearStep();
        home.m = m; home.step = step; timer = 0f;
        // still at the door after the last step: he goes on talking
        var s = Step; if (same && On == home && s != null && s.kind == "talk" && Flat(Here, PlaceOf(s.place)) < 6f && Vehicle.Current == null) { SetUp(s); Talk(s); }
    }
    public StoryMission HomeMission => home.m;

    /// <summary>[E] on the door of the house where the open step waits: the same as talking to the one who stands there.</summary>
    public bool UseDoor(string id)
    {
        var s = Step; if (On != home || s == null || s.place != "home:" + id || (s.kind != "talk" && s.kind != "give")) return false;
        if (!ready || setFor != s) { ClearStep(); SetUp(s); }
        if (s.kind == "give") Give(s); else Talk(s);
        return true;
    }

    // ---- a night at the hen house: foxes come one by one and run when somebody stands in their way

    private GameObject fox; private bool foxOff; private float foxWait;
    private void Coop()
    {
        FarmProps.Create("coop", Target, 0f, holder.transform);
        for (int i = 0; i < 3; i++) { var a = Actor.Spawn("chicken", 0.4f, false, ActorMode.Wander, Build.OnGround(Target + new Vector3(i - 1f, 0f, 1.4f)), holder.transform); if (a != null) { a.home = Target; a.radius = 2f; a.speed = 0.4f; } }
        fox = null; foxWait = 4f;
    }
    public GameObject Fox => fox;
    private void Guard(StoryStep s)
    {
        if (fox == null)
        {
            if (Flat(Here, Target) > 25f || (foxWait -= Time.deltaTime) > 0f) return;
            Vector3 from = Target; for (int i = 0; i < 12; i++) { float a = (pressed * 137f + i * 30f) * Mathf.Deg2Rad; from = Target + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 22f; if (!Physics.Linecast(from + Vector3.up, Target + Vector3.up, ~0, QueryTriggerInteraction.Ignore)) break; }
            var f = Actor.Spawn("fox", 0.8f, false, ActorMode.Remote, Build.OnGround(from), holder.transform);
            fox = f != null ? f.gameObject : new GameObject("Fox"); if (f == null) { fox.transform.SetParent(holder.transform, false); fox.transform.position = Build.OnGround(from); Build.Part(PrimitiveType.Capsule, fox.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.3f, 0.3f, 0.6f), Build.Mat(new Color(0.8f, 0.45f, 0.2f), 0.2f)); }
            foxOff = false; return;
        }
        Vector3 at = fox.transform.position, way = foxOff ? at - Target : Target - at; way.y = 0f; float left = way.magnitude;
        if (!foxOff && Vehicle.Current == null && Flat(Here, at) < 4.5f)
        {
            foxOff = true; pressed++; CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("The fox runs: {0} of {1}"), pressed, s.count)));
            if (pressed >= s.count) { Next(); return; }
        }
        else if (!foxOff && left < 1.6f) { foxOff = true; CozyFx.Alert(Loc.T("The fox got an egg - stay closer to the hens")); }
        if (foxOff && left > 26f) { Destroy(fox); fox = null; foxWait = 3f; return; }
        way /= Mathf.Max(0.01f, left); fox.transform.position = Build.OnGround(at + way * ((foxOff ? 7f : 2.4f) * Time.deltaTime)); fox.transform.rotation = Quaternion.LookRotation(way);
    }

    private void Kid(Vector3 at)
    {
        var a = Actor.Spawn("Characters/character-male-a", 1.15f, true, ActorMode.Stand, Build.OnGround(at + new Vector3(0.9f, 0f, 0.4f)), holder.transform); if (a == null) return;
        if (a.Person != null) a.Person.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, false, 3, "child")); else NpcWardrobe.DressRegional(a.gameObject, false, 3);
        a.transform.rotation = Quaternion.LookRotation(new Vector3(-0.9f, 0f, -0.4f));
    }

    private static bool Mounted(StoryStep s) => string.IsNullOrEmpty(s.mount) || (s.mount == "any" && (Vehicle.Current != null || AnimalRide.Riding)) || (s.mount == "animal" && AnimalRide.Riding) || (s.mount == "horse" && AnimalRide.Riding && AnimalRide.Code == "h");
    private static string Verb(StoryStep s) => s.verb != null ? s.verb() : T(s.verbEn, s.verbAr);
    private static string LineOf(StoryStep s) => s.line != null ? s.line() : T(s.textEn, s.textAr);

    /// <summary>The time of a quick job is over: nothing is lost, the story goes on where it was.</summary>
    public void DropSide() { if (quick.m != null) End(quick, false); }

    private void End(Track t, bool finished)
    {
        var m = t.m;
        ClearStep(); t.m = null; t.step = 0;
        SaveData.SetString(K + t.key, "");
        if (finished) Reward(m);
        SaveData.Save(); timer = 1f;
        SideEnded?.Invoke(m.id, finished);
    }

    private void Finish(StoryMission m)
    {
        Done++; main.step = 0; main.m = Mission;
        SaveData.SetInt(K + "at", Done); SaveData.SetInt(K + "step", 0);
        Reward(m);
        SaveData.Save();
        timer = 3f;
    }

    private void Reward(StoryMission m)
    {
        if (m.money > 0 && EconomyManager.Instance != null) using (Ledger.As(Ledger.Rewards)) EconomyManager.Instance.AddMoney(m.money);
        GiveGift(m.gift);
        int choice = SaveData.GetInt(K + "pick." + m.id, 0);
        GiveGift(choice == 1 ? m.giftA : choice == 2 ? m.giftB : null);
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(m.xp);
        string gift = T(m.giftEn, m.giftAr);
        CozyFx.Alert(Loc.Display(Loc.Raw("Story complete") + ": " + T(m.titleEn, m.titleAr) + (m.money > 0 ? "  +" + m.money.ToString("N0") + " " + Loc.Raw("SAR") : "") + (gift != "" ? "\n" + gift : "")));
        GameEvents.RaiseCustom("story", 1f); GameEvents.RaiseCustom("story_" + m.id, 1f);
    }

    // ------------------------------------------------------------------ talking

    private void Talk(StoryStep s)
    {
        if (Step != s || talking) return;
        talking = true; answered = false; page = 0; pick = 1;
        pages = T(s.sayEn, s.sayAr).Split('|');
        if (Things.Count > 0 && Things[0] != null) { var a = Things[0].GetComponent<Actor>(); if (a != null) a.React("emote-yes", 1.2f); }
        Panel.Open(); ShowPage();
    }

    private bool Asks(StoryStep s) => !answered && !string.IsNullOrEmpty(s.aEn);

    private void ShowPage()
    {
        var s = Step; var lines = new List<string>();
        if (page < pages.Length) lines.Add(pages[page].Trim());
        bool ask = Asks(s) && page == pages.Length - 1;
        if (ask) { lines.Add(""); lines.Add((pick == 1 ? "> " : "   ") + "[1] " + T(s.aEn, s.aAr)); lines.Add((pick == 2 ? "> " : "   ") + "[2] " + T(s.bEn, s.bAr)); }
        Panel.Show(T(s.nameEn, s.nameAr), lines, ask ? Loc.Raw("Up / Down: choose   [Enter] Decide") : Loc.Raw("[Enter] Continue"));
    }

    /// <summary>Turn the page; on the last page of a choice, take answer 1 or 2 (0 = the marked one).</summary>
    public void NextPage(int answer = 0)
    {
        var s = Step;
        if (!talking || s == null) return;
        if (Asks(s) && page == pages.Length - 1)
        {
            if (answer != 0) pick = answer;
            answered = true;
            SaveData.SetInt(K + "pick." + Current.id, pick);
            string after = pick == 1 ? T(s.afterAEn, s.afterAAr) : T(s.afterBEn, s.afterBAr);
            if (after != "") { var l = new List<string>(pages); l.AddRange(after.Split('|')); pages = l.ToArray(); page++; ShowPage(); return; }
        }
        page++;
        if (page < pages.Length) { ShowPage(); return; }
        Next();
    }
    public bool Talking => talking;
    /// <summary>One line about the open story step ("Abu Saleh is waiting by the house"), or null.</summary>
    public string WhoWaits() { var s = Step; return s != null ? LineOf(s) : null; }
    public static int Choice(string mission) => SaveData.GetInt(K + "pick." + mission, 0);

    private void TalkInput()
    {
        if (Time.frameCount == Panel.OpenedFrame) return;
        if (Panel.CloseRequested || !Panel.IsOpen) { talking = false; Panel.Close(); return; }   // walk away: the talk waits
        var pad = Gamepad.current; var s = Step; bool ask = s != null && Asks(s) && page == pages.Length - 1;
        if (ask)
        {
            int d = CozyKeys.Digit();
            if (d == 1 || d == 2) { NextPage(d); return; }
            if (CozyKeys.Down("up") || CozyKeys.Down("down") || (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame))) { pick = 3 - pick; ShowPage(); return; }
        }
        if (MenuNav.TutorialNext() || CozyKeys.Down("e") || (pad != null && pad.buttonSouth.wasPressedThisFrame)) NextPage();
    }

    // ------------------------------------------------------------------ gifts

    /// <summary>Hand out a gift list ("prop:bench;good:rose:2;...").</summary>
    public void GiveGift(string list)
    {
        var eco = EconomyManager.Instance;
        if (string.IsNullOrEmpty(list) || eco == null) return;
        foreach (var g in list.Split(';'))
        {
            var p = g.Split(':'); string what = p.Length > 1 ? p[1] : ""; float n = 1f;
            if (p.Length > 2) float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n);
            switch (p[0])
            {
                case "prop":
                    string have = SaveData.GetString(K + "props", "");
                    SaveData.SetString(K + "props", have + (have == "" ? "" : ";") + what); ShowGifts(); break;
                case "good": eco.AddGood(what, n); break;
                case "seeds": eco.AddSeeds(what, Mathf.RoundToInt(n)); break;
                case "feed": float f; float.TryParse(what, out f); eco.AddFeed(f); break;
                case "animal": eco.AddAnimal(what); if (AnimalPen.Instance != null) AnimalPen.Instance.SyncAnimals(true); break;
                case "hearts":
                    string key = "mazraa.cozy.v." + what + ".hearts"; SaveData.SetInt(key, Mathf.Min(Villagers.MaxHearts, SaveData.GetInt(key, 0) + 1)); break;
                case "skill": SaveData.SetInt(K + "skill." + what, 1); break;
                case "price": int pc; int.TryParse(what, out pc); SaveData.SetInt(K + "price", SaveData.GetInt(K + "price", 0) + pc); break;
            }
        }
    }

    /// <summary>An ability the farm found out in the world: "handwater" (water by hand on restriction days), "slowdry" (fields dry slower),
    /// "bigload" (30 kg more on the truck), "earlyturn" (the canal turn comes a day earlier).</summary>
    public static bool Skill(string id) => Instance != null && SaveData.GetInt(K + "skill." + id, 0) == 1;
    public static readonly string[] Skills = { "handwater", "slowdry", "bigload", "earlyturn" };

    private void ShowGifts()
    {
        if (OpenWorld.Instance != null && !OpenWorld.Instance.IsBuilt) return;
        var all = SaveData.GetString(K + "props", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = gifts.Count; i < all.Length; i++)
        {
            Vector3 pos = FarmProps.Remembered("story." + i, CozyFx.FarmStart, 9f, 70f, 1.8f, i * 47f), look = CozyFx.FarmStart - pos;
            gifts.Add(FarmProps.Create(all[i], pos, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, transform));
        }
    }

    // ---- from the tower (Najd) or the barrage (Delta): the hidden places not found yet glint for a minute

    public readonly List<GameObject> Glints = new List<GameObject>(); private float glintEnd;
    public int Glint()
    {
        foreach (var g in Glints) if (g != null) Destroy(g);
        Glints.Clear();
        var w = OpenWorld.Instance;
        if (File == null || File.secrets == null || w == null || !w.IsBuilt) return 0;
        foreach (var s in File.secrets)
        {
            Vector3 p = w.Layout.Center + new Vector3(s.x, 0f, s.z);
            if (Glints.Count >= 3 || SaveData.GetInt(K + "secret." + s.id, 0) == 1 || !w.HasGroundAt(p)) continue;
            var go = new GameObject("Glint " + s.id); go.transform.SetParent(transform, false); go.transform.position = Build.OnGround(p);
            Build.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 40f, 0f), new Vector3(1.6f, 40f, 1.6f), Build.Mat(new Color(1f, 0.95f, 0.8f), 0.2f, 0f, new Color(3f, 2.4f, 1.4f)), "Light");
            MinimapIcon.Add(go, MinimapIconKind.Custom, new Color(1f, 0.95f, 0.7f), "?", 20f);
            Glints.Add(go);
        }
        glintEnd = Time.time + 60f;
        if (Glints.Count > 0) CozyFx.Alert(Loc.Display(Loc.Raw("From up here you see three glints - go and look")));
        return Glints.Count;
    }

    /// <summary>A hidden place of the map was found (WorldEvents.SecretFound): its gift, once.</summary>
    public bool OnSecret(string id)
    {
        var s = File != null && File.secrets != null ? Array.Find(File.secrets, x => x.id == id) : null;
        if (s == null || SaveData.GetInt(K + "secret." + id, 0) == 1) return false;
        SaveData.SetInt(K + "secret." + id, 1);
        if (s.money > 0 && EconomyManager.Instance != null) using (Ledger.As(Ledger.Rewards)) EconomyManager.Instance.AddMoney(s.money);
        GiveGift(s.gift);
        CozyFx.Alert(Loc.Display(T(s.textEn, s.textAr)));
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(50f);
        GameEvents.RaiseCustom("secret", 1f);
        SaveData.Save();
        return true;
    }

    // ------------------------------------------------------------------ each frame

    private void Beacon()
    {
        if (beacon == null)
        {
            beacon = new GameObject("Story beacon"); beacon.transform.SetParent(holder.transform, false);
            Build.Part(PrimitiveType.Cylinder, beacon.transform, new Vector3(0f, 9f, 0f), new Vector3(0.12f, 6f, 0.12f), Build.Mat(new Color(1f, 0.7f, 0.25f), 0.2f, 0f, new Color(1.8f, 1f, 0.3f)), "Light");
            MinimapIcon.Add(beacon, MinimapIconKind.Custom, new Color(1f, 0.7f, 0.2f), "!", 24f);
        }
        beacon.transform.position = Build.OnGround(Target);
    }

    private void Update()
    {
        if (Glints.Count > 0 && Time.time >= glintEnd) { foreach (var g in Glints) if (g != null) Destroy(g); Glints.Clear(); }
        if (talking) { TalkInput(); return; }
        if (ready && setFor != null && setFor.kind == "guard" && Step == setFor && Dark) Guard(setFor);
        if (TimeLeft > 0f && ready) { TimeLeft -= Time.deltaTime; if (TimeLeft <= 0f) { Fail(Step); return; } }
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 0.25f;
        if (File == null || (!Enabled && home.m == null) || (OpenWorld.Instance != null && !OpenWorld.Instance.IsBuilt)) { hud = null; return; }
        if (Enabled) ShowGifts();
        var s = Step;
        if (s == null) { hud = null; if (ready) ClearStep(); return; }
        ChapterCard();
        if (s.when == "night" && !Dark && ready && !called) ClearStep();   // the sun came up: it waits for the next evening
        if (s.when == "night" && !Dark && !ready) { shownVoice = Loc.Voice; hud = Loc.Display(LineOf(s) + "  (" + Loc.Raw("after 18:00") + ")"); return; }
        if (ready && setFor != s) ClearStep();   // another job came first
        if (!ready) SetUp(s);
        float d = Flat(Here, Target);
        if (s.kind == "go" || s.kind == "drive")
        {
            if (d < 14f && (s.kind == "go" ? Mounted(s) : Vehicle.Current != null)) { Next(); return; }
        }
        else if (s.kind == "lead" && called)
        {
            if (animal != null && Flat(animal.transform.position, Here) > 35f) animal.transform.position = Build.OnGround(Here - (Target - Here).normalized * 8f);   // it runs after the truck
            if (d < 13f) { Next(); return; }
        }
        Hud(s, d);
    }

    private int shownM = -1, shownT = -1; private StoryStep shownStep; private bool shownCalled; private int shownVoice = -1;
    private void Hud(StoryStep s, float d)
    {
        int m = Mathf.RoundToInt(d / 5f) * 5, t = TimeLeft > 0f ? Mathf.CeilToInt(TimeLeft) : -1;
        if (hud != null && m == shownM && t == shownT && s == shownStep && called == shownCalled && shownVoice == Loc.Voice) return;
        shownM = m; shownT = t; shownStep = s; shownCalled = called; shownVoice = Loc.Voice;
        string text = !called ? LineOf(s) : string.IsNullOrEmpty(s.to) ? Loc.Raw("Lead it home to the pen") : string.Format(Loc.Raw("Lead it back to {0}"), HomeMissions.NameOf(s.to.Substring(5)));
        hud = Loc.Display(text + "  " + m + " " + Loc.Raw("m") + (t >= 0 ? "  " + t / 60 + ":" + (t % 60).ToString("00") : ""));
    }

    private void ChapterCard()
    {
        var m = Current;
        if (m == null || On != main || File.chapters == null || m.chapter >= File.chapters.Length || SaveData.GetInt(K + "chapter", 0) > m.chapter) return;
        var cm = CampaignManager.Instance;
        if (cm == null || cm.CardOpen || GameMenu.IsOpen || (UIManager.Instance != null && UIManager.Instance.IsUIOpened)) return;
        SaveData.SetInt(K + "chapter", m.chapter + 1);
        var c = File.chapters[m.chapter];
        cm.Show(Glyphs.Apply("<size=70%><color=#FAC240><b>" + Loc.T("STORY") + "</b></color></size>\n<size=150%><b>" + Loc.Display(T(c.titleEn, c.titleAr)) + "</b></size>\n\n" + Loc.Display(T(c.introEn, c.introAr))
            + "\n\n<size=70%><color=#FFFFFF99>" + (GameInput.UsingGamepad ? Loc.T("[D-pad right] Continue") : Loc.T("[Enter] Continue")) + "</color></size>"), 14f);
    }

    /// <summary>Story chapters for the campaign page.</summary>
    public string Overview()
    {
        if (File == null || File.chapters == null) return "";
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < File.chapters.Length; i++)
        {
            int all = 0, done = 0;
            for (int k = 0; k < File.missions.Length; k++) if (File.missions[k].chapter == i) { all++; if (k < Done) done++; }
            sb.Append(Loc.Display(T(File.chapters[i].titleEn, File.chapters[i].titleAr))).Append("   <color=").Append(done == all ? "#9BE07A>" : done > 0 ? "#FAC240>" : "#FFFFFF66>").Append(done).Append('/').Append(all).Append("</color>\n");
        }
        return sb.ToString();
    }
}
