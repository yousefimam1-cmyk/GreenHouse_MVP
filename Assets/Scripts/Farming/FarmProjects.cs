using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class ProjectStage { public string prop, nameEn, nameAr, gainEn, gainAr; public int price, level; public float value; }
[Serializable]
public class ProjectDef
{
    public string id, kind, nameEn, nameAr, near;   // kind: house | shed | flower | village; near: "farm" or a place id of the map
    public string[] regions;
    public float radius = 8f;
    public ProjectStage[] stages;
}
[Serializable] public class ProjectFile { public string flowerNajd = "rose", flowerDelta = "jasmine"; public int lorryKg = 1200; public float lorryShare = 0.85f, deltaPrice = 0.6f; public ProjectDef[] projects; }

/// <summary>
/// What a rich farm is for: projects that are paid in stages and change what you see (shop page "Projects"). The farmhouse
/// grows from a guest majlis to a house with a wind tower, a packing shed ends the identical greenhouse trips (pallets,
/// then a co-op lorry every evening), a flower house grows roses (Najd) or jasmine (Delta), and village projects stand
/// near the neighbours. A stage is a building site until the next morning. Data: Resources/Data/projects.json.
/// Saved: mazraa.proj.{id} = stages paid, mazraa.proj.{id}.day = the morning the last one is ready.
/// </summary>
[MazraaSystem(73)]
public class FarmProjects : MonoBehaviour
{
    public static FarmProjects Instance { get; private set; }
    public ProjectFile Data { get; private set; }
    private const string FlowerKey = "mazraa.proj.flowers";
    private readonly Dictionary<string, GameObject> built = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, int> shown = new Dictionary<string, int>();   // ready stages * 2 + (site ? 1 : 0)
    private readonly List<ShopEntry> entries = new List<ShopEntry>();
    private float timer = 2.5f;
    private int shedStage;

    private static int Today => WorldClock.Instance != null ? WorldClock.Instance.Day : 1;
    private static string Key(string id) => "mazraa.proj." + id;

    private void Awake()
    {
        Instance = this;
        var ta = Resources.Load<TextAsset>("Data/projects");
        try { if (ta != null) Data = JsonUtility.FromJson<ProjectFile>(ta.text); }
        catch (Exception e) { Debug.LogError("[Projects] Invalid projects.json: " + e.Message); }
        if (Data == null) Data = new ProjectFile();
        if (Data.projects == null) Data.projects = new ProjectDef[0];
        MarketManager.PriceMultipliers.Remove(Reputation);
        MarketManager.PriceMultipliers.Add(Reputation);
        foreach (var d in Data.projects) entries.Add(Entry(d));
        FilterShop();
    }

    private void OnEnable() { WorldClock.DayStarted += OnDay; GameEvents.NewGameStarted += OnNewGame; GameEvents.RegionChanged += OnRegion; }
    private void OnDisable() { WorldClock.DayStarted -= OnDay; GameEvents.NewGameStarted -= OnNewGame; GameEvents.RegionChanged -= OnRegion; }
    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        MarketManager.PriceMultipliers.Remove(Reputation);
        foreach (var e in entries) ShopCatalog.Entries.Remove(e);
    }

    private static string Text(string en, string ar) => Loc.IsArabic && !string.IsNullOrEmpty(ar) ? ar : en;

    private ShopEntry Entry(ProjectDef d) => new ShopEntry
    {
        id = "project_" + d.id, category = "Projects",
        name = () => { var s = Next(d); return Text(d.nameEn, d.nameAr) + (s != null ? ": " + Text(s.nameEn, s.nameAr) : ""); },
        detail = () => { var s = Next(d); return "(" + Paid(d.id) + "/" + d.stages.Length + ")" + (s != null ? " " + Text(s.gainEn, s.gainAr) : ""); },
        price = () => PriceOf(Next(d)),
        blockReason = () => Next(d) == null ? "Project finished" : UnderConstruction(d.id) ? "The builders are still at work - ready tomorrow"
            : FarmLevel.Instance != null && FarmLevel.Instance.Level < LevelOf(Next(d)) ? "Your farm level is too low" : null,
        onBought = () => Begin(d),
    };

    /// <summary>One farm of the Delta earns about a third of a Najd farm: so do its builders.</summary>
    public int PriceOf(ProjectStage s) => s == null ? -1 : Regions.CurrentId == "nile_delta" ? Mathf.RoundToInt(s.price * Data.deltaPrice / 50f) * 50 : s.price;
    public static int LevelOf(ProjectStage s) => Regions.CurrentId == "nile_delta" ? Mathf.CeilToInt(s.level * 0.75f) : s.level;

    // Only this map's projects are in the shop.
    private string shopFor;
    private void FilterShop()
    {
        shopFor = Regions.CurrentId;
        ShopCatalog.Entries.RemoveAll(e => e.category == "Projects");   // also those a farm before this one left behind
        for (int i = 0; i < entries.Count; i++)
        {
            if (Regions.Allows(Data.projects[i].regions)) ShopCatalog.Register(entries[i]);
        }
    }

    // ------------------------------------------------------------------ state

    public ProjectDef Find(string id) => Array.Find(Data.projects, p => p.id == id);
    /// <summary>Stages paid.</summary>
    public int Paid(string id) { var d = Find(id); return d == null ? 0 : Mathf.Clamp(SaveData.GetInt(Key(id), 0), 0, d.stages.Length); }
    public bool UnderConstruction(string id) => Paid(id) > 0 && SaveData.GetInt(Key(id) + ".day", 0) > Today;
    /// <summary>Stages that are finished and work.</summary>
    public int Ready(string id) => Paid(id) - (UnderConstruction(id) ? 1 : 0);
    public ProjectStage Next(ProjectDef d) => Paid(d.id) < d.stages.Length ? d.stages[Paid(d.id)] : null;

    public bool AnySite { get { foreach (var d in Data.projects) if (Regions.Allows(d.regions) && UnderConstruction(d.id)) return true; return false; } }
    private int helped;
    /// <summary>Neighbours help on the first building site: after two jobs each it is finished today instead of tomorrow.</summary>
    public bool HelpBuild(int people, out Vector3 where)
    {
        where = Vector3.zero;
        foreach (var d in Data.projects)
        {
            if (!Regions.Allows(d.regions) || !UnderConstruction(d.id)) continue;
            var g = Standing(d.id); if (g != null) where = g.transform.position + g.transform.forward * 3f;
            if (++helped >= people * 2) { helped = 0; SaveData.SetInt(Key(d.id) + ".day", Today); Announce(d); Refresh(); }
            return true;
        }
        return false;
    }

    private float Sum(string kind)
    {
        float v = 0f;
        foreach (var d in Data.projects)
            if (d.kind == kind && Regions.Allows(d.regions)) for (int i = 0, n = Ready(d.id); i < n; i++) v += d.stages[i].value;
        return v;
    }

    private float reputation;
    /// <summary>A known farm sells better: the house and the village projects raise every price a little.</summary>
    private static float Reputation(string good) => Instance == null ? 1f : 1f + Instance.reputation;
    public float ReputationBonus => reputation;

    /// <summary>Truck space of 1 kg of a good: greenhouse vegetables on pallets take half the room.</summary>
    public static float RoomOf(string goodId, float weight) => goodId == "crops" && Instance != null && Instance.shedStage >= 1 ? weight * 0.5f : weight;

    private void Begin(ProjectDef d)
    {
        if (Next(d) == null) return;
        SaveData.SetInt(Key(d.id), Paid(d.id) + 1);
        SaveData.SetInt(Key(d.id) + ".day", Today + 1);
        SaveData.Save();
        CozyFx.Alert(Loc.Display(Text(d.nameEn, d.nameAr) + ": " + Loc.Raw("the builders have started - ready tomorrow morning")));
        GameEvents.RaiseCustom("project", 1f);
        GameEvents.RaiseCustom("project_" + d.id, 1f);
        Refresh();
    }

    private void OnNewGame()
    {
        if (Instance != this) return;
        foreach (var d in Data.projects) { SaveData.DeleteKey(Key(d.id)); SaveData.DeleteKey(Key(d.id) + ".day"); FarmProps.Forget("proj." + d.id); }
        SaveData.DeleteKey(FlowerKey);
        OnRegion("");
    }
    private void OnRegion(string id)
    {
        if (Instance != this) return;
        FarmProps.Reset(); FilterShop();
        foreach (var g in built.Values) if (g != null) Destroy(g);
        built.Clear(); shown.Clear(); reported = Today; driverKg = 0f; driverSar = 0; shedStage = 0; reputation = 0f; timer = 2.5f;
    }

    private static void Announce(ProjectDef d)
    {
        var s = d.stages[Instance.Paid(d.id) - 1];
        CozyFx.Alert(Loc.Display(Loc.Raw("Finished") + ": " + Text(s.nameEn, s.nameAr) + " - " + Text(s.gainEn, s.gainAr)));
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(60f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
    }

    private void OnDay(int day)
    {
        if (NetSession.IsClient || Instance != this) return;
        if (reported != day - 1) EveningReport();   // slept before the evening
        reported = day - 1;
        foreach (var d in Data.projects)
            if (Regions.Allows(d.regions) && Paid(d.id) > 0 && SaveData.GetInt(Key(d.id) + ".day", 0) == day)
                Announce(d);
        Refresh();
        float kg = Sum("flower");   // the flowers open at dawn; what was not picked yesterday has faded
        if (kg > 0f) SaveData.SetFloat(FlowerKey, kg);
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 1f;
        Refresh();
        if (WorldClock.Instance != null && WorldClock.Instance.DayProgress > 0.6f && reported != Today && !NetSession.IsClient) { reported = Today; EveningReport(); }
    }

    // ------------------------------------------------------------------ the evening: one summary instead of a message per trip

    private static float driverKg; private static int driverSar; private int reported;
    public static void DriverSold(float kg, int sar) { driverKg += kg; driverSar += sar; }

    /// <summary>What the driver and the co-op lorry did today, once in the evening (or in the morning after an early night).</summary>
    public string EveningReport()
    {
        float kg; int sar = LorryPickup(out kg);
        var lines = new List<string>();
        if (driverKg > 0.5f) lines.Add(Loc.T("The driver sold {0} kg today for {1} SAR", driverKg.ToString("N0"), driverSar.ToString("N0")));
        if (sar > 0) lines.Add(Loc.T("The co-op lorry took {0} kg of vegetables for {1} SAR", kg.ToString("N0"), sar.ToString("N0")));
        driverKg = 0f; driverSar = 0;
        foreach (var x in VillageCalendar.About(reported + 1)) lines.Add(Loc.Display(x));   // tomorrow is not like the other days
        if (lines.Count == 0) return null;
        string text = string.Join("\n", lines.ToArray());
        CozyFx.Alert(text);
        return text;
    }

    // ------------------------------------------------------------------ the co-op lorry (packing shed, stage 2)

    /// <summary>Evening: the co-op lorry buys the vegetables in the store. Returns the money (0 = no lorry, nothing to fetch).</summary>
    public int LorryPickup(out float kg)
    {
        kg = 0f;
        var eco = EconomyManager.Instance;
        if (shedStage < 2 || eco == null || NetSession.IsClient) return 0;
        kg = Mathf.Min(Data.lorryKg, eco.Stored("crops"));
        if (kg < 20f || !eco.TakeGood("crops", kg)) { kg = 0f; return 0; }
        float unit = MarketManager.Instance != null ? MarketManager.Instance.Price("crops") : eco.Good("crops").price;
        int money = Mathf.RoundToInt(kg * unit * Data.lorryShare * Career.SellMultiplier);
        using (Ledger.As(Ledger.Sales)) eco.AddMoney(money);
        return money;
    }

    // ------------------------------------------------------------------ what stands in the world

    /// <summary>Flowers waiting to be picked this morning (kg).</summary>
    public float Flowers => SaveData.GetFloat(FlowerKey, 0f);
    public string FlowerGood => Regions.CurrentId == "nile_delta" ? Data.flowerDelta : Data.flowerNajd;

    public bool PickFlowers()
    {
        var eco = EconomyManager.Instance; float kg = Flowers;
        if (eco == null || kg <= 0f || eco.Good(FlowerGood) == null) return false;
        SaveData.SetFloat(FlowerKey, 0f);
        eco.AddGood(FlowerGood, kg);
        CozyFx.Alert(Loc.Display(Loc.Raw("Gathered") + " " + kg.ToString("0.#") + " " + EconomyManager.Unit(eco.Good(FlowerGood)) + " " + EconomyManager.GoodName(eco.Good(FlowerGood))));
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        GameEvents.RaiseCustom("pickFlowers", kg);
        return true;
    }

    private static Vector3 Centre(ProjectDef d)
    {
        var w = OpenWorld.Instance;
        if (d.near != "farm" && w != null && w.IsBuilt) foreach (var p in w.Layout.Pois) if (p.id == d.near) return p.arrival;
        return CozyFx.FarmStart;
    }

    private void Refresh()
    {
        if (shopFor != Regions.CurrentId) FilterShop();
        reputation = Sum("house") + Sum("village");
        foreach (var d in Data.projects)
        {
            if (!Regions.Allows(d.regions)) continue;
            int ready = Ready(d.id); bool site = UnderConstruction(d.id);
            if (d.kind == "shed") shedStage = ready;
            int now = ready * 2 + (site ? 1 : 0), was;
            if (now == 0 || (shown.TryGetValue(d.id, out was) && was == now)) continue;
            shown[d.id] = now;
            if (d.kind == "house" && FarmYard.Instance != null) { ShowHouse(d, ready, site); continue; }   // the house in the yard grows
            Vector3 c = Centre(d), pos;
            GameObject root;
            if (built.TryGetValue(d.id, out root) && root != null) { pos = root.transform.position; Destroy(root); }
            else pos = FarmProps.Remembered("proj." + d.id, c, d.near == "farm" ? 22f : 12f, d.near == "farm" ? 110f : 80f, d.radius, d.kind == "house" ? 180f : d.kind == "shed" ? 90f : 0f);
            root = new GameObject("Project " + d.id);
            root.transform.SetParent(transform, false);
            Vector3 look = c - pos; look.y = 0f;
            root.transform.SetPositionAndRotation(pos, look.sqrMagnitude > 1f ? Quaternion.LookRotation(look) : Quaternion.identity);
            for (int i = 0; i < ready; i++) FarmProps.Make(d.stages[i].prop, root.transform);
            if (site)
            {
                var s = new GameObject("Building site");
                s.transform.SetParent(root.transform, false);
                s.transform.localPosition = new Vector3(ready > 0 ? d.radius * 0.6f : 0f, 0f, 0f);
                FarmProps.Make("site", s.transform);
            }
            FarmProps.Solid(root);
            if (d.kind == "flower" && ready > 0)
            {
                CozyFx.MakeInteractable(root, new Vector3(ready == 2 ? 3.3f : 0f, 1.2f, 0f), new Vector3(ready * 6.6f, 2.4f, 10f),
                    () => Flowers > 0f ? Loc.T("[E] Pick the flowers ({0} kg)", Flowers.ToString("0.#")) : Loc.T("The next flowers open at dawn"), () => PickFlowers());
                root.GetComponent<BoxCollider>().isTrigger = true;   // you walk in between the beds
            }
            CozyFx.DataLabel(root.transform, new Vector3(0f, 4f, d.radius * 0.35f), () => Loc.Display(Text(d.nameEn, d.nameAr)), 2f, new Color(1f, 0.9f, 0.7f));
            built[d.id] = root;
        }
    }

    private void ShowHouse(ProjectDef d, int ready, bool site)
    {
        var y = FarmYard.Instance; GameObject root;
        if (built.TryGetValue(d.id, out root) && root != null) Destroy(root);
        y.SetStage(ready);
        root = new GameObject("Project " + d.id); root.transform.SetParent(transform, false); root.transform.SetPositionAndRotation(y.HousePosition, y.transform.rotation);
        if (site) { var s = new GameObject("Building site"); s.transform.SetParent(root.transform, false); s.transform.localPosition = new Vector3(6.5f, 0f, 2.5f); FarmProps.Make("site", s.transform); FarmProps.Solid(root); }
        built[d.id] = root;
    }

    public GameObject Standing(string id) => built.TryGetValue(id, out var g) ? g : null;
}
