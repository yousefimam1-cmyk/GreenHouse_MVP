using UnityEngine;

/// <summary>
/// Flat things lying on the ground around the camera (rain puddles, sand drifts), from a fixed pool of renderers that share one
/// mesh and one material. The world is cut into cells; a cell always holds the same thing at the same spot, so puddles do
/// not wander when you look away. One cell is examined per frame (one ray), nothing is allocated.
/// </summary>
public class GroundScatter
{
    private readonly Transform[] items;
    private readonly int[] cellX, cellZ;
    private readonly bool[] used;
    private readonly float cell, radius, lift, minSize, maxSize; private readonly int salt, reach;
    private readonly System.Func<Vector3, float> chance;   // 0..1 for a place: no puddles in a crop field, few in open sand
    private int step;
    public int Used { get; private set; }
    /// <summary>Height scale of every item (drifts shrink as they are blown away).</summary>
    public float Flatten = 1f;

    public GroundScatter(Transform parent, string name, Mesh mesh, Material mat, int count, float cell, float radius, float minSize, float maxSize, float lift, int salt, System.Func<Vector3, float> chance)
    {
        this.cell = cell; this.radius = radius; this.lift = lift; this.salt = salt; this.chance = chance; this.minSize = minSize; this.maxSize = maxSize;
        reach = Mathf.CeilToInt(radius / cell);
        items = new Transform[count]; cellX = new int[count]; cellZ = new int[count]; used = new bool[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            items[i] = go.transform;
        }
    }

    public void Clear()
    {
        if (Used == 0) return;
        for (int i = 0; i < items.Length; i++) if (used[i]) Free(i);
    }

    private void Free(int i) { used[i] = false; Used--; if (items[i] != null) items[i].gameObject.SetActive(false); }

    /// <summary>One small step: drop what is out of reach, look at the next cell.</summary>
    public void Step(Vector3 eye, int limit)
    {
        int side = reach * 2 + 1, total = side * side;
        for (int n = 0; n < 2; n++)
        {
            step = (step + 1) % total;
            int slot = step % items.Length;
            if (used[slot] && (Far(slot, eye) || Used > limit)) Free(slot);
            int cx = Mathf.FloorToInt(eye.x / cell) + step % side - reach, cz = Mathf.FloorToInt(eye.z / cell) + step / side - reach;
            if (Used >= Mathf.Min(limit, items.Length) || Has(cx, cz)) continue;
            var p = new Vector3((cx + 0.2f + 0.6f * FxRandom.Hash(cx, cz, salt)) * cell, eye.y, (cz + 0.2f + 0.6f * FxRandom.Hash(cx, cz, salt + 1)) * cell);
            float dx = p.x - eye.x, dz = p.z - eye.z;
            if (dx * dx + dz * dz > radius * radius) continue;
            if (FxRandom.Hash(cx, cz, salt + 2) >= chance(p)) continue;
            if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < 0.992f || hit.point.y > eye.y + 1.5f) continue;   // level ground only, never on a roof
            if (hit.rigidbody != null) continue;
            int i = -1; for (int k = 0; k < items.Length; k++) if (!used[k]) { i = k; break; }
            if (i < 0 || items[i] == null) continue;
            float s = Mathf.Lerp(minSize, maxSize, FxRandom.Hash(cx, cz, salt + 3));
            items[i].SetPositionAndRotation(hit.point + Vector3.up * lift, Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, FxRandom.Hash(cx, cz, salt + 4) * 360f, 0f));
            items[i].localScale = new Vector3(s, Flatten, s * Mathf.Lerp(0.6f, 1f, FxRandom.Hash(cx, cz, salt + 5)));
            items[i].gameObject.SetActive(true);
            used[i] = true; cellX[i] = cx; cellZ[i] = cz; Used++;
        }
    }

    /// <summary>New height for every item (called when it changed enough to see).</summary>
    public void ApplyFlatten()
    {
        for (int i = 0; i < items.Length; i++) if (used[i] && items[i] != null) { var s = items[i].localScale; s.y = Flatten; items[i].localScale = s; }
    }

    private bool Far(int i, Vector3 eye)
    {
        float x = (cellX[i] + 0.5f) * cell - eye.x, z = (cellZ[i] + 0.5f) * cell - eye.z, r = radius + cell;
        return x * x + z * z > r * r;
    }
    private bool Has(int cx, int cz) { for (int i = 0; i < items.Length; i++) if (used[i] && cellX[i] == cx && cellZ[i] == cz) return true; return false; }
}

/// <summary>
/// What the rain lands on: the height of the first thing under the sky in small cells around the camera (roofs, trees, ground),
/// refreshed a few rays per frame. Drops end exactly there, so it never rains inside a house, and splashes sit on the roof.
/// </summary>
public class RainGrid
{
    public const int N = 11; public const float Cell = 3f;
    private readonly float[] top = new float[N * N]; private readonly int[] key = new int[N * N * 2]; private readonly bool[] known = new bool[N * N];
    private int step;

    public static float Half => N * Cell * 0.5f;

    public void Refresh(Vector3 eye, int rays)
    {
        int ex = Mathf.FloorToInt(eye.x / Cell), ez = Mathf.FloorToInt(eye.z / Cell);
        for (int r = 0; r < rays; r++)
        {
            step = (step + 7) % (N * N);
            int cx = ex + step % N - N / 2, cz = ez + step / N - N / 2, i = Index(cx, cz);
            var from = new Vector3((cx + 0.5f) * Cell, eye.y + 22f, (cz + 0.5f) * Cell);
            known[i] = Physics.Raycast(from, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore);
            if (known[i]) top[i] = hit.point.y;
            key[i * 2] = cx; key[i * 2 + 1] = cz;
        }
    }

    private static int Index(int cx, int cz) => ((cx % N) + N) % N + (((cz % N) + N) % N) * N;

    public bool Top(float x, float z, out float y)
    {
        int cx = Mathf.FloorToInt(x / Cell), cz = Mathf.FloorToInt(z / Cell), i = Index(cx, cz);
        y = top[i];
        return known[i] && key[i * 2] == cx && key[i * 2 + 1] == cz;
    }
}
