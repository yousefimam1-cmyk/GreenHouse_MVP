using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A way for a tractor round fences, walls and machines (A* on one-metre squares of ground, asked for only where the search
/// comes past). Standing crops are driven round when there is another way. Found once when he sets off, not every frame.
/// </summary>
public static class DriveRoute
{
    public const float Cell = 1f, HalfWidth = 1.5f, Easy = 2.7f;
    private const int MaxNodes = 9000;

    private struct Node { public int x, z, from; public float y, g, f; public bool closed, tight; }
    private static readonly List<Node> nodes = new List<Node>();
    private static readonly Dictionary<long, int> at = new Dictionary<long, int>();   // -1: something stands there
    private static readonly List<int> open = new List<int>();
    private static readonly Collider[] hits = new Collider[24];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { nodes.Clear(); at.Clear(); open.Clear(); }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    /// <summary>May the machine stand here? own = itself, not in its own way.</summary>
    public static bool Clear(Vector3 p, Transform own, float half = HalfWidth)
    {
        int n = Physics.OverlapBoxNonAlloc(p + Vector3.up * 1.15f, new Vector3(half, 0.7f, half), hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i];
            if (c == null || c is TerrainCollider || own != null && c.transform.IsChildOf(own) || VehicleObstacles.IsWalkable(c)) continue;
            if (c.GetComponentInParent<FarmFieldObject>() != null || c.GetComponentInParent<Carriable>() != null || NpcBump.IsBumpable(c.transform)) continue;
            return false;
        }
        return true;
    }

    /// <summary>Points to drive over from here to there. False: only as near as it gets.</summary>
    public static bool Find(Vector3 from, Vector3 to, Transform own, List<Vector3> way)
    {
        way.Clear(); nodes.Clear(); at.Clear(); open.Clear(); from.y = Build.GroundY(from);
        nodes.Add(new Node { y = from.y, from = -1, f = Flat(from, to) }); at[Key(0, 0)] = 0; Push(0);
        int best = 0; float bestD = Flat(from, to); bool there = bestD <= Cell;
        while (open.Count > 0 && nodes.Count < MaxNodes && !there)
        {
            int i = Pop(); var a = nodes[i];
            if (a.closed) continue;
            a.closed = true; nodes[i] = a;
            Vector3 here = Spot(from, a.x, a.z, a.y);
            float d = Flat(here, to);
            if (d < bestD) { bestD = d; best = i; }
            if (d <= Cell) { there = true; break; }
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                int nx = a.x + dx, nz = a.z + dz, j; long k = Key(nx, nz);
                float step = dx != 0 && dz != 0 ? 1.4142f * Cell : Cell;
                if (!at.TryGetValue(k, out j))
                {
                    Vector3 p = Spot(from, nx, nz, a.y); p.y = Build.GroundY(p);
                    // he may leave a tight spot, and never drives up a wall of earth
                    bool ok = Mathf.Abs(p.y - a.y) < 0.6f && (Clear(p, own) || Flat(p, from) < 2.2f);
                    if (!ok) { at[k] = -1; continue; }
                    j = nodes.Count; nodes.Add(new Node { x = nx, z = nz, y = p.y, g = float.MaxValue, tight = !Clear(p, own, Easy) }); at[k] = j;
                }
                if (j < 0 || nodes[j].closed) continue;
                var b = nodes[j]; Vector3 q = Spot(from, nx, nz, b.y);
                float g = a.g + step * (Crop(q) ? 4f : 1f) * (b.tight ? 3f : 1f);
                if (g >= b.g) continue;
                b.g = g; b.from = i; b.f = g + Flat(q, to); nodes[j] = b; Push(j);
            }
        }
        // only the corners
        var all = new List<Vector3>();
        for (int i = best; i >= 0; i = nodes[i].from) all.Add(Spot(from, nodes[i].x, nodes[i].z, nodes[i].y));
        all.Reverse();
        for (int i = 0; i + 1 < all.Count;)
        {
            int j = all.Count - 1;
            while (j > i + 1 && !Straight(from, all[i], all[j])) j--;
            int n = Mathf.Max(1, Mathf.CeilToInt(Flat(all[i], all[j]) / 1.2f));   // close marks: he steers for one just ahead
            for (int k = 1; k <= n; k++) way.Add(Vector3.Lerp(all[i], all[j], k / (float)n));
            i = j;
        }
        if (there && way.Count > 0) way[way.Count - 1] = new Vector3(to.x, way[way.Count - 1].y, to.z);
        return there;
    }

    private static bool Crop(Vector3 p)
    {
        var ff = FarmFields.Instance; var f = ff != null ? ff.FieldAt(p) : null;
        int i = f != null ? f.CellAt(p) : -1;
        return i >= 0 && f.ground[i] == (byte)Ground.Sown;
    }

    /// <summary>Everything between two found points is known and free (and no crop when the ends stand in none).</summary>
    private static bool Straight(Vector3 origin, Vector3 a, Vector3 b)
    {
        float len = Flat(a, b); int n = Mathf.CeilToInt(len / 0.5f); bool crop = Crop(a) || Crop(b), tight = false; int last = -1;
        for (int i = 1; i < n; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / (float)n); int j;
            if (!at.TryGetValue(Key(Mathf.RoundToInt((p.x - origin.x) / Cell), Mathf.RoundToInt((p.z - origin.z) / Cell)), out j)) { p.y = Build.GroundY(p); if (!Clear(p, null)) return false; }
            else if (j < 0) return false;
            else if (nodes[j].tight && j != last) { if (tight) return false; tight = true; last = j; }   // corners are not cut close by a wall
            if (!crop && Crop(p)) return false;
        }
        return true;
    }

    private static Vector3 Spot(Vector3 o, int x, int z, float y) => new Vector3(o.x + x * Cell, y, o.z + z * Cell);
    private static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

    private static void Push(int i)
    {
        open.Add(i); int c = open.Count - 1;
        while (c > 0) { int p = (c - 1) / 2; if (nodes[open[p]].f <= nodes[open[c]].f) break; Swap(p, c); c = p; }
    }

    private static void Swap(int a, int b) { int t = open[a]; open[a] = open[b]; open[b] = t; }

    private static int Pop()
    {
        int top = open[0], last = open.Count - 1; open[0] = open[last]; open.RemoveAt(last);
        for (int c = 0; ;)
        {
            int l = c * 2 + 1, r = l + 1, s = c;
            if (l < open.Count && nodes[open[l]].f < nodes[open[s]].f) s = l;
            if (r < open.Count && nodes[open[r]].f < nodes[open[s]].f) s = r;
            if (s == c) return top;
            Swap(s, c); c = s;
        }
    }
}
