using System.Text;
using UnityEngine;

/// <summary>
/// Scene object of one FarmCore field: a collider to look at and drive on, the ground drawn as one quad with a texture of
/// 4 x 4 pixels per cell (worked / sown / stubble / weeds / stones / straw, darker when wet, furrow stripes along the rows),
/// redrawn only for the cell chunks that changed, and the minimap icon coloured by the map layer. E does the next hand job
/// where you look (FarmFields.HandJob); Q opens the Fields page on this field. The prompt shows the field info overlay.
/// </summary>
public class FarmFieldObject : Interactable
{
    public FarmField Field { get; private set; }
    public int PixelsPerCell { get; private set; } = 4;
    public Texture2D GroundTexture { get; private set; }
    public int TextureUploads { get; private set; }

    private Color32[] pixels;
    private int texW, texH, shownVersion = -1;
    private MeshRenderer ground;
    private FieldRidges ridges;
    public int Ridges => ridges != null ? ridges.Ridges : 0;
    private MinimapIcon icon;
    private float iconTimer, redrawTimer, ridgeTimer;
    /// <summary>A wheel rolled here: the ridges under it are pressed flat.</summary>
    public void Press(Vector3 at, float half, bool wet) { if (ridges != null) ridges.Press(at, half, wet); }
    private void OnDestroy() { if (ridges != null) ridges.Destroy(); }

    public void Setup(FarmField f)
    {
        Field = f;
        gameObject.layer = 7;
        var col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.12f, 0f);
        col.size = new Vector3(f.width, 0.24f, f.depth);
        PixelsPerCell = Mathf.Max(1, Mathf.Min(f.cellSize < 0.75f ? 4 : 8, 2048 / Mathf.Max(f.cols, f.rows)));   // four pixels across a ridge
        texW = f.cols * PixelsPerCell; texH = f.rows * PixelsPerCell;
        pixels = new Color32[texW * texH];
        GroundTexture = new Texture2D(texW, texH, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = f.name + " ground" };
        var go = new GameObject("Ground");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        go.layer = 7;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = Application.isMobilePlatform ? Quad(f.width, f.depth) : Furrows(f.width, f.depth, f.basin ? 0.04f : 0.12f);
        ground = go.AddComponent<MeshRenderer>();
        if (!Application.isMobilePlatform && !f.basin) Troughs(transform, f.width, f.depth);
        ground.sharedMaterial = GroundMaterial(f, GroundTexture);
        ridges = FieldRidges.Create(f, transform, ground.sharedMaterial);
        var edge = new GroundEdge.Strip(); edge.Rect(new Vector3(0f, 0.055f, 0f), Quaternion.identity, f.width, f.depth, 0.45f, 1.1f);   // the soil thins out into the ground, no cut-out carpet
        edge.Emit(transform, "Field edge", GroundEdge.Mat(GroundEdge.Dust(Vegetation.Current == Biome.Delta)));
        icon = MinimapIcon.Add(gameObject, MinimapIconKind.Field, MinimapIcon.DefaultColor(MinimapIconKind.Field), "", Mathf.Clamp(Mathf.Sqrt(f.Area) * 0.6f, 18f, 40f));
        RefreshIcon();
        Redraw(true);
    }

    /// <summary>
    /// Lit material with the cell texture as base map (field state per cell). On URP / Built-in the graphics makeover's
    /// tilled-soil PBR texture (CC0) is a tiled detail map (albedo x2 + its normal map); HDRP/Lit's detail map is a packed
    /// format, so on HDRP the field uses the cell texture alone (smoothness / colour from the tilled material).
    /// </summary>
    public static Material GroundMaterial(FarmField f, Texture2D cells)
    {
        Material mat;
        if (LookLibrary.IsTextured(LookMat.Tilled))
        {
            var src = LookLibrary.Get(LookMat.Tilled);
            // HDRP: a soil material whose detail map (clods and their normals) tiles over the field; the cell texture only colours it.
            // The tilled material's own mask map was stretched once over the whole field: pale soft blobs in the soil.
            var hd = Rp.IsHdrpMaterial(src) ? Resources.Load<Material>("Look/Materials/FieldSoil") : null;
            if (hd != null && hd.shader != null && hd.shader.isSupported)
            {
                mat = new Material(hd) { name = f.name + " soil" };
                float rep = LookLibrary.TileSize(LookMat.Tilled) * 1.2f;
                mat.SetTextureScale("_DetailMap", new Vector2(f.width / rep, f.depth / rep));
                Rp.SetBaseMap(mat, cells); mat.mainTexture = cells;
                return mat;
            }
            mat = new Material(src) { name = f.name + " soil" };
            float tile = Mathf.Max(0.5f, LookLibrary.TileSize(LookMat.Tilled) * 0.6f);
            var soil = Rp.GetBaseMap(src); var normal = Rp.GetNormalMap(src);
            if (!Rp.IsHdrpMaterial(mat))
            {
                if (soil != null) { mat.SetTexture("_DetailAlbedoMap", soil); mat.SetTextureScale("_DetailAlbedoMap", new Vector2(f.width / tile, f.depth / tile)); mat.EnableKeyword("_DETAIL_MULX2"); }
                if (normal != null) { mat.SetTexture("_DetailNormalMap", normal); mat.EnableKeyword("_DETAIL_MULX2"); }
            }
            Rp.SetNormalMap(mat, null);   // the main normal map would stretch over the whole field
            Rp.SetTiling(mat, Vector2.one);
            Rp.SetColor(mat, Color.white);
        }
        else mat = new Material(Build.Mat(Color.white, 0.08f)) { name = f.name + " soil" };
        Rp.SetBaseMap(mat, cells);
        mat.mainTexture = cells;
        return mat;
    }

    /// <summary>The field's ground with real relief: furrows along its depth, broken by clods, flat again at the border.
    /// Same texture coordinates as the flat quad, so the cell colours (wet, dry, ploughed) lie on it unchanged.</summary>
    private const float Period = 0.8f;

    // A soft shadow lying in every trough, so the furrows read from standing height; see-through, the soil's state colour stays.
    private static void Troughs(Transform parent, float w, float d)
    {
        var m = new WorldMesh(); var dark = m.Edge(new Color(0.13f, 0.085f, 0.05f, 0.55f));
        float x0 = w * 0.5f - 0.7f, z0 = d * 0.5f - 0.7f;
        for (float line = Period * 0.5f - Mathf.Ceil(x0 / Period) * Period; line < x0; line += Period)
        {
            if (line < -x0) continue;
            Vector3 last = Vector3.zero; bool has = false;
            for (float z = -z0; z <= z0; z += 0.6f)
            {
                var p = new Vector3(line - (Mathf.PerlinNoise(line * 0.9f + 3f, z * 0.7f) - 0.5f) * 0.14f, 0.062f, z);
                if (has) foreach (float s in new[] { -0.27f, 0.27f }) dark.Quad(last, last + Vector3.right * s, p, p + Vector3.right * s, z, z + 0.6f, 1f);
                last = p; has = true;
            }
        }
        m.Emit(parent, "Furrow shade", false);
    }

    internal static Mesh Furrows(float w, float d, float high)
    {
        const float period = Period;
        int nx = Mathf.Clamp(Mathf.CeilToInt(w / period * 6f), 8, 220), nz = Mathf.Clamp(Mathf.CeilToInt(d / 0.18f), 8, 260);
        var v = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[v.Length]; var t = new int[nx * nz * 6];
        for (int j = 0, i = 0; j <= nz; j++)
            for (int k = 0; k <= nx; k++, i++)
            {
                float x = (k / (float)nx - 0.5f) * w, z = (j / (float)nz - 0.5f) * d;
                float edge = Mathf.Clamp01(Mathf.Min(w * 0.5f - Mathf.Abs(x), d * 0.5f - Mathf.Abs(z)) / 1.3f);
                float wander = (Mathf.PerlinNoise(x * 0.9f + 3f, z * 0.7f) - 0.5f) * 0.14f;
                float ridge = 0.5f + 0.5f * Mathf.Cos((x + wander) * 2f * Mathf.PI / period);
                float clod = Mathf.Max(0f, Mathf.PerlinNoise(x * 7f + 11f, z * 7f) - 0.42f);
                v[i] = new Vector3(x, edge * (high * ridge * (0.75f + Mathf.PerlinNoise(x * 1.7f, z * 1.7f) * 0.5f) + clod * high * 1.3f), z);
                uv[i] = new Vector2(k / (float)nx, j / (float)nz);
            }
        for (int j = 0, i = 0; j < nz; j++)
            for (int k = 0; k < nx; k++)
            {
                int a = j * (nx + 1) + k, b = a + nx + 1;
                t[i++] = a; t[i++] = b; t[i++] = a + 1; t[i++] = a + 1; t[i++] = b; t[i++] = b + 1;
            }
        var m = new Mesh { name = "Field furrows" };
        m.vertices = v; m.uv = uv; m.triangles = t; m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    private static Mesh Quad(float w, float d)
    {
        var m = new Mesh { name = "Field quad" };
        float x = w * 0.5f, z = d * 0.5f;
        m.vertices = new[] { new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        m.RecalculateNormals();
        m.RecalculateTangents();   // the soil's normal detail needs them
        m.RecalculateBounds();
        return m;
    }

    private void LateUpdate()
    {
        if (Field == null) return;
        redrawTimer -= Time.deltaTime;
        if (Field.Version != shownVersion && redrawTimer <= 0f) { redrawTimer = 0.15f; Redraw(false); }   // at most ~7 uploads a second while working
        if (!hasGate && !Field.IsJob) { hasGate = true; FieldGate.Create(Field, transform); }
        ridgeTimer -= Time.deltaTime;
        if (ridges != null && ridgeTimer <= 0f) { ridgeTimer = 0.2f; ridges.Rebuild(false); var cam = FoliageGrass.ViewCamera(); if (cam != null) ridges.Show(cam.transform.position); }
        ShowBasin();
        iconTimer -= Time.deltaTime;
        if (iconTimer <= 0f) { iconTimer = 2f; RefreshIcon(); }
    }

    private Transform basinRoot, water;
    private bool hasGate;
    private float basinTimer;

    /// <summary>Earth banks and the standing water of a basin (checked twice a second).</summary>
    private void ShowBasin()
    {
        if (!Field.basin && basinRoot == null) return;
        basinTimer -= Time.deltaTime;
        if (basinTimer > 0f) return;
        basinTimer = Field.gate != 0 ? 0.1f : 0.5f;
        if (basinRoot == null)
        {
            basinRoot = new GameObject("Basin").transform;
            basinRoot.SetParent(transform, false);
            var earth = Build.Mat(new Color(0.5f, 0.36f, 0.25f), 0.02f);
            float w = Field.width * 0.5f + 0.25f, d = Field.depth * 0.5f + 0.25f;
            Bank(new Vector3(-w, 0.12f, 0f), new Vector3(0.45f, 0.3f, Field.depth + 0.9f), earth); Bank(new Vector3(w, 0.12f, 0f), new Vector3(0.45f, 0.3f, Field.depth + 0.9f), earth);
            Bank(new Vector3(0f, 0.12f, -d), new Vector3(Field.width + 0.9f, 0.3f, 0.45f), earth); Bank(new Vector3(0f, 0.12f, d), new Vector3(Field.width + 0.9f, 0.3f, 0.45f), earth);
            var look = WaterLook.PuddleMaterial();
            if (look != null) { look = new Material(look) { name = "Basin water" }; look.SetFloat("_Ripple", 0.3f); Rp.SetColor(look, new Color(0.27f, 0.25f, 0.18f, 0.55f)); }
            var go = Build.Part(PrimitiveType.Quad, basinRoot, Vector3.zero, Vector3.one, look != null ? look : Build.Mat(new Color(0.2f, 0.3f, 0.3f), 0.92f), "Water", new Vector3(90f, 0f, 0f));
            NoCollider(go);
            water = go.transform;
        }
        if (basinRoot.gameObject.activeSelf != Field.basin) basinRoot.gameObject.SetActive(Field.basin);
        // the water comes in at the gate and spreads: the sheet reaches as far as the wet front
        float cm = Paddies.DepthCm(Field), reach = Field.basin ? Paddies.Reach(Field) : 0f;
        bool wet = reach > 0.02f;
        if (water.gameObject.activeSelf != wet) water.gameObject.SetActive(wet);
        if (!wet) return;
        water.localPosition = new Vector3(0f, 0.055f + cm * 0.01f, -Field.depth * 0.5f * (1f - reach));
        water.localScale = new Vector3(Field.width, Field.depth * reach, 1f);
    }

    // low banks the tractor simply drives over: no collider
    private void Bank(Vector3 at, Vector3 size, Material m) 
    {
        bool side = size.x > size.z;
        var b = FieldGate.Mound(basinRoot, new Vector3(at.x, 0.02f, at.z), 0.6f, 0.44f, side ? size.x : size.z, m, "Bank");
        if (side) b.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * b.transform.localRotation;
    }
    private static void NoCollider(GameObject go) { var c = go.GetComponent<Collider>(); if (c != null) Destroy(c); go.layer = 7; }

    /// <summary>Repaint the cell chunks that changed (all = every chunk) and upload the texture once.</summary>
    public void Redraw(bool all)
    {
        var f = Field;
        bool any = false;
        for (int c = 0; c < f.chunkDirty.Length; c++)
        {
            if (!all && !f.chunkDirty[c]) continue;
            int cx0 = (c % f.chunksX) * FarmField.ChunkCells, cz0 = (c / f.chunksX) * FarmField.ChunkCells;
            for (int cz = cz0; cz < Mathf.Min(f.rows, cz0 + FarmField.ChunkCells); cz++)
                for (int cx = cx0; cx < Mathf.Min(f.cols, cx0 + FarmField.ChunkCells); cx++) PaintCell(cz * f.cols + cx);
            if (FarmFieldRenderer.Instance != null) FarmFieldRenderer.Instance.MarkDirty(f, c);
            if (ridges != null) ridges.Mark(c);
            f.chunkDirty[c] = false;
            any = true;
        }
        shownVersion = f.Version;
        if (any && GroundTexture != null) { GroundTexture.SetPixels32(pixels); GroundTexture.Apply(true, false); TextureUploads++; }
        if (ridges != null) ridges.Rebuild(all);
    }

    private static readonly Color32 untilled = new Color32(150, 128, 92, 255), cultivated = new Color32(128, 98, 68, 255), ploughed = new Color32(110, 82, 56, 255),
        sown = new Color32(104, 80, 54, 255), stubble = new Color32(204, 174, 110, 255), weed = new Color32(92, 128, 52, 255), stone = new Color32(108, 92, 72, 255),
        straw = new Color32(196, 170, 104, 255), swath = new Color32(150, 170, 80, 255), dead = new Color32(120, 100, 60, 255), black = new Color32(20, 13, 8, 255), crest = new Color32(188, 152, 108, 255), strawRow = new Color32(232, 204, 136, 255);

    /// <summary>Base colour of a cell (before furrows, weeds and stones).</summary>
    public static Color32 CellColor(FarmField f, int i)
    {
        Color32 c;
        switch ((Ground)f.ground[i])
        {
            case Ground.Cultivated: c = cultivated; break;
            case Ground.Ploughed: c = ploughed; break;
            case Ground.Sown: c = f.Has(i, CellFlags.Withered) ? dead : Cover(f, i); break;
            case Ground.Stubble: c = stubble; break;
            default: c = untilled; break;
        }
        if (f.Has(i, CellFlags.Mulched)) c = Lerp(c, straw, 0.7f);
        float wet = Mathf.Clamp01(f.Get(FieldLayer.Moisture, i));
        if (f.ground[i] != (byte)Ground.Untilled || wet > 0.6f) c = Lerp(c, new Color32((byte)(c.r * 0.55f), (byte)(c.g * 0.5f), (byte)(c.b * 0.45f), 255), wet * 0.8f);
        if (f.Get(FieldLayer.Moisture, i) > 1.03f) c = Lerp(c, new Color32(70, 80, 84, 255), 0.5f);   // standing water
        return c;
    }

    /// <summary>Soil under a crop: the thicker it stands, the more of its own colour (seen from high up the field has no edge where the plants stop being drawn).</summary>
    private static Color32 Cover(FarmField f, int i)
    {
        float g = Mathf.Min(1f, f.Get(FieldLayer.Growth, i)); if (g < 0.2f) return sown;
        return Lerp(sown, Lerp(new Color32(86, 104, 48, 255), new Color32(176, 140, 74, 255), Mathf.Clamp01((g - 0.84f) / 0.16f)), Mathf.Clamp01((g - 0.2f) * 0.9f));
    }

    private void PaintCell(int i)
    {
        var f = Field;
        int n = PixelsPerCell, px0 = (i % f.cols) * n, py0 = (i / f.cols) * n;
        Color32 baseC = CellColor(f, i);
        var g = (Ground)f.ground[i];
        bool rows = g == Ground.Ploughed || g == Ground.Sown || g == Ground.Cultivated;
        float weeds = f.Get(FieldLayer.Weeds, i);
        int stones = f.stones[i];
        bool sw = f.Has(i, CellFlags.Swath);
        if (f.cellSize < 1f) weeds *= 0.6f;   // small cells: tufts, not a carpet
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color32 c = baseC;
                if (rows)
                {   // furrows along the rows: dark in the trough, dry and pale on the crest, with clods
                    int pr = Mathf.Max(2, Mathf.RoundToInt(n * FieldRidges.Spacing / f.cellSize)), rx = x % pr; bool trough = rx == 0 || rx == pr - 1 && pr > 3; float k = g == Ground.Ploughed ? 1f : g == Ground.Sown ? 0.7f : 0.5f, clod = f.Hash01(i * 64 + y * n + x, 31);
                    c = trough ? Lerp(c, black, 0.36f * k) : Lerp(c, crest, 0.22f * k); c = Lerp(c, clod < 0.5f ? black : crest, Mathf.Abs(clod - 0.5f) * 0.2f * k);
                }
                else if (g == Ground.Stubble)
                {   // cut rows: pale stems, soil between them
                    int pr = Mathf.Max(2, Mathf.RoundToInt(n * FieldRidges.Spacing / f.cellSize)), rx = x % pr; if (rx == 0 || rx == pr - 1 && pr > 3) c = Lerp(c, ploughed, 0.4f);
                }
                float h = f.Hash01(i * 16 + y * n + x, 5);
                if (weeds > 0.15f && h < weeds * 0.5f) c = Lerp(c, weed, 0.75f);
                if (stones > 0 && h > 1f - (f.cellSize < 1f ? 0.025f : 0.08f) * stones) c = Lerp(c, stone, 0.4f);   // a hint only: one pale pixel is a metre wide on the ground and read as spilt white powder
int run = Mathf.Max(1, Mathf.RoundToInt(n * FieldRidges.Spacing / f.cellSize)); if (FieldRidges.IsStraw(f, i, (i % f.cols * n + x) / run)) c = Lerp(sw ? swath : strawRow, straw, f.Hash01(i * 64 + y * n + x, 41));
                pixels[(py0 + y) * texW + px0 + x] = c;
            }
    }

    private static Color32 Lerp(Color32 a, Color32 b, float t) => new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);

    /// <summary>Minimap colour for the map layer (Fields page / map: crop, moisture, ground or yield).</summary>
    public void RefreshIcon()
    {
        if (icon == null || Field == null) return;
        var ff = FarmFields.Instance;
        var s = FarmSim.Look(Field);
        var layer = ff != null ? ff.MapLayer : FieldMapLayer.Crop;
        icon.color = LayerColor(s, layer);
        icon.letter = FarmCoreFields.Number(Field, Field.id).ToString();   // field number on the map (FS); colour = layer
        icon.size = Mathf.Max(icon.size, 18f);
    }

    public static Color LayerColor(FieldSummary s, FieldMapLayer layer)
    {
        switch (layer)
        {
            case FieldMapLayer.Moisture: return Color.Lerp(new Color(0.85f, 0.6f, 0.3f), new Color(0.2f, 0.45f, 0.95f), Mathf.Clamp01(s.moisture));
            case FieldMapLayer.Ground: return s.sown > 0 ? new Color(0.3f, 0.6f, 0.25f) : s.ploughed + s.cultivated > s.cells / 2 ? new Color(0.45f, 0.32f, 0.2f) : new Color(0.75f, 0.65f, 0.45f);
            case FieldMapLayer.Job:   // what the field asks for: gold cut it, blue water it, green leave it to grow, brown sow it, red plough it
                if (s.ripe > 0) return new Color(1f, 0.8f, 0.1f);
                if (s.Planted) return s.dry * 3 > s.sown ? new Color(0.2f, 0.5f, 1f) : new Color(0.3f, 0.7f, 0.25f);
                return (s.ploughed + s.cultivated) * 2 > s.cells ? new Color(0.5f, 0.33f, 0.18f) : new Color(0.9f, 0.3f, 0.2f);
            case FieldMapLayer.Yield: return s.Planted ? Color.Lerp(new Color(0.9f, 0.25f, 0.2f), new Color(0.25f, 0.85f, 0.3f), Mathf.Clamp01(s.yieldFactor)) : new Color(0.5f, 0.5f, 0.5f);
            default:
                if (!s.Planted) return MinimapIcon.DefaultColor(MinimapIconKind.Field);
                var eco = EconomyManager.Instance;
                var c = eco != null ? eco.FieldCrop(s.mainCrop) : null;
                return c != null ? new Color(c.r, c.g, c.b) : new Color(0.4f, 0.7f, 0.3f);
        }
    }

    // ------------------------------------------------------------------ interaction

    /// <summary>The point of the field the player is looking at (camera ray on the field plane), else the field centre.</summary>
    public Vector3 LookPoint()
    {
        var cam = Camera.main;
        if (cam != null && Field != null)
        {
            Ray r = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float dy = r.direction.y;
            if (Mathf.Abs(dy) > 0.01f)
            {
                float t = (Field.center.y + 0.05f - r.origin.y) / dy;
                if (t > 0f && t < 12f) { Vector3 p = r.origin + r.direction * t; if (Field.Contains(p, 0.5f)) return p; }
            }
            Vector3 o = cam.transform.position;
            if (Field.Contains(o, 1f)) return o;
        }
        return Field != null ? Field.center : transform.position;
    }

    public override string InteractionPrompt => Loc.Display(PromptRaw(LookPoint()));

    public string PromptRaw(Vector3 at)
    {
        var ff = FarmFields.Instance;
        if (ff == null || Field == null) return "";
        return ActionText(ff, Field, at) + "\n" + FieldOverlay.Line(Field, at) + "   " + FcText.R("[Q] Field details");
    }

    public static string ActionText(FarmFields ff, FarmField f, Vector3 at)
    {
        var plan = ff.PlanHand(f, at, false);
        var eco = EconomyManager.Instance;
        switch (plan.action)
        {
            case FarmFields.HandAction.Harvest: return FcText.R("[E] Harvest");
            case FarmFields.HandAction.Sow: return FcText.R("[E] Plant") + " " + FcText.CropName(plan.detail) + " (" + (eco != null ? eco.Seeds(plan.detail) : 0) + ")";
            case FarmFields.HandAction.Hoe: return FcText.R("[E] Hoe the soil");
            case FarmFields.HandAction.Sample: return FcText.R("[E] Take a soil sample") + " (" + ff.Items(FarmFields.KitId) + ")";
            case FarmFields.HandAction.Spread: return FcText.R("[E] Spread") + " " + FcData.AmendName(FcData.Amendment(plan.detail)) + " (" + ff.Bags(plan.detail) + ")";
            case FarmFields.HandAction.Leach: return FcText.R("[E] Leach the salts");
            case FarmFields.HandAction.Treat: var cure = FieldPests.OwnedCure(f); return FcText.R("[E] Treat") + " " + CropsData.Name(CropsData.Pest(f.pest)) + ": " + CropsData.Name(cure);
            case FarmFields.HandAction.Water: return FcText.R("[E] Water");
        }
        var s = FarmSim.Look(f);
        if (s.Planted) return FcText.CropName(s.mainCrop) + " " + Mathf.FloorToInt(s.growth * 100f) + "% - " + FcText.R(IdleHint(s));
        return ff.HasAnySeed() ? FcText.R("Plow the field with the tractor") : FcText.R("No seeds - buy them at a Farm Shop");
    }

    /// <summary>Nothing to do on this patch of a planted field: say what comes next instead of a dead [E].</summary>
    public static string IdleHint(FieldSummary s) => s.sown < s.cells * 0.9f ? "This patch is sown - work the bare soil next to it" : "Growing - nothing to do here now";

    public override void Interact()
    {
        base.Interact();
        var ff = FarmFields.Instance;
        if (ff == null || Field == null) return;
        if (NetSession.IsClient) { FarmNet.ForwardHandJob(LookPoint()); return; }   // co-op: the host does the job where you look
        string msg = ff.HandJob(LookPoint());
        if (!string.IsNullOrEmpty(msg) && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg);
    }

    /// <summary>Q / Y on foot: open the Fields page on this field.</summary>
    public bool SecondaryInteract()
    {
        if (FieldsPage.Instance == null) return false;
        FieldsPage.Instance.Open(Field);
        return true;
    }
}

/// <summary>The field info overlay: what you see when you look at a field (crop, stage, water, soil test, expected yield, limiting factor).</summary>
public static class FieldOverlay
{
    /// <summary>One line for the prompt (translated, not shaped).</summary>
    public static string Line(FarmField f, Vector3 at)
    {
        var ff = FarmFields.Instance;
        var s = FarmSim.Look(f);
        int i = f.CellAt(at);
        var sb = new StringBuilder();
        sb.Append(FarmFields.FieldName(f)).Append(" · ").Append(FcText.Area(f.Area));
        if (s.Planted)
        {
            sb.Append(" · ").Append(FcText.CropName(s.mainCrop));
            if (i >= 0 && f.ground[i] == (byte)Ground.Sown && f.crop[i] != 0)
                sb.Append(" ").Append(FcText.R(FarmAgronomy.Stage(f.Get(FieldLayer.Growth, i)))).Append(" ").Append(Mathf.FloorToInt(Mathf.Min(1f, f.Get(FieldLayer.Growth, i)) * 100f)).Append("%");
            sb.Append(" · ").Append(FcText.R("Expected")).Append(" ").Append(Kg(s.forecastKg)).Append(" ").Append(FcText.R("of")).Append(" ").Append(Kg(s.potentialKg));
            sb.Append('\n').Append(Trouble(f, s));
        }
        float m = i >= 0 ? f.Get(FieldLayer.Moisture, i) : s.moisture;
        sb.Append(" · ").Append(FcText.R("Water")).Append(" ").Append(FcText.Pct(m));
        if (ff != null && ff.Sampled(f)) sb.Append(" · N ").Append(s.n.ToString("F0")).Append(" P ").Append(s.p.ToString("F0")).Append(" K ").Append(s.k.ToString("F0")).Append(" pH ").Append(s.ph.ToString("F1")).Append(" EC ").Append(s.ec.ToString("F1"));
        if (s.weeds > 0.3f) sb.Append(" · ").Append(FcText.R("Weeds")).Append(" ").Append(FcText.Pct(s.weeds));
        if (!string.IsNullOrEmpty(f.pest)) sb.Append(" · ").Append(CropsData.Name(CropsData.Pest(f.pest))).Append("!");
        return sb.ToString();
    }

    /// <summary>The one thing that costs this crop most, how much, and what to do ("Short of water: -18% - water more often"). Translated, not shaped.</summary>
    public static string Trouble(FarmField f, FieldSummary s)
    {
        var ff = FarmFields.Instance;
        if (s.limiting < 0) return FcText.R("Nothing holds this crop back");
        if (ff != null && !ff.Sampled(f) && CellFactors.NeedsTest(s.limiting)) return FcText.R("The soil holds it back: take a soil sample to see why");
        string what = f.basin && s.limiting == 6 && Paddies.Rice(f) ? FcText.R("Open the gate: fill the basin") : FcText.R(CellFactors.Advice(s.limiting));
        return FcText.R(CellFactors.Trouble[s.limiting]) + ": -" + Mathf.RoundToInt((1f - s.factors.Get(s.limiting)) * 100f) + "% · " + what;
    }

    public static string Kg(float kg) => kg >= 1000f ? (kg / 1000f).ToString("0.0") + " t" : kg.ToString("F0") + " " + FcText.R("kg");
}
