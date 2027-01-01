using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Free building in the world: owns the BuildSite (rules), the BuildView (joined meshes), doors, lamps and useful
/// furniture, the save (mazraa.build.&lt;map&gt;), the land rule and the camp spots.
/// Other systems: StationNear(kind, pos, radius) for crafting, BuildComfort.Home for how good the home is.
/// </summary>
[MazraaSystem(66)]
public class Buildings : MonoBehaviour
{
    public static Buildings Instance { get; private set; }

    public BuildSite Site { get; private set; }
    public BuildView View { get; private set; }

    private Transform root;
    private readonly Dictionary<int, GameObject> live = new Dictionary<int, GameObject>();   // doors, beds, wells...: parts you can use
    private readonly HashSet<string> camps = new HashSet<string>();
    private readonly List<GameObject> campSigns = new List<GameObject>();
    private readonly Dictionary<string, Vector3> campAt = new Dictionary<string, Vector3>();
    private readonly List<Light> lamps = new List<Light>();
    private readonly List<BuildPiece> lit = new List<BuildPiece>();
    private string region;
    private int savedVersion, comfortVersion = -1;
    private float saveTimer, slowTimer;
    private bool loading, wasClient, slept;
    public const int MaxLamps = 6;
    public const float MarketFree = 15f;

    public static string Key(string region) => "mazraa.build." + region;
    public static string CampKey(string region) => "mazraa.build.camps." + region;

    private void Awake()
    {
        Instance = this;
        root = new GameObject("Buildings").transform;
        root.SetParent(transform, false);
        Site = new BuildSite { Ground = GroundSnap.GroundY, OwnLand = IsOwnLand, Obstacle = Obstacle };
        View = new BuildView(Site, root);
        Site.Changed += OnChanged;
        BuildComfort.ResetStatics();
    }

    private void OnEnable()
    {
        GameEvents.NewGameStarted += OnNewGame; GameEvents.RegionChanged += OnRegion; OpenWorld.Built += OnWorldBuilt;
        WorldClock.DayStarted += OnDay; WorldClock.TimeSkipped += OnSkipped;
    }
    private void OnDisable()
    {
        GameEvents.NewGameStarted -= OnNewGame; GameEvents.RegionChanged -= OnRegion; OpenWorld.Built -= OnWorldBuilt;
        WorldClock.DayStarted -= OnDay; WorldClock.TimeSkipped -= OnSkipped;
    }
    private void Start() => Load();
    private void OnDestroy() { SaveNow(); View.Clear(); if (Instance == this) Instance = null; }
    private void OnApplicationQuit() => SaveNow();
    private void OnApplicationPause(bool paused) { if (paused) SaveNow(); }

    // ------------------------------------------------------------------ save

    public void Load()
    {
        loading = true;
        region = Regions.CurrentId;
        Site.Clear();
        string text = SaveData.GetString(Key(region), "");
        var l = BuildCodec.Decode(text);
        if (l == null)
        {   // keep what could not be read: never overwrite it with an empty farm
            Debug.LogWarning("[Building] The saved buildings could not be read; kept as " + Key(region) + ".bad");
            SaveData.SetString(Key(region) + ".bad", text);
        }
        else foreach (var p in l) Site.Put(p);
        Site.Resolve(null);
        camps.Clear();
        foreach (var c in SaveData.GetString(CampKey(region), "").Split(',')) if (c.Length > 0) camps.Add(c);
        loading = false;
        savedVersion = Site.Version;
        comfortVersion = -1;
        while (View.Rebuild(4) > 0) { }   // behind the loading screen
    }

    public void SaveNow()
    {
        if (Site == null || region == null || NetSession.IsClient || savedVersion == Site.Version) return;
        savedVersion = Site.Version;
        SaveData.SetString(Key(region), BuildCodec.Encode(Site.Ordered()));
        SaveData.Save();
    }

    private void OnNewGame()
    {
        Site.Clear(); camps.Clear();
        foreach (var r in Regions.All) { SaveData.DeleteKey(Key(r.id)); SaveData.DeleteKey(CampKey(r.id)); SaveData.DeleteKey(Key(r.id) + ".bad"); }
        savedVersion = Site.Version;
        BuildComfort.ResetStatics();
        PlaceCampSigns();
    }
    private void OnRegion(string id) { if (id == region) return; SaveNow(); Load(); }

    /// <summary>Visiting a friend: their buildings replace mine (the section fills them in).</summary>
    public void EnterVisit()
    {
        if (wasClient || !NetSession.IsClient) return;
        wasClient = true;
        loading = true; Site.Clear(); camps.Clear(); loading = false;
        PlaceCampSigns();
    }
    /// <summary>Back home: mine return from the save.</summary>
    public void LeaveVisit() { if (!wasClient) return; wasClient = false; Load(); PlaceCampSigns(); }

    // ------------------------------------------------------------------ frame

    private void OnChanged(BuildPiece p, bool? added)
    {
        View.Changed(p, added);
        if (p.def.use.Length > 0 || p.def.light > 0f) { Unhook(p); if (added != false) Hook(p); }
        if (!loading) BuildNet.Note(p, added);
    }

    private void Update()
    {
        if (NetSession.IsClient && !wasClient) EnterVisit();
        else if (!NetSession.IsClient && wasClient) LeaveVisit();
        BuildNet.Flush();
        View.Rebuild(1);
        BuildComfort.Tick(Time.deltaTime);
        FireRest(Time.deltaTime);
        float dt = Time.unscaledDeltaTime;
        saveTimer -= dt; slowTimer -= dt;
        if (saveTimer <= 0f) { saveTimer = 1f; SaveNow(); }
        if (slowTimer > 0f) return;
        slowTimer = 0.5f;
        var cam = Camera.main;
        if (cam != null) { View.Cull(cam.transform.position); Lamps(cam.transform.position); }
        if (comfortVersion != Site.Version) { comfortVersion = Site.Version; BuildComfort.Update(Site); }
    }

    private void OnSkipped(float seconds) => slept = seconds > 1f;
    private void OnDay(int day)
    {
        var pl = CozyFx.Player;
        bool home = slept && BuildComfort.Home.score >= 20 && pl != null && (pl.position - BuildComfort.Home.at).sqrMagnitude < 60f * 60f;
        if (home)
        {
            BuildComfort.Rest(BuildComfort.Home.score);
            GameEvents.RaiseCustom("sleepHome", 1f);
            if (PlayerLife.Instance != null && PlayerLife.Instance.Model != null) PlayerLife.Instance.Model.Drink();
            BuildText.Say(Loc.Raw("You slept well at home") + " · " + Loc.Raw(BuildComfort.Home.Level) + " " + BuildComfort.Home.score);
        }
        slept = false;
        if (NetSession.IsClient) return;
        var c = WorldClock.Instance;
        Site.Weather(c != null && c.Weather == Weather.Rain ? 1.6f : 1f);
    }

    // ------------------------------------------------------------------ lamps: a few real lights at the lamps nearest to the camera

    private void Lamps(Vector3 eye)
    {
        var c = WorldClock.Instance;
        float night = c != null ? Mathf.Clamp01(0.5f - c.SunHeight * 3f) : 0f;
        BuildMaterials.SetGlow(night);
        lit.Clear();
        if (night > 0.05f)
            foreach (var kv in live)
            {
                if (!Site.Pieces.TryGetValue(kv.Key, out var p) || p.def.light <= 0f || (p.pos - eye).sqrMagnitude > 45f * 45f) continue;
                int at = lit.Count; while (at > 0 && (lit[at - 1].pos - eye).sqrMagnitude > (p.pos - eye).sqrMagnitude) at--;
                lit.Insert(at, p);
                if (lit.Count > MaxLamps) lit.RemoveAt(MaxLamps);
            }
        for (int i = 0; i < Mathf.Max(lit.Count, lamps.Count); i++)
        {
            if (i >= lamps.Count)
            {
                var l = new GameObject("Building lamp").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.type = LightType.Point; l.range = 9f; l.color = new Color(1f, 0.74f, 0.42f); l.shadows = LightShadows.None;
                lamps.Add(l);
            }
            bool on = i < lit.Count;
            if (lamps[i].gameObject.activeSelf != on) lamps[i].gameObject.SetActive(on);
            if (!on) continue;
            var q = lit[i];
            lamps[i].transform.position = q.World(new Vector3(0f, q.def.light, q.def.type == PartClass.WallProp ? 0.35f : 0.1f));
            Rp.LegacyLight(lamps[i], (q.def.tag == "fire" ? 0.9f : 1.3f) * night);
        }
    }

    // ------------------------------------------------------------------ parts you can use

    private void Unhook(BuildPiece p) { if (live.TryGetValue(p.uid, out var g)) { if (g != null) Destroy(g); live.Remove(p.uid); } }

    private void Hook(BuildPiece p)
    {
        int uid = p.uid;
        var go = new GameObject("Build_" + uid);   // the same name on every machine (NET.md)
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(p.pos, p.Rot);
        live[uid] = go;
        if (p.def.station == "hearth") FxSource.Add(go.transform, FxSourceKind.CampFire, new Vector3(0f, 0.22f, -0.03f), 0.42f);
        else if (p.def.station == "oven") FxSource.Add(go.transform, FxSourceKind.OvenSmoke, new Vector3(0f, 1.4f, 0f));
        if (p.def.use == "door")
        {
            var leaf = BuildView.Object3D(BuildModels.Leaf(p.def, p.kit, p.tier), go.transform, "Door");
            float hw = BuildModels.DoorHalf - 0.08f;
            leaf.transform.localPosition = new Vector3(-hw, 0.03f, 0f);
            leaf.transform.localRotation = Quaternion.Euler(0f, p.open ? 100f : 0f, 0f);
            var prop = CozyFx.MakeInteractable(leaf, new Vector3(hw, 1f, 0f), new Vector3(hw * 2f, 2.05f, 0.08f), () => Loc.T(p.open ? "[E] Close the door" : "[E] Open the door"), () => BuildNet.Do("door", uid.ToString()));
            prop.available = NotBuilding;
            return;
        }
        if (p.def.use == "gate")
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var leaf = BuildView.Object3D(BuildModels.Leaf(p.def, p.kit, p.tier), go.transform, "Gate leaf");
                leaf.transform.localPosition = new Vector3(s * 1.16f, 0f, 0f);
                leaf.transform.localRotation = Quaternion.Euler(0f, (s < 0 ? 0f : 180f) + (p.open ? (s < 0 ? 95f : -95f) : 0f), 0f);
                var prop = CozyFx.MakeInteractable(leaf, new Vector3(0.58f, 0.7f, 0f), new Vector3(1.15f, 1.3f, 0.1f), () => Loc.T(p.open ? "[E] Close the gate" : "[E] Open the gate"), () => BuildNet.Do("door", uid.ToString()));
                prop.available = NotBuilding;
            }
            return;
        }
        if (p.def.use.Length == 0) return;   // a lamp: only a place for the light
        bool sleep = p.def.use == "sleep";
        var u = CozyFx.MakeInteractable(go, new Vector3(0f, p.def.h * 0.5f, 0f), new Vector3(p.def.w + 0.04f, p.def.h + 0.04f, p.def.d + 0.04f), () => Loc.T(sleep ? "[E] Sleep until morning" : p.def.station == "well" || p.def.tag == "water" ? "[E] Drink water" : "[E] Drink coffee"), () => Use(p));
        u.available = NotBuilding;
    }
    private static bool NotBuilding() => !BuildMode.IsOpen;

    private static void Use(BuildPiece p)
    {
        if (p.def.use == "sleep") { if (SleepSystem.Instance != null) SleepSystem.Instance.TrySleep(); return; }
        if (PlayerLife.Instance == null) return;
        PlayerLife.Instance.Model.Drink();
        if (p.def.station == "hearth" && Instance != null)
        {
            seats.Clear(); Instance.Site.Near(p.pos, 5f, seats);
            if (seats.Exists(s => s.def.tag == "seat"))
            {
                Instance.fire = p; Instance.fireTime = RestSeconds;
                BuildText.Say(Loc.Raw("Sit by the fire for a moment to rest"));
                return;
            }
        }
        BuildText.Say(Loc.Raw(p.def.tag == "water" ? "You drink cool water" : "Coffee and dates: you feel fresh"));
        GameEvents.RaiseCustom("useBuilt_" + p.def.id, 1f);
    }

    private static readonly List<BuildPiece> seats = new List<BuildPiece>();
    public const float RestSeconds = 20f;
    private BuildPiece fire; private float fireTime;

    /// <summary>Coffee at your own hearth beside a seat: stay near for 20 seconds and you are rested.</summary>
    private void FireRest(float dt)
    {
        if (fire == null) return;
        var pl = CozyFx.Player;
        if (pl == null || (pl.position - fire.pos).sqrMagnitude > 36f || !Site.Pieces.ContainsKey(fire.uid)) { fire = null; return; }
        fireTime -= dt;
        if (fireTime > 0f) return;
        int comfort = BuildComfort.Evaluate(Site, fire.pos).score;
        BuildComfort.Rest(comfort);
        BuildText.Say(Loc.Raw("Rested: you walk faster") + " (" + Mathf.RoundToInt(BuildComfort.RestedFor(comfort) / 60f) + " " + Loc.Raw("min") + ")");
        GameEvents.RaiseCustom("restFire", 1f);
        fire = null;
    }

    /// <summary>A player-built station ("oven", "well", "workbench", "loom", "hearth") within radius of pos.</summary>
    public static bool StationNear(string kind, Vector3 pos, float radius)
    {
        var b = Instance;
        if (b == null || string.IsNullOrEmpty(kind)) return false;
        stationHits.Clear(); b.Site.Near(pos, radius, stationHits);
        foreach (var p in stationHits) if (p.def.station == kind && Mathf.Abs(p.pos.y - pos.y) < 4f) return true;
        return false;
    }
    private static readonly List<BuildPiece> stationHits = new List<BuildPiece>();

    // ------------------------------------------------------------------ where building is allowed

    /// <summary>Your farm (the home ground without the market yard), land you bought, and camps you claimed.</summary>
    public bool IsOwnLand(Vector3 p)
    {
        var w = OpenWorld.Instance;
        foreach (var c in campAt) if (camps.Contains(c.Key)) { var d = p - c.Value; if (d.x * d.x + d.z * d.z < CampRadius(c.Key) * CampRadius(c.Key)) return true; }
        if (w == null) return true;
        w.CoreRect(out var min, out var max);
        if (p.x > min.x + 3f && p.x < max.x - 3f && p.z > min.z + 3f && p.z < max.z - 3f)
        {
            if (DeliveryZone.Market == null) return true;
            var d = p - DeliveryZone.Market.transform.position;
            return d.x * d.x + d.z * d.z > MarketFree * MarketFree;
        }
        if (w.Layout == null || WorldLand.Instance == null) return false;
        foreach (var l in w.Layout.Parcels)
        {
            var q = Quaternion.Inverse(l.rot) * (p - l.center); var h = l.HalfExtents;
            if (Mathf.Abs(q.x) < h.x + 14f && Mathf.Abs(q.z) < h.y + 14f && WorldLand.Instance.Owned(l)) return true;
        }
        return false;
    }

    private static readonly Collider[] hits = new Collider[24];

    private string Obstacle(BuildPiece p)
    {
        var ff = FarmFields.Instance;
        bool low = p.def.type == PartClass.Foundation || p.grounded;
        if (low && ff != null)
            for (int i = 0; i < 5; i++)
                if (ff.OnField(p.World(new Vector3((i == 4 ? 0f : i < 2 ? -0.5f : 0.5f) * p.def.w, 0f, (i == 4 ? 0f : i % 2 == 0 ? -0.5f : 0.5f) * p.def.d)))) return "Crops grow here - build beside the field";
        if (low && p.def.id != "gate" && OnRoad(p.pos, Mathf.Max(p.def.w, p.def.d) * 0.4f)) return "Keep the road free";
        if (p.def.flat || p.def.type == PartClass.WallProp) return null;
        float y0 = 0.35f, y1 = Mathf.Max(0.6f, p.def.h - 0.05f);   // the lowest bit is left out: kerbs, slopes, litter
        if (p.def.type == PartClass.Slab) { y0 = -0.12f; y1 = 0.1f; }
        if (p.def.type == PartClass.Foundation) y1 = 1.4f;
        int n = Physics.OverlapBoxNonAlloc(p.World(new Vector3(0f, (y0 + y1) * 0.5f, 0f)), new Vector3(p.def.w * 0.5f - 0.08f, (y1 - y0) * 0.5f, p.def.d * 0.5f - 0.04f), hits, p.Rot, ~((1 << 2) | (1 << 8)), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i];
            if (c == null || c is TerrainCollider || c is CharacterController || c.transform.IsChildOf(root)) continue;
            return "Something is in the way";
        }
        return null;
    }

    internal static bool OnRoad(Vector3 p, float r)
    {
        var w = OpenWorld.Instance;
        if (w == null || w.Layout == null) return false;
        foreach (var road in w.Layout.Roads)
        {
            float lim = road.width * 0.5f + r, reach = lim + WorldLayout.RoadStep;
            for (int i = 1; i < road.path.Count; i++)
            {
                Vector3 a = road.path[i - 1], b = road.path[i];
                if (Mathf.Abs(a.x - p.x) > reach + 30f || Mathf.Abs(a.z - p.z) > reach + 30f) continue;
                float dx = b.x - a.x, dz = b.z - a.z, len = dx * dx + dz * dz, t = len < 1e-4f ? 0f : Mathf.Clamp01(((p.x - a.x) * dx + (p.z - a.z) * dz) / len);
                float ex = a.x + dx * t - p.x, ez = a.z + dz * t - p.z;
                if (ex * ex + ez * ez < lim * lim) return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ camps

    private static CampDef Camp(string id) { foreach (var c in BuildData.File.camps) if (c.id == id) return c; return null; }
    private static float CampRadius(string id) { var c = Camp(id); return c != null ? c.radius : 0f; }
    public string CampsOwned() { var l = new List<string>(camps); l.Sort(string.CompareOrdinal); return string.Join(",", l.ToArray()); }
    public void SetCampsOwned(string s)
    {
        if (s == CampsOwned()) return;
        camps.Clear();
        foreach (var c in (s ?? "").Split(',')) if (Camp(c) != null) camps.Add(c);
        PlaceCampSigns();
    }
    public bool CampOwned(string id) => camps.Contains(id);
    /// <summary>Camp spots of this map (id -> centre on the ground).</summary>
    public IReadOnlyDictionary<string, Vector3> CampSpots => campAt;

    /// <summary>Claim a camp spot: null = yours, else an English Loc key.</summary>
    public string ClaimCamp(string id)
    {
        var c = Camp(id);
        if (c == null || !campAt.ContainsKey(id)) return "Not possible here";
        if (camps.Contains(id)) return "This camp is already yours";
        var eco = EconomyManager.Instance;
        if (!BuildWallet.Free)
        {
            if (eco == null || eco.Money < c.price) return "Not enough money";
            using (Ledger.As(Ledger.Purchases)) eco.AddMoney(-c.price);
        }
        camps.Add(id);
        SaveData.SetString(CampKey(region), CampsOwned()); SaveData.Save();
        PlaceCampSigns();
        BuildNet.NoteCamps();
        GameEvents.RaiseCustom("claimCamp", 1f);
        BuildText.Say(Loc.Raw("This camp is yours: build here"));
        return null;
    }

    private void OnWorldBuilt()
    {
        campAt.Clear();
        var w = OpenWorld.Instance;
        if (w != null && w.Layout != null)
            foreach (var c in BuildData.File.camps)
                if (c.region == w.BuiltRegion && FindSpot(w, c, out var at)) campAt[c.id] = at;
        PlaceCampSigns();
    }

    /// <summary>Nearest flat, free ground to the wished point (rings outwards), the same on every machine.</summary>
    private static bool FindSpot(OpenWorld w, CampDef c, out Vector3 best)
    {
        var L = w.Layout; float k = Mathf.Min(1f, (L.Half - 120f) / 1880f);   // smaller test worlds: same picture, closer in
        Vector3 wish = L.Center + new Vector3(c.x * k, 0f, c.z * k); best = wish;
        for (int ring = 0; ring < 14; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : 10); i++)
            {
                float a = i * Mathf.PI * 0.2f + ring * 0.3f; Vector3 p = wish + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * ring * 18f;
                if (L.InCore(p, c.radius + 10f) || !L.InWorld(p, c.radius + 30f) || OnRoad(p, c.radius + 4f)) continue;
                bool free = true;
                foreach (var f in L.Fuels) { float dx = f.pos.x - p.x, dz = f.pos.z - p.z, r = FuelStations.PadRadius + c.radius + 8f; if (dx * dx + dz * dz < r * r) { free = false; break; } }
                foreach (var poi in L.Pois) { float dx = poi.pos.x - p.x, dz = poi.pos.z - p.z, r = poi.radius + c.radius + 8f; if (dx * dx + dz * dz < r * r) { free = false; break; } }
                if (!free) continue;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int j = 0; j < 9; j++) { float b = j * Mathf.PI * 0.25f; float y = w.GroundY(p + (j == 8 ? Vector3.zero : new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * c.radius * 0.7f)); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                if (hi - lo > 4.5f) continue;
                best = w.OnGround(p);
                return true;
            }
        return false;
    }

    private void PlaceCampSigns()
    {
        foreach (var g in campSigns) if (g != null) Destroy(g);
        campSigns.Clear();
        foreach (var kv in campAt)
        {
            var c = Camp(kv.Key); string id = kv.Key; bool mine = camps.Contains(id);
            var go = new GameObject("Camp_" + id);
            go.transform.SetParent(transform, false);
            go.transform.position = kv.Value + (mine ? new Vector3(0f, 0f, -c.radius + 1f) : Vector3.zero);
            go.transform.position = new Vector3(go.transform.position.x, GroundSnap.GroundY(go.transform.position), go.transform.position.z);
            if (OpenWorld.Instance != null && OpenWorld.Instance.Shape != null)
            {   // the board looks to the nearest road
                float best = float.MaxValue, yaw = 0f; Vector3 c0 = go.transform.position;
                for (int k = 0; k < 16; k++) { Vector3 q = c0 + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * 12f; float dist = OpenWorld.Instance.Shape.RoadDistance(q, out _, out _); if (dist < best) { best = dist; yaw = k * 22.5f; } }
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            var m = new PartMesh();
            m.Rod(BMat.PalmTrunk, new Vector3(0, -0.4f, 0), new Vector3(0, 2.3f, 0), 0.08f, 8);
            m.Bevel(BMat.WoodDark, new Vector3(0, 1.25f, 0.1f), new Vector3(1.3f, 0.62f, 0.05f), 0.015f);
            m.Quad(mine ? BMat.Leaf : BMat.ClothRed, new Vector3(0, 2.28f, 0), new Vector3(0.7f, 2.12f, 0.03f), new Vector3(0.7f, 1.98f, 0.03f), new Vector3(0, 1.9f, 0), Vector3.forward);
            m.Quad(mine ? BMat.Leaf : BMat.ClothRed, new Vector3(0, 2.28f, -0.01f), new Vector3(0.7f, 2.12f, 0.02f), new Vector3(0.7f, 1.98f, 0.02f), new Vector3(0, 1.9f, -0.01f), Vector3.back);
            BuildView.Object3D(m, go.transform, "Sign");
            SignBoard.Paint(go.transform, new Vector3(0f, 1.56f, 0.1f), Quaternion.Euler(0f, 180f, 0f), 1.3f, 0.62f, 0.05f, () => Loc.Display(Loc.Pick(c.nameEn, c.nameAr)), null, new Color(1f, 0.92f, 0.75f), false);
            MinimapIcon.Add(go, MinimapIconKind.Custom, mine ? new Color(0.35f, 0.85f, 0.35f) : new Color(0.85f, 0.6f, 0.25f), "C", 14f);
            if (!mine)
                CozyFx.MakeInteractable(go, new Vector3(0f, 1.2f, 0f), new Vector3(1.4f, 2.4f, 0.5f), () => Loc.Display(Loc.Raw("[E] Claim this camp") + ": " + c.price.ToString("N0") + " " + Loc.Raw("SAR")), () => { string why = BuildNet.Do("camp", id); if (why != null) BuildText.Say(Loc.Raw(why)); });
            campSigns.Add(go);
        }
    }

    // ------------------------------------------------------------------ show house (play robot, photo tests)

    private static BuildPiece Part(string id, int kit, int tier, Vector3 pos, float yaw) { var d = BuildData.Find(id); return new BuildPiece { def = d, kit = kit, tier = d.Tiered ? tier : 1, pos = pos, yaw = yaw }; }

    /// <summary>
    /// Puts a small furnished house on free ground near a point without paying (play robot: pictures of building).
    /// Returns false when there is no room; centre = the middle of its floor, the door faces +z.
    /// </summary>
    public bool ShowHouse(Vector3 near, int kit, int tier, out Vector3 centre)
    {
        centre = near;
        for (int ring = 0; ring < 14; ring++)
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f; Vector3 p = near + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (9f + ring * 5f);
                float top = float.MinValue;
                for (int x = -1; x <= 3; x++) for (int z = -1; z <= 3; z++) top = Mathf.Max(top, GroundSnap.GroundY(p + new Vector3(x * 1.5f, 0f, z * 1.5f)));
                p.y = top + 0.2f;
                bool free = true;
                for (int x = -1; x <= 2 && free; x++) for (int z = -1; z <= 2 && free; z++)
                {
                    var f = Part("foundation", kit, tier, p + new Vector3(x * 3f, 0f, z * 3f), 0f); Site.Fit(f);
                    string why = Site.BlockReason(f, out _);
                    free = why == null || (why.StartsWith("The ground is higher") && (x < 0 || z < 0 || x > 1 || z > 1));   // a yard around it, may slope
                }
                if (!free) continue;
                Action<string, float, float, float, float> Show = (id, px, py, pz, yaw) => { var q = Part(id, kit, tier, p + new Vector3(px, py, pz), yaw); Site.Fit(q); Site.Put(q); };
                for (int x = 0; x < 2; x++) for (int z = 0; z < 2; z++) { Show("foundation", x * 3f, 0f, z * 3f, 0f); Show("roof_palm", x * 3f, 3f, z * 3f, 0f); }
                for (int k = 0; k < 2; k++)
                {
                    Show(k == 0 ? "wall_door" : "wall_window", k * 3f, 0f, 4.5f, 0f); Show("wall", k * 3f, 0f, -1.5f, 180f); Show("wall_window", 4.5f, 0f, k * 3f, 90f); Show("wall", -1.5f, 0f, k * 3f, 270f);
                    Show("parapet", k * 3f, 3f, 4.5f, 0f); Show("parapet", k * 3f, 3f, -1.5f, 180f); Show("parapet", 4.5f, 3f, k * 3f, 90f); Show("parapet", -1.5f, 3f, k * 3f, 270f);
                }
                Show("steps", 0f, 0f, 5.25f, 0f); Show("carpet", 1.5f, 0f, 0.6f, 0f); Show("majlis_seat", 1.2f, 0f, -0.9f, 0f); Show("majlis_seat", 3.3f, 0f, -0.9f, 0f); Show("coffee_table", 1.5f, 0f, 0.4f, 0f);
                Show("bed", -0.6f, 0f, -0.2f, 0f); Show("lamp_stand", 3.9f, 0f, 0.2f, 0f); Show("lamp_wall", 1f, 2f, 4.67f, 0f); Show("hearth", 3.4f, 0f, 1.6f, 270f);
                Site.Resolve(null);
                centre = p + new Vector3(1.5f, 0f, 1.5f);
                return true;
            }
        return false;
    }

    // ------------------------------------------------------------------ aiming

    /// <summary>The built part at a point of the world (its surface was hit there), or null.</summary>
    public BuildPiece At(Vector3 point)
    {
        stationHits.Clear(); Site.Near(point, 4f, stationHits);
        BuildPiece best = null; float bd = 0.35f;
        foreach (var p in stationHits)
        {
            var l = p.Local(point); float top = p.def.h, low = 0f;
            if (p.def.type == PartClass.Foundation || p.def.type == PartClass.Steps) { top = 0f; low = -p.ext; } else if (p.def.type == PartClass.Slab) { top = 0.02f; low = -0.27f; } else if (p.def.type == PartClass.Fence) low = -1.2f;
            float dx = Mathf.Max(0f, Mathf.Abs(l.x) - p.def.w * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(l.z) - p.def.d * 0.5f), dy = Mathf.Max(0f, Mathf.Max(low - l.y, l.y - top));
            float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (p.def.type == PartClass.Prop || p.def.type == PartClass.WallProp) d -= 0.06f;   // furniture before the floor it stands on
            else if (p.def.type == PartClass.Foundation || p.def.type == PartClass.Slab) d += 0.03f;
            if (d < bd) { bd = d; best = p; }
        }
        return best;
    }
}
