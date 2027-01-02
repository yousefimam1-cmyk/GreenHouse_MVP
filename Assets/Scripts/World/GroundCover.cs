using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What grows and lies on the open world's ground close to the camera, drawn instanced and made as the player moves
/// (32 m chunks, at most one new chunk a frame, forgotten when left behind): crop rows on the Delta's field strips, reeds
/// at the water, dry tufts and stones on the Najd plain. Deterministic from WorldShape: the same place looks the same
/// every time and nothing is saved. Beyond the draw distance the terrain's own colours carry the fields.
/// </summary>
public class GroundCover : MonoBehaviour
{
    public const float ChunkSize = 32f;
    private const int Slots = 11 + TreeModels.CoverKinds, Batch = 1023;     // 0-3 green tufts, 4-7 dry tufts, 8-10 stones
    public static GroundCover Instance { get; private set; }

    private class Chunk { public Bounds bounds; public Matrix4x4[][] m = new Matrix4x4[Slots][]; public int count; }
    private readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
    private readonly List<long> old = new List<long>();
    private readonly List<Matrix4x4>[] work = new List<Matrix4x4>[Slots];
    private readonly Plane[] planes = new Plane[6];
    private OpenWorld world;
    private static readonly Mesh[] stones = new Mesh[3];
    private Material green, dry, stone;

    public int ChunkCount => chunks.Count;
    public int Instances { get; private set; }
    public int DrawnLastFrame { get; private set; }
    public int BatchesLastFrame { get; private set; }
    /// <summary>Longest time one chunk took to make (ms).</summary>
    public float WorstMs { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { for (int i = 0; i < stones.Length; i++) stones[i] = null; }

    public static float Reach => FoliageGrass.DrawDistance * 1.15f;

    public static void Attach(OpenWorld w)
    {
        if (Instance == null) Instance = new GameObject("Ground Cover").AddComponent<GroundCover>();
        Instance.world = w; Instance.chunks.Clear(); Instance.Instances = 0;
    }
    private void Awake() { Instance = this; for (int i = 0; i < Slots; i++) work[i] = new List<Matrix4x4>(); }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Make every chunk around p now (teleports, robot pictures, tests).</summary>
    public static void Refresh(Vector3 p) { if (Instance == null) return; Instance.Forget(p); for (int i = 0; i < 400 && Instance.Grow(p); i++) { } }

    /// <summary>Forget everything and grow it again, a chunk a frame (land was bought: the steppe on it goes).</summary>
    public static void Regrow() { if (Instance != null) { Instance.chunks.Clear(); Instance.Instances = 0; } }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    // Make the nearest missing chunk; false when nothing is missing.
    private bool Grow(Vector3 p)
    {
        if (world == null || !world.IsBuilt) return false;
        float reach = Reach; int n = Mathf.CeilToInt(reach / ChunkSize), cx = Mathf.FloorToInt(p.x / ChunkSize), cz = Mathf.FloorToInt(p.z / ChunkSize);
        float bd = float.MaxValue; int bx = 0, bz = 0;
        for (int x = cx - n; x <= cx + n; x++)
            for (int z = cz - n; z <= cz + n; z++)
            {
                float dx = (x + 0.5f) * ChunkSize - p.x, dz = (z + 0.5f) * ChunkSize - p.z, d = dx * dx + dz * dz;
                if (d > (reach + 16f) * (reach + 16f) || d >= bd || chunks.ContainsKey(Key(x, z))) continue;
                bd = d; bx = x; bz = z;
            }
        if (bd == float.MaxValue) return false;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        chunks[Key(bx, bz)] = Make(bx, bz);
        WorstMs = Mathf.Max(WorstMs, (float)watch.Elapsed.TotalMilliseconds);
        return true;
    }

    private Chunk Make(int ix, int iz)
    {
        var c = new Chunk(); var S = world.Shape; var L = world.Layout;
        foreach (var l in work) l.Clear();
        float x0 = ix * ChunkSize, z0 = iz * ChunkSize;
        var rnd = new System.Random(ix * 7919 ^ iz * 104729);
        float density = Mathf.Clamp(GraphicsEnhancer.DressingDensity, 0.25f, 1.3f), lo = float.MaxValue, hi = float.MinValue;
        System.Func<float> R = () => (float)rnd.NextDouble();
        System.Action<int, Vector3, Quaternion, Vector3> put = (slot, p, q, s) =>
        {
            p.y = world.GroundY(p) - 0.03f; lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y + s.y);
            work[slot].Add(Matrix4x4.TRS(p, q, s)); c.count++;
        };
        var mid = new Vector3(x0 + 16f, 0f, z0 + 16f);
        WorldPoi yard = null;   // a place with an earth yard: weeds stand on it in patches, away from its road and its middle
        foreach (var q in L.Pois) if (EarthYard(q.kind) && (q.pos.x - mid.x) * (q.pos.x - mid.x) + (q.pos.z - mid.z) * (q.pos.z - mid.z) < (q.radius + 23f) * (q.radius + 23f)) { yard = q; break; }
        System.Func<Vector3, bool> weeds = p =>
        {
            if (yard == null) return false;
            float dx = p.x - yard.pos.x, dz = p.z - yard.pos.z, d = Mathf.Sqrt(dx * dx + dz * dz) / Mathf.Max(1f, yard.radius);
            return d > 0.16f && d < 1.15f && Mathf.PerlinNoise(p.x / 6.5f + 11f, p.z / 6.5f + 2f) > 0.66f - 0.24f * d && !world.RoadNear(p, 1.2f);
        };
        // weeds along the verge where nobody drives, and a few between the two lines of a track
        System.Func<Vector3, bool> verge = p =>
        {
            float d = S.RoadDistance(p, out bool tar, out float half); if (d > half + 2.8f) return false;
            return tar ? d > half + 0.75f && Mathf.PerlinNoise(p.x / 9f + 31f, p.z / 9f) > 0.36f : d > half * 0.85f || d < 0.4f && Mathf.PerlinNoise(p.x / 7f, p.z / 7f + 17f) > 0.42f;
        };
        if (!L.InWorld(mid, -20f) || L.InCore(mid, 10f)) { }
        else if (L.Delta)
        {
            // rows follow the strips: a jittered lattice along the row direction
            Vector3 row = S.RowDirection(mid.x, mid.z), across = Vector3.Cross(Vector3.up, row);
            float stepR = 1.15f / Mathf.Sqrt(density), stepA = 1.55f;
            for (float a = -23f; a < 23f; a += stepA)
                for (float b = -23f; b < 23f; b += stepR)
                {
                    float ga = Mathf.Round((Vector3.Dot(mid, across) + a) / stepA) * stepA;   // rows line up from chunk to chunk
                    Vector3 p = across * ga + row * (Vector3.Dot(mid, row) + b + R() * 0.4f);
                    if (p.x < x0 || p.x >= x0 + ChunkSize || p.z < z0 || p.z >= z0 + ChunkSize) continue;
                    float bank = S.CanalDistance(p.x, p.z) - 4.5f;
                    if (bank < 24f)
                    {   // banks: reeds in the shallow edge, rough grass above
                        if (S.Built(p.x, p.z) > 0.1f || bank < 1.5f) continue;
                        if (bank < 6f && MazraaModels.Has("Trees/Reed_1")) { if (R() < 0.36f) put(11 + TreeModels.ReedA + (R() < 0.75f ? 0 : 1), p, Yaw(R()), Vector3.one * (0.8f + R() * 0.45f)); }
                        else if (bank < 6f) { if (R() < 0.5f) put(R() < 0.7f ? 1 : 5, p, Yaw(R()), new Vector3(1.1f, 2.6f + R() * 2f, 1.1f)); }
                        else if (R() < 0.22f) put(rnd.Next(4), p, Yaw(R()), Vector3.one * (0.6f + R() * 0.5f));
                        continue;
                    }
                    if (!world.CropGround(p)) { if (R() < 0.55f && verge(p)) { put(R() < 0.93f ? rnd.Next(4) : 5, p, Yaw(R()), Vector3.one * (0.35f + R() * 0.45f)); continue; } if (R() < 0.45f && weeds(p)) put(R() < 0.8f ? rnd.Next(4) : 5, p, Yaw(R()), Vector3.one * (0.3f + R() * 0.4f)); continue; }
                    int crop = S.FieldAt(p.x, p.z, out float edge);
                    if (SponsorWorld.NearBoard(p, 6f)) crop = WorldShape.NoField;   // nothing sown round a roadside board
                    if (edge < 0.9f) continue;
                    Quaternion q = Quaternion.LookRotation(row) * Yaw(R() * 0.12f);
                    int own = crop == WorldShape.Wheat && (world.WheatGreen || !WorldShape.Early(p.x, p.z)) ? TreeModels.GreenWheat : TreeModels.CoverOf(crop);   // like the carpet under it
                    if (own >= 0) { put(11 + own, p, Yaw(R()), Vector3.one * (1.12f + R() * 0.24f)); continue; }
                    switch (crop)
                    {
                        case WorldShape.Berseem: put(rnd.Next(3), p, Yaw(R()), new Vector3(1.35f, 0.75f + R() * 0.2f, 1.35f)); break;
                        case WorldShape.Wheat: put((world.WheatGreen || !WorldShape.Early(p.x, p.z) ? 0 : 4) + rnd.Next(4), p, q, new Vector3(1.25f, 1.5f + R() * 0.25f, 1.25f)); break;
                        case WorldShape.Rice: put(rnd.Next(4), p, q, new Vector3(1.3f, 1.25f + R() * 0.2f, 1.3f)); break;
                        case WorldShape.Maize: put(R() < 0.85f ? 1 + rnd.Next(2) : 6, p, Yaw(R()), new Vector3(1.35f, 3.4f + R() * 0.7f, 1.35f)); break;
                        case WorldShape.Cane: put(R() < 0.8f ? rnd.Next(4) : 5, p, Yaw(R()), new Vector3(1.6f, 4.6f + R() * 1f, 1.6f)); break;
                        case WorldShape.Leafy: if (R() < 0.8f) put(3, p, Yaw(R()), new Vector3(0.9f, 0.8f, 0.9f)); break;
                        case WorldShape.Cotton: if (R() < 0.7f) put(2, p, Yaw(R()), new Vector3(1.1f, 1.45f + R() * 0.3f, 1.1f)); break;
                        default: if (R() < 0.05f) put(5, p, Yaw(R()), Vector3.one * 0.5f); break;
                    }
                }
        }
        else
        {
            foreach (var poi in L.Pois)
            {   // the neighbours' pivot circles: young alfalfa between the wheel tracks
                if (poi.kind != PoiKind.Neighbour) continue;
                Vector3 hub = poi.pos + Quaternion.Euler(0f, poi.yaw, 0f) * new Vector3(0f, 0f, -10f); float hx = hub.x, hz = hub.z; if (Mathf.Abs(mid.x - hx) > 60f || Mathf.Abs(mid.z - hz) > 60f) continue;
                float step = 1.35f / Mathf.Sqrt(density);
                for (float gx = x0; gx < x0 + ChunkSize; gx += step)
                    for (float gz = z0; gz < z0 + ChunkSize; gz += step)
                    {
                        Vector3 p = new Vector3(gx + R() * step, 0f, gz + R() * step); float d = Mathf.Sqrt((p.x - hx) * (p.x - hx) + (p.z - hz) * (p.z - hz)), ring = d % 8.6f;
                        if (d < 2f || d > 42.4f || ring < 0.9f || ring > 7.7f) continue;
                        int alfalfa = TreeModels.CoverOf(WorldShape.Berseem);     // the same low clover-like stand
                        if (alfalfa >= 0) { put(11 + alfalfa, p, Yaw(R()), Vector3.one * (1.15f + R() * 0.25f)); continue; }
                        put(rnd.Next(3), p, Yaw(R()), new Vector3(1.3f, 0.7f + R() * 0.25f, 1.3f));
                    }
            }
            int n = Mathf.RoundToInt(210 * density); bool bushes = MazraaModels.Has("Trees/Rimth_1");
            for (int i = 0; i < n; i++)
            {
                Vector3 p = new Vector3(x0 + R() * ChunkSize, 0f, z0 + R() * ChunkSize);
                if (S.Built(p.x, p.z, !world.LandFree(p)) > 0.15f) { if (R() < 0.75f && verge(p)) { put(4 + rnd.Next(4), p, Yaw(R()), Vector3.one * (0.4f + R() * 0.55f)); continue; } if (R() < 0.6f && weeds(p)) { if (R() < 0.7f) put(4 + rnd.Next(4), p, Yaw(R()), Vector3.one * (0.35f + R() * 0.4f)); else { float s = 0.07f + R() * 0.14f; put(8 + rnd.Next(3), p, Quaternion.Euler(R() * 25f, R() * 360f, R() * 25f), new Vector3(s * 1.3f, s * 0.8f, s)); } } continue; }   // land still for sale is open steppe, not a swept floor
                float red = S.RedSands(p.x, p.z), cliff = S.PlateauMask(p.x, p.z), wadi = S.WadiMask(p.x, p.z), basin = S.OasisBasin(p.x, p.z);
                float patch = Mathf.PerlinNoise(p.x / 23f + 5f, p.z / 23f + 9f);   // things gather in patches
                float grass = red > 0.5f ? (patch > 0.68f ? 0.25f : 0f) : cliff > 0.3f ? 0.06f : 0.11f + 0.75f * Mathf.Clamp01((patch - 0.46f) * 4f) + wadi * 0.35f + basin * 0.4f;
                float rock = red > 0.4f ? 0f : 0.10f + cliff * 0.5f + wadi * 0.4f + (patch < 0.36f ? 0.25f : 0f);
                float u = R();
                // low rimth and arfaj bushes in loose groups: the plain is steppe, seen from the road it has a grain
                if (bushes && red < 0.5f && cliff < 0.3f && u > 0.965f - 0.05f * Mathf.Clamp01((Mathf.PerlinNoise(p.x / 61f + 3f, p.z / 61f + 7f) - 0.42f) * 4f)) { put(11 + TreeModels.BushA + (R() < 0.6f ? 0 : 1), p, Yaw(R()), Vector3.one * (0.55f + R() * 0.6f)); continue; }
                if (u < grass) put((basin > 0.4f && R() < 0.6f ? 0 : 4) + rnd.Next(4), p, Yaw(R()), Vector3.one * (0.55f + R() * 0.75f));
                else if (u < grass + rock)
                {
                    float s = 0.08f + R() * R() * (cliff > 0.05f || wadi > 0.4f ? 0.9f : 0.32f);
                    put(8 + rnd.Next(3), p, Quaternion.Euler(R() * 25f, R() * 360f, R() * 25f), new Vector3(s * (1f + R() * 0.6f), s * (0.6f + R() * 0.4f), s));
                }
            }
        }
        for (int i = 0; i < Slots; i++)
        {
            var l = work[i];
            for (int k = l.Count - 1; k > 0; k--) { int j = rnd.Next(k + 1); var t = l[k]; l[k] = l[j]; l[j] = t; }   // drawing the first n thins evenly
            c.m[i] = l.Count > 0 ? l.ToArray() : null;
        }
        if (lo > hi) lo = hi = 0f;
        c.bounds = new Bounds(new Vector3(mid.x, (lo + hi) * 0.5f, mid.z), new Vector3(ChunkSize + 2f, hi - lo + 4f, ChunkSize + 2f));
        Instances += c.count;
        return c;
    }

    private static bool EarthYard(PoiKind k) => k == PoiKind.Ferry || k == PoiKind.Island || k == PoiKind.FishLake || k == PoiKind.Station || k == PoiKind.Moulid || k == PoiKind.Ezba || k == PoiKind.BridgeCafe || k == PoiKind.BrickKiln
        || k == PoiKind.CamelMarket || k == PoiKind.WadiDam || k == PoiKind.Marqab || k == PoiKind.Pivots || k == PoiKind.Fodder;

    private static Quaternion Yaw(float t) => Quaternion.Euler(0f, t * 360f, 0f);

    /// <summary>A rough stone about 1 m across (a dented octahedron ball).</summary>
    internal static Mesh Stone(int k)
    {
        if (stones[k] != null) return stones[k];
        var rnd = new System.Random(k * 91 + 5); var v = new List<Vector3>(); var t = new List<int>();
        var ring = new Vector3[2, 6]; Vector3 top = new Vector3(0.05f, 0.42f, 0f), low = new Vector3(0f, -0.3f, 0f);
        for (int r = 0; r < 2; r++)
            for (int i = 0; i < 6; i++) { float a = (i + r * 0.5f) * Mathf.PI / 3f, w = (r == 0 ? 0.5f : 0.36f) * (0.8f + 0.35f * (float)rnd.NextDouble()); ring[r, i] = new Vector3(Mathf.Sin(a) * w, r == 0 ? -0.05f : 0.27f * (0.7f + 0.5f * (float)rnd.NextDouble()), Mathf.Cos(a) * w); }
        System.Action<Vector3, Vector3, Vector3> tri = (a, b, c) => { t.Add(v.Count); v.Add(a); t.Add(v.Count); v.Add(b); t.Add(v.Count); v.Add(c); };
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            tri(ring[1, i], top, ring[1, j] - Vector3.zero); tri(ring[0, i], ring[1, i], ring[0, j]); tri(ring[1, i], ring[1, j], ring[0, j]); tri(ring[0, j], low, ring[0, i]);
        }
        // faces outward whatever the order above
        for (int i = 0; i < t.Count; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f) < 0f) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; } }
        stones[k] = ProcMesh.Finish("Stone " + k, v, t);
        LookLibrary.BoxUV(stones[k], Matrix4x4.identity, 1f);
        return stones[k];
    }

    private void Forget(Vector3 eye)
    {
        old.Clear(); float gone = Reach * 1.6f + 40f;
        foreach (var kv in chunks) { float x = kv.Value.bounds.center.x - eye.x, z = kv.Value.bounds.center.z - eye.z; if (x * x + z * z > gone * gone) old.Add(kv.Key); }
        foreach (var k in old) { Instances -= chunks[k].count; chunks.Remove(k); }
    }

    /// <summary>The bush (Rimth, Arfaj) a ray meets before max, else null: these have no object of their own.</summary>
    public string Bush(Ray ray, float max, out float at)
    {
        at = max; string best = null;
        foreach (var c in chunks.Values)
        {
            if (c.count == 0 || c.bounds.SqrDistance(ray.origin) > TreeNames.Reach * TreeNames.Reach) continue;
            for (int k = 0; k < 2; k++)
            {
                var arr = c.m[11 + TreeModels.BushA + k]; if (arr == null) continue;
                for (int i = 0; i < arr.Length; i++)
                {
                    float x = arr[i].m03 - ray.origin.x, z = arr[i].m23 - ray.origin.z; if (x * x + z * z > TreeNames.Reach * TreeNames.Reach) continue;
                    float s = new Vector3(arr[i].m01, arr[i].m11, arr[i].m21).magnitude, d = TreeNames.Hit(ray, new Vector3(arr[i].m03, arr[i].m13, arr[i].m23), 0.7f * s, 0.6f * s);
                    if (d >= 0f && d < at) { at = d; best = k == 0 ? "Rimth" : "Arfaj"; }
                }
            }
        }
        return best;
    }

    private float dropTimer;
    private void Update()
    {
        DrawnLastFrame = 0; BatchesLastFrame = 0;
        if (world == null || !world.IsBuilt) return;
        var cam = FoliageGrass.ViewCamera();
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        Grow(eye);
        if ((dropTimer -= Time.unscaledDeltaTime) <= 0f)
        {
            dropTimer = 2f; Forget(eye);
        }
        if (green == null)
        {
            green = LookLibrary.Tinted(LookMat.GrassGreen, new Color(1.75f, 1.8f, 1.15f)); dry = LookLibrary.Tinted(LookMat.GrassDry, new Color(1.5f, 1.4f, 1.15f));   // crops in full sun: the tuft photo alone is dull
            green.enableInstancing = dry.enableInstancing = true;
            stone = LookLibrary.Tinted(LookMat.Rock, new Color(0.95f, 0.84f, 0.72f)); if (stone != null) stone.enableInstancing = true;
        }
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        float far = Reach, near = far * 0.55f;
        foreach (var c in chunks.Values)
        {
            if (c.count == 0) continue;
            float d = Mathf.Sqrt(c.bounds.SqrDistance(eye));
            if (d > far || !GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;
            float keep = d <= near ? 1f : 1f - (d - near) / (far - near);
            for (int s = 0; s < Slots; s++)
            {
                var arr = c.m[s];
                if (arr == null) continue;
                int n = Mathf.CeilToInt(arr.Length * keep);
                if (n <= 0) continue;
                if (s >= 11) { TreeModels.DrawCover(s - 11, arr, n, c.bounds, d); BatchesLastFrame += (n + Batch - 1) / Batch; DrawnLastFrame += n; continue; }
                FoliageGrass.DrawInstanced(s < 4 ? green : s < 8 ? dry : stone, s < 8 ? FoliageMeshes.GrassTuft(s % 4) : Stone(s - 8), arr, n, c.bounds);
                BatchesLastFrame += (n + Batch - 1) / Batch; DrawnLastFrame += n;
            }
        }
    }
}
