using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class FazaGuest { public string id, nameEn, nameAr, model; public string[] linesEn, linesAr; }
[Serializable] public class FazaMap { public string region, titleEn, titleAr; public FazaGuest[] guests; }
[Serializable] public class FazaFile { public int foodPerGuest = 40, everyDays = 4, favourDays = 5; public FazaMap[] maps; }

/// <summary>
/// Faz'a (the shared work of the neighbours): one evening you call from the fire, the next morning at 07:00 the neighbours
/// come and work beside you until 11:00 - harvest and sow, raise a building, fill the ditches or shut the farm before a
/// storm. Nobody is paid: you pour the coffee, at 09:00 you carry the tray round (all served within a minute = they work a
/// quarter faster), at 11:00 everybody eats from one mat. Each family that came is owed one favour; while a favour is open
/// no new call goes out. Nothing is ever lost by saying no. Data: Resources/Data/faza.json, the favours are story missions.
/// Saved: mazraa.faza.job / .day / .next / .guests / .served / .ate / .work / .owed.
/// </summary>
[MazraaSystem(76)]
public class FazaManager : MonoBehaviour
{
    public static FazaManager Instance { get; private set; }
    private const string K = "mazraa.faza.";
    public const float Seven = 1f / 24f, Nine = 3f / 24f, Eleven = 5f / 24f, Leave = 5.6f / 24f;   // the day starts at 06:00
    /// <summary>A guest needs three times as long for a job as the player does.</summary>
    public const float GuestJobSeconds = 15f;
    public static readonly string[] Jobs = { "harvest", "build", "water", "storm" };

    public FazaFile Data { get; private set; }
    public string Job { get; private set; } = "";
    public int Day { get; private set; }
    public int Work { get; private set; }
    public bool Served { get; private set; }
    public bool Ate { get; private set; }
    public readonly List<string> Coming = new List<string>();
    public readonly List<GameObject> People = new List<GameObject>();
    private readonly List<bool> cup = new List<bool>();
    private readonly List<float> next = new List<float>();
    private readonly List<TMPro.TextMeshPro> bubbles = new List<TMPro.TextMeshPro>();
    private GameObject fire, tray, mat; private bool carrying; private float trayStart, slow, jokeAt, mealEnd; private int joke;
    private CozyPanel panel; private readonly List<string> offered = new List<string>(); private string hud;
    /// <summary>Another system can take the food from its own store (coffee pot and bread); true = paid.</summary>
    public static Func<int, bool> FoodStore;
    private static readonly Func<string> Line = () => Instance != null ? Instance.hud : null;

    private static WorldClock Clock => WorldClock.Instance;
    private static string T(string en, string ar) => Loc.Pick(en, ar);

    private void Awake()
    {
        Instance = this;
        var ta = Resources.Load<TextAsset>("Data/faza");
        try { if (ta != null) Data = JsonUtility.FromJson<FazaFile>(ta.text); }
        catch (Exception e) { Debug.LogError("[Faza] Invalid faza.json: " + e.Message); }
        if (Data == null) Data = new FazaFile();
        if (Data.maps == null) Data.maps = new FazaMap[0];
        panel = new CozyPanel(transform, "Faza UI", 820f);
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
        HudLines.Now(Line, 48);
        Load();
    }
    private void OnEnable() { GameEvents.NewGameStarted += Clear; GameEvents.RegionChanged += OnRegion; WorldClock.DayStarted += OnDay; StoryManager.SideEnded += OnFavour; }
    private void OnDisable() { GameEvents.NewGameStarted -= Clear; GameEvents.RegionChanged -= OnRegion; WorldClock.DayStarted -= OnDay; StoryManager.SideEnded -= OnFavour; }
    private void OnDestroy() { if (Instance == this) Instance = null; HudLines.Status.Remove(Line); }

    private void Load()
    {
        Job = SaveData.GetString(K + "job", ""); Day = SaveData.GetInt(K + "day", 0); Work = SaveData.GetInt(K + "work", 0);
        Served = SaveData.GetInt(K + "served", 0) == 1; Ate = SaveData.GetInt(K + "ate", 0) == 1;
        Coming.Clear(); Coming.AddRange(SaveData.GetString(K + "guests", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
    }
    private void Store()
    {
        SaveData.SetString(K + "job", Job); SaveData.SetInt(K + "day", Day); SaveData.SetInt(K + "work", Work);
        SaveData.SetInt(K + "served", Served ? 1 : 0); SaveData.SetInt(K + "ate", Ate ? 1 : 0); SaveData.SetString(K + "guests", string.Join(",", Coming.ToArray()));
    }
    private void Clear()
    {
        foreach (var k in new[] { "job", "day", "next", "guests", "served", "ate", "work", "owed", "asked" }) SaveData.DeleteKey(K + k);
        OnRegion("");
    }
    private void OnRegion(string id) { SendHome(); if (fire != null) Destroy(fire); fire = null; Load(); }

    // ------------------------------------------------------------------ who can come

    public FazaMap Map { get { string r = Regions.CurrentId; return Array.Find(Data.maps, m => m.region == r); } }
    public FazaGuest Guest(string id) { var m = Map; return m == null ? null : Array.Find(m.guests, g => g.id == id); }

    /// <summary>After the pump of the neighbour was repaired (story) and one neighbour likes you (2 hearts).</summary>
    public bool Unlocked
    {
        get
        {
            var s = StoryManager.Instance;
            if (Map == null || s == null || s.File == null || NetSession.IsClient) return false;
            int pump = Array.FindIndex(s.File.missions, m => m.id == "n_pump" || m.id == "d_pump");
            return pump >= 0 && s.Done > pump && Villagers.BestHearts() >= 2f;
        }
    }
    /// <summary>3 neighbours; 4 when three people know you well; 6 for a farm of level 9.</summary>
    public int GuestCount
    {
        get
        {
            if (FarmLevel.Instance != null && FarmLevel.Instance.Level >= 9) return Mathf.Min(6, Map.guests.Length);
            int friends = 0; foreach (var id in Villagers.Ids) if (Villagers.Hearts(id) >= 2) friends++;
            return friends >= 3 ? 4 : 3;
        }
    }
    public List<string> Owed => new List<string>(SaveData.GetString(K + "owed", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
    public int Food => Prices.Cost(GuestCount * Data.foodPerGuest);

    /// <summary>English Loc key why nobody can be called now, or null.</summary>
    public string BlockReason()
    {
        if (!Unlocked) return "Nobody here knows you well enough yet";
        if (Job != "") return "The neighbours are already coming";
        if (Clock == null || !Clock.IsNight) return "Call from the fire after 18:00";
        if (Owed.Count >= GuestCount) return "They helped you - help one of them first";
        if (CozyFx.Today < SaveData.GetInt(K + "next", 0)) return "They have their own work this week - ask again in a few days";
        return null;
    }

    /// <summary>What they could do tomorrow.</summary>
    public bool JobFits(string job)
    {
        switch (job)
        {
            case "build": return FarmProjects.Instance != null && FarmProjects.Instance.AnySite;
            case "storm": return EventDirector.Instance != null && EventDirector.Instance.StormSoon;
            default: return FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0;
        }
    }

    public bool Call(string job)
    {
        if (BlockReason() != null || !JobFits(job)) return false;
        int food = Food; var eco = EconomyManager.Instance;
        if (FoodStore == null || !FoodStore(GuestCount)) { if (eco == null || !eco.Spend(food)) return false; }
        Job = job; Day = CozyFx.Today + 1; Work = 0; Served = Ate = false;
        Coming.Clear();
        var owed = Owed; int first = CozyFx.Today;   // not always the same faces, and those who still wait for a favour come last
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < Map.guests.Length && Coming.Count < GuestCount; i++)
            {
                string id = Map.guests[(first + i) % Map.guests.Length].id;
                if (!Coming.Contains(id) && owed.Contains(id) == (pass == 1)) Coming.Add(id);
            }
        Store(); SaveData.SetInt(K + "next", Day + Data.everyDays - 1); SaveData.Save();
        CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("{0} neighbours are coming tomorrow at 07:00"), Coming.Count)));
        GameEvents.RaiseCustom("faza_call", 1f);
        return true;
    }

    // ------------------------------------------------------------------ the fire and the call

    private void Fire()
    {
        if (fire != null || !Unlocked) return;
        Vector3 pos = FarmProps.Remembered("faza.fire", CozyFx.FarmStart, 12f, 60f, 3.5f, 220f);
        fire = FarmProps.Create("fire", pos, 0f, transform);
        if (fire == null) return;
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            var b = new GameObject("Seat"); b.transform.SetParent(fire.transform, false); b.transform.localPosition = new Vector3(Mathf.Sin(a) * 2.4f, 0f, Mathf.Cos(a) * 2.4f); b.transform.localRotation = Quaternion.Euler(0f, i * 120f + 180f, 0f);
            FarmProps.Make("bench", b.transform);
        }
        CozyFx.MakeInteractable(fire, new Vector3(0f, 0.6f, 0f), new Vector3(2.4f, 1.4f, 2.4f), FirePrompt, OpenCall);
        fire.GetComponent<BoxCollider>().isTrigger = true;
        CozyFx.DataLabel(fire.transform, new Vector3(0f, 1.9f, 0f), () => Loc.Display(T(Map != null ? Map.titleEn : "", Map != null ? Map.titleAr : "")), 2f, new Color(1f, 0.85f, 0.6f));
    }
    public GameObject FirePlace => fire;

    private string FirePrompt()
    {
        if (tray != null) return Loc.T("[E] Take the coffee tray");
        string why = BlockReason();
        return why != null ? Loc.T(why) : Loc.T("[E] Call the neighbours for tomorrow");
    }

    private void OpenCall()
    {
        if (tray != null) { TakeTray(); return; }
        string why = BlockReason();
        if (why != null) { CozyFx.Alert(Loc.T(why)); return; }
        offered.Clear(); foreach (var j in Jobs) if (JobFits(j)) offered.Add(j);
        var lines = new List<string> { string.Format(Loc.Raw("{0} neighbours can come. No wage: coffee and bread for everyone, {1} {2}."), GuestCount, Food, Loc.Raw("SAR")), "" };
        for (int i = 0; i < offered.Count; i++) lines.Add("[" + (i + 1) + "] " + Loc.Raw(JobName(offered[i])));
        panel.Open(); panel.Show(T(Map.titleEn, Map.titleAr), lines, Loc.Raw("[1] - [4] Choose   [Esc] Not today"));
    }
    public static string JobName(string job) => job == "build" ? "Raise the building together" : job == "water" ? "Clean the ditches and water everything" : job == "storm" ? "Shut the farm before the storm" : "Harvest and sow the fields";

    // ------------------------------------------------------------------ the morning

    private void OnDay(int day)
    {
        if (Job != "" && day > Day) Finish();   // slept or skipped past it
        AskFavour(day);
    }

    private void Arrive()
    {
        slow = 0f; jokeAt = 4f;
        Vector3 c = fire != null ? fire.transform.position : CozyFx.FarmStart;
        for (int i = 0; i < Coming.Count; i++)
        {
            var g = Guest(Coming[i]); if (g == null) continue;
            float a = i * 60f * Mathf.Deg2Rad; Vector3 at = Build.OnGround(c + new Vector3(Mathf.Sin(a) * 5f, 0f, Mathf.Cos(a) * 5f));
            var actor = Actor.Spawn("Characters/" + g.model, 1.6f, true, ActorMode.Stand, at, transform);
            var go = actor != null ? actor.gameObject : new GameObject("Guest");
            if (actor == null) { go.transform.SetParent(transform, false); go.transform.position = at; CozyFx.PrimitivePerson(go.transform, Appearance.ThobeColors[i % Appearance.ThobeColors.Length]); }
            AppearancePanel.DressNpc(go, g.model.Contains("female"), i + 3);
            CozyFx.DataLabel(go.transform, new Vector3(0f, 2.1f, 0f), () => Loc.Display(T(g.nameEn, g.nameAr)), 1.8f, new Color(1f, 0.9f, 0.7f));
            bubbles.Add(CozyFx.DataLabel(go.transform, new Vector3(0f, 2.6f, 0f), () => "", 2f, Color.white));
            People.Add(go); cup.Add(false); next.Add(3f + i * 2f);
        }
        CozyFx.Alert(Loc.Display(Loc.Raw("The neighbours are here!")));
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        GameEvents.RaiseCustom("faza_arrive", People.Count);
    }

    private void Update()
    {
        if (panel.IsOpen)
        {
            int d = CozyKeys.Digit();
            if (panel.CloseRequested) panel.Close();
            else if (d >= 1 && d <= offered.Count) { panel.Close(); if (!Call(offered[d - 1])) CozyFx.Alert(Loc.T("Not enough money")); }
            return;
        }
        if (Job != "" && Clock != null && CozyFx.Today == Day && !NetSession.IsClient) Morning(Time.deltaTime);
        else hud = null;
        slow -= Time.deltaTime;
        if (slow > 0f) return;
        slow = 1f;
        if (OpenWorld.Instance == null || OpenWorld.Instance.IsBuilt) Fire();
    }

    private void Morning(float dt)
    {
        float t = Clock.DayProgress;
        if (t < Seven) { hud = Loc.T("The neighbours come at 07:00"); return; }
        if (People.Count == 0 && !Ate) { if (t >= Eleven) { Ate = true; Finish(); return; } Arrive(); }
        if (t < Eleven)
        {
            for (int i = 0; i < People.Count; i++)
            {
                next[i] -= dt * (Served ? 1.25f : 1f);
                if (next[i] <= 0f) { next[i] += GuestJobSeconds; DoJob(People[i]); }
            }
            if (t >= Nine && !Served && tray == null && !carrying && trayStart <= 0f) SetTray();
            if (carrying) Pour(dt);
            jokeAt -= dt;
            if (jokeAt <= 0f && People.Count > 0) { jokeAt = 14f; Say(joke % People.Count); joke++; }
            if (hudWork != Work || hudTray != (tray != null) || hudCups != Cups) { hudWork = Work; hudTray = tray != null; hudCups = Cups; hud = Loc.Display(string.Format(Loc.Raw("Working together: {0} jobs done"), Work) + (tray != null ? "  -  " + Loc.Raw("take the coffee tray at the fire") : carrying ? "  -  " + Loc.Raw("bring the cups") + " " + Cups + "/" + People.Count : "")); }
            return;
        }
        if (!Ate) Meal();
        else if (Time.time >= mealEnd || t >= Leave) Finish();
    }
    private int hudWork = -1, hudCups = -1; private bool hudTray;
    private int Cups { get { int n = 0; foreach (var c in cup) if (c) n++; return n; } }

    /// <summary>One job of one guest: what he does and where.</summary>
    private void DoJob(GameObject who)
    {
        Vector3 at = who.transform.position; bool done = false;
        var ff = FarmFields.Instance;
        if (Job == "build") { var p = FarmProjects.Instance; if (p != null) { done = p.HelpBuild(Coming.Count, out at); } }
        else if (Job == "storm" && EventDirector.Instance != null)
        {
            foreach (var g in GameManager.Instance.Greenhouses) if (g != null && !EventDirector.Instance.IsClosed(g)) { EventDirector.Instance.SetClosed(g, true); at = g.transform.position + g.transform.right * 7f; done = true; break; }
        }
        if (!done && ff != null)
        {
            if (Job == "water") { foreach (var f in ff.Fields) { int dry = -1; for (int i = 0; i < f.Cells; i += 2) if (f.Get(FieldLayer.Moisture, i) < 0.75f) { dry = i; break; } if (dry >= 0) { at = f.CellCenter(dry); foreach (int c in FarmFields.CellsNear(f, at, FarmFields.HandRadius)) { f.Set(FieldLayer.Moisture, c, 0.9f); f.Touch(c); } done = true; break; } } }
            if (!done) done = ff.WorkerJob(out at);
        }
        if (!done) foreach (var g in GameManager.Instance.Greenhouses) if (g != null && !done) foreach (var b in g.Cropbeds) if (b.IsReadyToHarvest) { b.Interact(); at = b.transform.position; done = true; break; }
        if (!done) return;
        Work++; if (Work % 4 == 0) Store();
        var actor = who.GetComponent<Actor>();
        if (actor != null) { actor.home = Build.OnGround(at); actor.radius = 1.5f; actor.speed = 2.4f; actor.mode = ActorMode.Worker; }
        else who.transform.position = Build.OnGround(at);
    }

    private void Say(int i)
    {
        var g = Guest(Coming[Mathf.Min(i, Coming.Count - 1)]); if (g == null || g.linesEn == null || g.linesEn.Length == 0) return;
        int k = (joke / Mathf.Max(1, People.Count) + CozyFx.Today) % g.linesEn.Length;
        for (int b = 0; b < bubbles.Count; b++) if (bubbles[b] != null) bubbles[b].text = b == i ? Loc.Display(T(g.linesEn[k], g.linesAr[k])) : "";
    }

    // ---- 09:00 coffee

    private void SetTray()
    {
        trayStart = Time.time;
        if (fire == null) return;
        tray = new GameObject("Coffee tray"); tray.transform.SetParent(fire.transform, false); tray.transform.localPosition = new Vector3(1.4f, 0f, 1.4f);
        FarmProps.Make("tray", tray.transform);
        CozyFx.Alert(Loc.Display(Loc.Raw("The coffee is ready - carry the tray round while it is hot")));
    }
    public bool TrayReady => tray != null;
    public void TakeTray() { if (tray == null) return; Destroy(tray); tray = null; carrying = true; trayStart = Time.time; }

    private void Pour(float dt)
    {
        var p = CozyFx.Player; if (p == null) return;
        for (int i = 0; i < People.Count; i++)
        {
            if (cup[i] || (People[i].transform.position - p.position).sqrMagnitude > 16f) continue;
            cup[i] = true; CozyFx.Hearts(People[i].transform.position + Vector3.up * 1.9f);
            var a = People[i].GetComponent<Actor>(); if (a != null) a.React("emote-yes", 1.2f);
        }
        if (Cups == People.Count)
        {
            carrying = false;
            if (Time.time - trayStart <= 60f) { Served = true; CozyFx.Alert(Loc.Display(Loc.Raw("Hot coffee for everyone - they work a quarter faster"))); }
            else CozyFx.Alert(Loc.Display(Loc.Raw("A bit cold, but nobody says so")));
            Store();
        }
    }

    // ---- 11:00 one mat, one meal

    private void Meal()
    {
        Ate = true; carrying = false; if (tray != null) Destroy(tray); tray = null; mealEnd = Time.time + 30f;
        Vector3 c = fire != null ? fire.transform.position + fire.transform.forward * 5f : CozyFx.FarmStart;
        mat = FarmProps.Create("mat", c, 0f, transform);
        for (int i = 0; i < People.Count; i++)
        {
            float a = i * 6.283f / Mathf.Max(1, People.Count); Vector3 at = Build.OnGround(c + new Vector3(Mathf.Sin(a) * 1.9f, 0f, Mathf.Cos(a) * 1.9f));
            var actor = People[i].GetComponent<Actor>(); if (actor != null) { actor.mode = ActorMode.Stand; actor.home = at; }
            People[i].transform.position = at; Vector3 look = c - at; look.y = 0f; People[i].transform.rotation = Quaternion.LookRotation(look);
        }
        Store();
        hud = Loc.T("One mat, one meal - sit with them");
        GameEvents.RaiseCustom("faza_meal", People.Count);   // music, group photo
    }

    private void Finish()
    {
        int came = Coming.Count, work = Work; bool here = People.Count > 0;
        var owed = Owed; foreach (var id in Coming) if (!owed.Contains(id)) owed.Add(id);
        SaveData.SetString(K + "owed", string.Join(",", owed.ToArray()));
        SaveData.SetInt(K + "asked", CozyFx.Today + 1);
        Job = ""; SendHome(); Store();
        if (StoryManager.Instance != null) StoryManager.Instance.GiveGift("hearts:neighbour");
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(60f);
        SaveData.Save();
        if (here) CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("{0} neighbours, {1} jobs, one meal. You owe each of them a favour."), came, work)));
        GameEvents.RaiseCustom("faza_done", Mathf.Max(1, work));   // they came: the goal counts even when you slept through their work
    }
    private void SendHome()
    {
        foreach (var p in People) if (p != null) Destroy(p);
        People.Clear(); cup.Clear(); next.Clear(); bubbles.Clear(); carrying = false; trayStart = 0f; hud = null; hudWork = -1;
        if (tray != null) Destroy(tray); if (mat != null) Destroy(mat); tray = mat = null;
    }

    // ------------------------------------------------------------------ the favour

    // One of them calls within five days; the favour is a short story mission of this map ("favours").
    private void AskFavour(int day)
    {
        var s = StoryManager.Instance; var owed = Owed;
        if (s == null || s.File == null || s.File.favours == null || s.File.favours.Length == 0 || owed.Count == 0 || day < SaveData.GetInt(K + "asked", 0)) return;
        var f = s.File.favours[(day + owed.Count) % s.File.favours.Length];
        if (!s.StartSide(f.id)) return;
        SaveData.SetInt(K + "asked", day + 2);
        var g = Guest(owed[0]);
        CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("{0} calls: now they need you"), g != null ? T(g.nameEn, g.nameAr) : "")));
    }

    private void OnFavour(string id, bool done)
    {
        var s = StoryManager.Instance; var owed = Owed;
        if (Instance != this || !done || owed.Count == 0 || s == null || s.File.favours == null || Array.FindIndex(s.File.favours, f => f.id == id) < 0) return;
        owed.RemoveAt(0);
        SaveData.SetString(K + "owed", string.Join(",", owed.ToArray()));
        GameEvents.RaiseCustom("faza_favour", 1f);
    }
}
