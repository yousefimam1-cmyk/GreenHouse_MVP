using UnityEngine;

/// <summary>
/// The relief of worked soil: a low ridge every half metre along the rows of ploughed, sown and cultivated cells, lit like
/// the ground it stands on (same material, same cell texture), so a pass of the plough is seen from the seat and in low sun.
/// One mesh per field, rebuilt when cells change (FarmFieldObject calls it with its texture, at most 7 times a second).
/// No collider: wheels and feet use the field's own. Very large fields keep the flat ground.
/// </summary>
public class FieldRidges
{
    public const float Spacing = 0.5f; public const int MaxRidges = 7000;
    public int Ridges { get; private set; }
    private readonly Mesh mesh; private readonly GameObject go; private readonly int perCell;
    private readonly Vector3[] v, n; private readonly Vector2[] uv;

    public static float Height(Ground g) => g == Ground.Ploughed ? 0.095f : g == Ground.Sown ? 0.055f : g == Ground.Cultivated ? 0.035f : 0f;

    /// <summary>Null when the field is too large for it.</summary>
    public static FieldRidges Create(FarmField f, Transform parent, Material soil)
    {
        int per = Mathf.Max(1, Mathf.RoundToInt(f.cellSize / Spacing));
        return f.cols * f.rows * per > MaxRidges || soil == null ? null : new FieldRidges(f, parent, soil, per);
    }

    private FieldRidges(FarmField f, Transform parent, Material soil, int per)
    {
        perCell = per; int count = f.cols * f.rows * per;
        v = new Vector3[count * 8]; n = new Vector3[count * 8]; uv = new Vector2[count * 8]; var tan = new Vector4[count * 8]; var t = new int[count * 12];
        for (int i = 0; i < n.Length; i++) { n[i] = Vector3.up; tan[i] = new Vector4(1f, 0f, 0f, -1f); }
        for (int i = 0, o = 0; i < count; i++) for (int s = 0; s < 2; s++) { int a = i * 8 + s * 4; t[o++] = a; t[o++] = a + 2; t[o++] = a + 1; t[o++] = a + 1; t[o++] = a + 2; t[o++] = a + 3; }
        mesh = new Mesh { name = f.name + " ridges" }; if (v.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = v; mesh.uv = uv; mesh.normals = n; mesh.tangents = tan; mesh.triangles = t;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(f.width + 1f, 1f, f.depth + 1f));
        go = new GameObject("Ridges") { layer = 7 }; go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(0f, 0.036f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = soil; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static float At(FarmField f, int cx, int cz) => cx < 0 || cz < 0 || cx >= f.cols || cz >= f.rows ? 0f : Height((Ground)f.ground[cz * f.cols + cx]);

    public void Rebuild(FarmField f)
    {
        Ridges = 0; float w = f.width / (f.cols * perCell), d = f.depth / f.rows, x0 = -f.width * 0.5f, z0 = -f.depth * 0.5f;
        for (int cz = 0; cz < f.rows; cz++) for (int cx = 0; cx < f.cols; cx++)
        {
            float h = At(f, cx, cz), a = Mathf.Min(h, At(f, cx, cz - 1)), b = Mathf.Min(h, At(f, cx, cz + 1));   // a ridge runs out where the worked soil ends
            for (int k = 0; k < perCell; k++)
            {
                int id = (cz * f.cols + cx) * perCell + k, o = id * 8;
                if (h <= 0f) { for (int i = 0; i < 8; i++) v[o + i] = Vector3.zero; continue; }
                Ridges++;
                float l = x0 + (cx * perCell + k) * w, r = l + w, m = l + w * 0.5f, p = z0 + cz * d, q = p + d, wob = (f.Hash01(id, 9) - 0.5f) * 0.02f, tilt = h / (w * 0.5f) * 1.25f;
                v[o] = new Vector3(l, 0f, p); v[o + 1] = new Vector3(m, a, p); v[o + 2] = new Vector3(l, 0f, q); v[o + 3] = new Vector3(m, b, q);
                v[o + 4] = v[o + 1]; v[o + 5] = new Vector3(r, 0f, p); v[o + 6] = v[o + 3]; v[o + 7] = new Vector3(r, 0f, q);
                Vector3 left = new Vector3(-tilt - wob, 1f, wob * 2f).normalized, right = new Vector3(tilt - wob, 1f, wob * 2f).normalized;
                for (int i = 0; i < 4; i++) { n[o + i] = left; n[o + 4 + i] = right; }
                for (int i = 0; i < 8; i++) uv[o + i] = new Vector2((v[o + i].x - x0) / f.width, (v[o + i].z - z0) / f.depth);
            }
        }
        if (go.activeSelf != Ridges > 0) go.SetActive(Ridges > 0);
        if (Ridges > 0) { mesh.vertices = v; mesh.normals = n; mesh.uv = uv; }
    }

    public void Destroy() { if (mesh != null) Object.Destroy(mesh); }
}
