using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What lies on one load bed (vehicle or trailer): loose crop as a heap that rises with every kilo, bales or crates for the rest.
/// The heap has the bed's own size (the model's json), so it stays between the boards.
/// </summary>
public sealed class BedLoad
{
    public enum Kind { Crates, Loose, Bales }

    [System.Serializable] private class BedSize { public float length, width, height; }
    [System.Serializable] private class BedFile { public BedSize bed; }
    private static readonly Dictionary<string, Vector3> sizes = new Dictionary<string, Vector3>();
    private static Mesh heapMesh; private static Texture2D speckle;
    private static readonly Dictionary<string, Material> grains = new Dictionary<string, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { sizes.Clear(); grains.Clear(); heapMesh = null; speckle = null; }

    private readonly Transform bed;
    private readonly Vector3 size;
    private readonly List<GameObject> pieces = new List<GameObject>();
    private Transform heap; private MeshRenderer heapLook; private string heapGood;
    private int state = -1;

    /// <summary>Share of the bed that shows (follows the load in under a second).</summary>
    public float Shown { get; private set; }
    /// <summary>Top of the heap above the load floor (m); 0 without one.</summary>
    public float HeapTop => heap != null && heap.gameObject.activeSelf ? heap.localScale.y : 0f;

    public BedLoad(Transform bed, VehicleDef d) { this.bed = bed; size = SizeOf(d); }

    /// <summary>Inside of the bed: width, height of the boards, length.</summary>
    public static Vector3 SizeOf(VehicleDef d)
    {
        var plain = new Vector3(1.4f, 0.45f, 1.9f);
        if (d == null || string.IsNullOrEmpty(d.model)) return plain;
        if (sizes.TryGetValue(d.model, out var v)) return v;
        v = plain;
        var t = Resources.Load<TextAsset>("Models/" + VehicleModel.PathOf(d.model));
        if (t != null && !string.IsNullOrEmpty(t.text))
        {
            BedFile f = null;
            try { f = JsonUtility.FromJson<BedFile>(t.text); } catch (System.Exception e) { Debug.LogWarning("[Vehicles] " + d.model + ".json: " + e.Message); }
            if (f != null && f.bed != null && f.bed.length > 0.5f && f.bed.width > 0.5f) v = new Vector3(f.bed.width, Mathf.Max(0.2f, f.bed.height), f.bed.length);
        }
        return sizes[d.model] = v;
    }

    public static Kind KindOf(string good)
    {
        if (good == "straw" || good == "silage" || good == "alfalfa" || good == "berseem") return Kind.Bales;
        var c = good != null ? FcData.Crop(good) : null;
        return c != null && !c.forage && (c.family == "grain" || good == "potato" || good == "onion") ? Kind.Loose : Kind.Crates;
    }

    private static Color ColourOf(string good)
    {
        switch (good)
        {
            case "potato": return new Color(0.62f, 0.47f, 0.29f);
            case "onion": return new Color(0.75f, 0.5f, 0.28f);
            case "sorghum": return new Color(0.7f, 0.42f, 0.24f);
            case "millet": return new Color(0.86f, 0.78f, 0.52f);
            case "rice": return new Color(0.86f, 0.74f, 0.44f);
            default: return new Color(0.77f, 0.59f, 0.32f);
        }
    }

    /// <summary>The colour of the crop with light and dark kernels in it.</summary>
    private static Material Grains(string good)
    {
        if (grains.TryGetValue(good, out var m) && m != null) return m;
        if (speckle == null)
        {
            const int S = 64; var rnd = new System.Random(5); var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) { float k = 0.62f + 0.38f * (float)rnd.NextDouble(); px[i] = new Color(k, k * 0.985f, k * 0.95f); }
            speckle = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Grain" };
            speckle.SetPixels(px); speckle.Apply();
        }
        m = new Material(Build.Mat(ColourOf(good) * 1.12f, 0.04f)) { name = "Grain " + good };
        Rp.SetBaseMap(m, speckle); Rp.SetTiling(m, good == "potato" || good == "onion" ? new Vector2(0.4f, 0.5f) : new Vector2(1.6f, 2f));
        return grains[good] = m;
    }

    /// <summary>Every frame: good = what most of the load is, share = how full this bed is (0..1).</summary>
    public void Show(string good, float share, float dt)
    {
        if (bed == null) return;
        if (share <= 0f && Shown <= 0f && state <= 0) return;
        var kind = KindOf(good ?? heapGood);
        Shown = Mathf.MoveTowards(Shown, share, Mathf.Max(0.35f, Mathf.Abs(share - Shown) * 2.5f) * dt);
        if (kind == Kind.Loose) { Pieces(0, kind); Heap(good, Shown); return; }
        if (heap != null && heap.gameObject.activeSelf) heap.gameObject.SetActive(false);
        Shown = share;
        Pieces(share <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(share * 6f), 1, 6), kind);
    }

    private void Heap(string good, float share)
    {
        if (heap == null)
        {
            if (share <= 0f) return;
            var go = new GameObject("Grain heap"); go.layer = 7;
            heap = go.transform; heap.SetParent(bed, false);
            go.AddComponent<MeshFilter>().sharedMesh = heapMesh != null ? heapMesh : heapMesh = MakeHeap();
            heapLook = go.AddComponent<MeshRenderer>();
        }
        if (good != null && good != heapGood) { heapGood = good; heapLook.sharedMaterial = Grains(good); }
        bool on = share > 0.0005f;
        if (heap.gameObject.activeSelf != on) heap.gameObject.SetActive(on);
        if (!on) return;
        // first a small cone in the middle, then from board to board, at last a crown above them
        float wide = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(share / 0.3f));
        heap.localScale = new Vector3((size.x - 0.06f) * wide, Mathf.Max(0.05f, Mathf.Sqrt(share) * (size.y + 0.3f)), (size.z - 0.06f) * wide);
    }

    private const int N = 16;

    /// <summary>1 x 1 x 1: a crown with sides that come down to the floor, a little uneven like poured grain.</summary>
    private static Mesh MakeHeap()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int z = 0; z <= N; z++) for (int x = 0; x <= N; x++)
        {
            float a = x / (float)N - 0.5f, b = z / (float)N - 0.5f, edge = Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) * 2f, round = Mathf.Sqrt(a * a + b * b) * 1.7f;
            float side = Mathf.Clamp01((1f - edge) * 3.2f);                              // slopes down to the boards
            float y = (0.5f + 0.5f * Mathf.Clamp01(1f - round)) * (0.35f + 0.65f * Mathf.Sqrt(side)) + 0.03f * Mathf.Sin(x * 2.3f + z * 1.1f) * Mathf.Cos(z * 1.9f - x * 0.7f) * side;
            if (edge > 0.99f) y = 0f;
            uv.Add(new Vector2(a + 0.5f, b + 0.5f));
            v.Add(new Vector3(a, Mathf.Min(1f, y), b));
        }
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++)
        {
            int i = z * (N + 1) + x;
            tri.Add(i); tri.Add(i + N + 1); tri.Add(i + 1); tri.Add(i + 1); tri.Add(i + N + 1); tri.Add(i + N + 2);
        }
        var m = new Mesh { name = "Grain heap" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private void Pieces(int n, Kind kind)
    {
        int now = n * 3 + (int)kind;
        if (n == 0) now = 0;
        if (now == state) return;
        state = now;
        foreach (var p in pieces) if (p != null) Object.Destroy(p);
        pieces.Clear();
        for (int i = 0; i < n; i++)
            pieces.Add(kind == Kind.Bales
                ? Build.Part(PrimitiveType.Cube, bed, new Vector3(0f, 0.2f + (i / 3) * 0.37f, -0.65f + (i % 3) * 0.48f), new Vector3(1.05f, 0.36f, 0.45f), Build.Mat(new Color(0.8f, 0.68f, 0.38f), 0.05f), "Bale")
                : Build.Part(PrimitiveType.Cube, bed, new Vector3(i % 2 == 0 ? -0.42f : 0.42f, 0.25f + (i / 4) * 0.5f, -0.55f + (i / 2 % 2) * 0.75f), new Vector3(0.75f, 0.45f, 0.65f), Build.Mat(new Color(0.62f, 0.45f, 0.26f), 0.1f), "Crate"));
    }

    public void Clear() { Pieces(0, Kind.Crates); Shown = 0f; if (heap != null) Object.Destroy(heap.gameObject); heap = null; heapGood = null; }
}
