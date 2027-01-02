using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Relief on the land that the height map draws smooth (High / Ultra on PC): ledged rock faces and fallen stones along
/// cliffs and wadi walls, and wind ripples on the red dunes near the player. Instanced, no colliders (the terrain under
/// them carries feet and wheels), made a square a frame round the camera, the same every time.
/// </summary>
public class RockDress : MonoBehaviour
{
    public const float Chunk = 56f, Step = 7f, Reach = 430f, RippleReach = 55f;
    private const int Faces = 4, Slots = Faces + 3 + 1;   // rock faces, stones, ripples
    private class Cell { public Bounds bounds; public Matrix4x4[][] m = new Matrix4x4[Slots][]; public int count; }
    private readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
    private readonly List<long> gone = new List<long>();
    private readonly Plane[] planes = new Plane[6];
    private static readonly Mesh[] faces = new Mesh[Faces];
    private static Mesh ripple;
    private Material rock, sand;
    private string region;
    private static RockDress instance;

    public static bool On => GraphicsEnhancer.Preset >= GraphicsEnhancer.PresetHigh && !Application.isMobilePlatform;
    public static int Drawn { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("Mazraa Rock Dress"); DontDestroyOnLoad(go); instance = go.AddComponent<RockDress>();
    }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    private void Update()
    {
        Drawn = 0;
        var world = OpenWorld.Instance; var cam = On && world != null && world.IsBuilt ? FoliageGrass.ViewCamera() : null;
        if (cam == null) { if (cells.Count > 0) cells.Clear(); return; }
        if (region != Regions.CurrentId || rock == null)
        {
            region = Regions.CurrentId; cells.Clear();
            rock = LookLibrary.Tinted(LookMat.Rock, new Color(1f, 0.93f, 0.84f)); sand = LookLibrary.Tinted(LookMat.Sand, new Color(1f, 0.93f, 0.82f));
            if (rock != null) rock.enableInstancing = true; if (sand != null) sand.enableInstancing = true;
        }
        Vector3 eye = cam.transform.position;
        int n = Mathf.CeilToInt(Reach / Chunk), cx = Mathf.FloorToInt(eye.x / Chunk), cz = Mathf.FloorToInt(eye.z / Chunk);
        bool made = false;
        for (int r = 0; r <= n && !made; r++)
            for (int x = cx - r; x <= cx + r && !made; x++)
                for (int z = cz - r; z <= cz + r && !made; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) != r || cells.ContainsKey(Key(x, z))) continue;
                    float dx = (x + 0.5f) * Chunk - eye.x, dz = (z + 0.5f) * Chunk - eye.z;
                    if (dx * dx + dz * dz > Reach * Reach) continue;
                    cells[Key(x, z)] = Make(x, z, world); made = true;
                }
        gone.Clear();
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        foreach (var kv in cells)
        {
            var c = kv.Value;
            float dx = ((int)(kv.Key >> 32) + 0.5f) * Chunk - eye.x, dz = ((int)kv.Key + 0.5f) * Chunk - eye.z, d2 = dx * dx + dz * dz;
            if (d2 > (Reach + 120f) * (Reach + 120f)) { gone.Add(kv.Key); continue; }
            if (c.count == 0 || !GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;
            for (int s = 0; s < Slots; s++)
            {
                var arr = c.m[s]; if (arr == null) continue;
                if (s >= Faces && s < Slots - 1 && d2 > 150f * 150f) continue;                                  // small stones: near only
                if (s == Slots - 1 && d2 > (RippleReach + Chunk * 0.7f) * (RippleReach + Chunk * 0.7f)) continue;
                FoliageGrass.DrawInstanced(s == Slots - 1 ? sand : rock, s < Faces ? Face(s) : s < Slots - 1 ? GroundCover.Stone(s - Faces) : Ripple(), arr, arr.Length, c.bounds);
                Drawn += arr.Length;
            }
        }
        foreach (var k in gone) cells.Remove(k);
    }

    private static Vector2 Slope(OpenWorld w, Vector3 p)
    {
        const float e = 3f;
        return new Vector2(w.GroundY(p + Vector3.right * e) - w.GroundY(p - Vector3.right * e), w.GroundY(p + Vector3.forward * e) - w.GroundY(p - Vector3.forward * e)) * (1f / (2f * e));
    }

    private static bool Floats(OpenWorld w, Vector3 p) => p.y - w.GroundY(p) > 2f;

    private Cell Make(int ix, int iz, OpenWorld world)
    {
        var cell = new Cell(); var list = new List<Matrix4x4>[Slots];
        var rnd = new System.Random(ix * 7919 ^ iz * 104729 ^ 77); System.Func<float> R = () => (float)rnd.NextDouble();
        float lo = float.MaxValue, hi = float.MinValue;
        System.Action<int, Matrix4x4, float> put = (slot, m, y) => { (list[slot] ?? (list[slot] = new List<Matrix4x4>())).Add(m); cell.count++; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); };
        var S = world.Shape; var L = world.Layout;
        for (float a = Step * 0.5f; a < Chunk; a += Step)
            for (float b = Step * 0.5f; b < Chunk; b += Step)
            {
                var p = new Vector3(ix * Chunk + a + (R() - 0.5f) * 2.5f, 0f, iz * Chunk + b + (R() - 0.5f) * 2.5f);
                float turn = R(), size = R(); int pick = rnd.Next(1000);
                if (!L.InWorld(p, -10f) || L.InCore(p, 20f)) continue;
                var g = Slope(world, p); float grade = g.magnitude;
                if (grade < 0.18f)
                {
                    if (!L.Delta && S.RedSands(p.x, p.z) > 0.55f && !world.RoadNear(p, 5f))
                    {
                        p.y = world.GroundY(p);
                        var up = new Vector3(-g.x, 1f, -g.y).normalized;
                        put(Slots - 1, Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, 24f + turn * 14f, 0f), new Vector3(Step * 1.25f, 1f, Step * 1.25f)), p.y);
                    }
                    continue;
                }
                if (world.RoadNear(p, 7f)) continue;
                p.y = world.GroundY(p);
                var outward = new Vector3(-g.x, 0f, -g.y).normalized;
                if (grade > 0.9f)
                {   // a face: lies against the slope, its layers level
                    var normal = new Vector3(-g.x, 1f, -g.y).normalized;
                    var up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
                    float along = Mathf.Clamp(Step * Mathf.Sqrt(1f + grade * grade) * 1.2f, 9f, 22f);
                    // a slab must not stick out over the crest or past a corner: shrink it until its ends meet the land
                    var right = Vector3.Cross(up, normal).normalized;
                    float wide = Step * (1.35f + size * 0.5f), fit = 1f;
                    while (fit > 0.35f && (Floats(world, p + up * (along * 0.5f * fit)) || Floats(world, p - up * (along * 0.5f * fit))
                           || Floats(world, p + right * (wide * 0.5f * fit)) || Floats(world, p - right * (wide * 0.5f * fit)))) fit *= 0.7f;
                    if (fit <= 0.35f) continue;
                    along *= fit;
                    put(pick % Faces, Matrix4x4.TRS(p, Quaternion.LookRotation(normal, up), new Vector3(wide * fit, along, (1.4f + size * 1.4f) * fit)), p.y);
                }
                else
                {   // scree: only under a face
                    var uphill = p - outward * 9f;
                    if (Slope(world, uphill).magnitude < 0.9f) continue;
                    for (int i = 0; i < 9; i++)
                    {
                        var q = p + new Vector3((R() - 0.5f) * Step, 0f, (R() - 0.5f) * Step); q.y = world.GroundY(q);
                        float s = 0.25f + R() * R() * R() * 2.2f;
                        put(Faces + (pick + i) % 3, Matrix4x4.TRS(q, Quaternion.Euler(R() * 30f - 15f, R() * 360f, R() * 30f - 15f), new Vector3(s, s * (0.6f + R() * 0.5f), s * (0.7f + R() * 0.5f))), q.y);
                    }
                }
            }
        for (int s = 0; s < Slots; s++) if (list[s] != null) cell.m[s] = list[s].ToArray();
        if (cell.count > 0) cell.bounds = new Bounds(new Vector3((ix + 0.5f) * Chunk, (lo + hi) * 0.5f, (iz + 0.5f) * Chunk), new Vector3(Chunk + 24f, hi - lo + 30f, Chunk + 24f));
        return cell;
    }

    /// <summary>A slab of layered rock, 1 x 1, its back at z = 0: every layer sticks out by its own amount, with a ledge between.
    /// The layers are the same in all four shapes, so neighbours read as one bed of stone.</summary>
    private static Mesh Face(int k)
    {
        if (faces[k] != null) return faces[k];
        float[] edge = { -0.5f, -0.37f, -0.2f, -0.13f, 0.06f, 0.2f, 0.27f, 0.5f }, out_ = { 0.55f, 0.95f, 0.35f, 0.75f, 0.45f, 1f, 0.5f };
        const int cols = 7;
        var rnd = new System.Random(k * 131 + 7); var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        int rows = (edge.Length - 1) * 2; var z = new float[rows, cols + 1]; var y = new float[rows, cols + 1];
        for (int r = 0; r < rows; r++)
        {
            int layer = r / 2;
            for (int c = 0; c <= cols; c++)
            {
                float x = c / (float)cols - 0.5f, side = Mathf.Clamp01((0.5f - Mathf.Abs(x)) * 4f), ends = Mathf.Clamp01((0.5f - Mathf.Abs(edge[layer + r % 2])) * 5f);
                z[r, c] = Mathf.Lerp(-0.6f, out_[layer] * (0.6f + 0.75f * (float)rnd.NextDouble()), side * Mathf.Max(0.25f, ends));
                y[r, c] = edge[layer + r % 2] + ((float)rnd.NextDouble() - 0.5f) * 0.035f;
            }
        }
        System.Action<Vector3> add = p => { t.Add(v.Count); v.Add(p); uv.Add(new Vector2(p.x * 3f, p.y * 3.4f + p.z * 0.4f)); };
        for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float x0 = c / (float)cols - 0.5f, x1 = (c + 1f) / cols - 0.5f;
                Vector3 a = new Vector3(x0, y[r, c], z[r, c]), b = new Vector3(x1, y[r, c + 1], z[r, c + 1]), d = new Vector3(x0, y[r + 1, c], z[r + 1, c]), e = new Vector3(x1, y[r + 1, c + 1], z[r + 1, c + 1]);
                add(a); add(b); add(e); add(a); add(e); add(d);
            }
        var mesh = new Mesh { name = "Rock face " + k };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.SetUVs(0, uv); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return faces[k] = mesh;
    }

    /// <summary>Wind ripples, 1 x 1 in x and z, heights in metres: the troughs lie under the sand, so only the crests show.</summary>
    private static Mesh Ripple()
    {
        if (ripple != null) return ripple;
        const int lines = 15, segs = 10;
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        float[] dz = { -0.5f, 0.2f, 0.5f }, h = { -0.04f, 0.065f, -0.04f };   // a long windward side, a short lee side
        for (int i = 0; i < lines; i++)
            for (int s = 0; s <= segs; s++)
            {
                float x = s / (float)segs - 0.5f, fade = Mathf.Clamp01((0.5f - Mathf.Abs(x)) * 4f) * (0.5f + Mathf.PerlinNoise(i * 3.7f, s * 0.6f));
                float line = (i + 0.5f) / lines - 0.5f + Mathf.Sin(s * 0.9f + i * 0.7f) * 0.012f + (Mathf.PerlinNoise(i * 1.3f, s * 0.35f) - 0.5f) * 0.05f;
                for (int k = 0; k < 3; k++)
                {
                    var p = new Vector3(x, h[k] > 0f ? h[k] * fade - 0.004f : h[k], line + dz[k] / lines);
                    v.Add(p); uv.Add(new Vector2(p.x * 14f, p.z * 14f));
                    if (s == 0 || k == 2) continue;
                    int at = v.Count - 1, back = at - 3;
                    t.Add(back); t.Add(back + 1); t.Add(at); t.Add(at); t.Add(back + 1); t.Add(at + 1);
                }
            }
        ripple = new Mesh { name = "Wind ripples" };
        ripple.SetVertices(v); ripple.SetTriangles(t, 0); ripple.SetUVs(0, uv); ripple.RecalculateNormals(); ripple.RecalculateTangents(); ripple.RecalculateBounds();
        return ripple;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { for (int i = 0; i < Faces; i++) faces[i] = null; ripple = null; }
}
