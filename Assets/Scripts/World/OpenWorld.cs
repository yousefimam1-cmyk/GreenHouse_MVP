using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

/// <summary>
/// The open world around the farm, built at scene start for the chosen map in every play mode (career, free play,
/// co-op; it does not depend on campaign progress - only the campaign's missions use it for the story):
/// - 24 runtime terrain tiles around the scene terrain (~4 x 4 km, WorldPlan / WorldShape): Najd plain, cliff, red dunes,
///   wadi, oasis; Delta fields, river, canals, lagoon; 3-4 small procedural surface layers, low basemap distance,
///   one shared material; they blend into the scene terrain's edges and rise into a soft edge at the rim (plus an
///   invisible wall and a "turn back" message).
/// - a road network (WorldLayout): asphalt ring highway with exits, farm road from the market pad, asphalt / dirt
///   access roads to every place; roads are merged strips on flattened ground.
/// - places (town market, fuel station, dealership + workshop, silo / dairy / fodder / dry port in Najd, cotton gin /
///   rice mill / village souq / Damietta port on the Delta, neighbour farms with workers, farmland for sale) built
///   as merged meshes with a few box colliders, map icons and bilingual (EN / AR) signposts at the junctions.
/// - the truck sells at the selling point it is parked on (that point's prices), refuelling at the fuel station,
///   repairs at the workshop, places are discovered (fast travel unlocked) when you get near.
/// - performance: everything merged per material and static batched; places, labels, trees and workers further
///   than their view distance are switched off (no rendering, no Update); zone checks run 4x a second.
/// </summary>
[MazraaSystem(68)]
public partial class OpenWorld : MonoBehaviour
{
    public static OpenWorld Instance { get; private set; }
    /// <summary>The scene's own terrain (captured before the world tiles exist; Terrain.activeTerrain may be a tile later).</summary>
    public static Terrain CoreTerrain { get; private set; }
    /// <summary>Raised after the world was (re)built.</summary>
    public static event System.Action Built;

    public WorldLayout Layout { get; private set; }
    public WorldShape Shape { get; private set; }
    public string BuiltRegion { get; private set; } = "";
    public bool IsBuilt => Layout != null;
    /// <summary>World y of the scene terrain's base (layout heights are relative to it).</summary>
    public float BaseY { get; private set; }
    public readonly List<Terrain> Tiles = new List<Terrain>();
    public int HeightmapResolution { get; private set; }
    public int Trees { get; private set; }
    public int Signs { get; private set; }
    public readonly Dictionary<string, Transform> Places = new Dictionary<string, Transform>();
    public readonly List<GameObject> EdgeWalls = new List<GameObject>();
    /// <summary>The town's shops, people and cars (WorldTown.Populate), null before the world is built.</summary>
    public WorldTown.Info Town { get; private set; }
    /// <summary>Far clip the game cameras get while the open world exists. Beyond it the haze hides the land anyway, so the
    /// 4 km map costs the camera no more than the 2.4 km one did.</summary>
    public float ViewDistance => Layout != null ? viewByPreset[Mathf.Clamp(GraphicsEnhancer.Preset, 0, viewByPreset.Length - 1)] : 0f;
    private static readonly float[] viewByPreset = { 1700f, 2400f, 3600f, 4400f };   // High sees the ranges beyond the map: silhouettes only, everything with a cost has its own reach
    /// <summary>Haze cap in the open world (exponential density): the far rim and the town stay visible.</summary>
    public const float FogCap = 0.0012f;

    public const float SellRadius = 7.5f, FuelRadius = 12f, WorkshopRadius = 14f, DiscoverPad = 25f;
    public static float FuelPrice => DeliveryZone.FuelPricePerLitre;   // per litre, like the farm's loading bay

    private Transform root;
    private Vector3 start;
    private float tick, sellCooldown, refuelTimer, edgeWarned;
    private readonly List<(GameObject go, Vector3 c, float d)> culled = new List<(GameObject, Vector3, float)>();
    private readonly List<Object> owned = new List<Object>();   // runtime terrain data, layers, textures (destroyed on rebuild)

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        Instance = this;
        CoreTerrain = Terrain.activeTerrain;
        // Open the rim now, before the farm's systems place anything in their Start: lowering the berms at world build
        // (0.4 s later) left whatever stood on them (props, animals, parked implements) floating metres above the ground.
        try { WorldRim.Open(CoreTerrain); } catch (System.Exception e) { Debug.LogWarning("[OpenWorld] rim: " + e.Message); }
        var inputs = FindAnyObjectByType<StarterAssetsInputs>();
        start = inputs != null ? inputs.transform.position : transform.position;
    }

    private void Start()
    {
        GameEvents.RegionChanged += OnRegion;
        GameEvents.NewGameStarted += OnNewGame;
        DriveSurfaces.WorldSurface = SurfaceAt;
        Vehicle.WorkshopAt = AtWorkshop;
        PlaceActionSpot.GiveMaterial = (id, n) => { CraftStore.Add(id, Mathf.RoundToInt(n)); return true; };   // stone, gravel and bricks go to the builder's store
        ObjectiveMarker.TargetHooks.RemoveAll(h => h.Target is OpenWorld);   // a previous scene's world
        ObjectiveMarker.TargetHooks.Add(MissionTarget);
        Invoke(nameof(BuildWorld), 0.4f);   // after VehicleSpawner, FarmFields and the land office placed the farm
    }

    private void OnDestroy()
    {
        GameEvents.RegionChanged -= OnRegion;
        GameEvents.NewGameStarted -= OnNewGame;
        if (Instance != this) return;
        Instance = null;
        DriveSurfaces.WorldSurface = null;
        Vehicle.WorkshopAt = null;
        ObjectiveMarker.TargetHooks.Remove(MissionTarget);
        Clear();
    }

    private void OnRegion(string id) { if (IsBuilt && id != BuiltRegion) BuildWorld(); }

    private void OnNewGame()
    {
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            foreach (var d in WorldLayout.PoiDefs(region)) SaveData.DeleteKey(SeenKey(region, d.id));
            foreach (var d in WorldPlan.Places(region == "nile_delta")) SaveData.DeleteKey(SeenKey(region, d.id));
            foreach (var d in WorldPlan.Secrets(region == "nile_delta")) SaveData.DeleteKey(SecretKey(d.id));
        }
    }

    // ------------------------------------------------------------------ build

    private void Clear()
    {
        if (root != null) Destroy(root.gameObject);
        root = null;
        foreach (var o in owned) if (o != null) Destroy(o);
        owned.Clear(); Tiles.Clear(); tileRects.Clear(); culled.Clear(); Places.Clear(); Homes.Clear(); EdgeWalls.Clear(); TreeBases.Clear(); Town = null; Actions.Clear(); LampSpots.Clear(); PlaceTriangles.Clear(); Models = 0;
        Horizon = null; HorizonReach = 0f;
        GroundSnap.Invalidate();
        Layout = null;
        ClearStream();
    }

    /// <summary>Scene terrain rect (the playable area before the open world), like DesertDressing's map.</summary>
    public void CoreRect(out Vector3 min, out Vector3 max)
    {
        var t = CoreTerrain;
        if (t != null && t.terrainData != null) { min = t.transform.position; max = min + t.terrainData.size; }
        else { min = start - new Vector3(130f, 0f, 130f); max = start + new Vector3(130f, 0f, 190f); }
        min.y = max.y = 0f;
    }

    private float CoreHeight(Vector3 p) => CoreTerrain != null ? CoreTerrain.SampleHeight(new Vector3(p.x, 0f, p.z)) : 0f;

    /// <summary>
    /// World ground height at p (scene terrain inside it, the open world's ground outside). Outside the scene terrain
    /// it is the drawn tile height (the low-res heightmap), not the exact shape: props placed with it sit on what is
    /// rendered (the shape and the tile differ by up to ~1.5 m on dunes, which left trees and signs floating or sunk).
    /// </summary>
    public float GroundY(Vector3 p)
    {
        if (Shape == null || Layout == null || Layout.InCore(p)) return Build.GroundY(p);
        if (TileY(p, out float y)) return y;
        return BaseY + Shape.Final(p.x, p.z);
    }

    private struct TileRect { public float x0, x1, z0, z1, y; public Terrain t; }
    private readonly List<TileRect> tileRects = new List<TileRect>();   // (asking the engine for every tile's place cost seconds at world build)

    /// <summary>Height of the world tile under p as drawn (false outside every tile).</summary>
    private bool TileY(Vector3 p, out float y)
    {
        foreach (var r in tileRects)
            if (p.x >= r.x0 && p.x <= r.x1 && p.z >= r.z0 && p.z <= r.z1 && r.t != null) { y = r.t.SampleHeight(p) + r.y; return true; }
        y = 0f;
        return false;
    }

    public Vector3 OnGround(Vector3 p, float lift = 0f) => new Vector3(p.x, GroundY(p) + lift, p.z);

    public void BuildWorld()
    {
        Clear();
        SponsorWorld.Clear();
        string region = Regions.CurrentId;
        BuiltRegion = region;
        BaseY = CoreTerrain != null ? CoreTerrain.transform.position.y : 0f;
        WorldRim.Open(CoreTerrain);   // ease the scene terrain's berms down to the farm level (before the tiles read its edges)
        CoreRect(out var cmin, out var cmax);
        root = new GameObject("Open World").transform;
        root.SetParent(transform, false);
        try
        {
            Shape = new WorldShape(region, cmin, cmax, CoreHeight);
            Vector3 pad = DeliveryZone.Market != null ? DeliveryZone.Market.transform.position : start + Vector3.forward * 60f;
            if (FarmPlan.On) pad = Build.OnGround(FarmPlan.Flat("gate"));   // the farm road ends at the gate
            Layout = WorldLayout.Create(region, cmin, cmax, pad, Obstacles(), CoreHeight, Shape.Raw);
            Shape.AddFeatures(Layout); SetSeason();
            BuildTerrain();
            BuildWater();
            GroundSnap.Invalidate();   // the new tiles count for GroundSnap / Build.GroundY right away
            BuildRoads();
            BuildPlaces();
            BuildSigns();
            SponsorWorld.BuildBoards(this, root);   // roadside boards first: trees and fields keep clear of them
            BuildScenery();
            BuildFields();
            BuildEdge();
            BuildHorizon();
            BuildSpots();
            BuildRailway();
        }
        catch (System.Exception e) { Debug.LogWarning("[OpenWorld] " + e); }
        Minimap.MaxFullRange = Layout != null ? Layout.Half + 60f : 400f;
        VehicleObstacles.OpenGates();   // a gate wherever the farm road crosses a scene fence
        EnsureView();
        tick = 0f;
        Built?.Invoke();
    }

    private List<WorldLayout.Obstacle> Obstacles()
    {
        var list = new List<WorldLayout.Obstacle> { new WorldLayout.Obstacle(start, 10f) };
        var ff = FarmFields.Instance;
        if (ff != null) foreach (var f in ff.Fields) if (f.source != "world" && !f.source.StartsWith("world:")) list.Add(new WorldLayout.Obstacle(f.center, Mathf.Max(f.width, f.depth) * 0.75f + 2f));
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) list.Add(new WorldLayout.Obstacle(g.transform.position, 18f));
        if (AnimalPen.Instance != null) list.Add(new WorldLayout.Obstacle(AnimalPen.Instance.transform.position, 14f));
        if (DeliveryZone.LoadingBay != null) list.Add(new WorldLayout.Obstacle(DeliveryZone.LoadingBay.transform.position, 10f));
        foreach (var s in FindObjectsByType<ShopStall>(FindObjectsSortMode.None)) list.Add(new WorldLayout.Obstacle(s.transform.position, 4f));
        return list;
    }

    // ------------------------------------------------------------------ terrain tiles

    private Vector3 eye;   // the camera when it is far from the player, else the player
    private TerrainLayer[] layers;

    private void BuildTerrain()
    {
        var look = Regions.Look;
        Color ground = RegionLook.C(look.ground, DesertDressing.SandColor);
        var colors = Shape.LayerColors(ground);
        layers = new TerrainLayer[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            // Najd: the same sand / rock / gravel as the farm's own terrain, so the two grounds meet without a colour edge
            // (the flat-colour world next to the textured farm showed the stepped outline of the farm terrain)
            var same = Shape.Delta ? GroundLook.Layer(i == 1 ? LookMat.Soil : i == 3 ? LookMat.Gravel : LookMat.Grass) : GroundLook.Layer(i == 1 ? LookMat.Rock : i == 2 ? LookMat.Gravel : LookMat.Sand);
            if (!Shape.Delta && i == 3) same = GroundLook.Variation(Biome.Desert) ?? same;   // ochre sand of the dunes and of the soft patches everywhere (shared with the farm terrain)
            if (same != null)
            {
                // Delta: 2 = ripening strips, 3 = the grey-brown dust of roads and yards (GroundEdge.Dust)
                Vector4? tint = Shape.Delta && i == 2 ? new Vector4(1f, 0.92f, 0.55f, 1f) : Shape.Delta && i == 3 ? new Vector4(0.5f, 0.6f, 0.64f, 1f) : (Vector4?)null;
                if (tint.HasValue)
                {   // the same texture in another colour: red sands, ripening fields
                    same = new TerrainLayer { name = same.name + " tinted " + i, diffuseTexture = same.diffuseTexture, normalMapTexture = same.normalMapTexture, maskMapTexture = same.maskMapTexture, normalScale = same.normalScale,
                        tileSize = same.tileSize, metallic = same.metallic, smoothness = same.smoothness, diffuseRemapMin = same.diffuseRemapMin, diffuseRemapMax = tint.Value, maskMapRemapMin = same.maskMapRemapMin, maskMapRemapMax = same.maskMapRemapMax };
                    owned.Add(same);
                }
                layers[i] = same; continue;
            }
            var tex = NoiseTexture(colors[i], 64, i * 17 + 3);
            owned.Add(tex);
            var tl = new TerrainLayer { diffuseTexture = tex, tileSize = new Vector2(8f, 8f) };
            tl.name = "World layer " + i;
            owned.Add(tl);
            layers[i] = tl;
        }
        // ~4 m per height sample (roads and pads are flattened wider than that) and ~4 m per surface texel: about
        // 3 MB of heights and 6 MB of surface for the whole world, filled on worker threads behind the loading screen.
        HeightmapResolution = 257;
        int alphaRes = GraphicsEnhancer.Preset == GraphicsEnhancer.PresetLow ? 128 : 256;
        var L = Layout;
        float h = L.Half, cx = L.Center.x, cz = L.Center.z;
        float[] xs = { cx - h, cx - h * 0.5f, L.CoreMin.x, L.CoreMax.x, cx + h * 0.5f, cx + h };
        float[] zs = { cz - h, cz - h * 0.5f, L.CoreMin.z, L.CoreMax.z, cz + h * 0.5f, cz + h };
        var grid = new Terrain[5, 5];
        var tilesRoot = new GameObject("Terrain Tiles").transform;
        tilesRoot.SetParent(root, false);
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 5; j++)
            {
                if (i == 2 && j == 2) continue;   // the scene's own terrain
                grid[i, j] = Tile(tilesRoot, xs[i], zs[j], xs[i + 1] - xs[i], zs[j + 1] - zs[j], HeightmapResolution, alphaRes, i * 5 + j);
            }
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 5; j++)
            {
                var t = grid[i, j];
                if (t == null) continue;
                t.SetNeighbors(i > 0 ? grid[i - 1, j] : null, j < 4 ? grid[i, j + 1] : null, i < 4 ? grid[i + 1, j] : null, j > 0 ? grid[i, j - 1] : null);
            }
    }

    private Terrain Tile(Transform parent, float x0, float z0, float w, float l, int res, int alphaRes, int index)
    {
        var td = new TerrainData();
        td.heightmapResolution = res;
        td.size = new Vector3(w, WorldShape.Range, l);
        var hs = new float[res, res];
        float sx = w / (res - 1), sz = l / (res - 1);
        System.Threading.Tasks.Parallel.For(0, res, iz =>
        {
            float z = z0 + iz * sz;
            for (int ix = 0; ix < res; ix++)
                hs[iz, ix] = Mathf.Clamp01((Shape.Final(x0 + ix * sx, z) - WorldShape.MinH) / WorldShape.Range);
        });
        td.SetHeights(0, 0, hs);
        td.baseMapResolution = Mathf.Max(32, alphaRes);
        td.alphamapResolution = alphaRes;
        td.terrainLayers = layers;
        var al = new float[alphaRes, alphaRes, layers.Length];
        System.Threading.Tasks.Parallel.For(0, alphaRes, az =>
        {
            var wt = new float[layers.Length];
            for (int ax = 0; ax < alphaRes; ax++)
            {
                float u = (ax + 0.5f) / alphaRes, v = (az + 0.5f) / alphaRes;
                int hx = Mathf.Clamp(Mathf.RoundToInt(u * (res - 1)), 1, res - 2), hz = Mathf.Clamp(Mathf.RoundToInt(v * (res - 1)), 1, res - 2);
                float gx = (hs[hz, hx + 1] - hs[hz, hx - 1]) * WorldShape.Range / (2f * sx), gz = (hs[hz + 1, hx] - hs[hz - 1, hx]) * WorldShape.Range / (2f * sz);
                Shape.Weights(x0 + u * w, z0 + v * l, Mathf.Sqrt(gx * gx + gz * gz), wt);
                for (int k = 0; k < wt.Length; k++) al[az, ax, k] = wt[k];
            }
        });
        if (!Shape.Delta) GroundLook.Soften(al, 1);   // Najd: sand, rock, gravel and red dunes meet in a soft band, not in texel stairs (the Delta keeps its sharp field strips)
        td.SetAlphamaps(0, 0, al);
        owned.Add(td);
        var go = Terrain.CreateTerrainGameObject(td);
        go.name = "World Tile " + index;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(x0, BaseY + WorldShape.MinH, z0);
        var t = go.GetComponent<Terrain>();
        if (CoreTerrain != null && CoreTerrain.materialTemplate != null) t.materialTemplate = CoreTerrain.materialTemplate;
        t.drawTreesAndFoliage = false;
        GraphicsEnhancer.ConfigureTerrain(t); t.heightmapPixelError = Mathf.Min(t.heightmapPixelError, GraphicsEnhancer.Preset <= GraphicsEnhancer.PresetLow ? 3f : 1.5f);   // pixel error / basemap distance of the preset (fine LOD: no cracks at the seams)
        t.drawInstanced = true;
        t.allowAutoConnect = false;
        t.groupingID = 7177;
        Tiles.Add(t); tileRects.Add(new TileRect { x0 = x0, x1 = x0 + w, z0 = z0, z1 = z0 + l, y = BaseY + WorldShape.MinH, t = t });
        return t;
    }

    /// <summary>Small tiling texture of a colour with grain (64 x 64 RGBA = 16 KB, mipmapped).</summary>
    private static Texture2D NoiseTexture(Color c, int size, int seed)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.name = "World ground " + seed;
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[size * size];
        var rnd = new System.Random(seed);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0.9f + 0.12f * Mathf.PerlinNoise(x * 0.17f + seed, y * 0.17f) + 0.06f * (float)(rnd.NextDouble() - 0.5);
                px[y * size + x] = new Color(c.r * n, c.g * n, c.b * n, 1f);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------------ roads

    /// <summary>Lift of the carriageway above the ground / of its shoulder edges (just under it, so no seam shows).</summary>
    public const float RoadLift = 0.06f, ShoulderLift = -0.03f, RoadSampleStep = 2f;

    /// <summary>Height of the rendered ground at p: the terrain tile (or the scene terrain) under it, as drawn.</summary>
    public float TerrainY(Vector3 p)
    {
        if (Layout != null && Layout.InCore(p) && CoreTerrain != null) return CoreTerrain.SampleHeight(p) + CoreTerrain.transform.position.y;
        if (TileY(p, out float y)) return y;
        if (Layout != null && !Layout.InCore(p) && Shape != null) return BaseY + Shape.Final(p.x, p.z);   // beyond the tiles: not the clamped scene terrain
        if (CoreTerrain != null) return CoreTerrain.SampleHeight(p) + CoreTerrain.transform.position.y;
        return GroundY(p);
    }

    /// <summary>Road surface height at a point of the carriageway (what the road mesh is built from).</summary>
    public float RoadSurfaceY(Vector3 p) => TerrainY(p) + RoadLift;

    /// <summary>What the wheels are on in the open world (null inside the scene terrain: the farm's own rules).</summary>
    public DriveSurface? SurfaceAt(Vector3 p)
    {
        if (Layout == null) return null;
        if (Layout.InCore(p))
        {
            foreach (var road in Layout.Roads)
                if (road.inCore) for (int i = 0; i + 1 < road.path.Count; i++) if (WorldShape.Seg(p, road.path[i], road.path[i + 1], out _) < road.width * 0.5f + 0.5f) return DriveSurface.Asphalt;
            return null;
        }
        float d = Shape.RoadDistance(p, out bool asphalt, out float half);
        if (d <= half + WorldLayout.Shoulder) return asphalt ? DriveSurface.Asphalt : DriveSurface.DirtRoad;
        var town = Layout.Poi("town");
        if (town != null && Flat(p - town.pos).magnitude < WorldTown.Extent * 1.42f) return DriveSurface.Asphalt;   // paved streets
        foreach (var poi in Layout.Pois)
            if (poi.kind != PoiKind.Farm && poi.kind != PoiKind.Neighbour && poi.kind != PoiKind.Land && Flat(p - poi.pos).magnitude < poi.radius * 0.6f) return DriveSurface.DirtRoad;
        return Layout.Delta ? DriveSurface.Field : DriveSurface.Sand;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Is any world road (the farm road on the scene terrain included) within r of p?</summary>
    public bool RoadNear(Vector3 p, float r)
    {
        if (Layout == null) return false;
        p.y = 0f;
        foreach (var road in Layout.Roads)
        {
            if (!road.inCore) continue;
            for (int i = 0; i + 1 < road.path.Count; i++) if (WorldShape.Seg(p, road.path[i], road.path[i + 1], out _) < r + road.width * 0.5f) return true;
        }
        if (Layout.InCore(p, -1f)) return false;
        return Shape.RoadDistance(p, out _, out float half) < r + half;
    }

    // ------------------------------------------------------------------ places

    private Vector3 W(Vector3 layoutPos) => new Vector3(layoutPos.x, BaseY + layoutPos.y, layoutPos.z);

    private void BuildPlaces()
    {
        var places = new GameObject("Places").transform;
        places.SetParent(root, false);
        int seed = 1;
        foreach (var p in Layout.Pois)
        {
            if (p.kind == PoiKind.Farm) continue;
            var go = new GameObject("Place " + p.id);
            go.transform.SetParent(places, false);
            go.transform.SetPositionAndRotation(W(p.pos), Quaternion.Euler(0f, p.yaw, 0f));
            Places[p.id] = go.transform;
            // meshes (world space, relative to the place)
            var m = new WorldMesh();
            var cols = new List<WorldCollider>();
            var local = new WorldPoi { kind = p.kind, pos = Vector3.zero, yaw = 0f, radius = p.radius, sellPoint = p.sellPoint, color = p.color };
            if (p.parcel != null) local.parcel = new LandParcel { rows = p.parcel.rows, cols = p.parcel.cols, plotSize = p.parcel.plotSize, gap = p.parcel.gap, center = Vector3.zero, rot = Quaternion.identity };
            local.mapPos = p.pos; local.mapYaw = p.yaw; local.mapCentre = Layout.Center;
            local.doors = new List<Vector3>(); local.homes = new List<Vector3>(); Transform gt = go.transform;
            local.mapGround = q => GroundY(gt.TransformPoint(q)) - gt.position.y;
            List<Vector3> lamps = null; var models = new List<PlaceModel>();
            SponsorWorld.Begin();
            if (WorldPlaces.Makes(p.kind)) lamps = WorldPlaces.Build(m, cols, local, Layout.Delta, seed++ * 7919, models);
            else WorldBuildings.Build(m, cols, local, Layout.Delta, seed++ * 7919);
            if (lamps != null) foreach (var l in lamps) LampSpots.Add(gt.TransformPoint(l));
            PlaceTriangles[p.id] = m.Triangles;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            WorldSolids.Fill(m, cols, local.mapGround, local.doors, q => OnRoad(gt.TransformPoint(q)));
            m.Emit(visual.transform, p.id, true);
            Colliders(visual, cols);
            if (p.kind == PoiKind.RedDunes) FxSource.Add(visual.transform, FxSourceKind.CampFire, WorldPlaces.CampFireSpot, 1.3f);
            Models += PlaceModel.SpawnAll(visual.transform, models);
            float view = p.kind == PoiKind.Town || p.kind == PoiKind.Port ? 1400f : p.kind == PoiKind.Land ? 450f : Landmark(p.kind) ? 2600f : 900f;
            culled.Add((visual, go.transform.position, view));
            var brands = new GameObject("Sponsors"); brands.transform.SetParent(go.transform, false);
            if (SponsorWorld.Emit(brands.transform) > 0) culled.Add((brands, go.transform.position, p.radius + 320f)); else Destroy(brands);
            if (p.kind == PoiKind.Town) Town = WorldTown.Populate(this, go.transform, p, Layout.Delta, culled);
            // name: painted on the building where it has a front for it, else a label over the place
            if (NameBoard(go.transform, p)) { }
            else if (p.kind != PoiKind.Land && p.kind != PoiKind.Town)
            {
                // a road board where the lane reaches the place (the name hung 16 m up in the air over it)
                var label = new GameObject("Name"); label.transform.SetParent(go.transform, false);
                PlaceSign(label.transform, p);
                culled.Add((label, go.transform.position, 320f));
            }
            // map icon (on the place's root: never switched off)
            var icon = MinimapIcon.Add(go, MinimapIconKind.Custom, p.color, p.letter, p.kind == PoiKind.Neighbour ? 15f : 20f);
            BuildActions(go.transform, p);
            if (icon != null) icon.showOnMinimap = true;
            Life(go.transform, p, local.doors, cols);
            if (p.kind == PoiKind.Town && Town != null && Town.plan != null) foreach (var l in Town.plan.lots) if (l.use == WorldTown.Use.House) { Vector3 dp = l.P(l.doorX, 0f, l.d * 0.5f); local.homes.Add(new Vector3(dp.x, l.yaw, dp.z)); }
            AddHomes(go.transform, p.id, local.homes);
        }
        BuildStations(places);
        // land parcels: signs and plots
        if (WorldLand.Instance != null) WorldLand.Instance.Apply(this);
    }

    // The name on a building's front, facing the road (+z): x, middle height, z of the board's face, width. own = the board is made here, else the shed has one (9 x 1 m).
    private static Vector4 Board(PoiKind k, out bool own)
    {
        own = false;
        switch (k)
        {
            case PoiKind.Silo: own = true; return new Vector4(0f, 9.4f, -13.6f, 5f);
            case PoiKind.Gin: return new Vector4(-2f, 6.75f, -11.24f, 9f);
            case PoiKind.Port: return new Vector4(-17f, 8.35f, -18.24f, 9f);
            case PoiKind.RiceMill: own = true; return new Vector4(-5f, 7.05f, -11.1f, 9f);
            default: return Vector4.zero;
        }
    }
    private bool NameBoard(Transform place, WorldPoi p)
    {
        var b = Board(p.kind, out bool own); if (b.w <= 0f) return false;
        var holder = new GameObject("Name board").transform; holder.SetParent(place, false); holder.localPosition = new Vector3(b.x, b.y, b.z); holder.localRotation = Quaternion.Euler(0f, 180f, 0f);
        float wide = b.w, tall = own ? 1.7f : 1f;
        if (own)
        {
            var paint = Build.Mat(new Color(0.15f, 0.3f, 0.36f), 0.3f); foreach (var s in new[] { new Vector3(wide, 1.7f, 0.1f), new Vector3(wide + 0.2f, 1.9f, 0.06f) })
            { var g = Build.Part(PrimitiveType.Cube, holder, new Vector3(0f, 0f, s.x > wide ? 0.09f : 0.05f), s, s.x > wide ? Build.Mat(new Color(0.8f, 0.76f, 0.66f), 0.3f) : paint, "Board"); var col = g.GetComponent<Collider>(); if (col != null) Destroy(col); }
        }
        if (p.kind == PoiKind.Silo) foreach (float s in new[] { -1.6f, 1.6f }) Build.Part(PrimitiveType.Cube, holder, new Vector3(s, 0f, 0.45f), new Vector3(0.12f, 0.12f, 0.7f), Build.Mat(new Color(0.42f, 0.43f, 0.45f), 0.3f), "Arm");   // to the round wall behind
        SignBoard.Paint(holder, Vector3.zero, Quaternion.identity, wide, tall, 0f, () => p.nameEn, () => Loc.Of(p.nameAr), Color.white, false);
        culled.Add((holder.gameObject, place.position, 260f));
        return true;
    }

    /// <summary>Triangles of each place's merged mesh (budget tests).</summary>
    /// <summary>Finished models standing in the places (houses, vehicles, trees).</summary>
    public int Models { get; private set; }
    public readonly Dictionary<string, int> PlaceTriangles = new Dictionary<string, int>();
    /// <summary>Every lamp of the places (world positions): WorldLamps lights the nearest at night.</summary>
    public readonly List<Vector3> LampSpots = new List<Vector3>();
    /// <summary>Places whose silhouette is seen from far away.</summary>
    private static bool Landmark(PoiKind k) => k == PoiKind.Marqab || k == PoiKind.Barrage || k == PoiKind.BrickKiln || k == PoiKind.SugarFactory;

    /// <summary>Green board on two posts beside the lane into a place, read by who drives in; both languages.</summary>
    private void PlaceSign(Transform holder, WorldPoi p)
    {
        const float wide = 3.2f, tall = 1.1f, foot = 1.4f;
        Vector3 inn = Flat(p.pos - p.gate); inn = inn.sqrMagnitude > 0.01f ? inn.normalized : Vector3.forward;
        Vector3 at = p.gate + Vector3.Cross(Vector3.up, inn) * 5.5f; bool found = false;
        var road = Layout.Roads.Find(r => r.name == "poi:" + p.id);
        if (road != null)
        {   // walk out along the lane to the first spot past the place's own ground with room at the verge
            bool fromStart = Flat(road.path[0] - p.pos).sqrMagnitude < Flat(road.path[road.path.Count - 1] - p.pos).sqrMagnitude; int n = road.path.Count;
            for (int i = 1; i + 1 < n && !found; i++)
            {
                int k = fromStart ? i : n - 1 - i; Vector3 c = road.path[k], d = Flat(road.path[fromStart ? k - 1 : k + 1] - road.path[fromStart ? k + 1 : k - 1]);
                if (d.sqrMagnitude < 0.01f || Flat(c - p.pos).magnitude < p.radius * 0.7f) continue;
                d = d.normalized; Vector3 right = Vector3.Cross(Vector3.up, d);
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 q = c + right * (s * (road.width * 0.5f + WorldLayout.Shoulder + 2.4f));
                    if (Shape.RoadDistance(q, out _, out float half) < half + 2f || Shape.CanalDistance(q.x, q.z) < 4f || SponsorWorld.NearBoard(q, SponsorWorld.BoardClear)) continue;
                    at = q; inn = d; found = true; break;
                }
            }
        }
        at = OnGround(at); holder.SetPositionAndRotation(at, Quaternion.LookRotation(inn));
        var steel = Build.Mat(new Color(0.55f, 0.56f, 0.58f), 0.3f, 0.4f);
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (wide * 0.5f + 0.06f), g = Mathf.Min(0f, GroundY(at + holder.right * x) - at.y) - 0.3f;
            var post = Build.Part(PrimitiveType.Cube, holder, new Vector3(x, (g + foot + tall + 0.1f) * 0.5f, 0f), new Vector3(0.12f, foot + tall + 0.1f - g, 0.12f), steel, "Post");
            post.AddComponent<BoxCollider>(); post.layer = DesertProps.PropLayer;
        }
        Build.Part(PrimitiveType.Cube, holder, new Vector3(0f, foot + tall * 0.5f, 0f), new Vector3(wide, tall, 0.08f), Build.Mat(new Color(0.12f, 0.42f, 0.25f), 0.3f), "Board");
        SignBoard.Paint(holder, new Vector3(0f, foot + tall * 0.5f, 0f), Quaternion.identity, wide, tall, 0.08f, () => p.nameEn, () => Loc.Of(p.nameAr), Color.white, true);
    }

    // ------------------------------------------------------------------ signposts (EN + AR)

    private void BuildSigns()
    {
        var signs = new GameObject("Signposts").transform;
        signs.SetParent(root, false);
        var m = new WorldMesh();
        var post = new Color(0.55f, 0.56f, 0.58f);
        var board = new Color(0.12f, 0.42f, 0.25f);   // green road signs
        Signs = 0;
        for (int ni = 0; ni < Layout.Nodes.Count; ni++)
        {
            var node = Layout.Nodes[ni];
            if (!node.sign) continue;
            var targets = SignLines(ni);
            if (targets.Count == 0) continue;
            // beside the road, turned to the junction: read by everyone who comes to it, on both faces
            Vector3 side = Vector3.Cross(Vector3.up, targets[0].dir);
            const float wide = 3.6f; Vector3 at = OnGround(SignSpot(node.pos, side * 7.5f - targets[0].dir * 3f, wide * 0.5f + 0.2f)), look = Flat(at - node.pos).normalized; float tall = 0.4f + 0.55f * targets.Count, foot = 1.9f;
            var rot = Quaternion.LookRotation(look); Vector3 right = rot * Vector3.right;
            foreach (float s in new[] { -1f, 1f })
            {   // a post at each end, so none stands before the words; each on its own ground
                Vector3 q = at + right * (s * (wide * 0.5f + 0.07f)); float g = Mathf.Min(GroundY(q), at.y) - 0.3f;
                m.Box(new Vector3(q.x, g, q.z), new Vector3(0.14f, at.y + foot + tall + 0.1f - g, 0.14f), rot, post);
            }
            m.Box(at + Vector3.up * foot, new Vector3(wide, tall, 0.1f), rot, board);
            var holder = new GameObject("Sign " + ni);
            holder.transform.SetParent(signs, false);
            holder.transform.SetPositionAndRotation(at, rot);
            var ens = new string[targets.Count]; var names = new string[targets.Count]; var kms = new string[targets.Count];
            for (int k = 0; k < names.Length; k++) { ens[k] = targets[k].Item1.nameEn; names[k] = targets[k].Item1.nameAr; kms[k] = Mathf.Max(0.1f, targets[k].Item3 / 1000f).ToString("0.0"); }
            SignBoard.Paint(holder.transform, new Vector3(0f, foot + tall * 0.5f, 0f), Quaternion.identity, wide, tall, 0.1f, () => Loc.IsArabic ? ArabicShaper.Shape(RoadLines(names, kms)) : EnglishLines(ens, kms), null, Color.white, true).Sized(SignBoard.RoadSize);
            culled.Add((holder.gameObject, at, 140f));
            Signs++;
        }
        var go = new GameObject("Signpost meshes");
        go.transform.SetParent(signs, false);
        var cols = new List<WorldCollider>(); WorldSolids.Fill(m, cols, TerrainY, null, OnRoad);
        m.Emit(go.transform, "Signpost", true);
        if (!Rp.ResidentDrawer) StaticBatchingUtility.Combine(go); Colliders(go, cols);
    }

    /// <summary>The nearest place round a junction where a board that faces it stands clear of every road (7.5 m beside one road was often in the middle of the next).</summary>
    private Vector3 SignSpot(Vector3 node, Vector3 wish, float reach)
    {
        for (float r = wish.magnitude; r < 26f; r += 1.5f)
            for (int k = 0; k < 24; k++)
            {
                float turn = (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 15f; Vector3 dir = Quaternion.Euler(0f, turn, 0f) * wish.normalized, p = node + dir * r, right = Vector3.Cross(Vector3.up, dir); bool free = true;
                for (int i = -1; i <= 1 && free; i++) { Vector3 q = p + right * (i * reach); free = Shape.RoadDistance(q, out _, out float half) > half + 0.9f && Shape.CanalDistance(q.x, q.z) > 2.5f; }
                if (free) return p;
            }
        return node + wish;
    }

    private static string EnglishLines(string[] names, string[] kms)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < names.Length; i++) { if (i > 0) sb.Append('\n'); sb.Append(names[i]).Append("  ").Append(kms[i]).Append(" km"); }
        return sb.ToString();
    }

    private static string RoadLines(string[] names, string[] kms)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < names.Length; i++) { if (i > 0) sb.Append('\n'); sb.Append(Loc.Of(names[i])).Append("  ").Append(kms[i]).Append(' ').Append("كم"); }
        return sb.ToString();
    }

    /// <summary>What a signpost at this node lists: the branch destinations; the farm gate lists every service place by road.</summary>
    public List<(WorldPoi poi, Vector3 dir, float metres)> SignLines(int node)
    {
        var L = Layout;
        var list = new List<(WorldPoi, Vector3, float)>();
        foreach (var t in L.SignTargets(node)) if (t.poi.kind != PoiKind.Land) list.Add(t);
        var farm = L.Pois[L.FarmPoi];
        bool gate = false;
        foreach (int ri in L.Nodes[node].roads) if (L.Roads[ri].inCore) gate = true;
        if (gate)
        {
            list.Clear();
            Vector3 dir = Flat(L.Nodes[node].pos - farm.pos).normalized;
            foreach (var p in L.Pois)
            {
                if (p.kind == PoiKind.Farm || p.kind == PoiKind.Land || p.kind == PoiKind.Neighbour) continue;
                list.Add((p, dir, L.RoadDistance(node, p.node)));
            }
            list.Sort((a, b) => a.Item3.CompareTo(b.Item3));
            if (list.Count > 5) list.RemoveRange(5, list.Count - 5);
        }
        return list;
    }

    // ------------------------------------------------------------------ trees, oasis, canals

    /// <summary>Foot of a tree / shrub: the lowest drawn ground under its trunk (radius r) minus a few cm, so no side floats on a slope.</summary>
    public Vector3 Base(Vector3 p, float r)
    {
        float y = GroundY(p);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f;
            y = Mathf.Min(y, GroundY(new Vector3(p.x + Mathf.Sin(a) * r, 0f, p.z + Mathf.Cos(a) * r)));
        }
        TreeBases.Add(new Vector3(p.x, y - 0.05f, p.z));
        return new Vector3(p.x, y - 0.05f, p.z);
    }

    /// <summary>Where every open-world tree / shrub / palm was planted (tests: on the drawn ground).</summary>
    public readonly List<Vector3> TreeBases = new List<Vector3>();

    private readonly HashSet<long> treeCells = new HashSet<long>(); private int treeCount;
    /// <summary>Does a planted tree stand within about 2 m of p? (things that are strewn about later keep off the trunks)</summary>
    public bool TreeNear(Vector3 p)
    {
        if (treeCount != TreeBases.Count) { treeCells.Clear(); treeCount = TreeBases.Count; foreach (var t in TreeBases) treeCells.Add(((long)Mathf.FloorToInt(t.x / 2f) << 32) ^ (uint)Mathf.FloorToInt(t.z / 2f)); }
        int x = Mathf.FloorToInt(p.x / 2f), z = Mathf.FloorToInt(p.z / 2f);
        for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) if (treeCells.Contains(((long)(x + i) << 32) ^ (uint)(z + k))) return true;
        return false;
    }

    /// <summary>Open ground for a prop: in the world, off the scene terrain, roads, places and canals.</summary>
    public bool DryOpenGround(Vector3 p, float r)
    {
        var L = Layout; var S = Shape;
        if (L == null || !L.InWorld(p, 20f) || S.CoreDistance(p.x, p.z) < 10f) return false;
        if (S.CanalDistance(p.x, p.z) < 4f + r || SponsorWorld.NearBoard(p, SponsorWorld.BoardClear + r)) return false;
        if (S.PondRadius > 0f && Flat(p - S.Pond).magnitude < S.PondRadius + 2f) return false;
        foreach (var q in S.Pools) if (Flat(p - q.c).magnitude < q.r + 3f) return false;
        return true;
    }

    public bool FreeSpot(Vector3 p, float r)
    {
        var L = Layout; var S = Shape;
        if (L == null || !L.InWorld(p, 20f) || S.CoreDistance(p.x, p.z) < 25f + r) return false;
        if (S.RoadDistance(p, out _, out float half) < half + 5f + r) return false;
        foreach (var poi in L.Pois) if (Flat(p - poi.pos).magnitude < poi.radius + 10f + r) return false;
        foreach (var f in L.Fuels) if (Flat(p - f.pos).magnitude < FuelStations.PadRadius + 4f + r) return false;
        if (S.CanalDistance(p.x, p.z) < 6f + r || SponsorWorld.NearBoard(p, SponsorWorld.BoardClear + r)) return false;
        if (S.PondRadius > 0f && Flat(p - S.Pond).magnitude < S.PondRadius + 2f) return false;
        foreach (var q in S.Pools) if (Flat(p - q.c).magnitude < q.r + 3f) return false;
        foreach (var q in WorldPlan.Pads(L.Delta)) if (Flat(p - L.Center - new Vector3(q.x, 0f, q.y)).magnitude < q.z + r) return false;
        return true;
    }

    // ------------------------------------------------------------------ soft edge

    private void BuildEdge()
    {
        var L = Layout;
        var edge = new GameObject("World Edge");
        edge.transform.SetParent(root, false);
        edge.layer = DesertProps.PropLayer;
        float h = 400f, t = 10f, s = L.Half * 2f + t * 2f;
        Vector3 c = new Vector3(L.Center.x, BaseY, L.Center.z);
        var offs = new[] { new Vector3(L.Half + t * 0.5f, 0f, 0f), new Vector3(-L.Half - t * 0.5f, 0f, 0f), new Vector3(0f, 0f, L.Half + t * 0.5f), new Vector3(0f, 0f, -L.Half - t * 0.5f) };
        var sizes = new[] { new Vector3(t, h, s), new Vector3(t, h, s), new Vector3(s, h, t), new Vector3(s, h, t) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 off = offs[i], size = sizes[i];
            var wall = new GameObject("Edge wall");
            wall.layer = DesertProps.PropLayer;
            wall.transform.SetParent(edge.transform, false);
            wall.transform.position = c + off;
            var bc = wall.AddComponent<BoxCollider>();
            bc.size = size; bc.center = Vector3.zero;
            EdgeWalls.Add(wall);
        }
    }

    // ------------------------------------------------------------------ horizon skirt and seams

    /// <summary>The low-detail ground ring around the world (null before the world is built).</summary>
    public GameObject Horizon { get; private set; }
    /// <summary>How far past the world's edge the horizon ground reaches (m).</summary>
    public float HorizonReach { get; private set; }
    public const float HorizonDistance = 3600f;

    /// <summary>
    /// Ground all the way to the horizon: a ring of plain desert (or fields) from just under the world's rim out to
    /// HorizonDistance past it, so no camera sees the void beyond the 24 tiles; and a skirt hanging under the scene
    /// terrain's edge, which hides the cracks where its finer heightmap meets the coarser tiles at a distance.
    /// </summary>
    private void BuildHorizon()
    {
        var L = Layout;
        Color ground = Shape.LayerColors(RegionLook.C(Regions.Look.ground, DesertDressing.SandColor))[0];
        if (!Shape.Delta && LookLibrary.IsTextured(LookMat.Sand)) ground = LookLibrary.AverageColor(LookMat.Sand);   // the tiles wear the sand texture
        var mat = WorldMesh.Mat(ground * 0.97f, 0.05f);
        var m = new WorldMesh();
        const int n = 256;   // a multiple of 8: the square's corners are exact samples
        float[] reach = { -2f, 150f, 600f, HorizonDistance };
        var loops = new Vector3[reach.Length][];
        float rimSum = 0f;
        var rim = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Dir(i, n);
            Vector3 q = L.Center + d * ((L.Half - 2f) / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)));
            rim[i] = TerrainY(q);
            rimSum += rim[i] - BaseY;
        }
        float rimAvg = rimSum / n;
        for (int k = 0; k < reach.Length; k++)
        {
            loops[k] = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Dir(i, n);
                Vector3 q = L.Center + d * ((L.Half + reach[k]) / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)));
                float y = k == 0 ? rim[i] - 0.4f                                   // tucked under the tile's last row
                    : k == 1 ? rim[i] - 1.5f                                       // the rim carries on a little
                    : k == 2 ? BaseY + Mathf.Lerp(rim[i] - BaseY, rimAvg, 0.6f) * 0.7f
                    : BaseY + rimAvg * 0.35f;                                      // far plain, under the haze
                loops[k][i] = new Vector3(q.x, y, q.z);
            }
        }
        // the far plain is patched: darker gravel pans and pale sand in the desert, fields of different crops on the Delta
        var tones = new Material[4]; tones[0] = mat;
        Color[] tint = Shape.Delta ? new[] { new Color(0.72f, 1.02f, 0.6f), new Color(1.22f, 1.12f, 0.7f), new Color(0.8f, 0.72f, 0.66f) }
                                   : new[] { new Color(0.86f, 0.83f, 0.8f), new Color(1.08f, 1.06f, 1.02f), new Color(0.94f, 0.85f, 0.76f) };
        for (int t = 0; t < 3; t++) tones[t + 1] = WorldMesh.Mat(ground * tint[t] * 0.97f, 0.05f);
        int[] bands = { 3, 6, 6 };
        for (int k = 0; k + 1 < reach.Length; k++)
            for (int b = 0; b < bands[k]; b++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n; float u = b / (float)bands[k], v = (b + 1f) / bands[k];
                    Vector3 a = Vector3.Lerp(loops[k][i], loops[k + 1][i], u), q = Vector3.Lerp(loops[k][i], loops[k + 1][i], v),
                            r = Vector3.Lerp(loops[k][j], loops[k + 1][j], v), s = Vector3.Lerp(loops[k][j], loops[k + 1][j], u);
                    float noise = Mathf.PerlinNoise(a.x * 0.011f + 31f, a.z * 0.011f + 17f);
                    int t = k == 0 && b == 0 ? 0 : noise < 0.36f ? 1 : noise > 0.64f ? 2 : noise > 0.52f ? 3 : 0;   // the first band meets the tiles
                    m.AddQuad(tones[t], a, q, r, s);
                }
        // groves far off: a trunk and a ragged crown are all that reads at that distance
        var trunk = WorldMesh.Mat(new Color(0.27f, 0.2f, 0.13f), 0.02f); var crown = WorldMesh.Mat(Shape.Delta ? new Color(0.15f, 0.24f, 0.1f) : new Color(0.22f, 0.29f, 0.15f), 0.02f);
        var rnd = new System.Random(4411);
        for (int grove = 0; grove < (Shape.Delta ? 110 : 60); grove++)
        {
            int i = rnd.Next(n), k = rnd.Next(3) == 0 ? 1 : 0; float u = (float)rnd.NextDouble();
            Vector3 centre = Vector3.Lerp(Vector3.Lerp(loops[k][i], loops[k][(i + 1) % n], (float)rnd.NextDouble()), loops[k + 1][i], k == 0 ? 0.15f + u * 0.85f : u * 0.5f);
            for (int p = 3 + rnd.Next(8); p > 0; p--)
            {
                Vector3 foot = centre + new Vector3((float)rnd.NextDouble() * 26f - 13f, -0.4f, (float)rnd.NextDouble() * 26f - 13f);
                float high = 5f + (float)rnd.NextDouble() * 5f;
                Vector3 side = Vector3.Cross(Vector3.up, Flat(foot - L.Center).normalized), head = foot + Vector3.up * high;
                m.AddQuad(trunk, foot - side * 0.25f, head - side * 0.2f, head + side * 0.2f, foot + side * 0.25f);
                for (int f = 0; f < 7; f++)
                {
                    float a = Mathf.PI * (f / 6f) * 1.3f - 0.47f;
                    Vector3 tip = head + side * (Mathf.Cos(a) * (2.2f + (float)rnd.NextDouble() * 1.2f)) + Vector3.up * (Mathf.Sin(a) * 2f - 0.5f);
                    Vector3 wide = Vector3.up * 0.75f;
                    m.AddTri(crown, head + wide, tip, head - wide * 0.4f); m.AddTri(crown, head - wide * 0.4f, tip, head + wide);
                }
            }
        }
        // skirt under the scene terrain's edge (both faces), 6 m deep
        if (CoreTerrain != null)
        {
            Vector3 a0 = L.CoreMin, a1 = L.CoreMax;
            var corners = new[] { new Vector3(a0.x, 0f, a0.z), new Vector3(a0.x, 0f, a1.z), new Vector3(a1.x, 0f, a1.z), new Vector3(a1.x, 0f, a0.z) };
            for (int c = 0; c < 4; c++)
            {
                Vector3 s0 = corners[c], s1 = corners[(c + 1) % 4];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Flat(s1 - s0).magnitude / 4f));
                for (int i = 0; i < steps; i++)
                {
                    Vector3 p0 = Vector3.Lerp(s0, s1, i / (float)steps), p1 = Vector3.Lerp(s0, s1, (i + 1) / (float)steps);
                    float y0 = TerrainY(p0) - 0.05f, y1 = TerrainY(p1) - 0.05f;
                    Vector3 t0 = new Vector3(p0.x, y0, p0.z), t1 = new Vector3(p1.x, y1, p1.z), b0 = t0 - Vector3.up * 6f, b1 = t1 - Vector3.up * 6f;
                    m.AddQuad(mat, t0, t1, b1, b0);
                    m.AddQuad(mat, t1, t0, b0, b1);
                }
            }
        }
        Ranges(m, ground, rimAvg);
        var go = new GameObject("Horizon Ground");
        go.transform.SetParent(root, false);
        m.Emit(go.transform, "Horizon", false);
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Horizon = go;
        HorizonReach = HorizonDistance;
    }

    // Beyond the map the land goes on in layers, each paler in the haze: escarpments one behind the other in Najd, belts of
    // palms and mango between the fields on the Delta. Three closed bands of silhouette, no colliders, a few thousand triangles.
    private void Ranges(WorldMesh m, Color ground, float rimAvg)
    {
        const int n = 360; var L = Layout; bool delta = Shape.Delta; float[] at = delta ? new[] { 160f, 560f, 1200f } : new[] { 240f, 780f, 1500f }, high = delta ? new[] { 11f, 15f, 21f } : new[] { 46f, 88f, 150f };
        for (int k = 0; k < 3; k++)
        {
            var mat = WorldMesh.Mat(delta ? new Color(0.16f, 0.235f, 0.12f) * (1f + k * 0.12f) : Color.Lerp(ground, new Color(0.62f, 0.44f, 0.32f), 0.45f) * (0.92f - k * 0.05f), 0.03f);
            var low = new Vector3[n]; var mid = new Vector3[n]; var top = new Vector3[n]; var back = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Dir(i, n); float a = i * Mathf.PI * 2f / n, u = Mathf.Sin(a) * 7f + k * 13f, w = Mathf.Cos(a) * 7f + k * 5f;
                float broad = Mathf.PerlinNoise(u + 20f, w + 20f), fine = Mathf.PerlinNoise(u * 5f + 70f, w * 5f + 70f), h;
                // a table-land has a level rim with gaps where wadis cut it; a tree belt is ragged and never quite closed
                if (delta) h = high[k] * (0.45f + 0.35f * broad + 0.45f * Mathf.PerlinNoise(i * 1.7f, k * 9f)) * (fine < 0.24f ? 0.25f : 1f);
                else h = high[k] * Mathf.Clamp01((broad - 0.3f) * 3.2f) * (0.8f + 0.2f * fine);
                float y = BaseY + rimAvg * 0.35f; Vector3 q = L.Center + d * ((L.Half + at[k]) / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) * (0.94f + 0.1f * fine)); q.y = y;
                low[i] = q + Vector3.down * 8f; mid[i] = q + d * (delta ? 2f : h * 1.5f) + Vector3.up * h * 0.55f; top[i] = q + d * (delta ? 6f : h * 1.9f) + Vector3.up * h; back[i] = q + d * (delta ? 14f : h * 1.9f + 160f) + Vector3.up * (delta ? 0f : h * 0.7f - 8f);
            }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; m.AddQuad(mat, low[i], mid[i], mid[j], low[j]); m.AddQuad(mat, mid[i], top[i], top[j], mid[j]); m.AddQuad(mat, top[i], back[i], back[j], top[j]); }
        }
    }

    private static Vector3 Dir(int i, int n)
    {
        float a = i * Mathf.PI * 2f / n;
        return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
    }

    /// <summary>Is any ground drawn at (x, z)? Scene terrain, a world tile or the horizon ring (tests: no holes).</summary>
    public bool HasGroundAt(Vector3 p)
    {
        if (TileY(p, out _)) return true;
        if (Layout == null) return GroundSnap.TerrainAt(p) != null || GroundSnap.TryRaycastY(p, out _);
        if (Layout.InCore(p)) return CoreTerrain != null ? GroundSnap.TerrainAt(p) != null || GroundSnap.TryRaycastY(p, out _) : GroundSnap.TryRaycastY(p, out _);
        if (Horizon == null) return false;
        float e = Mathf.Max(Mathf.Abs(p.x - Layout.Center.x), Mathf.Abs(p.z - Layout.Center.z));
        return e >= Layout.Half - 2f && e <= Layout.Half + HorizonReach;
    }

    // ------------------------------------------------------------------ discovery, selling, fuel, workshop

    public static string SeenKey(string region, string id) => "mazraa.world.seen." + region + "." + id;
    public bool Seen(WorldPoi p) => p != null && (p.kind == PoiKind.Farm || SaveData.GetInt(SeenKey(BuiltRegion, p.id), 0) == 1);

    public void Discover(WorldPoi p, bool announce = true)
    {
        if (p == null || Seen(p)) return;
        SaveData.SetInt(SeenKey(BuiltRegion, p.id), 1);
        if (announce) Alert(Loc.T("Discovered: {0} - fast travel unlocked (map)", Loc.Raw(p.nameEn)));
        GameEvents.RaiseCustom("visit_" + p.id, 1f);
        if (p.kind == PoiKind.Town) GameEvents.RaiseCustom("visitTown", 1f);
        if (p.kind == PoiKind.Dealer) GameEvents.RaiseCustom("visitDealer", 1f);
    }

    // The title screen stops game time before the world's own start timer runs out: build it by the real clock, so the menu
    // looks at the real farm and the first game starts on a finished world.
    private float menuWait;
    private void BuildBehindMenu()
    {
        if (Time.timeScale > 0f || (menuWait += Mathf.Min(0.1f, Time.unscaledDeltaTime)) < 0.15f) return;
        CancelInvoke(nameof(BuildWorld)); BuildWorld();
        if (DesertDressing.Instance != null) DesertDressing.Instance.BuildNow();
    }

    private void Update()
    {
        if (Layout == null) { BuildBehindMenu(); return; }
        sellCooldown -= Time.deltaTime;
        tick -= Time.unscaledDeltaTime;
        if (tick > 0f) return;
        tick = 0.25f;
        EnsureView();
        var anchor = Minimap.Anchor();
        if (anchor == null) return;
        Vector3 a = anchor.position;
        // a camera far from the player (photo mode, films) sees finished places too
        eye = a; var view = FoliageGrass.ViewCamera(); if (view != null && Flat(view.transform.position - a).magnitude > 80f) eye = view.transform.position + Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized * 40f;
        Cull(a);
        RaiseRoads(a); TickSeason();
        Stream(a);
        foreach (var p in Layout.Pois)
            if (p.kind != PoiKind.Farm && !Seen(p) && Flat(a - p.pos).magnitude < Mathf.Max(p.radius, p.reach) + DiscoverPad) Discover(p);
        TickPlaces(a);
        TrySell();
        Refuel();
        if (Layout.EdgeDistance(a) < WorldShape.EdgeBand * 0.6f && Time.unscaledTime > edgeWarned)
        {
            edgeWarned = Time.unscaledTime + 12f;
            Alert(Loc.T("End of the map - turn back"));
        }
    }

    /// <summary>
    /// Game cameras see the whole world: perspective cameras (player, vehicle chase cams) get at least ViewDistance as far
    /// clip unless the player picked a view distance in Settings; the scene camera's own 500 m would cut the world off.
    /// </summary>
    public void EnsureView()
    {
        if (Layout == null || GameSettings.ViewDistance > 0) return;
        float far = Mathf.Max(ViewDistance, GraphicsEnhancer.PresetViewDistance(GraphicsEnhancer.Preset));
        foreach (var cam in Camera.allCameras)
        {
            if (cam == null || cam.orthographic || cam.targetTexture != null || cam.name.Contains("Menu")) continue;
            if (cam.farClipPlane < far) cam.farClipPlane = far;
        }
    }

    private void Cull(Vector3 a)
    {
        bool all = Minimap.Instance != null && Minimap.Instance.FullOpen;   // the full map shows everything
        foreach (var e in culled)
        {
            GameObject go = e.go; Vector3 c = e.c; float d = e.d;
            if (go == null) continue;
            float dist = Mathf.Min(Flat(a - c).magnitude, Flat(eye - c).magnitude);
            bool on = all || dist < (go.activeSelf ? d * 1.1f : d);
            if (go.activeSelf != on) go.SetActive(on);
        }
    }

    /// <summary>Places within range are active (for tests: how many place visuals are switched on).</summary>
    public int ActiveCulled { get { int n = 0; foreach (var c in culled) if (c.go != null && c.go.activeSelf) n++; return n; } }
    public int CulledCount => culled.Count;

    /// <summary>The selling place the truck is parked on (or null).</summary>
    public WorldPoi SellPointAt(Vector3 p)
    {
        if (Layout == null) return null;
        foreach (var poi in Layout.Pois) if (poi.Sells && Flat(p - poi.pos).magnitude < SellRadius) return poi;
        return null;
    }

    private void TrySell()
    {
        var truck = Vehicle.Current;   // anything with farm goods on board
        if (truck == null || !truck.IsDriving || Mathf.Abs(truck.Speed) > 3f || truck.Cargo.Count == 0 || sellCooldown > 0f) return;
        var poi = SellPointAt(truck.transform.position);
        if (poi == null) return;
        sellCooldown = 1.5f;
        var notes = new List<string>();
        int earned = SellHere(poi, truck.Cargo, notes);
        truck.SaveCargo();
        Alert(string.Join("\n", notes));
        if (earned > 0 && AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
    }

    /// <summary>Sell what this place buys from the cargo at its own prices (the rest stays loaded). Returns money earned.</summary>
    public int SellHere(WorldPoi poi, Dictionary<string, float> cargo, List<string> notes)
    {
        var market = MarketManager.Instance;
        if (market == null || poi == null || !poi.Sells) return 0;
        var sold = new Dictionary<string, float>();
        float kg = 0f;
        var eco = EconomyManager.Instance;
        foreach (var kv in cargo)
            if (kv.Value > 0f && market.Accepts(poi.sellPoint, kv.Key)) { sold[kv.Key] = kv.Value; kg += kv.Value * (eco?.Good(kv.Key)?.weight ?? 1f); }
        string name = Loc.Raw(poi.nameEn);
        if (sold.Count == 0)
        {
            notes?.Add(Loc.T("{0} doesn't buy this load", name));
            return 0;
        }
        foreach (var k in sold.Keys) cargo.Remove(k);
        int earned = market.SellDirect(poi.sellPoint, sold, notes);
        notes?.Insert(0, Loc.T("Sold at {0} for {1} SAR", name, earned.ToString("N0")));
        if (cargo.Count > 0) notes?.Add(Loc.T("{0} doesn't buy the rest of the load", name));
        GameEvents.RaiseCustom("sellAt_" + poi.sellPoint, kg);
        if (poi.kind == PoiKind.Town) GameEvents.RaiseCustom("sellAtTown", kg);
        return earned;
    }

    private void Refuel()
    {
        var v = Vehicle.Current;
        var eco = EconomyManager.Instance;
        if (v == null || eco == null || !AtFuel(v.transform.position) || Mathf.Abs(v.Speed) > 0.5f || v.Fuel >= v.fuelCapacity - 0.5f) { refuelTimer = 0f; return; }
        refuelTimer += 0.25f;
        if (refuelTimer < 1.2f) return;
        refuelTimer = 0f;
        float affordable = eco.Money / FuelPrice;
        float added = v.Refuel(Mathf.Min(affordable, v.fuelCapacity));
        if (added > 0.5f)
        {
            int cost = Mathf.CeilToInt(added * FuelPrice);
            using (Ledger.As(Ledger.Fuel)) eco.AddMoney(-cost);
            Alert(Loc.T("Refuelled {0} L for {1} SAR", added.ToString("F0"), cost.ToString("N0")));
        }
        else Alert(Loc.T("Not enough money"));
    }

    /// <summary>At a fuel station's pumps: the highway fuel station or the town's own station.</summary>
    public bool AtFuel(Vector3 p)
    {
        var fuel = Layout?.Poi("fuel");
        if (fuel != null && Flat(p - fuel.pos).magnitude < FuelRadius) return true;
        if (Layout != null) foreach (var s in Layout.Fuels) if (Flat(p - s.pos).magnitude < FuelStations.PumpRadius) return true;
        return Town != null && Town.fuel != null && Flat(p - Town.fuel.position).magnitude < WorldTown.FuelPumpRadius;
    }

    private void BuildStations(Transform places)
    {
        int seed = 400;
        foreach (var s in Layout.Fuels)
        {
            var go = new GameObject("Place " + s.id);
            go.transform.SetParent(places, false);
            go.transform.SetPositionAndRotation(W(s.pos), Quaternion.Euler(0f, s.yaw, 0f));
            Places[s.id] = go.transform;
            var m = new WorldMesh(); var cols = new List<WorldCollider>(); var models = new List<PlaceModel>(); Transform gt = go.transform;
            var local = new WorldPoi { kind = PoiKind.Fuel, radius = FuelStations.PadRadius, roadside = true, mapPos = s.pos, mapYaw = s.yaw, mapCentre = Layout.Center };
            local.mapGround = q => GroundY(gt.TransformPoint(q)) - gt.position.y;
            SponsorWorld.Begin();
            foreach (var l in WorldPlaces.Build(m, cols, local, Layout.Delta, seed++ * 7919, models)) LampSpots.Add(gt.TransformPoint(l));
            var visual = new GameObject("Visual"); visual.transform.SetParent(go.transform, false);
            WorldSolids.Fill(m, cols, local.mapGround, null, q => OnRoad(gt.TransformPoint(q)));
            m.Emit(visual.transform, s.id, true); Colliders(visual, cols);
            Models += PlaceModel.SpawnAll(visual.transform, models);
            culled.Add((visual, go.transform.position, 900f));
            var brands = new GameObject("Sponsors"); brands.transform.SetParent(go.transform, false);
            if (SponsorWorld.Emit(brands.transform) > 0) culled.Add((brands, go.transform.position, 340f)); else Destroy(brands);
            // the name, big and in both languages: one board towards the road, one towards each way it is approached from
            var names = new GameObject("Name board"); names.transform.SetParent(go.transform, false);
            var site = s;
            var boards = new[] { new Vector4(0f, 6.75f, 5.1f, 180f), new Vector4(7.65f, 6.75f, 0f, -90f), new Vector4(-7.65f, 6.75f, 0f, 90f) };
            foreach (var b in boards)
                SignBoard.Paint(names.transform, new Vector3(b.x, b.y, b.z), Quaternion.Euler(0f, b.w, 0f), 8.6f, 1.8f, 0.2f, () => site.nameEn, () => Loc.Of(site.nameAr), Color.white, false).Sized(9f);   // big: read from the road
            culled.Add((names, go.transform.position, 420f));
            var icon = MinimapIcon.Add(go, MinimapIconKind.Custom, new Color(1f, 0.62f, 0.16f), "", 18f);
            if (icon != null) { icon.picture = "poi_fuel"; icon.showOnMinimap = true; }
        }
    }

    /// <summary>Parked in the dealership's workshop yard (Vehicle.AtWorkshop: R repairs there too).</summary>
    public bool AtWorkshop(Vector3 p)
    {
        var d = Layout?.Poi("dealer");
        return d != null && Flat(p - d.pos).magnitude < WorkshopRadius;
    }

    // Objective marker for the open-world missions.
    private Transform MissionTarget(MissionDef m, out float height)
    {
        height = 12f;
        if (m == null || Layout == null) return null;
        string id = null;
        switch (m.type)
        {
            case "visitTown": case "sellAtTown": id = "town"; break;
            case "visitDealer": case "buyVehicle": id = "dealer"; break;
            case "reach_marqab": id = "marqab"; break;
            case "reach_barrage": id = "barrage"; break;
            case "buyWorldLand":
                height = 4f;
                if (WorldLand.Instance != null) { var s = WorldLand.Instance.NextForSaleSign(); if (s != null) return s; }
                return null;
        }
        return id != null && Places.TryGetValue(id, out var t) ? t : null;
    }

    private static void Alert(string msg) { if (UIManager.Instance != null && !string.IsNullOrEmpty(msg)) UIManager.Instance.ShowAlertMessage(msg); }
}
