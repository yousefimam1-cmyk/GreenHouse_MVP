using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Crops on the FarmCore fields, drawn with Graphics.RenderMeshInstanced (no GameObjects): per field chunk (16 x 16 cells) one
/// instance list per crop and growth stage (seedling, young, grown, ripe), rebuilt only when cells of that chunk change.
/// Meshes are the FarmCrops stage models (CropVisuals), else a tinted tuft. Chunks are frustum-culled and drawn up to a
/// distance that follows the graphics preset; plants per cell thin out with the preset too.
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
        public int count;
    }

    private class Look { public Mesh mesh, far; public Material[] mats, farMats; }

    private readonly Dictionary<FarmField, Chunk[]> fields = new Dictionary<FarmField, Chunk[]>();
    private readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();
    private readonly Plane[] planes = new Plane[6];

    public int InstanceCount { get; private set; }
    public int DrawnLastFrame { get; private set; }
    public int BatchesLastFrame { get; private set; }

    public static float DrawDistance { get { int p = GraphicsEnhancer.Preset; return p <= 0 ? 70f : p == 1 ? 110f : p == 2 ? 160f : 240f; } }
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
                int stage = CropVisuals.StageIndex(g);
                int key = f.crop[i] * 8 + stage;
                List<Matrix4x4> list;
                if (!ch.lists.TryGetValue(key, out list)) ch.lists[key] = list = new List<Matrix4x4>();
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
                        float s = (pair ? 1f : 0.85f) + 0.3f * f.Hash01(i, 23 + a + b);
                        list.Add(Matrix4x4.TRS(f.center + rot * lp, rot * Quaternion.Euler(0f, yaw, 0f), Vector3.one * s * StageScale(key)));
                        ch.count++;
                    }
            }
        // reuse each key's instance array when its size did not change (growth ticks rebuild chunks all day: no garbage)
        foreach (var kv in ch.lists)
        {
            int cnt = kv.Value.Count;
            Matrix4x4[] arr;
            if (cnt == 0) { if (ch.arrays.ContainsKey(kv.Key)) ch.arrays.Remove(kv.Key); continue; }
            if (ch.arrays.TryGetValue(kv.Key, out arr) && arr != null && arr.Length == cnt) kv.Value.CopyTo(arr);
            else ch.arrays[kv.Key] = kv.Value.ToArray();
        }
        if (minX <= maxX)
        {
            var min = new Vector3(minX, minY, minZ); var max = new Vector3(maxX, maxY, maxZ);
            ch.bounds = new Bounds((min + max) * 0.5f + Vector3.up, (max - min) + new Vector3(f.cellSize * 2f, 3f, f.cellSize * 2f));
        }
        InstanceCount += ch.count - before;
        ch.dirty = false;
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
            if (own != null && TreeModels.Part(own, 1, out l.far, out fm)) { l.farMats = new[] { new Material(fm) { name = fm.name + " (field)" } }; l.farMats[0].enableInstancing = true; if (key % 8 == 3 && (own == "Crops/Wheat_4" || own == "Crops/Rice_4")) TreeModels.Ripe(l.farMats[0]); if (key % 8 < 3) Rp.SetColor(l.farMats[0], Rp.GetColor(fm) * new Color(0.72f, 0.72f, 0.7f, 1f)); if (key % 8 == 0) { l.far = null; l.farMats = null; } }   // young plants: the far card was brighter and fuller than the plant itself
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
        looks[key] = l;
        return l;
    }

    private void Update()
    {
        DrawnLastFrame = 0; BatchesLastFrame = 0;
        var ff = FarmFields.Instance;
        if (ff == null) return;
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
                if (ch.dirty) Rebuild(f, c, ch);
                if (ch.count == 0) continue;
                if (cull && (Mathf.Sqrt(ch.bounds.SqrDistance(eye)) > far || !GeometryUtility.TestPlanesAABB(planes, ch.bounds))) continue;
                float dist = cull ? Mathf.Sqrt(ch.bounds.SqrDistance(eye)) : 0f; Draw(ch, dist > 38f, dist <= StubbleReach);
            }
        }
    }

    private void Draw(Chunk ch, bool far, bool stubble)
    {
        foreach (var kv in ch.arrays)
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
            DrawnLastFrame += arr.Length;
        }
    }
}
