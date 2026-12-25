using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The relief of worked soil: a ridge every half metre along the rows of ploughed, sown and cultivated cells and a low bank of
/// straw where the combine laid it, lit like the ground it stands on (same material, same cell texture), so a pass of the plough
/// is seen from the seat and in low sun. Ploughed slices lean over and break into clods, seed rows are low and even. Wheels press
/// the ridges flat (Press) until the soil is worked again. Drawn in patches of 16 m or so: only patches that changed are rebuilt
/// and only near ones are drawn, so a hectare costs no more than a garden. No collider: wheels and feet use the field's own.
/// </summary>
public class FieldRidges
{
    public const float Spacing = 0.5f, Lift = 0.036f, SwathHeight = 0.2f;
    public int Ridges { get { int n = 0; foreach (var p in patches) n += p.count; return n; } }
    /// <summary>Patches drawn after the last Show (tests).</summary>
    public int Shown { get; private set; }

    private class Patch { public Mesh mesh; public GameObject go; public Vector3 mid; public int cx, cz, count; public bool dirty = true; }
    private readonly FarmField f; private readonly Transform parent; private readonly Material soil;
    private readonly int per, size, px, pz;
    private readonly Patch[] patches; private readonly byte[] pressed, seen;
    private static readonly Dictionary<int, (Vector3[] v, Vector3[] n, Vector2[] uv, Vector4[] tan, int[] t)> scratch = new Dictionary<int, (Vector3[], Vector3[], Vector2[], Vector4[], int[])>();

    public static float Height(Ground g) => g == Ground.Ploughed ? 0.12f : g == Ground.Sown ? 0.06f : g == Ground.Cultivated ? 0.045f : 0f;
    public static float Reach { get { int p = GraphicsEnhancer.Preset; return p <= 0 ? 28f : p == 1 ? 45f : p == 2 ? 70f : 95f; } }

    /// <summary>Null when there is no material to draw it with.</summary>
    public static FieldRidges Create(FarmField f, Transform parent, Material soil) => soil == null ? null : new FieldRidges(f, parent, soil);

    private FieldRidges(FarmField f, Transform parent, Material soil)
    {
        this.f = f; this.parent = parent; this.soil = soil;
        per = Mathf.Max(1, Mathf.RoundToInt(f.cellSize / Spacing)); size = f.cellSize < 0.75f ? FarmField.ChunkCells * 2 : FarmField.ChunkCells;
        px = (f.cols + size - 1) / size; pz = (f.rows + size - 1) / size; patches = new Patch[px * pz];
        for (int i = 0; i < patches.Length; i++) { int cx = i % px * size, cz = i / px * size; patches[i] = new Patch { cx = cx, cz = cz, mid = new Vector3((Mathf.Min(f.cols, cx + size) + cx) * 0.5f * f.cellSize - f.width * 0.5f, 0f, (Mathf.Min(f.rows, cz + size) + cz) * 0.5f * f.cellSize - f.depth * 0.5f) }; }
        pressed = new byte[f.cols * f.rows * per]; seen = (byte[])f.ground.Clone();
    }

    /// <summary>Cells of this chunk changed: its patch (and the one before and after it along the rows) is drawn anew.</summary>
    public void Mark(int chunk)
    {
        int cx = chunk % f.chunksX * FarmField.ChunkCells, cz = chunk / f.chunksX * FarmField.ChunkCells;
        for (int z = cz; z < Mathf.Min(f.rows, cz + FarmField.ChunkCells); z++) for (int x = cx; x < Mathf.Min(f.cols, cx + FarmField.ChunkCells); x++)
        { int i = z * f.cols + x; if (seen[i] == f.ground[i]) continue; seen[i] = f.ground[i]; for (int k = 0; k < per; k++) pressed[i * per + k] = 0; }
        Dirty(cx, cz - 1); Dirty(cx, cz); Dirty(cx, cz + FarmField.ChunkCells);
    }
    private void Dirty(int cx, int cz) { if (cx >= 0 && cz >= 0 && cx < f.cols && cz < f.rows) patches[cz / size * px + cx / size].dirty = true; }

    /// <summary>A wheel stands here (world point): it flattens the ridge, more so in wet soil.</summary>
    public void Press(Vector3 world, float half, bool wet)
    {
        Vector3 l = Quaternion.Inverse(f.Rotation) * (world - f.center); float w = f.cellSize / per; byte to = (byte)(wet ? 2 : 1);
        int cz = Mathf.FloorToInt((l.z + f.depth * 0.5f) / f.cellSize); if (cz < 0 || cz >= f.rows) return;
        int a = Mathf.RoundToInt((l.x - half + f.width * 0.5f) / w), b = Mathf.RoundToInt((l.x + half + f.width * 0.5f) / w); if (b <= a) b = a + 1;
        for (int k = Mathf.Max(0, a); k < Mathf.Min(f.cols * per, b); k++)
        { int id = cz * f.cols * per + k; if (pressed[id] >= to) continue; pressed[id] = to; Dirty(k / per, cz - 1); Dirty(k / per, cz); Dirty(k / per, cz + 1); }
    }

    private float At(int cx, int cz, int k)
    {
        if (cx < 0 || cz < 0 || cx >= f.cols || cz >= f.rows) return 0f;
        int i = cz * f.cols + cx; if (Straw(i, cx, k)) return SwathHeight;
        float h = Height((Ground)f.ground[i]); byte p = pressed[i * per + k]; return p == 0 ? h : h * (p == 1 ? 0.3f : 0.12f);
    }
    // the straw bank runs along the rows, one in every two metres
    private bool Straw(int i, int cx, int k) => IsStraw(f, i, cx * per + k);
    /// <summary>Mown hay lies in a bank every two metres; behind the combine there is one bank to a cut of three metres.</summary>
    public static bool IsStraw(FarmField f, int i, int ridge) => f.Has(i, CellFlags.Swath) ? ridge % 4 == 1 : ridge % 6 == 2 && f.ground[i] == (byte)Ground.Stubble && f.Has(i, CellFlags.Residue) && !f.Has(i, CellFlags.Mulched);

    /// <summary>Draw anew what changed; at most three patches a call unless all is asked for.</summary>
    public void Rebuild(bool all)
    {
        int left = all ? int.MaxValue : 3;
        foreach (var p in patches) if (p.dirty && left-- > 0) Build(p);
    }

    private void Build(Patch p)
    {
        p.dirty = false; p.count = 0; int count = size * size * per;
        if (!scratch.TryGetValue(count, out var s))
        {
            s = (new Vector3[count * 8], new Vector3[count * 8], new Vector2[count * 8], new Vector4[count * 8], new int[count * 12]);
            for (int i = 0; i < count * 8; i++) s.tan[i] = new Vector4(1f, 0f, 0f, -1f);
            for (int i = 0, o = 0; i < count; i++) for (int q = 0; q < 2; q++) { int a = i * 8 + q * 4; s.t[o++] = a; s.t[o++] = a + 2; s.t[o++] = a + 1; s.t[o++] = a + 1; s.t[o++] = a + 2; s.t[o++] = a + 3; }
            scratch[count] = s;
        }
        System.Array.Clear(s.v, 0, s.v.Length);
        float w = f.cellSize / per, d = f.cellSize, x0 = -f.width * 0.5f, z0 = -f.depth * 0.5f; int n = 0;
        for (int cz = p.cz; cz < Mathf.Min(f.rows, p.cz + size); cz++) for (int cx = p.cx; cx < Mathf.Min(f.cols, p.cx + size); cx++) for (int k = 0; k < per; k++)
        {
            float h = At(cx, cz, k); if (h <= 0f) continue;
            int o = p.count++ * 8, col = cx * per + k; bool straw = h == SwathHeight, slice = f.ground[cz * f.cols + cx] == (byte)Ground.Ploughed && !straw;
            // the two ends of a ridge: shared with the next cell along the row, so the line has no gaps but does wander
            float rough = straw ? 0.45f : slice ? 0.5f : 0.25f, lean = slice ? 0.09f : 0f, side = straw ? 0.16f : slice ? 0.1f : 0.03f;
            float a = Mathf.Min(h, At(cx, cz - 1, k)) * (1f + (N(col, cz, 1) - 0.5f) * rough), b = Mathf.Min(h, At(cx, cz + 1, k)) * (1f + (N(col, cz + 1, 1) - 0.5f) * rough);   // a ridge runs out where the worked soil ends
            float l = x0 + col * w, r = l + w, m0 = l + w * 0.5f + lean + (N(col, cz, 2) - 0.5f) * side * 2f, m1 = l + w * 0.5f + lean + (N(col, cz + 1, 2) - 0.5f) * side * 2f, z = z0 + cz * d, q = z + d;
            if (straw) { l -= 0.12f; r += 0.12f; }
            s.v[o] = new Vector3(l, 0f, z); s.v[o + 1] = new Vector3(m0, a, z); s.v[o + 2] = new Vector3(l, 0f, q); s.v[o + 3] = new Vector3(m1, b, q);
            s.v[o + 4] = s.v[o + 1]; s.v[o + 5] = new Vector3(r, 0f, z); s.v[o + 6] = s.v[o + 3]; s.v[o + 7] = new Vector3(r, 0f, q);
            float up = Mathf.Max(0.05f, w * 0.5f), wob = (b - a) / d; Vector3 left = new Vector3(-h / up * 1.3f, 1f, -wob).normalized, right = new Vector3(h / up * 1.3f, 1f, -wob).normalized;
            for (int i = 0; i < 4; i++) { s.n[o + i] = left; s.n[o + 4 + i] = right; }
            for (int i = 0; i < 8; i++) s.uv[o + i] = new Vector2((s.v[o + i].x - x0) / f.width, (s.v[o + i].z - z0) / f.depth);
            n++;
        }
        if (n == 0) { if (p.go != null) p.go.SetActive(false); return; }
        if (p.go == null)
        {
            p.mesh = new Mesh { name = f.name + " ridges" }; if (s.v.Length > 65000) p.mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            p.go = new GameObject("Ridges") { layer = 7 }; p.go.transform.SetParent(parent, false); p.go.transform.localPosition = new Vector3(0f, Lift, 0f);
            p.go.AddComponent<MeshFilter>().sharedMesh = p.mesh; var rend = p.go.AddComponent<MeshRenderer>(); rend.sharedMaterial = soil; rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.mesh.vertices = s.v; p.mesh.uv = s.uv; p.mesh.normals = s.n; p.mesh.tangents = s.tan; p.mesh.triangles = s.t;
            p.mesh.bounds = new Bounds(p.mid, new Vector3(size * f.cellSize + 1f, 0.8f, size * f.cellSize + 1f));
        }
        else { p.mesh.vertices = s.v; p.mesh.uv = s.uv; p.mesh.normals = s.n; }
        p.go.SetActive(true);
    }
    private float N(int col, int cz, int salt) => f.Hash01(col * 7919 + cz, salt);

    /// <summary>Only patches near the eye are drawn (the cell texture carries the rows further out).</summary>
    public void Show(Vector3 eye)
    {
        Vector3 l = Quaternion.Inverse(f.Rotation) * (eye - f.center); l.y = 0f; float reach = Reach + size * f.cellSize * 0.7f; Shown = 0;
        foreach (var p in patches) { if (p.go == null) continue; bool on = p.count > 0 && (p.mid - l).sqrMagnitude < reach * reach; if (on) Shown++; if (p.go.activeSelf != on) p.go.SetActive(on); }
    }

    public void Destroy() { foreach (var p in patches) if (p.mesh != null) Object.Destroy(p.mesh); }
}
