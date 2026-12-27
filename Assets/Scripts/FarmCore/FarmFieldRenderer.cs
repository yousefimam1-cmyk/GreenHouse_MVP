using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Crops on the FarmCore fields, drawn with Graphics.RenderMeshInstanced (no GameObjects): per field chunk (16 x 16 cells) one
/// instance list per crop and growth stage (seedling, young, grown, ripe), rebuilt only when cells of that chunk change.
/// Meshes are the FarmCrops stage models (CropVisuals), else a tinted tuft. Chunks are frustum-culled and drawn up to a
/// distance that follows the graphics preset; plants per cell thin out with the preset too.
/// Three steps by distance: whole plants near the eye, a flat card for each plant, and far away a quarter of the cards, wider, so
/// a hectare stays full to the horizon for a tenth of the triangles. A field does not change its look in one moment: every plant
/// has its own time for the next stage and grows up to its height in between (Shown).
/// </summary>
public class FarmFieldRenderer : MonoBehaviour
{
    public static FarmFieldRenderer Instance { get; private set; }
    private const int Batch = 1023;

    private class Chunk
    {
        public Bounds bounds;
        public bool dirty = true;
        public readonly Dictionary<int, List<Matrix4x4>> lists = new Dictionary<int, List<Matrix4x4>>();
        public readonly Dictionary<int, Matrix4x4[]> arrays = new Dictionary<int, Matrix4x4[]>();
        public readonly Dictionary<int, Matrix4x4[]> thin = new Dictionary<int, Matrix4x4[]>();   // every 4th plant, wider: far away
        public int count; public float grown;
    }

    private class Look { public Mesh mesh, far; public Material[] mats, farMats; public float high; public int tris, farTris; }

    private readonly Dictionary<FarmField, Chunk[]> fields = new Dictionary<FarmField, Chunk[]>();
    private readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();
    private readonly Plane[] planes = new Plane[6];

    public int InstanceCount { get; private set; }
    public int DrawnLastFrame { get; private set; }
    public int BatchesLastFrame { get; private set; }

    /// <summary>Triangles handed to the graphics card in the last frame (without shadows).</summary>
    public int TrianglesLastFrame { get; private set; }

    public static float DrawDistance { get { int p = GraphicsEnhancer.Preset; return p <= 0 ? 160f : p == 1 ? 260f : p == 2 ? 450f : 650f; } }
    /// <summary>Whole plants (with shadows) up to here, cards behind it.</summary>
    public static float PlantReach { get { int p = GraphicsEnhancer.Preset; return p <= 0 ? 14f : p == 1 ? 20f : p == 2 ? 28f : 38f; } }
    /// <summary>One card for every plant up to here, a quarter of them behind it.</summary>
    public static float CardReach { get { int p = GraphicsEnhancer.Preset; return p <= 0 ? 45f : p == 1 ? 60f : p == 2 ? 85f : 130f; } }
    private const float ThinWide = 1.8f;
    /// <summary>Plants per cell edge (2 = four plants per 2 m cell).</summary>
    public static int PlantsPerEdge => GraphicsEnhancer.Preset <= 0 ? 1 : 2;

    public static FarmFieldRenderer Ensure()
    {
        if (Instance != null) return Instance;
        Instance = new GameObject("FarmCore Crops").AddComponent<FarmFieldRenderer>();
        return Instance;
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void MarkDirty(FarmField f, int chunk)
    {
        var arr = Chunks(f);
        if (chunk >= 0 && chunk < arr.Length) arr[chunk].dirty = true;
    }

    public void Forget(FarmField f) { if (f != null) fields.Remove(f); }

    private Chunk[] Chunks(FarmField f)
    {
        Chunk[] arr;
        if (fields.TryGetValue(f, out arr)) return arr;
        arr = new Chunk[f.chunksX * f.chunksZ];
        for (int i = 0; i < arr.Length; i++) arr[i] = new Chunk();
        fields[f] = arr;
        return arr;
    }

    /// <summary>Rebuild the instance lists of one chunk from its cells.</summary>
    private void Rebuild(FarmField f, int c, Chunk ch)
    {
        foreach (var l in ch.lists.Values) l.Clear();
        foreach (var l in thinLists.Values) l.Clear();
        ch.grown = Grown(f, c);
        int before = ch.count; ch.count = 0;
        int cx0 = (c % f.chunksX) * FarmField.ChunkCells, cz0 = (c / f.chunksX) * FarmField.ChunkCells;
        int n = f.cellSize > 1.5f ? PlantsPerEdge : 1;   // small cells: one plant, on some of them
        bool small = f.cellSize < 0.75f, thin = GraphicsEnhancer.Preset < 2;
        var rot = f.Rotation;
        float step = f.cellSize / n;
        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        for (int cz = cz0; cz < Mathf.Min(f.rows, cz0 + FarmField.ChunkCells); cz++)
            for (int cx = cx0; cx < Mathf.Min(f.cols, cx0 + FarmField.ChunkCells); cx++)
            {
                int i = cz * f.cols + cx;
                Vector3 cc = f.CellCenter(i);
                minX = Mathf.Min(minX, cc.x); minY = Mathf.Min(minY, cc.y); minZ = Mathf.Min(minZ, cc.z);
                maxX = Mathf.Max(maxX, cc.x); maxY = Mathf.Max(maxY, cc.y); maxZ = Mathf.Max(maxZ, cc.z);
                if (f.ground[i] == (byte)Ground.Stubble && !f.Has(i, CellFlags.Mulched)) { Stubble(f, i, rot, ch); continue; }
                if (small && (thin ? (cx & 1) + (cz & 1) != 0 : ((cx + cz) & 1) != 0)) continue;
                if (f.ground[i] != (byte)Ground.Sown || f.crop[i] == 0 || f.Has(i, CellFlags.Withered)) continue;
                float g = Mathf.Min(1f, f.Get(FieldLayer.Growth, i));
                Vector3 lc = f.LocalCellCenter(i);
                bool pair = !small && f.cellSize < 1.5f && !thin;   // 1 m cells: two plants on a diagonal, as dense as the small fields
                int na = pair ? 2 : n; if (pair) step = f.cellSize * 0.5f;
                for (int a = 0; a < na; a++)
                    for (int b = 0; b < na; b++)
                    {
                        if (pair && ((a + b + cx + cz) & 1) != 0) continue;
                        float jx = (f.Hash01(i * 4 + a * 2 + b, 3) - 0.5f) * step * (pair ? 0.22f : 0.4f), jz = (f.Hash01(i * 4 + a * 2 + b, 9) - 0.5f) * step * (pair ? 0.22f : 0.4f);
                        Vector3 lp = lc + new Vector3((a + 0.5f) * step - f.cellSize * 0.5f + jx, 0.05f, (b + 0.5f) * step - f.cellSize * 0.5f + jz);
                        float yaw = f.Hash01(i * 4 + a * 2 + b, 17) * 360f;
                        float s = (pair ? 1f : 0.85f) + 0.3f * f.Hash01(i, 23 + a + b), part;
                        float own = f.Hash01(i * 4 + a * 2 + b, 71); int stage, band = 0;
                        if (g > TurnFrom && Turns(f.crop[i]))
                        {   // grain: one field that turns from green over yellow-green to gold, the model changes half way, when both have the same colour
                            band = Mathf.RoundToInt(Ripeness(g, Wave(f, lp), own) * Bands); stage = band * 2 >= Bands ? 3 : 2; part = 1f; if (band == Bands) band = 0;
                        }
                        else stage = Shown(g, own, out part);
                        int key = f.crop[i] * 8 + stage;
                        s *= StageScale(key) * Mathf.Lerp(StartSize(key), 1f, part); key += band << BandShift;
                        Vector3 at = f.center + rot * lp; var turn = rot * Quaternion.Euler(0f, yaw, 0f);
                        ListOf(ch.lists, key).Add(Matrix4x4.TRS(at, turn, Vector3.one * s));
                        if (pair ? a == 0 && ((cx + cz) & 1) == 0 : na > 1 ? a == 0 && b == 0 : (cx & 1) + (cz & 1) == 0) ListOf(thinLists, key).Add(Matrix4x4.TRS(at, turn, new Vector3(s * ThinWide, s, s * ThinWide)));
                        ch.count++;
                    }
            }
        Pack(ch.lists, ch.arrays); Pack(thinLists, ch.thin);
        if (minX <= maxX)
        {
            var min = new Vector3(minX, minY, minZ); var max = new Vector3(maxX, maxY, maxZ);
            ch.bounds = new Bounds((min + max) * 0.5f + Vector3.up, (max - min) + new Vector3(f.cellSize * 2f, 3f, f.cellSize * 2f));
        }
        InstanceCount += ch.count - before;
        ch.dirty = false;
    }

    private static readonly Dictionary<int, List<Matrix4x4>> thinLists = new Dictionary<int, List<Matrix4x4>>();
    private static List<Matrix4x4> ListOf(Dictionary<int, List<Matrix4x4>> d, int key) { List<Matrix4x4> l; if (!d.TryGetValue(key, out l)) d[key] = l = new List<Matrix4x4>(); return l; }

    // reuse each key's instance array when its size did not change (growth ticks rebuild chunks all day: no garbage)
    private static void Pack(Dictionary<int, List<Matrix4x4>> lists, Dictionary<int, Matrix4x4[]> arrays)
    {
        foreach (var kv in lists)
        {
            int cnt = kv.Value.Count;
            Matrix4x4[] arr;
            if (cnt == 0) { if (arrays.ContainsKey(kv.Key)) arrays.Remove(kv.Key); continue; }
            if (arrays.TryGetValue(kv.Key, out arr) && arr != null && arr.Length == cnt) kv.Value.CopyTo(arr);
            else arrays[kv.Key] = kv.Value.ToArray();
        }
    }

    // ---- grain turns ripe
    /// <summary>Growth at which grain begins to turn, and the steps of colour from green to gold.</summary>
    public const float TurnFrom = 0.84f; public const int Bands = 14; private const int BandShift = 16;
    /// <summary>How far one plant has turned (0 green .. 1 gold). wave = slow noise over the field (-1..1), own = the plant's number (0..1):
    /// together a few percent of growth to either side, nothing at the beginning and at the end, so a field at 100 % is all gold.</summary>
    public static float Ripeness(float growth, float wave, float own)
    {
        float r = Mathf.Clamp01((growth - TurnFrom) / (1f - TurnFrom)); if (growth >= 0.999f) return 1f;
        return Mathf.Clamp01(r + (wave * 0.13f + (own - 0.5f) * 0.1f) * 4f * r * (1f - r));
    }
    private static float Wave(FarmField f, Vector3 l) => (Mathf.PerlinNoise(l.x / 19f + 40.3f + f.id * 7.7f, l.z / 19f + 81.9f) - 0.5f) * 2f;
    private readonly Dictionary<byte, bool> turns = new Dictionary<byte, bool>();
    private bool Turns(byte crop) { bool t; if (!turns.TryGetValue(crop, out t)) { string m = TreeModels.Crop(FcData.CropId(crop), 3); turns[crop] = t = m == "Crops/Wheat_4" || m == "Crops/Rice_4"; } return t; }

    // mean colours of our models (linear, measured on their textures): green and ripe, whole plant and far card
    private static readonly Color[] wheatMean = { new Color(0.149f, 0.242f, 0.050f), new Color(0.368f, 0.250f, 0.074f), new Color(0.133f, 0.230f, 0.042f), new Color(0.353f, 0.220f, 0.059f) },
        riceMean = { new Color(0.165f, 0.251f, 0.049f), new Color(0.345f, 0.253f, 0.055f), new Color(0.153f, 0.243f, 0.042f), new Color(0.335f, 0.231f, 0.044f) };
    /// <summary>What to multiply a model's colour with (linear) so that the plant looks turned by r.</summary>
    public static Color TurnTint(bool rice, bool card, bool ripeModel, float r)
    {
        var m = rice ? riceMean : wheatMean; int o = card ? 2 : 0; Color to = Color.Lerp(m[o], m[o + 1], r), from = m[o + (ripeModel ? 1 : 0)];
        return new Color(to.r / from.r, to.g / from.g, to.b / from.b, 1f);
    }
    private static void Tint(Material m, Color linear) { Color c = Rp.GetColor(m); Rp.SetColor(m, new Color(c.r * Mathf.Pow(linear.r, 1f / 2.2f), c.g * Mathf.Pow(linear.g, 1f / 2.2f), c.b * Mathf.Pow(linear.b, 1f / 2.2f), c.a)); }

    /// <summary>The look of a stage of grain on its way from green to gold.</summary>
    private Look Turning(int key)
    {
        int plain = key & 0xffff; float r = (key >> BandShift) / (float)Bands; bool gold = plain % 8 == 3; var from = GetLook(plain);
        bool rice = TreeModels.Crop(FcData.CropId((byte)(plain / 8)), 3) == "Crops/Rice_4"; var l = new Look { mesh = from.mesh, far = from.far, high = from.high, tris = from.tris, farTris = from.farTris };
        l.mats = Turned(from.mats, TurnTint(rice, false, gold, r), 1f, r, gold);
        // the green card is drawn darker than its texture (see GetLook): that goes away little by little
        if (from.farMats != null) l.farMats = Turned(from.farMats, TurnTint(rice, true, gold, r), Mathf.Lerp(FarGreen, 1f, r) / (gold ? 1f : FarGreen), r, gold);
        return l;
    }
    private const float FarGreen = 0.72f;
    private static Material[] Turned(Material[] src, Color tint, float dim, float r, bool warm)
    {
        var to = new Material[src.Length]; float d = Mathf.Pow(dim, 2.2f);
        for (int i = 0; i < src.Length; i++) if (src[i] != null) { to[i] = new Material(src[i]) { name = src[i].name + " turning" }; to[i].enableInstancing = true; if (warm && src[i].HasProperty("_SmoothnessRemapMax")) to[i].SetFloat("_SmoothnessRemapMax", 0.35f); Tint(to[i], tint * d); TreeModels.Ripe(to[i], r, warm); }
        return to;
    }

    // ---- growth without a jump
    /// <summary>The stage one plant shows (0..3) and how far it is through it (0..1). own = the plant's number 0..1: some are a little
    /// early, some late; from 88 % on more and more turn ripe, at 100 % all are.</summary>
    public static int Shown(float growth, float own, out float part)
    {
        part = 1f;
        if (growth >= 0.999f || own < (growth - 0.88f) / 0.12f) return 3;
        float g = Mathf.Clamp(growth + (own - 0.5f) * 0.16f * Mathf.Clamp01(growth * 6f), 0f, 0.998f); int stage = CropVisuals.StageIndex(g);
        part = Mathf.Clamp01(g * 3f - stage);
        return stage;
    }

    /// <summary>Size a plant starts a stage with: as high as the stage before it was at its end.</summary>
    private float StartSize(int key)
    {
        int stage = key % 8; if (stage == 0) return 0.4f; if (stage == 3) return 1f;
        var now = GetLook(key); var was = GetLook(key - 1); if (now == null || was == null || now.high <= 0.01f) return 0.7f;
        return Mathf.Clamp(was.high / now.high, 0.15f, 1f);
    }

    private static float Grown(FarmField f, int c)
    {
        float sum = 0f; int cx0 = (c % f.chunksX) * FarmField.ChunkCells, cz0 = (c / f.chunksX) * FarmField.ChunkCells, x1 = Mathf.Min(f.cols, cx0 + FarmField.ChunkCells), z1 = Mathf.Min(f.rows, cz0 + FarmField.ChunkCells);
        for (int cz = cz0; cz < z1; cz += 3) for (int cx = cx0; cx < x1; cx += 3) { int i = cz * f.cols + cx; if (f.ground[i] == (byte)Ground.Sown && f.crop[i] != 0) sum += Mathf.Min(1f, f.Get(FieldLayer.Growth, i)); }
        return sum;
    }

    private int lookAt; private float lookIn;
    /// <summary>One chunk after another, ten a second: has it grown by 1 % since it was laid out?</summary>
    private void Grow(FarmFields ff)
    {
        if ((lookIn -= Time.deltaTime) > 0f || ff.Fields.Count == 0) return;
        lookIn = 0.1f; int all = 0; foreach (var f in ff.Fields) all += Chunks(f).Length;
        if (all == 0) return;
        int k = lookAt = (lookAt + 1) % all;
        foreach (var f in ff.Fields)
        {
            var arr = Chunks(f); if (k >= arr.Length) { k -= arr.Length; continue; }
            if (arr[k].count > 0 && !arr[k].dirty && Mathf.Abs(Grown(f, k) - arr[k].grown) > 0.01f * 36f) arr[k].dirty = true;
            return;
        }
    }

    // ---- stubble: short cut stems in the rows, near the eye only
    public const int StubbleKey = 1;
    public static float StubbleReach { get { int p = GraphicsEnhancer.Preset; return p <= 0 ? 0f : p == 1 ? 14f : p == 2 ? 26f : 38f; } }
    private void Stubble(FarmField f, int i, Quaternion rot, Chunk ch)
    {
        if (GraphicsEnhancer.Preset <= 0) return;
        if (!ch.lists.TryGetValue(StubbleKey, out var list)) ch.lists[StubbleKey] = list = new List<Matrix4x4>();
        int n = Mathf.Max(1, Mathf.RoundToInt(f.cellSize / 0.5f)); Vector3 c = f.LocalCellCenter(i);
        for (int a = 0; a < n; a++) for (int b = 0; b < n; b++)
        {
            float r = f.Hash01(i * 16 + a * 4 + b, 61); Vector3 lp = c + new Vector3((a + 0.5f) * 0.5f - f.cellSize * 0.5f, 0.035f, (b + 0.5f) * 0.5f - f.cellSize * 0.5f);
            list.Add(Matrix4x4.TRS(f.center + rot * lp, rot * Quaternion.Euler(0f, r < 0.5f ? 0f : 180f, 0f), new Vector3(1f, 0.8f + 0.4f * r, 1f)));
            ch.count++;
        }
    }
    /// <summary>Half a metre of a cut row: a dozen stems, seen from both sides.</summary>
    public static Mesh StubbleMesh()
    {
        var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>(); var rnd = new System.Random(5); System.Func<float> R = () => (float)rnd.NextDouble();
        for (int k = 0; k < 12; k++)
        {
            float z = (k + R()) / 12f * 0.5f - 0.25f, x = (R() - 0.5f) * 0.13f, h = 0.09f + R() * 0.07f, a = R() * 6.283f, w = 0.008f + R() * 0.007f; var side = new Vector3(Mathf.Cos(a) * w, 0f, Mathf.Sin(a) * w); var foot = new Vector3(x, 0f, z); var tip = foot + new Vector3((R() - 0.5f) * 0.05f, h, (R() - 0.5f) * 0.05f);
            for (int s = 0; s < 2; s++)
            {
                int o = v.Count; v.Add(foot - side); v.Add(foot + side); v.Add(tip - side * 0.8f); v.Add(tip + side * 0.8f);
                Vector3 up = (new Vector3(side.z, 0f, -side.x).normalized * (s == 0 ? 0.5f : -0.5f) + Vector3.up).normalized; for (int q = 0; q < 4; q++) n.Add(up);
                if (s == 0) { t.Add(o); t.Add(o + 2); t.Add(o + 1); t.Add(o + 1); t.Add(o + 2); t.Add(o + 3); } else { t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o + 1); t.Add(o + 3); t.Add(o + 2); }
            }
        }
        var m = ProcMesh.Finish("Stubble", v, t); m.normals = n.ToArray(); return m;
    }

    private float StageScale(int key) { var l = GetLook(key); return l != null && l.mats != null && l.mats.Length > 0 && l.mats[0] != null && l.mats[0].name.StartsWith("FarmCore tuft") ? 0.35f + 0.25f * (key % 8) : 1f; }

    /// <summary>
    /// The crop pack's textures are painted very dark (ripe wheat reflects 16 / 6 / 1 %: next to sand it reads as black). Brought up
    /// here to what a field really reflects: green while it grows, ripe grain gold, ripe fodder still green.
    /// </summary>
    private static void Lift(Material m, string crop, bool ripe)
    {
        var c = FcData.Crop(crop);
        bool grain = CropVisuals.Resolve(crop) == "wheat";
        Color lin = !grain ? new Color(4f, 4f, 3.5f) : !ripe ? new Color(4f, 5f, 4f) : c != null && c.forage ? new Color(0.7f, 3.8f, 5f) : new Color(4.2f, 7.5f, 12f);
        // colours are given to a material in gamma space
        Rp.SetColor(m, new Color(Mathf.Pow(lin.r, 1f / 2.2f), Mathf.Pow(lin.g, 1f / 2.2f), Mathf.Pow(lin.b, 1f / 2.2f), 1f));
    }

    private Look GetLook(int key)
    {
        Look l;
        if (looks.TryGetValue(key, out l)) return l;
        if (key >> BandShift != 0) return looks[key] = Turning(key);
        string crop = FcData.CropId((byte)(key / 8));
        float g = (key % 8) / 3f;
        l = new Look();
        if (key == StubbleKey)
        {
            l.mesh = StubbleMesh(); l.mats = new[] { new Material(Build.Mat(new Color(0.83f, 0.7f, 0.42f), 0.08f)) { name = "Stubble" } }; l.mats[0].enableInstancing = true;
            return looks[key] = l;
        }
        Mesh mesh; Material[] mats;
        if (CropVisuals.TryGetMesh(crop, g, out mesh, out mats) && mesh != null && mats != null && mats.Length > 0)
        {
            l.mesh = mesh; Material fm; string own = TreeModels.Crop(crop, key % 8);
            if (own != null && TreeModels.Part(own, 1, out l.far, out fm)) { l.farMats = new[] { new Material(fm) { name = fm.name + " (field)" } }; l.farMats[0].enableInstancing = true; if (key % 8 == 3 && (own == "Crops/Wheat_4" || own == "Crops/Rice_4")) TreeModels.Ripe(l.farMats[0]); if (key % 8 < 3) Rp.SetColor(l.farMats[0], Rp.GetColor(fm) * new Color(FarGreen, FarGreen, 0.7f, 1f)); if (key % 8 == 0) { l.far = null; l.farMats = null; } }   // young plants: the far card was brighter and fuller than the plant itself
            l.mats = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++) { if (mats[i] == null) continue; l.mats[i] = new Material(mats[i]) { name = mats[i].name + " (instanced)" }; l.mats[i].enableInstancing = true; if (own == "Crops/Wheat_4" || own == "Crops/Rice_4") TreeModels.Ripe(l.mats[i]); if (own == null) Lift(l.mats[i], crop, key % 8 == 3); }
        }
        else
        {
            l.mesh = FoliageMeshes.GrassTuft(key % 4);
            var eco = EconomyManager.Instance;
            var def = eco != null ? eco.FieldCrop(crop) : null;
            Color c = g >= 0.99f && def != null ? new Color(def.r, def.g, def.b) : new Color(0.3f, 0.58f, 0.22f);
            var m = new Material(Build.Mat(c, 0.2f)) { name = "FarmCore tuft " + crop };
            m.enableInstancing = true;
            l.mats = new[] { m };
        }
        l.high = l.mesh != null ? l.mesh.bounds.max.y : 0f; l.tris = Triangles(l.mesh); l.farTris = Triangles(l.far);
        looks[key] = l;
        return l;
    }
    private static int Triangles(Mesh m) { int n = 0; if (m != null) for (int s = 0; s < Mathf.Max(1, m.subMeshCount); s++) n += (int)m.GetIndexCount(s) / 3; return n; }

    private const int RebuildsPerFrame = 12;   // a stage change on a hectare used to lay out all its chunks in one frame

    private void Update()
    {
        DrawnLastFrame = 0; BatchesLastFrame = 0; TrianglesLastFrame = 0;
        var ff = FarmFields.Instance;
        if (ff == null) return;
        Grow(ff); int rebuilds = RebuildsPerFrame;
        var cam = FoliageGrass.ViewCamera();
        bool cull = cam != null;
        if (cull) GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 eye = cull ? cam.transform.position : Vector3.zero;
        float far = DrawDistance;
        foreach (var f in ff.Fields)
        {
            var arr = Chunks(f);
            for (int c = 0; c < arr.Length; c++)
            {
                var ch = arr[c];
                if (ch.dirty && rebuilds > 0) { rebuilds--; Rebuild(f, c, ch); }
                if (ch.count == 0) continue;
                if (cull && (Mathf.Sqrt(ch.bounds.SqrDistance(eye)) > far || !GeometryUtility.TestPlanesAABB(planes, ch.bounds))) continue;
                float dist = cull ? Mathf.Sqrt(ch.bounds.SqrDistance(eye)) : 0f; Draw(ch, dist > PlantReach, dist > CardReach, dist <= StubbleReach);
            }
        }
    }

    private void Draw(Chunk ch, bool far, bool thin, bool stubble)
    {
        foreach (var kv in thin ? ch.thin : ch.arrays)
        {
            if (kv.Key == StubbleKey && !stubble) continue;
            var look = GetLook(kv.Key);
            if (look == null || look.mesh == null) continue;
            var arr = kv.Value; bool cards = far && look.far != null; var mesh = cards ? look.far : look.mesh; var mats = cards ? look.farMats : look.mats;
            for (int sub = 0; sub < mats.Length && sub < Mathf.Max(1, mesh.subMeshCount); sub++)
            {
                if (mats[sub] == null) continue;
                var rp = new RenderParams(mats[sub]) { shadowCastingMode = !cards && kv.Key != StubbleKey && GraphicsEnhancer.Preset >= 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, worldBounds = ch.bounds,
                    renderingLayerMask = 1u, lightProbeUsage = LightProbeUsage.CustomProvided, matProps = FoliageGrass.Ambient() };   // sky light: without it the shaded side of a crop is black
                for (int start = 0; start < arr.Length; start += Batch)
                {
                    Graphics.RenderMeshInstanced(rp, mesh, sub, arr, Mathf.Min(Batch, arr.Length - start), start);
                    BatchesLastFrame++;
                }
            }
            DrawnLastFrame += arr.Length; TrianglesLastFrame += arr.Length * (cards ? look.farTris : look.tris);
        }
    }
}
