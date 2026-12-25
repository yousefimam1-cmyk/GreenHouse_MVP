using System;
using UnityEngine;

[Serializable]
public class MissionDef
{
    public string id, type, titleEn, titleAr, descEn, descAr;
    public float target = 1f;
    public int reward;
    /// <summary>Maps whose story this mission belongs to (empty = the base game's chain, Najd).</summary>
    public string[] regions;
    /// <summary>Inserted into the chain after this mission (packs that join new systems into the story). Old saves keep their place.</summary>
    public string after;
    /// <summary>"*" = before the whole chain, only on farms started with the prepared plots (StartPlots).</summary>
    public string before;
    /// <summary>Not opened beside the current goal before this day (the right hour for a new system).</summary>
    public int day;
}

[Serializable] public class MissionFile { public MissionDef[] missions; }

/// <summary>
/// Story mission chain from Resources/Data/missions.json. Listens to GameEvents only (no direct references),
/// pays rewards through the economy and saves the current mission.
/// </summary>
public class MissionManager : MonoBehaviour
{
    public static MissionManager Instance;
    private const string IndexKey = "mazraa.mission";
    private const string ProgressKey = "mazraa.missionProgress";

    public MissionDef[] Missions { get; private set; } = new MissionDef[0];
    public int Index { get; private set; }
    public float Progress { get; private set; }
    public MissionDef Current => Index < Missions.Length ? Missions[Index] : null;
    /// <summary>The whole chain is done (never true for an empty chain: free play and challenges have no missions).</summary>
    public bool AllDone => Missions.Length > 0 && Index >= Missions.Length;

    /// <summary>Every mission of every map, in file order (Missions is the current map's chain).</summary>
    public MissionDef[] AllMissions { get; private set; } = new MissionDef[0];

    // ---- open goals: the next few missions can be worked on and finished in any order, so a goal that waits (a crop growing,
    // a storm, a season) never leaves the player with nothing to do, and work done a little early counts.
    private const string EarlyKey = "mazraa.missionEarly";
    /// <summary>How many missions are open at once (1 = strictly one after the other).</summary>
    public static int OpenGoals = 3;
    private readonly System.Collections.Generic.Dictionary<string, float> early = new System.Collections.Generic.Dictionary<string, float>();
    private readonly System.Collections.Generic.HashSet<string> doneEarly = new System.Collections.Generic.HashSet<string>();
    /// <summary>Index before the last completion (CampaignManager: chapters passed in one step).</summary>
    public int PreviousIndex { get; private set; }

    /// <summary>Missions finished, in order or early.</summary>
    public int DoneCount => Index + doneEarly.Count;

    /// <summary>Goals that mostly wait for a season, a storm or a birth do not use up one of the open places.</summary>
    public static bool Waits(MissionDef m)
    {
        switch (m.type)
        {
            case "cropsDateHarvest": case "animalBorn": case "surviveDustStorm": case "reachDay": case "powerPositiveDays": return !NetSession.IsClient && OpenGoals > 1;
        }
        return m.type != null && OpenGoals > 1 && !NetSession.IsClient && (m.type.StartsWith("event_") || m.type.StartsWith("harvest_") || m.type.StartsWith("plant_") || m.type.StartsWith("sell_") || m.type == "harvestField" || m.type == "faza_done");   // one crop: bound to its season
    }
    private const int MaxOpen = 12;   // long enough for three goals that can be done now behind a row of crop goals

    /// <summary>The goals open now: the current mission first, then the next ones not done yet.</summary>
    public System.Collections.Generic.List<MissionDef> Open
    {
        get
        {
            var l = new System.Collections.Generic.List<MissionDef>(4);
            int max = Mathf.Max(1, OpenGoals);
            for (int i = Index; i < Missions.Length && max > 0 && l.Count < MaxOpen; i++)
            {
                if (doneEarly.Contains(Missions[i].id) || (i > Index && Missions[i].day > CozyFx.Today)) continue;
                l.Add(Missions[i]);
                if (!Waits(Missions[i])) max--;
            }
            return l;
        }
    }

    public float ProgressOf(MissionDef m) => m == null ? 0f : m == Current ? Progress : early.TryGetValue(m.id, out var p) ? p : 0f;

    private MissionDef OpenOf(string type)
    {
        foreach (var m in Open) if (string.Equals(m.type, type, StringComparison.OrdinalIgnoreCase)) return m;
        return null;
    }

    private void SetProgress(MissionDef m, float v)
    {
        if (m == Current) { Progress = v; SaveData.SetFloat(ProgressKey, v); }
        else { if (early.TryGetValue(m.id, out var old) && Mathf.Abs(old - v) < 1e-4f) return; early[m.id] = v; SaveEarly(); }
    }

    private void SaveEarly()
    {
        var parts = new System.Collections.Generic.List<string>();
        foreach (var id in doneEarly) parts.Add(id + "=done");
        foreach (var kv in early) if (kv.Value > 0f) parts.Add(kv.Key + "=" + kv.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        SaveData.SetString(EarlyKey, string.Join(";", parts.ToArray()));
    }

    /// <summary>Co-op guest: the host's other open goals changed in the visiting copy of the save.</summary>
    public void ReloadEarly() => LoadEarly();

    private void LoadEarly()
    {
        early.Clear(); doneEarly.Clear();
        foreach (var part in SaveData.GetString(EarlyKey, "").Split(';'))
        {
            int eq = part.IndexOf('='); float v;
            if (eq <= 0) continue;
            string id = part.Substring(0, eq), val = part.Substring(eq + 1);
            if (val == "done") doneEarly.Add(id);
            else if (float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) early[id] = v;
        }
    }

    /// <summary>HUD: the other open goals, shown under the mission.</summary>
    public string OtherGoalsLine()
    {
        if (FirstDayGuide.Instance != null && FirstDayGuide.Instance.Shown) return null;   // the first day has its own list: one thing at a time
        var open = Open;
        if (open.Count < 2) return null;
        var parts = new System.Collections.Generic.List<string>();
        if (open[0] == Current) open.RemoveAt(0);
        for (int pass = 0; pass < 2; pass++)   // what can be done now first, then what waits for a season
            for (int i = 0; i < open.Count && parts.Count < 3; i++)
                if (Waits(open[i]) == (pass == 1))
                    parts.Add(Title(open[i]) + (open[i].target > 1f ? " " + Mathf.Min(ProgressOf(open[i]), open[i].target).ToString("F0") + "/" + open[i].target.ToString("F0") : ""));
        return Loc.Display(Loc.Raw("Also open") + ": " + string.Join(" - ", parts.ToArray()));
    }

    private void Awake()
    {
        Instance = this;
        var json = Resources.Load<TextAsset>("Data/missions");
        MissionDef[] baseList = null;
        try { if (json != null) baseList = JsonUtility.FromJson<MissionFile>(json.text)?.missions; }
        catch (Exception e) { Debug.LogError("[Missions] Invalid missions.json: " + e.Message); }
        // Feature mission packs (Resources/Data/Missions/*.json) are appended in file-name order.
        var all = new System.Collections.Generic.List<MissionDef>(baseList ?? new MissionDef[0]);
        foreach (var pack in DataPacks.LoadAs<MissionFile>("Missions")) if (pack.missions != null) all.AddRange(pack.missions);
        AllMissions = all.ToArray();
        Prices.Bind("missions", AllMissions, m => m.reward, (m, v) => m.reward = Mathf.RoundToInt(v), null, true);
        BuildChain();
        int raw = SaveData.GetInt(IndexKey, 0);
        Index = Mathf.Clamp(LoadIndex(), 0, Missions.Length);
        if (Missions.Length > 0 && Index != raw) SaveIndex();   // an old save now carries the new place
        Progress = SaveData.GetFloat(ProgressKey, 0f);
        LoadEarly();
    }

    // The chain of the current map (only in a campaign, see GameModes): Najd plays the base missions; a map with its own story (Egypt DLC) plays its tagged ones.
    private void BuildChain()
    {
        var chain = new System.Collections.Generic.List<MissionDef>();
        if (!GameModes.HasStory) { Missions = chain.ToArray(); return; }   // free play / challenge: no mission chain
        foreach (var m in AllMissions) if (m != null && Regions.HasContent(m.regions)) chain.Add(m);
        // late additions take their place behind the mission they follow
        var late = chain.FindAll(m => !string.IsNullOrEmpty(m.after));
        chain.RemoveAll(m => !string.IsNullOrEmpty(m.after));
        original.Clear(); foreach (var m in chain) if (string.IsNullOrEmpty(m.before)) original.Add(m.id);
        foreach (var m in late)
        {
            int at = chain.FindIndex(x => x.id == m.after);
            if (at < 0) { Debug.LogWarning("[Missions] " + m.id + " follows an unknown mission " + m.after); continue; }
            chain.Insert(at + 1, m);
        }
        var first = chain.FindAll(m => !string.IsNullOrEmpty(m.before)); chain.RemoveAll(m => !string.IsNullOrEmpty(m.before));
        if (StartPlots.Active) chain.InsertRange(0, first);
        Missions = chain.ToArray();
    }
    private readonly System.Collections.Generic.List<string> original = new System.Collections.Generic.List<string>();   // the chain without additions
    /// <summary>Where the n-th mission (0-based) of the chain without additions stands now (chapters, old saves).</summary>
    public int PlaceOf(int n) => n >= original.Count ? Missions.Length : n <= 0 ? 0 : System.Array.FindIndex(Missions, m => m.id == original[n]);

    private const string IdKey = "mazraa.missionId";
    private void SaveIndex() { SaveData.SetInt(IndexKey, Index); SaveData.SetString(IdKey, Index + ":" + (Current != null ? Current.id : "end")); }
    private int LoadIndex()
    {
        int saved = SaveData.GetInt(IndexKey, 0); string id = SaveData.GetString(IdKey, "");
        int colon = id.IndexOf(':'), of; id = colon > 0 && int.TryParse(id.Substring(0, colon), out of) && of == saved ? id.Substring(colon + 1) : "";
        if (id == "end") return Missions.Length;
        if (id != "") { int at = System.Array.FindIndex(Missions, m => m.id == id); if (at >= 0) return at; }
        return PlaceOf(saved);   // a save from before the additions: same mission, new place
    }

    // A career started on a map: switch to its mission chain from the first mission.
    private void OnRegion(string regionId)
    {
        BuildChain();
        ResetChain();
    }

    private void OnEnable()
    {
        GameEvents.WellStarted += OnWell;
        GameEvents.ModuleOptimized += OnOptimized;
        GameEvents.Harvested += OnHarvest;
        GameEvents.VehicleChanged += OnVehicle;
        GameEvents.CargoLoaded += OnLoaded;
        GameEvents.Delivered += OnDelivered;
        GameEvents.UpgradeBought += OnBought;
        GameEvents.PurchaseUndone += OnUndone;
        GameEvents.ProductsCollected += OnCollected;
        FieldEvents.Planted += OnPlanted;
        GameEvents.AnimalBorn += OnBorn;
        GameEvents.TractorWorked += OnTractor;
        GameEvents.ContractCompleted += OnContract;
        GameEvents.Custom += Add;
        GameEvents.RegionChanged += OnRegion;
        GameEvents.MoneyChanged += OnMoney;
        GameEvents.PenCleaned += OnCleaned;
        FieldEvents.Harvested += OnFieldHarvest;
    }

    private void OnDisable()
    {
        GameEvents.WellStarted -= OnWell;
        GameEvents.ModuleOptimized -= OnOptimized;
        GameEvents.Harvested -= OnHarvest;
        GameEvents.VehicleChanged -= OnVehicle;
        GameEvents.CargoLoaded -= OnLoaded;
        GameEvents.Delivered -= OnDelivered;
        GameEvents.UpgradeBought -= OnBought;
        GameEvents.PurchaseUndone -= OnUndone;
        GameEvents.ProductsCollected -= OnCollected;
        FieldEvents.Planted -= OnPlanted;
        GameEvents.AnimalBorn -= OnBorn;
        GameEvents.TractorWorked -= OnTractor;
        GameEvents.ContractCompleted -= OnContract;
        GameEvents.Custom -= Add;
        GameEvents.RegionChanged -= OnRegion;
        GameEvents.MoneyChanged -= OnMoney;
        GameEvents.PenCleaned -= OnCleaned;
        FieldEvents.Harvested -= OnFieldHarvest;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        if (Current != null) GameEvents.RaiseMissionStarted(Current);
        // The well isn't saved between sessions, so this mission re-checks the scene.
        InvokeRepeating(nameof(CheckState), 2f, 1f);
    }

    private void Add(string type, float amount)
    {
        var m = OpenOf(type);
        if (m == null) return;
        SetProgress(m, ProgressOf(m) + amount);
        CheckDone(m);
    }

    private void OnWell(WellController w) => Add("startWell", 1f);
    private void OnOptimized(GreenhouseManager g, ModuleType t) => Add("optimize", 1f);
    private void OnHarvest(Cropbed b, float kg) => Add("harvestKg", kg);
    private void OnVehicle(bool entered) { if (entered) Add("enterVehicle", 1f); }
    private void OnLoaded(float kg) => Add("loadKg", kg);
    private void OnDelivered(float kg, int money) { Add("deliverKg", kg); Add("earnMoney", money); }
    private void OnCollected() => Add("collectProducts", 1f);
    private void OnPlanted(FarmField p, string crop) => Add("plantField", 1f);
    private void OnBorn(string id) => Add("animalBorn", 1f);
    private void OnCleaned() => Add("cleanPen", 1f);
    private void OnTractor(Implement i) { Add("tractorWork", 1f); if (i == Implement.Plow) Add("tractorPlow", 1f); if (i == Implement.Harvester) Add("tractorHarvest", 1f); }
    private void OnContract() => Add("completeContract", 1f);
    // borrowed money is not savings: the balance counts after the loan
    private void OnMoney(int balance)
    {
        var m = OpenOf("haveMoney");
        if (m == null) return;
        SetProgress(m, Mathf.Max(0, balance - (BankManager.Instance != null ? BankManager.Instance.Debt : 0)));
        CheckDone(m);
    }
    private void OnFieldHarvest(FarmField p, string crop, float kg) => Add("harvestField", kg);
    // a purchase that was taken back does not count (one that finished a mission cannot be taken back: ShopUI.Buy)
    private void OnUndone(string id, int refund)
    {
        bool animal = EconomyManager.Instance != null && EconomyManager.Instance.Animal(id) != null;
        var m = id == "feed" ? OpenOf("buyFeed") : animal ? OpenOf("buyAnimal") : null;
        if (m != null) SetProgress(m, Mathf.Max(0f, ProgressOf(m) - 1f));
    }
    private void OnBought(string id)
    {
        if (id == "feed") Add("buyFeed", 1f);
        else if (id == "capacity" || id == "growth") Add("buyUpgrade", 1f);
        else if (EconomyManager.Instance != null && EconomyManager.Instance.Animal(id) != null) Add("buyAnimal", 1f);
    }

    // Open world (World/OpenWorld, WorldLand, WorldMap) raises these through GameEvents.Custom (handled by Add above):
    // "visitTown", "visitDealer" (place discovered), "sellAtTown" (kg sold at the town market), "buyWorldLand", "fastTravel".

    /// <summary>State-based mission types added by features: type -> current value (checked every second).</summary>
    public static readonly System.Collections.Generic.Dictionary<string, Func<float>> StateMissions =
        new System.Collections.Generic.Dictionary<string, Func<float>>(StringComparer.OrdinalIgnoreCase);

    // State-based missions: every open goal is checked against the farm as it is, so something already done counts.
    private void CheckState()
    {
        foreach (var m in Open) if (StateOf(m, out var value)) { SetProgress(m, value); CheckDone(m); }
    }

    private static bool StateOf(MissionDef m, out float value)
    {
        value = 0f;
        if (m == null || m.type == null) return false;
        if (StateMissions.TryGetValue(m.type, out var state)) { value = state(); return true; }
        var eco = EconomyManager.Instance; var gm = GameManager.Instance;
        switch (m.type)
        {
            case "startWell":
                foreach (var w in FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (w.IsRunning) { value = m.target; return true; }
                return false;
            case "hire_driver":
                if (WorkerManager.Instance == null || !WorkerManager.Instance.IsHired(WorkerRole.Driver)) return false;
                value = m.target; return true;
            case "build":
                if (Buildings.Instance == null || Buildings.Instance.Site == null) return false;
                value = Mathf.Max(Buildings.Instance.Site.Pieces.Count, Instance != null ? Instance.ProgressOf(m) : 0f); return true;
            case "buyVehicle":
                if (VehicleGarage.Instance == null || VehicleGarage.Instance.OwnedList.Count == 0) return false;
                value = m.target; return true;
            case "project_house":
                if (FarmProjects.Instance == null || FarmProjects.Instance.Paid("house") == 0) return false;
                value = m.target; return true;
            case "fieldJobDone":
                value = Mathf.Max(FieldJobs.DoneCount, Instance != null ? Instance.ProgressOf(m) : 0f); return value > 0f;
            case "reach_marqab": case "reach_barrage":
                var ow = OpenWorld.Instance; if (ow == null || !ow.IsBuilt) return false;
                foreach (var p in ow.Layout.Pois) if ("reach_" + p.id == m.type && ow.Seen(p)) { value = m.target; return true; }
                return false;
            // bought or hired before the goal came up: counts (the last parcel, worker or upgrade cannot be bought twice)
            case "hireWorker":
                if (WorkerManager.Instance == null || WorkerManager.Instance.HiredCount == 0) return false;
                value = m.target; return true;
            case "buyLand":
                if ((LandOffice.Instance == null || LandOffice.Instance.Owned == 0) && (WorldLand.Instance == null || WorldLand.Instance.OwnedCount == 0)) return false;
                value = m.target; return true;
            case "buyWorldLand":
                if (WorldLand.Instance == null || WorldLand.Instance.OwnedCount == 0) return false;
                value = m.target; return true;
            case "buyUpgrade":
                if (eco == null || eco.CapacityLevel + eco.GrowthLevel == 0) return false;
                value = m.target; return true;
            case "reachDay":
                if (WorldClock.Instance == null) return false;
                value = WorldClock.Instance.Day; return true;
            case "animalTypes":
                if (eco == null) return false;
                foreach (var a in eco.Data.animals) if (eco.Owned(a.id) > 0) value++;
                return true;
            case "healthyGreenhouse":
                if (gm != null) foreach (var gh in gm.Greenhouses) if (gh != null && gh.Cropbeds.Count > 0 && gh.HealthyCount == gh.Cropbeds.Count && gh.TunedByPlayer) { value = m.target; return true; }
                return false;
            case "allHealthy":
                if (gm == null) return false;
                int total = 0, healthy = 0;
                foreach (var gh in gm.Greenhouses) if (gh != null) { total += gh.Cropbeds.Count; healthy += gh.HealthyCount; }
                if (total == 0 || healthy < total) return false;
                value = m.target; return true;
        }
        if (m.type.StartsWith("craft_")) { value = Mathf.Max(CraftStore.Done("craft", m.type.Substring(6)), Instance != null ? Instance.ProgressOf(m) : 0f); return value > 0f; }
        // fields sown before the goal came up count (they stay sown for days: the goal would be stuck until the harvest)
        string crop = m.type == "plantField" ? "" : m.type.StartsWith("plant_") ? m.type.Substring(6) : null;
        if (crop == null || FarmFields.Instance == null) return false;
        int n = 0;
        foreach (var f in FarmFields.Instance.Fields) if (f.plantedCrop != "" && (crop == "" || f.plantedCrop == crop)) n++;
        value = Mathf.Max(n, Instance != null ? Instance.ProgressOf(m) : 0f);
        return n > 0;
    }

    private void CheckDone(MissionDef m)
    {
        if (m == null || ProgressOf(m) < m.target - 0.001f || doneEarly.Contains(m.id)) return;
        if (EconomyManager.Instance != null) EconomyManager.Instance.KeepBuy();   // a purchase that finished a goal, also one done early, cannot be taken back: its reward is paid
        // Advance first: paying the reward raises MoneyChanged, which must not re-complete this mission.
        PreviousIndex = Index;
        bool wasCurrent = m == Current;
        if (wasCurrent)
        {
            Index++;
            while (Current != null && doneEarly.Remove(Current.id)) Index++;   // goals already finished early are passed
            Progress = Current != null && early.TryGetValue(Current.id, out var p) ? p : 0f;
            if (Current != null) early.Remove(Current.id);
        }
        else { doneEarly.Add(m.id); early.Remove(m.id); }
        SaveIndex();
        SaveData.SetFloat(ProgressKey, Progress);
        SaveEarly();
        SaveData.Save();
        if (EconomyManager.Instance != null) { using (Ledger.As(Ledger.Rewards)) EconomyManager.Instance.AddMoney(m.reward); }
        if (UIManager.Instance != null)
            UIManager.Instance.ShowAlertMessage(Loc.Display(Loc.Raw("Mission complete") + ": " + Title(m) + "  +" + m.reward.ToString("N0") + " " + Loc.Raw("SAR")));
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        GameEvents.RaiseMissionCompleted(m);
        if (wasCurrent && Current != null) GameEvents.RaiseMissionStarted(Current);
    }

    /// <summary>Co-op client: show the host's mission (rewards are paid on the host). announce = alert on completion.</summary>
    public void ApplyRemote(int index, float progress, bool announce)
    {
        index = Mathf.Clamp(index, 0, Missions.Length);
        if (index == Index) { Progress = progress; return; }
        var done = index > Index ? Current : null;
        Index = index;
        Progress = progress;
        if (done != null && announce)
        {
            if (UIManager.Instance != null)
                UIManager.Instance.ShowAlertMessage(Loc.Display(Loc.Raw("Mission complete") + ": " + Title(done) + "  +" + done.reward.ToString("N0") + " " + Loc.Raw("SAR")));
            GameEvents.RaiseMissionCompleted(done);
        }
        if (Current != null) GameEvents.RaiseMissionStarted(Current);
    }

    public void ResetChain()
    {
        BuildChain();   // the play mode may have changed (GameModes): campaign chain or none
        Index = 0; Progress = 0f; PreviousIndex = 0;
        early.Clear(); doneEarly.Clear();
        SaveData.SetString(EarlyKey, "");
        SaveIndex();
        SaveData.SetFloat(ProgressKey, 0f);
        if (Current != null) GameEvents.RaiseMissionStarted(Current);
    }

    public static string Title(MissionDef m) => m == null ? "" : Loc.Pick(m.titleEn, m.titleAr);
    public static string Desc(MissionDef m) => m == null ? "" : Loc.Pick(m.descEn, m.descAr);
}
