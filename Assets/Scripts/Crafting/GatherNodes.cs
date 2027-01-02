using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Where things can be gathered. The land is cut into 60 m cells; what grows or lies in a cell follows from the farm's seed
/// (own integer hash, so PC and phone agree), only spots someone touched are stored. The nine cells around the player exist
/// as objects. E swings the right tool, holding E keeps swinging; every hit gives something, a hit on the bright mark counts
/// half as much again. Living palms are never cut. A spot returns after its days, twice as fast when a third of its patch was
/// left standing, plants a day sooner after rain; stone and scrap surface somewhere else.
/// </summary>
[MazraaSystem(75)]
public class GatherNodes : MonoBehaviour
{
    public static GatherNodes Instance { get; private set; }
    public const string SeedKey = "mazraa.craft.seed", SaveKey = "mazraa.craft.nodes";
    public const float Cell = 60f, Reach = 5f, SweetFactor = 1.5f, BareHands = 0.5f, FarmClear = 32f;

    public class Spot
    {
        public string key; public GatherNodeDef def; public Vector3 pos; public int gen; public float yaw;
        public GameObject go, mark; public List<PartMesh> look; public int chunks; public Vector3 size;
    }
    private class Touched { public float left; public int back, gen; }   // back = day it returns (0 = still being worked)
    private readonly Dictionary<string, Touched> touched = new Dictionary<string, Touched>();
    private readonly Dictionary<long, List<Spot>> plans = new Dictionary<long, List<Spot>>();
    private readonly Dictionary<long, List<Spot>> live = new Dictionary<long, List<Spot>>();
    private float streamTimer, saveTimer; private bool dirty;

    /// <summary>A hit landed on this machine: spot, on the mark, used up. For animation, sound and effects agents.</summary>
    public static event Action<Spot, bool, bool> Hit;
    /// <summary>What a player swings now ("axe", "" = hands) and how far the swing is (0..1); null = not swinging.</summary>
    public string SwingTool { get; private set; }
    public float SwingPhase { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Hit = null; }

    private void Awake() { Instance = this; Apply(SaveData.GetString(SaveKey, "")); }
    private void Start()
    {
        WorldClock.DayStarted += OnDay; GameEvents.NewGameStarted += ResetAll; GameEvents.RegionChanged += OnRegion; OpenWorld.Built += Rebuild;
        fx = new GatherFx(transform);
    }
    private void OnDestroy()
    {
        WorldClock.DayStarted -= OnDay; GameEvents.NewGameStarted -= ResetAll; GameEvents.RegionChanged -= OnRegion; OpenWorld.Built -= Rebuild;
        if (fx != null) fx.Dispose();
        if (Instance == this) Instance = null;
    }
    private void OnRegion(string id) => ResetAll();
    private void ResetAll() { SaveData.DeleteKey(SeedKey); touched.Clear(); Rebuild(); dirty = true; }
    private static int Today => WorldClock.Instance != null ? WorldClock.Instance.Day : 1;
    private int remoteSeed;
    public int Seed
    {
        get
        {
            if (NetSession.IsClient && remoteSeed != 0) return remoteSeed;
            int s = SaveData.GetInt(SeedKey, 0);
            if (s != 0) return s;
            // follows from the farm's other finds, so a new system does not change the farm's luck elsewhere (WildFinds rolls it 2 s after the start)
            int wild = SaveData.GetInt("mazraa.wild.seed", 0);
            if (wild == 0) return 1;
            s = wild % 999983 + 7;
            SaveData.SetInt(SeedKey, s);
            plans.Clear();
            return s;
        }
    }

    // ------------------------------------------------------------ the plan of the land

    /// <summary>Stable hash to 0..1 (no System.Random, no GetHashCode: same on every platform).</summary>
    public static float Roll(int seed, int a, int b, string s, int n)
    {
        unchecked
        {
            uint h = 2166136261u ^ (uint)seed;
            h = (h ^ (uint)a) * 16777619u; h = (h ^ (uint)b) * 16777619u; h = (h ^ (uint)n) * 16777619u;
            foreach (char c in s) h = (h ^ c) * 16777619u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
    private static long CellId(int x, int z) => ((long)x << 32) ^ (uint)z;
    private static int CellOf(float v) => Mathf.FloorToInt(v / Cell);
    public static string Key(int x, int z, string def, int i) => x.ToString(CultureInfo.InvariantCulture) + "." + z.ToString(CultureInfo.InvariantCulture) + "." + def + "." + i.ToString(CultureInfo.InvariantCulture);

    /// <summary>Every spot of a cell, whether it stands now or not.</summary>
    public List<Spot> Plan(int cx, int cz)
    {
        long id = CellId(cx, cz);
        if (plans.TryGetValue(id, out var list)) return list;
        if (plans.Count > 400) { plans.Clear(); foreach (var kv in live) plans[kv.Key] = kv.Value; }   // the ones with objects stay the same spots
        list = new List<Spot>();
        var world = OpenWorld.Instance;
        int seed = Seed;
        foreach (var d in CraftData.Nodes)
        {
            if (!Regions.Allows(d.regions)) continue;
            int whole = Mathf.FloorToInt(d.perCell);
            int n = whole + (Roll(seed, cx, cz, d.id, 9000) < d.perCell - whole ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                string key = Key(cx, cz, d.id, i);
                int gen = touched.TryGetValue(key, out var t) ? t.gen : 0;
                for (int k = 0; k < 4; k++)   // a few tries for good ground
                {
                    int salt = i * 101 + gen * 1009 + k * 17;
                    var p = new Vector3((cx + Roll(seed, cx, cz, d.id, salt + 1)) * Cell, 0f, (cz + Roll(seed, cx, cz, d.id, salt + 2)) * Cell);
                    if (Roll(seed, cx, cz, d.id, salt + 3) >= Fit(d, p, world)) continue;
                    if (list.Exists(o => Flat(o.pos - p) < (d.id == "fallen_palm" || o.def.id == "fallen_palm" ? 4.5f : 2.6f))) continue;
                    list.Add(new Spot { key = key, def = d, pos = p, gen = gen, yaw = Roll(seed, cx, cz, d.id, salt + 4) * 360f });
                    break;
                }
            }
        }
        plans[id] = list;
        return list;
    }

    /// <summary>0..1: how well a spot of this kind sits at p (0 = never: roads, places, fields, the farm yard).</summary>
    public static float Fit(GatherNodeDef d, Vector3 p, OpenWorld world)
    {
        if (Flat(p - CozyFx.FarmStart) < FarmClear || FarmPlan.Reserved(p, 3.2f)) return 0f;
        if (FarmFields.Instance != null && FarmFields.Instance.FieldAt(p, 4f) != null) return 0f;
        foreach (var lot in DesertDressing.SellLots) if (Flat(p - lot) < 7f) return 0f;
        if (world == null || !world.IsBuilt) return d.where == "any" || d.where == "dry" ? 1f : 0.4f;
        var S = world.Shape; var L = world.Layout;
        if (world.TreeNear(p)) return 0f;
        if (!L.InWorld(p, 25f) || !world.HasGroundAt(p)) return 0f;
        if (S.RoadDistance(p, out _, out float half) < half + 3f) return 0f;
        foreach (var poi in L.Pois) if (Flat(p - poi.pos) < poi.radius + 8f) return 0f;
        foreach (var f in L.Fuels) if (Flat(p - f.pos) < FuelStations.PadRadius + 8f) return 0f;
        float canal = S.CanalDistance(p.x, p.z), wadi = S.WadiMask(p.x, p.z), pond = S.PondRadius > 0f ? Flat(p - S.Pond) - S.PondRadius : 9999f;
        if (canal < 2.5f || pond < 1f) return 0f;
        float rock = S.PlateauMask(p.x, p.z);
        bool delta = S.Delta;
        switch (d.where)
        {
            case "water": return delta ? (canal < 14f ? 1f : 0.06f) : wadi > 0.35f || pond < 16f ? 1f : 0.05f;
            case "rock": return delta ? 0.25f : rock > 0.3f ? 1f : 0.4f;
            case "sand": return delta ? (canal < 45f ? 0.6f : 0.15f) : rock > 0.5f ? 0.1f : 0.8f;
            case "salt": return delta ? 0.2f : rock > 0.3f || wadi > 0.2f ? 0f : 0.4f;
            case "grove": return delta ? (canal < 45f ? 1f : 0.35f) : wadi > 0.1f || pond < 60f ? 1f : 0.45f;
            case "dry": return delta ? 0.6f : 1f;
        }
        return 1f;
    }
    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    /// <summary>Standing and in season today.</summary>
    public bool Ready(Spot s)
    {
        if (s == null) return false;
        if (s.def.seasons != null && s.def.seasons.Length > 0 && WorldClock.Instance != null && Array.IndexOf(s.def.seasons, WorldClock.SeasonId(WorldClock.Instance.Season)) < 0) return false;
        return !touched.TryGetValue(s.key, out var t) || t.back <= Today;
    }
    public float Left(Spot s) => touched.TryGetValue(s.key, out var t) && t.back == 0 && t.left > 0f ? Mathf.Min(t.left, s.def.health) : s.def.health;

    /// <summary>The spot of a key, or null (keys come over the network: anything may be in them).</summary>
    public Spot Find(string key)
    {
        var p = (key ?? "").Split('.');
        if (p.Length != 4 || !int.TryParse(p[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int x) || !int.TryParse(p[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int z) || Mathf.Abs(x) > 1000 || Mathf.Abs(z) > 1000) return null;
        return Plan(x, z).Find(s => s.key == key);
    }

    /// <summary>Spots standing now within a radius, nearest first (map hints, tests, missions).</summary>
    public List<Spot> Near(Vector3 p, float radius, string def = null)
    {
        var list = new List<Spot>();
        for (int x = CellOf(p.x - radius); x <= CellOf(p.x + radius); x++) for (int z = CellOf(p.z - radius); z <= CellOf(p.z + radius); z++)
            foreach (var s in Plan(x, z)) if ((def == null || s.def.id == def) && Flat(s.pos - p) <= radius && Ready(s)) list.Add(s);
        list.Sort((a, b) => Flat(a.pos - p).CompareTo(Flat(b.pos - p)));
        return list;
    }

    // ------------------------------------------------------------ a hit (host / offline, through CraftNet)

    /// <summary>The tool a hit on this spot would use, and its work per hit (0 = cannot).</summary>
    public static float Power(GatherNodeDef d, out CraftItem tool)
    {
        tool = CraftStore.BestTool(d.tool);
        if (tool != null && tool.tier < d.minTier) tool = null;
        if (tool != null) return tool.power;
        return string.IsNullOrEmpty(d.tool) ? 1f : d.bare ? BareHands : 0f;
    }

    /// <summary>Total of one yield for this standing of the spot (fixed by the seed: reloading does not roll again).</summary>
    private int Total(Spot s, int y)
    {
        var e = s.def.yields[y];
        int salt = 500 + y * 7 + s.gen * 13 + (touched.TryGetValue(s.key, out var t) ? t.gen : 0);
        if (e.chance < 1f && Roll(Seed, 1, 0, s.key, salt) >= e.chance) return 0;
        return e.min + Mathf.FloorToInt(Roll(Seed, 2, 0, s.key, salt) * (e.max - e.min + 0.999f));
    }

    public string HandleHit(Vector3 from, string key, bool sweet)
    {
        var s = Find(key);
        if (s == null || !Ready(s)) return "There is nothing left here";
        if (Flat(from - s.pos) > Reach + s.def.health * 0.1f) return "Too far away";
        float power = Power(s.def, out var tool);
        if (power <= 0f) return CraftStore.Owns(s.def.tool + "_1") || CraftStore.Owns(s.def.tool + "_2") || CraftStore.Owns(s.def.tool + "_3") ? "Your tool is blunt: sharpen it on the crafting page" : NeedKey(s.def.tool);
        float before = Left(s), after = Mathf.Max(0f, before - power * PlayerNeeds.Work * (sweet ? SweetFactor : 1f));
        bool over = after <= 0.001f;
        float h = s.def.health, f0 = 1f - before / h, f1 = over ? 1f : 1f - after / h;
        float bonus = (tool != null ? tool.yieldBonus : 0f) + (PlayerNeeds.Buffed("lucky") ? 0.15f : 0f);
        var text = new StringBuilder();
        for (int y = 0; y < s.def.yields.Length; y++)
        {
            int total = Total(s, y);
            int n = Mathf.FloorToInt(total * f1 + 1e-3f) - Mathf.FloorToInt(total * f0 + 1e-3f);
            if (over && bonus > 0f && total > 0) { float b = total * bonus; n += Mathf.FloorToInt(b) + (Roll(Seed, 3, Today, s.key, y) < b - Mathf.Floor(b) ? 1 : 0); }
            if (n <= 0) continue;
            string item = s.def.yields[y].item;
            CraftStore.Count("gather", item, n);
            CraftStore.Add(item, n);
            GameEvents.RaiseCustom("gather_" + item, n);
            if (text.Length > 0) text.Append("  ");
            text.Append('+').Append(n).Append(' ').Append(CraftData.Name(item));
        }
        if (tool != null && CraftStore.Wear(tool, PlayerNeeds.Buffed("steady") ? 0.7f : 1f)) CraftNet.Say("Your tool is blunt: sharpen it on the crafting page");
        if (!touched.TryGetValue(key, out var t)) touched[key] = t = new Touched();
        t.left = after; t.back = 0;
        if (over)
        {
            t.back = Today + ReturnDays(s);
            GameEvents.RaiseCustom("gatherSpot", 1f);
            if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(1.5f);
        }
        dirty = true;
        if (text.Length > 0) FeedbackFX.Float(Ground(s) + Vector3.up * (0.9f + s.size.y * 0.5f), text.ToString(), UiTheme.Accent);
        return null;
    }

    private static string NeedKey(string tool) => tool == "axe" ? "You need an axe" : tool == "pick" ? "You need a pick" : tool == "shovel" ? "You need a shovel" : "You need a sickle";

    /// <summary>Days until the spot returns: half when at least a third of its kind still stands in the nine cells around it.</summary>
    public int ReturnDays(Spot s)
    {
        int all = 0, up = 0, cx = CellOf(s.pos.x), cz = CellOf(s.pos.z);
        for (int x = cx - 1; x <= cx + 1; x++) for (int z = cz - 1; z <= cz + 1; z++) foreach (var o in Plan(x, z)) if (o.def == s.def) { all++; if (o != s && Ready(o)) up++; }
        float days = s.def.regrowDays;
        return Mathf.Max(1, Mathf.RoundToInt(all > 1 && up * 3 >= all ? days * 0.5f : days));
    }

    private void OnDay(int day)
    {
        if (NetSession.IsClient) return;
        bool rain = WorldClock.Instance != null && WorldClock.Instance.Weather == Weather.Rain, moved = false;
        foreach (var key in new List<string>(touched.Keys))
        {
            var t = touched[key];
            string id = key.Split('.')[2];
            var d = Array.Find(CraftData.Nodes, n => n.id == id);
            if (d == null) { touched.Remove(key); continue; }
            if (t.back == 0) continue;
            if (rain && d.fx == "plant" && t.back > day) t.back--;
            if (t.back > day) continue;
            if (d.Moves) { t.gen = (t.gen + 1) % 1000; t.left = d.health; t.back = 0; moved = true; }   // surfaces somewhere else in the cell
            else touched.Remove(key);
        }
        dirty = true;
        if (moved) Rebuild(); else Refresh();
    }

    // ------------------------------------------------------------ text form: save and co-op section "gather"

    /// <summary>"seed;key=left:back:gen,..." for the spots someone used.</summary>
    public string Capture()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder().Append(Seed.ToString(c)).Append(';');
        bool first = true;
        foreach (var kv in touched)
        {
            if (!first) sb.Append(','); first = false;
            sb.Append(kv.Key).Append('=').Append(kv.Value.left.ToString("0.##", c)).Append(':').Append(kv.Value.back.ToString(c)).Append(':').Append(kv.Value.gen.ToString(c));
        }
        return sb.ToString();
    }

    public void Apply(string text)
    {
        var c = CultureInfo.InvariantCulture;
        int cut = (text ?? "").IndexOf(';');
        int seed = 0;
        if (cut > 0) int.TryParse(text.Substring(0, cut), NumberStyles.Integer, c, out seed);
        bool replan = seed != remoteSeed && NetSession.IsClient;
        remoteSeed = seed;
        var gens = new Dictionary<string, int>();
        foreach (var kv in touched) gens[kv.Key] = kv.Value.gen;
        touched.Clear();
        if (cut >= 0) foreach (var e in text.Substring(cut + 1).Split(','))
        {
            int q = e.IndexOf('=');
            if (q <= 0) continue;
            var f = e.Substring(q + 1).Split(':'); string key = e.Substring(0, q);
            if (f.Length < 3 || key.Split('.').Length != 4 || !float.TryParse(f[0], NumberStyles.Float, c, out var left) || !int.TryParse(f[1], NumberStyles.Integer, c, out var back) || !int.TryParse(f[2], NumberStyles.Integer, c, out var gen) || float.IsNaN(left)) continue;
            touched[key] = new Touched { left = Mathf.Max(0f, left), back = back, gen = Mathf.Clamp(gen, 0, 999) };
            if ((gens.TryGetValue(key, out var g) ? g : 0) != gen) replan = true;
            gens.Remove(key);
        }
        foreach (var g in gens.Values) if (g != 0) replan = true;
        if (replan) Rebuild(); else Refresh();
    }
    /// <summary>Back from a friend's farm: our own land again.</summary>
    public void ReloadLocal() { remoteSeed = 0; touched.Clear(); Apply(SaveData.GetString(SaveKey, "")); Rebuild(); }
    private void Write() { dirty = false; saveTimer = 2f; SaveData.SetString(SaveKey, Capture()); SaveData.Save(); }

    // ------------------------------------------------------------ objects around the player

    private void Rebuild()
    {
        plans.Clear();
        foreach (var l in live.Values) foreach (var s in l) Hide(s);
        live.Clear(); swing = null; SwingTool = null;
        streamTimer = 0.5f;
    }
    private static void Hide(Spot s) { if (s.go != null) Destroy(s.go); s.go = null; s.mark = null; }

    private void Refresh() { foreach (var l in live.Values) foreach (var s in l) Match(s); }
    private void Match(Spot s)
    {
        bool want = Ready(s);
        if (want && s.go == null) Show(s);
        else if (!want && s.go != null && s != swing) Hide(s);
        else if (want) Chunks(s);
    }

    private Vector3 Ground(Spot s) => s.go != null ? s.go.transform.position : Build.OnGround(s.pos);

    private void Show(Spot s)
    {
        var root = new GameObject("Gather_" + s.key);
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(Build.OnGround(s.pos), Quaternion.Euler(0f, s.yaw, 0f));
        s.size = StationLooks.Node(s.def, root.transform, new System.Random((int)(s.yaw * 1000f)));
        s.look = GatherLooks.Last;
        s.chunks = root.transform.childCount;
        s.go = root;
        var spot = s;
        CozyFx.MakeInteractable(root, new Vector3(0f, s.size.y * 0.5f, 0f), s.size, () => Prompt(spot), () => StartSwing(spot));
        var col = root.GetComponent<BoxCollider>();
        bool solid = s.def.id == "rock" || s.def.id == "gypsum_seam" || s.def.id == "scrap" || s.def.id == "deadwood" || s.def.id == "fallen_palm";
        if (col != null) col.isTrigger = !solid;   // you walk and drive through grass, not through rock
        Chunks(s);
    }

    /// <summary>Pieces disappear as the work goes on.</summary>
    private void Chunks(Spot s)
    {
        if (s.go == null || s.chunks <= 1) return;
        int keep = Mathf.Clamp(Mathf.CeilToInt(s.chunks * Left(s) / s.def.health), 1, s.chunks);
        for (int i = 0; i < s.chunks; i++) { var c = s.go.transform.GetChild(i).gameObject; if (c.activeSelf != i < keep) c.SetActive(i < keep); }
    }

    private string Prompt(Spot s)
    {
        float power = Power(s.def, out var tool);
        string name = CraftData.Pick(s.def.nameEn, s.def.nameAr, s.def.nameEg);
        if (power <= 0f) return Loc.Display(name + ": " + Loc.Raw(NeedKey(s.def.tool)));
        return Loc.Display("[E] " + Loc.Raw("Gather") + ": " + name + (tool != null ? " (" + CraftData.Name(tool.id) + ")" : string.IsNullOrEmpty(s.def.tool) ? "" : " (" + Loc.Raw("bare hands, slow") + ")"));
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        streamTimer -= dt;
        if (streamTimer <= 0f) { streamTimer = 0.2f; Stream(); }
        if (dirty && (saveTimer -= dt) <= 0f && !NetSession.IsClient) Write();
        Swing(dt);
        if (fx != null) fx.Tick(dt);
    }

    // One cell a step, so walking into new land never costs a long frame.
    private void Stream()
    {
        var t = Vehicle.Current != null ? Vehicle.Current.transform : CozyFx.Player;
        if (t == null || (Seed == 1 && !NetSession.IsClient)) return;   // the land is not rolled yet
        int cx = CellOf(t.position.x), cz = CellOf(t.position.z);
        List<long> drop = null;
        foreach (var kv in live) { int x = (int)(kv.Key >> 32), z = (int)(uint)(kv.Key & 0xFFFFFFFF); if (Mathf.Abs(x - cx) > 2 || Mathf.Abs(z - cz) > 2) (drop ?? (drop = new List<long>())).Add(kv.Key); }
        if (drop != null) foreach (var id in drop) { foreach (var s in live[id]) if (s != swing) Hide(s); live.Remove(id); }
        for (int r = 0; r <= 1; r++) for (int x = cx - r; x <= cx + r; x++) for (int z = cz - r; z <= cz + r; z++)
        {
            long id = CellId(x, z);
            if (live.ContainsKey(id)) continue;
            var list = Plan(x, z);
            live[id] = list;
            foreach (var s in list) Match(s);
            return;
        }
    }
    public int LiveCount { get { int n = 0; foreach (var l in live.Values) foreach (var s in l) if (s.go != null) n++; return n; } }

    // ------------------------------------------------------------ the swing

    private Spot swing; private bool struck; private float swingTime, swingLength; private GatherFx fx; private int markStep;
    public bool Swinging => swing != null;

    public void StartSwing(Spot s)
    {
        if (swing != null || s == null || !Ready(s)) return;
        if (Power(s.def, out var tool) <= 0f) { CraftNet.Say(HandleBlocked(s)); return; }
        swing = s; struck = false; swingTime = 0f;
        swingLength = tool == null ? 0.5f : tool.tier >= 3 ? 0.52f : 0.62f;
        SwingTool = tool != null ? tool.tool : "";
        if (fx != null) fx.Hold(SwingTool, tool != null ? tool.tier : 0);
    }
    private string HandleBlocked(Spot s) => CraftStore.Owns(s.def.tool + "_1") || CraftStore.Owns(s.def.tool + "_2") || CraftStore.Owns(s.def.tool + "_3") ? "Your tool is blunt: sharpen it on the crafting page" : NeedKey(s.def.tool);

    private void Swing(float dt)
    {
        if (swing == null) { if (fx != null) fx.Rest(dt); return; }
        var p = CozyFx.Player;
        if (swing.go == null || p == null || Vehicle.Current != null || Flat(p.position - swing.pos) > Reach + 1f) { EndSwing(); return; }
        swingTime += dt;
        SwingPhase = Mathf.Clamp01(swingTime / swingLength);
        if (fx != null) fx.Pose(SwingPhase);
        if (!struck && SwingPhase >= 0.45f) { struck = true; Strike(p); }
        if (SwingPhase < 1f) return;
        var s = swing;
        bool more = GameInput.Held(GameAction.Interact) && Ready(s) && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened);
        EndSwing();
        if (more) StartSwing(s); else Match(s);
    }
    private void EndSwing() { var s = swing; swing = null; SwingTool = null; SwingPhase = 0f; if (s != null && !Ready(s)) Hide(s); }

    private void Strike(Transform p)
    {
        var s = swing;
        bool sweet = OnMark(s);
        if (PlayerNeeds.Instance != null) PlayerNeeds.Instance.SpendHit();
        if (!CraftNet.Do("gather.hit", s.key, sweet ? "1" : "0")) return;
        bool over = !Ready(s);
        Chunks(s);
        Vector3 at = s.mark != null ? s.mark.transform.position : Ground(s) + Vector3.up * s.size.y * 0.5f;
        if (fx != null) fx.Impact(s, at, sweet, over);
        GameSettings.Rumble(sweet ? 0.5f : 0.3f, sweet ? 0.6f : 0.25f, 0.09f);
        Hit?.Invoke(s, sweet, over);
        if (over) { if (s.mark != null) Destroy(s.mark); s.mark = null; }
        else PlaceMark(s, p);
    }

    /// <summary>Looking at the bright mark? A little more room on touch and pad.</summary>
    private static bool OnMark(Spot s)
    {
        var cam = Camera.main;
        if (s.mark == null || cam == null) return false;
        Vector3 to = s.mark.transform.position - cam.transform.position, f = cam.transform.forward;
        float along = Vector3.Dot(to, f);
        return along > 0f && (to - f * along).magnitude < (GameInput.UsingGamepad || Application.isMobilePlatform ? 0.3f : 0.17f);
    }

    // The mark moves after each hit, always on the side you stand on.
    private void PlaceMark(Spot s, Transform p)
    {
        if (s.def.health < 3f || s.go == null) return;
        if (s.mark == null)
        {
            // a gold chalk cross lying on the surface: strike here
            var gold = Build.Mat(new Color(1f, 0.74f, 0.2f), 0.3f, 0f, new Color(1.5f, 0.95f, 0.2f));
            s.mark = new GameObject("Mark");
            for (int i = -1; i <= 1; i += 2) Build.Part(PrimitiveType.Cube, s.mark.transform, Vector3.zero, new Vector3(0.2f, 0.034f, 0.014f), gold, "Stroke", new Vector3(0f, 0f, 45f * i));
            s.mark.transform.SetParent(s.go.transform, true);
        }
        markStep++;
        Vector3 to = p.position - s.go.transform.position; to.y = 0f; to = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward;
        Vector3 side = new Vector3(to.z, 0f, -to.x);
        float r = Mathf.Min(s.size.x, s.size.z) * 0.42f;
        Vector3 want = s.go.transform.position + to * r + side * (Roll(markStep, 1, 2, s.key, 1) - 0.5f) * r * 1.3f + Vector3.up * s.size.y * Mathf.Lerp(0.3f, 0.7f, Roll(markStep, 1, 2, s.key, 2));
        s.mark.transform.SetPositionAndRotation(want, Quaternion.LookRotation(to));
        if (s.look == null) return;
        // from the eye towards the wished spot, onto the piece that is really there; else straight at the middle
        var cam = Camera.main; Vector3 eye = cam != null ? cam.transform.position : p.position + Vector3.up * 1.6f; var root = s.go.transform; int standing = 0;
        while (standing < s.chunks && root.GetChild(standing).gameObject.activeSelf) standing++;
        for (int i = 0; i < 6; i++)
        {
            Vector3 aim = Vector3.Lerp(want, root.position + Vector3.up * s.size.y * 0.25f, i / 5f);
            if (!GatherLooks.Surface(s.look, standing, root.InverseTransformPoint(eye), (Quaternion.Inverse(root.rotation) * (aim - eye)).normalized, out var at, out var n)) continue;
            Vector3 up = root.rotation * n;
            s.mark.transform.SetPositionAndRotation(root.TransformPoint(at) + up * 0.012f, Quaternion.LookRotation(up));
            break;
        }
    }
}

