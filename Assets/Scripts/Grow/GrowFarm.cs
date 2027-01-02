using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The developing game in the world (rules in GrowCore): home beds, the stall menu and seed seller, the farm shop with its
/// customers, the buried plot, the pit behind the house, chests, flying drops and the end of day card. Every change goes
/// through the "grow" action so guests ask the host; the state is the "grow" section. Saved as mazraa.grow.
/// </summary>
[MazraaSystem(83)]
public partial class GrowFarm : MonoBehaviour, INetSection
{
    public const string Key = "mazraa.grow";
    public static GrowFarm Instance { get; private set; }
    public GrowCore Core { get; private set; }
    public static bool Climbing => Instance != null && Instance.Core != null && Instance.Core.Climbing;

    void INetSection.OnEvent(string text) { }
    void INetSection.RestoreLocal() { string s = SaveData.GetString(Key, ""); Core = string.IsNullOrEmpty(s) ? GrowCore.New(false) : JsonUtility.FromJson<GrowCore>(s); Bind(); Clear(); Build(); }   // back on your own farm
    string INetSection.Id => "grow";
    float INetSection.Every => 0.5f;
    string INetSection.Capture() => JsonUtility.ToJson(Core);
    void INetSection.Apply(string text) { if (!string.IsNullOrEmpty(text)) { Core = JsonUtility.FromJson<GrowCore>(text); Bind(); } }

    private GameObject root, plot, room, orb, walls, counter;
    private readonly GameObject[] plants = new GameObject[GrowCore.Plants * GrowCore.MaxBeds];
    private readonly int[] looks = new int[GrowCore.Plants * GrowCore.MaxBeds];
    private GameObject[] beds = new GameObject[GrowCore.MaxBeds], sand, tiles, finds = new GameObject[4];
    private Vector3 home, pitTop, plotAt;
    private float look, save, stockT;
    private int builtStep = -1, page;
    private Vector3 fwd, side;
    private static bool Najd => Regions.CurrentId == "najd";
    public const float PitHeight = 200f;

    private void Awake()
    {
        Instance = this;
        string text = SaveData.GetString(Key, "");
        Core = string.IsNullOrEmpty(text) ? GrowCore.New(false) : JsonUtility.FromJson<GrowCore>(text);
        Bind();
        NetWorld.Register(this);
        NetActions.Register("grow", NetPermission.Helper, Run);
    }

    private void OnEnable() { GameEvents.NewGameStarted += OnNewGame; WorldClock.DayStarted += OnDay; }
    private void OnDisable() { GameEvents.NewGameStarted -= OnNewGame; WorldClock.DayStarted -= OnDay; }
    private void Start() => Invoke(nameof(Build), 2f);   // after the roadside stand
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Bind()
    {
        var c = Core;
        c.Earn = n => { if (EconomyManager.Instance == null) return; using (Ledger.As(Ledger.Sales)) EconomyManager.Instance.AddMoney(n); };
        c.Pay = n => EconomyManager.Instance != null && EconomyManager.Instance.Spend(n);
        c.Stars = CropMastery.StarsOf;
        c.chance = RareCrops.Chance;
        c.Said = OnSaid;
        c.Worked = n => CoopGoals.Report(CoopGoals.Kind.Work, n);
    }

    public void Save() { SaveData.SetString(Key, JsonUtility.ToJson(Core)); SaveData.Save(); }

    private void OnNewGame() { Core = GrowCore.New(false); Bind(); Clear(); Invoke(nameof(Build), 1f); }

    /// <summary>A new farm that starts small: one bed, bare hands, no vehicles yet.</summary>
    public void BeginSmall()
    {
        Core = GrowCore.New(true); Bind(); Core.NewDay(CozyFx.Today);
        if (EconomyManager.Instance != null) EconomyManager.Instance.Spend(EconomyManager.Instance.Money);
        Save(); Clear(); Build();
    }

    // ---------------- actions (host decides) ----------------

    public static void Do(string verb, int a = 0, int b = 0) => NetActions.Do("grow", verb, a.ToString(), b.ToString());

    private string Run(NetActor who, string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[1], out int a) || !int.TryParse(args[2], out int b)) return "This can't be done here";
        var c = Core; var w = WorkerManager.Instance; string no = null;
        switch (args[0])
        {
            case "work": if (a >= 0 && a < c.Beds && c.Work(a) == '-') no = c.basket >= c.BasketSize ? "The basket is full, sell it at the stall" : "Still growing"; break;
            case "sell": c.Sell(); break;
            case "next": if (!c.BuyNext()) no = "Not enough money"; break;
            case "seed": if (!c.BuySeeds(a)) no = "Not enough money"; break;
            case "use": if (a >= 0 && a < c.bag.Length) c.chosen = a; break;
            case "save": if (!c.SaveSeeds()) no = "Pick a good plant first"; break;
            case "merge": if (c.Merge() < 0) no = "Three equal seeds are needed"; break;
            case "sweep": if (a >= 0 && b >= 0 && a < GrowCore.Land && b < GrowCore.Land && c.Sweep(a, b) == 0 && c.sacks >= c.SackSize) no = "The sack is full, sell it at the stall"; break;
            case "dig": int d = c.Dig(); no = d == 0 ? "The bag is full, climb out and sell" : d < 0 ? "Too dark without a lamp" : null; break;
            case "strike": if (c.Strike(CozyFx.Today) == 0) no = "It is quiet now, come back tomorrow"; break;
            case "pit": if (!c.BuyPit(Pits[Mathf.Clamp(a, 0, 3)])) no = "Not enough money"; break;
            case "shop": if (!c.BuyShop(Shops[Mathf.Clamp(a, 0, 3)])) no = "Not enough money"; break;
            case "price": c.price = (c.price + 1) % 3; break;
            case "stock": if (Stock() <= 0f) no = "Nothing to put on the shelves"; break;
            case "hire":
                if (a < 0 || a >= GrowCore.Crew || w == null) break;
                if (!c.Hire(a)) { no = "Not enough money"; break; }
                w.Hire(WorkerRole.Planter + a);
                if (!w.IsHired(WorkerRole.Planter + a)) c.crew[a] = 0;
                break;
            case "train": if (a >= 0 && a < GrowCore.Crew && !c.Train(a)) no = "Not enough money"; break;
            case "assign": if (a >= 0 && a < GrowCore.Crew) c.Assign(a); break;
            case "tractor": if (c.TractorPass() == 0) no = "Still growing"; else StartCoroutine(Pass()); break;
            case "chest": int t = c.OpenChest(); if (t >= 0) ChestShow(t); break;
            case "egg": if (!c.BuyEgg()) no = "Not enough money"; break;
        }
        Save(); look = 0f;
        return no;
    }

    private static readonly string[] Pits = { "shovel", "bag", "lamp", "lift" }, Shops = { "shelf", "cooler", "sign", "cashier" };

    private float Stock()
    {
        var c = Core; var eco = EconomyManager.Instance; float total = 0f;
        if (c.basket > 0)
        {
            float took = c.Shelve("garden", c.basket, c.basketWorth / (float)c.basket);
            if (took > 0f) { int worth = Mathf.RoundToInt(c.basketWorth * took / c.basket); c.basket -= (int)took; c.basketWorth -= worth; total += took; }
        }
        if (eco != null)
            foreach (var g in eco.Data.goods)
            {
                float took = eco.Stored(g.id) >= 1f ? c.Shelve(g.id, eco.Stored(g.id), g.price) : 0f;
                if (took > 0f && eco.TakeGood(g.id, took)) total += took;
            }
        return total;
    }

    // ---------------- time ----------------

    private void Update()
    {
        if (Core == null) return;
        float dt = Time.deltaTime;
        if (!NetSession.IsClient)
        {
            if (WorkerManager.Instance != null)
                for (int r = 0; r < GrowCore.Crew; r++) if (Core.crew[r] > 0 && !WorkerManager.Instance.IsHired(WorkerRole.Planter + r)) Core.crew[r] = 0;   // left unpaid
            Core.Tick(dt, WorldClock.Instance != null ? WorldClock.Instance.DayProgress : 0f, Near(counter, 20f));
            if (Core.crew[GrowCore.Stocker] > 0 && (stockT -= dt) <= 0f) { stockT = Core.CrewEvery(GrowCore.Stocker); Stock(); }
            if ((save -= dt) <= 0f) { save = 10f; if (Core.small || Core.shelves.Count > 0 || Core.egg >= 0f) Save(); }
        }
        if ((look -= dt) <= 0f) { look = 0.25f; Show(); }
    }

    private static bool Near(GameObject go, float r) => go != null && CozyFx.Player != null && (CozyFx.Player.position - go.transform.position).sqrMagnitude < r * r;

    private void OnDay(int day)
    {
        if (NetSession.IsClient || Core == null) return;
        var c = Core;
        if (c.small && c.daySold > 0)
        {
            int wages = WorkerManager.Instance != null ? WorkerManager.Instance.DailyWages : 0;
            var n = c.Next; var eco = EconomyManager.Instance;
            FarmLife.Card(Loc.Raw("End of the day"), Loc.Raw("Sold") + ": " + c.daySold + "\n" + Loc.Raw("Best crop") + ": " + Loc.Raw(ComeBackRules.Ranks[c.dayBest]) + "\n" + Loc.Raw("Rare finds") + ": " + c.dayRare
                + "\n" + Loc.Raw("Wages") + ": " + wages + (n != null && eco != null ? "\n" + Loc.Raw("Next") + ": " + Loc.Raw(n.name) + " " + Mathf.Min(eco.Money, n.price) + " / " + n.price : ""));
        }
        c.NewDay(day); Save();
    }

    private void OnSaid(string what, string d)
    {
        switch (what)
        {
            case "step": FarmLife.Card(Loc.Raw("New on your farm") + ": " + Loc.Raw(GrowCore.Steps[GrowCore.IndexOf(d)].name), Core.Next != null ? Loc.Raw("Next") + ": " + Loc.Raw(Core.Next.name) : Loc.Raw("A big farm at last")); Sound(); break;
            case "rank":
                var p = d.Split(':'); int r = int.Parse(p[0]), kind = int.Parse(p[1]);
                if (r >= 2) { FarmLife.Card(Loc.Raw(ComeBackRules.Ranks[r]) + " " + Loc.Raw(GrowCore.Seeds[kind].name) + "!", Loc.Raw("Worth") + " " + GrowCore.Worth(kind, r), Loc.Raw("Take a photo to remember it")); Sound(); }
                CollectionBook.Record("finds", "rank" + r);
                break;
            case "drop": Fly(new Color(0.9f, 0.85f, 0.5f), false); CozyFx.Alert(Loc.Display("+ " + Loc.Raw(d))); break;
            case "raredrop": Fly(new Color(0.75f, 0.4f, 1f), true); FarmLife.Card(Loc.Raw("Rare find") + "!", Loc.Raw(d)); Sound(); CollectionBook.Record("finds", d); break;
            case "chest": CozyFx.Alert(Loc.Display(Loc.Raw("A chest is waiting by the stall") + ": " + Loc.Raw(d))); break;
            case "find": FarmLife.Card(Loc.Raw("You uncovered something"), Loc.Raw(d)); Sound(); CollectionBook.Record("finds", d); break;
            case "museum": CozyFx.Alert(Loc.Display(Loc.Raw(d) + ": " + Loc.Raw("handed to the museum, and they thank you"))); CollectionBook.Record("finds", d); break;
            case "graft": CozyFx.Alert(Loc.Display(Loc.Raw("Grafted") + ": " + Loc.Raw(d))); Fly(Color.green, false); CollectionBook.Record("finds", "graft " + d); Sound(); break;
            case "stage":
                int s = Mathf.Clamp(int.Parse(d), 1, 5) - 1;
                FarmLife.Card(Loc.Raw("The sealed thing stirs"), Loc.Raw(Najd ? NajdStages[s] : DeltaStages[s])); Sound();
                break;
            case "chick":
                CollectionBook.Record("chicks", d); FarmLife.Card(Loc.Raw("The egg hatched") + "!", Loc.Raw(d)); Sound();
                var eco = EconomyManager.Instance; var hen = eco != null ? eco.Animal("chicken") : null;
                if (hen != null && eco.Owned("chicken") < hen.max) eco.AddAnimal("chicken");
                break;
            case "sold": Sound(); CozyFx.Alert(Loc.Display(Loc.Raw("Sold") + " +" + d)); break;
            case "customer": Customer(int.Parse(d)); break;
        }
    }

    private static readonly string[] NajdStages = { "It hums when you touch it", "The stone is warm like bread", "A thin crack, and the smell of rain", "Green light breathes through the cracks", "It opens: a sleeping garden of sweet water and seeds" };
    private static readonly string[] DeltaStages = { "It answers each knock with a low bell", "It is warm like a summer evening", "A crack, and the sound of slow water", "Blue light swims across the walls", "It opens: a singing spring full of lotus seeds" };

    private static void Sound() { if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(); }

    // ---------------- the world ----------------

    private void Clear()
    {
        CancelInvoke(nameof(Build));
        if (FarmTruck.Instance != null) FarmTruck.Instance.gameObject.SetActive(true);
        if (Tractor.Instance != null) Tractor.Instance.gameObject.SetActive(true);
        if (root != null) Destroy(root);
        if (room != null) Destroy(room);
        root = plot = room = orb = walls = counter = null; sand = tiles = null; builtStep = -1;
        Array.Clear(plants, 0, plants.Length); Array.Clear(beds, 0, beds.Length); Array.Clear(finds, 0, 4);
    }

    private static GameObject Box(Transform at, Vector3 pos, Vector3 size, Color c, string name) => global::Build.Part(PrimitiveType.Cube, at, pos, size, global::Build.Mat(c, 0.1f), name);
    private static GameObject Prop(string model, Transform at, Vector3 pos)
    {
        var go = MazraaModels.Spawn("Props/" + model, at);
        if (go == null) go = Box(at, Vector3.zero, Vector3.one * 0.6f, new Color(0.5f, 0.35f, 0.2f), model);
        go.transform.position = global::Build.OnGround(pos);
        return go;
    }
    private GameObject Spot(string name, Vector3 at, Vector3 size, Func<string> prompt, Action use)
    {
        var go = new GameObject(name); go.transform.SetParent(root.transform, false);
        go.transform.position = global::Build.OnGround(at); go.transform.rotation = Quaternion.LookRotation(fwd);
        CozyFx.MakeInteractable(go, new Vector3(0, size.y * 0.5f, 0), size, prompt, use);
        return go;
    }
    private static string E(string key) => Loc.Display("[E] " + Loc.Raw(key));

    public void Build()
    {
        if (root != null || Core == null) return;
        var stand = RoadsideStand.Instance != null ? RoadsideStand.Instance.Stand : null;
        if (stand == null) { Invoke(nameof(Build), 1f); return; }
        root = new GameObject("Grow farm");
        home = stand.transform.position;
        fwd = Vector3.ProjectOnPlane(CozyFx.FarmStart - home, Vector3.up); fwd = fwd.sqrMagnitude < 1f ? Vector3.forward : fwd.normalized;
        side = Vector3.Cross(Vector3.up, fwd);
        counter = Spot("Farm counter", home - side * 3.2f, new Vector3(1.8f, 1.4f, 1f), () => E("Your farm counter"), () => { page = 0; Menu(); });
        Prop("ShopShelf", counter.transform, counter.transform.position);
        pitTop = home + fwd * 7f - side * 8f;
        var pit = Spot("Dig patch", pitTop, new Vector3(2.4f, 0.8f, 2.4f), () => E(Core.PitOpen ? "Climb down and dig" : "Dig patch, not yet"), () => { if (Core.PitOpen) Down(); });
        Box(pit.transform, new Vector3(0, 0.03f, 0), new Vector3(2.4f, 0.06f, 2.4f), new Color(0.3f, 0.2f, 0.12f), "Pit");
        for (int i = 0; i < 4; i++) Box(pit.transform, Quaternion.Euler(0, i * 90f, 0) * new Vector3(0, 0.15f, 1.3f), i % 2 == 0 ? new Vector3(2.7f, 0.3f, 0.15f) : new Vector3(0.15f, 0.3f, 2.7f), new Color(0.6f, 0.55f, 0.45f), "Kerb");
        var chest = Spot("Chest spot", home + side * 2.4f + fwd, new Vector3(0.9f, 0.8f, 0.7f), () => Core.ChestWaiting < 0 ? "" : E("Open the chest"), () => Do("chest"));
        var wood = LookLibrary.Tinted(LookMat.Wood, new Color(0.62f, 0.42f, 0.25f));
        bands.Clear();
        lid = new GameObject("Lid").transform; lid.SetParent(chest.transform, false); lid.localPosition = new Vector3(0, 0.42f, -0.28f);
        for (int i = 0; i < 3; i++) global::Build.Part(PrimitiveType.Cube, chest.transform, new Vector3(0, 0.07f + i * 0.13f, 0), new Vector3(0.8f, 0.122f, 0.56f), wood, "Plank");
        for (int i = 0; i < 4; i++) global::Build.Part(PrimitiveType.Cube, lid, new Vector3(0, 0.04f + (i == 1 || i == 2 ? 0.05f : 0f), 0.07f + i * 0.14f), new Vector3(0.8f, 0.07f, 0.138f), wood, "Lid plank");
        foreach (float x in new[] { -0.29f, 0.29f })
        {
            bands.Add(Box(chest.transform, new Vector3(x, 0.2f, 0), new Vector3(0.07f, 0.41f, 0.59f), Color.grey, "Band").GetComponent<Renderer>());
            bands.Add(Box(lid, new Vector3(x, 0.115f, 0.28f), new Vector3(0.07f, 0.03f, 0.56f), Color.grey, "Lid band").GetComponent<Renderer>());
        }
        bands.Add(Box(chest.transform, new Vector3(0, 0.34f, 0.29f), new Vector3(0.12f, 0.14f, 0.03f), Color.grey, "Latch").GetComponent<Renderer>());
        chestRoot = chest;
        if (Core.small) BuildSmall();
        builtStep = -1; Show();
    }
    private readonly List<Renderer> bands = new List<Renderer>(); private GameObject chestRoot; private Transform lid;

    private void BuildSmall()
    {
        for (int b = 0; b < GrowCore.MaxBeds; b++)
        {
            int at = b;
            var go = Spot("Home bed " + b, home + fwd * (4f + b * 2.2f) + side * 0.5f, new Vector3(3.8f, 0.7f, 1.2f), () => BedPrompt(), () => Do("work", at));
            Surface(go.transform, "Soil", LookMat.Tilled, new Color(0.42f, 0.28f, 0.16f), FarmFieldObject.Furrows(1.3f, 3.9f, 0.3f)).transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            beds[b] = go;
        }
        plotAt = home + fwd * 8f + side * 8f;
        plot = new GameObject("Buried plot"); plot.transform.SetParent(root.transform, false);
        plot.transform.position = global::Build.OnGround(plotAt); plot.transform.rotation = Quaternion.LookRotation(fwd);
        Box(plot.transform, new Vector3(0, 0.01f, 0), new Vector3(8.6f, 0.02f, 8.6f), new Color(0.33f, 0.24f, 0.15f), "Clean ground");
        sand = new GameObject[GrowCore.Land * GrowCore.Land];
        drift = Surface(plot.transform, "Drifts", Najd ? LookMat.Sand : LookMat.Soil, Najd ? new Color(0.86f, 0.68f, 0.42f) : new Color(0.38f, 0.36f, 0.22f), null);
        drifted = -1;
        for (int y = 0; y < GrowCore.Land; y++)
            for (int x = 0; x < GrowCore.Land; x++)
            {
                int cx = x, cy = y;
                var cell = new GameObject("Sand"); cell.transform.SetParent(plot.transform, false);
                cell.transform.localPosition = new Vector3((x - 5.5f) * 0.7f, 0f, (y - 5.5f) * 0.7f);
                CozyFx.MakeInteractable(cell, new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.3f, 0.7f), () => Loc.Display("[E] " + Loc.Raw("Sweep") + " " + Mathf.RoundToInt(Core.Cleared * 100) + "%  " + Core.sacks + "/" + Core.SackSize), () => Do("sweep", cx, cy));
                sand[y * GrowCore.Land + x] = cell;
            }
    }

    private static GameObject Surface(Transform at, string name, LookMat look, Color fallback, Mesh mesh)
    {
        var go = new GameObject(name); go.transform.SetParent(at, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = LookLibrary.IsTextured(look) ? LookLibrary.Get(look) : global::Build.Mat(fallback, 0.1f);
        if (mesh != null) LookLibrary.PlanarUV(mesh, Vector3.zero, LookLibrary.TileSize(look));
        return go;
    }

    private GameObject drift; private int drifted = -1;
    /// <summary>The sand as one surface: heights follow the cells, smoothed, with wind ripples; swept ground shows through.</summary>
    private void Drifts()
    {
        int sum = 0; foreach (var v in Core.land) sum = sum * 31 + v;
        if (drift == null || sum == drifted) return;
        drifted = sum;
        const int n = GrowCore.Land * 3;
        var verts = new Vector3[(n + 1) * (n + 1)]; var tris = new int[n * n * 6];
        for (int j = 0, i = 0; j <= n; j++)
            for (int k = 0; k <= n; k++, i++)
            {
                float u = k / 3f - 0.5f, w = j / 3f - 0.5f; int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(w); float fx = u - x0, fy = w - y0;
                float h = Mathf.Lerp(Mathf.Lerp(Sand(x0, y0), Sand(x0 + 1, y0), fx), Mathf.Lerp(Sand(x0, y0 + 1), Sand(x0 + 1, y0 + 1), fx), fy);
                float x = (k / (float)n - 0.5f) * 8.4f, z = (j / (float)n - 0.5f) * 8.4f;
                float rough = Mathf.PerlinNoise(x * 1.9f + 5f, z * 1.9f) * 0.12f + Mathf.PerlinNoise(x * 6f, z * 6f) * 0.03f;
                verts[i] = new Vector3(x, h < 0.05f ? -0.02f : h * 0.17f + rough * Mathf.Min(1f, h), z);
            }
        for (int j = 0, i = 0; j < n; j++)
            for (int k = 0; k < n; k++)
            {
                int a = j * (n + 1) + k, b = a + n + 1;
                tris[i++] = a; tris[i++] = b; tris[i++] = a + 1; tris[i++] = a + 1; tris[i++] = b; tris[i++] = b + 1;
            }
        var mf = drift.GetComponent<MeshFilter>();
        if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
        var m = new Mesh { name = "Drifts" }; m.vertices = verts; m.uv = new Vector2[verts.Length]; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
        LookLibrary.PlanarUV(m, Vector3.zero, LookLibrary.TileSize(Najd ? LookMat.Sand : LookMat.Soil)); m.RecalculateTangents();
        mf.sharedMesh = m;
    }
    private float Sand(int x, int y) => x < 0 || y < 0 || x >= GrowCore.Land || y >= GrowCore.Land ? 0f : Core.land[y * GrowCore.Land + x];

    private string BedPrompt()
    {
        var c = Core;
        string k = c.Count(2) > 0 && c.basket < c.BasketSize ? "Pick" : c.Count(0) > 0 ? "Sow" : c.Count(1) > 0 ? "Water" : "Growing";
        int s = c.NextSeed();
        string extra = k == "Sow" && s >= 0 ? " " + Loc.Raw(GrowCore.Seeds[s].name) + "  " + Loc.Raw("Rare or better") + " " + Mathf.RoundToInt(RareOdds(c.Points(s, true)) * 100) + "%" : "  " + Loc.Raw("Basket") + " " + c.basket + "/" + c.BasketSize;
        return Loc.Display("[E] " + Loc.Raw(k) + extra);
    }
    private static float RareOdds(int p) { var o = ComeBackRules.RankOdds(p); return o[2] + o[3] + o[4]; }

    private static readonly Color[] RankColors = { new Color(0.35f, 0.65f, 0.2f), new Color(0.3f, 0.9f, 0.5f), new Color(0.25f, 0.55f, 1f), new Color(1f, 0.78f, 0.1f), new Color(0.9f, 0.3f, 1f) };
    private static readonly Color[] ChestColors = { new Color(0.45f, 0.28f, 0.14f), new Color(0.75f, 0.42f, 0.22f), new Color(0.78f, 0.8f, 0.85f), new Color(1f, 0.75f, 0.2f) };

    private void Show()
    {
        if (root == null) return;
        var c = Core;
        if (c.small && beds[0] == null) BuildSmall();   // a guest learns it from the host's state
        int t = c.ChestWaiting;
        if (chestRoot != null) { chestRoot.SetActive(t >= 0 || opening); if (t >= 0) foreach (var b in bands) b.sharedMaterial = LookLibrary.Tinted(LookMat.Metal, ChestColors[t]); }
        ShowPit();
        if (!c.small) return;
        for (int b = 0; b < GrowCore.MaxBeds; b++) beds[b].SetActive(b < c.Beds);
        for (int i = 0; i < plants.Length; i++)
        {
            int stage = c.seed[i] == 0 ? 0 : 1 + Mathf.Min(3, (int)(3f * c.grown[i] / GrowCore.Seeds[c.seed[i] - 1].grow));
            int want = stage == 0 ? 0 : c.seed[i] * 100 + stage * 10 + (stage == 4 ? c.rank[i] : 0);
            if (want == looks[i] && (want == 0) == (plants[i] == null)) continue;
            looks[i] = want; if (plants[i] != null) Destroy(plants[i]); plants[i] = null;
            if (want == 0) continue;
            var bed = beds[i / GrowCore.Plants].transform;
            var go = new GameObject("Plant"); go.transform.SetParent(bed, false);
            go.transform.localPosition = new Vector3((i % GrowCore.Plants - 2.5f) * 0.6f, 0.16f, 0f);
            var model = MazraaModels.Spawn("BedCrops/" + GrowCore.Seeds[c.seed[i] - 1].model + "_" + stage, go.transform);
            if (model == null) Box(go.transform, new Vector3(0, 0.08f * stage, 0), new Vector3(0.3f, 0.16f * stage, 0.3f), RankColors[0], "Leaf");
            if (stage == 4 && c.rank[i] > 0)
            {
                int r = c.rank[i];
                go.transform.localScale = Vector3.one * (1f + 0.15f * r);
                CozyFx.Tint(go, RankColors[r], 0.05f * r);
                if (r >= 2)
                    for (int k = 0; k < r + 1; k++)
                        global::Build.Part(PrimitiveType.Sphere, go.transform, new Vector3(Mathf.Sin(k * 2.4f) * 0.18f, 0.18f + 0.09f * k, Mathf.Cos(k * 2.4f) * 0.18f), Vector3.one * 0.018f, global::Build.Mat(RankColors[r], 0.8f, 0f, RankColors[r]), "Sparkle");
            }
            plants[i] = go;
        }
        for (int i = 0; i < sand.Length; i++)
        {
            if (sand[i].activeSelf != c.land[i] > 0) sand[i].SetActive(c.land[i] > 0);
        }
        Drifts();
        for (int i = 0; i < c.landSeen && i < 4; i++)
        {
            if (finds[i] != null) continue;
            Vector3 p = plot.transform.TransformPoint(new Vector3(i % 2 == 0 ? -3f : 3f, 0, i < 2 ? -3f : 3f));
            if (i == 1) finds[i] = Prop("WaterJar", plot.transform, p);
            else if (i == 2) finds[i] = Prop("Cart", plot.transform, p);
            else
            {
                finds[i] = new GameObject("Find"); finds[i].transform.SetParent(plot.transform, false); finds[i].transform.position = global::Build.OnGround(p);
                for (int k = 0; k < 9; k++) Box(finds[i].transform, new Vector3((k % 3 - 1) * 0.5f, 0.04f, (k / 3 - 1) * 0.5f), new Vector3(0.45f, 0.05f, 0.45f), i == 0 || k % 2 == 0 ? new Color(0.62f, 0.6f, 0.55f) : new Color(0.15f, 0.4f, 0.55f), "Tile");
            }
        }
        Vehicles();
        if (builtStep != c.step) Dress();
    }

    // bought things stand on the farm
    private static readonly string[][] Things = { new[] { "can", "WaterJar" }, new[] { "hoe", "ToolRack" }, new[] { "basket", "Crates" }, new[] { "broom", "Sheaf" }, new[] { "hose", "WaterTank" }, new[] { "shop", "Stall" },
        new[] { "barrow", "Sacks" }, new[] { "drip", "Valve" }, new[] { "cart", "Cart" }, new[] { "sweeper", "Drum" }, new[] { "licence2", "Bench" }, new[] { "licence3", "Lantern" }, new[] { "licence4", "Bell" } };
    private GameObject things;
    private void Dress()
    {
        builtStep = Core.step;
        if (things != null) Destroy(things);
        things = new GameObject("Bought"); things.transform.SetParent(root.transform, false);
        for (int i = 0; i < Things.Length; i++)
            if (Core.Has(Things[i][0])) Prop(Things[i][1], things.transform, Things[i][0] == "shop" ? home - side * 6f : home + fwd * (1.5f + (i % 7) * 1.4f) - side * (3.5f + i / 7 * 1.4f));
    }

    private void Vehicles()
    {
        var c = Core; if (NetSession.IsOnline) return;
        bool truck = !c.Climbing || c.Has("pickup"), tractor = !c.Climbing || c.Has("tractor");
        if (FarmTruck.Instance != null && Vehicle.Current != FarmTruck.Instance) FarmTruck.Instance.gameObject.SetActive(truck);
        if (Tractor.Instance != null && Vehicle.Current != Tractor.Instance) Tractor.Instance.gameObject.SetActive(tractor);
    }

    // ---------------- the pit ----------------

    public bool Below => room != null && CozyFx.Player != null && CozyFx.Player.position.y > pitTop.y + PitHeight * 0.5f;

    public void Down()
    {
        if (room == null) BuildRoom();
        Warp(room.transform.position + new Vector3(0f, 0.2f, -1.4f));
        if (CozyFx.Player != null) CozyFx.Player.rotation = Quaternion.identity;   // facing the digging, not a wall
    }
    public void Up() { Warp(global::Build.OnGround(pitTop + fwd * 2f, 0.2f)); if (Core.lift) Do("sell"); }
    private static void Warp(Vector3 to)
    {
        var p = CozyFx.Player; if (p == null) return;
        var cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        p.position = to;
        if (cc != null) cc.enabled = true;
    }

    private void BuildRoom()
    {
        room = new GameObject("Pit room"); room.transform.position = new Vector3(pitTop.x, pitTop.y + PitHeight, pitTop.z);
        var floor = Box(room.transform, new Vector3(0, -0.3f, 0), new Vector3(4.4f, 0.4f, 4.4f), new Color(0.25f, 0.17f, 0.1f), "Floor");
        floor.AddComponent<BoxCollider>();
        walls = null; layered = -1;
        tiles = new GameObject[GrowCore.Pit * GrowCore.Pit];
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i] = new GameObject("Earth"); tiles[i].transform.SetParent(room.transform, false);
            tiles[i].transform.localPosition = new Vector3((i % 3 - 1) * 1.1f, -0.1f, (i / 3 - 1) * 1.1f + 0.4f);
            CozyFx.MakeInteractable(tiles[i], new Vector3(0, 0.15f, 0), new Vector3(1f, 0.3f, 1f), () => Loc.Display("[E] " + Loc.Raw("Dig") + " " + Core.depth + " m  " + Core.Bag + "/" + Core.BagSize), () => Do("dig"));
            Box(tiles[i].transform, new Vector3(0, 0.1f, 0), new Vector3(1f, 0.2f, 1f), i % 2 == 0 ? new Color(0.55f, 0.38f, 0.22f) : new Color(0.5f, 0.34f, 0.2f), "Lump");
        }
        var ladder = new GameObject("Ladder"); ladder.transform.SetParent(room.transform, false); ladder.transform.localPosition = new Vector3(0, 0, -2f);
        CozyFx.MakeInteractable(ladder, new Vector3(0, 1f, 0), new Vector3(1f, 2f, 0.3f), () => E("Climb out"), Up);
        for (int i = 0; i < 7; i++) Box(ladder.transform, new Vector3(0, 0.25f + i * 0.35f, 0), new Vector3(0.7f, 0.07f, 0.07f), new Color(0.6f, 0.45f, 0.25f), "Rung");
        var tools = new GameObject("Pit tools"); tools.transform.SetParent(room.transform, false); tools.transform.localPosition = new Vector3(1.8f, 0, -1.8f);
        CozyFx.MakeInteractable(tools, new Vector3(0, 0.5f, 0), new Vector3(0.6f, 1f, 0.6f), () => E("Digging tools"), PitMenu);
        Box(tools.transform, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.6f, 0.5f), new Color(0.35f, 0.35f, 0.4f), "Toolbox");
        var light = new GameObject("Light").AddComponent<Light>(); light.transform.SetParent(room.transform, false); light.transform.localPosition = new Vector3(0, 2.4f, 0);
        light.type = LightType.Point; light.range = 6f; light.intensity = 1f; light.color = new Color(1f, 0.85f, 0.6f);
    }

    private int layered = -1;
    private static readonly LookMat[] Strata = { LookMat.Soil, LookMat.Sand, LookMat.Gravel, LookMat.Soil, LookMat.Rock };
    private static readonly Color[] StrataTint = { new Color(0.5f, 0.36f, 0.24f), new Color(0.75f, 0.58f, 0.38f), new Color(0.55f, 0.48f, 0.4f), new Color(0.32f, 0.22f, 0.16f), new Color(0.45f, 0.42f, 0.4f) };
    /// <summary>The walls in bands of earth, with stones, roots and old things showing; deeper pits have more of them.</summary>
    private void Layers()
    {
        int high = Mathf.Min(9, 4 + Core.depth / 2);
        if (room == null || high * 100 + Core.depth == layered) return;
        layered = high * 100 + Core.depth;
        if (walls != null) Destroy(walls);
        walls = new GameObject("Walls"); walls.transform.SetParent(room.transform, false);
        var rnd = new System.Random(Core.depth + 3); var stone = LookLibrary.Tinted(LookMat.Rock, new Color(0.65f, 0.6f, 0.55f)); var root = LookLibrary.Tinted(LookMat.Bark, new Color(0.55f, 0.4f, 0.25f));
        for (int side4 = 0; side4 < 4; side4++)
        {
            var face = new GameObject("Face").transform; face.SetParent(walls.transform, false); face.localRotation = Quaternion.Euler(0, side4 * 90f, 0);
            for (int row = 0; row < high; row++)
            {
                int kind = ((Core.depth + high - 1 - row) / 2) % Strata.Length;
                global::Build.Part(PrimitiveType.Cube, face, new Vector3(0, row + 0.5f, 2.35f), new Vector3(4.8f, 1.04f, 0.3f), LookLibrary.Tinted(Strata[kind], StrataTint[kind]), "Layer").AddComponent<BoxCollider>();
                for (int k = 0; k < 4; k++)
                {
                    var at = new Vector3((float)rnd.NextDouble() * 4f - 2f, row + (float)rnd.NextDouble(), 2.18f);
                    global::Build.Part(PrimitiveType.Sphere, face, at, new Vector3(0.12f + 0.2f * (float)rnd.NextDouble(), 0.1f + 0.1f * (float)rnd.NextDouble(), 0.14f), stone, "Stone");
                }
                if (row % 2 == 1) global::Build.Part(PrimitiveType.Cylinder, face, new Vector3((float)rnd.NextDouble() * 3f - 1.5f, row + 0.5f, 2.18f), new Vector3(0.05f, 0.45f, 0.05f), root, "Root", new Vector3(0, 0, 35f + rnd.Next(100)));
                if (row == 1 + side4 % 2) global::Build.Part(PrimitiveType.Sphere, face, new Vector3(0.9f - side4 * 0.5f, row + 0.3f, 2.17f), side4 % 2 == 0 ? new Vector3(0.22f, 0.3f, 0.18f) : new Vector3(0.14f, 0.14f, 0.03f), global::Build.Mat(side4 % 2 == 0 ? new Color(0.72f, 0.36f, 0.2f) : new Color(0.85f, 0.68f, 0.25f), 0.5f, side4 % 2 == 0 ? 0f : 0.9f), "Find");
            }
        }
    }

    private void ShowPit()
    {
        if (room == null) return;
        var c = Core;
        Layers();
        for (int i = 0; i < tiles.Length; i++) { bool on = !c.AtMystery && c.pit[i] > 0; if (tiles[i].activeSelf != on) tiles[i].SetActive(on); }
        if (c.AtMystery && orb == null)
        {
            orb = global::Build.Part(PrimitiveType.Sphere, room.transform, new Vector3(0, 1.1f, 0.6f), Vector3.one * 2.2f, global::Build.Mat(new Color(0.35f, 0.33f, 0.4f), 0.4f), "Sealed thing");
            CozyFx.MakeInteractable(orb, Vector3.zero, Vector3.one, () => E(Core.opened ? "The wonder is open" : "Work on it gently"), () => { if (!Core.opened) Do("strike"); });
        }
        if (orb != null)
        {
            var glow = Najd ? new Color(0.2f, 1f, 0.4f) : new Color(0.2f, 0.6f, 1f);
            orb.GetComponent<Renderer>().sharedMaterial = global::Build.Mat(new Color(0.35f, 0.33f, 0.4f), 0.4f, 0f, glow * (c.Stage * 0.5f));
        }
    }

    // ---------------- little shows ----------------

    private bool opening;
    private void ChestShow(int tier)
    {
        if (lid != null) { chestRoot.SetActive(true); opening = true; StartCoroutine(Open(tier)); }
    }
    private System.Collections.IEnumerator Open(int tier)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime * 1.4f)
        {
            lid.localEulerAngles = new Vector3(-105f * t, 0f, 0f);
            yield return null;
        }
        Fly(ChestColors[tier], tier >= 2); Sound();
        FarmLife.Card(Loc.Raw(GrowCore.Chests[tier]), "+" + GrowCore.ChestCoins[tier] + " " + Loc.Raw("SAR") + ", " + GrowCore.ChestSeeds[tier] + " " + Loc.Raw("Seeds") + ", " + (tier + 1) + " " + Loc.Raw("Compost"));
        yield return new WaitForSeconds(0.8f);
        lid.localEulerAngles = Vector3.zero; opening = false;
    }

    private void Fly(Color color, bool rare)
    {
        var p = CozyFx.Player; if (p == null) return;
        var go = Box(null, p.position + p.forward * 1.6f + Vector3.up * 0.3f, Vector3.one * (rare ? 0.22f : 0.12f), color, "Drop");
        if (rare) { var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.range = 1.5f; l.intensity = 0.4f; }
        StartCoroutine(FlyTo(go.transform, p));
    }
    private System.Collections.IEnumerator FlyTo(Transform t, Transform to)
    {
        var from = t.position;
        for (float k = 0f; k < 1f; k += Time.deltaTime * 1.3f)
        {
            if (t == null) yield break;
            t.position = Vector3.Lerp(from, to.position + Vector3.up, k * k) + Vector3.up * Mathf.Sin(k * 3.14f);
            t.localEulerAngles = new Vector3(0f, k * 420f, 0f);
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    private System.Collections.IEnumerator Pass()
    {
        if (beds[0] == null) yield break;
        var t = new GameObject("Tractor pass").transform; t.SetParent(root.transform, false);
        Box(t, new Vector3(0, 0.8f, 0), new Vector3(1.1f, 0.6f, 1.8f), new Color(0.75f, 0.15f, 0.1f), "Body");
        Box(t, new Vector3(0, 1.45f, -0.4f), new Vector3(1f, 0.7f, 0.8f), new Color(0.15f, 0.15f, 0.18f), "Cab");
        for (int i = 0; i < 4; i++) Box(t, new Vector3(i % 2 == 0 ? -0.7f : 0.7f, i < 2 ? 0.55f : 0.35f, i < 2 ? -0.6f : 0.6f), new Vector3(0.25f, i < 2 ? 1.1f : 0.7f, i < 2 ? 1.1f : 0.7f), new Color(0.07f, 0.07f, 0.07f), "Wheel");
        t.rotation = Quaternion.LookRotation(fwd);
        for (float k = 0f; k < 1f; k += Time.deltaTime * 0.35f) { t.position = global::Build.OnGround(Vector3.Lerp(home + fwd * 2f - side * 2.2f, home + fwd * 12f - side * 2.2f, k)); yield return null; }
        Destroy(t.gameObject);
    }

    private void Customer(int paid)
    {
        if (counter == null || !Near(counter, 40f)) return;
        var at = global::Build.OnGround(counter.transform.position + fwd * 1.4f + side * UnityEngine.Random.Range(-1f, 1f));
        var actor = Actor.Spawn(UnityEngine.Random.value < 0.5f ? "Characters/character-female-b" : "Characters/character-male-c", 1.55f, true, ActorMode.Wander, at);
        if (actor == null) return;
        actor.radius = 0.4f; actor.speed = 0.5f;
        CozyFx.DataLabel(actor.transform, new Vector3(0, 2.1f, 0), () => paid > 0 ? "+" + paid : Loc.Display(Loc.Raw("Too dear today")), 2f, paid > 0 ? new Color(0.6f, 1f, 0.5f) : new Color(1f, 0.6f, 0.4f));
        if (paid > 0) Sound();
        Destroy(actor.gameObject, 5f);
    }
}
