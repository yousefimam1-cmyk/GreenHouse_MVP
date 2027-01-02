using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Real ground for every map: the terrain gets four PBR layers (albedo + normal + mask with height) painted by slope,
/// noise and biome (sand / gravel / rock in Najd; alluvial soil / grass / rock in the Delta; layer 3 = the main ground in
/// a second shade and scale, see Variation), using URP Terrain/Lit with height blending. The dressing's
/// sand mesh, dunes and track use the same textures with world-space UVs, so they join the terrain without a seam.
/// After rain everything is darker and glossier (SetWetness). In the editor the TerrainData is cloned first so Play
/// mode never changes the asset.
/// </summary>
public static class GroundLook
{
    public const string TerrainMaterial = "Look/Materials/TerrainLook";

    public static int TerrainsDressed { get; private set; }
    public static Biome? LastBiome { get; private set; }
    private static readonly Dictionary<LookMat, TerrainLayer> layers = new Dictionary<LookMat, TerrainLayer>();
    private static readonly HashSet<TerrainData> cloned = new HashSet<TerrainData>();
    private static float wetness = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { TerrainsDressed = 0; LastBiome = null; layers.Clear(); variations.Clear(); cloned.Clear(); wetness = -1f; fedTerrains = 0; FeedAmbient = true; }

    /// <summary>The four terrain layers of a biome: [0] main ground, [1] patches, [2] rock (steep), [3] tilled / road.</summary>
    public static LookMat[] LayersOf(Biome b)
    {
        switch (b)
        {
            case Biome.Delta: return new[] { LookMat.Soil, LookMat.Grass, LookMat.Rock, LookMat.Tilled };
            case Biome.Oasis: return new[] { LookMat.Sand, LookMat.Grass, LookMat.Rock, LookMat.Tilled };
            default: return new[] { LookMat.Sand, LookMat.Gravel, LookMat.Rock, LookMat.Tilled };
        }
    }

    /// <summary>Material for the dressing's ground meshes: "ground" (open land), "track" (dirt road), "dune".</summary>
    public static Material MeshMaterial(Biome b, string role)
    {
        switch (role)
        {
            case "track": return LookLibrary.Get(b == Biome.Delta ? LookMat.Soil : LookMat.Gravel);
            case "dune": return SandMaterial();
            default: return b == Biome.Delta ? LookLibrary.Get(LookMat.Grass) : SandMaterial();
        }
    }

    /// <summary>Sand for the open ground and dunes: parallax-mapped on Ultra (MaxLook), plain PBR sand otherwise.</summary>
    private static Material SandMaterial()
    {
        if (MaxLook.ParallaxOn) { var p = LookLibrary.GroundParallax(); if (p != null) return p; }
        return LookLibrary.Get(LookMat.Sand);
    }

    /// <summary>Terrain layers follow LookLibrary.HighRes (2K albedo + normal on Ultra, 1K otherwise).</summary>
    public static void SetHighRes(bool on)
    {
        foreach (var kv in layers) if (kv.Value != null) ApplyRes(kv.Key, kv.Value, on);
        foreach (var kv in variations) if (kv.Value != null) ApplyRes(kv.Key == Biome.Delta ? LookMat.Grass : LookMat.Sand, kv.Value, on);
    }

    private static void ApplyRes(LookMat m, TerrainLayer l, bool on)
    {
        string f = FileOf(m);
        Texture2D d = on ? LookLibrary.HiResTexture(f + "_d") : null, n = on ? LookLibrary.HiResTexture(f + "_n") : null;
        if (d == null || n == null) { d = LookLibrary.Texture(f + "_d"); n = LookLibrary.Texture(f + "_n"); }
        if (d != null) l.diffuseTexture = d;
        if (n != null) l.normalMapTexture = n;
        Texture2D k = (on ? LookLibrary.HiResTexture(f + "_m") : null) ?? LookLibrary.Texture(f + "_m");
        if (k != null) l.maskMapTexture = k;
    }

    public static LookMat MeshLook(Biome b, string role) =>
        role == "track" ? (b == Biome.Delta ? LookMat.Soil : LookMat.Gravel) : role == "dune" ? LookMat.Sand : (b == Biome.Delta ? LookMat.Grass : LookMat.Sand);

    private static string FileOf(LookMat m) => m.ToString().ToLowerInvariant();

    /// <summary>A terrain layer for a look material (shared, cached); null when its textures are not in the build.</summary>
    public static TerrainLayer Layer(LookMat m)
    {
        TerrainLayer l;
        if (layers.TryGetValue(m, out l) && l != null) return l;
        var d = LookLibrary.Texture(FileOf(m) + "_d");
        if (d == null) return null;
        l = new TerrainLayer();
        l.name = "Look " + m;
        l.diffuseTexture = d;
        l.normalMapTexture = LookLibrary.Texture(FileOf(m) + "_n");
        l.maskMapTexture = LookLibrary.Texture(FileOf(m) + "_m");
        l.normalScale = 1f;
        l.tileSize = Vector2.one * LookLibrary.TileSize(m) * 1.6f;   // terrain is seen from further away: a little larger
        l.metallic = 0f;
        l.smoothness = m == LookMat.Rock ? 0.2f : 0.08f;
        l.diffuseRemapMin = Vector4.zero;
        l.diffuseRemapMax = Gain(l);
        l.maskMapRemapMin = Vector4.zero;
        l.maskMapRemapMax = Vector4.one;
        if (LookLibrary.HighRes) ApplyRes(m, l, true);
        layers[m] = l;
        return l;
    }

    private static readonly Dictionary<Biome, TerrainLayer> variations = new Dictionary<Biome, TerrainLayer>();

    /// <summary>
    /// The main ground again, in a slightly different shade and 2.7 times the size. Mixed in by noise (ShadeAt) it breaks the
    /// texture's repeat and gives the ground large soft patches of colour. The farm terrain and the open world share it.
    /// </summary>
    public static TerrainLayer Variation(Biome b)
    {
        if (variations.TryGetValue(b, out var l) && l != null) return l;
        var s = Layer(b == Biome.Delta ? LookMat.Grass : LookMat.Sand);
        if (s == null) return Layer(LayersOf(b)[3]);
        l = new TerrainLayer { name = s.name + " variation", diffuseTexture = s.diffuseTexture, normalMapTexture = s.normalMapTexture, maskMapTexture = s.maskMapTexture, normalScale = s.normalScale,
            tileSize = s.tileSize * 2.7f, tileOffset = new Vector2(1.7f, 3.1f), metallic = s.metallic, smoothness = s.smoothness, diffuseRemapMin = s.diffuseRemapMin,
            diffuseRemapMax = b == Biome.Delta ? new Vector4(1f, 0.92f, 0.6f, 1f) : new Vector4(1f, 0.88f, 0.69f, 1f), maskMapRemapMin = s.maskMapRemapMin, maskMapRemapMax = s.maskMapRemapMax };
        return variations[b] = l;
    }

    /// <summary>How much of the variation layer shows at a world point (0 .. 0.75, soft patches 15 to 120 m wide).</summary>
    public static float ShadeAt(float x, float z) =>
        0.75f * Smooth(0.34f, 0.68f, Mathf.PerlinNoise(x * 0.011f + 71.3f, z * 0.011f + 15.9f) * 0.6f + Mathf.PerlinNoise(x * 0.053f + 5.2f, z * 0.053f + 44.1f) * 0.4f);

    /// <summary>Gravel (grass in the Delta) patches in the main ground: the same field on the farm terrain and the open world.</summary>
    public static float PatchAt(float x, float z, float lo) =>
        Smooth(lo, lo + 0.24f, Mathf.PerlinNoise(x * 0.021f + 3.7f, z * 0.021f + 1.3f) * 0.7f + Mathf.PerlinNoise(x * 0.09f, z * 0.09f) * 0.3f);

    /// <summary>Dress one terrain for a biome (layers + painted splat map + terrain material). False if textures are missing.</summary>
    public static bool ApplyTerrain(Terrain t, Biome biome)
    {
        if (t == null || t.terrainData == null) return false;
        var mats = LayersOf(biome);
        var ls = new TerrainLayer[mats.Length];
        for (int i = 0; i < mats.Length; i++) { ls[i] = Layer(mats[i]); if (ls[i] == null) return false; }
        ls[3] = Variation(biome);   // the fourth layer is the same ground in another shade and scale (nothing paints tilled soil on the terrain: fields are their own meshes)
        var data = RuntimeData(t);
        data.terrainLayers = ls;
        Paint(data, t.transform.position, biome);
        var tm = Resources.Load<Material>(TerrainMaterial);
        if (tm != null && tm.shader != null && tm.shader.isSupported) t.materialTemplate = tm;
        t.basemapDistance = Mathf.Max(t.basemapDistance, 220f);
        // The scene terrain's painted grass detail is a built-in grass texture: HDRP cannot light it (black tufts in daylight).
        // The dressing's own grass (FoliageGrass) covers the ground instead.
        t.detailObjectDensity = 0f;
        TerrainsDressed++;
        LastBiome = biome;
        return true;
    }

    /// <summary>
    /// The terrain's data, safe to change at runtime: in the editor it is cloned once (and the collider pointed at the
    /// clone) so Play mode never writes into the TerrainData asset; in a build the loaded data is already a copy.
    /// Shared by the look (splat maps) and the open world (rim heights, World/WorldRim).
    /// </summary>
    public static TerrainData RuntimeData(Terrain t)
    {
        if (t == null || t.terrainData == null) return null;
        var data = t.terrainData;
        if (Application.isEditor && !cloned.Contains(data))
        {
            data = Object.Instantiate(data);
            data.name = t.terrainData.name + " (runtime)";
            cloned.Add(data);
            t.terrainData = data;
            var col = t.GetComponent<TerrainCollider>();
            if (col != null) col.terrainData = data;
        }
        return data;
    }

    /// <summary>Paint the splat map: rock on slopes, noise patches of the second layer, the main ground elsewhere.</summary>
    public static void Paint(TerrainData data, Vector3 origin, Biome biome)
    {
        int res = data.alphamapResolution;
        int layersN = data.alphamapLayers;
        if (res <= 0 || layersN < 3) return;
        var size = data.size;
        var a = new float[res, res, layersN];
        float patchLo = biome == Biome.Delta ? 0.42f : biome == Biome.Oasis ? 0.5f : 0.55f;
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float nx = (x + 0.5f) / res, nz = (y + 0.5f) / res;
                float steep = data.GetSteepness(nx, nz);
                float wx = origin.x + nx * size.x, wz = origin.z + nz * size.z;
                float rock = Smooth(24f, 40f, steep);
                float patch = PatchAt(wx, wz, patchLo) * (1f - rock);
                float main = Mathf.Max(0f, 1f - rock - patch), shade = layersN > 3 ? main * ShadeAt(wx, wz) * (biome == Biome.Delta ? 0.5f : 1f) : 0f;
                a[y, x, 0] = main - shade;
                a[y, x, 1] = patch;
                a[y, x, 2] = rock;
                if (layersN > 3) a[y, x, 3] = shade;
                for (int l = 4; l < layersN; l++) a[y, x, l] = 0f;
            }
        Soften(a, 1);
        data.SetAlphamaps(0, 0, a);
    }

    /// <summary>
    /// Paint one layer (0..3, see LayersOf) over a world-space area with soft edges, e.g. gravel under a
    /// yard (layer 1) or rock around a quarry (layer 2). strength 0..1.
    /// </summary>
    public static void PaintArea(Terrain t, Bounds area, int layer, float strength = 1f, float softEdge = 2f)
    {
        if (t == null || t.terrainData == null) return;
        var data = t.terrainData;
        int res = data.alphamapResolution, n = data.alphamapLayers;
        if (layer < 0 || layer >= n || res <= 0) return;
        Vector3 o = t.transform.position, size = data.size;
        int x0 = Mathf.Clamp(Mathf.FloorToInt((area.min.x - softEdge - o.x) / size.x * res), 0, res - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((area.max.x + softEdge - o.x) / size.x * res), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((area.min.z - softEdge - o.z) / size.z * res), 0, res - 1);
        int z1 = Mathf.Clamp(Mathf.CeilToInt((area.max.z + softEdge - o.z) / size.z * res), 0, res - 1);
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        if (w <= 0 || h <= 0) return;
        var a = data.GetAlphamaps(x0, z0, w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float wx = o.x + (x0 + x + 0.5f) / res * size.x, wz = o.z + (z0 + y + 0.5f) / res * size.z;
                float dx = Mathf.Max(0f, Mathf.Max(area.min.x - wx, wx - area.max.x)), dz = Mathf.Max(0f, Mathf.Max(area.min.z - wz, wz - area.max.z));
                float k = strength * (1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / Mathf.Max(0.01f, softEdge)));
                if (k <= 0f) continue;
                for (int l = 0; l < n; l++) a[y, x, l] *= 1f - k;
                a[y, x, layer] += k;
            }
        data.SetAlphamaps(x0, z0, a);
    }

    /// <summary>
    /// Soften a splat map in place (3 x 3 box blur, clamped at the borders). Layer weights that change from one texel to the
    /// next show as stairs on the ground (a texel is several metres); blurred, the layers meet in a soft band.
    /// </summary>
    public static void Soften(float[,,] a, int passes = 2)
    {
        int h = a.GetLength(0), w = a.GetLength(1), n = a.GetLength(2);
        var t = new float[h, w];
        for (int p = 0; p < passes; p++)
            for (int l = 0; l < n; l++)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float s = 0f;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int yy = y + dy < 0 ? 0 : y + dy >= h ? h - 1 : y + dy;
                            for (int dx = -1; dx <= 1; dx++) { int xx = x + dx < 0 ? 0 : x + dx >= w ? w - 1 : x + dx; s += a[yy, xx, l]; }
                        }
                        t[y, x] = s / 9f;
                    }
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) a[y, x, l] = t[y, x];
            }
    }

    /// <summary>Terrain height under a point (false when no terrain is there).</summary>
    public static bool HeightAt(Vector3 p, out float y)
    {
        y = 0f;
        foreach (var t in Terrain.activeTerrains ?? new Terrain[0])
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 o = t.transform.position, s = t.terrainData.size;
            if (p.x < o.x || p.z < o.z || p.x > o.x + s.x || p.z > o.z + s.z) continue;
            y = t.SampleHeight(p) + o.y; return true;
        }
        return false;
    }

    private static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    // ------------------------------------------------------------------ sky light on terrain
    /// <summary>Terrain gets no ambient light from HDRP: its shader is built without per-instance light probes and the engine leaves the
    /// probe at zero, so every shadow on the ground was black while the same shadow on a slab was filled. The sky's probe is
    /// handed to the terrains here. Off = Unity's own (diagnostics).</summary>
    public static bool FeedAmbient = true;
    private static MaterialPropertyBlock ambientBlock;
    private static readonly string[] ShNames = { "unity_SHAr", "unity_SHAg", "unity_SHAb", "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" };
    private static readonly int[] shIds = new int[7];
    private static readonly Vector4[] shNow = new Vector4[7];
    private static int fedTerrains;

    /// <summary>The probe as the shaders want it (seven vectors, the order of unity_SHAr .. unity_SHC).</summary>
    public static void PackProbe(UnityEngine.Rendering.SphericalHarmonicsL2 sh, Vector4[] o)
    {
        for (int c = 0; c < 3; c++)
        {
            o[c] = new Vector4(sh[c, 3], sh[c, 1], sh[c, 2], sh[c, 0] - sh[c, 6]);
            o[3 + c] = new Vector4(sh[c, 4], sh[c, 5], sh[c, 6] * 3f, sh[c, 7]);
        }
        o[6] = new Vector4(sh[0, 8], sh[1, 8], sh[2, 8], 1f);
    }

    /// <summary>Give the sky's ambient probe to every terrain (called each frame; writes only when it changed by half a percent or a terrain is new).</summary>
    public static void SyncAmbient(bool force = false)
    {
#if MAZRAA_URP
        return;   // URP lights its terrain with the sky by itself; fed by hand, OpenGL phones lost the sky light and the sand went dark orange-brown
#else
        var ts = Terrain.activeTerrains;
        if (ts == null || ts.Length == 0) return;
        var p = packed; PackProbe(RenderSettings.ambientProbe, p);
        float d = 0f, m = 0.0005f;
        for (int i = 0; i < 7; i++) { d = Mathf.Max(d, Mathf.Abs(p[i].x - shNow[i].x) + Mathf.Abs(p[i].y - shNow[i].y) + Mathf.Abs(p[i].z - shNow[i].z) + Mathf.Abs(p[i].w - shNow[i].w)); m = Mathf.Max(m, Mathf.Abs(shNow[i].w)); }
        if (!force && d < m * 0.005f && fedTerrains == ts.Length) return;
        if (ambientBlock == null) { ambientBlock = new MaterialPropertyBlock(); for (int i = 0; i < 7; i++) shIds[i] = Shader.PropertyToID(ShNames[i]); }
        for (int i = 0; i < 7; i++) { shNow[i] = p[i]; ambientBlock.SetVector(shIds[i], p[i]); }
        foreach (var t in ts) if (t != null) t.SetSplatMaterialPropertyBlock(FeedAmbient ? ambientBlock : null);
        fedTerrains = ts.Length;
#endif
    }
    private static readonly Vector4[] packed = new Vector4[7];

    /// <summary>The soil photo is wet black earth: dry fields and yards in the sun are lighter (and less red: Nile silt is grey-brown).</summary>
    private static Vector4 Gain(TerrainLayer l) => l.name.EndsWith(" variation") ? (l.name.Contains("Grass") ? new Vector4(1f, 0.92f, 0.6f, 1f) : new Vector4(1f, 0.88f, 0.69f, 1f)) : l.name == "Look " + LookMat.Soil ? new Vector4(1.1f, 1.2f, 1.4f, 1f) : l.name == "Look " + LookMat.Sand ? new Vector4(1f, 0.97f, 0.87f, 1f) : Vector4.one;

    /// <summary>Wet terrain after rain: darker albedo, glossier surface (0 = dry).</summary>
    public static void SetWetness(float wet01)
    {
        if (Mathf.Abs(wet01 - wetness) < 0.02f) return;
        wetness = wet01;
        foreach (var l in System.Linq.Enumerable.Concat(layers.Values, variations.Values))
        {
            if (l == null) continue;
            var g = Gain(l); l.diffuseRemapMax = new Vector4(g.x * (1f - 0.38f * wet01), g.y * (1f - 0.4f * wet01), g.z * (1f - 0.42f * wet01), 1f);
            l.maskMapRemapMin = new Vector4(0f, 0f, 0f, 0.55f * wet01);
        }
    }

    /// <summary>World UVs and the look material for a ground mesh built by the dressing (sand, track, dunes).</summary>
    public static void DressMesh(MeshRenderer r, Biome b, string role)
    {
        if (r == null) return;
        var mf = r.GetComponent<MeshFilter>();
        var look = MeshLook(b, role);
        if (!LookLibrary.IsTextured(look)) return;     // keep the plain colour when the textures are not available
        // same UVs as the terrain's layer (terrain-local position / tile size), so mesh and terrain line up
        var core = OpenWorld.CoreTerrain != null ? OpenWorld.CoreTerrain : Terrain.activeTerrain;   // the scene terrain, not a world tile
        Vector3 terrainOrigin = core != null ? core.transform.position : Vector3.zero;
        if (mf != null && mf.sharedMesh != null) LookLibrary.PlanarUV(mf.sharedMesh, r.transform.position - terrainOrigin, LookLibrary.TileSize(look) * 1.6f);
        r.sharedMaterial = MeshMaterial(b, role);
    }
}
