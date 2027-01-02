using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small things on the bare ground round the camera (High / Ultra on PC only): pebbles and dry sprigs in Najd, short green
/// blades and clods in the Delta. Instanced, no colliders, only where a ray meets the terrain itself (never on floors,
/// roofs or roads), made a few squares a frame as the camera moves.
/// </summary>
public class NearGround : MonoBehaviour
{
    public const float Cell = 4f, Reach = 18f;
    private const int Slots = 7, PerFrame = 3;   // 0-2 stones, 3-6 tufts
    private readonly Dictionary<long, List<Matrix4x4>[]> cells = new Dictionary<long, List<Matrix4x4>[]>();
    private readonly List<long> gone = new List<long>();
    private readonly Matrix4x4[][] all = new Matrix4x4[Slots][];
    private readonly int[] count = new int[Slots];
    private Material stone, tuft;
    private bool dirty, delta;
    private string region;
    private static NearGround instance;

    /// <summary>Robot measuring only: switches the layer off.</summary>
    public static bool Off;
    public static bool On => !Off && GraphicsEnhancer.Preset >= GraphicsEnhancer.PresetHigh && !Application.isMobilePlatform && GraphicsEnhancer.DressingDensity > 0.01f;
    /// <summary>Things drawn now (tests, diagnostics).</summary>
    public static int Drawn { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("Mazraa Near Ground"); DontDestroyOnLoad(go); instance = go.AddComponent<NearGround>();
    }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    private void Update()
    {
        Drawn = 0;
        var world = OpenWorld.Instance; var cam = On && world != null && world.IsBuilt ? FoliageGrass.ViewCamera() : null;
        if (cam == null) { if (cells.Count > 0) { cells.Clear(); dirty = true; } return; }
        if (region != Regions.CurrentId || stone == null)
        {
            region = Regions.CurrentId; cells.Clear(); dirty = true; delta = Vegetation.Current == Biome.Delta;
            stone = LookLibrary.Tinted(LookMat.Rock, delta ? new Color(0.5f, 0.4f, 0.3f) : new Color(0.9f, 0.76f, 0.6f));
            tuft = LookLibrary.Tinted(delta ? LookMat.GrassGreen : LookMat.GrassDry, delta ? new Color(1.15f, 1.15f, 0.85f) : new Color(1.5f, 1.4f, 1.15f));
            if (stone != null) stone.enableInstancing = true; if (tuft != null) tuft.enableInstancing = true;
        }
        Vector3 eye = cam.transform.position;
        int n = Mathf.CeilToInt(Reach / Cell), cx = Mathf.FloorToInt(eye.x / Cell), cz = Mathf.FloorToInt(eye.z / Cell), made = 0;
        for (int r = 0; r <= n && made < PerFrame; r++)
            for (int x = cx - r; x <= cx + r && made < PerFrame; x++)
                for (int z = cz - r; z <= cz + r && made < PerFrame; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) != r) continue;
                    float dx = (x + 0.5f) * Cell - eye.x, dz = (z + 0.5f) * Cell - eye.z;
                    if (dx * dx + dz * dz > Reach * Reach || cells.ContainsKey(Key(x, z))) continue;
                    cells[Key(x, z)] = Make(x, z, eye.y, world); made++; dirty = true;
                }
        gone.Clear();
        foreach (var k in cells.Keys)
        {
            float dx = ((int)(k >> 32) + 0.5f) * Cell - eye.x, dz = ((int)k + 0.5f) * Cell - eye.z;
            if (dx * dx + dz * dz > (Reach + 6f) * (Reach + 6f)) gone.Add(k);
        }
        foreach (var k in gone) { cells.Remove(k); dirty = true; }
        if (dirty) Combine();
        var bounds = new Bounds(eye, Vector3.one * (Reach * 2f + 12f));
        for (int s = 0; s < Slots; s++)
        {
            if (count[s] == 0) continue;
            FoliageGrass.DrawInstanced(s < 3 ? stone : tuft, s < 3 ? GroundCover.Stone(s) : FoliageMeshes.GrassTuft(s - 3), all[s], count[s], bounds);
            Drawn += count[s];
        }
    }

    private List<Matrix4x4>[] Make(int ix, int iz, float eyeY, OpenWorld world)
    {
        var c = new List<Matrix4x4>[Slots]; for (int i = 0; i < Slots; i++) c[i] = new List<Matrix4x4>();
        var rnd = new System.Random(ix * 7919 ^ iz * 104729 ^ 51);
        System.Func<float> R = () => (float)rnd.NextDouble();
        float density = Mathf.Clamp(GraphicsEnhancer.DressingDensity, 0.25f, 1.3f);
        int stones = (int)((delta ? 7 : 18) * density), tufts = (int)((delta ? 22 : 4) * density);
        // grass grows in patches, stones lie in drifts
        bool patch = Mathf.PerlinNoise(ix * 0.37f + 3.1f, iz * 0.37f + 7.7f) > (delta ? 0.34f : 0.5f);
        if (!patch) tufts /= 5;
        for (int i = 0; i < stones + tufts; i++)
        {
            var p = new Vector3((ix + R()) * Cell, 0f, (iz + R()) * Cell);
            bool isStone = i < stones; float a = R(), size = R(), yaw = R() * 360f;
            if (!Physics.Raycast(new Vector3(p.x, eyeY + 6f, p.z), Vector3.down, out RaycastHit hit, 60f, Build.GroundMask, QueryTriggerInteraction.Ignore)) continue;
            if (!(hit.collider is TerrainCollider) || world.RoadNear(hit.point, 0.4f)) continue;
            if (FarmFields.Instance != null && FarmFields.Instance.FieldAt(hit.point, 0.6f) != null) continue;   // ploughed land stays clean
            p.y = hit.point.y;
            if (isStone)
            {
                float s = 0.025f + size * size * size * 0.13f;
                c[(int)(a * 2.99f)].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), new Vector3(s, s * 0.75f, s * (0.7f + a * 0.6f))));
            }
            else
            {
                float s = 0.13f + size * (delta ? 0.22f : 0.18f);
                c[3 + (int)(a * 3.99f)].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), new Vector3(s, s * (delta ? 1.1f : 0.9f), s)));
            }
        }
        return c;
    }

    private void Combine()
    {
        dirty = false;
        for (int s = 0; s < Slots; s++)
        {
            int total = 0; foreach (var c in cells.Values) total += c[s].Count;
            if (all[s] == null || all[s].Length < total) all[s] = new Matrix4x4[total + 256];
            int at = 0; foreach (var c in cells.Values) { c[s].CopyTo(all[s], at); at += c[s].Count; }
            count[s] = at;
        }
    }
}
