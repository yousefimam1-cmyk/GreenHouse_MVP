using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Stations, recipes and the craft queue. Six stations stand in a small yard by the farm (built from gathered materials, no
/// money); a player-built workbench, loom, oven, hearth or well counts too (Buildings.StationNear). Work goes on while you
/// walk away, drive or sleep, and finished things go straight to the shed. Recipes become known by doing. All state is one
/// text (Capture / Apply), used by the save and by co-op. R on foot (X on a pad) opens the crafting page, E at a station too.
/// </summary>
[MazraaSystem(73)]
public class Crafting : MonoBehaviour
{
    public static Crafting Instance { get; private set; }
    public const string SaveKey = "mazraa.craft.state";
    public const float Reach = 7f, WaterReach = 6f;
    public const int MaxJobs = 5, BucketWater = 6;

    public class Job { public string station, recipe; public int n; public double finish, length; public readonly Dictionary<string, int> paid = new Dictionary<string, int>(); }
    public readonly List<Job> Jobs = new List<Job>();
    private readonly HashSet<string> built = new HashSet<string>();
    private readonly HashSet<string> known = new HashSet<string>();
    private readonly Dictionary<string, GameObject> spots = new Dictionary<string, GameObject>();
    private Vector3 yard; private Quaternion yardRot = Quaternion.identity;
    private bool dirty, started;
    public CraftPanel Panel { get; private set; }

    /// <summary>Player-built stations (free building); set by reflection in Hook(), or directly.</summary>
    public static Func<string, Vector3, float, bool> StationNear;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { StationNear = null; }

    private void Awake()
    {
        Instance = this;
        Apply(SaveData.GetString(SaveKey, ""));
        CraftStore.Changed += OnStore;
        if (!SaveData.HasKey(SaveKey)) Starter();
        RegisterPantry();
    }

    private void Start()
    {
        yard = FishSite.At("CraftYardSpot", -36f, -26f); yardRot = FarmPlan.Rot("craft", FishSite.Facing());
        started = true;
        Panel = new CraftPanel(transform);
        ShowStations();
        Hook();
        GameEvents.NewGameStarted += ResetAll;
        GameEvents.RegionChanged += OnRegion;
    }

    private void OnDestroy()
    {
        CraftStore.Changed -= OnStore;
        GameEvents.NewGameStarted -= ResetAll;
        GameEvents.RegionChanged -= OnRegion;
        if (Panel != null) Panel.Close();
        if (Instance == this) Instance = null;
    }

    private void OnStore(string id) { dirty = true; }
    private void OnRegion(string id) { Learn(false); ShowStations(); }
    private void ResetAll() { Apply(""); Starter(); ShowStations(); Write(); }

    /// <summary>Grandfather's pick, sickle and bucket: worn, but enough for the first hut. Farms from before crafting get them too.</summary>
    private static void Starter()
    {
        foreach (var id in new[] { "pick_1", "sickle_1", "bucket_1" })
        {
            var t = CraftData.Item(id);
            if (t == null) continue;
            CraftStore.Add(id, 1);
            CraftStore.Wear(t, t.uses * 0.4f);
        }
    }

    /// <summary>Free building pays from this shed and offers its own stations. Found by name, so neither branch needs the other.</summary>
    private static void Hook()
    {
        var asm = typeof(Crafting).Assembly;
        var wallet = asm.GetType("BuildWallet");
        if (wallet != null)
        {
            Set(wallet, "Count", (Func<string, int>)CraftStore.Have);
            Set(wallet, "Take", (Func<string, int, bool>)CraftStore.Take);
            Set(wallet, "Give", (Action<string, int>)CraftStore.Add);
        }
        var m = asm.GetType("Buildings")?.GetMethod("StationNear", new[] { typeof(string), typeof(Vector3), typeof(float) });
        if (m != null && m.IsStatic && StationNear == null) StationNear = (Func<string, Vector3, float, bool>)Delegate.CreateDelegate(typeof(Func<string, Vector3, float, bool>), m);
    }
    private static void Set(Type t, string field, object value) { var f = t.GetField(field, BindingFlags.Public | BindingFlags.Static); if (f != null) f.SetValue(null, value); }

    // ------------------------------------------------------------ time and jobs

    /// <summary>Calendar time in days: sleeping and the day length setting move the queue like everything else on the farm.</summary>
    public static double Now => WorldClock.Instance != null ? WorldClock.Instance.Day + (double)WorldClock.Instance.DayProgress : 1.0;
    public static double Days(float seconds) => seconds / 1440.0;

    private void Update()
    {
        if (!NetSession.IsClient) FinishJobs();
        if (dirty) { Learn(true); Write(); }
        if (Panel != null) Panel.Tick();
        if (Vehicle.Current == null && !CraftPage.IsOpen && !BuildMode.IsOpen && Time.timeScale > 0f && !NetSession.Typing && GameInput.Pressed(GameAction.VehicleAction)
            && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened) && UIManager.PanelClosedFrame != Time.frameCount) CraftPage.Open("");
    }

    private void FinishJobs()
    {
        double now = Now;
        for (int i = 0; i < Jobs.Count; i++)
        {
            var j = Jobs[i];
            if (j.finish > now) continue;
            Jobs.RemoveAt(i--);
            Finish(j);
        }
    }

    private void Finish(Job j)
    {
        var r = CraftData.Recipe(j.recipe);
        if (r == null) return;
        bool first = CraftStore.Done("craft", r.output) == 0;
        int n = r.amount * j.n;
        CraftStore.Count("craft", r.output, n);
        CraftStore.Add(r.output, n);
        var tool = CraftData.Item(r.output);
        if (tool != null && tool.tool == "rod" && FishingManager.Instance != null) FishingManager.Instance.GiveRod(tool.tier);
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(first ? 15f : Mathf.Min(6f, 1f + j.n));
        GameEvents.RaiseCustom("craft_" + r.output, n);
        GameEvents.RaiseCustom("craft", n);
        CozyFx.Alert(Loc.Display(Loc.Raw("Made") + " " + n + " × " + CraftData.Name(r.output)));
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        dirty = true;
    }

    public List<Job> JobsAt(string station) => Jobs.FindAll(j => j.station == station);

    // ------------------------------------------------------------ what is known

    public bool Known(CraftRecipe r) => r != null && Regions.Allows(r.regions) && CraftStore.Known(r.unlock);
    public bool Built(string station) => station == "hand" || built.Contains(station);

    // New recipes and stations are announced once, when what you did opens them.
    private void Learn(bool announce)
    {
        var fresh = new List<string>();
        foreach (var s in CraftData.Stations) if (CraftStore.Known(s.unlock) && known.Add("s:" + s.id)) fresh.Add(CraftData.Pick(s.nameEn, s.nameAr, s.nameEg));
        foreach (var r in CraftData.Recipes) if (Known(r) && known.Add(r.id) && r.unlock != null) fresh.Add(CraftData.Name(r.output));
        if (fresh.Count == 0) return;
        if (started) ShowStations();
        if (!announce) return;
        string text = string.Join(Loc.IsArabic ? "، " : ", ", fresh.GetRange(0, Mathf.Min(3, fresh.Count)).ToArray());
        CozyFx.Alert(Loc.Display(Loc.Raw("You now know how to make") + ": " + text + (fresh.Count > 3 ? " +" + (fresh.Count - 3) : "")));
    }

    // ------------------------------------------------------------ places

    /// <summary>Is a station within reach of a point: ours in the yard, or a player-built one?</summary>
    public bool StationAt(string station, Vector3 p)
    {
        if (station == "hand") return true;
        if (built.Contains(station) && Flat(p - SpotOf(station)) <= Reach) return true;
        if (StationNear == null) return false;
        switch (station)
        {
            case "kiln": return StationNear("oven", p, Reach);
            case "kitchen": return StationNear("hearth", p, Reach) || StationNear("oven", p, Reach);
            case "workbench": case "loom": return StationNear(station, p, Reach);
        }
        return false;
    }

    /// <summary>Water to fill a bucket: the well, the pen trough, the fish pond, a canal, a player-built well.</summary>
    public static bool WaterAt(Vector3 p)
    {
        foreach (var w in FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (Flat(w.transform.position - p) < WaterReach) return true;
        var fish = FishingManager.Instance;
        if (fish != null && fish.Pond != null && Flat(fish.Pond.position - p) < FishingManager.PondRadius + WaterReach) return true;
        var pen = AnimalPen.Instance;
        if (pen != null && pen.WaterLevel > 0.05f)
            foreach (var t in pen.GetComponentsInChildren<PenTask>()) if (t.kind == PenTaskKind.Water && Flat(t.transform.position - p) < 4f) return true;
        var s = OpenWorld.Instance != null ? OpenWorld.Instance.Shape : null;
        if (s != null && (s.CanalDistance(p.x, p.z) < 10f || (s.PondRadius > 0f && Flat(p - s.Pond) < s.PondRadius + WaterReach))) return true;
        return StationNear != null && StationNear("well", p, WaterReach);
    }

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    private Vector3 SpotOf(string station)
    {
        int i = Mathf.Max(0, Array.FindIndex(CraftData.Stations, s => s.id == station));
        return yard + yardRot * new Vector3((i % 3 - 1) * 4.4f, 0f, (i / 3) * -4.4f);
    }
    public Vector3 YardPosition => yard;

    private void ShowStations()
    {
        if (!started) return;
        foreach (var s in CraftData.Stations)
        {
            string want = built.Contains(s.id) ? "built" : CraftStore.Known(s.unlock) ? "plot" : "";
            spots.TryGetValue(s.id, out var go);
            if (go != null && go.name == s.id + " " + want) continue;
            if (go != null) { NetIds.Clear(); Destroy(go); }
            spots.Remove(s.id);
            if (want == "") continue;
            var root = new GameObject(s.id + " " + want);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(Build.OnGround(SpotOf(s.id)), yardRot);
            float h = StationLooks.Make(s.id, root.transform, want == "built");
            var def = s;
            CozyFx.MakeInteractable(root, new Vector3(0f, h * 0.5f, 0f), new Vector3(2f, h, 1.4f), () => Prompt(def), () => { if (built.Contains(def.id)) CraftPage.Open(def.id); else CraftNet.Do("craft.station", def.id); });
            spots[s.id] = root;
        }
    }

    private string Prompt(CraftStationDef s)
    {
        string name = CraftData.Pick(s.nameEn, s.nameAr, s.nameEg);
        return Loc.Display("[E] " + (built.Contains(s.id) ? name : Loc.Raw("Build") + " " + name + ": " + CostText(s.cost, 1)));
    }

    /// <summary>"10 Wood (4), ..." : need, name, what you have. Unshaped.</summary>
    public static string CostText(CraftCost[] cost, int times)
    {
        var sb = new StringBuilder();
        if (cost != null) foreach (var c in cost)
        {
            if (sb.Length > 0) sb.Append(Loc.IsArabic ? "، " : ", ");
            sb.Append(Mathf.CeilToInt(c.n * times)).Append(' ').Append(CraftData.Name(BestOf(c))).Append(" (").Append(CraftStore.Have(c)).Append(')');
        }
        return sb.ToString();
    }
    /// <summary>The alternative to name: the one you have most of, else the first.</summary>
    public static string BestOf(CraftCost c) { string best = c.any[0]; foreach (var id in c.any) if (CraftStore.Have(id) > CraftStore.Have(best)) best = id; return best; }

    // ------------------------------------------------------------ changes (only through CraftNet.Handle: host or offline)

    /// <summary>Why this cannot start now (English Loc key), or null.</summary>
    public string Block(CraftRecipe r, int n, Vector3 from)
    {
        if (r == null || !Known(r)) return "You do not know this yet";
        if (!StationAt(r.station, from)) return "Stand at the right station";
        var t = CraftData.Item(r.output);
        if (t != null && t.IsTool && (CraftStore.Owns(t.id) || Jobs.Exists(j => j.recipe == r.id))) return "You already have this tool: sharpen it instead";
        if (JobsAt(r.station).Count >= MaxJobs) return "This station is busy";
        return CraftStore.CanPay(r.inputs, n) ? null : "Not enough materials";
    }

    public string HandleStart(Vector3 from, string recipe, int n)
    {
        var r = CraftData.Recipe(recipe);
        if (r != null && CraftData.Item(r.output) != null && CraftData.Item(r.output).IsTool) n = 1;
        string why = Block(r, n, from);
        if (why != null) return why;
        var job = new Job { station = r.station, recipe = r.id, n = n, length = Days(r.seconds * n) };
        CraftStore.TryPay(r.inputs, n, job.paid);
        double start = Now;
        foreach (var j in Jobs) if (j.station == r.station) start = Math.Max(start, j.finish);
        job.finish = start + job.length;
        Jobs.Add(job);
        dirty = true;
        return null;
    }

    /// <summary>Take back the last job of a station: everything paid returns.</summary>
    public string HandleCancel(string station)
    {
        int i = Jobs.FindLastIndex(j => j.station == station);
        if (i < 0) return "Nothing to cancel";
        var job = Jobs[i];
        Jobs.RemoveAt(i);
        foreach (var kv in job.paid) CraftStore.Add(kv.Key, kv.Value);
        dirty = true;
        return null;
    }

    public string HandleBuild(Vector3 from, string station)
    {
        var s = CraftData.Station(station);
        if (s == null || built.Contains(station) || !CraftStore.Known(s.unlock)) return "Not available";
        if (Flat(from - SpotOf(station)) > Reach) return "Too far away";
        if (!CraftStore.TryPay(s.cost)) return "Not enough materials";
        built.Add(station);
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(40f);
        GameEvents.RaiseCustom("station_" + station, 1f);
        CozyFx.Alert(Loc.Display(Loc.Raw("Built") + ": " + CraftData.Pick(s.nameEn, s.nameAr, s.nameEg)));
        ShowStations();
        dirty = true;
        return null;
    }

    /// <summary>Send handmade things to the market store: from there the truck and contracts take them like any other good.</summary>
    public string HandleSell(string id, int n)
    {
        var it = CraftData.Item(id); var eco = EconomyManager.Instance;
        if (it == null || eco == null || string.IsNullOrEmpty(it.good) || eco.Good(it.good) == null) return "Not available";
        if (!CraftStore.Take(id, n)) return "Not enough materials";
        eco.AddGood(it.good, n);
        GameEvents.RaiseCustom("craftToMarket", n);
        return null;
    }

    public static CraftCost[] SharpenCost(CraftItem t)
    {
        var r = t != null ? Array.Find(CraftData.Recipes, x => x.output == t.id) : null;
        if (r == null) return new CraftCost[0];
        var list = new List<CraftCost>();
        for (int i = 0; i < r.inputs.Length && i < 2; i++) list.Add(new CraftCost { any = r.inputs[i].any, n = Mathf.Max(1, Mathf.FloorToInt(r.inputs[i].n * 0.5f)) });
        return list.ToArray();
    }

    /// <summary>First-tier tools are sharpened anywhere, better ones at the workbench.</summary>
    public string HandleSharpen(Vector3 from, string id)
    {
        var t = CraftData.Item(id);
        if (t == null || !t.IsTool || !CraftStore.Owns(id) || t.tool == "rod") return "Not available";
        if (CraftStore.UsesLeft(id) >= t.uses) return "It is as good as new";
        if (t.tier > 1 && !StationAt("workbench", from) && !StationAt("forge", from)) return "Stand at the right station";
        if (!CraftStore.TryPay(SharpenCost(t))) return "Not enough materials";
        CraftStore.Sharpen(t);
        return null;
    }

    public string HandleWater(Vector3 from)
    {
        if (!WaterAt(from)) return "No water here";
        var b = CraftStore.BestTool("bucket");
        if (b == null) return "You need a bucket";
        int n = Mathf.RoundToInt(BucketWater * b.power);
        CraftStore.Add("water", n);
        CraftStore.Count("gather", "water", n);
        CraftStore.Wear(b, 1f);
        GameEvents.RaiseCustom("gather_water", n);
        return null;
    }

    // ------------------------------------------------------------ pantry (things the land here does not give)

    private static void RegisterPantry()
    {
        foreach (var i in CraftData.Items) if (i.kind == "pantry") { var item = i; Pantry(i.id, 5, () => item.price * 5); }
        Pantry("gypsum", 4, () => Prices.Cost(12));
    }
    private static void Pantry(string id, int n, System.Func<int> price)
    {
        ShopCatalog.Register(new ShopEntry
        {
            id = "pantry_" + id, category = "Pantry",
            name = () => CraftData.Name(id) + " ×" + n,
            detail = () => "(" + CraftStore.Have(id) + ")",
            price = price,
            onBought = () => CraftStore.Add(id, n)
        });
    }

    // ------------------------------------------------------------ text form: save and co-op section "craft"

    public string Capture()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(CraftStore.Capture()).Append('#').Append(string.Join(",", new List<string>(built).ToArray())).Append('#');
        for (int i = 0; i < Jobs.Count; i++)
        {
            var j = Jobs[i];
            if (i > 0) sb.Append(',');
            sb.Append(j.recipe).Append(':').Append(j.n).Append(':').Append(j.finish.ToString("0.#####", c)).Append(':').Append(j.length.ToString("0.#####", c)).Append(':');
            bool first = true;
            foreach (var kv in j.paid) { if (!first) sb.Append('+'); first = false; sb.Append(kv.Key).Append('*').Append(kv.Value); }
        }
        return sb.ToString();
    }

    /// <summary>Make this farm's crafting equal to a captured text. An empty text (old save, new game) = nothing yet.</summary>
    public void Apply(string text)
    {
        var p = (text ?? "").Split('#');
        CraftStore.Apply(p[0]);
        built.Clear(); Jobs.Clear(); known.Clear();
        if (p.Length > 1) foreach (var s in p[1].Split(',')) if (CraftData.Station(s) != null) built.Add(s);
        if (p.Length > 2) foreach (var e in p[2].Split(','))
        {
            var f = e.Split(':');
            var r = f.Length >= 5 ? CraftData.Recipe(f[0]) : null;
            if (r == null || !int.TryParse(f[1], out var n) || !D(f[2], out var fin) || !D(f[3], out var len)) continue;
            var j = new Job { recipe = r.id, station = r.station, n = Mathf.Clamp(n, 1, 20), length = Math.Max(0.0, Math.Min(1.0, len)) };
            j.finish = Math.Min(fin, Now + j.length * MaxJobs + 1.0);   // a broken date never blocks a station
            foreach (var x in f[4].Split('+')) { int q = x.IndexOf('*'); if (q > 0 && int.TryParse(x.Substring(q + 1), out var k) && k > 0) j.paid[x.Substring(0, q)] = k; }
            Jobs.Add(j);
        }
        Learn(false);
        if (started) ShowStations();
        dirty = false;
    }
    private static bool D(string s, out double v) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);

    private void Write() { dirty = false; SaveData.SetString(SaveKey, Capture()); SaveData.Save(); }
    /// <summary>Back from a friend's farm: our own shed again.</summary>
    public void ReloadLocal() => Apply(SaveData.GetString(SaveKey, ""));
}
