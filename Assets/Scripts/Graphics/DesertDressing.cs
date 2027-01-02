using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

/// <summary>
/// Al-Qassim desert look, built in code once the farm exists: sand-coloured ground around the farm edges, low dunes
/// along the map edges, a compacted-sand track from the loading bay to the market lined with date palms, a palm grove,
/// scattered acacia and sidr trees, a Najdi mud-brick farmhouse near the start and evaporative cooling pads on the
/// greenhouses. Nothing is placed on or near plots, zones, the pen, greenhouses, interactables or any scene collider
/// (keep-out circles are collected at runtime). Prop count follows GraphicsEnhancer.DressingDensity and is rebuilt
/// when the preset changes. The layout uses a fixed seed so it is the same every session.
/// </summary>
[MazraaSystem(70)]
public class DesertDressing : MonoBehaviour
{
    public static DesertDressing Instance { get; private set; }

    public static readonly Color SandColor = new Color(0.84f, 0.7f, 0.5f);
    public static readonly Color DuneColor = new Color(0.87f, 0.74f, 0.53f);
    public static readonly Color TrackColor = new Color(0.72f, 0.6f, 0.44f);

    public int Seed = 2026;
    public Vector3 FarmCenter { get; private set; }
    public float FarmRadius { get; private set; }
    public Vector3 HousePosition { get; private set; }
    public bool HasHouse { get; private set; }
    public readonly List<Vector3> Track = new List<Vector3>();
    public int Palms { get; private set; }
    public int Trees { get; private set; }
    public int Dunes { get; private set; }
    public int CoolingWalls { get; private set; }
    public int SandCells { get; private set; }
    public int MergedParts { get; private set; }
    /// <summary>Nile Delta look (RegionLook): canal / ditch water strips beside the fields, eucalyptus windbreak trees,
    /// sell-point buildings at the market (cotton gin, rice mill, souq) and the pigeon tower by the house.</summary>
    public int Canals { get; private set; }
    /// <summary>Start and end of every canal and ditch (pairs), for the sound of water.</summary>
    public static readonly System.Collections.Generic.List<Vector3> CanalLines = new System.Collections.Generic.List<Vector3>();
    public int Eucalyptus { get; private set; }
    public int SellPoints { get; private set; }
    public bool HasPigeonTower { get; private set; }
    /// <summary>Map whose look was built last.</summary>
    public string BuiltRegion { get; private set; } = "";
    /// <summary>Ground colour of the current build (sand in Najd, green-brown alluvium on the Delta).</summary>
    public Color GroundColor { get; private set; } = SandColor;
    /// <summary>Graphics makeover: desert shrubs / dry clumps and instanced grass tufts placed by the last build.</summary>
    public int Shrubs { get; private set; }
    public int GrassTufts { get; private set; }

    private struct KeepOut { public Vector3 p; public float r; public bool major; public KeepOut(Vector3 p, float r, bool major) { this.p = p; this.r = r; this.major = major; } }
    private readonly List<KeepOut> keep = new List<KeepOut>();
    private readonly List<Vector3> placed = new List<Vector3>();
    /// <summary>Props from this or an earlier (being destroyed) dressing are never obstacles for a rebuild.</summary>
    private static bool IsDressing(Transform t) { for (; t != null; t = t.parent) if (t.name == "Desert Dressing") return true; return false; }
    private readonly List<Vector3> farmPoints = new List<Vector3>();   // plots, pads, pen, greenhouses, start
    private Transform root;
    private Vector3 mapMin, mapMax;
    private Terrain terrain;
    private Vector3 start, fwd, right;
    private bool built;

    private void Awake() => Instance = this;

    private void Start()
    {
        GraphicsEnhancer.PresetChanged += OnPreset;
        GameEvents.RegionChanged += OnRegion;
        Invoke(nameof(BuildAll), 1.6f); // after VehicleSpawner, FarmFields and AmbientLife have placed the farm
    }

    private void OnDestroy()
    {
        GraphicsEnhancer.PresetChanged -= OnPreset;
        GameEvents.RegionChanged -= OnRegion;
        if (Instance == this) Instance = null;
    }

    /// <summary>Dress the farm at once if its start timer has not run out yet (title screen).</summary>
    public void BuildNow() { if (built) return; CancelInvoke(nameof(BuildAll)); BuildAll(); }

    private void OnPreset(int p) { if (built) BuildAll(); }
    // A career on another map: rebuild with that map's look (only when the map changed; meshes and materials are reused).
    private void OnRegion(string id) { if (built && id != BuiltRegion) BuildAll(); }

    public void BuildAll()
    {
        if (root != null) Destroy(root.gameObject);
        root = new GameObject("Desert Dressing").transform;
        root.SetParent(transform, false);
        placed.Clear(); Track.Clear();
        Palms = Trees = Dunes = CoolingWalls = SandCells = 0; HasHouse = false;
        CanalLines.Clear();
        Canals = Eucalyptus = SellPoints = 0; HasPigeonTower = false;
        Shrubs = GrassTufts = 0;
        if (FoliageGrass.Instance != null) FoliageGrass.Instance.Clear();   // grass is rebuilt with the dressing
        var rnd = new System.Random(Seed);
        float density = GraphicsEnhancer.DressingDensity;
        var look = Regions.Look;
        BuiltRegion = Regions.CurrentId;
        GroundColor = RegionLook.C(look.ground, SandColor);

        if (!built) FindStart();   // the player may be hidden in a vehicle on later rebuilds
        FindMap();
        CollectKeepOuts();
        try
        {
            if (look.canals) BuildCanals();        // first: the windbreak rows and the track keep off the water
            BuildTrack(rnd, density, RegionLook.C(look.track, TrackColor));
            BuildHouse(rnd, density);
            if (look.pigeonTower && !HasPigeonTower) BuildPigeonTower();
            BuildSellPoints();
            BuildCooling();
            // The open world's own ground meets the farm: a sheet over it only drew its square edge and stepped holes.
            if (OpenWorld.Instance == null || !OpenWorld.Instance.IsBuilt || !LookLibrary.IsTextured(LookMat.Sand)) BuildSand();
            if (look.dunes && OpenWorld.Instance == null) BuildDunes(rnd, RegionLook.C(look.dune, DuneColor));   // the open world replaces the closed ring of edge dunes
            if (look.trees == "eucalyptus" && density > 0.01f) BuildWindbreaks(rnd, density);   // Settings > Foliage 0 = no trees
            BuildTrees(rnd, density, look);
            BuildUndergrowth(new System.Random(Seed + 7), density, look);
        }
        catch (System.Exception e) { Debug.LogWarning("[DesertDressing] " + e.Message); }
        built = true;
        // hundreds of primitive parts -> a few merged meshes per material (fewer objects and draw calls)
        MergedParts = ProcMesh.MergeChildren(root, r => r.gameObject.name == "Sand" || r.gameObject.name == "Track" || r.GetComponent<TMPro.TMP_Text>() != null);
        // Prop colliders (palm / tree trunks, house, sell points) stay on the prop roots, apart from the merged meshes.
        VehicleObstacles.OpenGates();   // the track needs a gate wherever it crosses a farm fence
    }

    // ------------------------------------------------------------------ layout data
    private void FindStart()
    {
        var inputs = FindAnyObjectByType<StarterAssetsInputs>();
        Transform s = inputs != null ? inputs.transform : transform;
        start = s.position;
        fwd = Vector3.ProjectOnPlane(s.forward, Vector3.up).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        right = Vector3.Cross(Vector3.up, fwd);
    }

    private void FindMap()
    {
        terrain = OpenWorld.CoreTerrain != null ? OpenWorld.CoreTerrain : Terrain.activeTerrain;   // open world: the scene terrain, not a world tile
        if (terrain != null && terrain.terrainData != null)
        {
            mapMin = terrain.transform.position;
            mapMax = mapMin + terrain.terrainData.size;
        }
        else
        {
            mapMin = start - new Vector3(130f, 0f, 130f);
            mapMax = start + new Vector3(130f, 0f, 190f);
        }
    }

    /// <summary>
    /// Drawn ground at p (GroundSnap: the terrain under p, scene terrain or open-world tile, else ground raycast). The
    /// scene terrain alone was wrong (clamped to its edge) for anything placed past it.
    /// </summary>
    public float Ground(Vector3 p) => GroundSnap.GroundY(p);

    private void Keep(Vector3 p, float r, bool major = true) => keep.Add(new KeepOut(new Vector3(p.x, 0f, p.z), r, major));

    private void CollectKeepOuts()
    {
        keep.Clear();
        Keep(start, 8f);
        var pts = new List<Vector3> { start };
        if (FarmFields.Instance != null)
            foreach (var f in FarmFields.Instance.Fields)
            {
                Keep(f.center, Mathf.Max(f.width, f.depth) * 0.75f + 2.5f);
                pts.Add(f.center);
            }
        foreach (var z in FindObjectsByType<DeliveryZone>(FindObjectsSortMode.None))
        {
            Keep(z.transform.position, 11f);
            if (z != DeliveryZone.Market) pts.Add(z.transform.position);
        }
        var pen = AnimalPen.Instance;
        if (pen != null) { Keep(pen.transform.position, Mathf.Max(pen.size.x, pen.size.y) * 0.6f + 7f); pts.Add(pen.transform.position); }
        foreach (var st in FindObjectsByType<ShopStall>(FindObjectsSortMode.None)) Keep(st.transform.position, 5f);
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) Keep(v.transform.position, 6f);
        foreach (var i in FindObjectsByType<Interactable>(FindObjectsSortMode.None)) Keep(i.transform.position, 3.5f);
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
        {
            Bounds b;
            if (WorldBounds(g.gameObject, out b) && b.size.x < 120f && b.size.z < 120f) Keep(b.center, Mathf.Max(b.size.x, b.size.z) * 0.6f + 5f);
            else Keep(g.transform.position, 20f);
            pts.Add(g.transform.position);
        }
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c == null || c is TerrainCollider || c.transform.IsChildOf(transform) || IsDressing(c.transform)) continue;
            var b = c.bounds;
            float span = Mathf.Max(b.size.x, b.size.z);
            if (span > 80f) continue;                   // ground planes and other huge colliders
            Keep(b.center, span * 0.5f + 1.5f, false);
        }
        // Farm core: everything except the market
        Vector3 c0 = Vector3.zero;
        foreach (var p in pts) c0 += p;
        c0 /= pts.Count;
        float r0 = 20f;
        foreach (var p in pts) r0 = Mathf.Max(r0, Flat(p - c0).magnitude + 10f);
        FarmCenter = new Vector3(c0.x, 0f, c0.z);
        FarmRadius = r0;
        farmPoints.Clear();
        foreach (var p in pts) farmPoints.Add(Flat(p));
        if (DeliveryZone.Market != null) farmPoints.Add(Flat(DeliveryZone.Market.transform.position));
    }

    /// <summary>World bounds of every enabled renderer under go.</summary>
    public static bool WorldBounds(GameObject go, out Bounds b)
    {
        b = new Bounds(go.transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else { b.Encapsulate(r.bounds.min); b.Encapsulate(r.bounds.max); }
        }
        return any;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>True when a prop of radius r at p touches nothing important and stays on the map.</summary>
    public bool Free(Vector3 p, float r)
    {
        if (p.x < mapMin.x + 3f || p.z < mapMin.z + 3f || p.x > mapMax.x - 3f || p.z > mapMax.z - 3f) return false;
        Vector3 f = Flat(p);
        if (FarmPlan.Reserved(f, r)) return false;
        if (FarmPlan.On && r < 3.9f && f.x > 20f && f.x < 34f && f.z > 63f && f.z < 99f) return false;   // the selling points' row behind the market is theirs
        foreach (var k in keep) if ((f - k.p).sqrMagnitude < (k.r + r) * (k.r + r)) return false;
        foreach (var q in placed) if ((f - q).sqrMagnitude < (r + 2f) * (r + 2f)) return false;
        if (OpenWorld.Instance != null && OpenWorld.Instance.RoadNear(f, r + 4f)) return false;   // open world: keep off the farm road
        return DistanceToTrack(f) > r + 3f;
    }

    /// <summary>Flat distance to the desert track (vehicles drive on it as a dirt road).</summary>
    public float DistanceToTrack(Vector3 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < Track.Count; i++) best = Mathf.Min(best, DistToSegment(p, Flat(Track[i]), Flat(Track[i + 1])));
        return best;
    }

    private static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a; float len2 = ab.sqrMagnitude;
        float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
        return (p - (a + ab * t)).magnitude;
    }

    private bool InKeepOut(Vector3 p, float pad, bool majorOnly = false)
    {
        Vector3 f = Flat(p);
        foreach (var k in keep) if ((!majorOnly || k.major) && (f - k.p).sqrMagnitude < (k.r + pad) * (k.r + pad)) return true;
        return false;
    }

    private void Mark(Vector3 p) => placed.Add(Flat(p));

    /// <summary>Distance to the nearest farm feature (plot, pad, pen, greenhouse, start, market).</summary>
    public float DistanceToFarm(Vector3 p)
    {
        Vector3 f = Flat(p);
        float best = float.MaxValue;
        foreach (var q in farmPoints) best = Mathf.Min(best, (f - q).magnitude);
        return best;
    }

    // ------------------------------------------------------------------ track + palms
    private void BuildTrack(System.Random rnd, float density, Color trackColor)
    {
        if (FarmPlan.On)   // the plan's own roads and tracks: nothing wild grows on them, no second track is drawn
        {
            Track.Add(new Vector3(0f, 0f, FarmPlan.GateZ)); Track.Add(new Vector3(0f, 0f, -64f));
            // palms in rows where people plant them: both verges of the farm road, the west verge of the field track, behind the market
            foreach (var w in new[] { new Vector4(-5.6f, 62f, 96f, 8.5f), new Vector4(5.4f, 60.5f, 64f, 8f), new Vector4(-4.6f, -62f, -12f, 9f), new Vector4(34.6f, -60f, 0f, 10f) })
                for (float z = w.y; z <= w.z; z += w.w)
                {
                    Vector3 p = new Vector3(w.x, 0f, z); if (FarmPlan.InSlot(p, 1.6f) || FarmPlan.OnWay(p, 1f) || (OpenWorld.Instance != null && OpenWorld.Instance.RoadNear(p, 1.2f))) continue;
                    DesertProps.DatePalm(root, OnGround(p), rnd); Mark(p); Palms++;
                }
            return;
        }
        if (DeliveryZone.LoadingBay == null || DeliveryZone.Market == null) return;
        Vector3 a = Flat(DeliveryZone.LoadingBay.transform.position), b = Flat(DeliveryZone.Market.transform.position);
        // Pick an L-shaped route (bay -> side point -> market) that crosses the fewest keep-outs.
        float[] sides = { 0f, 14f, 20f, 28f, -24f, -32f, 36f };
        List<Vector3> best = null; int bestHits = int.MaxValue;
        foreach (float s in sides)
        {
            Vector3 w = a + right * s + fwd * 6f;
            var path = new List<Vector3>();
            AddSegment(path, a, w); AddSegment(path, w, b);
            int hits = 0;
            foreach (var p in path) if (InKeepOut(p, 1.5f) && Flat(p - a).magnitude > 12f && Flat(p - b).magnitude > 12f) hits++;
            if (hits < bestHits) { bestHits = hits; best = path; }
            if (hits == 0) break;
        }
        if (best == null || best.Count < 2) return;
        Track.AddRange(best);

        // Draw the track in pieces, leaving gaps where it would cover a pad, plot or building.
        var piece = new List<Vector3>();
        System.Func<Vector3, float> ground = Ground;
        foreach (var p in best)
        {
            bool blocked = InKeepOut(p, 2.5f);
            if (!blocked) piece.Add(p);
            if ((blocked || p == best[best.Count - 1]) && piece.Count >= 2) { MeshPiece("Track", ProcMesh.Strip(piece, 4.5f, 0.1f, ground), Vector3.zero, trackColor, false); piece = new List<Vector3>(); }
            else if (blocked) piece.Clear();
        }

        // Date palms along both sides of the track.
        float spacing = Mathf.Lerp(16f, 9f, density);
        float run = 0f;
        for (int i = 1; i < best.Count; i++)
        {
            Vector3 d = best[i] - best[i - 1];
            run += d.magnitude;
            if (run < spacing) continue;
            run = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
            foreach (float s in new[] { -6.5f, 6.5f })
            {
                Vector3 p = best[i] + side * s + d.normalized * (float)(rnd.NextDouble() - 0.5);
                if (!FreeNearTrack(p, 2.2f)) continue;
                DesertProps.DatePalm(root, OnGround(p), rnd); Mark(p); Palms++;
            }
        }
    }

    private bool FreeNearTrack(Vector3 p, float r)
    {
        if (p.x < mapMin.x + 3f || p.z < mapMin.z + 3f || p.x > mapMax.x - 3f || p.z > mapMax.z - 3f) return false;
        if (InKeepOut(p, r)) return false;
        Vector3 f = Flat(p);
        foreach (var q in placed) if ((f - q).sqrMagnitude < (r + 2f) * (r + 2f)) return false;
        return DistanceToTrack(f) > 5f;
    }

    private static void AddSegment(List<Vector3> path, Vector3 a, Vector3 b)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Flat(b - a).magnitude / 3f));
        for (int i = path.Count == 0 ? 0 : 1; i <= n; i++) path.Add(Vector3.Lerp(a, b, i / (float)n));
    }

    /// <summary>Foot of a prop: the lowest ground under its trunk / footing (no side floats on a slope).</summary>
    private Vector3 OnGround(Vector3 p) => new Vector3(p.x, GroundSnap.GroundY(p, 0.35f), p.z);

    private GameObject MeshPiece(string name, Mesh mesh, Vector3 pos, Color color, bool collider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Build.Mat(color, 0.08f);
        // graphics makeover: real sand / soil / gravel textures, world UVs matching the terrain layers
        if (name == "Sand" || name == "Track" || name == "Dune") GroundLook.DressMesh(mr, Vegetation.BiomeOf(BuiltRegion), name == "Sand" ? "ground" : name.ToLowerInvariant());
        mr.shadowCastingMode = collider ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    // ------------------------------------------------------------------ farmhouse + grove
    private void BuildHouse(System.Random rnd, float density)
    {
        if (BuildYard()) return;
        Vector3[] candidates =
        {
            start - fwd * 20f - right * 4f, start - fwd * 20f + right * 12f, start - fwd * 20f - right * 18f,
            start - right * 32f - fwd * 8f, start + right * 30f - fwd * 6f, start - fwd * 32f,
        };
        foreach (var c in candidates)
        {
            if (!Free(c, 8.5f)) continue;
            Vector3 look = Flat(start - c);
            var house = DesertProps.NajdiHouse(root, OnGround(c) - new Vector3(0f, 0.15f, 0f), Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : fwd));
            HousePosition = house.transform.position; HasHouse = true;
            // life around the house: a clay oven that smokes at meal times and a fire to sit at in the evening
            FarmFx.BuildOven(house.transform, OnGround(c + house.transform.right * 6.6f + house.transform.forward * 1.5f), house.transform.rotation * Quaternion.Euler(0f, -40f, 0f));
            FarmFx.BuildCampFire(house.transform, OnGround(c - house.transform.right * 3.6f + house.transform.forward * 6.6f));
            Keep(c, 8.5f); Mark(c);
            // A small palm grove beside the house (the farm's shade garden).
            Vector3 side = Vector3.Cross(Vector3.up, look.normalized);
            int rows = density > 0.5f ? 3 : 2;
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < 3; j++)
                {
                    Vector3 p = c + side * (12f + i * 6.5f) - look.normalized * (j * 6.5f - 3f) + new Vector3((float)rnd.NextDouble(), 0f, (float)rnd.NextDouble());
                    if (!Free(p, 2.2f)) continue;
                    DesertProps.DatePalm(root, OnGround(p), rnd); Mark(p); Palms++;
                }
            return;
        }
    }

    /// <summary>The farm's home: a walled yard (World/FarmYard) on the nearest free ground that sees the fields. False = no room for it.</summary>
    private bool BuildYard()
    {
        if (yard != null) { Destroy(yard.gameObject); yard = null; WorldLamps.Home.Clear(); }
        if (FarmPlan.On)   // the home stands where the site plan puts it: west of the yard, gate to the palm lane
        {
            Vector3 at = FarmPlan.Flat("home");
            yard = FarmYard.Create(transform, OnGround(at), FarmPlan.Rot("home", Quaternion.identity), Regions.CurrentId == "nile_delta");
            HousePosition = yard.HousePosition; HasHouse = true; HasPigeonTower = Regions.CurrentId == "nile_delta";
            Keep(at, FarmYard.Radius); Mark(at); YardWhy = "site plan";
            return true;
        }
        Vector3 fields = FarmFields.Instance != null ? Flat(FarmFields.Instance.GridCenter) : start + fwd * 18f, best = Vector3.zero; float bestScore = float.MaxValue; int slope = 0, strip = 0; yardMap = yardThing = yardRoad = 0;
        for (int pass = 0; pass < 2 && bestScore == float.MaxValue; pass++)   // first with open ground before the gate, else anywhere it fits
        for (float r = 24f; r <= 110f; r += 4.5f)
            for (int i = 0; i < 24; i++)
            {
                Vector3 p = fields + Quaternion.Euler(0f, i * 15f, 0f) * fwd * r;
                float score = r + Mathf.Max(0f, Vector3.Dot(p - fields, -fwd)) * 0.4f; if (score >= bestScore) continue;
                var rot = Quaternion.LookRotation(Flat(fields - p).normalized);
                if (!FitsYard(p, rot) || (pass == 0 && !OpenGround(p + rot * new Vector3(3.5f, 0f, FarmYard.HalfDepth + 11f), 2f))) continue;
                float ox = Mathf.Abs(Vector3.Dot(p - fields, right)), oz = Vector3.Dot(p - fields, fwd); if (ox < 13f + FarmYard.Radius && oz > 0f && oz < 52f + FarmYard.Radius) { strip++; continue; }   // the strip the land office still sells
                float lo = float.MaxValue, hi = float.MinValue; for (int k = 0; k < 9; k++) { float y = Ground(p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (k == 8 ? 0f : 14f)); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                if (hi - lo > 1.1f) { slope++; continue; }                      // level ground
                bestScore = score; best = p;
            }
        YardWhy = $"off the map {yardMap}, on things {yardThing}, on roads {yardRoad}, sloping {slope}, for sale {strip}";
        if (bestScore == float.MaxValue) return false;
        yard = FarmYard.Create(transform, OnGround(best), Quaternion.LookRotation(Flat(fields - best).normalized), Regions.CurrentId == "nile_delta");
        HousePosition = yard.HousePosition; HasHouse = true; HasPigeonTower = yard != null && Regions.CurrentId == "nile_delta";
        Keep(best, FarmYard.Radius); Mark(best); Keep(Flat(yard.View), 4f);
        return true;
    }
    private FarmYard yard; private int yardMap, yardThing, yardRoad;
    /// <summary>Room for the walled yard itself (its real rectangle, not a circle round it): no thing, road or track inside or right at the wall.</summary>
    private bool FitsYard(Vector3 p, Quaternion rot)
    {
        const float hx = FarmYard.HalfWidth + 1f, hz = FarmYard.HalfDepth + 1f;
        for (int k = 0; k < 4; k++)
        {
            Vector3 c = p + rot * new Vector3(k < 2 ? hx : -hx, 0f, k % 2 == 0 ? hz : -hz);
            if (c.x < mapMin.x + 3f || c.z < mapMin.z + 3f || c.x > mapMax.x - 3f || c.z > mapMax.z - 3f) { yardMap++; return false; }
        }
        Quaternion inv = Quaternion.Inverse(rot);
        foreach (var k in keep) if (InYard(inv * (k.p - p), k.r)) { yardThing++; return false; }
        foreach (var q in placed) if (InYard(inv * (q - p), 2f)) { yardThing++; return false; }
        for (int ix = -1; ix <= 1; ix++)
            for (int iz = -1; iz <= 1; iz++)
            {
                Vector3 c = Flat(p + rot * new Vector3(ix * hx, 0f, iz * hz));
                if ((OpenWorld.Instance != null && OpenWorld.Instance.RoadNear(c, 5f)) || DistanceToTrack(c) < 5f) { yardRoad++; return false; }
            }
        return true;
    }

    /// <summary>Nothing stands within r of p (the new farmer's first step, a palm).</summary>
    public bool OpenGround(Vector3 p, float r)
    {
        foreach (var k in keep) if (Flat(k.p - p).sqrMagnitude < (k.r + r) * (k.r + r)) return false;
        return true;
    }

    private static bool InYard(Vector3 q, float r)
    {
        float dx = Mathf.Max(0f, Mathf.Abs(q.x) - FarmYard.HalfWidth - 1f), dz = Mathf.Max(0f, Mathf.Abs(q.z) - FarmYard.HalfDepth - 1f);
        return dx * dx + dz * dz < r * r;
    }

    /// <summary>What was in the way of the yard (log, tests).</summary>
    public string YardWhy { get; private set; } = "";

    // ------------------------------------------------------------------ greenhouse cooling pads
    private void BuildCooling()
    {
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
        {
            Bounds b;
            if (!WorldBounds(g.gameObject, out b) || b.size.x > 80f || b.size.z > 80f || b.size.x < 1f || b.size.z < 1f) continue;
            DesertProps.CoolingPads(root, b, Ground(b.center));
            CoolingWalls++;
        }
    }

    // ------------------------------------------------------------------ sand ground
    private void BuildSand()
    {
        Vector3 size = mapMax - mapMin;
        float cell = Mathf.Max(2.5f, Mathf.Max(size.x, size.z) / 200f);
        int nx = Mathf.CeilToInt(size.x / cell), nz = Mathf.CeilToInt(size.z / cell);
        var v = new List<Vector3>(); var t = new List<int>();
        var index = new Dictionary<int, int>();
        var cornerP = new Vector3[4]; var cornerF = new float[4]; var cornerX = new int[4]; var cornerZ = new int[4]; var poly = new List<int>(8);
        System.Func<int, int, int> vert = (ix, iz) =>
        {
            int key = ix * (nz + 1) + iz;
            int id;
            if (index.TryGetValue(key, out id)) return id;
            Vector3 p = new Vector3(mapMin.x + ix * cell, 0f, mapMin.z + iz * cell);
            p.y = Ground(p) + 0.07f;
            id = v.Count; v.Add(p); index[key] = id;
            return id;
        };
        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                Vector3 c = new Vector3(mapMin.x + (ix + 0.5f) * cell, 0f, mapMin.z + (iz + 0.5f) * cell);
                if (InKeepOut(c, cell * 0.75f, true)) continue;      // small props (fence posts) don't punch holes
                // Corners in order around the cell; f >= 0 is sand. Cells the farm's edge crosses are cut along it
                // (marching squares), so the sand meets the farm soil in a smooth line instead of cell-sized steps.
                for (int k = 0; k < 4; k++)
                {
                    int cx = ix + (k == 1 || k == 2 ? 1 : 0), cz = iz + (k >= 2 ? 1 : 0);
                    cornerP[k] = new Vector3(mapMin.x + cx * cell, 0f, mapMin.z + cz * cell);
                    cornerF[k] = DistanceToFarm(cornerP[k]) - (24f + 10f * Mathf.PerlinNoise(cornerP[k].x * 0.05f + 3.1f, cornerP[k].z * 0.05f + 7.7f));
                    cornerX[k] = cx; cornerZ[k] = cz;
                }
                if (cornerF[0] < 0f && cornerF[1] < 0f && cornerF[2] < 0f && cornerF[3] < 0f) continue;
                if (cornerF[0] >= 0f && cornerF[1] >= 0f && cornerF[2] >= 0f && cornerF[3] >= 0f)
                {
                    int a = vert(ix, iz), b = vert(ix, iz + 1), d = vert(ix + 1, iz), e = vert(ix + 1, iz + 1);
                    t.Add(a); t.Add(b); t.Add(d); t.Add(d); t.Add(b); t.Add(e);
                    SandCells++;
                    continue;
                }
                poly.Clear();
                for (int k = 0; k < 4; k++)
                {
                    int n2 = (k + 1) % 4;
                    if (cornerF[k] >= 0f) poly.Add(vert(cornerX[k], cornerZ[k]));
                    if ((cornerF[k] >= 0f) != (cornerF[n2] >= 0f))
                    {
                        Vector3 q = Vector3.Lerp(cornerP[k], cornerP[n2], cornerF[k] / (cornerF[k] - cornerF[n2]));
                        q.y = Ground(q) + 0.07f;
                        poly.Add(v.Count); v.Add(q);
                    }
                }
                // corners run x+ then z+ (clockwise seen from below): fan with the same winding as the full cells
                for (int k = 1; k + 1 < poly.Count; k++) { t.Add(poly[0]); t.Add(poly[k + 1]); t.Add(poly[k]); }
                SandCells++;
            }
        if (t.Count == 0) return;
        MeshPiece("Sand", ProcMesh.Finish("Sand", v, t), Vector3.zero, GroundColor, false).GetComponent<MeshRenderer>().receiveShadows = true;
    }

    // ------------------------------------------------------------------ dunes at the map edges
    private void BuildDunes(System.Random rnd, Color duneColor)
    {
        System.Func<Vector3, float> ground = Ground;
        Vector3[] corners = { new Vector3(mapMin.x, 0, mapMin.z), new Vector3(mapMax.x, 0, mapMin.z), new Vector3(mapMax.x, 0, mapMax.z), new Vector3(mapMin.x, 0, mapMax.z) };
        for (int e = 0; e < 4; e++)
        {
            Vector3 a = corners[e], b = corners[(e + 1) % 4];
            Vector3 along = (b - a).normalized;
            Vector3 inward = Vector3.Cross(Vector3.up, along);     // corners go counter-clockwise seen from above -> left is inward
            if (Vector3.Dot(inward, (mapMin + mapMax) * 0.5f - a) < 0f) inward = -inward;
            float len = (b - a).magnitude, s = 10f;
            while (s < len - 10f)
            {
                float hl = 9f + (float)rnd.NextDouble() * 9f, hw = 6f + (float)rnd.NextDouble() * 4f, h = 1.8f + (float)rnd.NextDouble() * 2.6f;
                Vector3 c = a + along * (s + hl * 0.6f) + inward * (hw * 0.6f + 1f + (float)rnd.NextDouble() * 4f);
                s += hl * 1.5f + (float)rnd.NextDouble() * 6f;
                if (InKeepOut(c, hl + 3f) || DistanceToTrack(Flat(c)) < hl + 4f || DistanceToFarm(c) < hl + 12f) continue;
                if (OpenWorld.Instance != null && OpenWorld.Instance.RoadNear(c, hl + 10f)) continue;   // open world: the farm road leaves through a gap
                c.y = Ground(c);
                Vector3 dir = Quaternion.Euler(0f, ((float)rnd.NextDouble() - 0.5f) * 30f, 0f) * along;
                // steep lee side faces Cross(dir, up): point it toward the map edge so the gentle slope faces the farm
                if (Vector3.Dot(Vector3.Cross(dir, Vector3.up), inward) > 0f) dir = -dir;
                var mesh = ProcMesh.Dune(c, dir, hl, hw, h, ground, rnd.Next());
                MeshPiece("Dune", mesh, c, duneColor, true);
                Dunes++;
            }
        }
    }

    // ------------------------------------------------------------------ acacia + sidr
    private void BuildTrees(System.Random rnd, float density, RegionLook look)
    {
        bool delta = look.trees == "eucalyptus";
        int want = Mathf.RoundToInt(look.treeCount * density);
        int tries = want * 12;
        Vector3 size = mapMax - mapMin;
        while (Trees < want && tries-- > 0)
        {
            Vector3 p = new Vector3(mapMin.x + 12f + (float)rnd.NextDouble() * (size.x - 24f), 0f, mapMin.z + 12f + (float)rnd.NextDouble() * (size.z - 24f));
            if (DistanceToFarm(p) < 16f) continue;
            if (!Free(p, 3.2f)) continue;
            var kind = delta ? TreeSpecies.Pick(rnd.NextDouble() < 0.6 ? Habitat.DeltaCanal : Habitat.DeltaField, rnd.NextDouble()) : rnd.NextDouble() < 0.3 ? TreeSpecies.Pick(Habitat.NajdRow, rnd.NextDouble()) : TreeSpecies.Pick(Habitat.NajdWadi, rnd.NextDouble());
            if (kind == TreeType.Shrub) kind = TreeType.Acacia;
            if (delta && kind != TreeType.DatePalm && kind != TreeType.Sidr) Eucalyptus++;   // the canal trees: red gum, casuarina, willow, mulberry
            DesertProps.Species(root, OnGround(p), rnd, kind);
            Mark(p); Trees++;
        }
    }

    // ------------------------------------------------------------------ graphics makeover: shrubs + instanced grass
    /// <summary>True where vegetation may grow: on the map, off plots / pads / buildings / colliders and the track.</summary>
    public bool ClearForVegetation(Vector3 p)
    {
        if (p.x < mapMin.x + 2f || p.z < mapMin.z + 2f || p.x > mapMax.x - 2f || p.z > mapMax.z - 2f) return false;
        if (InKeepOut(p, 0.8f) || FarmPlan.InGames(p, 0.6f)) return false;
        return DistanceToTrack(Flat(p)) > 3.4f;
    }

    // Low shrubs and dry clumps across the open land, then grass: dry tufts in the desert, green under the date garden;
    // lush grass on the Delta. Counts follow Settings > Graphics > Foliage (density).
    private void BuildUndergrowth(System.Random rnd, float density, RegionLook look)
    {
        if (density <= 0.01f) return;
        bool delta = look.trees == "eucalyptus";
        int want = Mathf.RoundToInt((delta ? 30f : 46f) * density);
        Vector3 size = mapMax - mapMin;
        for (int tries = want * 10; Shrubs < want && tries > 0; tries--)
        {
            Vector3 p = new Vector3(mapMin.x + 6f + (float)rnd.NextDouble() * (size.x - 12f), 0f, mapMin.z + 6f + (float)rnd.NextDouble() * (size.z - 12f));
            if (DistanceToFarm(p) < 12f || !Free(p, 1.4f)) continue;
            if (delta) DesertProps.Shrub(root, OnGround(p), rnd, false);
            else { var kind = TreeSpecies.Pick(Habitat.NajdPlain, rnd.NextDouble()); DesertProps.Species(root, OnGround(p), rnd, kind == TreeType.Acacia ? TreeType.Rimth : kind); }
            Mark(p); Shrubs++;
        }
        var area = new Bounds((mapMin + mapMax) * 0.5f, new Vector3(size.x, 50f, size.z));
        // weeds come in at the yard's edges, not where wheels turn all day or under the shed roofs
        System.Func<Vector3, bool> trodden = p => FarmPlan.On && (FarmPlan.OnApron(p, -1.6f) || FarmPlan.OnWay(p, -0.35f, true) || Mathf.Abs(p.x - 1f) < 25f && p.z > 49f && p.z < 58f);
        System.Func<Vector3, bool> clear = p => ClearForVegetation(p) && DistanceToFarm(p) > 4f && !trodden(p);
        GrassTufts += Vegetation.ScatterGrass(area, delta ? Biome.Delta : Biome.Desert, Seed + 11, clear, density);
        if (HasHouse)   // the farmhouse's palm garden is watered: green grass under the palms
            GrassTufts += Vegetation.ScatterGrass(new Bounds(HousePosition, new Vector3(46f, 50f, 46f)), Biome.Oasis, Seed + 13, clear, density);
    }

    // ------------------------------------------------------------------ Nile Delta: canals, windbreaks, pigeon tower, sell points
    private static bool FieldGrid(out Vector3 center, out Quaternion rot, out float minX, out float maxX, out float minZ, out float maxZ, out List<float> colGaps)
    {
        center = Vector3.zero; rot = Quaternion.identity; minX = minZ = float.MaxValue; maxX = maxZ = float.MinValue; colGaps = new List<float>();
        var ff = FarmFields.Instance;
        if (ff == null || ff.Fields.Count == 0) return false;
        center = ff.GridCenter; rot = ff.GridRotation;
        var inv = Quaternion.Inverse(rot);
        var xs = new List<float>();
        foreach (var p in ff.Fields)
        {
            if (p == null || p.source.StartsWith("world")) continue;
            Vector3 l = inv * (p.center - center);
            minX = Mathf.Min(minX, l.x - p.width * 0.5f); maxX = Mathf.Max(maxX, l.x + p.width * 0.5f);
            minZ = Mathf.Min(minZ, l.z - p.depth * 0.5f); maxZ = Mathf.Max(maxZ, l.z + p.depth * 0.5f);
            float x = Mathf.Round(l.x * 10f) / 10f;
            if (!xs.Contains(x)) xs.Add(x);
        }
        xs.Sort();
        for (int i = 0; i + 1 < xs.Count; i++) colGaps.Add((xs[i] + xs[i + 1]) * 0.5f);
        return minX < maxX;
    }

    /// <summary>Water strip (canal or ditch) in field-grid space: flat, no collider, merged with the other water (one material).</summary>
    private void WaterStrip(Vector3 center, Quaternion rot, float x0, float z0, float x1, float z1, float width)
    {
        Vector3 a = center + rot * new Vector3(x0, 0f, z0), b = center + rot * new Vector3(x1, 0f, z1);
        Vector3 mid = (a + b) * 0.5f, dir = Flat(b - a);
        float len = dir.magnitude;
        if (len < 0.5f) return;
        var water = MaxLook.WaterMaterial();   // Mazraa/Water on High / Ultra, flat colour below
        var bank = Build.Mat(new Color(0.33f, 0.27f, 0.19f), 0.05f);
        var go = new GameObject("Canal");
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(new Vector3(mid.x, Ground(mid), mid.z), Quaternion.LookRotation(dir / len));
        float wy = go.transform.position.y + 0.05f;
        a.y = b.y = wy;
        WaterLook.Strip(go.transform, new[] { a, mid, b }, new[] { wy, wy, wy }, width, 0.35f, water);   // flows towards the fields, foam at the bank
        foreach (float side in new[] { -1f, 1f })
            Build.Part(PrimitiveType.Cube, go.transform, new Vector3(side * (width * 0.5f + 0.18f), 0.06f, 0f), new Vector3(0.36f, 0.12f, len), bank, "Bank");
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);   // flat decoration: nothing to bump into
        Canals++;
        CanalLines.Add(OnGround(a)); CanalLines.Add(OnGround(b));
    }

    // A mesqa (field canal) along the side of the plot grid, a marwa (ditch) between each column of plots and one across the far end.
    private void BuildCanals()
    {
        Vector3 c; Quaternion rot; float minX, maxX, minZ, maxZ; List<float> gaps;
        if (!FieldGrid(out c, out rot, out minX, out maxX, out minZ, out maxZ, out gaps)) return;
        WaterStrip(c, rot, minX - 2.2f, minZ - 4f, minX - 2.2f, maxZ + 4f, 1.4f);
        WaterStrip(c, rot, minX - 2.2f, maxZ + 2.2f, maxX + 1f, maxZ + 2.2f, 0.9f);
        foreach (float x in gaps) WaterStrip(c, rot, x, minZ, x, maxZ, 0.5f);
    }

    // Eucalyptus windbreak rows along the outer side of the canal and behind the fields (as along Delta canals).
    private void BuildWindbreaks(System.Random rnd, float density)
    {
        Vector3 c; Quaternion rot; float minX, maxX, minZ, maxZ; List<float> gaps;
        if (!FieldGrid(out c, out rot, out minX, out maxX, out minZ, out maxZ, out gaps)) return;
        float step = Mathf.Lerp(9f, 5.5f, density);
        for (float z = minZ - 4f; z <= maxZ + 4f; z += step) Windbreak(c + rot * new Vector3(minX - 6.5f, 0f, z), rnd);
        for (float x = minX; x <= maxX + 1f; x += step) Windbreak(c + rot * new Vector3(x, 0f, maxZ + 6.5f), rnd);
    }

    private void Windbreak(Vector3 p, System.Random rnd)
    {
        if (!FreeNearTrack(p, 1.5f)) return;
        DesertProps.Eucalyptus(root, OnGround(p), rnd); Mark(p); Eucalyptus++; Trees++;
    }

    // Delta farmhouses keep pigeons in a tall mud-brick dovecote (burg hamam) beside the house.
    private void BuildPigeonTower()
    {
        if (!HasHouse) return;
        Vector3 h = Flat(HousePosition), look = Flat(start - h).normalized;
        if (look.sqrMagnitude < 0.01f) look = fwd;
        Vector3 side = Vector3.Cross(Vector3.up, look);
        for (int i = 0; i < 16; i++)   // first free spot on two rings around the house
        {
            Vector3 p = h + Quaternion.Euler(0f, i * 45f + (i >= 8 ? 22.5f : 0f), 0f) * -side * (i < 8 ? 10f : 15f);
            if (!Free(p, 2.5f)) continue;
            DesertProps.PigeonTower(root, OnGround(p));
            Keep(p, 2.5f); Mark(p); HasPigeonTower = true;
            return;
        }
    }

    // The map's selling-point buildings (market.json points with "building", e.g. the Delta's cotton gin, rice mill and
    // village souq) as small buildings with signs behind the market pad. Their prices come from MarketManager.
    /// <summary>Where the selling-point buildings stand: nothing else is put there.</summary>
    public static readonly System.Collections.Generic.List<Vector3> SellLots = new System.Collections.Generic.List<Vector3>();

    private void BuildSellPoints()
    {
        SellLots.Clear();
        var points = MarketManager.Buildings(Regions.CurrentId);
        if (points.Count == 0 || DeliveryZone.Market == null) return;
        Vector3 m = Flat(DeliveryZone.Market.transform.position);
        Vector3 toFarm = DeliveryZone.LoadingBay != null ? Flat(DeliveryZone.LoadingBay.transform.position) - m : fwd;
        toFarm = toFarm.sqrMagnitude < 0.01f ? fwd : toFarm.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, toFarm);
        int taken = 0;
        foreach (var sp in points)
        {
            if (sp == null) continue;
            if (FarmPlan.On) toFarm = Vector3.left;   // a row behind the market ground, doors to it
            foreach (var p in FarmPlan.On ? new[] { new Vector3(27f, 0f, 71f), new Vector3(27f, 0f, 81f), new Vector3(27f, 0f, 91f), new Vector3(27f, 0f, 101f), new Vector3(27f, 0f, 61f), new Vector3(38f, 0f, 71f), new Vector3(38f, 0f, 81f), new Vector3(38f, 0f, 91f) } : new[] { m - toFarm * 17f, m - toFarm * 17f + side * 13f, m - toFarm * 17f - side * 13f, m - toFarm * 28f, m + side * 20f, m - side * 20f, m - toFarm * 28f + side * 13f, m - toFarm * 28f - side * 13f })
            {
                if (FarmPlan.On ? (p - new Vector3(27f, 0f, 71f + taken * 10f)).sqrMagnitude > 1f : !Free(p, 4f)) continue;   // on the plan each has its own lot, in order
                var go = DesertProps.SellPoint(root, OnGround(p), Quaternion.LookRotation(toFarm), new Color(sp.r, sp.g, sp.b));
                go.name = "Sell Point " + sp.id;
                // a parapet board on the roof's front edge
                Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 3.98f, 2.55f), new Vector3(4.8f, 0.76f, 0.1f), Build.Mat(new Color(0.16f, 0.36f, 0.22f), 0.3f), "Name board");
                SignBoard.Paint(go.transform, new Vector3(0f, 3.98f, 2.55f), Quaternion.Euler(0f, 180f, 0f), 4.8f, 0.76f, 0.1f, sp.nameEn, Color.white, false);
                Keep(p, 4f); Mark(p); SellPoints++; taken++; SellLots.Add(p);
                break;
            }
        }
    }
}
